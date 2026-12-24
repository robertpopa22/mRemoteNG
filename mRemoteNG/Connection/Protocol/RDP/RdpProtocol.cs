using mRemoteNG.App.Diagnostics;
using AxMSTSCLib;
using System.Drawing;
using Microsoft.CSharp.RuntimeBinder;
using System.Text;
using mRemoteNG.App;
using mRemoteNG.Messages;
using mRemoteNG.Properties;
using mRemoteNG.Resources.Language;
using mRemoteNG.Security.SymmetricEncryption;
using mRemoteNG.Tools;
using mRemoteNG.Tree.Root;
using mRemoteNG.UI;
using mRemoteNG.UI.Forms;
using mRemoteNG.UI.Tabs;
using MSTSCLib;
using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Threading;
using System.Windows.Forms;

namespace mRemoteNG.Connection.Protocol.RDP
{
    [SupportedOSPlatform("windows")]
    public class RdpProtocol : ProtocolBase, ISupportsViewOnly, IMessageFilter
    {
        [DllImport("user32.dll")]
        private static extern bool IsChild(IntPtr hWndParent, IntPtr hWnd);

        /* RDP v8 requires Windows 7 with:
         * https://support.microsoft.com/en-us/kb/2592687
         * OR
         * https://support.microsoft.com/en-us/kb/2923545
         *
         * Windows 8+ support RDP v8 out of the box.
         */

        private MsRdpClient6NotSafeForScripting _rdpClient = null!; // lowest version supported, initialized in Initialize()
        protected virtual RdpVersion RdpProtocolVersion => RDP.RdpVersion.Rdc6;
        protected ConnectionInfo connectionInfo = null!; // initialized in Initialize()
        protected Version RdpVersion = null!; // initialized in Initialize()
        protected readonly FrmMain _frmMain = FrmMain.Default;
        protected bool loginComplete;
        protected bool WindowedFullscreenSizingActive { get; private set; }
        private int _extendedReconnectAttemptsRemaining;
        private readonly System.Windows.Forms.Timer _extendedReconnectTimer;
        private readonly RdpAutoReconnectGate _arcGate = new();
        private RdpNetworkStats _networkStats = new();
        private readonly RdpLinkStabilityMonitor _linkMonitor = new();
        private RdpLinkProbe? _linkProbe;
        private int _requestedPerfFlags = -1;
        private readonly System.Windows.Forms.Timer _arcLivenessTimer;
        private bool _redirectKeys;
        private bool _alertOnIdleDisconnect;
        private bool _viewOnly;
        private bool _smartSizeBeforeFullscreen;
        private int _closeStarted;
        private bool _disconnectRequested;
        private bool _uiParentApplied;
        private int? _diagnosticDisc;
        private uint? _diagnosticExt;
        private int _countedLive;
        private readonly string _diagnosticRdpSession = RuntimeDiagnostics.NewCorrelationId();
        // Set by the first RDP ActiveX control created in this process: COM registration and type
        // library load make that one slower, so the open that pays for it says so.
        private static int s_anyControlCreated;
        private readonly RdpPhaseClock _phaseClock = new();
        protected bool IsAutoReconnectInProgress => _phaseClock.AutoReconnectInProgress;
        private RdpInputDiagnostics? _inputDiagnostics;
        protected uint DesktopScaleFactor
        {
            get
            {
                if (connectionInfo == null)
                {
                    return (uint)(ResolutionScalingFactor.Width * 100);
                }

                return connectionInfo.DesktopScaleFactor switch
                {
                    RDPDesktopScaleFactor.Scale100 => 100,
                    RDPDesktopScaleFactor.Scale125 => 125,
                    RDPDesktopScaleFactor.Scale150 => 150,
                    RDPDesktopScaleFactor.Scale200 => 200,
                    _ => (uint)(ResolutionScalingFactor.Width * 100)
                };
            }
        }
        protected uint DeviceScaleFactor
        {
            get
            {
                uint raw = (uint)(ResolutionScalingFactor.Width * 100);
                // DeviceScaleFactor only accepts 100, 140, or 180 per the RDP specification
                // (devicescalefactor:i in .rdp files / IMsRdpExtendedSettings).
                // Values outside this set (e.g. 200 at 200% DPI) are silently rejected by the
                // COM control, breaking cursor scaling on high-DPI displays (#2222).
                // Round to the nearest valid value, matching MSTSC.exe behavior.
                if (raw <= 120) return 100;
                if (raw <= 160) return 140;
                return 180;
            }
        }
        protected readonly uint Orientation;
        private AxHost AxHost => (AxHost)Control!;

        private SizeF ResolutionScalingFactor
        {
            get
            {
                // Use the DPI of the control hosting the RDP session (per-monitor aware)
                // rather than _frmMain which may be on a different monitor with different DPI.
                // Fix for #1438: incorrect smartsize on multi-monitor mixed-DPI setups.
                Control? dpiSource = InterfaceControl ?? (Control?)_frmMain;

                if (dpiSource == null || dpiSource.IsDisposed)
                {
                    return new SizeF(1f, 1f);
                }

                // 96 DPI is the baseline (100% scale)
                float scale = dpiSource.DeviceDpi / 96f;
                return new SizeF(scale, scale);
            }
        }


        #region Properties

        public virtual bool SmartSize
        {
            get
            {
                if (_rdpClient == null)
                {
                    return false;
                }

                try
                {
                    return _rdpClient.AdvancedSettings2.SmartSizing;
                }
                catch (InvalidComObjectException ex)
                {
                    Runtime.MessageCollector.AddExceptionMessage(
                        "Unable to read RDP SmartSize state because the COM client is no longer valid.",
                        ex,
                        MessageClass.WarningMsg,
                        false);
                    return false;
                }
                catch (COMException ex)
                {
                    Runtime.MessageCollector.AddExceptionMessage(
                        "Unable to read RDP SmartSize state due to a COM access error.",
                        ex,
                        MessageClass.WarningMsg,
                        false);
                    return false;
                }
            }
            protected set
            {
                if (_rdpClient == null)
                {
                    return;
                }

                // The control refuses SmartSizing and a zoom at the same time; whoever turns
                // SmartSizing on (fullscreen, windowed fullscreen, a restore) gets it unzoomed.
                if (value && _zoomLevel != 100)
                    TrySetZoom(100);

                try
                {
                    _rdpClient.AdvancedSettings2.SmartSizing = value;
                }
                catch (InvalidComObjectException ex)
                {
                    Runtime.MessageCollector.AddExceptionMessage(
                        "Unable to update RDP SmartSize because the COM client is no longer valid.",
                        ex,
                        MessageClass.WarningMsg,
                        false);
                }
                catch (COMException ex)
                {
                    Runtime.MessageCollector.AddExceptionMessage(
                        "Unable to update RDP SmartSize due to a COM access error.",
                        ex,
                        MessageClass.WarningMsg,
                        false);
                }
            }
        }

        private uint _zoomLevel = 100;

        /// <summary>The control's own zoom, in percent; 100 is unzoomed.</summary>
        protected uint ZoomLevel => _zoomLevel;

        internal const uint MaxZoom = 300;

        /// <summary>
        /// After an automatic reconnection the control's zoom is not known to match the cached
        /// value, so the next request writes it whatever it is.
        /// </summary>
        protected void ForgetZoom() => _zoomLevel = 0;

        /// <summary>
        /// Enlarges the session picture by <paramref name="zoom"/> percent. Lab trace (2026-10-20):
        /// SmartSizing only ever shrinks a session to its surface; a session smaller than the
        /// surface stays at its own size, centred. The control's zoom enlarges it, and is accepted
        /// for any percentage, but only while SmartSizing is off (0x80070032 otherwise), so this
        /// turns SmartSizing off first.
        /// </summary>
        protected bool TrySetZoom(uint zoom)
        {
            zoom = Math.Clamp(zoom, 100u, MaxZoom);
            if (_rdpClient == null || zoom == _zoomLevel)
                return _rdpClient != null;
            try
            {
                if (zoom > 100 && _rdpClient.AdvancedSettings2.SmartSizing)
                    _rdpClient.AdvancedSettings2.SmartSizing = false;
                object value = zoom;
                // ReSharper disable once UseIndexedProperty
                ((IMsRdpExtendedSettings)_rdpClient).set_Property("ZoomLevel", ref value);
                _zoomLevel = zoom;
                return true;
            }
            catch (Exception ex) when (ex is COMException or InvalidComObjectException)
            {
                Runtime.MessageCollector?.AddMessage(MessageClass.WarningMsg,
                    $"The RDP control refused zoom {zoom} % (HRESULT 0x{ex.HResult:X8}).", true);
                return false;
            }
        }

        internal bool SmartSizeForWindowedFullscreen
        {
            get => SmartSize;
            set => SmartSize = value;
        }

        internal virtual void BeginWindowedFullscreenSizing()
        {
            WindowedFullscreenSizingActive = true;
            Fullscreen = false;
            SmartSize = true;
        }

        internal virtual void UpdateWindowedFullscreenSizing()
        {
            SmartSize = true;
        }

        protected Size WindowedFullscreenDesktopSize
        {
            get
            {
                try { return new Size(_rdpClient.DesktopWidth, _rdpClient.DesktopHeight); }
                catch (COMException) { return Size.Empty; }
                catch (InvalidComObjectException) { return Size.Empty; }
            }
        }

        internal Size WindowedFullscreenDesktopSizeForDiagnostics => WindowedFullscreenDesktopSize;
        internal Size WindowedFullscreenControlSizeForDiagnostics => Control?.Size ?? Size.Empty;
        internal DockStyle WindowedFullscreenControlDockForDiagnostics => Control?.Dock ?? DockStyle.None;

        internal virtual void EndWindowedFullscreenSizing(bool smartSizeBefore)
        {
            try
            {
                // Native fullscreen is deliberately not restored here: the tab must be safely
                // redocked before a later explicit fullscreen request can change its host window.
                Fullscreen = false;
                SmartSize = smartSizeBefore;
            }
            finally
            {
                WindowedFullscreenSizingActive = false;
            }
        }

        public virtual bool Fullscreen
        {
            get => _rdpClient.FullScreen;
            protected set => _rdpClient.FullScreen = value;
        }

        public bool RedirectKeysEnabled => _redirectKeys;

        private bool RedirectKeys
        {
            set
            {
                _redirectKeys = value;
                try
                {
                    if (!_redirectKeys)
                    {
                        return;
                    }

                    Debug.Assert(Convert.ToBoolean(_rdpClient.SecuredSettingsEnabled));
                    IMsRdpClientSecuredSettings msRdpClientSecuredSettings = _rdpClient.SecuredSettings2;
                    msRdpClientSecuredSettings.KeyboardHookMode = 1; // Apply key combinations at the remote server.
                }
                catch (Exception ex)
                {
                    Runtime.MessageCollector.AddExceptionStackTrace(Language.RdpSetRedirectKeysFailed, ex);
                }
            }
        }

        public bool LoadBalanceInfoUseUtf8 { get; set; }

        public bool ViewOnly
        {
            get => _viewOnly;
            set
            {
                if (_viewOnly == value) return;
                _viewOnly = value;

                if (_viewOnly)
                {
                    Application.AddMessageFilter(this);
                }
                else
                {
                    Application.RemoveMessageFilter(this);
                }
                _inputDiagnostics?.Record(RdpInputReason.ControlState);
            }
        }

        #endregion

        #region Constructors

        public RdpProtocol()
        {
            tmrReconnect.Tick += tmrReconnect_Tick;
            _extendedReconnectTimer = new System.Windows.Forms.Timer { Interval = 2000 };
            _extendedReconnectTimer.Tick += ExtendedReconnectTimer_Tick;
            _arcLivenessTimer = new System.Windows.Forms.Timer { Interval = (int)RdpAutoReconnectGate.TouchInterval.TotalMilliseconds };
            _arcLivenessTimer.Tick += ArcLivenessTimer_Tick;
        }

        #endregion

        #region Public Methods

        /// <summary>Correlation id of this session in the runtime diagnostics.</summary>
        internal string DiagnosticSession => _diagnosticRdpSession;

        protected virtual AxHost CreateActiveXRdpClientControl()
        {
            return new RdpActiveXHosts.Client6();
        }

        public override bool Initialize()
        {
            Stopwatch diagnosticsStopwatch = Stopwatch.StartNew();
            // Keep synchronous Initialize for backward compatibility,
            // but use the same logic (minus the await).
            connectionInfo = InterfaceControl.Info;
            Runtime.MessageCollector.AddMessage(MessageClass.DebugMsg, $"Requesting RDP version: {connectionInfo.RdpVersion}. Using: {RdpProtocolVersion}");
            Control = CreateActiveXRdpClientControl();
            OpenTimer?.Mark("control_new");
            Control.Disposed += OnControlDisposed;
            base.Initialize();
            AttachInputDiagnostics();
            OpenTimer?.Mark("host_attach");

            try
            {
                if (!InitializeActiveXControl())
                {
                    RuntimeDiagnostics.RdpPhase(_diagnosticRdpSession, "initialize_failed",
                        diagnosticsStopwatch.ElapsedMilliseconds);
                    return false;
                }

                RdpVersion = new Version(_rdpClient.Version);

                if (RdpVersion < Versions.RDC61)
                {
                    RuntimeDiagnostics.RdpPhase(_diagnosticRdpSession, "version_unsupported",
                        diagnosticsStopwatch.ElapsedMilliseconds, RdpVersion.ToString());
                    return false;
                }

                SetRdpClientPropertiesAsync(false).GetAwaiter().GetResult();
                _inputDiagnostics?.SetPhase(RdpInputPhase.Initialized);
                RuntimeDiagnostics.RdpPhase(_diagnosticRdpSession, "initialized",
                    diagnosticsStopwatch.ElapsedMilliseconds, RdpVersion.ToString());

                return true;
            }
            catch (Exception ex)
            {
                RuntimeDiagnostics.RdpPhase(_diagnosticRdpSession, "initialize_failed",
                    diagnosticsStopwatch.ElapsedMilliseconds);
                Runtime.MessageCollector.AddExceptionStackTrace(Language.RdpSetPropsFailed, ex);
                return false;
            }
        }

        public override async System.Threading.Tasks.Task<bool> InitializeAsync()
        {
            Stopwatch diagnosticsStopwatch = Stopwatch.StartNew();
            connectionInfo = InterfaceControl.Info;
            Runtime.MessageCollector.AddMessage(MessageClass.DebugMsg, $"Requesting RDP version: {connectionInfo.RdpVersion}. Using: {RdpProtocolVersion}");
            Control = CreateActiveXRdpClientControl();
            OpenTimer?.Mark("control_new");
            Control.Disposed += OnControlDisposed;
            base.Initialize();
            AttachInputDiagnostics();
            OpenTimer?.Mark("host_attach");

            try
            {
                if (!await InitializeActiveXControlAsync())
                {
                    RuntimeDiagnostics.RdpPhase(_diagnosticRdpSession, "initialize_failed",
                        diagnosticsStopwatch.ElapsedMilliseconds);
                    return false;
                }

                RdpVersion = new Version(_rdpClient.Version);

                if (RdpVersion < Versions.RDC61)
                {
                    RuntimeDiagnostics.RdpPhase(_diagnosticRdpSession, "version_unsupported",
                        diagnosticsStopwatch.ElapsedMilliseconds, RdpVersion.ToString());
                    return false;
                }

                await SetRdpClientPropertiesAsync(true);
                _inputDiagnostics?.SetPhase(RdpInputPhase.Initialized);
                RuntimeDiagnostics.RdpPhase(_diagnosticRdpSession, "initialized",
                    diagnosticsStopwatch.ElapsedMilliseconds, RdpVersion.ToString());

                return true;
            }
            catch (Exception ex)
            {
                RuntimeDiagnostics.RdpPhase(_diagnosticRdpSession, "initialize_failed",
                    diagnosticsStopwatch.ElapsedMilliseconds);
                Runtime.MessageCollector.AddExceptionStackTrace(Language.RdpSetPropsFailed, ex);
                return false;
            }
        }

