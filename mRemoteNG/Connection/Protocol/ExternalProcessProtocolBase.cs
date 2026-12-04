using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.Management;
using System.Runtime.Versioning;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using mRemoteNG.App;
using mRemoteNG.Messages;
using mRemoteNG.Resources.Language;

namespace mRemoteNG.Connection.Protocol
{
    /// <summary>
    /// Base class for protocols that launch and embed an external process window
    /// (IntegratedProgram, Winbox, VMRC, AnyDesk, MSRA) and for console-based
    /// protocols (Terminal, OpenSSH, WSL, PowerShell) that share the same
    /// Resize/MoveWindow logic.
    /// </summary>
    [SupportedOSPlatform("windows")]
    public abstract class ExternalProcessProtocolBase : ProtocolBase
    {
        protected Process? _process;
        protected IntPtr _handle;
        private System.Windows.Forms.Timer? _postAttachResizeTimer;
        private int _postAttachResizeTicksRemaining;

        private const int GwlStyle = -16;
        private const int WsCaption = 0x00C00000;
        private const int WsThickFrame = 0x00040000;
        private const int SwpNoZOrder = 0x0004;
        private const int SwpNoActivate = 0x0010;
        private const int SwpNoSendChanging = 0x0400;

        #region Window Finding

        private const string PseudoConsoleWindowClass = "PseudoConsoleWindow";
        private const string MozillaDialogWindowClass = "MozillaDialogClass";

        /// <summary>
        /// A visible top-level window that can be reparented. Excludes Windows Terminal's zero-size
        /// <c>PseudoConsoleWindow</c> placeholder and Firefox's transient untitled <c>MozillaDialogClass</c>
        /// pre-startup splash (while still allowing titled <c>MozillaDialogClass</c> dialogs such as Profile
        /// Manager and all <c>MozillaWindowClass</c> browser windows).
        /// </summary>
        protected static bool IsEmbeddableWindow(IntPtr hWnd)
        {
            if (!NativeMethods.IsWindowVisible(hWnd))
                return false;

            StringBuilder className = new(256);
            if (NativeMethods.GetClassName(hWnd, className, className.Capacity) <= 0)
                return true;

            return IsDockableWindow(className.ToString(), NativeMethods.GetWindowTextLength(hWnd));
        }

        internal static bool IsDockableWindowClass(string className) =>
            !string.Equals(className, PseudoConsoleWindowClass, StringComparison.Ordinal);

        internal static bool IsDockableWindow(string className, int windowTextLength)
        {
            if (!IsDockableWindowClass(className))
                return false;

            if (string.Equals(className, MozillaDialogWindowClass, StringComparison.Ordinal) && windowTextLength <= 0)
                return false;

            return true;
        }

        /// <summary>
        /// Polls Process.MainWindowHandle for up to <paramref name="timeoutMs"/> milliseconds.
        /// Works for direct GUI apps (PuTTY, Notepad++, etc.).
        /// </summary>
        protected static IntPtr PollMainWindowHandle(Process process, int timeoutMs)
        {
            IntPtr handle = IntPtr.Zero;
            long deadline = Environment.TickCount64 + Math.Max(0, timeoutMs);
            while (handle == IntPtr.Zero &&
                   Environment.TickCount64 < deadline)
            {
                try
                {
                    if (process.HasExited) break;
                    process.Refresh();
                    if (!string.Equals(process.MainWindowTitle, "Default IME", StringComparison.Ordinal))
                    {
                        IntPtr mainWindow = process.MainWindowHandle;
                        if (mainWindow != IntPtr.Zero && IsEmbeddableWindow(mainWindow))
                            handle = mainWindow;
                    }
                }
                catch (InvalidOperationException)
                {
                    break; // Process exited
                }

                if (handle == IntPtr.Zero)
                    Thread.Sleep(50);
            }
            return handle;
        }

        /// <summary>
        /// Uses EnumWindows + GetWindowThreadProcessId to find a visible top-level window
        /// belonging to the given process, stopping immediately after one pass if the process
        /// has already exited (e.g. a launcher stub that handed off to a child process).
        /// </summary>
        protected static IntPtr FindWindowByProcess(Process process, int timeoutMs)
        {
            int processId;
            try
            {
                processId = process.Id;
            }
            catch (InvalidOperationException)
            {
                return IntPtr.Zero;
            }

            IntPtr found = IntPtr.Zero;
            long deadline = Environment.TickCount64 + Math.Max(0, timeoutMs);
            while (found == IntPtr.Zero &&
                   Environment.TickCount64 < deadline)
            {
                NativeMethods.EnumWindows((hWnd, lParam) =>
                {
                    _ = NativeMethods.GetWindowThreadProcessId(hWnd, out uint windowPid);
                    if (windowPid == (uint)processId && IsEmbeddableWindow(hWnd))
                    {
                        found = hWnd;
                        return false;
                    }
                    return true;
                }, IntPtr.Zero);

                if (found != IntPtr.Zero)
                    break;

                try
                {
                    if (process.HasExited)
                        break;
                }
                catch (InvalidOperationException)
                {
                    break;
                }

                Thread.Sleep(50);
            }
            return found;
        }

