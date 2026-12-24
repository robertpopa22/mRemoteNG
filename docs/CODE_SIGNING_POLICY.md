# Windows code signing

## x64 nightly

The [nightly workflow](../.github/workflows/nightly.yml) builds and tests the Windows x64 application, checks MSI packaging and uploads a **candidate** ZIP for seven days. The CI job has read access to repository contents. It cannot publish a release or access a signing card. The last published nightly stays available until its replacement has been signed and verified.

The maintainer signs on a trusted Windows workstation with a Certum Open Source Code Signing certificate through SimplySign Desktop. The private key stays with the provider. Never put a PIN, one-time code, virtual card or private key on a runner. Never sign a pull request artifact, a contributor-supplied archive or a build from an unreviewed revision.

### Maintainer procedure

1. Review the changes on `main`. Confirm that PR validation, Nightly, CodeQL, secret scanning and SonarCloud including its separate quality gate passed for the same SHA. Check out that SHA in a dedicated clean worktree. Use a short path, PowerShell 7.4+, GitHub CLI, .NET 10, WiX as pinned in the installer project, and the x64 Windows SDK 10.0.26100.0 SignTool.
2. Run [Sign-Nightly.ps1](../scripts/Sign-Nightly.ps1) in inspection mode. The script downloads the named artifact from the verified run and checks the build identity and assembly layout. Compare the ZIP SHA-256 with the Nightly job summary. Review the paths, hashes and existing publishers in `baseline.csv`. Investigate any unexpected binary before continuing.
3. Connect SimplySign Desktop using the maintainer's account and approve authentication directly on the trusted device. Check the publisher and thumbprint of the issued certificate. Pass the reviewed digest and public thumbprint in a second invocation using a new output directory.

```powershell
# Set $runId to the successful Nightly Build run ID and $work outside this checkout.
./scripts/Sign-Nightly.ps1 -RunId $runId -OutputDirectory "$work/review"
# Set $digest and $thumbprint after independent review.
./scripts/Sign-Nightly.ps1 -RunId $runId -OutputDirectory "$work/signed" -Sign `
    -ReviewedZipSHA256 $digest -CertificateThumbprint $thumbprint
```

SignTool signs the previously unsigned EXE and DLL files as a batch with SHA-256 and an RFC 3161 timestamp. Existing valid embedded signatures are preserved byte for byte. The script builds a fresh MSI from the signed directory, signs the installer, extracts its files and compares their hashes with the payload. The installer has its own marker and omits PDBs, logs and the connection schema filtered by the packaging script. The ZIP is extracted again and checked against the signed inventory. A failed operation stops the process. Discard partial output.

4. Test the verified packages in an isolated Windows guest. Confirm the remote branch still points to the reviewed SHA. Only publish the two files from the completed `release` directory and the checksums as a prerelease tagged `nightly`. Record the commit, test results and publisher in the release notes. Do not mark the prerelease as latest. Download both public assets, compare SHA-256 checksums, verify Authenticode and resolve the tag back to the commit.

### Download verification

Check the specific release notes. For a signed nightly, download from the [release page](https://github.com/robertpopa22/mRemoteNG/releases/tag/nightly), compare the SHA-256 digest and inspect **Properties → Digital Signatures** on the installer or extracted executables. Verify a trusted certificate chain, the expected publisher and the timestamp. Third-party files can retain their original publishers. The ZIP container has a checksum. The binaries inside it carry Authenticode signatures.

```powershell
Get-FileHash -Algorithm SHA256 -LiteralPath $download
Get-AuthenticodeSignature -LiteralPath $executable | Format-List Status, SignerCertificate, TimeStamperCertificate
```

## Other builds and history

Legacy nightlies and stable v1.84.0 were unsigned. The [stable release workflow](../.github/workflows/Build_mR-NB.yml) retains its separate conditional SignPath steps. SignPath Foundation declined the fork's application on 5 March 2026. A signed x64 nightly makes no claim about stable, ARM64 or locally built binaries, or how Smart App Control treats a particular download.

[Certum SimplySign and SignTool guide](https://files.certum.eu/documents/manual_en/CS-Code_Signing_in_the_Cloud_Signtool_jarsigner_signing.pdf) · [Microsoft SignTool](https://learn.microsoft.com/windows/win32/seccrypto/signtool)
