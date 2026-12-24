# Security Policy

## Versions to report

Use the [latest stable release](https://github.com/robertpopa22/mRemoteNG/releases/latest) (v1.84.0 as of 24 December 2026) or identify the exact nightly commit. Include the build ID, architecture and runtime from **Help → About...**. The [dependency inventory](docs/DEPENDENCIES.md) describes the source revision under review. Older binaries retain their original components.

## Reporting a Vulnerability

**Please do NOT report security vulnerabilities through public GitHub issues.**

Use [GitHub private vulnerability reporting](https://github.com/robertpopa22/mRemoteNG/security/advisories/new). Keep connection files, credentials and identifying server details private.

### What to include

- Description of the vulnerability
- Steps to reproduce
- Affected version(s)
- Impact assessment (if known)

### Response timeline

- **Acknowledgment:** within 48 hours
- **Initial assessment:** within 7 days
- **Fix or mitigation:** depends on severity (critical: ASAP, high: 14 days, medium: 30 days)

### What to expect

- You will receive an acknowledgment with a tracking reference
- We will keep you informed of progress toward a fix
- We will credit you in the release notes (unless you prefer anonymity)
- We will NOT take legal action against researchers who follow responsible disclosure

## Code Signing

Release builds are **not** Authenticode-signed yet. SignPath Foundation declined this fork on 2026-03-05: after a second internal review they found that `robertpopa22/mRemoteNG` does not yet provide sufficient external reputation signals.
The CI is prepared for signing and the route is being re-evaluated; until then, verify downloads
against the digest for that asset or the stable release’s `checksums-SHA256.txt`. Current status and history:
[`CODE_SIGNING_POLICY.md`](docs/CODE_SIGNING_POLICY.md).

## Security Measures

- CodeQL and SonarCloud run in CI. Check the workflow for the revision you use.
- [NuGet auditing](docs/DEPENDENCIES.md) covers direct and transitive packages. It does not assess separate client applications, Windows components or the deployed environment.

## Antivirus False Positives

mRemoteNG uses legitimate Windows APIs (SendInput, DPAPI, COM Interop) that may trigger
heuristic antivirus detections. Investigate each alert before running a flagged file. See
[`docs/ANTIVIRUS_FALSE_POSITIVE.md`](docs/ANTIVIRUS_FALSE_POSITIVE.md) for details.

## Star the project

If this project helps you, please [star the repository](https://github.com/robertpopa22/mRemoteNG).

Some of the community tools we use set a public-star minimum before they will work with a project. [Qodo's free plan for open source](https://docs.qodo.ai/open-source-program) requires at least 200 stars on this repository, or on another public repository in the same GitHub organization. Other tools we use ask for more than that. A star is what keeps those tools available here.