        /// <summary>
        /// Uses EnumWindows + GetWindowThreadProcessId to find a visible top-level window
        /// belonging to the given process ID. Catches windows that .NET's MainWindowHandle misses
        /// (e.g. conhost windows, multi-window apps).
        /// </summary>
        protected static IntPtr FindWindowByProcessId(int processId, int timeoutMs)
        {
            IntPtr found = IntPtr.Zero;
            long deadline = Environment.TickCount64 + Math.Max(0, timeoutMs);
            while (found == IntPtr.Zero &&
                   Environment.TickCount64 < deadline)
            {
                NativeMethods.EnumWindows((hWnd, lParam) =>
                {
                    _ = NativeMethods.GetWindowThreadProcessId(hWnd, out uint windowPid);
                    if (windowPid == (uint)processId && IsEmbeddableWindow(hWnd))
                    {
                        found = hWnd;
                        return false; // Stop enumeration
                    }
                    return true;
                }, IntPtr.Zero);

                if (found == IntPtr.Zero)
                    Thread.Sleep(50);
            }
            return found;
        }

        /// <summary>
        /// When the initial launcher process has already exited, earlier per-process stages returned
        /// almost immediately; ensure child/descendant window discovery still has enough time for a
        /// cold browser or client initializing a fresh profile.
        /// </summary>
        protected static int EffectiveChildTimeoutMs(Process launchedProcess, int timeoutMs)
        {
            try
            {
                return launchedProcess.HasExited ? Math.Max(timeoutMs, 10_000) : timeoutMs;
            }
            catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception)
            {
                return Math.Max(timeoutMs, 10_000);
            }
        }

        /// <summary>
        /// Searches for visible windows belonging to child processes of the given parent PID.
        /// Handles launcher-style apps (git-bash.exe -> mintty.exe, firefox.exe -> firefox.exe, etc.)
        /// where the launched process spawns a child and may exit.
        /// </summary>
        protected static IntPtr FindWindowInChildProcesses(int parentProcessId, int timeoutMs)
        {
            IntPtr found = IntPtr.Zero;
            long deadline = Environment.TickCount64 + Math.Max(0, timeoutMs);
            while (found == IntPtr.Zero &&
                   Environment.TickCount64 < deadline)
            {
                List<int> childPids = GetChildProcessIds(parentProcessId);
                foreach (int childPid in childPids)
                {
                    NativeMethods.EnumWindows((hWnd, lParam) =>
                    {
                        _ = NativeMethods.GetWindowThreadProcessId(hWnd, out uint windowPid);
                        if (windowPid == (uint)childPid && IsEmbeddableWindow(hWnd))
                        {
                            found = hWnd;
                            return false;
                        }
                        return true;
                    }, IntPtr.Zero);

                    if (found != IntPtr.Zero) break;
                }

                if (found == IntPtr.Zero)
                    Thread.Sleep(100);
            }
            return found;
        }

        /// <summary>
        /// Searches for visible windows belonging to descendants of the given root PID.
        /// Useful for launchers that create a multi-level process chain.
        /// </summary>
        protected static IntPtr FindWindowInDescendantProcesses(int rootProcessId, int timeoutMs, int maxDepth)
        {
            IntPtr found = IntPtr.Zero;
            long deadline = Environment.TickCount64 + Math.Max(0, timeoutMs);
            while (found == IntPtr.Zero &&
                   Environment.TickCount64 < deadline)
            {
                List<int> descendantPids = GetDescendantProcessIds(rootProcessId, maxDepth);
                foreach (int descendantPid in descendantPids)
                {
                    NativeMethods.EnumWindows((hWnd, lParam) =>
                    {
                        _ = NativeMethods.GetWindowThreadProcessId(hWnd, out uint windowPid);
                        if (windowPid == (uint)descendantPid && IsEmbeddableWindow(hWnd))
                        {
                            found = hWnd;
                            return false;
                        }
                        return true;
                    }, IntPtr.Zero);

                    if (found != IntPtr.Zero) break;
                }

                if (found == IntPtr.Zero)
                    Thread.Sleep(100);
            }
            return found;
        }

