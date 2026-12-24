#requires -Version 7.4
# Run from a dedicated Windows checkout at the exact CI revision. No credentials in Actions.
[CmdletBinding()]
param(
    [Parameter(Mandatory)][long]$RunId,
    [Parameter(Mandatory)][string]$OutputDirectory,
    [switch]$Sign,
    [ValidatePattern('^[0-9a-fA-F]{64}$')][string]$ReviewedZipSHA256,
    [ValidatePattern('^[0-9a-fA-F]{40}$')][string]$CertificateThumbprint
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true
$repo = 'robertpopa22/mRemoteNG'
$root = Split-Path -Parent $PSScriptRoot
$work = [IO.Path]::GetFullPath($OutputDirectory)
if (!$IsWindows -or $env:GITHUB_ACTIONS -or (Test-Path -LiteralPath $work)) {
    throw 'Use an unused output directory on a trusted Windows signing workstation.'
}
if ($work.StartsWith("$root\", [StringComparison]::OrdinalIgnoreCase)) { throw 'Keep staging outside the checkout.' }
if ($Sign -and (!$ReviewedZipSHA256 -or !$CertificateThumbprint)) { throw 'Signing requires a reviewed ZIP digest and certificate.' }

$sha = git -C $root rev-parse HEAD
$run = gh api "repos/$repo/actions/runs/$RunId" | ConvertFrom-Json
if ($run.path -ne '.github/workflows/nightly.yml' -or $run.event -notin 'push','workflow_dispatch' -or
    $run.head_repository.full_name -ne $repo -or $run.head_branch -ne 'main' -or
    $run.conclusion -ne 'success' -or $run.head_sha -ne $sha -or (git -C $root status --porcelain)) {
    throw 'Require a successful main nightly from this repository and a clean checkout at its SHA.'
}
$payload = Join-Path $work 'payload'
$incoming = Join-Path $work 'input'
$null = New-Item -ItemType Directory -Path $work
gh run download $RunId --repo $repo --name "nightly-candidate-$sha" --dir $incoming
$inputFiles = @(Get-ChildItem -LiteralPath $incoming -Force)
if ($inputFiles.Count -ne 1 -or $inputFiles[0].Name -notlike "mRemoteNG-nightly-*-v*-$($sha.Substring(0,7))-x64.zip") {
    throw 'Expected one x64 ZIP named for the nightly commit.'
}
$zip = $inputFiles[0]
$digest = (Get-FileHash -LiteralPath $zip.FullName).Hash
if ($Sign -and $digest -ne $ReviewedZipSHA256) { throw 'Candidate changed after review.' }
[IO.Compression.ZipFile]::ExtractToDirectory($zip.FullName, $payload)
$version = [Diagnostics.FileVersionInfo]::GetVersionInfo("$payload\mRemoteNG.exe").ProductVersion
if (!$version.EndsWith(" x64 $sha", [StringComparison]::Ordinal)) { throw 'Wrong embedded build identity.' }
pwsh -NoProfile -File "$root/scripts/verify-shipped-assemblies.ps1" -Path $payload

function Get-PayloadInventory([string]$Folder) {
    foreach ($file in Get-ChildItem -LiteralPath $Folder -File -Force -Recurse) {
        $path = [IO.Path]::GetRelativePath($Folder, $file.FullName)
        if ($path -match '(^|\\)Settings\\|\.settings$|\.xml\.backup|confCons(?!.*\.xsd$)' -or $path.StartsWith('-')) {
            throw "Unexpected payload entry $path"
        }
        $status = 'Data'
        $publisher = ''
        if ($file.Extension -in '.dll','.exe') {
            $sig = Get-AuthenticodeSignature -LiteralPath $file.FullName
            $status = [string]$sig.Status
            if ($status -eq 'Valid' -and $sig.SignatureType -eq 'Authenticode') {
                $publisher = $sig.SignerCertificate.Thumbprint
            } elseif ($status -ne 'NotSigned') {
                throw "Invalid or non-embedded signature on $path"
            }
        }
        [pscustomobject]@{ Path=$path; Status=$status; Publisher=$publisher; SHA256=(Get-FileHash -LiteralPath $file.FullName).Hash }
    }
}

$before = @(Get-PayloadInventory $payload)
$before | Export-Csv "$work/baseline.csv"
$targets = @($before | Where-Object Status -eq 'NotSigned' | Select-Object -ExpandProperty Path)
if ('mRemoteNG.exe' -notin $targets -or 'mRemoteNG.dll' -notin $targets) { throw 'Unexpected signing baseline.' }
Write-Host "$version | $digest | $($targets.Count) files to sign. Review $work/baseline.csv and the CI job summary."
if (!$Sign) { return }

$installer = "$root/mRemoteNGInstaller/bin"
if (Test-Path -LiteralPath $installer) { throw 'Use a fresh checkout without a previous installer build.' }
$cert = Get-Item -LiteralPath "Cert:\CurrentUser\My\$CertificateThumbprint"
if (!$cert.HasPrivateKey -or $cert.Issuer -notmatch 'CN=Certum Code Signing ' -or !$cert.Verify()) {
    throw 'Connect the reviewed Certum certificate through SimplySign Desktop.'
}
$tool = Join-Path ${env:ProgramFiles(x86)} 'Windows Kits\10\bin\10.0.26100.0\x64\signtool.exe'
function Invoke-NightlySigning([string[]]$Files) {
    & $tool sign /s My /sha1 $CertificateThumbprint /fd SHA256 /tr http://time.certum.pl /td SHA256 /v @Files
    & $tool verify /pa /all /tw /v @Files
    foreach ($name in $Files) {
        $sig = Get-AuthenticodeSignature -LiteralPath $name
        if ($sig.Status -ne 'Valid' -or $sig.SignatureType -ne 'Authenticode' -or
            $sig.SignerCertificate.Thumbprint -ne $CertificateThumbprint -or !$sig.TimeStamperCertificate) {
            throw "Missing or unexpected signature or timestamp on $name"
        }
    }
}

Push-Location -LiteralPath $payload
try { Invoke-NightlySigning $targets } finally { Pop-Location }

$after = @(Get-PayloadInventory $payload)
$preserved = @($before | Where-Object Status -ne 'NotSigned')
if ($after.Count -ne $before.Count -or ($after.Status -contains 'NotSigned') -or
    (Compare-Object $before.Path $after.Path) -or
    (Compare-Object $preserved @($after | Where-Object Path -notin $targets) -Property Path,SHA256)) {
    throw 'Unexpected change to the signed payload.'
}
$after | Export-Csv "$work/verified.csv"

# Build the installer only after signing its payload.
pwsh -NoProfile -File "$root/build-msi.ps1" -NoBuild -HarvestPath $payload
$msis = @(Get-ChildItem $installer -Filter *.msi -Recurse -File)
if ($msis.Count -ne 1) { throw 'Expected one newly built MSI.' }
$msi = $msis[0].FullName
Invoke-NightlySigning @($msi)

# Compare the actual embedded MSI files with the signed tree, including vendor signatures.
$nuget = if ($env:NUGET_PACKAGES) { $env:NUGET_PACKAGES } else { "$HOME/.nuget/packages" }
$wixVersion = ([xml](Get-Content "$root/mRemoteNGInstaller/mRemoteNGInstaller.wixproj" -Raw)).Project.Sdk.Split('/')[1]
$wix = "$nuget/wixtoolset.sdk/$wixVersion/tools/net472/x64/wix.exe"
& $wix msi decompile -acceptEula wix7 -x "$work/embedded" -o "$work/installer.wxs" $msi
$embedded = Get-ChildItem "$work/embedded/File" -File | Where-Object Name -ne 'InstalledMarkerFile' | Get-FileHash
$expected = $after | Where-Object Path -NotMatch '\.(pdb|log)$|confCons.*\.xsd$'
if (Compare-Object $expected.SHA256 $embedded.Hash) { throw 'Installer files differ from the signed payload.' }

$release = New-Item -ItemType Directory -Path "$work/release"
$archive = Join-Path $release $zip.Name
[IO.Compression.ZipFile]::CreateFromDirectory($payload, $archive)
[IO.Compression.ZipFile]::ExtractToDirectory($archive, "$work/check")
$roundTrip = @(Get-PayloadInventory "$work/check")
if (Compare-Object $after $roundTrip -Property Path,SHA256,Status,Publisher) { throw 'ZIP verification failed.' }
Copy-Item -LiteralPath $msi -Destination "$release/$($zip.BaseName).msi"
Get-ChildItem $release -File | Get-FileHash | ForEach-Object {
    "$($_.Hash.ToLowerInvariant())  $([IO.Path]::GetFileName($_.Path))"
} | Set-Content "$work/SHA256SUMS.txt" -Encoding ascii
Get-Content "$work/SHA256SUMS.txt"
