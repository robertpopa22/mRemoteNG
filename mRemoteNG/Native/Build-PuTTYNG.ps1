#requires -Version 7.4
[CmdletBinding()]
param(
    [Parameter(Mandatory)][ValidateSet('ARM64', 'x86')][string]$Architecture,
    [Parameter(Mandatory)][string]$BuildRoot
)

$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true
$BuildRoot = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($BuildRoot)
$source = Join-Path $BuildRoot 'putty'
$output = Join-Path $BuildRoot 'out'
if ((Test-Path -LiteralPath $BuildRoot) -and (Get-ChildItem -LiteralPath $BuildRoot -Force)) {
    throw 'Select an empty build directory.'
}

# Match the 0.85 client embedded by the x64 edition. Keep the upstream internal
# name because this build does not provide the legacy authentication plugin.
git clone --config core.autocrlf=false --branch 0.85 --depth 1 --single-branch https://git.tartarus.org/simon/putty.git $source
$revision = git -C $source rev-parse HEAD
if ($revision -ne 'a3cce3a48d4ab12e0fccb32998b9042d4f7c3ff1') {
    throw 'Unexpected PuTTY revision.'
}
git -C $source apply --unidiff-zero --whitespace=error (Join-Path $PSScriptRoot 'PuTTYNG.patch')
$platform = if ($Architecture -eq 'x86') { 'Win32' } else { 'ARM64' }
cmake -S $source -B $output -G 'Visual Studio 18 2026' -A $platform `
    '-DCMAKE_C_FLAGS=/DPUTTYNG' '-DCMAKE_MSVC_RUNTIME_LIBRARY=MultiThreaded'
# The resource compiler already embeds the upstream putty.mft in putty.rc.
cmake --build $output --config Release --target putty --parallel 4 -- /p:GenerateManifest=false
$client = Join-Path $BuildRoot 'PuTTYNG.exe'
Copy-Item -LiteralPath (Join-Path $output 'Release/putty.exe') -Destination $client
Get-FileHash -LiteralPath $client -Algorithm SHA256