        /// <summary>
        /// Gets child process IDs for a given parent process ID via WMI.
        /// </summary>
        protected static List<int> GetChildProcessIds(int parentPid)
        {
            List<int> children = [];
            try
            {
                using var searcher = new ManagementObjectSearcher(
                    $"SELECT ProcessId FROM Win32_Process WHERE ParentProcessId = {parentPid}");
                foreach (ManagementObject obj in searcher.Get())
                {
                    children.Add(Convert.ToInt32(obj["ProcessId"], CultureInfo.InvariantCulture));
                }
            }
            catch
            {
                // WMI query can fail if access is denied or service unavailable — not critical
            }
            return children;
        }

        protected static List<int> GetDescendantProcessIds(int rootProcessId, int maxDepth)
        {
            if (maxDepth <= 0)
                return [];

            List<int> descendants = [];
            HashSet<int> visited = [rootProcessId];
            List<int> currentLevel = [rootProcessId];

            for (int depth = 0; depth < maxDepth && currentLevel.Count > 0; depth++)
            {
                List<int> nextLevel = [];
                foreach (int pid in currentLevel)
                {
                    List<int> children = GetChildProcessIds(pid);
                    foreach (int childPid in children)
                    {
                        if (visited.Add(childPid))
                        {
                            descendants.Add(childPid);
                            nextLevel.Add(childPid);
                        }
                    }
                }

                currentLevel = nextLevel;
            }

            return descendants;
        }

        #endregion

        #region Resize / Focus / Close

        /// <summary>
        /// Reparents <paramref name="windowHandle"/> into <see cref="ProtocolBase.InterfaceControl"/> and
        /// subscribes <see cref="ProcessExited"/> only after attachment succeeds. If attachment fails or
        /// the host control was already disposed, process wrappers are disposed without killing any OS
        /// process and <see cref="_process"/> stays <see langword="null"/>.
        /// </summary>
        protected internal bool TryAttachAndTrackWindow(IntPtr windowHandle, Process? launchedProcess, out int? adoptedProcessId)
        {
            adoptedProcessId = null;

            if (windowHandle == IntPtr.Zero || InterfaceControl is not { IsDisposed: false })
            {
                launchedProcess?.Dispose();
                return false;
            }

            _ = NativeMethods.GetWindowThreadProcessId(windowHandle, out uint windowPid);
            if (windowPid == 0)
            {
                launchedProcess?.Dispose();
                return false;
            }

            Process ownerProcess;
            int? launchedPid = null;
            if (launchedProcess != null)
            {
                try
                {
                    launchedPid = launchedProcess.Id;
                }
                catch (InvalidOperationException)
                {
                    launchedPid = null;
                }
            }

            if (launchedProcess != null && launchedPid.HasValue && (uint)launchedPid.Value == windowPid)
            {
                ownerProcess = launchedProcess;
            }
            else
            {
                try
                {
                    ownerProcess = Process.GetProcessById((int)windowPid);
                    adoptedProcessId = (int)windowPid;
                }
                catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
                {
                    launchedProcess?.Dispose();
                    return false;
                }

                launchedProcess?.Dispose();
            }

            try
            {
                if (ownerProcess.HasExited)
                {
                    ownerProcess.Dispose();
                    return false;
                }
            }
            catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception)
            {
                // Access to HasExited may be restricted for elevated/protected processes; proceed to SetParent.
            }

            IntPtr hostHandle;
            try
            {
                if (InterfaceControl.IsDisposed)
                {
                    ownerProcess.Dispose();
                    return false;
                }

                hostHandle = InterfaceControl.Handle;
            }
            catch (Exception ex) when (ex is ObjectDisposedException or InvalidOperationException)
            {
                ownerProcess.Dispose();
                return false;
            }

            IntPtr previousParent = NativeMethods.SetParent(windowHandle, hostHandle);
            if (previousParent == IntPtr.Zero && NativeMethods.GetAncestor(windowHandle, NativeMethods.GA_PARENT) != hostHandle)
            {
                ownerProcess.Dispose();
                return false;
            }

            _handle = windowHandle;
            _process = ownerProcess;
            _process.Exited -= ProcessExited;
            _process.Exited += ProcessExited;

