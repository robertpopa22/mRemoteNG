# Runtime diagnostics

**Does:** name the fields of one diagnostic line, and the privacy rule that line must keep.

**Does not:** decide policy (that is [CHARTER.md](../CHARTER.md)), record an incident (that is [docs/bp/](bp/)), or hold anyone's logs.

The portable build writes one bounded, human-readable log through log4net. Each new-format line contains:

- a local ISO-8601 timestamp with the UTC offset;
- monotonic milliseconds since process start;
- process ID, a random 12-hex-character application-session ID and thread ID;
- severity and the original human message or a structured `[Perf]` event.

The log remains size-rotated at 10 MB with five backups and immediate flush enabled. It lives beside the executable for a writable portable installation and is preserved by `scripts/Deploy-Portable.ps1` together with user settings.

## Privacy contract

Structured `[Perf]` events may contain only bounded operational values: durations, counts, numeric RDP error codes, versions, booleans, fixed categories and random process/session correlation IDs. They must never contain connection names, hostnames, usernames, paths, passwords, tokens, clipboard data, command lines, environment variables, serialized settings or remote-screen content.

Unhandled exceptions are recorded without `Exception.Message`, `Exception.Data` or source-file paths. The diagnostic contains only the exception type, HRESULT, a short SHA-256 correlation signature and up to eight declaring-type/method names. Existing user-facing application messages are unchanged and may still contain connection details; the analyzer deliberately does not reproduce those messages.

## Events

