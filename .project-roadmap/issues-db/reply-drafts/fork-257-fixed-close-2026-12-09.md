fixed

`File -> Options... -> Connections -> Pin Smart Groups to top of connection tree` shipped on 2 December in x64 nightly build 3814 (`fe7d384` / `e3928d9`, and remains in the current [rolling nightly](https://github.com/robertpopa22/mRemoteNG/releases/tag/nightly) `1.84.0.3823`, `adf6cbf`). With seven days passed and no issues reported, we are closing this request as completed to keep the open list focused on active work.

What was checked here: automated unit tests plus an isolated Windows lab UI run with 25 seeded connections where enabling `Pin Smart Groups to top of connection tree` moved `Smart Groups` (`Connected` and `Recent`) to row 0 above `Connections (25)` immediately without restart, hid `Smart Groups` when an active search had no matching entries inside it, restored it to row 0 when the search bar was cleared, and kept drag/paste/create operations routed to the saved connections root. What was not checked here: a 2,500-connection file on Windows 11 25H2 with populated `Recent` entries and PuTTY Saved Sessions. If anything behaves unexpectedly on your real tree, please comment here and we will reopen and investigate right away.

If this project helps you, please star it: https://github.com/robertpopa22/mRemoteNG
Qodo's free open-source plan requires at least 200 stars on this repository (or on another public repository in the same GitHub organization). Other tools we use ask for more. A star is what keeps those tools available.