            try
            {
                _process.EnableRaisingEvents = true;
                if (_process.HasExited && InterfaceControl is { IsDisposed: false, IsHandleCreated: true })
                {
                    InterfaceControl.BeginInvoke(new MethodInvoker(() => ProcessExited(ownerProcess, EventArgs.Empty)));
                }
            }
            catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception or ObjectDisposedException)
            {
                // Process exit notifications unavailable (e.g. insufficient access rights); keep embedded window.
            }

            StartPostAttachResizeSettle();
            return true;
        }

        private void StartPostAttachResizeSettle()
        {
            StopPostAttachResizeSettle();
            if (InterfaceControl is not { IsDisposed: false })
                return;

            // Browsers entering --kiosk / fullscreen strip WS_CAPTION and resize themselves to monitor bounds
            // asynchronously during startup; re-apply panel bounds as styles settle.
            _postAttachResizeTicksRemaining = 8;
            _postAttachResizeTimer = new System.Windows.Forms.Timer { Interval = 400 };
            _postAttachResizeTimer.Tick += PostAttachResizeTimer_Tick;
            _postAttachResizeTimer.Start();
        }

        private void PostAttachResizeTimer_Tick(object? sender, EventArgs e)
        {
            if (_handle == IntPtr.Zero || InterfaceControl is not { IsDisposed: false } || _postAttachResizeTicksRemaining <= 0)
            {
                StopPostAttachResizeSettle();
                return;
            }

            _postAttachResizeTicksRemaining--;
            Resize(this, EventArgs.Empty);

            if (_postAttachResizeTicksRemaining <= 0)
            {
                StopPostAttachResizeSettle();
            }
        }

        private void StopPostAttachResizeSettle()
        {
            System.Windows.Forms.Timer? timer = _postAttachResizeTimer;
            _postAttachResizeTimer = null;
            _postAttachResizeTicksRemaining = 0;
            if (timer != null)
            {
                timer.Stop();
                timer.Tick -= PostAttachResizeTimer_Tick;
                timer.Dispose();
            }
        }

        /// <summary>
        /// Standard MoveWindow resize for embedded external process windows.
        /// Offsets by caption and sizing border only when the embedded window actually carries those styles,
        /// preserving full client visibility for borderless/kiosk windows.
        /// </summary>
        protected override void Resize(object sender, EventArgs e)
        {
            try
            {
                if (_handle == IntPtr.Zero || InterfaceControl is not { IsDisposed: false } || InterfaceControl.Size == Size.Empty)
                    return;

                // Use ClientRectangle to account for padding (for connection frame color)
                Rectangle clientRect = InterfaceControl.ClientRectangle;
                int style = NativeMethods.GetWindowLong(_handle, GwlStyle);
                bool hasCaption = (style & WsCaption) == WsCaption;
                bool hasSizingFrame = (style & WsThickFrame) != 0;
                int borderW = hasSizingFrame ? SystemInformation.FrameBorderSize.Width : 0;
                int borderH = hasSizingFrame ? SystemInformation.FrameBorderSize.Height : 0;
                int captionH = hasCaption ? SystemInformation.CaptionHeight : 0;

                int x = clientRect.X - borderW;
                int y = clientRect.Y - (captionH + borderH);
                int width = clientRect.Width + borderW * 2;
                int height = clientRect.Height + captionH + borderH * 2;

                if (hasCaption)
                {
                    NativeMethods.MoveWindow(_handle, x, y, width, height, true);
                }
                else
                {
                    // Borderless/kiosk windows (e.g. Firefox --kiosk) clamp WM_GETMINMAXINFO to the full
                    // monitor size under MoveWindow; SWP_NOSENDCHANGING fits them to the panel bounds.
                    NativeMethods.SetWindowPos(_handle, IntPtr.Zero, x, y, width, height,
                        SwpNoZOrder | SwpNoActivate | SwpNoSendChanging);
                }
            }
            catch (Exception ex)
            {
                Runtime.MessageCollector?.AddExceptionMessage(Language.IntAppResizeFailed, ex);
            }
        }

        public override void Focus()
        {
            try
            {
                if (_handle != IntPtr.Zero)
                {
                    NativeMethods.SetForegroundWindow(_handle);
                }
            }
            catch (Exception ex)
            {
                Runtime.MessageCollector?.AddExceptionMessage(Language.IntAppFocusFailed, ex);
            }
        }

        public override void Close()
        {
            StopPostAttachResizeSettle();
            Process? proc = _process;
            _process = null;
            if (proc != null)
            {
                try
                {
                    proc.Exited -= ProcessExited;
                    if (!proc.HasExited)
                    {
                        proc.Kill();
                    }
                }
                catch (Exception ex)
                {
                    Runtime.MessageCollector?.AddExceptionMessage(Language.IntAppKillFailed, ex);
                }
                finally
                {
                    proc.Dispose();
                }
            }

            base.Close();
        }

        protected void ProcessExited(object? sender, EventArgs e)
        {
            if (sender is Process senderProcess && !ReferenceEquals(senderProcess, _process))
                return;

            Event_Closed(this);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                StopPostAttachResizeSettle();
            }

            base.Dispose(disposing);
        }

        #endregion
    }
}
