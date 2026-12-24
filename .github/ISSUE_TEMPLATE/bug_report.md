---
name: Bug report
about: Report a problem — your report and your retest are what make fixes real here
labels: bug
---

<!--
Thank you! A few honest words about how this fork works, so you know what to expect:

This fork uses automated development and verification, and we use mRemoteNG ourselves daily.
Each reply should name the tests and UI checks actually performed, their limits, and the exact
published build to try. Our lab cannot reproduce every network, server, locale or display setup.
That means:

  * your report below is the start of the fix,
  * your retest establishes whether the reported symptom is resolved in YOUR setup.

Sometimes a fix is right first try, sometimes it takes rounds. You will never be asked to
retest blind fixes indefinitely — after two unproven fixes, the next step is diagnostics;
after three failed rounds, work stops for human review or new evidence. A partially improved
report stays open for the remaining symptoms. Logs and screenshots help us distinguish them.
Full details: see pinned issue #167.

If this project helps you, please star it: https://github.com/robertpopa22/mRemoteNG
Qodo's free open-source plan requires at least 200 stars on this repository (or on another public repository in the same GitHub organization). Other tools we use ask for more. A star is what keeps those tools available.
-->

**What happens** (and what you expected instead):


**Steps to reproduce:**

1.
2.
3.

**Version and build** (include the build ID, .NET runtime and architecture from Help → About, plus portable or installed):

**Environment** (OS version; RDP/SSH/VNC target if relevant; anything unusual — locale, multi-monitor, VM):

**For visual/layout problems** (theme, Windows theme sync, font size, window size, display scaling and local or remote desktop):

**Log excerpt** (`%LOCALAPPDATA%\mRemoteNG Connection Manager\mRemoteNG Connection Manager.log` when installed; for portable, `mRemoteNG Connection Manager.log` beside `mRemoteNG.exe`, or the same `%LOCALAPPDATA%` path when that folder is read-only — the last ~30 lines around the problem. A startup failure shown in a Windows/.NET dialog before the app starts leaves no line in it):

Remove credentials and identifying server/account details before sharing. Do not attach your connection database.

```
```