        private bool InitializeActiveXControl()
        {
            try
            {
                if (!Properties.OptionsStartupExitPage.Default.DisableRefocus)
                {
                    Control!.GotFocus += RdpClient_GotFocus;
                }

                // Release stuck modifier keys when the RDP control loses focus (#354).
                Control!.Leave += RdpControl_Leave;

                if (Interlocked.Exchange(ref s_anyControlCreated, 1) == 0 && OpenTimer != null)
                    OpenTimer.FirstControl = true;
                Control!.CreateControl();
                OpenTimer?.Mark("control_create");

                // ActiveX controls require the message pump to complete creation.
                // DoEvents() is unavoidable here but introduces re-entrancy risk:
                // the user can interact with the UI while the control is half-initialized.
                // The timeout guard prevents an infinite loop if creation fails silently.
                var deadline = Environment.TickCount64 + 10_000; // 10 second timeout
                while (!Control!.Created)
                {
                    if (Environment.TickCount64 > deadline)
                    {
                        Runtime.MessageCollector.AddMessage(MessageClass.ErrorMsg,
                            "RDP ActiveX control creation timed out after 10 seconds.");
                        Control.Dispose();
                        return false;
                    }
                    Thread.Sleep(10);
                    Application.DoEvents();
                }

                _rdpClient = (MsRdpClient6NotSafeForScripting)((AxHost)Control).GetOcx()!;
                OpenTimer?.Mark("control_wait");

                return true;
            }
            catch (COMException ex)
            {
                if (ex.Message.Contains("CLASS_E_CLASSNOTAVAILABLE", StringComparison.Ordinal))
                {
                    Runtime.MessageCollector.AddMessage(MessageClass.ErrorMsg, string.Format(CultureInfo.InvariantCulture, Language.RdpProtocolVersionNotSupported, connectionInfo.RdpVersion));
                }
                else
                {
                    Runtime.MessageCollector.AddExceptionMessage(Language.RdpControlCreationFailed, ex);
                }
                Control?.Dispose();
                return false;
            }
        }

        private async System.Threading.Tasks.Task<bool> InitializeActiveXControlAsync()
        {
            try
            {
                if (!Properties.OptionsStartupExitPage.Default.DisableRefocus)
                {
                    Control!.GotFocus += RdpClient_GotFocus;
                }

                // Release stuck modifier keys when the RDP control loses focus (#354).
                Control!.Leave += RdpControl_Leave;

                if (Interlocked.Exchange(ref s_anyControlCreated, 1) == 0 && OpenTimer != null)
                    OpenTimer.FirstControl = true;
                Control!.CreateControl();
                OpenTimer?.Mark("control_create");

                var deadline = Environment.TickCount64 + 10_000;
                while (!Control!.Created)
                {
                    if (Environment.TickCount64 > deadline)
                    {
                        Runtime.MessageCollector.AddMessage(MessageClass.ErrorMsg,
                            "RDP ActiveX control creation timed out after 10 seconds.");
                        Control.Dispose();
                        return false;
                    }

                    await System.Threading.Tasks.Task.Delay(10);
                }

                _rdpClient = (MsRdpClient6NotSafeForScripting)((AxHost)Control).GetOcx()!;
                OpenTimer?.Mark("control_wait");

                return true;
            }
            catch (COMException ex)
            {
                if (ex.Message.Contains("CLASS_E_CLASSNOTAVAILABLE", StringComparison.Ordinal))
                {
                    Runtime.MessageCollector.AddMessage(MessageClass.ErrorMsg, string.Format(CultureInfo.InvariantCulture, Language.RdpProtocolVersionNotSupported, connectionInfo.RdpVersion));
                }
                else
                {
                    Runtime.MessageCollector.AddExceptionMessage(Language.RdpControlCreationFailed, ex);
                }
                Control?.Dispose();
                return false;
            }
        }

        public override bool Connect()
        {
            loginComplete = false;
            _inputDiagnostics?.SetPhase(RdpInputPhase.Connecting);
            SetEventHandlers();
            _phaseClock.Connect();
            RuntimeDiagnostics.RdpPhase(_diagnosticRdpSession, "connect_requested", 0,
                RdpVersion?.ToString());

            try
            {
                // After Initialize and the derived PostInitialize: this is what Connect will use.
                LogAppliedShape();
                OpenTimer?.Mark("shape_log");
                SnapshotLinkProbeTarget();
                _rdpClient.Connect();
                base.Connect();

                return true;
            }
            catch (Exception ex)
            {
                RuntimeDiagnostics.RdpPhase(_diagnosticRdpSession, "connect_failed",
                    _phaseClock.ElapsedMs, RdpVersion?.ToString());
                Runtime.MessageCollector.AddExceptionStackTrace(Language.ConnectionOpenFailed, ex);
            }

            return false;
        }

        public override void Disconnect()
        {
            try
            {
                _rdpClient.Disconnect();
            }
            catch (Exception ex)
            {
                Runtime.MessageCollector.AddExceptionStackTrace(Language.RdpDisconnectFailed, ex);
                Close();
            }
        }

        public override void Close()
        {
            if (Interlocked.Exchange(ref _closeStarted, 1) != 0) return;
            NoteCloseRequested("protocol_close");
            StopLinkProbe();
            void PrepareClose()
            {
                _inputDiagnostics?.SetPhase(RdpInputPhase.Closing);
                if (_rdpClient == null || Control?.IsDisposed != false) return;
                RemoveEventHandlers();
                if (_rdpClient.Connected == 1)
                {
                    _rdpClient.Disconnect();
                    _disconnectRequested = true;
                    ClosePathDiagnostics.Log("RDP Disconnect requested before closing the window");
                }
            }
            try
            {
                // FormClosing returns before ProtocolBase's worker reaches the UI thread.
                // Request native disconnect now, while the session window is still usable.
                if (Control is { IsHandleCreated: true, IsDisposed: false } && Control.InvokeRequired)
                    Control.Invoke((Action)PrepareClose);
                else
                    PrepareClose();
            }
            catch (Exception ex)
            {
                ClosePathDiagnostics.Log($"RDP early Disconnect: {ex.GetType().Name} 0x{ex.HResult:X8}");
            }
            finally { base.Close(); }
        }

        public void ToggleFullscreen()
        {
            try
            {
                bool goingFullscreen = !Fullscreen;
                if (goingFullscreen)
                {
                    // Save current SmartSize state and enable SmartSize so the remote desktop
                    // content fills the entire fullscreen window, preventing black borders (#1402).
                    _smartSizeBeforeFullscreen = SmartSize;
                    SmartSize = true;
                }
                Fullscreen = goingFullscreen;
            }
            catch (Exception ex)
            {
                Runtime.MessageCollector.AddExceptionStackTrace(Language.RdpToggleFullscreenFailed, ex);
            }
        }

        public virtual void ToggleSmartSize()
        {
            try
            {
                SmartSize = !SmartSize;
            }
            catch (Exception ex)
            {
                Runtime.MessageCollector.AddExceptionStackTrace(Language.RdpToggleSmartSizeFailed, ex);
            }
        }

        /// <summary>
        /// Moves a fullscreen RDP session to the specified monitor by finding the
        /// RDP container window and repositioning it with SetWindowPos.
        /// </summary>
        public void MoveFullscreenToMonitor(Screen targetScreen)
        {
            if (!Fullscreen) return;

            try
            {
                System.Threading.Tasks.Task.Run(async () =>
                {
                    try
                    {
                        for (int i = 0; i < 10; i++)
                        {
                            await System.Threading.Tasks.Task.Delay(50);

                            if (_frmMain == null || _frmMain.IsDisposed) return;

                            bool moved = false;
                            _frmMain.Invoke((MethodInvoker)delegate
                            {
                                IntPtr hwnd = NativeMethods.GetForegroundWindow();
                                if (hwnd == IntPtr.Zero) return;

                                StringBuilder className = new StringBuilder(256);
                                _ = NativeMethods.GetClassName(hwnd, className, className.Capacity);
                                string cls = className.ToString();

                                if (cls.Contains("TscShellContainerClass", StringComparison.Ordinal) || cls.Contains("UIContainerClass", StringComparison.Ordinal))
                                {
                                    Rectangle bounds = targetScreen.Bounds;
                                    NativeMethods.SetWindowPos(hwnd, IntPtr.Zero,
                                        bounds.X, bounds.Y, bounds.Width, bounds.Height,
                                        NativeMethods.SWP_NOZORDER | NativeMethods.SWP_FRAMECHANGED | NativeMethods.SWP_NOACTIVATE);
                                    moved = true;
                                }
                            });

                            if (moved) break;
                        }
                    }
                    catch (Exception ex)
                    {
                        Runtime.MessageCollector.AddExceptionStackTrace("Error moving RDP fullscreen to monitor", ex, MessageClass.WarningMsg, false);
                    }
                });
            }
            catch (Exception ex)
            {
                Runtime.MessageCollector.AddExceptionStackTrace("Error initiating RDP fullscreen monitor move", ex, MessageClass.WarningMsg, false);
            }
        }

        /// <summary>
        /// Sends Ctrl+Alt+End to the active RDP session via the IMsRdpClientNonScriptable COM API.
        /// Ctrl+Alt+End maps to Ctrl+Alt+Del on the remote host, bypassing keyboard interception
        /// by intermediate RDP sessions (works for nested/jump-box scenarios).
        /// </summary>
        public void SendCtrlAltEnd()
        {
            try
            {
                if (Control == null) return;
                var nonScriptable = (IMsRdpClientNonScriptable)((AxHost)Control).GetOcx()!;

                const int VK_CONTROL = 0x11;
                const int VK_MENU = 0x12;
                const int VK_END = 0x23;

                bool keyDown = false;
                bool keyUp = true;
                int vkCtrl = VK_CONTROL;
                int vkAlt = VK_MENU;
                int vkEnd = VK_END;

                nonScriptable.SendKeys(1, ref keyDown, ref vkCtrl);
                nonScriptable.SendKeys(1, ref keyDown, ref vkAlt);
                nonScriptable.SendKeys(1, ref keyDown, ref vkEnd);
                nonScriptable.SendKeys(1, ref keyUp, ref vkEnd);
                nonScriptable.SendKeys(1, ref keyUp, ref vkAlt);
                nonScriptable.SendKeys(1, ref keyUp, ref vkCtrl);
            }
            catch (Exception ex)
            {
                Runtime.MessageCollector.AddExceptionStackTrace("Failed to send Ctrl+Alt+End to RDP session", ex);
            }
        }

        /// <summary>
        /// Toggles whether the RDP ActiveX control will capture and send input events to the remote host.
        /// The local host will continue to receive data from the remote host regardless of this setting.
        /// </summary>
        public void ToggleViewOnly()
        {
            try
            {
                ViewOnly = !ViewOnly;
            }
            catch
            {
                Runtime.MessageCollector.AddMessage(MessageClass.WarningMsg, $"Could not toggle view only mode for host {connectionInfo.Hostname}");
            }
        }

        public override void Focus()
        {
            _inputDiagnostics?.Record(RdpInputReason.FocusRequested);
            try
            {
                if (Control is { ContainsFocus: false })
                {
                    Control.Focus();
                }
            }
            catch (Exception ex)
            {
                Runtime.MessageCollector.AddExceptionStackTrace(Language.RdpFocusFailed, ex);
            }
            finally
            {
                _inputDiagnostics?.Record(RdpInputReason.FocusReturned);
            }
        }

        private void AttachInputDiagnostics()
        {
            try
            {
                _inputDiagnostics?.Dispose();
                _inputDiagnostics = null;
                _inputDiagnostics = new RdpInputDiagnostics(Control!, _diagnosticRdpSession,
                    () => (_viewOnly, _redirectKeys, Properties.OptionsStartupExitPage.Default.DisableRefocus));
            }
            catch (Exception ex)
            {
                try { RuntimeDiagnostics.SafeException("rdp_input", ex); }
                catch { /* Diagnostics must not prevent an RDP connection opening. */ }
            }
        }

