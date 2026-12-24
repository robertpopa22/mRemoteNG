# Antivirus False Positive — mRemoteNG

## Why does my antivirus flag mRemoteNG?

mRemoteNG is a **multi-protocol remote connection manager** that legitimately uses
Windows APIs and patterns that overlap with malware heuristic signatures. A detection needs investigation. Keep the file quarantined until the alert is resolved.

### APIs that trigger heuristics

| API / Pattern | Why mRemoteNG uses it | Why AV flags it |
|---|---|---|
| `SendInput` (keyboard) | Releases stuck modifier keys (Ctrl/Alt/Shift) after RDP sessions | Input simulation is used by keyloggers |
| `CryptProtectData` (DPAPI) | Encrypts saved connection credentials using Windows Data Protection | Credential theft tools use the same API |
| `Assembly.LoadFrom()` | Loads satellite assemblies (translations) and NuGet packages from app subfolder | Malware loaders use dynamic assembly loading |
| COM Interop (`MSTSCLib`) | Controls the Microsoft RDP ActiveX component | COM automation is used in exploitation |
| Port scanning | Network discovery feature for finding hosts | Network scanners are dual-use tools |
| Multiple P/Invoke declarations | Window management, clipboard, focus handling | Bulk P/Invoke is a heuristic red flag |

## Verify the download

1. Locate the exact asset on the [Community Edition releases page](https://github.com/robertpopa22/mRemoteNG/releases).
2. Compare its published digest or stable `checksums-SHA256.txt` entry with the SHA-256 hash of your download. For example, run `Get-FileHash .\mRemoteNG-v1.84.0-x64.zip -Algorithm SHA256` in PowerShell.
3. Stop if the values differ. A matching digest checks the bytes against the release. It cannot establish that the program is safe. See the [signing status](CODE_SIGNING_POLICY.md).
4. Record the detection name and the exact file involved. A scan result for an older file does not apply to a new build.

Keep protection enabled. Consult the vendor or your administrator before restoring files. Do not upload private files, logs or credentials to public scanning services.

[Build from the Community Edition source](../CONTRIBUTING.md#building) · [Report a suspected security issue privately](../SECURITY.md)

## Reporting false positives

If your review indicates a false positive, contact the vendor through its official submission channel.

- **Bitdefender**: [False positive report form](https://www.bitdefender.com/consumer/support/answer/29358/) or email virus_submission@bitdefender.com
- **Windows Defender**: [WDSI file submission](https://www.microsoft.com/en-us/wdsi/filesubmission) — select "Software developer" → "False positive"
- **ESET**: [support.eset.com/en/kb141](https://support.eset.com/en/kb141/)
- **Kaspersky**: [opentip.kaspersky.com](https://opentip.kaspersky.com/)
- **VirusTotal**: Upload at [virustotal.com](https://www.virustotal.com/) — results are shared with all engines

When reporting, include:
- The specific file flagged (e.g., `mRemoteNG.dll`)
- The detection name (e.g., `IL:Trojan.MSILZilla.212190`)
- Link to this GitHub repository
- The SHA256 hash of the file (`certutil -hashfile mRemoteNG.dll SHA256`)

For detailed submission templates and step-by-step instructions, see
[`docs/AV_FALSE_POSITIVE_SUBMISSION.md`](AV_FALSE_POSITIVE_SUBMISSION.md).

## Star the project

If this project helps you, please [star the repository](https://github.com/robertpopa22/mRemoteNG).

Some of the community tools we use set a public-star minimum before they will work with a project. [Qodo's free plan for open source](https://docs.qodo.ai/open-source-program) requires at least 200 stars on this repository, or on another public repository in the same GitHub organization. Other tools we use ask for more than that. A star is what keeps those tools available here.
