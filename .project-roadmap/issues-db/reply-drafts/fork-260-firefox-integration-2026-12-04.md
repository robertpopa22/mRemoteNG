Thank you for posting both External Tool definitions and both `mRemoteNG Connection Manager.log` excerpts—the exact sequence of `Event Connection closed` followed by `Tracking process changed from PID 3756 to PID 7528` and `ObjectDisposedException` on `InterfaceControl` pinned down what happened in both tries.

### 1. Why the first try failed (`-CreateProfile ... && firefox.exe ...`)
External Tools launches `firefox.exe` directly (`UseShellExecute = false`) rather than through `cmd.exe`, so `&&` and the second `firefox.exe` command are passed as literal arguments to the first `firefox.exe`, which processes `-CreateProfile` and exits without opening a window. Just like Edge's `--user-data-dir` in `#222`, Firefox's `-profile "<directory>"` flag creates the profile directory automatically on first launch in a single command—no separate `-CreateProfile` step or `&&` needed:

```
-new-instance -no-remote -profile "%LOCALAPPDATA%\mRemoteNG\Firefox-Schorsch" --kiosk https://github.com
```

### 2. Why the second try popped up and closed immediately (and two follow-up Firefox quirks)
Three separate Windows behaviors interacted when docking Firefox:
1. **Launcher-process exit race:** On Windows, `firefox.exe` starts a short-lived launcher process (`PID 3756`) that spawns the main browser process (`PID 7528`) and exits right away. `IntegratedProgram` (and the shared `ExternalProcessProtocolBase` path) subscribed `Process.Exited` to the launcher *before* window discovery finished—so when `PID 3756` exited, mRemoteNG closed the tab and disposed `InterfaceControl` while it was still locating `PID 7528`'s window. Once `PID 7528`'s window was found, `SetParent` threw `ObjectDisposedException` on the disposed `InterfaceControl`, `Connect()` returned `false`, and failed-connect cleanup (`Close()`) killed `PID 7528`. *(Note: on `v1.84.0` stable before upgrading, prepending `-wait-for-browser` tells Firefox's launcher to wait for browser exit, though `v1.84.0` still lacks items 2 and 3 below.)*
2. **Transient startup splash:** Before opening its `MozillaWindowClass` browser window, Firefox briefly creates an untitled `160×234` `MozillaDialogClass` window for ~250 ms and then destroys it; grabbing that transient handle left an empty tab.
3. **`--kiosk` panel sizing:** Once Firefox transitions to `--kiosk`, it strips `WS_CAPTION` and clamps `MoveWindow` (`WM_GETMINMAXINFO`) to full monitor dimensions instead of the mRemoteNG panel size.

### 3. What we observed in our lab and what remains to check on your setup
In commit `5c0c1af03` (published in the `20261208` [nightly build](https://github.com/robertpopa22/mRemoteNG/releases/tag/nightly), `1.84.0.3823` / `adf6cbf`), mRemoteNG now delays `Process.Exited` attachment until reparenting succeeds (across `IntegratedProgram`, `Winbox`, `VMRC`, `AnyDesk`, and `MSRA`), skips untitled `MozillaDialogClass` splash windows while keeping titled dialogs dockable, and resizes borderless `--kiosk` windows with `SetWindowPos(..., SWP_NOSENDCHANGING)` so they fit the panel.

On our isolated Windows Server 2025 lab VM (Firefox 152.0.6 x64, 96 DPI), clicking a pinned toolbar tool configured with `-new-instance -no-remote -profile "%LOCALAPPDATA%\..." --kiosk about:blank`:
- **Before the change:** reproduced your exact log (`Connection Event Closed` → `Tracking process changed` → `Cannot access a disposed object. Object name: 'mRemoteNG.Connection.InterfaceControl'`) and killed Firefox.
- **After the change:** created the `%LOCALAPPDATA%` profile folder automatically, logged `Tracking process changed from PID 6188 to PID 8012` and `Int App Handle: 1049472`, docked Firefox centered inside the `668×499` `Tools` tab (`rect=(290,117)-(958,616)` inside `mainRect=(51,36)-(972,684)`), and kept the tab open without closing, alongside 4,205 automated unit checks and `#222`'s Edge integration check.

Not checked here: your Windows 11 25H2 desktop, Firefox ESR 153.5.1esr, live `https://github.com` rendering (the lab VM runs offline against `about:blank`), your existing named `Schorsch` profile (`-P "Schorsch"`), or multi-monitor / high-DPI resizing—so your test on your setup is still the real end-to-end proof. Please let us know how that parameter line behaves for you on the new nightly.

If this project helps you, please star it: https://github.com/robertpopa22/mRemoteNG
Qodo's free open-source plan requires at least 200 stars on this repository (or on another public repository in the same GitHub organization). Other tools we use ask for more. A star is what keeps those tools available.