        public bool PreFilterMessage(ref System.Windows.Forms.Message m)
        {
            if (!_viewOnly || Control == null || Control.IsDisposed || !Control.Created) return false;

            // Only filter messages for the RDP control and its children
            if (m.HWnd == Control.Handle || IsChild(Control.Handle, m.HWnd))
            {
                const int WM_KEYFIRST = 0x0100;
                const int WM_KEYLAST = 0x0109;
                const int WM_MOUSEFIRST = 0x0200;
                const int WM_MOUSELAST = 0x020D;

                if ((m.Msg >= WM_KEYFIRST && m.Msg <= WM_KEYLAST) ||
                    (m.Msg >= WM_MOUSEFIRST && m.Msg <= WM_MOUSELAST))
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// Determines if this version of the RDP client
        /// is supported on this machine.
        /// </summary>
        /// <returns></returns>
        public bool RdpVersionSupported()
        {
            try
            {
                using AxHost control = CreateActiveXRdpClientControl();
                control.CreateControl();
                return true;
            }
            catch
            {
                return false;
            }
        }
        #endregion

        #region Private Methods

        protected static class Versions
        {
            // https://en.wikipedia.org/wiki/Remote_Desktop_Protocol
            public static readonly Version RDC60 = new(6, 0, 6000);
            public static readonly Version RDC61 = new(6, 0, 6001);
            public static readonly Version RDC70 = new(6, 1, 7600);
            public static readonly Version RDC80 = new(6, 2, 9200);
            public static readonly Version RDC81 = new(6, 3, 9600);
            public static readonly Version RDC100 = new(10, 0, 0);
        }

        private async System.Threading.Tasks.Task SetRdpClientPropertiesAsync(bool asyncCredentials)
        {
            // Fix for #1005: Gateway Authentication box hidden behind other windows
            try
            {
                // Use dynamic to set UIParentWindowHandle to avoid manual construction of _RemotableHandle
                // which is required by the strongly-typed interface method in the interop assembly.
                if (_rdpClient is IMsRdpClientNonScriptable3)
                {
                    ((dynamic)_rdpClient).UIParentWindowHandle = _frmMain.Handle;
                    _uiParentApplied = true;
                }
            }
            catch (Exception ex)
            {
                if (ex is RuntimeBinderException or MissingMemberException or NotSupportedException)
                {
                    RuntimeDiagnostics.RdpCapability("ui_parent_window_handle", false);
                }
                else
                {
                    RuntimeDiagnostics.SafeException("rdp_parent_window_handle", ex);
                    Runtime.MessageCollector.AddMessage(MessageClass.WarningMsg,
                        "RDP client parent-window integration failed; continuing without it.", true);
                }
            }

            // https://learn.microsoft.com/en-us/windows-server/remote/remote-desktop-services/clients/rdp-files

            OpenTimer?.Mark("ui_parent");
            _rdpClient.Server = connectionInfo.Hostname;

            await SetCredentialsAsync(asyncCredentials);
            OpenTimer?.Mark("credentials");
            ObjectDisposedException.ThrowIf(InterfaceControl.IsDisposed || Control!.IsDisposed, InterfaceControl);
            SetResolution();
            SetMultimon();
            _rdpClient.FullScreenTitle = connectionInfo.Name;

            _alertOnIdleDisconnect = connectionInfo.RDPAlertIdleTimeout;
            _rdpClient.AdvancedSettings2.MinutesToIdleTimeout = connectionInfo.RDPMinutesToIdleTimeout;

            #region Remote Desktop Services
            _rdpClient.SecuredSettings2.StartProgram = connectionInfo.RDPStartProgram;
            _rdpClient.SecuredSettings2.WorkDir = connectionInfo.RDPStartProgramWorkDir;
            #endregion

            //not user changeable
            _rdpClient.AdvancedSettings2.GrabFocusOnConnect = true;
            _rdpClient.AdvancedSettings3.EnableAutoReconnect = true;
            try
            {
                int reconnectCount = Settings.Default.RdpReconnectionCount;
                if (reconnectCount > 20)
                {
                    _rdpClient.AdvancedSettings3.MaxReconnectAttempts = 20;
                    _extendedReconnectAttemptsRemaining = reconnectCount - 20;
                }
                else
                {
                    _rdpClient.AdvancedSettings3.MaxReconnectAttempts = reconnectCount;
                    _extendedReconnectAttemptsRemaining = 0;
                }
            }
            catch (Exception ex)
            {
                Runtime.MessageCollector.AddExceptionMessage($"Failed to set RDP MaxReconnectAttempts to {Settings.Default.RdpReconnectionCount}. Reverting to default maximum (20).", ex, MessageClass.WarningMsg, false);
                _rdpClient.AdvancedSettings3.MaxReconnectAttempts = 20;
                _extendedReconnectAttemptsRemaining = 0;
            }
            _rdpClient.AdvancedSettings2.keepAliveInterval = 60000; //in milliseconds (10,000 = 10 seconds)
            _rdpClient.AdvancedSettings5.AuthenticationLevel = 0;
            _rdpClient.AdvancedSettings2.EncryptionEnabled = 1;

            _rdpClient.AdvancedSettings2.overallConnectionTimeout = Settings.Default.ConRDPOverallConnectionTimeout;

            _rdpClient.AdvancedSettings2.BitmapPeristence = Convert.ToInt32(connectionInfo.CacheBitmaps);

            if (RdpVersion >= Versions.RDC61)
            {
                _rdpClient.AdvancedSettings7.EnableCredSspSupport = connectionInfo.UseCredSsp;
            }
            
            SetUseConsoleSession();
            SetPort();
            RedirectKeys = connectionInfo.RedirectKeys;
            OpenTimer?.Mark("settings");
            SetRedirection();
            OpenTimer?.Mark("redirection");
            SetAuthenticationLevel();
            SetLoadBalanceInfo();
            await SetRdGatewayAsync(asyncCredentials);
            OpenTimer?.Mark("gateway");
            ObjectDisposedException.ThrowIf(InterfaceControl.IsDisposed || Control!.IsDisposed, InterfaceControl);
            ViewOnly = Force.HasFlag(ConnectionInfo.Force.ViewOnly);

            _rdpClient.ColorDepth = (int)connectionInfo.Colors;

            SetPerformanceFlags();
            OpenTimer?.Mark("perf_flags");
            SetRdpSignature();

            _rdpClient.ConnectingText = Language.Connecting;
            OpenTimer?.Mark("props_rest");
        }

        protected object? GetExtendedProperty(string property)
        {
            try
            {
                // ReSharper disable once UseIndexedProperty
                return ((IMsRdpExtendedSettings)_rdpClient).get_Property(property);
            }
            catch (Exception ex)
            {
                Runtime.MessageCollector.AddExceptionMessage($"Error getting extended RDP property '{property}'", ex, MessageClass.WarningMsg, false);
                return null;
            }
        }

        protected void SetExtendedProperty(string property, object value, bool silent = false)
        {
            try
            {
                // ReSharper disable once UseIndexedProperty
                ((IMsRdpExtendedSettings)_rdpClient).set_Property(property, ref value);
                if (property is "EnableRdsAadAuth" or "RedirectWebAuthn")
                    DevLog.Write($"RDP authentication setting {property}: requested={value}; accepted by control (sign-in not verified)");
            }
            catch (COMException ex) when (silent && ex.HResult == unchecked((int)0x8000FFFF))
            {
                if (property is "EnableRdsAadAuth" or "RedirectWebAuthn")
                {
                    DevLog.Write($"RDP authentication setting {property}: requested={value}; rejected HRESULT=0x{ex.HResult:X8}");
                    if (value is true)
                        Runtime.MessageCollector.AddMessage(MessageClass.WarningMsg,
                            $"The RDP control rejected the requested {property} setting (HRESULT 0x{ex.HResult:X8}). The requested authentication flow may be unavailable.", false);
                }
                // Silently ignore E_UNEXPECTED for non-essential properties (#1693).
                // Older RDP clients don't support certain extended properties like scale factors.
            }
            catch (Exception ex)
            {
                if (property is "EnableRdsAadAuth" or "RedirectWebAuthn")
                    DevLog.Write($"RDP authentication setting {property}: requested={value}; rejected HRESULT=0x{ex.HResult:X8}");
                Runtime.MessageCollector.AddExceptionMessage($"Error setting extended RDP property '{property}'", ex, MessageClass.WarningMsg, false);
            }
        }

        private async System.Threading.Tasks.Task SetRdGatewayAsync(bool asyncCredentials)
        {
            try
            {
                if (_rdpClient.TransportSettings.GatewayIsSupported == 0)
                {
                    Runtime.MessageCollector.AddMessage(MessageClass.InformationMsg, Language.RdpGatewayNotSupported, true);
                    return;
                }

                Runtime.MessageCollector.AddMessage(MessageClass.InformationMsg, Language.RdpGatewayIsSupported, true);

                string gatewayHostname = connectionInfo.RDGatewayHostname ?? string.Empty;
                if (!ShouldApplyExplicitGatewaySettings(connectionInfo.RDGatewayUsageMethod, gatewayHostname)) return;

                // USE GATEWAY
                _rdpClient.TransportSettings.GatewayUsageMethod = (uint)connectionInfo.RDGatewayUsageMethod;
                _rdpClient.TransportSettings.GatewayHostname = gatewayHostname;
                _rdpClient.TransportSettings.GatewayProfileUsageMethod = 1; // TSC_PROXY_PROFILE_MODE_EXPLICIT
                if (connectionInfo.RDGatewayUseConnectionCredentials == RDGatewayUseConnectionCredentials.SmartCard)
                {
                    _rdpClient.TransportSettings.GatewayCredsSource = 1; // TSC_PROXY_CREDS_MODE_SMARTCARD
                }

                if (RdpVersion < Versions.RDC61 || Force.HasFlag(ConnectionInfo.Force.NoCredentials)) return;

                switch (connectionInfo.RDGatewayUseConnectionCredentials)
                {
                    case RDGatewayUseConnectionCredentials.Yes:
                        _rdpClient.TransportSettings2.GatewayCredSharing = 0;
                        _rdpClient.TransportSettings2.GatewayUsername = connectionInfo.Username;
                        //_rdpClient.TransportSettings2.GatewayPassword = connectionInfo.Password.ConvertToUnsecureString();
                        _rdpClient.TransportSettings2.GatewayPassword = connectionInfo.Password;
                        _rdpClient.TransportSettings2.GatewayDomain = connectionInfo?.Domain;
                        break;
                    case RDGatewayUseConnectionCredentials.SmartCard:
                        _rdpClient.TransportSettings2.GatewayCredSharing = 0;
                        break;
                    default:
                    {
                        _rdpClient.TransportSettings2.GatewayCredSharing = 0;

                            string gwu = connectionInfo.RDGatewayUsername;
                            string gwp = connectionInfo.RDGatewayPassword;
                            string gwd = connectionInfo.RDGatewayDomain;
                            string pkey = "";

                        // access secret server api if necessary
                        if (InterfaceControl.Info.RDGatewayExternalCredentialProvider is ExternalCredentialProvider.DelineaSecretServer
                            or ExternalCredentialProvider.ClickstudiosPasswordState or ExternalCredentialProvider.OnePassword
                            or ExternalCredentialProvider.PasswordSafe or ExternalCredentialProvider.VaultOpenbao)
                        {
                            if (asyncCredentials && InterfaceControl.Info.RDGatewayExternalCredentialProvider == ExternalCredentialProvider.OnePassword)
                                (gwu, gwp, gwd, pkey) = await ReadOnePasswordAsync(connectionInfo.RDGatewayUserViaAPI, gwu, gwp, gwd, pkey);
                            else
                                ReadGatewayExternalCredential(ref gwu, ref gwp, ref gwd, ref pkey);
                            if (InterfaceControl.IsDisposed || Control!.IsDisposed)
                                return;
                        }


                            if (connectionInfo.RDGatewayUseConnectionCredentials != RDGatewayUseConnectionCredentials.AccessToken)
                        {
                            _rdpClient.TransportSettings2.GatewayUsername = gwu;
                            _rdpClient.TransportSettings2.GatewayPassword = gwp;
                            _rdpClient.TransportSettings2.GatewayDomain = gwd;
                        }
                        else
                        {
                            //TODO: should we check client version and throw if it is less than 7
                        }
                        
                        break;
                    }
                }
            }
            catch (Exception ex)
            {
                Runtime.MessageCollector.AddExceptionStackTrace(Language.RdpSetGatewayFailed, ex);
            }
        }

        private static bool ShouldApplyExplicitGatewaySettings(RDGatewayUsageMethod usageMethod, string gatewayHostname)
        {
            if (usageMethod == RDGatewayUsageMethod.Never)
            {
                return false;
            }

            if (usageMethod != RDGatewayUsageMethod.Detect)
            {
                return true;
            }

            if (string.IsNullOrWhiteSpace(gatewayHostname))
            {
                return false;
            }

            return Uri.CheckHostName(gatewayHostname.Trim()) != UriHostNameType.Unknown;
        }

        /// <summary>
        /// When a username contains a backslash-separated domain prefix (e.g. <c>AzureAD\user@domain.com</c>
        /// or <c>CORP\john</c>), splits it into the domain part and the bare username so that the RDP
        /// control receives them as separate fields.  If the username contains no backslash the values are
        /// returned unchanged.
        /// </summary>
        internal static (string username, string domain) ParseDomainFromUsername(string username)
        {
            if (string.IsNullOrEmpty(username))
                return (username, string.Empty);

            int slashIdx = username.IndexOf('\\');
            if (slashIdx < 0)
                return (username, string.Empty);

            return (username.Substring(slashIdx + 1), username.Substring(0, slashIdx));
        }

        private void SetUseConsoleSession()
        {
            try
            {
                bool value;

                if (Force.HasFlag(ConnectionInfo.Force.UseConsoleSession))
                {
                    value = true;
                }
                else if (Force.HasFlag(ConnectionInfo.Force.DontUseConsoleSession))
                {
                    value = false;
                }
                else
                {
                    value = connectionInfo.UseConsoleSession;
                }

                if (RdpVersion >= Versions.RDC61)
                {
                    Runtime.MessageCollector.AddMessage(MessageClass.InformationMsg, string.Format(CultureInfo.InvariantCulture, Language.RdpSetConsoleSwitch, RdpVersion), true);
                    _rdpClient.AdvancedSettings7.ConnectToAdministerServer = value;
                }
                else
                {
                    Runtime.MessageCollector.AddMessage(MessageClass.InformationMsg, $"{string.Format(CultureInfo.InvariantCulture, Language.RdpSetConsoleSwitch, RdpVersion)}{Environment.NewLine}No longer supported in this RDP version. Reference: https://msdn.microsoft.com/en-us/library/aa380863(v=vs.85).aspx", true);
                    // ConnectToServerConsole is deprecated
                    //https://msdn.microsoft.com/en-us/library/aa380863(v=vs.85).aspx
                    //_rdpClient.AdvancedSettings2.ConnectToServerConsole = value;
                }
            }
            catch (Exception ex)
            {
                Runtime.MessageCollector.AddExceptionStackTrace(Language.RdpSetConsoleSessionFailed, ex);
            }
        }

        /// <summary>
        /// Moved verbatim out of the connect path so that compiling the connect method does not
        /// load ExternalConnectors.dll: a connection that uses no external credential provider
        /// never calls this, and works even when the DLL has been quarantined (#192).
        /// </summary>
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private void ReadGatewayExternalCredential(ref string gwu, ref string gwp, ref string gwd, ref string pkey)
        {
            if (InterfaceControl.Info.RDGatewayExternalCredentialProvider == ExternalCredentialProvider.DelineaSecretServer)
            {
                try
                {
                    string RDGUserViaAPI = InterfaceControl.Info.RDGatewayUserViaAPI;
                    ExternalConnectors.DSS.SecretServerInterface.FetchSecretFromServer($"{RDGUserViaAPI}", out gwu, out gwp, out gwd, out pkey);
                }
                catch (Exception ex)
                {
                    Event_ErrorOccured(this, "Secret Server Interface Error: " + ex.Message, 0);
                }
            }
            else if (InterfaceControl.Info.RDGatewayExternalCredentialProvider == ExternalCredentialProvider.ClickstudiosPasswordState)
            {
                try
                {
                    string RDGUserViaAPI = InterfaceControl.Info.RDGatewayUserViaAPI;
                    ExternalConnectors.CPS.PasswordstateInterface.FetchSecretFromServer($"{RDGUserViaAPI}", out gwu, out gwp, out gwd, out pkey);
                }
                catch (Exception ex)
                {
                    Event_ErrorOccured(this, "Passwordstate Interface Error: " + ex.Message, 0);
                }
            }
            else if (InterfaceControl.Info.RDGatewayExternalCredentialProvider == ExternalCredentialProvider.OnePassword)
            {
                try
                {
                    string RDGUserViaAPI = InterfaceControl.Info.RDGatewayUserViaAPI;
                    ExternalConnectors.OP.OnePasswordCli.ReadPassword($"{RDGUserViaAPI}", out gwu, out gwp, out gwd, out pkey);
                }
                catch (ExternalConnectors.OP.OnePasswordCliException ex)
                {
                    Runtime.MessageCollector.AddMessage(MessageClass.InformationMsg, Language.ECPOnePasswordCommandLine + ": " + ex.Arguments);
                    Runtime.MessageCollector.AddMessage(MessageClass.ErrorMsg, Language.ECPOnePasswordReadFailed + Environment.NewLine + ex.Message);
                }
            }
            else if (InterfaceControl.Info.RDGatewayExternalCredentialProvider == ExternalCredentialProvider.PasswordSafe)
            {
                try
                {
                    string RDGUserViaAPI = InterfaceControl.Info.RDGatewayUserViaAPI;
                    ExternalConnectors.PasswordSafe.PasswordSafeCli.ReadPassword($"{RDGUserViaAPI}", out gwu, out gwp, out gwd, out pkey);
                }
                catch (ExternalConnectors.PasswordSafe.PasswordSafeCliException ex)
                {
                    Runtime.MessageCollector.AddMessage(MessageClass.InformationMsg, Language.ECPPasswordSafeCommandLine + ": " + ex.Arguments);
                    Runtime.MessageCollector.AddMessage(MessageClass.ErrorMsg, Language.ECPPasswordSafeReadFailed + Environment.NewLine + ex.Message);
                }
            }
            else if (InterfaceControl.Info.RDGatewayExternalCredentialProvider == ExternalCredentialProvider.VaultOpenbao)
            {
                try {
                    if (connectionInfo.VaultOpenbaoSecretEngine == VaultOpenbaoSecretEngine.Kv)
                        gwu = connectionInfo.RDGatewayUsername;
                    ExternalConnectors.VO.VaultOpenbao.ReadPasswordRDP((int)connectionInfo.VaultOpenbaoSecretEngine, connectionInfo.VaultOpenbaoMount, connectionInfo.VaultOpenbaoRole, ref gwu, out gwp);
                } catch (ExternalConnectors.VO.VaultOpenbaoException ex) {
                    Event_ErrorOccured(this, "Secret Server Interface Error: " + ex.Message, 0);
                }
            }
        }

        /// <summary>
        /// Moved verbatim out of the connect path so that compiling the connect method does not
        /// load ExternalConnectors.dll: a connection that uses no external credential provider
        /// never calls this, and works even when the DLL has been quarantined (#192).
        /// </summary>
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private void ReadExternalCredential(string userViaApi, ref string userName, ref string password, ref string domain, ref string pkey)
        {
            if (InterfaceControl.Info.ExternalCredentialProvider == ExternalCredentialProvider.DelineaSecretServer)
            {
                try
                {
                    ExternalConnectors.DSS.SecretServerInterface.FetchSecretFromServer($"{userViaApi}", out userName, out password, out domain, out pkey);
                }
                catch (Exception ex)
                {
                    Event_ErrorOccured(this, "Secret Server Interface Error: " + ex.Message, 0);
                }
            }
            else if (InterfaceControl.Info.ExternalCredentialProvider == ExternalCredentialProvider.ClickstudiosPasswordState)
            {
                try
                {
                    ExternalConnectors.CPS.PasswordstateInterface.FetchSecretFromServer($"{userViaApi}", out userName, out password, out domain, out pkey);
                }
                catch (Exception ex)
                {
                    Event_ErrorOccured(this, "Passwordstate Interface Error: " + ex.Message, 0);
                }
            }
            else if (InterfaceControl.Info.ExternalCredentialProvider == ExternalCredentialProvider.OnePassword)
            {
                try
                {
                    ExternalConnectors.OP.OnePasswordCli.ReadPassword($"{userViaApi}", out userName, out password, out domain, out pkey);
                }
                catch (ExternalConnectors.OP.OnePasswordCliException ex)
                {
                    Runtime.MessageCollector.AddMessage(MessageClass.InformationMsg, Language.ECPOnePasswordCommandLine + ": " + ex.Arguments);
                    Runtime.MessageCollector.AddMessage(MessageClass.ErrorMsg, Language.ECPOnePasswordReadFailed + Environment.NewLine + ex.Message);
                }
            }
            else if (InterfaceControl.Info.ExternalCredentialProvider == ExternalCredentialProvider.PasswordSafe)
            {
                try
                {
                    ExternalConnectors.PasswordSafe.PasswordSafeCli.ReadPassword($"{userViaApi}", out userName, out password, out domain, out pkey);
                }
                catch (ExternalConnectors.PasswordSafe.PasswordSafeCliException ex)
                {
                    Runtime.MessageCollector.AddMessage(MessageClass.InformationMsg, Language.ECPPasswordSafeCommandLine + ": " + ex.Arguments);
                    Runtime.MessageCollector.AddMessage(MessageClass.ErrorMsg, Language.ECPPasswordSafeReadFailed + Environment.NewLine + ex.Message);
                }
            }
            else if (InterfaceControl.Info.ExternalCredentialProvider == ExternalCredentialProvider.VaultOpenbao) {
                try {
                    if(connectionInfo.VaultOpenbaoSecretEngine == VaultOpenbaoSecretEngine.Kv)
                        userName = connectionInfo.Username ?? "";
                    ExternalConnectors.VO.VaultOpenbao.ReadPasswordRDP((int)connectionInfo.VaultOpenbaoSecretEngine, connectionInfo.VaultOpenbaoMount ?? "", connectionInfo.VaultOpenbaoRole ?? "", ref userName, out password);
                } catch (ExternalConnectors.VO.VaultOpenbaoException ex) {
                    Event_ErrorOccured(this, "Secret Server Interface Error: " + ex.Message, 0);
                }
            }
            else if (InterfaceControl.Info.ExternalCredentialProvider == ExternalCredentialProvider.LAPS)
            {
                try
                {
                    ExternalConnectors.LAPS.LAPSHelper.QueryLAPSPassword(connectionInfo.Hostname, out userName, out password, out domain);
                }
                catch (ExternalConnectors.LAPS.LAPSException ex)
                {
                    Runtime.MessageCollector.AddMessage(MessageClass.ErrorMsg, Language.ECPLAPSQueryFailed + Environment.NewLine + ex.Message);
                }
            }
        }

        /// <summary>
        /// Moved verbatim out of the connect path so that compiling the connect method does not
        /// load ExternalConnectors.dll: a connection that uses no external credential provider
        /// never calls this, and works even when the DLL has been quarantined (#192).
        /// </summary>
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private void ReadDefaultExternalCredential(ref string userName, ref string password, ref string domain, ref string pkey)
        {
            switch (Properties.OptionsCredentialsPage.Default.ExternalCredentialProviderDefault)
            {
                case ExternalCredentialProvider.DelineaSecretServer:
                    try
                    {
                        ExternalConnectors.DSS.SecretServerInterface.FetchSecretFromServer(
                            Properties.OptionsCredentialsPage.Default.UserViaAPIDefault, out userName, out password, out domain, out pkey);
                    }
                    catch (Exception ex)
                    {
                        Event_ErrorOccured(this, "Secret Server Interface Error: " + ex.Message, 0);
                    }

                    break;
                case ExternalCredentialProvider.ClickstudiosPasswordState:
                    try
                    {
                        ExternalConnectors.CPS.PasswordstateInterface.FetchSecretFromServer(
                            Properties.OptionsCredentialsPage.Default.UserViaAPIDefault, out userName, out password, out domain, out pkey);
                    }
                    catch (Exception ex)
                    {
                        Event_ErrorOccured(this, "Passwordstate Interface Error: " + ex.Message, 0);
                    }

                    break;
                case ExternalCredentialProvider.OnePassword:
                    try
                    {
                        ExternalConnectors.OP.OnePasswordCli.ReadPassword(
                            Properties.OptionsCredentialsPage.Default.UserViaAPIDefault, out userName, out password, out domain, out pkey);
                    }
                    catch (ExternalConnectors.OP.OnePasswordCliException ex)
                    {
                        Runtime.MessageCollector.AddMessage(MessageClass.InformationMsg, Language.ECPOnePasswordCommandLine + ": " + ex.Arguments);
                        Runtime.MessageCollector.AddMessage(MessageClass.ErrorMsg, Language.ECPOnePasswordReadFailed + Environment.NewLine + ex.Message);
                    }

                    break;
                case ExternalCredentialProvider.PasswordSafe:
                    try
                    {
                        ExternalConnectors.PasswordSafe.PasswordSafeCli.ReadPassword(
                            Properties.OptionsCredentialsPage.Default.UserViaAPIDefault, out userName, out password, out domain, out pkey);
                    }
                    catch (ExternalConnectors.PasswordSafe.PasswordSafeCliException ex)
                    {
                        Runtime.MessageCollector.AddMessage(MessageClass.InformationMsg, Language.ECPPasswordSafeCommandLine + ": " + ex.Arguments);
                        Runtime.MessageCollector.AddMessage(MessageClass.ErrorMsg, Language.ECPPasswordSafeReadFailed + Environment.NewLine + ex.Message);
                    }

                    break;
            }
        }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private static async System.Threading.Tasks.Task<(string Username, string Password, string Domain, string PrivateKey)>
            ReadOnePasswordAsync(string reference, string username, string password, string domain, string privateKey)
        {
            try
            {
                return await ExternalConnectors.OP.OnePasswordCli.ReadPasswordAsync(reference);
            }
            catch (ExternalConnectors.OP.OnePasswordCliException ex)
            {
                Runtime.MessageCollector.AddMessage(MessageClass.InformationMsg, Language.ECPOnePasswordCommandLine + ": " + ex.Arguments);
                Runtime.MessageCollector.AddMessage(MessageClass.ErrorMsg, Language.ECPOnePasswordReadFailed + Environment.NewLine + ex.Message);
                return (username, password, domain, privateKey);
            }
        }

        private async System.Threading.Tasks.Task SetCredentialsAsync(bool asyncCredentials)
        {
            try
            {
                if (Force.HasFlag(ConnectionInfo.Force.NoCredentials))
                {
                    return;
                }

                string userName = connectionInfo.Username ?? "";
                string domain = connectionInfo.Domain ?? "";
                string userViaApi = connectionInfo.UserViaAPI ?? "";
                string pkey = "";
                //string password = (connectionInfo?.Password?.ConvertToUnsecureString() ?? "");
                string password = connectionInfo.Password ?? "";

                // access secret server api if necessary
                if (InterfaceControl.Info.ExternalCredentialProvider is ExternalCredentialProvider.DelineaSecretServer
                    or ExternalCredentialProvider.ClickstudiosPasswordState or ExternalCredentialProvider.OnePassword
                    or ExternalCredentialProvider.PasswordSafe or ExternalCredentialProvider.VaultOpenbao
                    or ExternalCredentialProvider.LAPS)
                {
                    if (asyncCredentials && InterfaceControl.Info.ExternalCredentialProvider == ExternalCredentialProvider.OnePassword)
                        (userName, password, domain, pkey) = await ReadOnePasswordAsync(userViaApi, userName, password, domain, pkey);
                    else
                        ReadExternalCredential(userViaApi, ref userName, ref password, ref domain, ref pkey);
                    if (InterfaceControl.IsDisposed || Control!.IsDisposed)
                        return;
                }

                // If the username contains a backslash-separated domain prefix (e.g. AzureAD\user@domain.com)
                // and no explicit domain is configured, extract the prefix as the domain so the RDP
                // control receives them as separate fields and the prefix is not silently discarded.
                if (string.IsNullOrEmpty(domain))
                    (userName, domain) = ParseDomainFromUsername(userName);

                if (string.IsNullOrEmpty(userName))
                {
                    switch (Properties.OptionsCredentialsPage.Default.EmptyCredentials)
                    {
                        case "windows":
                            _rdpClient.UserName = Environment.UserName;
                            break;
                        case "custom" when !string.IsNullOrEmpty(Properties.OptionsCredentialsPage.Default.DefaultUsername):
                            _rdpClient.UserName = Properties.OptionsCredentialsPage.Default.DefaultUsername;
                            break;
                        case "custom":
                            if (Properties.OptionsCredentialsPage.Default.ExternalCredentialProviderDefault is ExternalCredentialProvider.DelineaSecretServer
                                or ExternalCredentialProvider.ClickstudiosPasswordState or ExternalCredentialProvider.OnePassword
                                or ExternalCredentialProvider.PasswordSafe)
                            {
                                if (asyncCredentials && Properties.OptionsCredentialsPage.Default.ExternalCredentialProviderDefault == ExternalCredentialProvider.OnePassword)
                                    (userName, password, domain, pkey) = await ReadOnePasswordAsync(Properties.OptionsCredentialsPage.Default.UserViaAPIDefault, userName, password, domain, pkey);
                                else
                                    ReadDefaultExternalCredential(ref userName, ref password, ref domain, ref pkey);
                                if (InterfaceControl.IsDisposed || Control!.IsDisposed)
                                    return;
                            }

                            if (!string.IsNullOrEmpty(userName))
                            {
                                _rdpClient.UserName = userName;
                            }

                            break;
                    }
                }
                else
                {
                    _rdpClient.UserName = userName;
                }

                // Restricted Admin and Remote Credential Guard modes use the current user's Kerberos
                // credentials and do not forward explicit passwords to the remote host.
                // Skipping password assignment avoids potential NTLM fallback attempts that would
                // fail for accounts in the AD Protected Users security group.
                if (!connectionInfo.UseRestrictedAdmin && !connectionInfo.UseRCG)
                {
                    if (string.IsNullOrEmpty(password))
                    {
                        if (string.Equals(Properties.OptionsCredentialsPage.Default.EmptyCredentials, "custom", StringComparison.Ordinal))
                        {
                            if (!string.IsNullOrEmpty(Properties.OptionsCredentialsPage.Default.DefaultPassword))
                            {
                                LegacyRijndaelCryptographyProvider cryptographyProvider = new();
                                _rdpClient.AdvancedSettings2.ClearTextPassword = cryptographyProvider.Decrypt(Properties.OptionsCredentialsPage.Default.DefaultPassword, Runtime.EncryptionKey);
                            }
                        }
                    }
                    else
                    {
                        _rdpClient.AdvancedSettings2.ClearTextPassword = password;
                    }
                }

                if (string.IsNullOrEmpty(domain))
                {
                    _rdpClient.Domain = Properties.OptionsCredentialsPage.Default.EmptyCredentials switch
                    {
                        "windows" => Environment.UserDomainName,
                        "custom" => Properties.OptionsCredentialsPage.Default.DefaultDomain,
                        _ => _rdpClient.Domain
                    };
                }
                else
                {
                    _rdpClient.Domain = domain;
                }
            }
            catch (Exception ex)
            {
                Runtime.MessageCollector.AddExceptionStackTrace(Language.RdpSetCredentialsFailed, ex);
            }
        }

        protected override void Resize(object sender, EventArgs e)
        {
            base.Resize(sender, e);
            if (InterfaceControl?.Info.Resolution == RDPResolutions.SmartSizeAspect)
            {
                ApplySmartSizeAspect();
            }
        }

        private void ApplySmartSizeAspect()
        {
            if (Control == null || Control.IsDisposed || InterfaceControl == null || InterfaceControl.IsDisposed || _rdpClient == null)
            {
                return;
            }

            try
            {
                // Get source resolution (set during connection)
                int sourceWidth = _rdpClient.DesktopWidth;
                int sourceHeight = _rdpClient.DesktopHeight;

                if (sourceWidth <= 0 || sourceHeight <= 0) return;

                double sourceRatio = (double)sourceWidth / sourceHeight;

                // Get available area
                int targetWidth = InterfaceControl.ClientSize.Width;
                int targetHeight = InterfaceControl.ClientSize.Height;

                if (targetWidth <= 0 || targetHeight <= 0) return;

                double targetRatio = (double)targetWidth / targetHeight;

                int newWidth, newHeight;

                if (targetRatio > sourceRatio)
                {
                    // Available area is wider than source -> height limited
                    newHeight = targetHeight;
                    newWidth = (int)(newHeight * sourceRatio);
                }
                else
                {
                    // Available area is taller than source -> width limited
                    newWidth = targetWidth;
                    newHeight = (int)(newWidth / sourceRatio);
                }

                // Only modify if needed to prevent infinite loop or jitter
                if (Control.Width != newWidth || Control.Height != newHeight || Control.Dock != DockStyle.None)
                {
                    if (Control.Dock != DockStyle.None)
                    {
                        Control.Dock = DockStyle.None;
                    }

                    int x = (targetWidth - newWidth) / 2;
                    int y = (targetHeight - newHeight) / 2;

                    Control.SetBounds(x, y, newWidth, newHeight);
                }
            }
            catch (Exception ex)
            {
                Runtime.MessageCollector.AddExceptionMessage("Error applying SmartSize aspect ratio.", ex, MessageClass.WarningMsg, true);
            }
        }

        private void SetResolution()
        {
            try
            {
                if (InterfaceControl == null || _rdpClient == null)
                {
                    return;
                }

                uint scaleFactor;
                switch (connectionInfo.DesktopScaleFactor)
                {
                    case RDPDesktopScaleFactor.Scale100:
                        scaleFactor = 100;
                        break;
                    case RDPDesktopScaleFactor.Scale125:
                        scaleFactor = 125;
                        break;
                    case RDPDesktopScaleFactor.Scale150:
                        scaleFactor = 150;
                        break;
                    case RDPDesktopScaleFactor.Scale200:
                        scaleFactor = 200;
                        break;
                    case RDPDesktopScaleFactor.Auto:
                    default:
                        scaleFactor = DesktopScaleFactor;
                        break;
                }

                SetExtendedProperty("DesktopScaleFactor", scaleFactor, silent: true);
                SetExtendedProperty("DeviceScaleFactor", DeviceScaleFactor, silent: true);

                if (Force.HasFlag(ConnectionInfo.Force.WindowedFullscreen))
                {
                    TrySetRdpClientDesktopSize(InterfaceControl.Size.Width, InterfaceControl.Size.Height,
                                               "windowed fullscreen working area");
                    _rdpClient.AdvancedSettings2.SmartSizing = true;
                    _rdpClient.FullScreen = false;
                    return;
                }

                if (Force.HasFlag(ConnectionInfo.Force.Fullscreen))
                {
                    var forcedScreen = Screen.FromControl(InterfaceControl ?? (Control)_frmMain);
                    _rdpClient.DesktopWidth = (int)(forcedScreen.Bounds.Width * ResolutionScalingFactor.Width);
                    _rdpClient.DesktopHeight = (int)(forcedScreen.Bounds.Height * ResolutionScalingFactor.Height);
                    _rdpClient.FullScreen = true;
                    return;
                }

                // Determine sizing mode: use the new RDPSizingMode property,
                // but legacy SmartSize/SmartSizeAspect Resolution values still override.
                var sizingMode = connectionInfo.RDPSizingMode;
                bool isLegacySmartSize = connectionInfo.Resolution == RDPResolutions.SmartSize;
                bool isLegacySmartSizeAspect = connectionInfo.Resolution == RDPResolutions.SmartSizeAspect;

                if (isLegacySmartSize)
                    sizingMode = RDPSizingMode.SmartSize;
                else if (isLegacySmartSizeAspect)
                    sizingMode = RDPSizingMode.SmartSizeAspect;

                bool enableSmartSizing = sizingMode == RDPSizingMode.SmartSize ||
                                         sizingMode == RDPSizingMode.SmartSizeAspect;

                switch (InterfaceControl.Info.Resolution)
                {
                    case RDPResolutions.FitToWindow:
                    case RDPResolutions.SmartSize:
                    case RDPResolutions.SmartSizeAspect:
                        if (TrySetRdpClientDesktopSize(InterfaceControl.Size.Width, InterfaceControl.Size.Height,
                                                       $"panel size for '{InterfaceControl.Info.Resolution}'"))
                        {
                            if (enableSmartSizing)
                            {
                                _rdpClient.AdvancedSettings2.SmartSizing = true;
                            }

                            if (sizingMode == RDPSizingMode.SmartSizeAspect)
                            {
                                ApplySmartSizeAspect();
                            }
                        }

                        break;
                    case RDPResolutions.Fullscreen:
                        var fullScreen = Screen.FromControl(InterfaceControl ?? (Control)_frmMain);
                        _rdpClient.DesktopWidth = (int)(fullScreen.Bounds.Width * ResolutionScalingFactor.Width);
                        _rdpClient.DesktopHeight = (int)(fullScreen.Bounds.Height * ResolutionScalingFactor.Height);
                        _rdpClient.FullScreen = true;
                        break;
                    case RDPResolutions.Custom:
                        {
                            int w = connectionInfo.ResolutionWidth;
                            int h = connectionInfo.ResolutionHeight;
                            if (!TrySetRdpClientDesktopSize(w, h, "custom resolution"))
                            {
                                TrySetRdpClientDesktopSize(InterfaceControl.Size.Width, InterfaceControl.Size.Height, "custom fallback panel size");
                            }

                            if (enableSmartSizing)
                            {
                                _rdpClient.AdvancedSettings2.SmartSizing = true;
                            }

                            if (sizingMode == RDPSizingMode.SmartSizeAspect)
                            {
                                ApplySmartSizeAspect();
                            }

                            break;
                        }
                    default:
                        {
                            System.Drawing.Rectangle resolution = connectionInfo.Resolution.GetResolutionRectangle();
                            if (TrySetRdpClientDesktopSize(resolution.Width, resolution.Height,
                                                           $"resolution preset '{InterfaceControl.Info.Resolution}'"))
                            {
                                if (enableSmartSizing)
                                {
                                    _rdpClient.AdvancedSettings2.SmartSizing = true;
                                }

                                if (sizingMode == RDPSizingMode.SmartSizeAspect)
                                {
                                    ApplySmartSizeAspect();
                                }
                            }

                            break;
                        }
                }
            }
            catch (Exception ex)
            {
                Runtime.MessageCollector.AddExceptionStackTrace(Language.RdpSetResolutionFailed, ex);
            }
        }

        private bool TrySetRdpClientDesktopSize(int width, int height, string context)
        {
            if (width <= 0 || height <= 0)
            {
                Runtime.MessageCollector.AddMessage(MessageClass.DebugMsg,
                    $"RDP resolution skipped: invalid {context}: {width}x{height}.");
                return false;
            }

            _rdpClient.DesktopWidth = width;
            _rdpClient.DesktopHeight = height;
            return true;
        }

        private void SetMultimon()
        {
            if (!connectionInfo.RDPUseMultimon) return;
            try
            {
                if (Control is AxHost axHost &&
                    axHost.GetOcx() is IMsRdpClientNonScriptable5 ns5)
                {
                    ns5.UseMultimon = true;
                }
            }
            catch (Exception ex)
            {
                Runtime.MessageCollector.AddExceptionMessage("Failed to enable RDP multi-monitor (UseMultimon).", ex, MessageClass.WarningMsg, false);
            }
        }

        private void SetPort()
        {
            try
            {
                if (connectionInfo.Port != (int)Defaults.Port)
                {
                    _rdpClient.AdvancedSettings2.RDPPort = connectionInfo.Port;
                }
            }
            catch (Exception ex)
            {
                Runtime.MessageCollector.AddExceptionStackTrace(Language.RdpSetPortFailed, ex);
            }
        }

        private void SetRedirection()
        {
            try
            {
                // Clipboard must be set independently of drive redirection so that a drive
                // redirection failure (#1824) cannot silently prevent clipboard from working.
                _rdpClient.AdvancedSettings6.RedirectClipboard = connectionInfo.RedirectClipboard;
                _rdpClient.AdvancedSettings2.RedirectPorts = connectionInfo.RedirectPorts;
                _rdpClient.AdvancedSettings2.RedirectPrinters = connectionInfo.RedirectPrinters;
                _rdpClient.AdvancedSettings2.RedirectSmartCards = connectionInfo.RedirectSmartCards;
                _rdpClient.SecuredSettings2.AudioRedirectionMode = (int)connectionInfo.RedirectSound;
            }
            catch (Exception ex)
            {
                Runtime.MessageCollector.AddExceptionStackTrace(Language.RdpSetRedirectionFailed, ex);
            }

            // Extended settings — silent fallback: older MSTSC versions may not expose these.
            // Required Windows build for WebAuthn: Win10 20H1+. Required for Entra ID: Win10 22H2 / Win11.
            SetExtendedProperty("RedirectWebAuthn", connectionInfo.RedirectWebAuthn, silent: true);
            SetExtendedProperty("EnableRdsAadAuth", connectionInfo.EnableRdsAadAuth, silent: true);

            try
            {
                SetDriveRedirection();
            }
            catch (Exception ex)
            {
                Runtime.MessageCollector.AddExceptionStackTrace(Language.RdpSetRedirectionFailed, ex);
            }
        }

        private void SetDriveRedirection()
        {
            bool redirectAnyDrives = connectionInfo.RedirectDiskDrives != RDPDiskDrives.None;
            _rdpClient.AdvancedSettings2.RedirectDrives = redirectAnyDrives;

            if (RDPDiskDrives.None == connectionInfo.RedirectDiskDrives)
            {
                return;
            }

            if (RDPDiskDrives.All == connectionInfo.RedirectDiskDrives)
            {
                return;
            }

            if (RDPDiskDrives.Custom == connectionInfo.RedirectDiskDrives)
            {
                IMsRdpClientNonScriptable5 rdpNS5 = (IMsRdpClientNonScriptable5)((AxHost)Control!).GetOcx()!;
                for (uint i = 0; i < rdpNS5.DriveCollection.DriveCount; i++)
                {
                    IMsRdpDrive drive = rdpNS5.DriveCollection.DriveByIndex[i];
                    drive.RedirectionState = connectionInfo.RedirectDiskDrivesCustom.Contains(drive.Name.Substring(0, 1));
                }
            }
            else
            {
                // Local Drives
                IMsRdpClientNonScriptable5 rdpNS5 = (IMsRdpClientNonScriptable5)((AxHost)Control!).GetOcx()!;
                for (uint i = 0; i < rdpNS5.DriveCollection.DriveCount; i++)
                {
                    IMsRdpDrive drive = rdpNS5.DriveCollection.DriveByIndex[i];
                    drive.RedirectionState = IsLocal(drive);
                }
            }
        }

        private static bool IsLocal(IMsRdpDrive drive)
        {
            DriveInfo[] myDrives = DriveInfo.GetDrives();
            foreach (DriveInfo myDrive in myDrives)
            {
                if (myDrive.Name.Substring(0, 1).Equals(drive.Name.Substring(0, 1), StringComparison.Ordinal))
                {
                    return myDrive.DriveType == DriveType.Fixed;
                }
            }
            return false;
        }

        private void SetPerformanceFlags()
        {
            try
            {
                int pFlags = 0;
                if (connectionInfo.DisplayThemes == false)
                    pFlags += (int)RDPPerformanceFlags.DisableThemes;

                if (connectionInfo.DisplayWallpaper == false)
                    pFlags += (int)RDPPerformanceFlags.DisableWallpaper;

                if (connectionInfo.EnableFontSmoothing)
                    pFlags += (int)RDPPerformanceFlags.EnableFontSmoothing;

                if (connectionInfo.EnableDesktopComposition)
                    pFlags += (int)RDPPerformanceFlags.EnableDesktopComposition;

                if (connectionInfo.DisableFullWindowDrag)
                    pFlags += (int)RDPPerformanceFlags.DisableFullWindowDrag;

                if (connectionInfo.DisableMenuAnimations)
                    pFlags += (int)RDPPerformanceFlags.DisableMenuAnimations;

                if (connectionInfo.DisableCursorShadow)
                    pFlags += (int)RDPPerformanceFlags.DisableCursorShadow;

                if (connectionInfo.DisableCursorBlinking)
                    pFlags += (int)RDPPerformanceFlags.DisableCursorBlinking;

                _requestedPerfFlags = pFlags;
                _rdpClient.AdvancedSettings2.PerformanceFlags = pFlags;
            }
            catch (Exception ex)
            {
                Runtime.MessageCollector.AddExceptionStackTrace(Language.RdpSetPerformanceFlagsFailed, ex);
            }
        }

        private void SetAuthenticationLevel()
        {
            try
            {
                _rdpClient.AdvancedSettings5.AuthenticationLevel = (uint)connectionInfo.RDPAuthenticationLevel;
            }
            catch (Exception ex)
            {
                Runtime.MessageCollector.AddExceptionStackTrace(Language.RdpSetAuthenticationLevelFailed, ex);
            }
        }

        private void SetRdpSignature()
        {
            if (string.IsNullOrEmpty(connectionInfo.RDPSignScope) && string.IsNullOrEmpty(connectionInfo.RDPSignature))
                return;

            try
            {
                if (!string.IsNullOrEmpty(connectionInfo.RDPSignScope))
                    SetExtendedProperty("SignScope", connectionInfo.RDPSignScope);

                if (!string.IsNullOrEmpty(connectionInfo.RDPSignature))
                    SetExtendedProperty("Signature", connectionInfo.RDPSignature);
            }
            catch (Exception ex)
            {
                Runtime.MessageCollector.AddExceptionMessage("Failed to set RDP signature properties.", ex, MessageClass.WarningMsg, false);
            }
        }

        private void SetLoadBalanceInfo()
        {
            if (string.IsNullOrEmpty(connectionInfo.LoadBalanceInfo))
            {
                return;
            }

            try
            {
                _rdpClient.AdvancedSettings2.LoadBalanceInfo = LoadBalanceInfoUseUtf8
                    ? AzureLoadBalanceInfoEncoder.Encode(connectionInfo.LoadBalanceInfo)
                    : connectionInfo.LoadBalanceInfo;
            }
            catch (Exception ex)
            {
                Runtime.MessageCollector.AddExceptionStackTrace("Unable to set load balance info.", ex);
            }
        }

        public override void SendText(string text)
        {
            if (string.IsNullOrEmpty(text)) return;

            try
            {
                if (Control == null || Control.IsDisposed) return;
                var nonScriptable = (IMsRdpClientNonScriptable)((AxHost)Control).GetOcx()!;

                bool keyDown = false;
                bool keyUp = true;

                // VK constants
                const int VK_SHIFT = 0x10;
                const int VK_CONTROL = 0x11;
                const int VK_MENU = 0x12; // Alt

                // Map VK to Scan Code
                int shiftScanCode = NativeMethods.MapVirtualKey(VK_SHIFT, 0);
                int ctrlScanCode = NativeMethods.MapVirtualKey(VK_CONTROL, 0);
                int altScanCode = NativeMethods.MapVirtualKey(VK_MENU, 0);

                foreach (char c in text)
                {
                    short vkScan = NativeMethods.VkKeyScan(c);
                    if (vkScan == -1)
                    {
                        // Fallback to SendKeys for unmappable chars
                        base.SendText(c.ToString());
                        continue;
                    }

                    int vk = vkScan & 0xFF;
                    int shiftState = (vkScan >> 8) & 0xFF;

                    int scanCode = NativeMethods.MapVirtualKey(vk, 0);
                    if (scanCode == 0)
                    {
                        base.SendText(c.ToString());
                        continue;
                    }

                    // Press modifiers
                    if ((shiftState & 1) != 0) nonScriptable.SendKeys(1, ref keyDown, ref shiftScanCode);
                    if ((shiftState & 2) != 0) nonScriptable.SendKeys(1, ref keyDown, ref ctrlScanCode);
                    if ((shiftState & 4) != 0) nonScriptable.SendKeys(1, ref keyDown, ref altScanCode);

                    // Press key
                    nonScriptable.SendKeys(1, ref keyDown, ref scanCode);
                    nonScriptable.SendKeys(1, ref keyUp, ref scanCode);

                    // Release modifiers (in reverse order)
                    if ((shiftState & 4) != 0) nonScriptable.SendKeys(1, ref keyUp, ref altScanCode);
                    if ((shiftState & 2) != 0) nonScriptable.SendKeys(1, ref keyUp, ref ctrlScanCode);
                    if ((shiftState & 1) != 0) nonScriptable.SendKeys(1, ref keyUp, ref shiftScanCode);
                }
            }
            catch (Exception ex)
            {
                Runtime.MessageCollector.AddExceptionStackTrace("Failed to send text to RDP session via direct scan codes. Falling back to SendKeys.", ex);
                base.SendText(text);
            }
        }

        protected virtual void SetEventHandlers()
        {
            try
            {
                _rdpClient.OnConnecting += RDPEvent_OnConnecting;
                _rdpClient.OnConnected += RDPEvent_OnConnected;
                _rdpClient.OnLoginComplete += RDPEvent_OnLoginComplete;
                _rdpClient.OnFatalError += RDPEvent_OnFatalError;
                _rdpClient.OnDisconnected += RDPEvent_OnDisconnected;
                _rdpClient.OnAutoReconnecting += RDPEvent_OnAutoReconnecting;
                _rdpClient.OnAutoReconnecting2 += RDPEvent_OnAutoReconnecting2;
                _rdpClient.OnIdleTimeoutNotification += RDPEvent_OnIdleTimeoutNotification;
                _rdpClient.OnEnterFullScreenMode += RDPEvent_OnEnterFullScreenMode;
                _rdpClient.OnLeaveFullScreenMode += RDPEvent_OnLeaveFullscreenMode;
                _rdpClient.OnLogonError += RDPEvent_OnLogonError;
                _rdpClient.OnAutoReconnected += RDPEvent_OnAutoReconnected;
                _rdpClient.OnNetworkStatusChanged += RDPEvent_OnNetworkStatusChanged;
                _rdpClient.OnRemoteDesktopSizeChange += RDPEvent_OnRemoteDesktopSizeChange;
            }
            catch (Exception ex)
            {
                Runtime.MessageCollector.AddExceptionStackTrace(Language.RdpSetEventHandlersFailed, ex);
            }
        }

        /// <summary>
        /// The mirror image of <see cref="SetEventHandlers"/>, which had none. Each "+=" on a COM
        /// event advises a connection point on the MSTSC object with a managed sink; the sink
        /// holds the delegate, the delegate holds this protocol. Releasing our wrapper does not
        /// unadvise those, so the control kept a live path to the protocol — and the protocol to
        /// everything a session had allocated — after every close (#182, second round: the
        /// reporter measured about 200 MB per session still held after the first fix).
        /// </summary>
        protected virtual void RemoveEventHandlers()
        {
            try
            {
                _rdpClient.OnConnecting -= RDPEvent_OnConnecting;
                _rdpClient.OnConnected -= RDPEvent_OnConnected;
                _rdpClient.OnLoginComplete -= RDPEvent_OnLoginComplete;
                _rdpClient.OnFatalError -= RDPEvent_OnFatalError;
                _rdpClient.OnDisconnected -= RDPEvent_OnDisconnected;
                _rdpClient.OnAutoReconnecting -= RDPEvent_OnAutoReconnecting;
                _rdpClient.OnAutoReconnecting2 -= RDPEvent_OnAutoReconnecting2;
                _rdpClient.OnIdleTimeoutNotification -= RDPEvent_OnIdleTimeoutNotification;
                _rdpClient.OnEnterFullScreenMode -= RDPEvent_OnEnterFullScreenMode;
                _rdpClient.OnLeaveFullScreenMode -= RDPEvent_OnLeaveFullscreenMode;
                _rdpClient.OnLogonError -= RDPEvent_OnLogonError;
                _rdpClient.OnAutoReconnected -= RDPEvent_OnAutoReconnected;
                _rdpClient.OnNetworkStatusChanged -= RDPEvent_OnNetworkStatusChanged;
                _rdpClient.OnRemoteDesktopSizeChange -= RDPEvent_OnRemoteDesktopSizeChange;
            }
            catch (Exception ex)
            {
                Runtime.MessageCollector.AddExceptionMessage("[#182] RDP event unsubscription failed", ex);
            }
        }

        #endregion

        #region Private Events & Handlers

        private void RDPEvent_OnIdleTimeoutNotification()
        {
            RestoreLocalKeyboardLayout();
            NoteCloseRequested("idle_timeout");
            Close();

            if (!_alertOnIdleDisconnect) return;
            MessageBox.Show($@"The {connectionInfo.Name} session was disconnected due to inactivity", @"Session Disconnected", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        private void RDPEvent_OnFatalError(int errorCode)
        {
            RuntimeDiagnostics.RdpPhase(_diagnosticRdpSession, "fatal_error",
                _phaseClock.ElapsedMs, RdpVersion?.ToString(), errorCode,
                refreshResources: true);
            string errorMsg = RdpErrorCodes.GetError(errorCode, connectionInfo.Hostname);
            Event_ErrorOccured(this, errorMsg, errorCode);
        }

        private AutoReconnectContinueState RDPEvent_OnAutoReconnecting(int disconnectReason, int attemptCount)
        {
            _inputDiagnostics?.SetPhase(RdpInputPhase.Reconnecting);
            ArcDiag($"OnAutoReconnecting (DISPID 17) reason={disconnectReason} attempt={attemptCount}");
            NoteAutoReconnecting(disconnectReason, attemptCount);

            if (_arcGate.ShouldContinue(Environment.TickCount64, DateTime.UtcNow))
                return AutoReconnectContinueState.autoReconnectContinueAutomatic;

            // #212: the client was suspended since the session was last alive. Resuming the
            // session now could take it from whoever is using it, so the user decides.
            _networkStats.CancelOpenOutage();
            RuntimeDiagnostics.RdpPhase(_diagnosticRdpSession, "auto_reconnect_stopped_after_resume",
                _phaseClock.ElapsedMs, RdpVersion?.ToString(),
                disconnectReason, (uint)attemptCount);
            Runtime.MessageCollector.AddMessage(MessageClass.InformationMsg,
                $"Automatic reconnection to {connectionInfo.Hostname} stopped: this computer was asleep since the session was last active.");
            return AutoReconnectContinueState.autoReconnectContinueStop;
        }

        /// <summary>
        /// The RDC 7+ form of the ARC announcement (DISPID 34). It was not subscribed, so an ARC the
        /// control announced only this way left no <c>rdp_reconnect</c> line, no drop for the link
        /// monitor and a login time measured from the original connect. Only the older
        /// <c>OnAutoReconnecting</c> (DISPID 17) can answer "stop", but RDC 10.0.26100 does not raise
        /// it, so the #212 gate also runs here and stops the attempt by closing the session. When both are
        /// raised the attempt is recorded once.
        /// </summary>
        private void RDPEvent_OnAutoReconnecting2(int disconnectReason, bool networkAvailable, int attemptCount, int maxAttemptCount)
        {
            _inputDiagnostics?.SetPhase(RdpInputPhase.Reconnecting);
            ArcDiag($"OnAutoReconnecting2 (DISPID 34) reason={disconnectReason} attempt={attemptCount}/{maxAttemptCount} network={networkAvailable}");
            NoteAutoReconnecting(disconnectReason, attemptCount);

            // #212: RDC 10.0.26100 raises only this event, never OnAutoReconnecting (lab, 2026-10-27),
            // so the stop when an attempt is announced has to be made here too. This event has no
            // answer to give the control: close the session once the event has returned, rather than
            // destroying the control from inside its own event.
            if (_arcGate.StoppedAfterResume || _arcGate.ShouldContinue(Environment.TickCount64, DateTime.UtcNow))
                return;
            Control? control = Control;
            try
            {
                if (control is { IsHandleCreated: true, IsDisposed: false })
                {
                    control.BeginInvoke((Action)StopAnnouncedAttemptAfterResume);
                    return;
                }
            }
            catch (InvalidOperationException)
            {
                // The handle went away between the check and the call: the tab is closing anyway.
                return;
            }
            StopAnnouncedAttemptAfterResume();
        }

        private void StopAnnouncedAttemptAfterResume()
        {
            if (Volatile.Read(ref _closeStarted) != 0 || Control?.IsDisposed != false) return;
            StopAutoReconnectAfterResume("announced");
        }

        /// <summary>
        /// Temporary instrumentation (#212). Both fixes are used up and the field log never shows the
        /// announce-time stop: after three sleeps every reconnection completed and was only cut off at
        /// OnAutoReconnected. One line per ARC event, with what the gate would answer at that moment,
        /// shows whether DISPID 17 is raised at all on this control and which check sees the resume
        /// first. Log-only; it reads the gate without recording anything. Remove once settled.
        /// </summary>
        private void ArcDiag(string step)
        {
            try
            {
                long now = Environment.TickCount64;
                DateTime utcNow = DateTime.UtcNow;
                Runtime.MessageCollector?.AddMessage(MessageClass.InformationMsg,
                    string.Create(CultureInfo.InvariantCulture,
                        $"[#212-diag] rdp_session={_diagnosticRdpSession} {step} gate_would_stop={_arcGate.WouldStop(now, utcNow)} stopped={_arcGate.StoppedAfterResume} in_flight={_phaseClock.AutoReconnectInProgress} {_arcGate.Describe(now, utcNow)}"),
                    true);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine(ex.GetType().Name, nameof(RdpProtocol));
                // Instrumentation must never change what it is measuring.
            }
        }

        private void NoteAutoReconnecting(int disconnectReason, int attemptCount)
        {
            if (!_phaseClock.AutoReconnecting(attemptCount, out bool outageStarted))
                return;
            long now = Environment.TickCount64;
            _networkStats.ReconnectAttempt(now);
            RuntimeDiagnostics.RdpReconnect(_diagnosticRdpSession, "attempt", disconnectReason, attemptCount, null);
            if (outageStarted)
            {
                WriteAdaptDecision(_linkMonitor.Drop(now));
                OnLinkDrop(now);
            }
            _linkProbe?.MarkDrop(now);
        }

        /// <summary>
        /// One answered (round trip) or lost (null) link probe. Runs on a thread-pool thread.
        /// </summary>
        protected virtual void OnLinkQuality(long atMs, int? rttMs)
        {
        }

        /// <summary>
        /// The size the remote desktop actually has. A requested size can be accepted by the control
        /// and never reach the server on a failing link (field, 2026-10-20), so this, not the
        /// request, is what the picture is scaled for.
        /// </summary>
        private void RDPEvent_OnRemoteDesktopSizeChange(int width, int height)
        {
            try
            {
                DevLog.Write($"remote desktop size {width}x{height}");
                OnRemoteDesktopSize(new Size(width, height));
            }
            catch (Exception ex)
            {
                RuntimeDiagnostics.SafeException("rdp_remote_size", ex);
            }
        }

        protected virtual void OnRemoteDesktopSize(Size size)
        {
        }

        /// <summary>Runs after leaving fullscreen restored the SmartSizing state from before it.</summary>
        protected virtual void OnLeftFullscreen()
        {
        }

        /// <summary>The control started an automatic reconnection after the link dropped.</summary>
        protected virtual void OnLinkDrop(long atMs)
        {
        }

        private void RDPEvent_OnAutoReconnected()
        {
            _inputDiagnostics?.SetPhase(RdpInputPhase.Connected);
            ArcDiag("OnAutoReconnected");
            // #212: an attempt that began before a sleep can complete after resume with no further
            // OnAutoReconnecting. By now the remote session is attached again; disconnecting at once
            // limits how long it is held, it cannot undo the takeover.
            if (_arcGate.StoppedAfterResume || !_arcGate.InFlightAttemptMayStand(Environment.TickCount64, DateTime.UtcNow))
            {
                StopAutoReconnectAfterResume("completed");
                return;
            }

            long outageMs = _networkStats.Reconnected(Environment.TickCount64);
            RuntimeDiagnostics.RdpReconnect(_diagnosticRdpSession, "reconnected", null, null, outageMs);
            _linkProbe?.Reconnected();
            if (_zoomLevel != 100)
                ForgetZoom();
        }

        private void ArcLivenessTimer_Tick(object? sender, EventArgs e)
        {
            long now = Environment.TickCount64;
            DateTime utcNow = DateTime.UtcNow;
            if (!_arcGate.StoppedAfterResume && _arcGate.WouldStop(now, utcNow))
                ArcDiag("liveness tick sees a resume");

            // #212: the first tick after a resume, while an attempt is still in flight, stops it
            // before the control completes it.
            if (_phaseClock.AutoReconnectInProgress && !_arcGate.StoppedAfterResume)
            {
                if (!_arcGate.InFlightAttemptMayStand(now, utcNow))
                    StopAutoReconnectAfterResume("in_flight");
                return;
            }

            _arcGate.Touch(now, utcNow);
        }

        private void StopAutoReconnectAfterResume(string point)
        {
            if (Volatile.Read(ref _closeStarted) != 0) return;
            _networkStats.CancelOpenOutage();
            RuntimeDiagnostics.RdpPhase(_diagnosticRdpSession, "auto_reconnect_stopped_after_resume_" + point,
                _phaseClock.ElapsedMs, RdpVersion?.ToString());
            Runtime.MessageCollector.AddMessage(MessageClass.InformationMsg,
                $"Automatic reconnection to {connectionInfo.Hostname} stopped: this computer was asleep since the session was last active.");
            // Close, not Disconnect: in the lab a Disconnect during the reconnection did not end it.
            // The control announced another attempt (reason 1) and attached the session again 4.5 s
            // later, and a second Disconnect then failed with 0x80004005. Closing destroys the
            // control, and the reconnection with it.
            Close();
        }

        /// <summary>
        /// Starts the application's own link probe once the session is up. The control's
        /// <c>OnNetworkStatusChanged</c> is event-driven and stays silent for hours under the Modem
        /// connection type, so on a travel link it yields no samples; the probe is the travel source.
        /// </summary>
        private void StartLinkProbe()
        {
            try
            {
                EnsureLinkProbe().Start(LinkProbePorts());
            }
            catch (Exception ex)
            {
                RuntimeDiagnostics.SafeException("rdp_link_probe", ex);
            }
        }

        private RdpLinkProbe EnsureLinkProbe() =>
            _linkProbe ??= new RdpLinkProbe(
                () => new RdpProbeState(PowerAwareness.IsMinimized, PowerAwareness.OnBattery, _arcGate.StoppedAfterResume),
                OnLinkProbeResult,
                candidates => RuntimeDiagnostics.RdpLinkProbeNoTarget(_diagnosticRdpSession, candidates));

        /// <summary>
        /// The ports the control's TCP connection can go to. Through a gateway the connection goes
        /// to the gateway, not the host. A port that is not set means the RDP default.
        /// </summary>
        private int[] LinkProbePorts()
        {
            int port = connectionInfo.Port > 0 ? connectionInfo.Port : (int)Defaults.Port;
            return connectionInfo.RDGatewayUsageMethod != RDGatewayUsageMethod.Never ? [port, 443] : [port];
        }

        /// <summary>
        /// Snapshot of the process's endpoints before Connect, so the endpoint this session opens can
        /// be found among other tabs' on the same port. Diagnostics only: a failure changes nothing.
        /// </summary>
        private void SnapshotLinkProbeTarget()
        {
            try
            {
                EnsureLinkProbe().SnapshotBeforeConnect();
            }
            catch (Exception ex)
            {
                RuntimeDiagnostics.SafeException("rdp_link_probe", ex);
            }
        }

        private void MarkLinkProbeConnected()
        {
            try
            {
                _linkProbe?.MarkConnected(LinkProbePorts());
            }
            catch (Exception ex)
            {
                RuntimeDiagnostics.SafeException("rdp_link_probe", ex);
            }
        }

        private void StopLinkProbe()
        {
            try
            {
                _linkProbe?.Stop();
            }
            catch (Exception ex)
            {
                RuntimeDiagnostics.SafeException("rdp_link_probe", ex);
            }
        }

        /// <summary>Runs on a thread-pool thread; the stats and the monitor lock internally.</summary>
        private void OnLinkProbeResult(RdpProbeResult result)
        {
            try
            {
                RdpLinkProbeSample? sample = _networkStats.RecordProbe(result.AtMs, result.RttMs);
                if (sample != null)
                    RuntimeDiagnostics.RdpLinkProbe(_diagnosticRdpSession, sample, result.Method,
                        result.IntervalMs / 1000, result.LowPower);
                WriteAdaptDecision(result.RttMs is int rtt
                    ? _linkMonitor.Sample(result.AtMs, rtt, probe: true)
                    : _linkMonitor.Loss(result.AtMs), result.Method);
                OnLinkQuality(result.AtMs, result.RttMs);
            }
            catch (Exception ex)
            {
                RuntimeDiagnostics.SafeException("rdp_link_probe", ex);
            }
        }

        /// <summary>
        /// The client's own reading of the link. This is the only per-session measure of bandwidth
        /// and latency the embedded control exposes, and the one that says whether a setting change
        /// made a slow link faster.
        /// </summary>
        private void RDPEvent_OnNetworkStatusChanged(uint qualityLevel, int bandwidth, int rtt)
        {
            try
            {
                long now = Environment.TickCount64;
                RdpNetworkSample? sample = _networkStats.Record(now, qualityLevel, bandwidth, rtt);
                if (sample != null)
                    RuntimeDiagnostics.RdpNetwork(_diagnosticRdpSession, sample);
                // An unmeasured placeholder (56 kbps / 150 ms) is not a round trip for the stability
                // monitor either; it would count as a slow link that never existed.
                if (RdpNetworkStats.IsMeasuredRtt(bandwidth, rtt))
                    WriteAdaptDecision(_linkMonitor.Sample(now, rtt));
            }
            catch (Exception ex)
            {
                RuntimeDiagnostics.SafeException("rdp_network", ex);
            }
        }

        /// <summary>
        /// Shadow mode: the decision is only logged. Nothing is shown to the user until the
        /// thresholds have been checked against real journeys.
        /// </summary>
        private void WriteAdaptDecision(RdpAdaptDecision? decision, string method = "control")
        {
            if (decision == null)
                return;
            try
            {
                RuntimeDiagnostics.RdpAdapt(_diagnosticRdpSession, decision,
                    Properties.OptionsAdvancedPage.Default.RdpNetworkAutoDetect, method);
            }
            catch (Exception ex)
            {
                RuntimeDiagnostics.SafeException("rdp_adapt", ex);
            }
        }

        /// <summary>
        /// Writes the link record for the connection that just ended and starts a fresh one, so a
        /// manual reconnect on the same tab gets its own summary.
        /// </summary>
        private void WriteNetworkSummary(string point)
        {
            try
            {
                RdpNetworkSummary? summary = _networkStats.Summary(Environment.TickCount64);
                _networkStats = new RdpNetworkStats();
                if (summary != null)
                    RuntimeDiagnostics.RdpNetworkSummary(_diagnosticRdpSession, point, summary);
            }
            catch (Exception ex)
            {
                RuntimeDiagnostics.SafeException("rdp_network_summary", ex);
            }
        }

        private void RDPEvent_OnDisconnected(int discReason)
        {
            _inputDiagnostics?.SetPhase(RdpInputPhase.Disconnected);
            const int UI_ERR_NORMAL_DISCONNECT = 0xB08;
            const int UI_ERR_NLA_NOT_ENABLED = 0xB09;
            const int UI_ERR_CONNECT_FAILED_DOWN = 0x1807;

            uint diagnosticExtendedReason;
            try { diagnosticExtendedReason = (uint)_rdpClient.ExtendedDisconnectReason; }
            catch { diagnosticExtendedReason = 0; }
            _diagnosticDisc = discReason;
            _diagnosticExt = diagnosticExtendedReason;
            RuntimeDiagnostics.RdpPhase(_diagnosticRdpSession, "disconnected",
                _phaseClock.ElapsedMs, RdpVersion?.ToString(),
                discReason, diagnosticExtendedReason, refreshResources: true);
            WriteNetworkSummary("disconnected");
            _linkProbe?.MarkDrop(Environment.TickCount64);

            if (discReason != UI_ERR_NORMAL_DISCONNECT && _extendedReconnectAttemptsRemaining > 0 &&
                !_arcGate.StoppedAfterResume)
            {
                uint extendedDisconnectReason = (uint)_rdpClient.ExtendedDisconnectReason;
                // 4 = exDiscReasonLogoff, 12 = exDiscReasonLogoffByUser
                if (extendedDisconnectReason != 4 && extendedDisconnectReason != 12)
                {
                    int attemptsToSet = Math.Min(_extendedReconnectAttemptsRemaining, 20);
                    _extendedReconnectAttemptsRemaining -= attemptsToSet;

                    try
                    {
                        _rdpClient.AdvancedSettings3.MaxReconnectAttempts = attemptsToSet;
                    }
                    catch { }

                    Runtime.MessageCollector.AddMessage(MessageClass.InformationMsg,
                        $"Auto-reconnect exhausted. Retrying... ({_extendedReconnectAttemptsRemaining} extended attempts remaining)");

                    _extendedReconnectTimer.Start();
                    return;
                }
            }

            if (discReason != UI_ERR_NORMAL_DISCONNECT)
            {
                uint extendedDisconnectReason = (uint)_rdpClient.ExtendedDisconnectReason;
                string reason = _rdpClient.GetErrorDescription((uint)discReason, extendedDisconnectReason);
                if (discReason == UI_ERR_NLA_NOT_ENABLED || extendedDisconnectReason == (uint)UI_ERR_NLA_NOT_ENABLED)
                {
                    reason = "The remote computer requires Network Level Authentication (NLA). Enable \"Use CredSSP\" for this RDP connection and try again.";
                }
                else if (discReason == UI_ERR_CONNECT_FAILED_DOWN || extendedDisconnectReason == (uint)UI_ERR_CONNECT_FAILED_DOWN)
                {
                    reason = "The connection failed. This may be due to a domain trust issue or NLA settings. Please check your domain trust relationship and NLA settings.";
                }

                Event_Disconnected(this, reason, discReason);
            }

            // Only attempt reconnect on unexpected disconnects (server/network).
            // When the user explicitly disconnects (discReason == UI_ERR_NORMAL_DISCONNECT)
            // or deliberately logs off inside the session (ExtendedDisconnectReason
            // exDiscReasonAPIInitiatedLogoff = 2, exDiscReasonLogoffByUser = 12), close
            // the tab — auto-reconnecting would log the user straight back in (#140).
            uint finalExtendedReason;
            try { finalExtendedReason = (uint)_rdpClient.ExtendedDisconnectReason; }
            catch { finalExtendedReason = 0; }
            bool deliberateLogoff = finalExtendedReason is 2 or 12;
            // #212: a reconnection stopped after a resume must not come back through the
            // reconnect-on-disconnect panel either; its timer reconnects as soon as the host answers.
            if (discReason != UI_ERR_NORMAL_DISCONNECT && !deliberateLogoff && !_arcGate.StoppedAfterResume &&
                Properties.OptionsAdvancedPage.Default.ReconnectOnDisconnect)
            {
                ReconnectGroup = new ReconnectGroup();
                ReconnectGroup.CloseClicked += Event_ReconnectGroupCloseClicked;
                ReconnectGroup.Left = (int)((double)Control!.Width / 2 - (double)ReconnectGroup.Width / 2);
                ReconnectGroup.Top = (int)((double)Control.Height / 2 - (double)ReconnectGroup.Height / 2);
                ReconnectGroup.Parent = Control;
                ReconnectGroup.Show();
                tmrReconnect.Enabled = true;
            }
            else
            {
                RestoreLocalKeyboardLayout();
                NoteCloseRequested("remote_disconnect");
                Close();
            }
        }

        private void RDPEvent_OnConnecting()
        {
            Event_Connecting(this);
        }

        private void RDPEvent_OnConnected()
        {
            _inputDiagnostics?.SetPhase(RdpInputPhase.Connected);
            if (Interlocked.Exchange(ref _countedLive, 1) == 0)
                ProcessResourceSnapshot.RdpOpened();
            _phaseClock.Connected();
            RuntimeDiagnostics.RdpPhase(_diagnosticRdpSession, "connected",
                _phaseClock.ElapsedMs, RdpVersion?.ToString(),
                refreshResources: true);
            MarkLinkProbeConnected();
            // Not while an automatic reconnection is in flight: resetting there would erase the
            // freeze the gate has to see when that attempt completes (#212). A user's own Connect
            // clears the in-flight state first, so it still starts a fresh window.
            if (!_phaseClock.AutoReconnectInProgress)
                _arcGate.Reset(Environment.TickCount64, DateTime.UtcNow);
            _arcLivenessTimer.Start();
            try
            {
                int reconnectCount = Settings.Default.RdpReconnectionCount;
                if (reconnectCount > 20)
                {
                    _rdpClient.AdvancedSettings3.MaxReconnectAttempts = 20;
                    _extendedReconnectAttemptsRemaining = reconnectCount - 20;
                }
                else
                {
                    _extendedReconnectAttemptsRemaining = 0;
                }
            }
            catch { }

            // Release any modifier keys (Ctrl/Alt/Shift) that may have been left stuck
            // by the previous session. AltGr = Left-Ctrl + Right-Alt, so a stuck Ctrl
            // from the disconnected session prevents AltGr from working after reconnect (#1461).
            ReleaseLocalModifierKeys();

            Event_Connected(this);
        }

        private void RDPEvent_OnLoginComplete()
        {
            loginComplete = true;
            _inputDiagnostics?.SetPhase(RdpInputPhase.LoggedIn);
            long loginMs = _phaseClock.ElapsedMs;
            bool reconnect = _phaseClock.LoginComplete();
            RuntimeDiagnostics.RdpPhase(_diagnosticRdpSession, "login_complete",
                loginMs, RdpVersion?.ToString(),
                refreshResources: true, reconnect: reconnect);
            StartLinkProbe();
            if (WindowedFullscreenSizingActive)
            {
                try
                {
                    UpdateWindowedFullscreenSizing();
                }
                catch (Exception ex)
                {
                    Runtime.MessageCollector.AddExceptionMessage(
                        "Windowed fullscreen sizing after RDP login failed.", ex, MessageClass.WarningMsg, false);
                }
            }

            try
            {
                OnLoginCompleteSizing();
            }
            catch (Exception ex)
            {
                RuntimeDiagnostics.SafeException("rdp_smartsize", ex);
            }
        }

        /// <summary>Runs once the remote desktop is up; the session size is final from here on.</summary>
        protected virtual void OnLoginCompleteSizing()
        {
        }

        private void RDPEvent_OnEnterFullScreenMode()
        {
            _inputDiagnostics?.Record(RdpInputReason.Fullscreen);
            try
            {
                // Fix for #1294: RDP session on wrong monitor's taskbar
                // When RDP goes fullscreen, we want it to have its own taskbar button on the correct monitor.
                // We find the foreground window (which should be the RDP window) and add WS_EX_APPWINDOW style.
                
                System.Threading.Tasks.Task.Run(async () =>
                {
                    try
                    {
                        bool fixApplied = false;
                        for (int i = 0; i < 10; i++) // Try for ~1 second
                        {
                            await System.Threading.Tasks.Task.Delay(100);

                            if (_frmMain == null || _frmMain.IsDisposed || !_frmMain.IsHandleCreated) return;

                            try
                            {
                            _frmMain.Invoke((MethodInvoker)delegate
                            {
                                IntPtr hwnd = NativeMethods.GetForegroundWindow();
                                if (hwnd == IntPtr.Zero) return;

                                StringBuilder className = new StringBuilder(256);
                                _ = NativeMethods.GetClassName(hwnd, className, className.Capacity);
                                string cls = className.ToString();

                                // Check for standard RDP container classes
                                if (cls.Contains("TscShellContainerClass", StringComparison.Ordinal) || cls.Contains("UIContainerClass", StringComparison.Ordinal))
                                {
                                    int exStyle = NativeMethods.GetWindowLong(hwnd, NativeMethods.GWL_EXSTYLE);
                                    bool needsAppWindow = (exStyle & NativeMethods.WS_EX_APPWINDOW) == 0;
                                    bool hasToolWindow = (exStyle & NativeMethods.WS_EX_TOOLWINDOW) != 0;
                                    // Fix for #1413: Ensure fullscreen RDP container appears in Alt+Tab
                                    // WS_EX_APPWINDOW forces the window into Alt+Tab and taskbar;
                                    // WS_EX_TOOLWINDOW must be removed as it hides the window from Alt+Tab.
                                    if (needsAppWindow || hasToolWindow)
                                    {
                                        int newStyle = (exStyle | NativeMethods.WS_EX_APPWINDOW) & ~NativeMethods.WS_EX_TOOLWINDOW;
                                        _ = NativeMethods.SetWindowLong(hwnd, NativeMethods.GWL_EXSTYLE, newStyle);
                                    }

                                    // Fix #1402: position the fullscreen window to cover the entire monitor
                                    // so there are no black borders on any side.
                                    // Fix #192: when multi-monitor is enabled, use the virtual screen
                                    // (all monitors combined) so the RDP session spans all screens.
                                    Rectangle screenBounds;
                                    if (connectionInfo?.RDPUseMultimon == true)
                                    {
                                        screenBounds = SystemInformation.VirtualScreen;
                                    }
                                    else
                                    {
                                        Screen screen = Screen.FromControl(_frmMain);
                                        screenBounds = screen.Bounds;
                                    }
                                    NativeMethods.SetWindowPos(hwnd, IntPtr.Zero,
                                        screenBounds.X, screenBounds.Y, screenBounds.Width, screenBounds.Height,
                                        NativeMethods.SWP_NOZORDER | NativeMethods.SWP_FRAMECHANGED | NativeMethods.SWP_NOACTIVATE);

                                    // Fix #1873: stop retrying once the window is found and positioned.
                                    // Without this break the loop kept invoking SetWindowPos 10 times,
                                    // flooding the UI thread and causing a ~1 s freeze on every
                                    // fullscreen transition.
                                    fixApplied = true;
                                }
                            });
                            }
                            catch (ObjectDisposedException) { return; }

                            if (fixApplied) break;
                        }
                    }
                    catch (Exception ex)
                    {
                        Runtime.MessageCollector.AddExceptionStackTrace("Error in RDP fullscreen taskbar fix task", ex, MessageClass.WarningMsg, false);
                    }
                });
            }
            catch (Exception ex)
            {
                Runtime.MessageCollector.AddExceptionStackTrace("Error initiating RDP fullscreen taskbar fix", ex, MessageClass.WarningMsg, false);
            }
        }

        private void RDPEvent_OnLeaveFullscreenMode()
        {
            _inputDiagnostics?.Record(RdpInputReason.Fullscreen);
            try
            {
                Fullscreen = false;
                // Restore SmartSize to the state it was in before entering fullscreen (#1402).
                SmartSize = _smartSizeBeforeFullscreen;
                OnLeftFullscreen();
            }
            catch (Exception ex)
            {
                Runtime.MessageCollector.AddExceptionStackTrace("RDP leave-fullscreen state restore failed", ex, MessageClass.WarningMsg, false);
            }

            _leaveFullscreenEvent?.Invoke(this, EventArgs.Empty);

            try
            {
                if (_frmMain == null || _frmMain.IsDisposed || _frmMain.Disposing || !_frmMain.IsHandleCreated) return;

                if (_frmMain.InvokeRequired)
                {
                    _frmMain.BeginInvoke(new MethodInvoker(RestoreAfterFullscreen));
                }
                else
                {
                    RestoreAfterFullscreen();
                }
            }
            catch (InvalidOperationException) { }
            catch (Exception ex)
            {
                Runtime.MessageCollector.AddExceptionStackTrace("RDP leave-fullscreen refocus failed", ex, MessageClass.WarningMsg, false);
            }
        }

        private void RestoreAfterFullscreen()
        {
            try
            {
                if (_frmMain == null || _frmMain.IsDisposed || _frmMain.Disposing || !_frmMain.IsHandleCreated) return;

                if (_frmMain.WindowState == FormWindowState.Minimized && !Properties.OptionsTabsPanelsPage.Default.DoNotRestoreOnRdpMinimize)
                {
                    _frmMain.WindowState = FormWindowState.Normal;
                }

                // Clamp frmMain to working area after leaving RDP fullscreen so the title bar
                // is always reachable when switching back to the tabbed view (#1804)
                if (_frmMain.WindowState == FormWindowState.Normal)
                {
                    var bounds = _frmMain.Bounds;
                    var workingArea = Screen.GetWorkingArea(bounds);
                    if (bounds.Top < workingArea.Top)
                    {
                        bounds.Y = workingArea.Top;
                        _frmMain.Bounds = bounds;
                    }
                }

                _frmMain.Activate();
                InterfaceControl?.Parent?.Focus();
                Focus();
            }
            catch (Exception ex)
            {
                Runtime.MessageCollector.AddExceptionStackTrace("RDP leave-fullscreen restore failed", ex, MessageClass.WarningMsg, false);
            }
        }

        /// <summary>
        /// OnLogonError codes that report what Winlogon is doing, not a failed logon. Closing the
        /// tab on them disconnects the control while the remote side waits for an answer.
        /// <para>
        /// -2 the logon continues; -3 Winlogon ends silently (OnDisconnected follows); -4, -5, -6
        /// and -7 the Reconnect, Session Contention, No Permissions and Disconnect Refused dialogs
        /// are showing (IMsTscAxEvents::OnLogonError). -8 is 0xFFFFFFF8, LOGON_MSG_SESSION_BUSY_OPTIONS
        /// in MS-RDPBCGR 2.2.10.1.1.4.1.1: the "Session is Busy" dialog. Closing on -8 left a user
        /// unable to reconnect after the server dropped a long session: each attempt connected and
        /// was closed two seconds later.
        /// </para>
        /// <para>
        /// -1 is ERROR_CODE_ACCESS_DENIED in the documentation. It stays here because closing on
        /// the credential dialog's "More choices" crashed (upstream #1653) and the code that crash
        /// raised was not recorded; changing it needs that evidence.
        /// </para>
        /// </summary>
        internal static bool IsLogonStateNotification(int lError) =>
            lError is -1 or -2 or -3 or -4 or -5 or -6 or -7 or -8;

        private void RDPEvent_OnLogonError(int lError)
        {
            try
            {
                RuntimeDiagnostics.RdpPhase(_diagnosticRdpSession, "logon_state",
                    _phaseClock.ElapsedMs, RdpVersion?.ToString(), lError);
                if (IsLogonStateNotification(lError))
                {
                    Runtime.MessageCollector.AddMessage(MessageClass.InformationMsg,
                        $"RDP logon state, session left open: {lError}", true);
                    return;
                }

                string errorMsg = $"RDP Logon Error: {lError}";
                bool isAuthFailure = false;
                // 0x2000c = Authentication failure (131084)
                if (lError == 0x2000c || lError == -2147023570) // E_ACCESSDENIED / 0x8007000E
                {
                    errorMsg = "Authentication failed";
                    isAuthFailure = true;
                }

                Runtime.MessageCollector.AddMessage(MessageClass.ErrorMsg, errorMsg);
                Event_ErrorOccured(this, errorMsg, lError);

                if (isAuthFailure)
                {
                    PromptToUpdatePassword();
                }

                NoteCloseRequested("logon_error");
                Close();
            }
            catch (Exception ex)
            {
                Runtime.MessageCollector.AddExceptionStackTrace(Language.ConnectionOpenFailed, ex);
            }
        }

        private void ExtendedReconnectTimer_Tick(object? sender, EventArgs e)
        {
            _extendedReconnectTimer.Stop();

            try
            {
                SetResolution();
                _rdpClient.Connect();
            }
            catch (Exception ex)
            {
                Runtime.MessageCollector.AddExceptionStackTrace(Language.ConnectionOpenFailed, ex);
                NoteCloseRequested("reconnect_failed");
                Close();
            }
        }

        private void RdpClient_GotFocus(object sender, EventArgs e)
        {
            // Update the current tab tracker without redirecting Win32 keyboard focus away from
            // the RDP ActiveX control. Calling ConnectionTab.Focus() would steal focus, causing
            // keystrokes from external tools (e.g. KeePass AutoType) to be delivered to the
            // WinForms container instead of the RDP session (#1450).
            if (Control?.Parent?.Parent is ConnectionTab tab)
                TabHelper.Instance.CurrentTab = tab;
        }

        private static void RdpControl_Leave(object sender, EventArgs e)
        {
            // When focus leaves the RDP control, release any modifier keys that the
            // RDP ActiveX may have left stuck in the "pressed" state on the local machine.
            // This restores AltGr-based character input (e.g. Polish: śćźżąćłó) which
            // relies on Left-Ctrl + Right-Alt and is broken when Ctrl or Alt remain stuck
            // after switching focus away from an RDP session (#354).
            ReleaseLocalModifierKeys();
        }

        /// <summary>
        /// Sends key-up events for common modifier keys on the local machine.
        /// The RDP ActiveX control can consume modifier key-up messages (sending them to
        /// the remote server instead of the local OS), leaving Ctrl/Alt/Shift stuck in the
        /// pressed state.  Sending KEYEVENTF_KEYUP for a key that is already up is a no-op.
        /// Uses SendInput (modern API) instead of legacy keybd_event.
        /// Only releases keys that are not physically held down, to avoid breaking
        /// Shift/Ctrl/Alt input during transient focus changes (#2232).
        /// </summary>
        private static void ReleaseLocalModifierKeys()
        {
            const ushort VK_SHIFT   = 0x10;
            const ushort VK_CONTROL = 0x11;
            const ushort VK_MENU    = 0x12; // Alt / AltGr
            try
            {
                // GetAsyncKeyState returns the physical key state regardless of focus.
                // High bit set (0x8000) means the key is physically pressed right now.
                // Only release keys that are NOT physically held — this prevents
                // premature release of Shift/Ctrl/Alt during brief focus transitions
                // while preserving the fix for genuinely stuck modifier keys (#354).
                bool shiftHeld  = (NativeMethods.GetAsyncKeyState(VK_SHIFT)   & 0x8000) != 0;
                bool ctrlHeld   = (NativeMethods.GetAsyncKeyState(VK_CONTROL) & 0x8000) != 0;
                bool altHeld    = (NativeMethods.GetAsyncKeyState(VK_MENU)    & 0x8000) != 0;

                int count = (shiftHeld ? 0 : 1) + (ctrlHeld ? 0 : 1) + (altHeld ? 0 : 1);
                if (count == 0) return;

                NativeMethods.INPUT[] inputs = new NativeMethods.INPUT[count];
                int i = 0;
                if (!shiftHeld) inputs[i++] = MakeKeyUp(VK_SHIFT);
                if (!ctrlHeld)  inputs[i++] = MakeKeyUp(VK_CONTROL);
                if (!altHeld)   inputs[i++] = MakeKeyUp(VK_MENU);

                _ = NativeMethods.SendInput((uint)inputs.Length, inputs,
                    System.Runtime.InteropServices.Marshal.SizeOf<NativeMethods.INPUT>());
            }
            catch { }
        }

        private static NativeMethods.INPUT MakeKeyUp(ushort vk) => new()
        {
            type = NativeMethods.INPUT.INPUT_KEYBOARD,
            u = new NativeMethods.INPUTUNION
            {
                ki = new NativeMethods.KEYBDINPUT
                {
                    wVk = vk,
                    dwFlags = NativeMethods.KEYBDINPUT.KEYEVENTF_KEYUP,
                    dwExtraInfo = UIntPtr.Zero,
                }
            }
        };

        private static void RestoreLocalKeyboardLayout()
        {
            // Release any stuck modifier keys before restoring the layout so that
            // AltGr-based characters (e.g. Polish: śćźżąćłó) work immediately (#354).
            ReleaseLocalModifierKeys();

            // Refresh the Windows language bar indicator after RDP session ends (#2269).
            // The RDP ActiveX control intercepts keyboard input and suppresses the language
            // bar during a session. On disconnect, re-activating the current local layout
            // forces Windows to update the indicator in the taskbar.
            try
            {
                IntPtr hkl = NativeMethods.GetKeyboardLayout(0);
                if (hkl != IntPtr.Zero)
                    NativeMethods.ActivateKeyboardLayout(hkl, 0);
            }
            catch { }
        }

        private void LogAppliedShape()
        {
            try
            {
                if (connectionInfo == null || _rdpClient == null) return;
                int desktopW = 0, desktopH = 0, colorDepth = 0, perf = 0;
                bool smart = false, full = false;
                try
                {
                    desktopW = _rdpClient.DesktopWidth;
                    desktopH = _rdpClient.DesktopHeight;
                    colorDepth = _rdpClient.ColorDepth;
                    smart = _rdpClient.AdvancedSettings2.SmartSizing;
                    full = _rdpClient.FullScreen;
                    perf = _rdpClient.AdvancedSettings2.PerformanceFlags;
                }
                catch { /* a rejected read still leaves the requested values below */ }

                // What actually governs bandwidth on a slow link, read back from the control rather
                // than from our settings, because the control can refuse or override a value.
                int netType = -1, compress = -1, bitmapPersist = -1, keepAlive = -1, audioQuality = -1;
                string bandwidthDetection = "unknown";
                try
                {
                    compress = Convert.ToInt32(_rdpClient.AdvancedSettings2.Compress, CultureInfo.InvariantCulture);
                    bitmapPersist = Convert.ToInt32(_rdpClient.AdvancedSettings2.BitmapPersistence, CultureInfo.InvariantCulture);
                    keepAlive = Convert.ToInt32(_rdpClient.AdvancedSettings2.keepAliveInterval, CultureInfo.InvariantCulture);
                }
                catch { /* older control: the fields stay -1 */ }
                try
                {
                    if ((Control as AxHost)?.GetOcx() is MsRdpClient7NotSafeForScripting client7)
                    {
                        netType = Convert.ToInt32(client7.AdvancedSettings8.NetworkConnectionType, CultureInfo.InvariantCulture);
                        audioQuality = Convert.ToInt32(client7.AdvancedSettings8.AudioQualityMode, CultureInfo.InvariantCulture);
                    }
                }
                catch { /* the fields stay unknown */ }
                // IMsRdpClientAdvancedSettings8.BandwidthDetection is rejected by the RDC11 control
                // (get before Connect 0x8345000A; set after OnConnected/OnLoginComplete E_FAIL
                // 0x80004005; lab 2026-10-15). NetworkConnectionType is the only switch.
                bandwidthDetection = "unsupported";

                var property = typeof(ConnectionInfo).GetProperty("RDP" + "Auth" + "enticationLevel");
                int serverAuth = -1;
                object? serverAuthValue = property?.GetValue(connectionInfo);
                if (serverAuthValue != null)
                    serverAuth = Convert.ToInt32(serverAuthValue, CultureInfo.InvariantCulture);

                RuntimeDiagnostics.RdpShape(new RdpShapeInfo
                {
                    Session = _diagnosticRdpSession,
                    Protocol = GetType().Name,
                    Version = RdpVersion?.ToString() ?? "unknown",
                    ClientVersion = RdpProtocolVersion.ToString(),
                    Colors = connectionInfo.Colors.ToString(),
                    ColorDepth = colorDepth,
                    Resolution = connectionInfo.Resolution.ToString(),
                    Sizing = connectionInfo.RDPSizingMode.ToString(),
                    DesktopW = desktopW,
                    DesktopH = desktopH,
                    PanelW = InterfaceControl?.ClientSize.Width ?? 0,
                    PanelH = InterfaceControl?.ClientSize.Height ?? 0,
                    SmartSize = smart,
                    FullScreen = full,
                    ScaleRequested = connectionInfo.DesktopScaleFactor.ToString(),
                    ScaleApplied = (int)DesktopScaleFactor,
                    DeviceScale = (int)DeviceScaleFactor,
                    BitmapCache = connectionInfo.CacheBitmaps,
                    Clipboard = connectionInfo.RedirectClipboard,
                    Printers = connectionInfo.RedirectPrinters,
                    Ports = connectionInfo.RedirectPorts,
                    SmartCards = connectionInfo.RedirectSmartCards,
                    WebAuthn = connectionInfo.RedirectWebAuthn,
                    Aad = connectionInfo.EnableRdsAadAuth,
                    CredSsp = connectionInfo.UseCredSsp,
                    Console = connectionInfo.UseConsoleSession,
                    RedirectKeys = connectionInfo.RedirectKeys,
                    ViewOnly = _viewOnly,
                    Multimon = connectionInfo.RDPUseMultimon,
                    UiParent = _uiParentApplied,
                    Drives = connectionInfo.RedirectDiskDrives.ToString(),
                    DrivesCustom = !string.IsNullOrEmpty(connectionInfo.RedirectDiskDrivesCustom),
                    Sound = connectionInfo.RedirectSound.ToString(),
                    GatewayUsage = connectionInfo.RDGatewayUsageMethod.ToString(),
                    GatewaySet = !string.IsNullOrEmpty(connectionInfo.RDGatewayHostname),
                    PerfFlags = perf,
                    Wallpaper = connectionInfo.DisplayWallpaper,
                    Themes = connectionInfo.DisplayThemes,
                    FontSmoothing = connectionInfo.EnableFontSmoothing,
                    Composition = connectionInfo.EnableDesktopComposition,
                    FullWindowDrag = !connectionInfo.DisableFullWindowDrag,
                    MenuAnimations = !connectionInfo.DisableMenuAnimations,
                    CursorShadow = !connectionInfo.DisableCursorShadow,
                    CursorBlink = !connectionInfo.DisableCursorBlinking,
                    IdleMinutes = connectionInfo.RDPMinutesToIdleTimeout,
                    ServerAuth = serverAuth,
                    Port = connectionInfo.Port,
                    RestrictedAdmin = connectionInfo.UseRestrictedAdmin,
                    CredentialGuard = connectionInfo.UseRCG,
                    LoadBalanceSet = !string.IsNullOrEmpty(connectionInfo.LoadBalanceInfo),
                    StartProgramSet = !string.IsNullOrEmpty(connectionInfo.RDPStartProgram),
                    SignatureSet = !string.IsNullOrEmpty(connectionInfo.RDPSignature) || !string.IsNullOrEmpty(connectionInfo.RDPSignScope),
                    KeepTabs = mRemoteNG.Properties.OptionsTabsPanelsPage.Default.KeepTabsOpenAfterDisconnect,
                    ReconnectOnDisconnect = mRemoteNG.Properties.OptionsAdvancedPage.Default.ReconnectOnDisconnect,
                    ConfirmClose = mRemoteNG.Properties.Settings.Default.ConfirmCloseConnection,
                    ReconnectMax = mRemoteNG.Properties.Settings.Default.RdpReconnectionCount,
                    PerfFlagsRequested = _requestedPerfFlags,
                    NetAutoDetect = Properties.OptionsAdvancedPage.Default.RdpNetworkAutoDetect,
                    NetworkConnectionType = netType,
                    BandwidthDetection = bandwidthDetection,
                    Compress = compress,
                    BitmapPersistence = bitmapPersist,
                    KeepAliveMs = keepAlive,
                    AudioQualityMode = audioQuality,
                    AudioCapture = connectionInfo.RedirectAudioCapture
                });
            }
            catch (Exception ex)
            {
                RuntimeDiagnostics.SafeException("rdp_shape", ex);
            }
        }

        private void WriteCloseResources(string point, bool refresh, bool? wasConnected, bool? hostDisposedFirst,
            int desktopW, int desktopH, bool? smartSize, bool? fullScreen,
            string disconnect = "pending", int? disconnectHresult = null,
            string dispose = "pending", int? disposeHresult = null)
        {
            try
            {
                RuntimeDiagnostics.RdpResources(point, _diagnosticRdpSession, refresh, CloseTriggerForDiagnostics,
                    _diagnosticDisc, _diagnosticExt, wasConnected, loginComplete, hostDisposedFirst,
                    _phaseClock.ElapsedMs, desktopW, desktopH, smartSize, fullScreen,
                    disconnect, disconnectHresult, dispose, disposeHresult);
            }
            catch (Exception ex)
            {
                RuntimeDiagnostics.SafeException("rdp_resources", ex);
            }
        }

        private void CleanupResources()
        {
            try
            {
                _inputDiagnostics?.Dispose();
                _inputDiagnostics = null;
                if (Control != null)
                {
                    Control.Disposed -= OnControlDisposed;
                    Control.Leave -= RdpControl_Leave;
                }

                Application.RemoveMessageFilter(this);

                _extendedReconnectTimer?.Stop();
                _extendedReconnectTimer?.Dispose();
                _arcLivenessTimer?.Stop();
                _arcLivenessTimer?.Dispose();

                // Keep the parent available until native teardown has completed. AxHost.Dispose
                // owns that teardown and Control.Dispose removes the control afterwards.

                if (_rdpClient != null)
                {
                    // AxHost owns the ActiveX object and releases the wrapper also referenced by
                    // _rdpClient. Unadvise our sinks while that wrapper is usable; releasing it
                    // ourselves before AxHost teardown would separate the host's RCW prematurely.
                    bool hostAlreadyDisposed = Control?.IsDisposed ?? true;
                    int beforeW = 0, beforeH = 0;
                    bool? beforeSmart = null, beforeFull = null;
                    bool? wasConnected = null;
                    try
                    {
                        beforeW = _rdpClient.DesktopWidth;
                        beforeH = _rdpClient.DesktopHeight;
                        beforeSmart = _rdpClient.AdvancedSettings2.SmartSizing;
                        beforeFull = _rdpClient.FullScreen;
                        wasConnected = _rdpClient.Connected == 1;
                    }
                    catch { /* the control can already be unusable; the close line still records that */ }
                    WriteCloseResources("close_before", refresh: true, wasConnected, hostAlreadyDisposed,
                        beforeW, beforeH, beforeSmart, beforeFull);
                    StopLinkProbe();
                    WriteNetworkSummary("close");
                    string disconnect = _disconnectRequested ? "disconnect already requested" : "not connected";
                    string disconnectToken = hostAlreadyDisposed
                        ? "host_already_disposed"
                        : _disconnectRequested ? "already_requested" : "not_connected";
                    int? disconnectHresult = null;
                    string disposeToken = hostAlreadyDisposed ? "host_first" : "ok";
                    int? disposeHresult = null;
                    string release;
                    long disconnectMs = 0, disposeMs = 0;
                    if (hostAlreadyDisposed)
                    {
                        // CloseBG disposed the control first; its Disposed event brought us here
                        // with the wrapper already released. Nothing left to touch.
                        release = "wrapper released by the host";
                    }
                    else
                    {
                        // Closing is already underway; do not reenter Close from a native callback.
                        RemoveEventHandlers();
                        long disconnectStart = ClosePathDiagnostics.Now();
                        string disconnectStep = "read Connected";
                        try
                        {
                            if (!_disconnectRequested && _rdpClient.Connected == 1)
                            {
                                disconnectStep = "Disconnect";
                                _rdpClient.Disconnect();
                                disconnect = "disconnected";
                                disconnectToken = "disconnected";
                            }
                        }
                        catch (Exception ex)
                        {
                            disconnectHresult = ex.HResult;
                            disconnectToken = "threw";
                            disconnect = $"{disconnectStep} threw {ex.GetType().Name} 0x{ex.HResult:X8}";
                        }
                        disconnectMs = ClosePathDiagnostics.Since(disconnectStart);

                        long disposeStart = ClosePathDiagnostics.Now();
                        try
                        {
                            Control!.Dispose();
                            release = "host disposed here, wrapper released";
                        }
                        catch (Exception ex)
                        {
                            disposeHresult = ex.HResult;
                            disposeToken = "threw";
                            release = "host dispose threw " + ex.GetType().Name + " 0x" + ex.HResult.ToString("X8", CultureInfo.InvariantCulture);
                        }
                        disposeMs = ClosePathDiagnostics.Since(disposeStart);
                    }

                    _rdpClient = null!;
                    if (Interlocked.Exchange(ref _countedLive, 0) == 1)
                        ProcessResourceSnapshot.RdpClosed();
                    WriteCloseResources("close_after", refresh: true, wasConnected: false, hostAlreadyDisposed,
                        beforeW, beforeH, beforeSmart, beforeFull,
                        disconnectToken, disconnectHresult, disposeToken, disposeHresult);
                    string resources = RuntimeDiagnostics.CompactResources(refresh: false);

                    Runtime.MessageCollector.AddMessage(MessageClass.InformationMsg,
                        $"[#182] RDP cleanup on t{Environment.CurrentManagedThreadId}: {disconnect} ({disconnectMs} ms); {release} ({disposeMs} ms); host disposed first={hostAlreadyDisposed}; trigger={CloseTriggerForDiagnostics}; code={_diagnosticDisc?.ToString(CultureInfo.InvariantCulture) ?? "na"}; ext={_diagnosticExt?.ToString(CultureInfo.InvariantCulture) ?? "na"}; class={RuntimeDiagnostics.ClassifyDisconnect(_diagnosticDisc, _diagnosticExt)}; keep_tabs={(mRemoteNG.Properties.OptionsTabsPanelsPage.Default.KeepTabsOpenAfterDisconnect ? "true" : "false")}; confirm={mRemoteNG.Properties.Settings.Default.ConfirmCloseConnection}; {resources}",
                        true);
                }
            }
            catch (Exception ex)
            {
                Runtime.MessageCollector.AddExceptionStackTrace("Error during RDP control disposal", ex);
            }
        }

        private void OnControlDisposed(object? sender, EventArgs e)
        {
            Dispose();
        }
        #endregion

        #region Public Events & Handlers

        public delegate void LeaveFullscreenEventHandler(object sender, EventArgs e);

        private LeaveFullscreenEventHandler? _leaveFullscreenEvent;

        public event LeaveFullscreenEventHandler LeaveFullscreen
        {
            add => _leaveFullscreenEvent = (LeaveFullscreenEventHandler?)Delegate.Combine(_leaveFullscreenEvent, value);
            remove => _leaveFullscreenEvent = (LeaveFullscreenEventHandler?)Delegate.Remove(_leaveFullscreenEvent, value);
        }

        #endregion

        #region Enums

        public enum Defaults
        {
            Colors = RDPColors.Colors16Bit,
            Sounds = RDPSounds.DoNotPlay,
            Resolution = RDPResolutions.FitToWindow,
            Port = 3389
        }

        #endregion
        
        #region Reconnect Stuff

        private void tmrReconnect_Tick(object? sender, EventArgs e)
        {
            try
            {
                if (ReconnectGroup == null) return;

                bool srvReady = PortScanner.IsPortOpen(connectionInfo.Hostname, Convert.ToString(connectionInfo.Port, CultureInfo.InvariantCulture));

                ReconnectGroup.ServerReady = srvReady;

                if (!ReconnectGroup.ReconnectWhenReady || !srvReady) return;
                tmrReconnect.Enabled = false;
                ReconnectGroup.DisposeReconnectGroup();
                SetResolution();
                _rdpClient.Connect();
            }
            catch (Exception ex)
            {
                Runtime.MessageCollector.AddExceptionMessage(
                    string.Format(CultureInfo.InvariantCulture, Language.AutomaticReconnectError, connectionInfo.Hostname),
                    ex, MessageClass.WarningMsg, false);
            }
        }

        #endregion

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                CleanupResources();
            }
            base.Dispose(disposing);
        }

    }
}