| Event | Purpose |
| --- | --- |
| `process_environment` | OS build, product, display version, remote-desktop session, and GDI/USER quotas |
| `process_start`, `process_stop` | Assembly `version`, `build_id` (`<commit>[.dirty]`, or `nogit`), `edition` (`portable`/`installed`), process lifetime, and a resource snapshot. `process_stop` carries `reason`: `exit` when the message loop ended, `session_end` when Windows logged off or restarted and the line is written from the closing main window, because Windows ends the process before the code after the message loop runs. `build_id` is the identity of the binary; the build number repeats within a day |
| `startup_phase` | Settings, initialization, panel layout, connection load and total startup time |
| `connections_load`, `connections_save` | Source category, outcome, node count and elapsed time |
| `rdp_engine_inventory` | Presence/version of Microsoft MSTSC ActiveX, `mstsc.exe` and FreeRDP |
| `rdp_capability` | Optional ActiveX feature availability without a recurring stack trace |
| `rdp_probe` | One line per RDP version probe. The version is kept for the rest of the process when the newest one succeeded, so later `Highest` opens write none; when a newer version was rejected, the next `Highest` open probes again: `version`, `supported`, `duration_ms` (building the protocol and creating and destroying its ActiveX control), and `module_loaded_before` (whether `mstscax.dll` was already in the process). A slow probe with `module_loaded_before=false` is the DLL load; with `true`, the control's own activation |
| `rdp_shape` | Applied RDP settings for one connect: resolution, color, redirection, scale, gateway mode, server-auth number. Also the bandwidth settings read back from the control: `perf_flags` next to `perf_flags_requested`, `net_type` (1 modem … 6 LAN, 7 auto-detect), `bw_detect` (always `unsupported` on RDC8+ controls: the get before Connect fails with `0x8345000A` and the set after `OnConnected`/`OnLoginComplete` with `E_FAIL 0x80004005`, lab 2026-10-15), `compress`, `bitmap_persist`, `keepalive_ms`, `audio_quality`, `audio_capture`. No names, paths, or secrets. Logged just before Connect, after every property write, so `perf_flags`, `net_type` and `bw_detect` are the applied values; `net_autodetect` is the option itself |
| `rdp_network` | The client's own reading of the link from `OnNetworkStatusChanged`: `quality`, `bandwidth_kbps`, `rtt_ms`. Written on the first sample, on a change of quality level, and otherwise at most every 30 seconds, carrying the minimum and maximum seen since the previous line |
| `rdp_network_summary` | Once per connection, at disconnect or close: sample count (`samples`), how many of them carried a measured bandwidth (`bw_samples`) and round trip (`rtt_samples`): the control reports 0 or 56 kbps, and 150 ms next to 56 kbps, before it has measured anything, and those are left out of the minimum, mean and maximum; bandwidth and round-trip minimum, mean and maximum, `quality_seconds` as level:seconds pairs, reconnect attempts, reconnects, and total `outage_ms` (excluding open outages aborted after client sleep/resume under `#212`); from the link probe, `probe_samples`, `probe_rtt_avg_ms`, `probe_loss_pct` and `probe_jitter_ms` over the whole connection |
| `rdp_link_probe` | The application's own measurement of the session's link, independent of the control's events. After login the probe takes the endpoint the control is connected to from the process's own TCP table (the session port, or 443 when a gateway may be in use), never resolves a name, and never logs the address. It pings that endpoint (`method=icmp`); when the host has never answered and three pings are lost while the session is up, it times a TCP connect to the same endpoint instead (`method=tcp`). Once ICMP has answered, the session stays on ICMP: a lost ping is then a loss sample, not a sign that ICMP is filtered. Every 15 s, every 5 s for two minutes after a drop, every 60 s on battery; paused while minimized or while automatic reconnection is stopped after a resume; stops two minutes after a drop the session does not recover from. Written on the first probe, when the loss band of the window changes (`reason=loss_change`: none, under half, half or more), and otherwise at most every 30 seconds, over the last 20 probes or five minutes: `samples`, `lost`, `loss_pct`, `rtt_min_ms`, `rtt_med_ms`, `rtt_max_ms`, `jitter_ms` (mean absolute difference between consecutive answered probes), `interval_s`, `low_power`. With several tabs on the same port, the endpoint is the one that appeared in the TCP table between the session's Connect and its OnConnected; endpoints other sessions own or probe are set aside. `reason=no_target` with `candidates` means no single established connection matched within 10 s of login, so the session was not probed |
| `rdp_reconnect` | Each automatic-reconnection attempt (`phase=attempt`, from `OnAutoReconnecting` or `OnAutoReconnecting2`, once per attempt) with the numeric disconnect reason and attempt number, and each successful reconnection with how long the session was gone |
| `rdp_input` | Focus observations for keyboard-input reports (#223), correlated by `rdp_session`: fixed-category `reason` and connection `phase`, `elapsed_ms`, `suppressed`, `thread_focus` (`unavailable`, `none`, `host`, `native_child`, `other`), `foreground` (`unavailable`, `none`, `application`, `other`), and `thread_activation` (`unavailable`, `none`, `host_root`, `other`). Boolean fields report `control_ready`, `visible`, `enabled`, `managed_focused`, `managed_contains_focus`, `current_tab`, `view_only`, `redirect_keys`, and `refocus_disabled`. Native focus and activation refer to the control's UI thread; `none` does not mean that the whole desktop has no focus. No key events, key codes, characters, modifier state, clipboard, window titles, raw window handles, or connection details are captured |
| `rdp_adapt` | Shadow-mode decision of the link-stability monitor: `would_prompt` when the link turns unstable (median round trip of at least 250 ms over two minutes, or two drops within ten minutes), `unstable_suppressed` inside the 30-minute prompt cooldown, `would_offer_restore` after 15 calm minutes. Three lost of the last five link probes count as an unstable reading (`reason=loss`) without counting as a drop. Carries the thresholds, whether auto-detect was on, and the `method` of the reading that decided it (`control`, `icmp` or `tcp`). Nothing is shown to the user yet |
| `rdp_resolution` | Adaptive resolution, experimental and off by default. `phase=decision` is what the controller decided from the link probe and automatic reconnections, written whether or not the feature is on (`enabled`): `reason` is `peaks` (two round trips of at least 500 ms, or one when the probe runs every 60 s on battery), `loss` (two lost probes), `drop` (an automatic reconnection), `rtt` (median of at least 250 ms over four probes spanning a minute), joined with `_and_`, or `calm` (five minutes without a round trip of 500 ms or more, a loss or a drop). Only what was measured after the previous switch counts, a step down waits at least a minute and a step up five. `from_level`/`to_level` index the ladder, `base_scale`, `from_scale`, `to_scale` are remote desktop scales, `rtt_median_ms`/`rtt_max_ms` cover the last two minutes. `phase=applied` is a switch the session actually made, with the new session `width`/`height`; the control's `ZoomLevel` then enlarges the smaller session back to the panel (see the `[rdp-zoom]` line below), SmartSizing is not used for this; `phase=failed` is a switch the control refused (`hresult`), after which the session goes back to the panel size and the feature stays off for it; `phase=deferred` is logged once per target scale when the control is not ready yet after logon (`hresult=0x8000FFFF`), while display updates are held back during automatic reconnection and retried with progressive backoff up to 90 s after `login_complete` (and on subsequent link probes if still pending) |
| `rdp_phase` | Anonymous per-session initialization, connect, login and disconnect timings/codes, plus a resource snapshot. `disc_class` names the disconnect: `user_logoff`, `api_logoff`, `logoff`, `no_info`, `local_disconnect`, `remote_user`, `remote_server`, `normal`, and the network classes `dns` (reason 260, name lookup failed), `timeout` (264, connection timed out), `tcp_connect` (516, socket connect failed; the host saw no connection) and `socket_closed` (2308, an established session's socket closed). Anything else is `other`. Only `phase=disconnected` carries a class; every other phase writes `disc_class=na`. `phase=logon_state` is an `OnLogonError` logon state (credential UI, NLA step, logon failure), not a disconnect: its code is written as `logon_code`. `reconnect=true` marks a `login_complete` the control reached again on its own (automatic reconnection or a silent reconnect); its `duration_ms` runs from the start of that outage, or from the repeated `connected`, not from the original connect. `phase=auto_reconnect_stopped_after_resume` is an automatic reconnection the client refused because the process had been frozen (sleep, hibernate) within the last two minutes (#212); `_announced` is the same refusal made from `OnAutoReconnecting2` (DISPID 34), the only announcement RDC 10.0.26100 raises, by closing the session as soon as the event has returned; `_in_flight` is an attempt that began before the freeze, stopped on the first liveness tick after resume; `_completed` is such an attempt the control finished anyway, closed right away. Every stop closes the session: a disconnect during the reconnection does not end it |
| `rdp_open` | One line per RDP tab opened, written when the open ends: `outcome` (`connect_called`, `initialize_failed`, `connect_failed`, `exception`, `aborted`), `total_ms`, and the wall-clock milliseconds of each step in order as `<step>_ms`: `entry`, `prepare` (EC2 lookup, wait for the host), `pre_app` (external app started before connecting), `switch`, `panel`, `form`, `tunnel` (SSH tunnel only), `protocol`, `tab`, `interface_control`, `control_new` (ActiveX host constructed), `host_attach`, `control_create` (`CreateControl`), `control_wait` (wait for the control to be created, then `GetOcx`; this one yields to other messages), `ui_parent`, `credentials`, `settings`, `redirection`, `gateway`, `perf_flags`, `props_rest`, `post_init` (RDC7+ `PostInitialize` chain), `shape_log`, `connect_call` (the control's `Connect`), `select`. A step that awaits includes time the UI thread spent on other messages. `first_control=true` marks the open that created the first RDP ActiveX control of the process (COM registration and type library load are a one-time cost). `slow_step` names the longest step when it took 1000 ms or more. Step names and numbers only |
| `tree_click` | One line per open started by a click in the connection tree, written on entry to `OpenConnection` (before `open_entry` and `rdp_open`): `protocol`, `clicks` (2 = double-click), `total_ms` from the first mouse message to `OpenConnection`, then `<step>_ms` in order: `down_queue` (how long the first mouse-down waited in the input queue before the tree saw it, from `GetMessageTime`), `select` (the tree's selection handler, minus the next step), `config_load` (loading the node into the Config property grid), `save` (a connections save that ran on the UI thread meanwhile), `click_queue` (how long the click/double-click message waited in the input queue), `handler` (click handlers up to `OpenConnection`), `other` (the rest, mostly the time between the two clicks). `save_bg_ms` is connections-save time on background threads during the same window; it does not block the UI and is not a step. `slow_step` names the longest step when it took 1000 ms or more. A large `*_queue` step means the UI thread was already busy when the user clicked; a large `select`, `config_load` or `handler` means the click did the work. Step names and numbers only |
| `rdp_resources` | Resource snapshot at `close_before` and `close_after`, with the close trigger, disconnect class, and whether Disconnect or Dispose threw. A throw records the numeric HRESULT only |
| `heartbeat` | CPU plus the same resource snapshot every 60 seconds, including GDI, USER, handle types, and thread modules |
| `[#198-diag]` | Window DPI, screen DPI, and for the form, menu, dock, tree and config grid: font unit, raw size, and line spacing at the window DPI. A `dpi message` line records the suggested DPI, the suggested rectangle, and whether bounds were applied. No names |
| `[#212-diag]` | Every automatic-reconnection event of an RDP session (`OnAutoReconnecting` DISPID 17, `OnAutoReconnecting2` DISPID 34, `OnAutoReconnected`) and the first liveness tick that sees a resume: the random `rdp_session` id, reason, attempt, whether the network was available, what the sleep gate would answer without recording anything, and the milliseconds since its last observation on each clock and since the noted resume. No names or hosts |
| `[#216-diag]` | Opening a connection: at entry the protocol, whether it uses an SSH tunnel or waits for the host, the force flags, and the calling method names; after the tunnel starts, after its port answers, and before the target control is built: managed thread, whether that is the UI thread, the synchronization context type, and whether the tab needs Invoke. No names, hosts or ports |
| `ui_stall` | A background watchdog detects and later confirms recovery from a blocked UI thread; `detected` carries `phase=` (the last startup phase recorded before the stall, or `running` once startup logged `total`) |
| `exception` | Privacy-safe exception signature and method-only frames. A `Win32Exception` adds `native_error`, the Win32 error code; its `hresult` is always `0x80004005` and cannot tell a refused window creation (quota, desktop heap, bad parent) apart |

A retention paste has to answer the next question by itself. If a field was missing from a report, the next build adds it to `rdp_shape`, `rdp_resources`, `process_stop`, and `heartbeat` rather than asking the reporter to run a second tool. `process_stop` carries the same resource sample as a heartbeat, so the floor at exit is on one line. `disconnect=threw` with `hresult` is a live tab close whose Disconnect call failed; `disconnect=not_connected` together with `disc_class=user_logoff` is a session that had already logged off. Handle types and thread modules name kinds of objects only. Object names, file paths, hostnames, usernames, and secrets stay out. `disc_class=user_logoff` (extended reason 12) or `api_logoff` (extended reason 2) is the reading of a line whose display text is still "An internal error has occurred."

The watchdog uses monotonic time and treats a long watchdog scheduling gap as suspend/resume rather than an application stall.

For a report where mouse clicks work but typing does not, compare `rdp_input` with the same session's
`rdp_phase` and `rdp_reconnect` records. Managed focus can disagree with a native ActiveX child's focus.
The observations do not move focus or repair input, and a focused control does not prove that the
remote desktop received a keystroke. The exact failure still needs reproduction or a trace from the
affected session; a successful connection in a different client also changes the session state.
The option booleans are application settings: `redirect_keys` controls shortcut redirection, not
character delivery. The connection phase records callbacks observed by the application.

Lifecycle and managed-focus events request a snapshot. Periodic checks run every 5 seconds, or
30 seconds in low-power mode; active, unchanged sessions produce a heartbeat only every 60 or
300 seconds respectively. Inactive sessions have no repeated periodic heartbeat. Records are
limited to 24 per session and 120 per process per minute, with `suppressed` on the next emitted
record counting requests dropped by those limits. A missing line does not establish that no
focus transition occurred: native transitions can fall between samples and records can be limited.

## Analysis

`options_load` brackets synchronous Options work before it starts (`phase=begin`) and when
its scope exits (`phase=leave`, `elapsed_ms`). `span` and `parent` link nested operations within
the process; deferred font callbacks retain the parent that scheduled them. `stage` is a fixed
operation token and `page` is a whitelisted class name, never a caption, path or setting value.
`FormCreate` and `PageCreate` identify cold construction; `Refresh` / `Reload` distinguish warm
opens and Cancel reloads. Per-page language, registry, settings, layout and registration have
separate spans. These records diagnose #232; they are not a performance fix.
Every `leave` record also carries `jit_ms` and `jit_methods` (JIT compilation on the span's
thread), `alloc_kb` (bytes that thread allocated, in KiB), and `gc0` / `gc2` (collections that
ran during the span), so cold-start compilation can be told apart from slow code. Finer stages
split the first open: `FormInit` (designer and icon), `FormPages` (all pages), `FormFit`,
`WindowTheme`, per page `PageFontCreate`, `PageFontApply`, `PageAdaptive`, `PageListAdd` and
`PageTrack`, and on the Appearance page `LanguageList`, `LanguageCombo` and `AppearanceFields`.

A begin without a matching leave locates an operation that had not returned at the last recorded
instant. Compare the same process/session and subsequent crash or shutdown records: a truncated
log or process termination is not proof of a hang. A leave is also emitted during exception
unwinding, so it does not mean success. `DockShow` returning and the font callbacks completing do
not prove the first paint or remote-session responsiveness. The default appender flushes each
record; disabled logging or a custom buffering appender can lose the final begin. Measurements
include synchronous logging overhead, and the extra writes may matter on a slow log destination.

Run the analyzer locally; it treats log content as data and never executes it:

```powershell
.\scripts\Analyze-RuntimeLog.ps1 -LogPath 'X:\Portable\mRemoteNG-latest\mRemoteNG Connection Manager.log'
```

Use `-AsJson` for a machine-readable summary. The report contains aggregated timings/counts and does not echo arbitrary log messages or connection labels.

## Tuning for slow or mobile links

The question "which settings are fastest on this link for the least data" is answered from three sources together:

- `rdp_shape` says what the control actually applied.
- `rdp_network` and `rdp_network_summary` say what the control measured on the link while those settings were in force.
- `rdp_reconnect` and the `disconnected` phase codes say how often the link dropped and how long each outage lasted.

`rdp_network` is event-driven: the control raises `OnNetworkStatusChanged` only when it decides to, and with the Modem connection type it can stay silent for a whole day, so on a travel link it usually has no usable samples. The application's own link probe, `rdp_link_probe`, is the source for travel: it measures round trip, jitter and loss to the endpoint the session already uses, on a fixed schedule, and its totals land in `rdp_network_summary` as the `probe_*` fields.

Over a relayed Tailscale path (DERP, TCP) a short outage such as a road tunnel is retransmitted rather than lost: it shows as round-trip peaks of a few hundred milliseconds in `rtt_max_ms` and `jitter_ms`, not as `lost` probes or reconnects (field log 2026-10-20: about 45 minutes on a motorway with several tunnels, one lost probe, peaks of 533 to 559 ms, no reconnect). Read the peaks, not `loss_pct`, on such a link. An outage shorter than the 15-second probe interval can fall between two probes.

File → Options... → Advanced → "Let RDP detect the network speed and adapt image quality" does one thing: it changes `NetworkConnectionType` from 1 (Modem, the default) to 7 (auto-detect). With 7 the control measures bandwidth and adapts (lab: `rdp_network_summary samples=2 bw_avg_kbps=3257`), but the server then chooses the visual effects itself. With 1 the control does not measure at all, so travel calibration uses `rdp_link_probe`. The `BandwidthDetection` property is not involved: the control rejects it. `scripts/Analyze-RuntimeLog.ps1` reports `ResultsByNetType`, which attributes each connection summary to the `net_type` its session applied, so journeys with each setting can be compared, and `AdaptDecisions`, which counts what the monitor would have asked. The bytes actually sent are not visible to the embedded control; measure them outside the application, for example from the VPN's per-peer counters.

Adaptive resolution renders a session smaller than its panel when the link degrades and zooms it back to the panel with the control's `ZoomLevel` property, the way video streaming lowers its bitrate. SmartSizing is not used for this, because it only shrinks a session to its surface and leaves a smaller session centred at its own size; `ZoomLevel` accepts any whole percentage and is refused (HRESULT 0x80070032) while SmartSizing is on. To keep what the user sees the same size, the remote desktop scale drops by the same ratio: a panel at 125 % renders at four fifths of its size with the remote desktop at 100 %, so text and windows keep their size on screen and the session carries 36 % fewer pixels. The ladder uses only the desktop scales RDP accepts (100, 125, 150, 175, 200, 250, 300, 400, 500) and never goes below 100 %, so a panel at 100 % has no lower level and the feature does nothing there. It applies only to windowed FitToWindow sessions on a control that resizes in place; fullscreen and windowed fullscreen always run at the full size. It has no option in the dialog yet: with the application closed, set `<setting name="RdpAdaptiveResolution">True</setting>` in `Settings\mRemoteNG.settings` (the line is there after this version has exited once). Whether it helps on a given link is what the `rdp_resolution` lines and the user's own impression on a journey are for; the thresholds come from one motorway journey on a relayed path and are not tuned further than that.

The zoom is also used for a connection with its own resolution (Custom or a preset) when SmartSizing is configured: a session smaller than the panel is zoomed to the largest whole-percent zoom that fits, capped at 300 %, and recomputed when the panel size changes (lab: 139 % after logon, 157 % after maximizing). Whenever SmartSizing is turned on (fullscreen, windowed fullscreen, a restore), the zoom is first reset to 100 %. Each zoom change writes a plain `InformationMsg` log line, not a `[Perf]` event: `[rdp-zoom] <reason>: zoom <from> -> <to> % for session WxH in surface WxH`, with `reason` `adaptive`, `panel` or `fixed`. A control that refuses a zoom writes the warning `The RDP control refused zoom N % (HRESULT 0x...)`.

## Remote desktop engine experiments

Run `scripts/Get-RemoteDesktopEngineInventory.ps1` for a read-only local capability probe. The embedded Microsoft RDP ActiveX client remains the default. `mstsc.exe` is the safe first external A/B candidate because it is the generally available Microsoft client; any future launcher must remain opt-in and must never log its target/configuration or pass a password on the command line.

Windows App remote-PC connections are still documented as preview on Windows, so they are not a default replacement. RDP Shortpath and RDP Multipath apply to Azure Virtual Desktop/cloud paths rather than ordinary direct-PC sessions. FreeRDP remains a third-party research candidate and is neither installed nor selected automatically.

- Microsoft MSTSC: <https://learn.microsoft.com/windows-server/administration/windows-commands/mstsc>
- Microsoft RDP ActiveX: <https://learn.microsoft.com/windows/win32/termserv/msrdpclient>
- Windows App remote PCs: <https://learn.microsoft.com/windows-app/get-started-connect-devices-desktops-apps>
- Azure Virtual Desktop RDP Shortpath: <https://learn.microsoft.com/azure/virtual-desktop/rdp-shortpath>
- Azure Virtual Desktop RDP Multipath: <https://learn.microsoft.com/azure/virtual-desktop/rdp-multipath>
- FreeRDP releases: <https://github.com/FreeRDP/FreeRDP/releases>
