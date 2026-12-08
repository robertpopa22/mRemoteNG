unanswered

We have not heard back since our 26 November and 1 December requests for the error window text or the `event=exception` log lines (including `native_error`) on a build containing commit `84ee80c` / `9801ce1cc`, so we are closing this issue under our seven-day silence rule to keep the open list focused on active work.

What was checked here: the secondary crash that made the application vanish silently after the splash screen while reporting an early startup failure (`FrmMain.Default` re-entry before the main form finished constructing) was fixed and verified in automated tests and three clean Windows lab launches, while the underlying `ComboBox` window-creation failure from build 3716 did not reproduce in our lab environment. If startup fails again on a current build, please paste the error window details or the `event=exception` lines here and we will reopen and investigate immediately.

If this project helps you, please star it: https://github.com/robertpopa22/mRemoteNG
Qodo's free open-source plan requires at least 200 stars on this repository (or on another public repository in the same GitHub organization). Other tools we use ask for more. A star is what keeps those tools available.
