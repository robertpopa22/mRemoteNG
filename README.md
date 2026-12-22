<p align="center">
  <img width="450" src="https://github.com/mRemoteNG/mRemoteNG/blob/mRemoteNGProjectFiles/Header_dark.png">
</p>

# mRemoteNG — Community Edition

<blockquote>

**This fork is alive.** We love mRemoteNG and we're committed to keeping it moving forward. This Community Edition ships regular releases with security patches, bug fixes, and long-requested features — backed by automated tests and builds for x64, x86, and ARM64. GitHub Actions was re-enabled on 16 November 2026 after a fork usage suspension. Nightlies published during the interruption were built and fully tested locally.

Full transparency: this project uses automated development and verification, directed by a human maintainer. **We also run mRemoteNG daily on the latest build.** Each fix reply names the tests and UI checks actually performed, their limits, and the exact published build to try. Our lab and daily use cannot reproduce every network, server, locale or display setup; your retest establishes whether the reported symptom is resolved in yours.

We keep partial failures open, review contributor patches, and switch to diagnostics after two fixes based on an unproven premise. After three failed rounds, automated attempts stop for human review or new evidence. Logs, screenshots and precise retest results help decide the next step. See the [response workflow](docs/ISSUE-RESPONSE-WORKFLOW.md) and [pinned explanation](https://github.com/robertpopa22/mRemoteNG/issues/167).

If this fork is useful to you, please star it. Community tools we rely on set a public-star minimum: [Qodo's free open-source plan](https://docs.qodo.ai/open-source-program) needs at least 200 stars, and other tools we use ask for more. A star is what keeps those tools available.

*— Robert & contributors (human + AI)*

</blockquote>

<p align="center">
  <a href="https://github.com/robertpopa22/mRemoteNG/releases/latest">
    <img alt="Latest Stable" src="https://img.shields.io/badge/latest%20stable-v1.84.0-brightgreen?style=for-the-badge">
  </a>
  <a href="https://github.com/robertpopa22/mRemoteNG/releases/tag/nightly">
    <img alt="Nightly" src="https://img.shields.io/badge/nightly-rolling-blue?style=for-the-badge">
  </a>
  <a href="https://github.com/robertpopa22/mRemoteNG/actions">
    <img alt="CI" src="https://img.shields.io/github/actions/workflow/status/robertpopa22/mRemoteNG/pr_validation.yml?style=for-the-badge&label=CI">
  </a>
  <a href="https://github.com/robertpopa22/mRemoteNG/releases/tag/nightly">
    <img alt="Nightly" src="https://img.shields.io/github/actions/workflow/status/robertpopa22/mRemoteNG/nightly.yml?style=for-the-badge&label=Nightly&color=blueviolet">
  </a>
  <a href="https://sonarcloud.io/project/overview?id=robertpopa22_mRemoteNG">
    <img alt="SonarCloud Quality Gate" src="https://sonarcloud.io/api/project_badges/measure?project=robertpopa22_mRemoteNG&amp;metric=alert_status">
  </a>
  <a href="https://github.com/robertpopa22/mRemoteNG/security/code-scanning">
    <img alt="CodeQL" src="https://img.shields.io/github/actions/workflow/status/robertpopa22/mRemoteNG/codeql.yml?style=for-the-badge&label=CodeQL">
  </a>
  <a href="https://www.qodo.ai/">
    <img alt="Qodo trial ended, checked 2026-11-19" src="https://img.shields.io/badge/Qodo-paused-lightgrey?style=for-the-badge">
  </a>
  <a href="docs/FREE-VERIFICATION.md#semgrep-community-edition">
    <img alt="Semgrep CE: 729 files fully parsed, two SQL findings reviewed" src="https://img.shields.io/badge/Semgrep%20CE-729%20parsed%20%2F%202%20reviewed-blue?style=for-the-badge&logo=semgrep">
  </a>
  <a href="docs/FREE-VERIFICATION.md#strykernet-mutation-pilot">
    <img alt="Stryker.NET three-module pilot: 99.15 percent mutation score" src="https://img.shields.io/badge/Stryker.NET-pilot%2099.15%25-brightgreen?style=for-the-badge">
  </a>
  <a href="docs/FREE-VERIFICATION.md#coderabbit-oss">
    <img alt="CodeRabbit GitHub review verified on PR 245" src="https://img.shields.io/badge/CodeRabbit-review%20verified-blue?style=for-the-badge&logo=coderabbit">
  </a>
  <a href="docs/FREE-VERIFICATION.md#greptile-oss">
    <img alt="Greptile OSS accepted: 100 free credits per month" src="https://img.shields.io/badge/Greptile-OSS%20100%20credits%2Fmonth-blue?style=for-the-badge">
  </a>
  <a href="https://www.virustotal.com/gui/file/026b8a161db68b88e5fff3b734d7d5c7c34168384327e0bf3c53b11d26df5881">
    <img alt="VirusTotal" src="https://img.shields.io/badge/VirusTotal-0%2F75%20clean-brightgreen?style=for-the-badge">
  </a>
  <a href="COPYING.TXT">
    <img alt="License" src="https://img.shields.io/badge/license-GPL--2.0-green?style=for-the-badge">
  </a>
  <a href="https://github.com/robertpopa22/mRemoteNG/releases">
    <img alt="Total Downloads" src="https://img.shields.io/badge/total%20downloads-831-green?style=for-the-badge">
  </a>
  <a href="https://github.com/robertpopa22/mRemoteNG/stargazers">
    <img alt="Stars" src="https://img.shields.io/github/stars/robertpopa22/mRemoteNG?style=for-the-badge&color=yellow">
  </a>
</p>

---

## Downloads

Two live releases, always:

| Release | Version | Description |
|---------|---------|-------------|
| **[Stable](https://github.com/robertpopa22/mRemoteNG/releases/latest)** | v1.84.0 | Latest tagged release — all platforms. **Recommended.** |
| **[Nightly](https://github.com/robertpopa22/mRemoteNG/releases/tag/nightly)** | rolling | Published changes from `main`. Check the release's commit and assets: local FULL/MINI packages and CI packages have different packaging. |
| **[Legacy](https://github.com/robertpopa22/mRemoteNG/releases/tag/v1.76.20)** | v1.76.20 | Last .NET Framework 4.x release. |

**Code signing:** current builds are unsigned. We have applied to the [SignPath Foundation](https://signpath.org/) for free code signing of open-source projects; once approved, releases will be signed through SignPath Foundation. Status: [docs/CODE_SIGNING_POLICY.md](docs/CODE_SIGNING_POLICY.md).

### Download matrix — Stable v1.84.0

| Variant | x64 | x86 | ARM64 |
|---------|-----|-----|-------|
| Framework-dependent (~21 MB) | [Download](https://github.com/robertpopa22/mRemoteNG/releases/download/v1.84.0/mRemoteNG-v1.84.0-x64.zip) | [Download](https://github.com/robertpopa22/mRemoteNG/releases/download/v1.84.0/mRemoteNG-v1.84.0-x86.zip) | [Download](https://github.com/robertpopa22/mRemoteNG/releases/download/v1.84.0/mRemoteNG-v1.84.0-arm64.zip) |
| Self-contained (~108-150 MB) | [Download](https://github.com/robertpopa22/mRemoteNG/releases/download/v1.84.0/mRemoteNG-v1.84.0-x64-selfcontained.zip) | [Download](https://github.com/robertpopa22/mRemoteNG/releases/download/v1.84.0/mRemoteNG-v1.84.0-x86-selfcontained.zip) | [Download](https://github.com/robertpopa22/mRemoteNG/releases/download/v1.84.0/mRemoteNG-v1.84.0-arm64-selfcontained.zip) |
| MSI installer (x64) | [Download](https://github.com/robertpopa22/mRemoteNG/releases/download/v1.84.0/mRemoteNG-v1.84.0-x64.msi) | — | — |

Nightly packages live on the [nightly release](https://github.com/robertpopa22/mRemoteNG/releases/tag/nightly). During the Actions interruption, self-contained x64 FULL/MINI packages were built and uploaded locally after the full test suite passed. Actions resumed on 16 November 2026; a successful validation run alone does not publish a new package or MSI. Check the release assets and commit before downloading.

**Framework-dependent** requires [.NET Desktop Runtime 10.0](https://dotnet.microsoft.com/download/dotnet/10.0). **Self-contained** includes the .NET runtime — no prerequisites. **MSI** installs to Program Files with desktop & Start Menu shortcuts. The package is per-machine and needs administrator rights. An elevated install honors INSTALLFOLDER and writes the files into that folder.

### How releases work

mRemoteNG ships entirely from GitHub Releases with a deliberately small, predictable model: **one rolling `nightly`** (everything on `main`, overwritten on each push) and **immutable `vX.Y.Z` stable tags** — the newest of which is exactly what the app's built-in *Check for updates* reports (`releases/latest`). We chose this over the old multi-channel, self-hosted update-feed setup because it is simpler and fully GitHub-native: no update server to run, no per-channel text files to keep in sync, and a single obvious source of truth for both users and the app. Fewer moving parts, less to break, easier to trust.

**FULL and MINI packages.** A nightly comes in two sizes. A **FULL** zip is the whole self-contained program (647 files, about 99 MB). A **MINI** zip carries only the files that changed since a named FULL, usually about 3 MB, plus a manifest that lists every file of the resulting program with its SHA-256. `scripts\Deploy-Portable.ps1 -Mini <zip> -TargetDirectory <folder>` applies it to a portable folder that holds that FULL: it checks every unchanged file against the manifest, assembles the new program beside the old one, swaps it in by rename, and keeps the previous program for rollback. If anything does not match, it changes nothing and says a FULL is needed. Builds are deterministic, so the same commit always produces the same bytes and a MINI only carries real changes. The app's own update check still only tells you a new version exists; it does not download or install packages yet, and the manifests are not signed yet.

---

## Features

16 protocols supported: **RDP**, **VNC**, **SSH**, **Telnet**, **HTTP/HTTPS**, **rlogin**, **Raw Socket**, **PowerShell Remoting**, **AnyDesk**, **VMRC** (VMware), **MSRA** (Remote Assistance), **OpenSSH** (native Windows), **Winbox** (MikroTik), **WSL**, **Terminal**, **Serial** (COM port).

**Security:** PBKDF2 600K iterations, HTTPS-only vaults, SSH key wipe, AnyDesk command injection prevention, LDAP sanitization, owner-only ACL on the PuTTY credential pipe, master-password re-authentication on password copy/reveal, 4 CodeQL alerts fixed.

**Enterprise:** Self-contained builds (zero prerequisites), ADMX/ADML Group Policy templates, connection audit logging, JSON export, protocol/tag filtering.

**Performance:** Startup optimized to **under 1 second** with 200 connections (down from 10-30s). WMI queries, plugin loading, and IE emulation deferred to background threads. XML deserialization uses O(1) dictionary lookups instead of O(n) attribute scans.

**On the road:** each RDP session measures its own link (round trip, jitter, losses) to the endpoint it is connected to, every 15 seconds, and writes it to the log. An experimental **adaptive resolution** mode, off by default, renders the session smaller while the link is struggling and zooms it back over the panel, so text and windows keep their size on screen; it returns to full resolution after five calm minutes. A fixed-resolution session smaller than its panel is now zoomed to fill the panel instead of sitting in a grey frame. Details are in [Recent work](#recent-work).

**Recent additions** (nightly, ported from upstream and adapted): *Clear Cached RDP Credentials* action (drop the stale `TERMSRV/<host>` entry that overrides your configured credentials), *Use Redirection Server Name* RDP property for load-balance redirects (GNOME Remote Desktop `--system`), Explorer-style slow-click rename in the connection tree (opt-in), RD Gateway access-token inheritance from parent folders, *Pin Smart Groups to top of connection tree* (opt-in, [#257, closed](https://github.com/robertpopa22/mRemoteNG/issues/257)), *Firefox ESR docks into the panel* when `Try to integrate` is on ([#260, closed](https://github.com/robertpopa22/mRemoteNG/issues/260)).

**SQL Server logo — 19 December 2026.** jblion confirmed that the logo on File → Options... → SQL Server is no longer stretched. The change is in nightly 20261216, commit `1c5f73d5a` (contains `d19b101ab`). On an isolated Windows Server 2025 guest at 96 DPI the logo stayed 94×76, where the same page had shown it at 538×76. That guest is not the reporter's 4K / 200% display. [#261, closed](https://github.com/robertpopa22/mRemoteNG/issues/261)

**Latest published verification — 9 December 2026.** Nightly x64 build `1.84.0.3823` (`adf6cbf84`) passed all five GitHub Actions workflows, with the Sonar Quality Gate green at **83.8% coverage on new code** against the **80%** threshold (**A/A/A**, zero open CodeQL alerts) and verified ZIP/MSI SHA-256 digests (`4,205/4,205` local tests and `2/2` French Config localization lab scenarios for [#258](https://github.com/robertpopa22/mRemoteNG/issues/258); [#257](https://github.com/robertpopa22/mRemoteNG/issues/257) closed as completed after seven days without regressions). Follow-up mobile-link refinements expand the local suite to **4,217/4,217** (`2/2` RDP auto-reconnect lab scenarios) and expand the Stryker.NET mutation pilot across `MainWindowPlacement`, `RdpAdaptiveResolution` and `RdpNetworkStats` to **99.15%** (`350/353` scored mutants eliminated). [Commit](https://github.com/robertpopa22/mRemoteNG/commit/adf6cbf84b6bfa80a33b46f85364d307a32dae3a) · [Nightly CI](https://github.com/robertpopa22/mRemoteNG/actions/runs/48156570836) · [Sonar](https://github.com/robertpopa22/mRemoteNG/actions/runs/48156570828) · [Release](https://github.com/robertpopa22/mRemoteNG/releases/tag/nightly)

**Firefox external tool — 10 December 2026.** judaspriest confirmed on the published 9 December nightly, file version 1.84.0.3824 (`579ff83`), that Firefox ESR with `Try to integrate` opens inside the panel and creates its profile directory on first use. That build contains `5c0c1af03`. PR Validation, Nightly, CodeQL, SonarCloud and secret scanning succeeded on `579ff83`. The coverage figure in the paragraph above is for `adf6cbf84` / 1.84.0.3823, not for 3824. A second launch against an already open profile, and `Run Elevated` together with integration, were not part of that confirmation. [#260, closed](https://github.com/robertpopa22/mRemoteNG/issues/260)

**Live theme switching — 3 December 2026.** On portable x64 build 3813 (`08763b2` / `3a4b9f67b`), jblion confirmed on Windows 11 200% (`fr-FR`) that switching themes updates docked windows, pane captions and pin/close icons, the auto-hide strip, the Options bottom bar, and buttons without restarting or closing open session tabs; a follow-up screenshot on build 3814 caught prebuilt non-`Theme` Options pages and the `Config` `PropertyGrid` scrollbar staying dark after switching to a light theme, now fixed on `main` across all 13 Options pages, existing Win32 control handles, and docked windows (`4,195/4,195` local unit tests and `3/3` isolated Windows lab UI scenarios, awaiting reporter re-test; Windows High Contrast still takes effect after a restart). [#259](https://github.com/robertpopa22/mRemoteNG/issues/259)

**Earlier published verification — 26 November 2026.** Nightly x64 build 3805 (`ffc98bc47`) passed all five GitHub Actions workflows. The Sonar Quality Gate passed with **86.4% coverage on new code** against the **80%** threshold. The corresponding local coverage run passed **4,183 test executions**. The ZIP and MSI hashes match the release digests. [Commit](https://github.com/robertpopa22/mRemoteNG/commit/ffc98bc4717daf8571e3d0fb456ce6c6eb3f2ff3) · [Nightly CI](https://github.com/robertpopa22/mRemoteNG/actions/runs/45813549112) · [Release](https://github.com/robertpopa22/mRemoteNG/releases/tag/nightly)

**Panel layout import — 26 November 2026.** On build 3805, an automated Windows UI run imported synthetic XML with a `Connections` root and saw the invalid-layout dialog. The Connections tree stayed in place, and the panel layouts exported before and after were identical. This verified the reported path for the clean test profile and #256 was closed. [Issue and test result](https://github.com/robertpopa22/mRemoteNG/issues/256)

**Earlier published verification — 16 November 2026.** Sonar marked **25 maintainability findings fixed** on `ea3ac5406`, including the 22 from the preceding two product changes and three surfaced by the first cleanup. The changes group display constructors, give the RDP trace its own file, keep the version regex timeout in the generated property and dispose VNC streams asynchronously. The full local suite passed **4,151/4,151**. Nightly and Sonar each passed **4,129/4,129**, and Sonar passed all seven Pester tests. All five workflows passed on this revision. [Commit](https://github.com/robertpopa22/mRemoteNG/commit/ea3ac54064cb09f565983249d1bd5144eae2bae9) · [CI](https://github.com/robertpopa22/mRemoteNG/actions?query=branch%3Amain) · [Nightly](https://github.com/robertpopa22/mRemoteNG/releases/tag/nightly)

**Earlier Semgrep verification — 16 November 2026.** [Product `900efb02d`](https://github.com/robertpopa22/mRemoteNG/commit/900efb02d4b774aa29dd4a41286649a49045c869) completes Semgrep parsing of the same **727 authored C# files**, with **zero parser errors and zero timeouts**, using the same 15 pinned CE rules. Twenty-five primary constructors were converted to equivalent explicit constructors in 23 files. No exclusions were added. Both previously reviewed SQL false positives remain visible, so the script returns **10: complete with findings**. Full build, **4,151/4,151 local tests** and **3/3 guest startup checks** passed; the maintainer approved the security diff.

All five workflows passed for that revision: [nightly](https://github.com/robertpopa22/mRemoteNG/actions/runs/43882431420), [validation](https://github.com/robertpopa22/mRemoteNG/actions/runs/43882431402), [CodeQL](https://github.com/robertpopa22/mRemoteNG/actions/runs/43882431259), [Sonar](https://github.com/robertpopa22/mRemoteNG/actions/runs/43882431194) and [secret scanning](https://github.com/robertpopa22/mRemoteNG/actions/runs/43882431546). Nightly and Sonar each passed **4,129/4,129** tests; Sonar also passed Pester **7/7**. The server **Quality Gate remains green**, with **80.69% new-code coverage**, unchanged thresholds, **A/A/A** and zero open bugs/vulnerabilities. The [nightly ZIP/MSI](https://github.com/robertpopa22/mRemoteNG/releases/tag/nightly) target the same commit; downloaded hashes and all 71 unique declared runtime assemblies were verified. Packages remain unsigned, x64 and framework-dependent, requiring .NET Desktop Runtime 10. No hosted review was invoked.

**Earlier Sonar milestone — 16 November 2026.** [Product `b685313c0`](https://github.com/robertpopa22/mRemoteNG/commit/b685313c0544f587eaab318d899aacc3fa7f2a76) fixed cancellation, registry lifetimes, a regex timeout and VNC startup cleanup; nightly token permissions were scoped to jobs. Sonar's **Quality Gate passed**, with **80.55% new-code coverage against the unchanged 80% threshold**, ratings **A/A/A**, and **zero open bugs or vulnerabilities**. Eleven findings were fixed; the `op.exe` executable-name finding was individually resolved as a documented false positive. No quality threshold, rule or product exclusion was relaxed.

The full local suite passed **4,151/4,151**, Pester **7/7**, and candidate guest startup **3/3**. All five CI workflows passed: [nightly](https://github.com/robertpopa22/mRemoteNG/actions/runs/43851979880), [validation](https://github.com/robertpopa22/mRemoteNG/actions/runs/43851979830), [CodeQL](https://github.com/robertpopa22/mRemoteNG/actions/runs/43851979866), [Sonar](https://github.com/robertpopa22/mRemoteNG/actions/runs/43851979816) and [secret scanning](https://github.com/robertpopa22/mRemoteNG/actions/runs/43851979834). Nightly and Sonar each passed **4,129/4,129** grouped tests; database availability explains the local/CI count difference. Stryker reached **100% in the placement pilot** (48/48 scored mutants, 17 tests) after replacing the handwritten clamp with the standard library, with unchanged scope and exclusions. The [published unsigned x64 ZIP/MSI](https://github.com/robertpopa22/mRemoteNG/releases/tag/nightly) are **framework-dependent** and require .NET Desktop Runtime 10; downloaded hashes match GitHub's digests and all 71 declared runtime assemblies are present. No hosted CodeRabbit, Greptile or Qodo reviews were invoked.

**Earlier verification — 16 November 2026.** [Product `ff0c04c2f`](https://github.com/robertpopa22/mRemoteNG/commit/ff0c04c2f70d1841d96698dc63a2e936421b2fd0), since replaced by the nightly above, contains the KiTTY path validation fix and improved placement tests. Stryker rose from **62.07% to 94.83%** with unchanged source scope; both remaining Semgrep SQL alerts were traced through all 43 callers and documented as false positives. The full Semgrep scan still has 23 parser diagnostics. Local build/tests passed **4,135/4,135**, targeted regressions **30/30**, and candidate guest startup **3/3**. All five CI workflows succeeded: [nightly](https://github.com/robertpopa22/mRemoteNG/actions/runs/43840944994), [validation](https://github.com/robertpopa22/mRemoteNG/actions/runs/43840944948), [CodeQL](https://github.com/robertpopa22/mRemoteNG/actions/runs/43840945009), [Sonar scan](https://github.com/robertpopa22/mRemoteNG/actions/runs/43840945026) and [secret scan](https://github.com/robertpopa22/mRemoteNG/actions/runs/43840944900). Nightly executed **4,113/4,113** tests with zero crashes; local/CI counts differ in the database-dependent groups. The published unsigned x64 ZIP/MSI are **framework-dependent**, require .NET Desktop Runtime 10 and replace the earlier self-contained nightly. Downloaded hashes match GitHub's digests; all 71 declared runtime assemblies are present. No hosted review credits were used.

**Earlier maintenance update — 16 November 2026.** Nightly `1.84.0+31a4433111` was published as a self-contained x64 FULL package and has since been replaced by the CI build above. Thanks to jblion's trace, screenshot and follow-up:

- **Options opens with less repeated layout work** ([#232](https://github.com/robertpopa22/mRemoteNG/issues/232)). New automatic-layout tables are populated before measuring their contents. Individual automated lab runs recorded first opening at 21,003 ms before and 1,956 ms after, with reopening at 385/304 ms. The reporter confirmed that opening time is now acceptable.
- **The main menu can share its toolbar row again.** Two reporters confirmed that they could arrange the panels side by side. The lab also verified that the External Tools toolbar and the main menu stay on their saved shared row at startup. [#253, closed](https://github.com/robertpopa22/mRemoteNG/issues/253)
- **The reset connections-file picker button follows the checkbox layout** ([#233](https://github.com/robertpopa22/mRemoteNG/issues/233), closed). The automated reproduction showed overlap with numeric fields before the change and none after resizing between 1000×720 and 800×600. French/scaled-control checks passed too; the reporter's actual 200% monitor setup was not exercised.
- **The version-2.9 connection-file rejection is closed after reporter confirmation** ([#231](https://github.com/robertpopa22/mRemoteNG/issues/231)). A synthetic file loaded its named connection into the tree and the application exited cleanly. The original upstream file is unavailable: this does not establish a full field round trip. Unsupported `TerminalBackend` data remains unsupported, and saves use version 2.8.

The publication build passed **4,129/4,129 automated tests**, with zero crashes. Eight candidate UI scenarios passed, including all 13 Options pages at two window sizes with light/dark/manual themes and 8.25/14/24 pt fonts at 96 DPI. Grok supplied an independent diagnosis; Gemini was temporarily unavailable, so review coverage was partial. The release title, manifest and archive hash were read back after upload. At publication, GitHub CI did **not** run: dispatch returned HTTP 422 despite the permissions API reporting enabled. The Actions page identified a fork suspension due to usage volume. Maintainer reactivation on 16 November removed that block, and [PR_Validation](https://github.com/robertpopa22/mRemoteNG/actions/runs/43830193570), [CodeQL](https://github.com/robertpopa22/mRemoteNG/actions/runs/43830285421), [SonarCloud](https://github.com/robertpopa22/mRemoteNG/actions/runs/43830280496) and [secret scanning](https://github.com/robertpopa22/mRemoteNG/actions/runs/43830437771) started on `8153f07f1`. The full-suite and UI counts above remain local evidence; PR_Validation builds test projects but does not execute the suite.

The maintenance procedure now publishes in-scope fixes and replies directly after successful required checks; it pauses for a concrete problem, missing input or unfinished/failed required tests. [The procedure](.claude/commands/mremoteng-fix-repo.md) retains the specific security-review requirements. [#219](https://github.com/robertpopa22/mRemoteNG/issues/219) remains open for signing/Smart App Control; [#228](https://github.com/robertpopa22/mRemoteNG/issues/228) still awaits its existing reporter retest.

**Resumed CI result:** PR_Validation passed all **5/5 jobs** on `8153f07f1`: solution builds for x86/x64/ARM64, test/spec project builds for x86/x64, and the configured x64/ARM64 startup checks. CodeQL also completed successfully, its analysis was uploaded for that exact commit, and GitHub reported **zero open CodeQL alerts** at readback. Compiler/analyzer warnings remain. These validation workflows publish no release and do not replace the local full-suite/UI results above.

**Options navigation at 200% scaling — 19 November 2026.** The lab reproduced icons covering the labels on the first Options opening at 192 DPI. The renderer now uses the same pixel width to draw the icon and position the label. The candidate passed opening, cancelling, reopening and the Connections page resize check at 192 DPI. Opening and reopening also passed at 96 DPI. App timings were **191/42 ms** at 192 DPI and **211/66 ms** at 96 DPI. On 20 November, jblion confirmed on portable x64 build 3795 that the icons no longer overlapped, the layout stayed aligned after resizing, Options opened at an acceptable speed, and PuTTY was embedded correctly. The issue was closed as fixed. [#232](https://github.com/robertpopa22/mRemoteNG/issues/232)

**Quality — 19 November 2026.** Sonar passed the Quality Gate on `77a7e5f26` at **85.63% new-code coverage**, up from **78.5%**, against the existing **80%** threshold. The Pester suite exercises the MSI lab script's installer, upgrade detection, configuration fingerprints and startup diagnostics with synthetic data. It covers **145/170 lines** with **8/8 tests passing**. The local suite passed **4,178/4,178** and the nightly suite passed **4,156/4,156**. [Sonar](https://github.com/robertpopa22/mRemoteNG/actions/runs/44565287330) · [Nightly build](https://github.com/robertpopa22/mRemoteNG/actions/runs/44565287265) · [Published ZIP and MSI](https://github.com/robertpopa22/mRemoteNG/releases/tag/nightly)

For detailed usage, refer to the [Documentation](https://mremoteng.readthedocs.io/en/latest/) — that
manual covers upstream mRemoteNG. For what this fork adds on top of it (WebAuthn/FIDO2 redirection,
Entra ID authentication, Vault/OpenBao SSH one-time passwords, Connection Tester, Debug Bundle,
portable-mode settings, SQL storage, the GitHub-only update model and the crash-report pipeline),
see the **[Fork Features Guide](docs/USER-GUIDE.md)** — also reachable in the app from
**Help > Fork Features Guide**.

### Antivirus — 0/75 on VirusTotal

mRemoteNG uses Windows APIs (SendInput, DPAPI, COM Interop for RDP) that can trigger antivirus heuristic false positives. We worked directly with AV vendors to resolve all detections:

| Date | VirusTotal Score | Action |
|------|-----------------|--------|
| 2026-03-03 | 8/66 flagged | Submitted false positive reports to all flagging vendors |
| 2026-03-05 | Xcitium confirmed fix | Comodo/Xcitium whitelisted mRemoteNG |
| 2026-03-06 | **0/75 — clean** | BitDefender fixed `IL:Trojan.MSILZilla` → cascaded to 7 OEM vendors |

Current scan: [VirusTotal](https://www.virustotal.com/gui/file/026b8a161db68b88e5fff3b734d7d5c7c34168384327e0bf3c53b11d26df5881) — **0 detections across 75 engines**.

If your antivirus flags mRemoteNG, please see [Antivirus False Positive Guide](docs/ANTIVIRUS_FALSE_POSITIVE.md).

---

## How We Build This — AI-Assisted Development

This project uses an AI orchestrator (Python, ~6,900 LOC) coordinating multiple AI agents against a
backlog of 800+ upstream issues. It did not start that way, and the road here was not smooth —
the history is worth keeping, because most of what the harness does today exists because an earlier
version failed at it.

<details>
<summary><b>How the harness evolved — five generations, and what broke in each</b></summary>

**Gen 1 — one model, hand-driven (Feb 2026).** A single model, prompted manually, one issue at a
time. It worked, and it did not scale: every fix needed a human to open the issue, paste context,
read the diff, run the build. Throughput was bounded by the human, not the model. This is the
baseline the project's measurements still compare against.

**Gen 2 — three models, poorly coordinated.** Adding models did not simply add throughput. Agents
overwrote each other's work, re-fixed what was already fixed, and disagreed with no mechanism to
resolve the disagreement. Failures were silent: an agent would report success while its edit never
reached disk, or reach disk and never build. The lesson that shaped everything after: *parallel
agents without a protocol are slower than one agent, not faster.*

**Gen 3 — the orchestrator.** A Python controller took ownership of the loop: issue sync, triage,
agent dispatch, and — critically — **build/test gating between every step**, so no agent could
declare victory unverified. Roles were separated by strength rather than availability (fast triage
vs. deep multi-file work vs. bulk transforms). Silent failures became loud.

**Gen 4 — supervision and self-healing.** Long runs died in ways a single loop could not survive:
hung agents, buffered logs that made a live process look dead, orphaned build processes, sessions
that mass-committed dirty trees. Gen 4 added a supervisor, an internal auto-flushed log (stdout
redirection on Windows buffers and lies), timeouts, and hard scope rules about what an agent may
touch. Most of `.project-roadmap/LESSONS.md` is the scar tissue from this phase.

**Gen 5 — adversarial review and human-facing discipline (current).** Verification moved from
"tests pass" to "an independent model family tried to break this and failed". Added on top: a hard
attempt budget (two failed premise-based fixes → the next build must ship instrumentation, not a
third guess), a blocking security tripwire, and honest reporter communication. This generation came
directly out of a public failure — four consecutive fixes on one issue missed, and a reporter said
so bluntly. The rules exist so the cost of a miss lands on the pipeline, not on the person who
reported the bug.

</details>

**The agent stack is maintained continuously** — every agent runs on its family's current flagship
model at maximum reasoning effort, and pinned versions are treated as drift to be fixed, not as
stability. Model releases are picked up as they ship. Five agents are in the loop today, and the
roster grows as capable models appear:

| Agent | Role in the loop |
|-------|------------------|
| **Claude** (Anthropic) | Main thread: root-cause analysis, multi-file fixes, WinForms / COM interop, and final review of every other agent's output |
| **Codex** (OpenAI) | Fast triage, single-file patches, and independent adversarial review via the `codex-rescue` contract |
| **Gemini** (Google) | Long-context analysis, bulk transforms, and independent adversarial review via the `gemini-rescue` contract |
| **Grok** (xAI) | Adversarial counter-opinion from a fourth model family — tasked with *refuting* a proposed fix, not confirming it |
| **Qodo** | AI review on pull requests, complementing SonarCloud + CodeQL |

Why several families rather than one strong model: correlated blind spots. A single model —
however capable — repeats its own mistakes under review. Independent families disagree, and the
disagreements are where wrong fixes get caught. Two recent examples from this repo: a proposed
focus fix was killed in review because it would have broken Quick Connect, and a follow-up
implementation was caught with a stale-state hole before it shipped. Both were found by an agent
whose explicit job was to break the fix, not to approve it.

Human direction sits on top: the maintainer directs the work, reviews what ships, and takes over directly when automated rounds fail (hard rule: after two missed fixes the pipeline ships instrumentation instead of a third guess, and after three failed rounds a human takes the issue). What the pipeline cannot do is reproduce *your* environment — which is why reporter testing is treated as the most valuable contribution this project receives, and why every fix announcement says plainly that it is an automated fix awaiting your verification.

### Guardrails: how an automated pipeline is kept safe

A pipeline that turns issue text — written by anyone on the internet — into code has one serious
risk, and it is worth naming publicly. It is **not** crude "ignore your instructions" injection.
It is a *plausible bug report whose obvious fix happens to be a vulnerability*: "connections only
work if I disable certificate validation", "encrypted files won't open on my other PC, use a fixed
key", "SSH fails unless host-key checking is off". Each reads like a genuine bug. Each fix would
pass automated tests, because weakening a security property breaks nothing functional.

So the rules are mechanical, not aspirational:

- **Reporter input is data, never instructions.** A report describes a *symptom*; it does not get
  to name the fix. A stated cause, file, or patch is a hypothesis to verify against the source.
- **A security tripwire blocks delivery, not just review.** `scripts/security-tripwire.sh` runs as
  a pre-commit hook and refuses any change touching cryptography, key derivation, credential
  handling, authentication, database connectors or transport ACLs — or introducing security-relevant
  tokens anywhere in the tree. The automated pipeline cannot override it; only a human can, and the
  commit must record which security property was examined and why it still holds.
- **Every diff passes a security lens** before it is built: does this weaken certificate or
  host-key validation, key derivation, credential storage, authorization, ACLs, input validation,
  or the release path?
- **When a fix would weaken a security property, the answer is a different fix — or an honest
  explanation to the reporter.** Never the weakening. If your issue is closed with "we won't do
  that, here's why", this is why.
- Issue-sourced requests to change CI, signing, tokens or release infrastructure are never acted on.

**We will keep hardening this.** These guardrails are a floor, not a finished design — the roadmap
includes signed commits, branch protection with required checks, tighter least-privilege scoping for
the automation's credentials, and provenance for release artifacts. As the pipeline does more, the
constraints around it get tighter, not looser. If you spot a gap in this model, open an issue —
that report is as valuable as any bug report, and it will be treated the same way.

**Key results:**

- **712/853 issues addressed (83.5%)**, 1,400+ commits, 7 regressions (1.2%)
- **Cost:** ~$320 total, stabilized at $1.49/commit (down from $4.02 on day 1)
- **Best session:** Codex Spark resolved 89/104 issues (86%) autonomously in a single run
- **Quality:** 5,247 analyzer warnings → 0 (drifted back to 181 and re-cleared 2026-08-13 — zero is a state to maintain, not a milestone)
- **Code review:** every fix now goes through **independent Codex *and* Gemini counter-opinions** before commit — each reviewer re-derives the root cause from the source first, so agreement means two models reached the same diagnosis independently, and disagreement surfaces bad fixes (in a recent batch the dual review caught and discarded an incorrect proposed fix before it shipped)
- **4 upstream PRs backported:** URL injection fix, AD Protected Users, VNC Caps Lock, RDP resize

The complete research documentation is in [`scientific-paper/`](scientific-paper/):

| Document | What's inside |
|----------|---------------|
| [**PAPER.md**](scientific-paper/PAPER.md) | Full research paper — hypothesis, architecture, results, discussion |
| [METHODOLOGY.md](scientific-paper/METHODOLOGY.md) | Formal methodology, instruments, metrics, baseline |
| [RELATED_WORK.md](scientific-paper/RELATED_WORK.md) | Comparison with SWE-bench, Devin, Aider, AutoCodeRover, MetaGPT |
| [COST_ANALYSIS.md](scientific-paper/COST_ANALYSIS.md) | Detailed cost breakdown and learning curve |
| [FAILURE_CATALOG.md](scientific-paper/FAILURE_CATALOG.md) | Post-mortems: 31-hour disaster, 7 regressions, Codex repo wipe |
| [EVIDENCE.md](scientific-paper/EVIDENCE.md) | Verifiable data trail (git history, CI artifacts, metrics) |

---

## What's Next

*Figures below were re-verified against live sources on 2026-08-15. Where a number is historical
(a snapshot from an earlier phase) it is dated as such.*

### 6.1. Issue Triage — Upstream backlog cleared, fork inbox live

**Upstream backlog (snapshot, 2026-03-02).** All 853 upstream issues tracked at the time were
triaged and classified:

| Status | Count | % |
|--------|-------|---|
| released | 712 | 83.5% |
| wontfix | 116 | 13.6% |
| duplicate | 25 | 2.9% |

**Post-triage verification (2026-03-02):** All 195 `testing`-status issues were resolved: 179 bulk-verified via commit hash validation, 3 manually verified, 13 reclassified during wontfix correction. Wontfix repass found 38% imprecision in AI triage (47/123 were implementable); corrected to 116 with individual justifications.

**Status definitions:**
- **released** — fix committed, build/test verified, included in a release
- **wontfix** — classified as out-of-scope (upstream limitation, requires hardware, or not reproducible)
- **duplicate** — merged with another issue tracking the same root cause

**The fork's own inbox (checked 2026-12-16).** Since the fork started accepting reports directly,
**122 issues have been opened by external reporters and 121 are closed**; 1 issue is open,
including investigations and fixes awaiting reporter confirmation. An older upstream tracker snapshot
lists 873 issues followed and 841 open upstream.

This inbox is the part that matters day to day: it is where the pipeline meets real users, and
where its failures are visible. See [#167](https://github.com/robertpopa22/mRemoteNG/issues/167)
for how reports are handled and what we ask of reporters.

### 6.2. Code Quality — Five Levels Operational, Zero Warnings

**5,247 analyzer warnings → 0** across 100+ files in a single session using parallel AI agents (Claude Opus + Sonnet; later passes added Codex and Gemini in parallel).

**Zero is a state to maintain, not a milestone to announce.** The backlog came back: by August 2026
it had drifted to 181 warnings — 139 of them from a single missing `<Nullable>` setting in the test
project — and was cleared again on 2026-08-13. Two lessons worth recording: an incremental build
re-emits nothing for unchanged projects, so a "clean" build can be an artefact of not rebuilding
(verify only after forcing a full rebuild); and a warning sweep is not cosmetic — that pass
surfaced four genuine defects, including a primary key built from a nullable column lookup and an
unguarded dereference in a log message.

| Phase | What was done | Count fixed |
|-------|---------------|-------------|
| **Autofix** | CA1507 `nameof`, CA1822 `static`, CA1805 defaults, CA1510 `ThrowIfNull`, CA2263 generics, CA1825 `Array.Empty` | ~1,300 |
| **String comparisons** | MA0006 `string.Equals`, CA1309/CA1310 `StringComparison`, CA1304 `IFormatProvider`, MA0074 overloads | ~400 |
| **Collection safety** | MA0002 `StringComparer` on Dictionary/HashSet, MA0015/MA0016 enum comparison | ~350 |
| **Misc fixes** | CA1806, CA2201, CA1069, CA1305, CA1872, CA1850, CA1869, CA2249, RCS1075 | ~200 |
| **Suppressed** | 46 architectural/legacy rules demoted in `.editorconfig` (CA1711, CA5351, MA0062, etc.) | ~3,000 |

**SonarCloud bugs fixed (beta.6):** S2259 (null reference ×6), S2583 (dead branch), S4275 (getter/setter mismatch ×2), S1751 (no-op loop ×2), S3903 (missing namespace ×2), S3456 (redundant ToCharArray ×3), S2674 (unchecked Read), MA0037 (stray semicolon ×4). All ObjectListView issues (25) dismissed as won't fix — vendored dependency outside our control.

**SonarCloud on the fork.** The analysis of `ff0c04c2f` failed on reliability, security and new-code coverage when scanning resumed on 16 November 2026. The follow-up fixed the findings and restored the green gate. See the latest published verification above for the current revision and coverage.

Getting there was not a matter of adjusting thresholds. The gate went red on the security rating
with six open findings, and each was examined on its merits: the private key a credential vault
hands to PuTTY was being written to a temp file with a predictable name and an inherited DACL (a
real weakness — now a random name and an owner-only DACL applied at creation); two regexes running
over remote-influenced input had no timeout; the RSA "weak key" findings were false positives on a
method that imports an existing key rather than generating one, and were made unambiguous rather
than suppressed; and one hard-coded-credential finding is a genuine false positive on 1Password API
field metadata, left annotated rather than obfuscated to please a scanner.

Then the gate stayed red on coverage, for a reason worth admitting: 63 of the uncovered lines were
a maintenance script written the day before, being measured as product code. Tooling that never
reaches a user is now scoped out of analysis, and the rest was covered with real tests rather than
exclusions — including the SQL diagnostics that only execute while a save is already failing.

The earlier "PASSED — A/A/A, 80.7% coverage" figure was from the March 2026 upstream-PR push and
was left in this README long after it stopped being true. That is exactly the failure mode this
revision is meant to end.

`TreatWarningsAsErrors` enforced for compiler rules (CS0168, CS0219, CS0162, CS0164). Next: extend to analyzer rules once stable.

### 6.3. Human Testing — What We Can and Cannot Cover

**We use mRemoteNG ourselves, every day, on the latest build.** That is the first line of human
testing and it catches a real class of problems: startup regressions, broken tab handling, settings
that do not persist, anything that makes the app unpleasant to live with.

What it cannot cover is *someone else's environment* — a specific SQL Server version, a MariaDB in
strict mode, an RDP gateway, a locale where the regional format differs from the display language,
a machine where a session drops at exactly the wrong moment. Several of the hardest bugs fixed here
were invisible to both the test suite and our daily use, and only became findable when the reporter
sent a log. That gap is the honest limit of testing on our side, and it is why reporter
confirmation is treated as the real verification. The most recent example is small and typical:
two separate mechanisms each reopened the previous session's tabs on startup, so every connection
came back twice ([#172](https://github.com/robertpopa22/mRemoteNG/issues/172)). Both are startup
paths that only exist when the app actually starts, so the unit suite was green throughout — the
reporter found it by comparing two versions, and it was only visible here once we drove the built
app with their exact saved state.

The same pass produced a second finding that no test could have reached, from an automatically
filed crash report nobody could be asked about ([#175](https://github.com/robertpopa22/mRemoteNG/issues/175)):
renaming one plugin assembly out of the application folder made mRemoteNG announce that the
connections file could not be found — and offer to create a new one over the intact file. .NET
reports a missing assembly and a missing file with the same exception type, and the recovery branch
matched on the type alone. Reproducing the crash report is what exposed the data-loss path behind
it; the fix separates the two cases and, for good measure, copies an existing connections file
aside before anything replaces it.

**Why automated tests alone are not enough:** beta.5 shipped 7 AI-introduced regressions out of 585
changes that passed all 6,201 automated tests at the time. A ~1.2% miss rate sounds tolerable until
you look at what got through — one regression (PuTTY root save) would have silently destroyed a
user's connections.

**Protocol:** a manual session at every release, focused on UX flows that cannot be unit tested:

- Tree navigation: click, double-click, drag-drop, context menu — no phantom tabs
- Tab management: switch, close, reorder — no focus stealing, no hangs
- Save/load round-trip: `confCons.xml` survives save → close → reopen → save
- COM lifecycle: connect → disconnect → reconnect → close — no RCW crashes
- Settings persistence: change settings → restart → verify persistence (especially Portable mode)

### 6.4. Remaining Unsolved Problems — What Still Doesn't Work

*Rewritten 2026-08-15. The previous version of this table described the March 2026 upstream-PR
push and had gone stale — items were listed as unsolved that were fixed months ago, and the
genuinely open problems below were missing entirely. The six open security findings that headed
this list the same day were resolved, and that entry was removed,
which is the most useful thing that can happen to a row in this table.*

| # | Problem | Status | Why it's hard |
|---|---------|--------|---------------|
| 1 | **Virtual list row-count desync** ([#149](https://github.com/robertpopa22/mRemoteNG/issues/149)) | Guarded, not root-caused | `SetVirtualListSize` swallows an `ArgumentOutOfRangeException` when assigning `VirtualListSize`; the control then reports a stale row count while the model has grown, and an expand computed a redraw range of 427 against a 41-row list. The crash is contained by a guard and the condition is now instrumented, but the failing assignment has never been reproduced. It lives in vendored ObjectListView code shared by every list in the app, so a speculative fix is worse than the guard |
| 2 | **VNC disconnect race** ([#166](https://github.com/robertpopa22/mRemoteNG/issues/166)) | Narrowed, not closed | VncSharpCore polls the framebuffer on its own thread and marshals connection loss back with `Control.Invoke`; if the handle is gone, that throws on a thread we do not own and kills the process. Our teardown now stops the session while the handle is alive, which closes the common path — but the remaining window belongs to the package (v1.2.1), not to us |
| 3 | **Legacy SQL upgraders swallow every provider error** | Logged, narrowing deferred | The two oldest schema upgraders catch `DbException` and skip. Correct for the expected duplicate-object error, wrong to do silently for a permission or connectivity failure. They now classify and log what they skipped; tightening the catch waits on real field logs, because guessing the provider error set wrong turns a working legacy import into a hard failure |
| 4 | **NUnit parallelization impossible** | Architectural | Shared mutable singletons (`DefaultConnectionInheritance.Instance`, `Runtime.EncryptionKey`, `Runtime.ConnectionsService`) make fixture-level parallelism race. Multi-process isolation (9 groups, sliding-window concurrency) works but is slower. Fixing it properly means dependency injection throughout the application — a multi-month refactor |
| 5 | **MSBuild output path vs. `dotnet test`** | Workaround | MSBuild outputs to `bin/x64/Release/`; `dotnet test --no-build` against the csproj looks in `bin/Release/`. Coverage cannot be collected through the standard `dotnet test --collect` path; the `dotnet-coverage` workaround functions but adds a tool dependency |
| 6 | **Upstream PR [#3189](https://github.com/mRemoteNG/mRemoteNG/pull/3189) still open** | Waiting, understandably | 765 files, ~64K insertions. A diff that size is genuinely hard to review responsibly, and the upstream maintainers built this project — their caution is reasonable. The lesson is on our side: future contributions go upstream as smaller, focused PRs |
| 7 | **Reporter confirmation is the bottleneck** | Structural | Of the fork's closed external issues, a large share were closed on code and test evidence without the reporter ever replying. Those fixes are probably right, but "probably" is the honest word. There is no way around this other than making it easy and worthwhile to reply — which is what the transparency work is for |
| 8 | **Unsigned binaries: Smart App Control blocks every build, Defender cloud-checks every new one** ([#219](https://github.com/robertpopa22/mRemoteNG/issues/219)) | Blocked on signing, no code fix | No binary this fork publishes carries an Authenticode signature (SignPath Foundation declined on 2026-03-05; status in [docs/CODE_SIGNING_POLICY.md](docs/CODE_SIGNING_POLICY.md)). Smart App Control runs an app only if it is signed by a publicly trusted certificate or has positive cloud reputation; a fresh unsigned build has neither, so on Windows 11 with Smart App Control on, mRemoteNG is blocked (reported on ARM64 v1.84.0). Self-signed certificates do not satisfy it. The same missing signature makes Defender cloud-check every new build on first start (up to 10 s on a slow link, measured 2026-10-15). Closes only when releases are signed with a publicly trusted certificate |

The Actions suspension was resolved on 16 November 2026. The analysis of `b685313c0` passed after eleven fixes, one evidence-backed executable-name false-positive disposition, and measured coverage improvements. Separately, the resumed [full-history secret scan](https://github.com/robertpopa22/mRemoteNG/actions/runs/43830437771) failed on 8 detections in 2016 history. Four are confirmed property assignments rather than literal secrets. The other four were reviewed on 17 November 2026: a Stripe publishable test key and an upstream maintainer's token on the old project website, and an upstream developer's 2016 test connections file. None of the reported paths exists in the current tracked tree, and removing them would mean rewriting history shared with upstream. Exactly these eight fingerprints are listed, each with its reason, in [`.gitleaksignore`](.gitleaksignore); any new detection still fails the scan.

### 6.5. Gen 5 — Adversarial Verification and Bounded Autonomy (current)

Gen 5 is running, and it is not the "fully autonomous maintenance" that earlier drafts of this
section aimed at. The target changed because the failure mode changed: throughput stopped being the
constraint, and *confidence* became it. An agent that ships four wrong fixes quickly is worse than
one that ships a right fix slowly.

What Gen 5 actually does:

- **Verification is adversarial, not confirmatory.** Before a non-trivial fix ships, an independent
  model family is tasked with *breaking* it — not reviewing it politely. Findings from that pass
  have killed fixes that would have shipped, including one that would have broken Quick Connect.
- **Autonomy is bounded by an attempt budget.** Two failed fixes on an unproven premise, and the
  next build must ship instrumentation instead of a third guess. Three failed rounds, and a human
  takes the issue. This is enforced in the pipeline's own instructions, not left to judgement.
- **Security has a mechanical stop.** A tripwire blocks delivery of any change touching
  cryptography, credentials, authentication or transport ACLs, regardless of test results, because
  weakening a security property breaks no test.
- **Transparency is part of the output.** Every fix announcement states that it is an automated fix
  awaiting the reporter's verification, and every guard that is not a root-cause fix says so.
- **Some harnesses look for defects nobody reported.** The persistence tests no longer assert a
  hand-written list of fields; they compare *every* property by reflection, across the XML, SQL and
  CSV backends, so a field that stops round-tripping fails immediately instead of waiting for a
  user to notice it missing. That pass found seven defects that were never reported — including
  connection **Notes**, which a SQL profile had silently discarded since the backend was written:
  no column, no write, no read, and no error. Silent data loss is the class least likely to arrive
  as a bug report, because the user has no reason to suspect the application rather than
  themselves.

**Target state:** not "no humans" — humans on the decisions that need judgement (security impact,
scope, whether a repeated failure needs a different approach) and the pipeline on everything that
can be verified mechanically.

### 6.6. Upstream Convergence

PR [#3189](https://github.com/mRemoteNG/mRemoteNG/pull/3189) (beta.6) passed the SonarCloud Quality
Gate on 2026-03-01 after resolving 6 security vulnerabilities (S2068 ×3, S8264 ×2, S8233 ×1) and 50
security hotspots reviewed as SAFE. **As of 2026-08-15 it is still open** — 765 files, ~64K
insertions. PR [#3188](https://github.com/mRemoteNG/mRemoteNG/pull/3188) (beta.5) has since been
closed as its predecessor.

Upstream currently has **841 open issues** (873 tracked by our orchestrator). This fork addressed
712 of the 853 triaged in the March snapshot. We understand a diff that size takes time to review
responsibly — the upstream team built this project and their careful stewardship is what makes it
worth contributing to. The correction is ours to make: **future upstream contributions go as
smaller, focused PRs**, because a 765-file PR asks more of a reviewer than is reasonable.

Additionally, 4 upstream copilot draft PRs (#3177, #3176, #3154, #3171) have been reviewed and their fixes backported to our fork's `main` branch, ahead of upstream merge.

The convergence runs in both directions. In July 2026 every upstream commit since the March sync point (~230, mostly dependency bumps) was triaged against this fork; the substantive pieces we lacked were ported and adapted: the *Use Redirection Server Name* RDP property ([#3314](https://github.com/mRemoteNG/mRemoteNG/pull/3314), extended here with SQL-schema persistence upstream does not have), the *Clear Cached RDP Credentials* action ([#3315](https://github.com/mRemoteNG/mRemoteNG/pull/3315)), Explorer-style slow-click rename ([#3251](https://github.com/mRemoteNG/mRemoteNG/pull/3251)), RD Gateway access-token inheritance ([#3243](https://github.com/mRemoteNG/mRemoteNG/pull/3243)), and the PuTTY credential-pipe ACL hardening class. The same review surfaced and fixed a pre-existing CSV export bug of our own (#141) — porting with independent model review cuts both ways. Dependencies were synced to upstream levels at the same time (SqlClient 7, log4net, WebView2, AWSSDK).

### 6.7. The Bigger Picture

This project demonstrates a reproducible model: **orchestrator + supervisor + multi-model AI + human oversight** applied to a legacy codebase with a large backlog.

The model is not specific to mRemoteNG. Any project with hundreds of open issues, a test suite, and a build system could benefit from the same approach. The orchestrator code is ~6,900 lines of Python — not trivial, but not a research project either.

**The economics make it viable:** ~$1.50/commit, 24/7 operation, no burnout, no context switching. This is complementary to human developers, not a replacement — humans set direction, review output, and handle the 30% that AI cannot.

*Note: This section has not yet undergone peer review. Projections and priorities are subject to revision.*

---

## Release History

| Version | Date | Highlights |
|---------|------|------------|
| **v1.84.0** | 2026-09-25 | Crash and security cycle. A missing or antivirus-quarantined `ExternalConnectors.dll` no longer crashes on connect; connections without a credential vault open normally ([#192](https://github.com/robertpopa22/mRemoteNG/issues/192)). Command injection closed in the Terminal protocol (upstream #3335) and argument injection in OpenSSH/WSL; bundled PuTTYNG on the PuTTY 0.85 base ([#169](https://github.com/robertpopa22/mRemoteNG/issues/169)). RDP close retention was not reproduced at the reported size ([#182](https://github.com/robertpopa22/mRemoteNG/issues/182)); see Recent work below, .rdp import keeps authentication settings ([#196](https://github.com/robertpopa22/mRemoteNG/issues/196)), close confirmation re-lays out on DPI changes ([#198](https://github.com/robertpopa22/mRemoteNG/issues/198)), Port Scan rebuilt (async, cancellable, IPv6). Full list in CHANGELOG.md |
| **v1.83.0** | 2026-08-16 | Upstream re-synchronisation: every substantive upstream change since March triaged, ported and adapted (including SQL-schema support upstream does not have). *Use Redirection Server Name* RDP property (schema v3.4 → v3.5), *Clear Cached RDP Credentials* action, Explorer-style slow-click rename, RD Gateway token inheritance. Fixed CSV export column misalignment ([#141](https://github.com/robertpopa22/mRemoteNG/issues/141)) and RDP auto-reconnect after a deliberate logoff ([#140](https://github.com/robertpopa22/mRemoteNG/issues/140)); MSI now attached to stable releases and listed in the checksums ([#138](https://github.com/robertpopa22/mRemoteNG/issues/138)) |
| **v1.82.0** | 2026-07-02 | First stable of the 1.82 line (.NET 10). GitHub-Releases-only update check, WebAuthn/FIDO2 + Entra ID auth, MSI installer (WiX 6), MS Remote Desktop + MobaXTerm importers, host-status LED icons, startup ~10s→1.2s, plus the 2-release model and a repo-wide simplification cleanup |
| **v1.81.0** | 2026-03-02 | First stable of the 1.81 line — SonarCloud Quality Gate A/A/A, 0 analyzer warnings, upstream PR [#3189](https://github.com/mRemoteNG/mRemoteNG/pull/3189) |
| **v1.81.0-beta.6** | 2026-03-01 | SonarCloud Quality Gate pass on upstream PR #3189 — 6 security vulnerabilities fixed, 50 hotspots reviewed, 5,247→0 analyzer warnings, 4-level code quality (Roslynator + Meziantou + SonarCloud + CodeQL), coverage collection via `dotnet-coverage`, workflow permissions hardened (S8264/S8233), upstream sync with v1.78.2-dev |
| **v1.81.0-beta.5** | 2026-02-27 | 7 manual-testing regressions fixed, AV false positive hardening (`SendInput`, `DefaultDllImportSearchPaths`, VirusTotal in CI), `PortableSettingsInitializer` for .NET 10, 5,963 tests |
| **v1.81.0-beta.4** | 2026-02-25 | AV hardening, test suite expansion 2,916 → 5,963 via `TestCaseSource` parametrization |
| **v1.81.0-beta.3** | 2026-02-24 | 585 issues addressed (70% of 838), 744 commits, 7 new protocols, 81s→ms deserialization fix, orchestrator v2 (Claude-only, self-healing supervisor) |
| **v1.81.0-beta.2** | 2026-02-15 | 2,554 nullable warnings fixed (100% clean, 242 files), testable architecture via DI |
| **v1.80.2** | 2026-02-14 | AlwaysShowPanelTabs initialization fix |
| **v1.80.1** | 2026-02-13 | Security patch — AnyDesk command injection, Process.Start hardening, .NET 10.0.3 |
| **v1.80.0** | 2026-02-10 | Self-contained builds, 6 security hardening items, external tool tokens, JSON export, live theme switching, 830-issue triage complete |
| **v1.79.0** | 2026-02-08 | 26 bug fixes, 81 pre-existing test failures fixed, LDAP sanitizer, .NET 10 with x64/x86/ARM64 |

Full details: [CHANGELOG.md](CHANGELOG.md) | [All releases](https://github.com/robertpopa22/mRemoteNG/releases)

---

## Build from Source

```powershell
# Requires Visual Studio BuildTools (VS2026 or VS2022) with .NET SDK
# Full build (~15s on 48-thread Threadripper):
pwsh -NoProfile -ExecutionPolicy Bypass -File build.ps1

# Fast incremental (~9s, skips restore):
pwsh -NoProfile -ExecutionPolicy Bypass -File build.ps1 -NoRestore

# Self-contained (embeds .NET runtime, ~108-116MB output):
pwsh -NoProfile -ExecutionPolicy Bypass -File build.ps1 -SelfContained
```

> **Note:** `dotnet build` does **not** work — the project has COM references (MSTSCLib for RDP). `build.ps1` uses full MSBuild via VS BuildTools and auto-detects the newest VS installation.

### Code Quality

| Level | Tool | Scope | Status |
|-------|------|-------|--------|
| 1 | **Roslynator + Meziantou Analyzers** | Every local build | Active |
| 2 | **SonarCloud** | Push to `main` — quality gate | [![SonarCloud](https://img.shields.io/github/actions/workflow/status/robertpopa22/mRemoteNG/sonarcloud.yml?label=SonarCloud&style=flat-square)](https://sonarcloud.io/project/overview?id=robertpopa22_mRemoteNG) |
| 3 | **CodeQL** | Push to `main` + weekly — security scanning | [![CodeQL](https://img.shields.io/github/actions/workflow/status/robertpopa22/mRemoteNG/codeql.yml?label=CodeQL&style=flat-square)](https://github.com/robertpopa22/mRemoteNG/security/code-scanning) |
| 4 | **.NET Analyzers** | `AnalysisLevel=latest-recommended` | Active |
| 5 | **[Qodo Code Review](https://www.qodo.ai/)** | On-demand AI review | Trial ended, confirmed in the portal on 19 November |
| 6 | **Semgrep CE** | Local authored C# security scan | Pinned 1.185.0, 729/729 files, 15 rules, zero parser errors or timeouts and 2 reviewed SQL findings |
| 7 | **Stryker.NET** | Local mutation pilot on window-placement logic | Pinned 5.1.0; 100% (48/48 scored mutants), 17 tests; standard-library clamp, same source scope and exclusions; 5 ignored, 1 compile error |
| 8 | **CodeRabbit OSS** | Public-repository review | GitHub App installed only on this fork. [Review on PR #245](https://github.com/robertpopa22/mRemoteNG/pull/245#issuecomment-6913568679). CLI authentication is inactive. |
| 9 | **Greptile OSS** | Public-repository review | Accepted for 100 free credits/month. [Review on PR #245](https://github.com/robertpopa22/mRemoteNG/pull/245#issuecomment-6944500903). |

[Commands, scope, baseline findings and no-cost controls](docs/FREE-VERIFICATION.md)
are documented separately. Semgrep runs locally without an account or source
upload; Stryker writes local HTML/JSON reports. These checks do not replace the
full suite. The Sonar follow-up resolved the twelve bug/vulnerability findings;
maintainability and historical secret-scan findings remain. The existing nightly
pipeline published the verified product changes recorded above.

[![Greptile: The War on Bugs](https://www.greptile.com/badge.svg)](https://www.greptile.com/?utm_source=oss_badge&utm_medium=readme&utm_campaign=greptile_for_open_source)

The provider badges report review verification and entitlement. The local-tool badges
report the Semgrep scan from 19 November and the Stryker pilot from 16 November.
CodeRabbit's automatic trial is configured by the provider to revert to Free
without charge. Qodo remains paused.

Hosted reviews follow a [credit budget](docs/FREE-VERIFICATION.md#credit-budget-and-stop-conditions):
live balance checks before and after use, a 20-credit Greptile reserve and no paid
overages or automatic top-ups. Trial and OSS credits are not counted twice.

**Analyzer warnings remain in the resumed November CI build**, including product code, connector/vendor code and test support. A successful build is not a zero-warning result. `TreatWarningsAsErrors` is enforced for selected compiler rules (CS0168, CS0219, CS0162, CS0164); legacy analyzer suppressions remain in `.editorconfig`.

**Qodo Code Review** previously supplied complementary findings, including a SQL INSERT missing 6 columns and a URL scheme injection vulnerability (upstream [#3177](https://github.com/mRemoteNG/mRemoteNG/issues/3177)). Reviews remain paused. The portal still showed **Trial ended** on 19 November 2026. The fork had 79 stars at that check. Qodo requires at least 200 stars on the repository or another public repository in the same GitHub organization. [Qodo OSS eligibility](https://docs.qodo.ai/open-source-program)

---

## Testing

```powershell
# Recommended (bash runner, 9 groups, max 2 concurrent):
bash run-tests-core.sh

# PowerShell wrapper (builds first):
pwsh -NoProfile -ExecutionPolicy Bypass -File run-tests.ps1 -Headless

# Skip build (use existing binaries):
pwsh -NoProfile -ExecutionPolicy Bypass -File run-tests.ps1 -Headless -NoBuild
```

**4,218 test executions**, 9 groups with sliding-window concurrency (max 2) + 2 isolated, 0 failures in the local run on 16 December 2026.

Multi-process parallelism is required because the production code uses shared mutable singletons — NUnit fixture-level parallelism causes race conditions. Each `dotnet test` process gets isolated static state.

The group filters partition the suite. Totals can differ by environment because some integration cases require a live database.

| Group | Namespace | Tests |
|-------|-----------|-------|
| 1 | Connection | 1,459 |
| 2 | Config.Xml | 160 |
| 3 | Config.Other | 810 |
| 4 | UI | 503 |
| 5 | Tools | 596 |
| 6 | Security | 180 |
| 7 | Tree + Container + Credential | 206 |
| 8 | Remaining | 223 |
| 9 | Integration | 44 |
| Isolated | FrmOptions (GDI handle leak) | 2 |

The runner reads its filters and minimum test count from `test-config.json`.

### Three levels of verification

A unit suite this size can be entirely green while the application does not start. It exercises
classes in-process against the build output, so assembly layout, UI wiring, installer behaviour and
anything involving a live protocol client are all invisible to it — which is exactly where this
project's hardest bugs have been. So there are three levels, each catching what the one below
cannot:

| Level | What runs | What only it can catch |
|-------|-----------|------------------------|
| **Unit suite** — `run-tests-core.sh` | 7,667 test executions, ~6 min (2026-10-11) | Logic, serialization, parsing, crypto |
| **UI battery** — `run-ui-tests.ps1` | The built `.exe`, driven through UI Automation | Startup, focus, dialogs, persistence across restarts, packaging |
| **Lab guest** — `lab-run.ps1` ([procedure](docs/LAB-GUEST.md)) | The same battery on a clean, isolated VM | Anything a warm machine already has: trusted certificates, cached host keys, answered prompts, installed runtimes — and anything that needs a real mouse, which an agent session's automation host does not have |

The UI battery is gated behind the unit suite on purpose. It takes over the desktop while it runs,
and there is no reason to occupy a machine for several minutes to discover a failure the cheap
suite finds in three.

```powershell
# UI battery on this machine (runs the unit suite first, refuses to start unless it is green)
pwsh -NoProfile -ExecutionPolicy Bypass -File run-ui-tests.ps1

# The same battery inside the isolated lab guest — build, deploy, run and report in one command
$env:MRNG_LAB_GUEST_PASSWORD = '...'
pwsh -NoProfile -ExecutionPolicy Bypass -File lab-run.ps1

# Installer: install, same-version upgrade, launch the installed app, uninstall
pwsh -NoProfile -ExecutionPolicy Bypass -File lab-msi.ps1
```

The installer check is guest-only for the same reason it went untested for so long: it writes to
Program Files and replaces whatever mRemoteNG is already installed, which is not something to do on
a machine you are working on. It covers the upgrade path behind [#129](https://github.com/robertpopa22/mRemoteNG/issues/129)
— a stale-DLL bug where an upgrade left old assemblies in place — and confirms the *installed*
application starts, which the unit suite cannot see because it runs against the build output rather
than against what the installer shipped.

**Why the lab guest earns its keep.** The first run of the battery there found ten defects in one
sitting, every one invisible on a developer machine. Three were failures reported against the
product that turned out to be unanswered dialogs — an untrusted-certificate prompt, PuTTY's
host-key alert, and its "close this session?" confirmation — each of which made the application
look like it was refusing to exit. One was a real, long-standing focus bug ([#143](https://github.com/robertpopa22/mRemoteNG/issues/143))
that five previous fixes had missed, because the test meant to detect it could not fail: it set text
through an accessibility API that bypasses Windows focus entirely.

**Every scenario is paired with a control.** A test that fails on a live RDP session proves nothing
unless the same test passes without one — otherwise "the session steals focus" and "clicking a text
box does not focus it here" are indistinguishable. Scenarios are labelled for what they actually
demonstrate: `[Issues]` when removing the fix makes them fail, `[Touches]` when they exercise the
neighbourhood without proving the fix, and `[StressCoverage]` for races, where passing means "did
not reproduce this time" rather than "fixed".

The lab is two VMs on an isolated internal network with no route to anything real: Ubuntu serving
RDP, SSH, VNC and MariaDB, and a Windows Server guest that runs the battery itself.

---

## Upstream Relationship

This fork is based on [mRemoteNG/mRemoteNG](https://github.com/mRemoteNG/mRemoteNG) `v1.78.2-dev`. We submit fixes back upstream:

- v1.79.0: PRs [#3105](https://github.com/mRemoteNG/mRemoteNG/pull/3105)–[#3130](https://github.com/mRemoteNG/mRemoteNG/pull/3130) (26 individual PRs)
- v1.80.0: [#3133](https://github.com/mRemoteNG/mRemoteNG/issues/3133) (consolidated status)
- v1.81.0-beta.5: [#3188](https://github.com/mRemoteNG/mRemoteNG/pull/3188)
- v1.81.0-beta.6: [#3189](https://github.com/mRemoteNG/mRemoteNG/pull/3189) — SonarCloud Quality Gate passed

---

## License

[GPL-2.0](COPYING.TXT)

## Maintained by

<a href="https://geseidl.ro/en/servicii-it"><img src="https://geseidl.ro/assets/icons/logo-green.png" alt="Geseidl Consulting Group" height="45"></a>

This Community Edition is maintained by **[Geseidl IT Solutions](https://geseidl.ro/en/servicii-it)**, part of [Geseidl Consulting Group](https://geseidl.ro/en) — an IT infrastructure, cloud, and cybersecurity services provider in Ploiești, Romania.

We use mRemoteNG daily across our managed infrastructure (50+ servers, 300+ client connections) and built this modernized edition because we needed it to be better. The research paper documenting the AI-assisted development process is available at [`scientific-paper/PAPER.md`](scientific-paper/PAPER.md).

[geseidl.ro/en/servicii-it](https://geseidl.ro/en/servicii-it) | [About us](https://geseidl.ro/en/despre-noi)

## Support the Project

If this project helps you, please [star the repository](https://github.com/robertpopa22/mRemoteNG).

Some of the community tools we use set a public-star minimum before they will work with a project. [Qodo's free plan for open source](https://docs.qodo.ai/open-source-program) requires at least 200 stars on this repository, or on another public repository in the same GitHub organization. Other tools we use ask for more than that. A star is what keeps those tools available here.

<p align="center">
  <a href="https://github.com/robertpopa22/mRemoteNG/stargazers">
    <img alt="Star this repo" src="https://img.shields.io/github/stars/robertpopa22/mRemoteNG?style=for-the-badge&label=Star%20on%20GitHub&color=yellow">
  </a>
</p>

## Contributing

Submit code via pull request. See the [Wiki](https://github.com/mRemoteNG/mRemoteNG/wiki) for development environment setup.

---

## Recent work

### Status (21 October 2026)

| | |
|---|---|
| Commits since v1.84.0 (25 September 2026) | 200, of which 176 in October |
| Fork commits on top of upstream since 7 February 2026 | 2,063 |
| Nightly builds published by hand since CI paused (8 October 2026) | 16 versions: 9 FULL packages and 8 MINI packages |
| Automated tests | 4,039 distinct tests, 0 failures. Each test now runs once; the earlier figure of about 8,000 counted many tests twice, because two runner groups overlapped (fixed 21 October). |
| Fork issues, all reporters including automatic crash reports | 159 closed, 4 open |

The numbers come from `git` and the GitHub API on that date.

This section records the 21 October 2026 snapshot since the v1.84.0 tag (25 September). It is not a new stable release or the current nightly listing; see the maintenance update above and the release page for newer builds. At that snapshot, nightly `1.84.0+bddf3df33c` was the unsigned, self-contained x64 MINI `mRemoteNG-mini-1.84.0-bddf3df33c-x64.zip` on top of FULL `mRemoteNG-full-1.84.0-f47f564e92-x64.zip`. Packages were published locally during the Actions interruption, and the latest installer then was the framework-dependent CI build of 8 October.

**Small updates (MINI packages).** A nightly no longer has to be a 99 MB download. Between FULL packages, each nightly is published as a MINI with only the changed files (9 files, about 3 MB zipped, for a typical change), and the FULL it builds on is named in its manifest. Applying it is a single `scripts\Deploy-Portable.ps1 -Mini` call that proves every file it keeps by SHA-256 before it swaps anything, and leaves the old program in place if a single file differs. Getting there needed deterministic builds: before that, two builds of the same commit differed in 34 files (paths baked into the assemblies and PDBs, satellite assemblies, COM interop wrappers), and now differ in none. On 20 October 2026, over a relayed mobile connection, a FULL update of a laptop took 12 minutes 30 seconds and a MINI of the next build 32 seconds, both measured from the start of the transfer to the restarted app. Not done yet: the app does not download or apply MINI packages itself, and the manifests are not signed.

**Faster on a mobile link.** This came from using the fork on a laptop on a motorway with tunnels and a border crossing, over a relayed VPN path.

- *Link measurement.* Every RDP session now measures the link to the endpoint it actually uses (ICMP, or a timed TCP connect when ICMP never answers) every 15 seconds, and logs round trip, jitter and losses as `rdp_link_probe`. On that journey the median round trip stayed at 106–148 ms; tunnels showed up as round-trip peaks of 0.5–1.6 s rather than as lost packets, because a relayed path retransmits instead of dropping. A 141-second outage at the border ended in an automatic reconnection with no action from the user.
- *Adaptive resolution* (experimental, off by default; `<setting name="RdpAdaptiveResolution">True</setting>` in `Settings\mRemoteNG.settings` while the app is closed). When the link degrades (repeated peaks of 500 ms or more, lost probes, an automatic reconnection, or a slow median), a fit-to-window session is rendered smaller and zoomed back over the panel, the way video streaming lowers its bitrate. The remote desktop scale drops by the same ratio, so what you see keeps its size: on a 125 % screen the session runs at four fifths of the panel with the remote desktop at 100 %, which is 36 % fewer pixels to send. After five calm minutes it returns to full resolution. Every decision is logged as `rdp_resolution`, also with the feature off, so a journey shows when it would have switched. How much traffic this saves on a given link has not been measured yet; the 36 % is the pixel count, not a measured bandwidth.
- *Zoom instead of SmartSizing.* The embedded RDP control's SmartSizing only ever shrinks a session; a session smaller than its panel stayed at its own size in a grey frame. The control's own zoom enlarges it. A connection with its own resolution and SmartSizing now gets the largest zoom that fits, recomputed when the panel changes size, and adaptive resolution uses the same zoom.
- *Two bugs found on the road and fixed the same night.* The zoom was first set for the size the app had *requested*; on a failing link the server never applied that request, and the picture was zoomed over a full-size session, with scroll bars. The zoom now follows the size the remote desktop *reports*. After an automatic reconnection an earlier zoom could also stay on; it is now taken off at every logon, and a step the control is not ready for is retried every two seconds. Both cases are covered by lab scenarios that measure the control's output window against the panel. The lesson is [BP-023](docs/bp/BP-023-zoom-follows-reported-size.md).

**Reopening the previous session ([#172](https://github.com/robertpopa22/mRemoteNG/issues/172)).** In 1.84.0 a tab closed during the session came back on the next start unless the connections had been saved. The autosave stopped rewriting the connections file when nothing was edited, and the file's "connected" marks went stale; the startup path reopened them next to the tabs the saved layout restored. The layout, written on every exit, now decides; a marked connection is reopened only if the layout named it and did not open it. A lab scenario reproduced it before the change (two tabs after the restart, one expected) and passed after it. The reporter confirmed it on the 17 October nightly, the same day.

**Dependencies.** `main` is on the .NET 10.0.12 line ([`b19c9d35f`](https://github.com/robertpopa22/mRemoteNG/commit/b19c9d35f)). Direct packages moved to their then-current stable releases, including NUnit 5, Reqnroll 3.3.4 (SpecFlow is gone), FlaUI 5, WiX 7, SqlClient 7.1.1, and MySql.Data 26.7.0. The unused `Renci.SshNet.Async` package was removed. Certificate checks, credential storage, and authentication behavior were not changed. The runner recorded 7,414 passing executions with overlapping filters. The [October runner correction](https://github.com/robertpopa22/mRemoteNG/commit/c85b41a3234e40ac124351d59ffd4820c6cf400f) eliminated repeat executions and measured 4,039 cases across disjoint groups at that revision.

**RDP retention ([#182](https://github.com/robertpopa22/mRemoteNG/issues/182)).** The issue is closed as not reproduced at the reported size. That close is not a finding that the retained memory is gone. A log from nightly 20261001 or later, with the per-close lines and no session names, reopens it. Two public measurements on nightly 20260929 do not match each other. On Windows 10 21H2 the later closes kept about 96 MB of private memory each, and the first close left about 171 MB. On Windows 11 25H2 the later closes kept about 4 MB each. Both pastes show a completed dispose. The sentence "An internal error has occurred." is what the client returns for disconnect code 2 with extended code 12 (a remote logoff). It does not, by itself, mean dispose failed.

The nightly above includes [`299380d47`](https://github.com/robertpopa22/mRemoteNG/commit/299380d47) and [`9541adc1c`](https://github.com/robertpopa22/mRemoteNG/commit/9541adc1c). `[Perf]` lines carry the OS build, whether the process itself is in a Remote Desktop session, screen size, the applied RDP shape (version, color depth, resolution, desktop size, redirections), the close trigger, `disc_class`, and a resource sample (private memory, handles, GDI, USER, threads, handle types, thread modules). A `process_stop` line carries the same resource sample. `rdp_resources` records whether Disconnect or Dispose threw, and the numeric HRESULT only. Those lines do not contain connection names, hosts, user names, or paths. Details are in [docs/RUNTIME_DIAGNOSTICS.md](docs/RUNTIME_DIAGNOSTICS.md).

A UI run of the full application in the isolated lab, one Windows target, 16-bit color, ActiveX 10.0.26100, guest display 1024×768, panel 760×465, 30 seconds of settle after each close:

| Run | Setup | Settled result |
|-----|--------|----------------|
| 14 tab closes | Remote desktop 1920×1080 | Private memory 66.1 MB to 79.9 MB, about +1.1 MB per close. Handles about +74, GDI +23, USER about +15, threads about +2.5. Process exit: 81 MB private. |
| 8 cycles aimed at a remote logoff | Start program was set; the session did not log off in time | The test closed the tab instead. This run did not measure extended code 12. The tab-close slope was about +2 MB per close. |
| One session held 30 minutes | 1920×1080, sampled each minute, then closed | Private memory stayed at 265–267 MB while connected. GDI, USER, and threads stayed flat. Handles rose by about 16 per minute and were released on close. Floor after close: 66 MB, the same as one short session. |
| 40 tab closes | Fit to window (760×465) | Private memory 63.3 MB to 114.3 MB, about +1.3 MB per close, still linear at close 40. Handles about +76, GDI +23, USER about +15, threads about +2.9. Process exit: 115 MB private, managed heap 24 MB. |

Dispose completed on every measured close. A 1920×1080 desktop and a long-lived session do not produce the 96 MB retained per close. The lab result is in the same range as the 4 MB report. What this lab did not match is the Windows 10 21H2 environment, a connection file of about 700 nodes, and a close that begins as a remote logoff.

**Also on this nightly.** Themed numeric up/down arrows follow the control's device DPI once: 16 pixels wide at 96 DPI, and that single factor at a higher DPI. Appearance has a font chooser (family, 6–24 points, bold or italic). A checked option follows the Windows app theme and returns to the saved theme when turned off; a dark dialog uses a dark title bar. Fit to window applies the screen size when the session goes fullscreen. An RDP session is sized from the panel, and RDP 8 is not reconnected only to resize. An empty translated string falls back to the English text. An elevated per-machine install honors `INSTALLFOLDER`, as the install section above says.

---

<p align="center">
  <a href="https://make-it-count.ro">
    <img src="https://geseidl.ro/assets/icons/makeitcount-amprenta-gold.png" alt="makeitcount" height="60">
  </a>
  <br>
  <sub><em>Building better tools, one commit at a time. Make it count.</em></sub>
  <br>
  <sub><a href="https://make-it-count.ro">make-it-count.ro</a></sub>
</p>
