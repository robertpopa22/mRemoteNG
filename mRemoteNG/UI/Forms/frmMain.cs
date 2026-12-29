#region Usings
using mRemoteNG.App.Diagnostics;
using Microsoft.Win32;
using mRemoteNG.App;
using mRemoteNG.App.Info;
using mRemoteNG.App.Initialization;
using mRemoteNG.Config;
using mRemoteNG.Config.Connections;
using mRemoteNG.Config.DataProviders;
using mRemoteNG.Config.Putty;
using mRemoteNG.Config.Settings;
using mRemoteNG.Connection;
using mRemoteNG.Connection.Protocol;
using mRemoteNG.Messages;
using mRemoteNG.Messages.MessageWriters;
using mRemoteNG.Themes;
using mRemoteNG.Tools;
using mRemoteNG.Tools.Cmdline;
using mRemoteNG.Tree;
using mRemoteNG.Tree.Root;
using mRemoteNG.UI.Menu;
using mRemoteNG.UI.Tabs;
using mRemoteNG.UI.TaskDialog;
using mRemoteNG.UI.Window;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Configuration;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using mRemoteNG.UI.Panels;
using WeifenLuo.WinFormsUI.Docking;
using mRemoteNG.UI.Controls;
using mRemoteNG.UI.Controls.ConnectionTree;
using mRemoteNG.Resources.Language;
using System.Runtime.Versioning;
using mRemoteNG.Config.Settings.Registry;
using System.Threading; // ADDED
using mRemoteNG.Config.Connections.Multiuser;
#endregion

// ReSharper disable MemberCanBePrivate.Global

namespace mRemoteNG.UI.Forms
{
    [SupportedOSPlatform("windows")]
    public partial class FrmMain : IMessageFilter
    {
        // CHANGED: lazy, thread-safe, STA-enforced initialization
        private static readonly Lazy<FrmMain> s_default =
            new(InitializeOnSta, LazyThreadSafetyMode.ExecutionAndPublication);

        public static FrmMain Default => s_default.Value;

        public static bool IsCreated => s_default.IsValueCreated;

        /// <summary>
        /// True once the main window has started closing or is gone. Startup can still be on the
        /// stack then: a restored RDP tab connects inside FrmMain_Load, IMsRdpClient.Connect pumps
        /// messages, and a WM_CLOSE that arrives meanwhile runs the whole shutdown (save included)
        /// nested inside that call. Code that unwinds afterwards checks this and stops instead of
        /// treating the disposed controls as a broken connections file. Never creates the form.
        /// </summary>
        public static bool IsShuttingDown =>
            IsCreated && (Default.IsClosing || Default.IsDisposed || Default.Disposing);

        private static FrmMain InitializeOnSta()
        {
            // Enforce STA to avoid OLE/WinForms threading violations
            if (Thread.CurrentThread.GetApartmentState() != ApartmentState.STA)
            {
                // If we're already on a WinForms UI thread with a sync context, marshal to it
                if (SynchronizationContext.Current is WindowsFormsSynchronizationContext ctx)
                {
                    FrmMain? created = null;
                    ctx.Send(_ => created = new FrmMain(), null);
                    return created!;
                }

                throw new ThreadStateException("FrmMain must be created on an STA thread.");
            }

            try
            {
                return new FrmMain();
            }
            catch (ConfigurationErrorsException ex)
            {
                ProgramRoot.HandleCorruptedUserConfig(ex);
                return new FrmMain();
            }
        }

        private static ClipboardchangeEventHandler? _clipboardChangedEvent;
        private bool _inSizeMove;
        private bool _inMouseActivate;
        private bool _isApplicationActivated = true;
        private bool _pendingActivateConnectionOnAppReactivation;
        private bool _suppressConnectionFocusRestoreForNonClientClose;
        private bool _usingSqlServer;
        private string? _connectionsFileName;
        private bool _showFullPathInTitle;
        private readonly AdvancedWindowMenu _advancedWindowMenu;
        private ConnectionInfo? _selectedConnection;
        private readonly IList<IMessageWriter> _messageWriters = [];
        private readonly ThemeManager _themeManager;
        private readonly NewCustomTab _screenshotsBottomTab = new();
        private readonly FileBackupPruner _backupPruner = new();
        private readonly System.Windows.Forms.Timer _autoLockTimer = new() { Interval = 1000 };
        private readonly System.Windows.Forms.Timer _runtimeDiagnosticsPulseTimer = new() { Interval = 1000 };
        private bool _runtimeDiagnosticsPulseStarted;
        private const int AutoLockIdleThresholdMs = 5 * 60 * 1000;
        private volatile bool _autoLockKnownDisabledWhileIdle;
        private const int HOTKEY_ID_ACTIVATE = 1;
        private const int HT_CLOSE = 20;
        private bool _isAutoLocked;
        private bool _unlockPromptInProgress;
        private static FrmOptions? _optionsForm;
        public static FrmOptions? OptionsForm
        {
            get
            {
                if (_optionsForm == null || _optionsForm.IsDisposed)
                    OptionsForm = new FrmOptions();
                return _optionsForm;
            }
            set
            {
                if (_optionsForm != null) _optionsForm.Disposed -= OptionsFormDisposed;
                _optionsForm = value;
                if (_optionsForm != null) _optionsForm.Disposed += OptionsFormDisposed;
            }
        }

        private static void OptionsFormDisposed(object? sender, EventArgs e)
        {
            if (ReferenceEquals(sender, _optionsForm)) OptionsForm = null;
        }

        /// <summary>
        /// Recreates the OptionsForm if it has been disposed.
        /// This method should be called when OptionsForm is in an invalid state.
        /// </summary>
        public static void RecreateOptionsForm()
        {
            Logger.Instance.Log?.Debug("[FrmMain.RecreateOptionsForm] Recreating OptionsForm");

            // Dispose the old form if it exists
            if (OptionsForm != null && !OptionsForm.IsDisposed)
            {
                Logger.Instance.Log?.Debug("[FrmMain.RecreateOptionsForm] Disposing old OptionsForm");
                OptionsForm.Dispose();
            }

            // Create a new instance
            OptionsForm = new FrmOptions();
            Logger.Instance.Log?.Debug("[FrmMain.RecreateOptionsForm] New OptionsForm created");
        }

        internal FullscreenHandler Fullscreen { get; set; }
        internal mRemoteNG.UI.PresentationModeHandler PresentationMode { get; set; }

        /// <summary>
        /// The <see cref="Properties.Settings"/> instance used by this form.
        /// Defaults to <see cref="Properties.Settings.Default"/> but can be
        /// overridden via the <see cref="FrmMain(Properties.Settings)"/>
        /// constructor to enable in-memory-only acceptance testing (#1259).
        /// </summary>
        internal Properties.Settings Settings { get; }

        //Added theming support
        private readonly ToolStripRenderer _toolStripProfessionalRenderer = new ToolStripProfessionalRenderer();

        private FrmMain() : this(Properties.Settings.Default) { }

        /// <summary>
        /// Creates an <see cref="FrmMain"/> instance backed by the given
        /// <paramref name="settings"/> object instead of the file-persisted
        /// <see cref="Properties.Settings.Default"/> singleton.
        /// </summary>
        internal FrmMain(Properties.Settings settings)
        {
            Settings = settings;
            _showFullPathInTitle = Properties.OptionsAppearancePage.Default.ShowCompleteConsPathInTitle;
            InitializeComponent();

            Screen targetScreen = (Screen.AllScreens.Length > 1) ? Screen.AllScreens[1] : Screen.AllScreens[0];

            Rectangle viewport = targetScreen.WorkingArea;
            
            // normally it should be screens[1] however due DPI apply 1 size "same" as default with 100%
            this.Left = viewport.Left + (targetScreen.Bounds.Size.Width / 2) - (this.Width / 2);
            this.Top = viewport.Top + (targetScreen.Bounds.Size.Height / 2) - (this.Height / 2);

            Fullscreen = new FullscreenHandler(this);
            PresentationMode = new mRemoteNG.UI.PresentationModeHandler(this);

            //Theming support
            var themeSw = Stopwatch.StartNew();
            _themeManager = ThemeManager.getInstance();
            vsToolStripExtender.DefaultRenderer = _toolStripProfessionalRenderer;
            ApplyTheme();
            Debug.Print($"[Startup] ThemeManager+ApplyTheme: {themeSw.ElapsedMilliseconds}ms");

            _advancedWindowMenu = new AdvancedWindowMenu(this);
            _autoLockTimer.Tick += AutoLockTimer_Tick;
            _runtimeDiagnosticsPulseTimer.Tick += (_, _) => RuntimeDiagnostics.PulseUi();
            Application.AddMessageFilter(this);
        }

        #region Properties

        public FormWindowState PreviousWindowState { get; set; }

        public bool IsClosing { get; private set; }

        private bool _mainWindowClosingInProgress;

        public bool AreWeUsingSqlServerForSavingConnections
        {
            get => _usingSqlServer;
            set
            {
                if (_usingSqlServer == value)
                {
                    return;
                }

                _usingSqlServer = value;
                UpdateWindowTitle();
            }
        }

        public string? ConnectionsFileName
        {
            get => _connectionsFileName;
            set
            {
                if (_connectionsFileName == value)
                {
                    return;
                }

                _connectionsFileName = value;
                UpdateWindowTitle();
            }
        }

        public bool ShowFullPathInTitle
        {
            get => _showFullPathInTitle;
            set
            {
                if (_showFullPathInTitle == value)
                {
                    return;
                }

                _showFullPathInTitle = value;
                UpdateWindowTitle();
            }
        }

        public ConnectionInfo? SelectedConnection
        {
            get => _selectedConnection;
            set
            {
                if (_selectedConnection == value) return;
                _selectedConnection = value;
                UpdateWindowTitle();
            }
        }

        #endregion

        #region Startup & Shutdown

        /// <summary>
        /// Application.Run shows the main form through here, and Form.SetVisibleCore raises Load
        /// from inside this call. When the window is closed while Load is still running (see
        /// <see cref="IsShuttingDown"/>), the form is disposed by the time Load returns; for a
        /// maximized or topmost window WinForms then focuses its active control, which needs the
        /// handle of the disposed form, and the ObjectDisposedException escaped Application.Run
        /// as a fatal crash after a clean shutdown. There is nothing left to show, so only that
        /// case is absorbed.
        /// </summary>
        protected override void SetVisibleCore(bool value)
        {
            try
            {
                base.SetVisibleCore(value);
            }
            catch (ObjectDisposedException ex) when (value && IsDisposed)
            {
                ClosePathDiagnostics.Log($"main window SetVisibleCore: closed during Load, nothing left to show ({ex.ObjectName})");
            }
        }

        private void FrmMain_Load(object sender, EventArgs e)
        {
            var totalSw = Stopwatch.StartNew();
            var phaseSw = new Stopwatch();
            MessageCollector messageCollector = Runtime.MessageCollector;

            phaseSw.Restart();
            SettingsLoader settingsLoader = new(this, messageCollector, _quickConnectToolStrip, _externalToolsToolStrip, _multiSshToolStrip, msMain);
            settingsLoader.LoadSettings();
            ApplyWindowSizeLockSetting();
            long settingsMs = phaseSw.ElapsedMilliseconds;
            Debug.Print($"[Startup] SettingsLoad: {settingsMs}ms");

            MessageCollectorSetup.SetupMessageCollector(messageCollector, _messageWriters);
            MessageCollectorSetup.BuildMessageWritersFromSettings(_messageWriters);

            // Post early phase timing now that messageCollector is ready
            messageCollector.AddMessage(Messages.MessageClass.InformationMsg, $"[Startup] SettingsLoad: {settingsMs}ms");
            RuntimeDiagnostics.StartupPhase("settings_load", settingsMs);
            StartupLoadTrace.LogProgramFiles(messageCollector);

            phaseSw.Restart();
            Startup.Instance.InitializeProgram(messageCollector, Stopwatch.GetTimestamp());
            Debug.Print($"[Startup] InitializeProgram: {phaseSw.ElapsedMilliseconds}ms");
            messageCollector.AddMessage(Messages.MessageClass.InformationMsg, $"[Startup] InitializeProgram: {phaseSw.ElapsedMilliseconds}ms");
            RuntimeDiagnostics.StartupPhase("initialize_program", phaseSw.ElapsedMilliseconds);

            SetMenuDependencies();

            Runtime.WindowList = [];

            phaseSw.Restart();
            DockPanelLayoutLoader uiLoader = new(this, messageCollector);
            uiLoader.LoadPanelsFromXml();
            Debug.Print($"[Startup] PanelLayout: {phaseSw.ElapsedMilliseconds}ms");
            messageCollector.AddMessage(Messages.MessageClass.InformationMsg, $"[Startup] PanelLayout: {phaseSw.ElapsedMilliseconds}ms");
            RuntimeDiagnostics.StartupPhase("panel_layout", phaseSw.ElapsedMilliseconds);

            ShowHidePanelTabs();

            LockToolbarPositions(Settings.LockToolbars);
            Settings.PropertyChanged += OnApplicationSettingChanged;
            Properties.OptionsConnectionsPage.Default.PropertyChanged += OnConnectionsPageSettingChanged;

            _themeManager.ThemeChanged += ApplyTheme;

            NativeMethods.AddClipboardFormatListener(Handle);

            if (Properties.App.Default.ResetPanels)
                SetDefaultLayout();
            else
                SetLayout();

            ShowHidePanelTabs();
            SetPanelLock();

            Runtime.ConnectionsService.ConnectionsLoaded += ConnectionsServiceOnConnectionsLoaded;
            Runtime.ConnectionsService.ConnectionsSaved += ConnectionsServiceOnConnectionsSaved;

            // Close splash screen and shut down its WPF Dispatcher to prevent the
            // background WPF message pump from intercepting WinForms mouse events.
            phaseSw.Restart();
            ProgramRoot.CloseSplash();
            Debug.Print($"[Startup] CloseSplash: {phaseSw.ElapsedMilliseconds}ms");

            // Show basic title ("mRemoteNG vX.Y.Z") immediately after splash closes.
            // ConnectionsLoaded will update it again with the connection file name.
            UpdateWindowTitle();

            phaseSw.Restart();
            CredsAndConsSetup.LoadCredsAndCons();
            Debug.Print($"[Startup] LoadConnections: {phaseSw.ElapsedMilliseconds}ms");
            messageCollector.AddMessage(Messages.MessageClass.InformationMsg, $"[Startup] LoadConnections: {phaseSw.ElapsedMilliseconds}ms");
            RuntimeDiagnostics.StartupPhase("load_connections", phaseSw.ElapsedMilliseconds);

            // The window was closed while the restored connections were opening, and shutdown has
            // already saved and torn everything down. The rest of startup would only touch the
            // disposed form, start timers and hotkeys, and launch start-up tools for an
            // application that is gone.
            if (IsShuttingDown)
            {
                ClosePathDiagnostics.Log($"main window Load: closed during startup (disposed {IsDisposed}); the rest of startup is skipped");
                return;
            }

            _autoLockTimer.Start();

            // Initialize panel binding for Connections and Config panels
            UI.Panels.PanelBinder.Instance.Initialize();

            // Respect the active panel restored from persisted dock layout.
            // Fallback to the Connections panel only when no active content was restored.
            if (pnlDock.ActiveContent == null && AppWindows.TreeForm?.Visible == true)
            {
                AppWindows.TreeForm.Focus();
            }

            PuttySessionsManager.Instance.StartWatcher();

            Startup.CreateConnectionsProvider(messageCollector);

            _advancedWindowMenu.BuildAdditionalMenuItems();
            SystemEvents.DisplaySettingsChanged += _advancedWindowMenu.OnDisplayChanged;
            SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;
            SystemEvents.PowerModeChanged += OnPowerModeChanged;
            ApplyLanguage();

            Opacity = 1;

            pnlDock.ShowDocumentIcon = true;

            // Register global hotkey Ctrl+Alt+Home to activate mRemoteNG (#1169)
            NativeMethods.RegisterHotKey(Handle, HOTKEY_ID_ACTIVATE,
                NativeMethods.MOD_CONTROL | NativeMethods.MOD_ALT | NativeMethods.MOD_NOREPEAT,
                NativeMethods.VK_HOME);

            if (Properties.OptionsStartupExitPage.Default.StartMinimized)
            {
                WindowState = FormWindowState.Minimized;
                if (Properties.OptionsAppearancePage.Default.MinimizeToTray)
                    ShowInTaskbar = false;
            }
            PowerAwareness.IsMinimized = WindowState == FormWindowState.Minimized;
            if (Properties.OptionsStartupExitPage.Default.StartFullScreen)
            {
                Fullscreen.Value = true;
            }

            // FrmOptions is lazy-loaded on first access — no need to create at startup
            InterfaceFont.ApplyToOpenForms();
            WindowTitleBar.ApplyToOpenForms(OsAppTheme.CaptionIsDark(ThemeManager.getInstance().ActiveTheme));
            Debug.Print($"[Startup] Total FrmMain_Load: {totalSw.ElapsedMilliseconds}ms");
            messageCollector.AddMessage(Messages.MessageClass.InformationMsg, $"[Startup] Total: {totalSw.ElapsedMilliseconds}ms");
            RuntimeDiagnostics.StartupPhase("total", totalSw.ElapsedMilliseconds);
            StartupLoadTrace.Finish(messageCollector);
            RuntimeDiagnostics.PulseUi();
            RuntimeDiagnostics.StartUiWatchdog();
            _runtimeDiagnosticsPulseStarted = true;
            if (WindowState != FormWindowState.Minimized)
                _runtimeDiagnosticsPulseTimer.Start();

            // Auto-start external tools flagged with RunOnStartup (#318)
            foreach (var tool in Runtime.ExternalToolsService.ExternalTools)
            {
                if (tool.RunOnStartup)
                    tool.StartForAutoRun();
            }

            StartConnectionsRequestedOnStartupFromCommandLine();

            if (!Properties.OptionsTabsPanelsPage.Default.CreateEmptyPanelOnStartUp)
            {
                return;
            }
            string panelName = !string.IsNullOrEmpty(Properties.OptionsTabsPanelsPage.Default.StartUpPanelName) ? Properties.OptionsTabsPanelsPage.Default.StartUpPanelName : "New Panel";

            if (!PanelAdder.DoesPanelExist(panelName))
                PanelAdder.AddPanel(panelName);
        }

        private void StartConnectionsRequestedOnStartupFromCommandLine()
        {
            string? startupConnectTo = StartupArgumentsInterpreter.StartupConnectTo;
            if (!string.IsNullOrWhiteSpace(startupConnectTo))
            {
                RootNodeInfo? rootConnectionNode = GetConnectionRootNodeInfo();
                if (rootConnectionNode != null)
                    new CommandLineConnectionOpener(Runtime.ConnectionInitiator, startupConnectTo, "--startup").Execute(rootConnectionNode);
            }

            string? quickConnectTo = StartupArgumentsInterpreter.QuickConnectTo;
            if (!string.IsNullOrWhiteSpace(quickConnectTo))
            {
                string protocol = StartupArgumentsInterpreter.QuickConnectProtocol
                    ?? Properties.Settings.Default.QuickConnectProtocol;
                ConnectionInfo? connectionInfo = ConnectionsService.CreateQuickConnect(
                    quickConnectTo, Converter.StringToProtocol(protocol));
                if (connectionInfo != null)
                    Runtime.ConnectionInitiator.OpenConnection(connectionInfo, ConnectionInfo.Force.DoNotJump);
            }

            if (StartupArgumentsInterpreter.ExitAfterLastConnection)
                Runtime.ConnectionInitiator.ConnectionClosed += OnConnectionClosedExitAfterLast;
        }

        private void OnConnectionClosedExitAfterLast(string hostname, string protocol)
        {
            if (Runtime.ConnectionInitiator.ActiveConnections.Any())
                return;

            Runtime.ConnectionInitiator.ConnectionClosed -= OnConnectionClosedExitAfterLast;

            if (InvokeRequired)
                BeginInvoke(Application.Exit);
            else
                Application.Exit();
        }

        private void ApplyLanguage()
        {
            fileMenu.ApplyLanguage();
            sessionsMenu.ApplyLanguage();
            viewMenu.ApplyLanguage();
            connectionsMenu.ApplyLanguage();
            toolsMenu.ApplyLanguage();
            helpMenu.ApplyLanguage();
            _quickConnectToolStrip.ApplyLanguage();
            _externalToolsToolStrip.ApplyLanguage();
            _multiSshToolStrip.ApplyLanguage();
        }

        private void OnApplicationSettingChanged(object sender, PropertyChangedEventArgs propertyChangedEventArgs)
        {
            switch (propertyChangedEventArgs.PropertyName)
            {
                case nameof(Properties.Settings.LockToolbars):
                    LockToolbarPositions(Settings.LockToolbars);
                    break;
                case nameof(Properties.Settings.LockWindowSize):
                    ApplyWindowSizeLockSetting();
                    break;
                case nameof(Properties.Settings.ViewMenuExternalTools):
                    LockToolbarPositions(Settings.LockToolbars);
                    break;
                case nameof(Properties.Settings.ViewMenuMessages):
                    LockToolbarPositions(Settings.LockToolbars);
                    break;
                case nameof(Properties.Settings.ViewMenuMultiSSH):
                    LockToolbarPositions(Settings.LockToolbars);
                    break;
                case nameof(Properties.Settings.ViewMenuQuickConnect):
                    LockToolbarPositions(Settings.LockToolbars);
                    break;
                default:
                    return;
            }
        }

        private void OnConnectionsPageSettingChanged(object sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(Properties.OptionsConnectionsPage.Default.ShowHostStatus))
            {
                // Repaint tree so host status overlays appear/disappear immediately
                AppWindows.TreeForm?.ConnectionTree?.RebuildAll(false);
            }

            if (e.PropertyName == nameof(Properties.OptionsConnectionsPage.Default.WatchConnectionFile))
            {
                if (Properties.OptionsConnectionsPage.Default.WatchConnectionFile)
                {
                    // Enable file watcher
                    if (!Properties.OptionsDBsPage.Default.UseSQLServer)
                    {
                        string startupFile = ConnectionsService.GetStartupConnectionFileName();
                        if (!string.IsNullOrEmpty(startupFile))
                        {
                            Runtime.ConnectionsService.RemoteConnectionsSyncronizer?.Dispose();
                            Runtime.ConnectionsService.RemoteConnectionsSyncronizer = new RemoteConnectionsSyncronizer(new FileConnectionsUpdateChecker(startupFile));
                            Runtime.ConnectionsService.RemoteConnectionsSyncronizer.Enable();
                        }
                    }
                }
                else
                {
                    // Disable file watcher (if active and not using SQL)
                    if (!Properties.OptionsDBsPage.Default.UseSQLServer)
                    {
                        Runtime.ConnectionsService.RemoteConnectionsSyncronizer?.Disable();
                        Runtime.ConnectionsService.RemoteConnectionsSyncronizer?.Dispose();
                        Runtime.ConnectionsService.RemoteConnectionsSyncronizer = null;
                    }
                }
            }
        }

        internal (Point Menu, Point QuickConnect)? SharedToolbarPositions { get; private set; }

        private void WatchToolbarWidth()
        {
            var panel = tsContainer.TopToolStripPanel;
            bool pending = false;
            void QueueFit(object? sender, EventArgs e)
            {
                if (pending || IsShuttingDown || !IsHandleCreated) return;
                pending = true;
                BeginInvoke(() =>
                {
                    pending = false;
                    if (!IsShuttingDown && WindowState != FormWindowState.Minimized)
                        FitToolbarRow(panel);
                });
            }

            // A user drag supersedes a temporary split. Join only after WinForms finishes
            // laying out both strips, including the hosted Quick Connect combo.
            msMain.EndDrag += (_, _) => SharedToolbarPositions = null;
            _quickConnectToolStrip.EndDrag += (_, _) => SharedToolbarPositions = null;
            panel.Layout += QueueFit;
            msMain.LayoutCompleted += QueueFit;
            _quickConnectToolStrip.LayoutCompleted += QueueFit;
            QueueFit(this, EventArgs.Empty);
        }

        private void FitToolbarRow(ToolStripPanel panel)
        {
            var quick = _quickConnectToolStrip;
            if (msMain.Parent != panel || quick.Parent != panel)
            {
                SharedToolbarPositions = null;
                return;
            }
            if (!msMain.Visible || !quick.Visible || panel.ClientSize.Width <= 0) return;

            int menuWidth = msMain.GetPreferredSize(Size.Empty).Width;
            int quickWidth = quick.GetPreferredSize(Size.Empty).Width;
            int needed = menuWidth + quickWidth + panel.RowMargin.Horizontal + msMain.Margin.Horizontal + quick.Margin.Horizontal;
            if (needed > panel.DisplayRectangle.Width)
            {
                if (SharedToolbarPositions != null || !panel.Rows.Any(row =>
                    row.Controls.Contains(msMain) && row.Controls.Contains(quick))) return;

                SharedToolbarPositions = (msMain.Location, quick.Location);
                panel.Join(quick, new Point(panel.RowMargin.Left, panel.Height + 1));
                panel.Join(msMain, new Point(panel.RowMargin.Left, msMain.Top));
            }
            else if (SharedToolbarPositions is { } saved)
            {
                SharedToolbarPositions = null;
                panel.Join(quick, new Point(saved.QuickConnect.X, msMain.Top));
                panel.Join(msMain, new Point(saved.Menu.X, quick.Top));
            }
        }

        private void LockToolbarPositions(bool shouldBeLocked)
        {
            ToolStrip[] toolbars = [_quickConnectToolStrip, _multiSshToolStrip, _externalToolsToolStrip, msMain];
            foreach (ToolStrip toolbar in toolbars)
            {
                toolbar.GripStyle = shouldBeLocked ? ToolStripGripStyle.Hidden : ToolStripGripStyle.Visible;
            }
        }

        private void ApplyWindowSizeLockSetting()
        {
            bool lockWindowSize = Settings.LockWindowSize;
            FormBorderStyle = lockWindowSize ? FormBorderStyle.FixedSingle : FormBorderStyle.Sizable;
            MaximizeBox = !lockWindowSize;
        }

        private void ConnectionsServiceOnConnectionsLoaded(object? sender, ConnectionsLoadedEventArgs connectionsLoadedEventArgs)
        {
            UpdateWindowTitle();
            UI.Taskbar.JumpListManager.Initialize();
            StartRestApiIfConfigured();
            Runtime.RebindHostStatusMonitorToCurrentModel();
            _autoLockKnownDisabledWhileIdle = false;
        }

        private static void StartRestApiIfConfigured()
        {
            if (Runtime.RestApi is { IsRunning: true }) return;

            try
            {
                string configPath = System.IO.Path.Combine(App.Info.SettingsFileInfo.SettingsPath, "restapi.json");
                if (!System.IO.File.Exists(configPath)) return;

                string json = System.IO.File.ReadAllText(configPath);
                var doc = System.Text.Json.JsonDocument.Parse(json);
                var root = doc.RootElement;

                bool enabled = root.TryGetProperty("enabled", out var ep) && ep.GetBoolean();
                if (!enabled) return;

                int port = root.TryGetProperty("port", out var pp) ? pp.GetInt32() : 8234;
                string apiKey = root.TryGetProperty("apiKey", out var kp) ? kp.GetString() ?? "" : "";

                if (string.IsNullOrWhiteSpace(apiKey))
                {
                    apiKey = RestApiService.GenerateApiKey();
                    // Write back the generated key
                    string updated = System.Text.Json.JsonSerializer.Serialize(new { enabled = true, port, apiKey });
                    System.IO.File.WriteAllText(configPath, updated);
                    Runtime.MessageCollector.AddMessage(MessageClass.InformationMsg,
                        $"REST API key generated and saved to {configPath}");
                }

                Runtime.RestApi = new RestApiService(port, apiKey);
                Runtime.RestApi.Start();
            }
            catch (Exception ex)
            {
                Runtime.MessageCollector.AddMessage(MessageClass.WarningMsg,
                    $"Failed to start REST API: {ex.Message}");
            }
        }

        private void ConnectionsServiceOnConnectionsSaved(object sender, ConnectionsSavedEventArgs connectionsSavedEventArgs)
        {
            if (connectionsSavedEventArgs.UsingDatabase)
                return;

            FileBackupPruner.PruneBackupFiles(connectionsSavedEventArgs.ConnectionFileName, Properties.OptionsBackupPage.Default.BackupFileKeepCount);
        }

        private void SetMenuDependencies()
        {
            fileMenu.TreeWindow = AppWindows.TreeForm;

            viewMenu.TsExternalTools = _externalToolsToolStrip;
            viewMenu.TsQuickConnect = _quickConnectToolStrip;
            viewMenu.TsMultiSsh = _multiSshToolStrip;
            viewMenu.FullscreenHandler = Fullscreen;
            viewMenu.PresentationMode = PresentationMode;
            viewMenu.MainForm = this;

            toolsMenu.MainForm = this;


            // Wire quick-connect text to live-filter the connection tree (#1603)
            _quickConnectToolStrip.QuickConnectComboBox.TextChanged += OnQuickConnectTextChanged;
            _quickConnectToolStrip.QuickConnectComboBox.ConnectRequested += OnQuickConnectConnected;
        }

        private void OnQuickConnectTextChanged(object? sender, EventArgs e)
        {
            AppWindows.TreeForm?.FilterByQuickConnect(_quickConnectToolStrip.QuickConnectComboBox.Text.Trim());
        }

        private void OnQuickConnectConnected(object sender, QuickConnectComboBox.ConnectRequestedEventArgs e)
        {
            AppWindows.TreeForm?.FilterByQuickConnect(string.Empty);
        }

        //Theming support
        private void ApplyTheme()
        {
            if (!_themeManager.ThemingActive)
            {
                MremoteNGThemeBase.ApplyToDockPanel(pnlDock, _themeManager.DefaultTheme.Theme);
                if (pnlDock.Theme?.Measures != null)
                {
                    pnlDock.Theme.Measures.SplitterSize = Properties.OptionsTabsPanelsPage.Default.SplitterSize;
                    pnlDock.Theme.Measures.DockPadding = Properties.OptionsTabsPanelsPage.Default.DockPadding;
                }
                ResetThemeColors();
                return;
            }

            try
            {
                // this will always throw when turning themes on from
                // the options menu.
                MremoteNGThemeBase.ApplyToDockPanel(pnlDock, _themeManager.ActiveTheme.Theme);
                if (pnlDock.Theme?.Measures != null)
                {
                    pnlDock.Theme.Measures.SplitterSize = Properties.OptionsTabsPanelsPage.Default.SplitterSize;
                    pnlDock.Theme.Measures.DockPadding = Properties.OptionsTabsPanelsPage.Default.DockPadding;
                }
            }
            catch (Exception)
            {
                _ = 0; // intentionally ignore exception
            }

            // Persist settings when rebuilding UI
            try
            {
                vsToolStripExtender.SetStyle(msMain, _themeManager.ActiveTheme.Version, _themeManager.ActiveTheme.Theme);
                // #258/#259: SetStyle writes back the menu captions it saved on its first call,
                // which ran before ApplyLanguage, so every theme change turned the menus English.
                ApplyLanguage();
                vsToolStripExtender.SetStyle(_quickConnectToolStrip, _themeManager.ActiveTheme.Version, _themeManager.ActiveTheme.Theme);
                vsToolStripExtender.SetStyle(_externalToolsToolStrip, _themeManager.ActiveTheme.Version, _themeManager.ActiveTheme.Theme);
                vsToolStripExtender.SetStyle(_multiSshToolStrip, _themeManager.ActiveTheme.Version, _themeManager.ActiveTheme.Theme);

                if (!_themeManager.ActiveAndExtended)
                {
                    ResetThemeColors();
                    return;
                }
                tsContainer.TopToolStripPanel.BackColor = _themeManager.ActiveTheme.ExtendedPalette?.getColor("CommandBarMenuDefault_Background") ?? BackColor;
                BackColor = _themeManager.ActiveTheme.ExtendedPalette?.getColor("Dialog_Background") ?? BackColor;
                ForeColor = _themeManager.ActiveTheme.ExtendedPalette?.getColor("Dialog_Foreground") ?? ForeColor;
            }
            catch (Exception ex)
            {
                Runtime.MessageCollector.AddExceptionStackTrace("Error applying theme", ex, MessageClass.WarningMsg);
            }
        }

        private void ResetThemeColors()
        {
            tsContainer.TopToolStripPanel.ResetBackColor();
            ResetBackColor();
            ResetForeColor();
        }

        private async void FrmMain_Shown(object sender, EventArgs e)
        {
            // Bring the main window to the front after splash screen closes
            Activate();
            BringToFront();
            NativeMethods.SetForegroundWindow(Handle);
            LogDpiState("startup", DeviceDpi, DeviceDpi);
            if (FitChromeFonts())
                LogDpiState("startup after fit", DeviceDpi, DeviceDpi);
            WatchToolbarWidth();

            PromptForUpdatesPreference();
            StartOptionsPrebuild();
            await CheckForUpdates();
        }

        /// <summary>
        /// #232: the Options pages are few, so after startup they are built while the application
        /// is idle, one page per idle moment, and the first Options open finds them ready. The UI
        /// thread is the only thread that may create them; one page costs at most ~90 ms measured
        /// at 96 DPI, which keeps each step below a noticeable pause. Starts a few seconds after the
        /// window is shown, so restored connections and the first paint go first.
        /// </summary>
        private void StartOptionsPrebuild()
        {
            var delay = new System.Windows.Forms.Timer { Interval = 3000 };
            delay.Tick += (_, _) =>
            {
                delay.Stop();
                delay.Dispose();
                if (IsDisposed || IsShuttingDown) return;
                Application.Idle += PrebuildOptionsOnIdle;
            };
            delay.Start();
        }

        private void PrebuildOptionsOnIdle(object? sender, EventArgs e)
        {
            bool more;
            try
            {
                more = !IsDisposed && !IsShuttingDown && OptionsForm is { } form && form.PrebuildNextPage();
            }
            catch (Exception ex)
            {
                // Prebuilding is an optimisation: a page that fails here is built on selection.
                Runtime.MessageCollector.AddExceptionStackTrace("Options page prebuild stopped", ex, Messages.MessageClass.WarningMsg);
                more = false;
            }
            if (!more)
                Application.Idle -= PrebuildOptionsOnIdle;
        }

        /// <summary>
        /// #198: after 96 -> 192 the menu stayed at 16px while the dock panel went to 30px.
        /// The menu font is cached at the first DPI. .NET 10 does not rescale a ToolStrip when
        /// the old and new DPI it is handed are equal. SizeInPoints of a non-point font uses the
        /// screen DC, so the same 16px line was logged as 4.5pt. The line below records the unit,
        /// the raw size, and the line spacing at the window DPI. Chrome that still disagrees with
        /// the dock panel is then rebuilt from that panel.
        /// </summary>
        protected override void OnDpiChanged(DpiChangedEventArgs e)
        {
            try
            {
                base.OnDpiChanged(e);
                InterfaceFont.ApplyToOpenForms();
                LogDpiState("dpi change", e.DeviceDpiOld, e.DeviceDpiNew);
                if (FitChromeFonts())
                    LogDpiState("dpi change after fit", e.DeviceDpiNew, e.DeviceDpiNew);
            }
            finally
            {
                // #209: a combo box whose window Windows refused to recreate during the DPI change is
                // given one back after the whole change has been delivered. #224: queued even when
                // the font work above throws, which would otherwise skip the repair.
                if (!IsDisposed && !Disposing && IsHandleCreated)
                    BeginInvoke(RecreateLostWindows);
            }
        }

        private void RecreateLostWindows()
        {
            try
            {
                foreach (string result in WindowHandleDiagnostics.RecreateLostComboBoxes(Application.OpenForms.Cast<Form>().ToList()))
                    Runtime.MessageCollector.AddMessage(MessageClass.WarningMsg, "[#209] " + result, true);
            }
            catch (Exception ex) when (ex is ObjectDisposedException or InvalidOperationException)
            {
                // The window is closing; there is nothing left to repair.
            }
        }

        private void LogDpiState(string when, int oldDpi, int newDpi)
        {
            try
            {
                Screen screen = Screen.FromControl(this);
                Runtime.MessageCollector.AddMessage(MessageClass.InformationMsg,
                    string.Create(CultureInfo.InvariantCulture,
                        $"[#198-diag] {when}: window DPI {oldDpi} -> {newDpi}, form DeviceDpi {DeviceDpi}, screen DPI {ReadScreenDpi():0.#}, " +
                        $"window {WindowState}, form {DeviceDpiFontFit.Describe(Font, DeviceDpi)}, " +
                        $"menu dpi {msMain.DeviceDpi} {DeviceDpiFontFit.Describe(msMain.Font, DeviceDpi)}, " +
                        $"dock dpi {pnlDock.DeviceDpi} {DeviceDpiFontFit.Describe(pnlDock.Font, DeviceDpi)}, " +
                        $"{DescribeChrome("tree", ChromeFont(AppWindows.TreeForm?.ConnectionTree))}, " +
                        $"{DescribeChrome("config", ChromeFont(FindPropertyGrid(AppWindows.ConfigForm)))}, " +
                        $"monitor {screen.DeviceName} {screen.Bounds.Width}x{screen.Bounds.Height}, " +
                        $"remote session {SystemInformation.TerminalServerSession}"),
                    true);
            }
            catch (Exception ex) when (ex is ObjectDisposedException or InvalidOperationException or ExternalException)
            {
                // Diagnostics must never take the window down with them.
            }
        }

        private string DescribeChrome(string name, (Font Font, int Dpi)? sample)
        {
            if (sample == null)
                return $"{name} -";

            return string.Create(CultureInfo.InvariantCulture,
                $"{name} dpi {sample.Value.Dpi} {DeviceDpiFontFit.Describe(sample.Value.Font, DeviceDpi)}");
        }

        private static (Font Font, int Dpi)? ChromeFont(Control? control)
        {
            if (control == null || control.IsDisposed)
                return null;

            return (control.Font, control.DeviceDpi);
        }

        private static PropertyGrid? FindPropertyGrid(Control? root)
        {
            if (root == null || root.IsDisposed)
                return null;

            if (root is PropertyGrid grid)
                return grid;

            foreach (Control child in root.Controls)
            {
                PropertyGrid? found = FindPropertyGrid(child);
                if (found != null)
                    return found;
            }

            return null;
        }

        private bool FitChromeFonts()
        {
            try
            {
                Font reference = pnlDock.Font;
                int dpi = Math.Max(1, DeviceDpi);
                bool changed = false;
                changed |= FitChromeControls(this, reference, dpi, skipDock: true);
                if (AppWindows.TreeForm is { IsDisposed: false } tree)
                {
                    changed |= DeviceDpiFontFit.FitControl(tree, reference, dpi);
                    changed |= DeviceDpiFontFit.FitControl(tree.ConnectionTree, reference, dpi);
                    changed |= FitChromeControls(tree, reference, dpi, skipDock: false);
                }

                if (AppWindows.ConfigForm is { IsDisposed: false } config)
                {
                    changed |= DeviceDpiFontFit.FitControl(config, reference, dpi);
                    changed |= FitChromeControls(config, reference, dpi, skipDock: false);
                }

                return changed;
            }
            catch (Exception ex) when (ex is ObjectDisposedException or InvalidOperationException or ExternalException)
            {
                return false;
            }
        }

        private static bool FitChromeControls(Control root, Font reference, int dpi, bool skipDock)
        {
            bool changed = false;
            foreach (Control child in root.Controls)
            {
                if (child.IsDisposed)
                    continue;
                if (skipDock && child is DockPanel)
                    continue;

                switch (child)
                {
                    case ToolStrip strip:
                        changed |= DeviceDpiFontFit.FitToolStrip(strip, reference, dpi);
                        break;
                    case PropertyGrid:
                    case ConnectionTree:
                        changed |= DeviceDpiFontFit.FitControl(child, reference, dpi);
                        break;
                }

                if (child is not ToolStrip)
                    changed |= FitChromeControls(child, reference, dpi, skipDock);
            }

            return changed;
        }

        private static float ReadScreenDpi()
        {
            using Graphics graphics = Graphics.FromHwnd(IntPtr.Zero);
            return graphics.DpiY;
        }

        private void PromptForUpdatesPreference()
        {
            if (!CommonRegistrySettings.AllowCheckForUpdates) return;
            if (!CommonRegistrySettings.AllowCheckForUpdatesAutomatical) return;

            if (Properties.OptionsUpdatesPage.Default.CheckForUpdatesAsked) return;

            // If the user has already explicitly disabled automatic updates via settings, don't ask again
            if (!Properties.OptionsUpdatesPage.Default.CheckForUpdatesOnStartup)
            {
                Properties.OptionsUpdatesPage.Default.CheckForUpdatesAsked = true;
                Properties.OptionsUpdatesPage.Default.Save();
                return;
            }

            string[] commandButtons =
            [
                Language.AskUpdatesCommandRecommended,
                Language.AskUpdatesCommandCustom,
                Language.AskUpdatesCommandAskLater
            ];

            CTaskDialog.ShowTaskDialogBox(this, GeneralAppInfo.ProductName, Language.AskUpdatesMainInstruction, string.Format(CultureInfo.CurrentCulture, Language.AskUpdatesContent, GeneralAppInfo.ProductName), "", "", "", "", string.Join(" | ", commandButtons), ETaskDialogButtons.None, ESysIcons.Question, ESysIcons.Question);

            if (CTaskDialog.CommandButtonResult == 0)
            {
                // Use Recommended Settings: enable automatic updates with the default frequency
                Properties.OptionsUpdatesPage.Default.CheckForUpdatesOnStartup = true;
                if (Properties.OptionsUpdatesPage.Default.CheckForUpdatesFrequencyDays < 1)
                    Properties.OptionsUpdatesPage.Default.CheckForUpdatesFrequencyDays = 14;
                Properties.OptionsUpdatesPage.Default.CheckForUpdatesAsked = true;
                Properties.OptionsUpdatesPage.Default.Save();
            }
            else if (CTaskDialog.CommandButtonResult == 1)
            {
                // Customize: let the user configure update settings manually, then open Options
                Properties.OptionsUpdatesPage.Default.CheckForUpdatesAsked = true;
                Properties.OptionsUpdatesPage.Default.Save();
                AppWindows.ShowOptions(Language.Updates);
            }
            // For "Ask Later" (button 2), CheckForUpdatesAsked remains false so the dialog will show again next startup
        }

        private async Task CheckForUpdates()
        {
            if (!CommonRegistrySettings.AllowCheckForUpdates) return;
            if (!CommonRegistrySettings.AllowCheckForUpdatesAutomatical) return;

            if (!Properties.OptionsUpdatesPage.Default.CheckForUpdatesOnStartup) return;
            if (Properties.OptionsUpdatesPage.Default.CheckForUpdatesFrequencyDays == 0) return;

            DateTime nextUpdateCheck = Convert.ToDateTime(Properties.OptionsUpdatesPage.Default.CheckForUpdatesLastCheck.Add(TimeSpan.FromDays(Convert.ToDouble(Properties.OptionsUpdatesPage.Default.CheckForUpdatesFrequencyDays))));

            if (!Properties.OptionsUpdatesPage.Default.UpdatePending && DateTime.UtcNow <= nextUpdateCheck) return;
            if (!IsHandleCreated)
                CreateHandle(); // Make sure the handle is created so that InvokeRequired returns the correct result

            await Startup.Instance.CheckForUpdate();
        }

        private void FrmMain_FormClosing(object sender, FormClosingEventArgs e)
        {
            // Closing the tabs pumps messages (an RDP close marshals to the UI thread, the confirm
            // dialog runs a modal loop), so a second WM_CLOSE can arrive while this handler is still
            // running. That nested close used to run the whole shutdown and dispose the form; the
            // outer one then resumed on a disposed form and threw on Handle. The close already in
            // progress finishes the job, so the nested one stands down.
            if (_mainWindowClosingInProgress)
            {
                ClosePathDiagnostics.Log($"main window FormClosing: reason {e.CloseReason} arrived while a close is in progress; left to that close");
                e.Cancel = true;
                return;
            }

            _mainWindowClosingInProgress = true;
            try
            {
                CloseMainWindow(e);
            }
            finally
            {
                _mainWindowClosingInProgress = false;
            }
        }

        private void CloseMainWindow(FormClosingEventArgs e)
        {
            bool cancelOnEntry = e.Cancel;
            if (Properties.OptionsAppearancePage.Default.CloseToTray)
            {
                Runtime.NotificationAreaIcon ??= new NotificationAreaIcon();

                if (WindowState == FormWindowState.Normal || WindowState == FormWindowState.Maximized)
                {
                    Hide();
                    WindowState = FormWindowState.Minimized;
                    e.Cancel = true;
                    return;
                }
            }

            if (!(Runtime.WindowList == null || Runtime.WindowList.Count == 0))
            {
                int openConnections = GetOpenConnectionsCount();
                if (openConnections > 0 &&
                    (Settings.ConfirmCloseConnection == (int)ConfirmCloseEnum.All |
                     (Settings.ConfirmCloseConnection == (int)ConfirmCloseEnum.Multiple &
                      openConnections > 1) || Settings.ConfirmCloseConnection == (int)ConfirmCloseEnum.Exit))
                {
                    DialogResult result = CTaskDialog.MessageBox(this, Application.ProductName ?? string.Empty, Language.ConfirmExitMainInstruction, "", "", "", Language.CheckboxDoNotShowThisMessageAgain, ETaskDialogButtons.YesNo, ESysIcons.Question, ESysIcons.Question);
                    if (CTaskDialog.VerificationChecked)
                    {
                        Settings.ConfirmCloseConnection = (int)ConfirmCloseEnum.Never;
                    }

                    if (result == DialogResult.No)
                    {
                        e.Cancel = true;
                        return;
                    }
                }
            }

            ClosePathDiagnostics.Log($"main window FormClosing: reason {e.CloseReason}, cancel on entry {cancelOnEntry}, windows {Runtime.WindowList?.Count}, open connections {GetOpenConnectionsCount()}");
            QuickConnectHistorySaver.CaptureOpenQuickConnectSessionsForShutdown(_quickConnectToolStrip.QuickConnectComboBox);

            // Save dock panel layout while ConnectionWindows are still docked.
            // Must happen before window.Close() which removes them from pnlDock.
            SettingsSaver.SaveDockPanelLayout();

            IsClosing = true;

            if (Runtime.WindowList != null)
            {
                BaseWindow[] windowsToClose = Runtime.WindowList.Cast<BaseWindow>().ToArray();
                foreach (BaseWindow window in windowsToClose)
                {
                    if (window == null || window.IsDisposed)
                        continue;

                    long windowStart = ClosePathDiagnostics.Now();
                    window.Close();
                    ClosePathDiagnostics.Log($"main window FormClosing: {window.GetType().Name} '{window.Text}' Close() returned after {ClosePathDiagnostics.Since(windowStart)} ms, disposed {window.IsDisposed}");
                }

                ClosePathDiagnostics.Log($"main window FormClosing: windows closed, open connections {GetOpenConnectionsCount()}");

                // If a child window/panel close is cancelled (for example user clicks "No"),
                // keep main app visible and abort this close request.
                if (GetOpenConnectionsCount() > 0)
                {
                    IsClosing = false;
                    e.Cancel = true;
                    return;
                }
            }
            _autoLockTimer.Stop();
            _runtimeDiagnosticsPulseTimer.Stop();

            NativeMethods.UnregisterHotKey(Handle, HOTKEY_ID_ACTIVATE);

            Hide();

            NativeMethods.RemoveClipboardFormatListener(Handle);
            ClosePathDiagnostics.Time("main window FormClosing: Shutdown.Cleanup", () =>
                Shutdown.Cleanup(_quickConnectToolStrip, _externalToolsToolStrip, _multiSshToolStrip, msMain, this));

            // #213: WinForms raises WM_CLOSE with Cancel already true when validating the remembered
            // focused control fails (Form.WmClose: Cancel = !Validate(true)). The application has
            // saved, hidden itself and torn down by now; honouring that veto only leaves an invisible
            // process that keeps the single-instance mutex.
            if (e.Cancel)
            {
                ClosePathDiagnostics.Log("main window FormClosing: overriding a close cancelled by control validation");
                e.Cancel = false;
            }

            ClosePathDiagnostics.Log("main window FormClosing: done; the message loop should now end");

            // A logoff or restart ends the process after the session-end messages, so the
            // process_stop written after Application.Run never appears (2026-11-04 real-use log).
            if (e.CloseReason == CloseReason.WindowsShutDown)
                RuntimeDiagnostics.Shutdown("session_end");
            Debug.Print("[END] - " + Convert.ToString(DateTime.Now, CultureInfo.InvariantCulture));
        }

        private void OnDisplaySettingsChanged(object sender, EventArgs e)
        {
            // Notify all active connections that display settings changed (monitor connect/disconnect)
            // so they can re-evaluate their resolution (fixes #2142)
            if (pnlDock.Contents.Count == 0) return;

            foreach (IDockContent dc in pnlDock.Contents)
            {
                if (dc is not ConnectionWindow cw) continue;
                if (cw.Controls.Count < 1) continue;
                if (cw.Controls[0] is not DockPanel dp) continue;

                foreach (IDockContent tab in dp.Contents)
                {
                    if (tab is not UI.Tabs.ConnectionTab ct) continue;
                    InterfaceControl? ifc = InterfaceControl.FindInterfaceControl(ct);
                    ifc?.Protocol?.OnDisplaySettingsChanged();
                }
            }
        }

        private void OnPowerModeChanged(object sender, PowerModeChangedEventArgs e)
        {
            if (e.Mode != PowerModes.Resume) return;
            if (pnlDock.Contents.Count == 0) return;

            foreach (IDockContent dc in pnlDock.Contents)
            {
                if (dc is not ConnectionWindow cw) continue;
                if (cw.Controls.Count < 1) continue;
                if (cw.Controls[0] is not DockPanel dp) continue;

                foreach (IDockContent tab in dp.Contents)
                {
                    if (tab is not UI.Tabs.ConnectionTab ct) continue;
                    InterfaceControl? ifc = InterfaceControl.FindInterfaceControl(ct);
                    ifc?.Protocol?.OnPowerModeChanged(e.Mode);
                }
            }
        }

        private int GetOpenConnectionsCount()
        {
            int openConnections = 0;
            if (pnlDock.Contents.Count == 0)
                return openConnections;

            foreach (IDockContent dc in pnlDock.Contents)
            {
                if (dc is not ConnectionWindow cw) continue;
                if (cw.Controls.Count < 1) continue;
                if (cw.Controls[0] is not DockPanel dp) continue;
                // Count only tabs that hold a live protocol. Tabs kept open after a
                // disconnect (KeepTabsOpenAfterDisconnect) carry Tag = ConnectionInfo and
                // must NOT count as open connections — otherwise closing an SSH session with
                // Ctrl-D and reconnecting leaves a closed-state tab that makes the X button
                // silently cancel application shutdown (#110). This also stops the exit
                // confirmation prompting for already-disconnected tabs.
                foreach (IDockContent tabContent in dp.Contents)
                {
                    if (tabContent is ConnectionTab tab &&
                        tab.Tag is InterfaceControl ic &&
                        ic.Protocol != null && !ic.IsDisposed)
                        openConnections++;
                }
            }

            return openConnections;
        }

        #endregion

        #region Timer

        private void TmrAutoSave_Tick(object sender, EventArgs e)
        {
            // Only save when something actually changed. The unconditional periodic save rewrote
            // the connections file (and stamped a fresh .backup) every interval even when idle.
            if (!Runtime.ConnectionsService.HasUnsavedChanges)
                return;

            Runtime.MessageCollector.AddMessage(MessageClass.InformationMsg,
                $"AutoSave: saving (changed by {Runtime.ConnectionsService.LastChangeReason ?? "unknown"})", true);
            Runtime.ConnectionsService.SaveConnectionsAsync();
        }

        private void AutoLockTimer_Tick(object sender, EventArgs e)
        {
            if (_isAutoLocked || IsClosing)
                return;

            // Idle time is one cheap P/Invoke; the root-node lookup is only needed once the
            // threshold is reached, and its negative answer cannot change while the user stays
            // idle (a reload resets it), so it is not repeated every second (#210).
            int idleMilliseconds = NativeMethods.GetIdleMilliseconds();
            if (idleMilliseconds < AutoLockIdleThresholdMs)
            {
                _autoLockKnownDisabledWhileIdle = false;
                return;
            }

            if (_autoLockKnownDisabledWhileIdle)
                return;

            if (!AutoLockEnabled())
            {
                _autoLockKnownDisabledWhileIdle = true;
                return;
            }

            EngageAutoLock("idle-timeout");
        }

        private static bool AutoLockEnabled()
        {
            RootNodeInfo? rootNodeInfo = GetConnectionRootNodeInfo();
            return rootNodeInfo is { Password: true, AutoLockOnMinimize: true };
        }

        private static RootNodeInfo? GetConnectionRootNodeInfo()
        {
            return Runtime.ConnectionsService.ConnectionTreeModel?.GetRootConnectionNode();
        }

        private void EngageAutoLock(string reason)
        {
            if (_isAutoLocked || !AutoLockEnabled())
                return;

            _isAutoLocked = true;
            Runtime.MessageCollector.AddMessage(MessageClass.WarningMsg, $"Autolock engaged ({reason}).");

            if (WindowState != FormWindowState.Minimized)
            {
                PreviousWindowState = WindowState;
                WindowState = FormWindowState.Minimized;
            }

            if (!Properties.OptionsAppearancePage.Default.MinimizeToTray)
                return;

            Runtime.NotificationAreaIcon ??= new NotificationAreaIcon();
            Hide();
            ShowInTaskbar = false;
        }

        internal bool TryUnlockIfNeeded()
        {
            if (!_isAutoLocked || IsClosing)
                return true;

            RootNodeInfo? rootNodeInfo = GetConnectionRootNodeInfo();
            if (rootNodeInfo?.Password != true)
            {
                _isAutoLocked = false;
                return true;
            }

            if (_unlockPromptInProgress)
                return false;

            _unlockPromptInProgress = true;
            try
            {
                string passwordName = Properties.OptionsDBsPage.Default.UseSQLServer
                    ? Language.SQLServer.TrimEnd(':')
                    : Path.GetFileName(ConnectionsService.GetStartupConnectionFileName());

                Optional<System.Security.SecureString> password = MiscTools.PasswordDialog(passwordName, false);
                if (!password.Any() || password.First().Length == 0)
                    return false;

                bool matches = rootNodeInfo.IsPasswordMatch(password.First());
                if (matches)
                {
                    _isAutoLocked = false;
                    return true;
                }

                Runtime.MessageCollector.AddMessage(MessageClass.WarningMsg,
                    "Autolock unlock request rejected: provided password did not match.");
                return false;
            }
            finally
            {
                _unlockPromptInProgress = false;
            }
        }

        #endregion

        #region Window Overrides and DockPanel Stuff

        private void FrmMain_ResizeBegin(object sender, EventArgs e)
        {
            _inSizeMove = true;
        }

        private void FrmMain_Resize(object sender, EventArgs e)
        {
            UpdateMinimizedPowerState();

            if (WindowState == FormWindowState.Minimized)
            {
                EngageAutoLock("minimized");

                if (!Properties.OptionsAppearancePage.Default.MinimizeToTray) return;
                Runtime.NotificationAreaIcon ??= new NotificationAreaIcon();

                Hide();
            }
            else
            {
                if (!TryUnlockIfNeeded())
                {
                    WindowState = FormWindowState.Minimized;

                    if (Properties.OptionsAppearancePage.Default.MinimizeToTray)
                    {
                        Runtime.NotificationAreaIcon ??= new NotificationAreaIcon();
                        Hide();
                        ShowInTaskbar = false;
                    }

                    return;
                }

                PreviousWindowState = WindowState;
            }
        }

        /// <summary>
        /// Publishes the minimized state to <see cref="PowerAwareness"/> and pauses the 1 s UI pulse
        /// while minimized; <see cref="RuntimeDiagnostics"/> pauses its watchdog on the same change (#210).
        /// </summary>
        private void UpdateMinimizedPowerState()
        {
            bool minimized = WindowState == FormWindowState.Minimized;
            PowerAwareness.IsMinimized = minimized;

            // Do not restart the pulse timer while the form is shutting down.
            if (!_runtimeDiagnosticsPulseStarted || IsClosing)
                return;

            if (minimized)
            {
                _runtimeDiagnosticsPulseTimer.Stop();
            }
            else if (!_runtimeDiagnosticsPulseTimer.Enabled)
            {
                RuntimeDiagnostics.PulseUi();
                _runtimeDiagnosticsPulseTimer.Start();
            }
        }

        private void FrmMain_ResizeEnd(object sender, EventArgs e)
        {
            _inSizeMove = false;
            // This handles activations from clicks that started a size/move operation
            ActivateConnection();
        }

        public bool PreFilterMessage(ref System.Windows.Forms.Message m)
        {
            if (m.Msg == NativeMethods.WM_MOUSEWHEEL)
            {
                IntPtr hWnd = NativeMethods.WindowFromPoint(MousePosition);
                InterfaceControl? ic = FindInterfaceControl(hWnd);

                if (ic?.Protocol is PuttyBase pb && pb.PuttyHandle != IntPtr.Zero)
                {
                    NativeMethods.SendMessage(pb.PuttyHandle, m.Msg, m.WParam, m.LParam);
                    return true;
                }

                // For RDP, VNC, and other protocols: redirect scroll to the window under the
                // mouse cursor rather than letting Windows route it to the focused window
                // (which may be the config panel). Fix for #633.
                if (ic != null && hWnd != IntPtr.Zero)
                {
                    NativeMethods.SendMessage(hWnd, m.Msg, m.WParam, m.LParam);
                    return true;
                }
            }

            if (m.Msg == NativeMethods.WM_LBUTTONDOWN)
                RedirectClickToInputControl();

            return false;
        }

        // While an embedded protocol host (e.g. the RDP ActiveX) owns Win32 keyboard
        // focus, clicking a WinForms text box / combo in the toolbar or connections pane
        // does not move keyboard focus off the ActiveX, so keystrokes are swallowed by the
        // remote session (#118). WM_ACTIVATE/WA_CLICKACTIVE only fires on cross-window
        // activation — not for clicks inside the already-active main window — so it cannot
        // fix this case. Pull keyboard focus onto the clicked input control here. The
        // message is never consumed: the click still reaches the control normally.
        private void RedirectClickToInputControl()
        {
            try
            {
                InterfaceControl? focusedIc = FindInterfaceControl(NativeMethods.GetFocus());
                Control? clicked = FromChildHandle(NativeMethods.WindowFromPoint(MousePosition))
                                   ?? GetChildAtPoint(MousePosition);

                // Only intervene while a connection host actually owns focus.
                if (focusedIc == null)
                    return;

                if (clicked is not (TextBoxBase or ComboBox) || !clicked.IsHandleCreated || !clicked.CanFocus)
                    return;

                // Decide by Win32 focus, not Control.Focused: after the RDP ActiveX receives
                // Win32 focus the WinForms managed focus chain still reports the previously
                // clicked TextBox/ComboBox as Focused, so the old "!clicked.Focused" guard
                // short-circuited on the second RDP focus cycle and keystrokes kept going to
                // the remote session (#118). Force keyboard focus onto the clicked control;
                // Control.Focus() can no-op when WinForms believes it is already focused, so
                // fall back to a direct Win32 SetFocus.
                if (HasWin32Focus(clicked))
                    return;

                clicked.Focus();
                if (!HasWin32Focus(clicked))
                    NativeMethods.SetFocus(clicked.Handle);
            }
            catch (Exception ex)
            {
                Runtime.MessageCollector.AddExceptionStackTrace("RedirectClickToInputControl failed", ex);
            }
        }

        // True when the live Win32 keyboard-focus window is the control's own handle or a
        // child of it (e.g. a ComboBox's inner edit box), as opposed to WinForms' managed
        // Control.Focused which can stay latched on a control after an unmanaged HWND (the
        // RDP ActiveX) has taken Win32 focus.
        private static bool HasWin32Focus(Control control)
        {
            if (!control.IsHandleCreated)
                return false;

            IntPtr focused = NativeMethods.GetFocus();
            return focused == control.Handle || NativeMethods.IsChild(control.Handle, focused);
        }

        private InterfaceControl? FindInterfaceControl(IntPtr hWnd)
        {
            if (hWnd == IntPtr.Zero) return null;

            IntPtr current = hWnd;
            while (current != IntPtr.Zero && current != Handle)
            {
                Control? c = Control.FromHandle(current);
                if (c != null)
                {
                    // We found a managed control. Walk up the managed hierarchy.
                    while (c != null)
                    {
                        if (c is InterfaceControl ic) return ic;
                        c = c.Parent;
                    }
                    return null; // Hit top of managed hierarchy without finding InterfaceControl
                }

                // Still in unmanaged land (or external process window), go up one level
                current = NativeMethods.GetParent(current);
            }
            return null;
        }

        protected override void WndProc(ref System.Windows.Forms.Message m)
        {
            if (DevLog.IsEnabled && (m.Msg == 0x0006 || m.Msg == 0x0021))
            {
                var ctrl = FromChildHandle(NativeMethods.WindowFromPoint(MousePosition));
                DevLog.Write($"Msg=0x{m.Msg:X4} wParam=0x{m.WParam:X} ctrl={ctrl?.GetType().Name}({ctrl?.Name})");
            }

            // Listen for and handle operating system messages
            try
            {
                // ReSharper disable once SwitchStatementMissingSomeCases
                switch (m.Msg)
                {
                    case NativeMethods.WM_COPYDATA:
                        if (m.GetLParam(typeof(NativeMethods.COPYDATASTRUCT)) is NativeMethods.COPYDATASTRUCT cds)
                        {
                            if ((int)cds.dwData == 1)
                            {
                                string? message = Marshal.PtrToStringUni(cds.lpData);
                                HandleStartupArgs(message);
                            }
                            else if ((int)cds.dwData == 2)
                            {
                                // Activate signal from a second instance: bring this window to front.
                                // The running instance setting its own foreground is more reliable than
                                // SetForegroundWindow called from another process (#398).
                                if (WindowState == FormWindowState.Minimized)
                                    WindowState = PreviousWindowState == FormWindowState.Minimized
                                        ? FormWindowState.Normal
                                        : PreviousWindowState;
                                Activate();
                                BringToFront();
                                NativeMethods.SetForegroundWindow(Handle);
                            }
                        }
                        break;
                    case NativeMethods.WM_MOUSEACTIVATE:
                        _inMouseActivate = true;
                        _suppressConnectionFocusRestoreForNonClientClose =
                            NativeMethods.LOWORD(m.LParam) == HT_CLOSE;
                        break;
                    case NativeMethods.WM_ACTIVATEAPP:
                        bool appActivated = m.WParam != IntPtr.Zero;
                        bool appReactivated = appActivated && !_isApplicationActivated;
                        _isApplicationActivated = appActivated;

                        if (!appActivated)
                        {
                            _pendingActivateConnectionOnAppReactivation = false;
                        }
                        else if (appReactivated)
                        {
                            if (_suppressConnectionFocusRestoreForNonClientClose)
                            {
                                _pendingActivateConnectionOnAppReactivation = false;
                                _suppressConnectionFocusRestoreForNonClientClose = false;
                            }
                            else
                            {
                                _pendingActivateConnectionOnAppReactivation = true;
                                Control? candidateTabToFocus = FromChildHandle(NativeMethods.WindowFromPoint(MousePosition))
                                                       ?? GetChildAtPoint(MousePosition);
                                if (candidateTabToFocus is InterfaceControl)
                                {
                                    candidateTabToFocus.Parent?.Focus();
                                }

                                // When returning via Alt+Tab, ensure the active connection regains keyboard focus.
                                if (!Properties.OptionsStartupExitPage.Default.DisableRefocus &&
                                    WindowState != FormWindowState.Minimized)
                                {
                                    QueueActivateConnection();
                                }
                            }
                        }

                        _inMouseActivate = false;
                        break;
                    case NativeMethods.WM_ACTIVATE:
                        // Only handle this msg if it was triggered by a click
                        if (NativeMethods.LOWORD(m.WParam) == NativeMethods.WA_CLICKACTIVE)
                        {
                            if (_suppressConnectionFocusRestoreForNonClientClose)
                            {
                                _pendingActivateConnectionOnAppReactivation = false;
                                _suppressConnectionFocusRestoreForNonClientClose = false;
                                break;
                            }

                            // If the click is on the non-client area (title bar, close button),
                            // do not proceed to activate a connection, which could steal focus back
                            // and prevent the non-client action (like closing) from completing.
                            if (IsCursorOverMainWindowNonClientArea())
                            {
                                _pendingActivateConnectionOnAppReactivation = false;
                                break;
                            }

                            Control? controlThatWasClicked = FromChildHandle(NativeMethods.WindowFromPoint(MousePosition))
                                                     ?? GetChildAtPoint(MousePosition);
                            if (controlThatWasClicked != null)
                            {
                                bool focusedNonConnection = false;
                                if (controlThatWasClicked is TreeView ||
                                    controlThatWasClicked is ComboBox ||
                                    controlThatWasClicked is MrngTextBox ||
                                    controlThatWasClicked is FrmMain)
                                {
                                    controlThatWasClicked.Focus();
                                    if (controlThatWasClicked is MrngSearchBox &&
                                        !HasWin32Focus(controlThatWasClicked))
                                        NativeMethods.SetFocus(controlThatWasClicked.Handle);
                                    focusedNonConnection = true;
                                }
                                else if (IsInsidePropertyGrid(controlThatWasClicked))
                                {
                                    // Don't SimulateClick or Focus() — PropertyGridView starts cell
                                    // edit mode on the real WM_LBUTTONDOWN/UP sequence and transfers
                                    // keyboard focus to its in-place editor. A synthetic click or a
                                    // Focus() on PropertyGridView itself steals focus back from the
                                    // editor and prevents the user from typing into the cell.
                                    focusedNonConnection = true;
                                }
                                else if (controlThatWasClicked.CanSelect ||
                                         controlThatWasClicked is MenuStrip ||
                                         controlThatWasClicked is ToolStrip)
                                {
                                    // Simulate a mouse event since one wasn't generated by Windows.
                                    // ConnectionTree (TreeListView : ListView) needs this so the
                                    // click reaches the listview — otherwise +/- glyph expand and
                                    // cell-edit clicks are lost while an RDP connection is open.
                                    // ObjectListView blank-selection from RDP focus battle is still
                                    // corrected by _pendingClickTarget in ConnectionTree.WndProc (#68).
                                    SimulateClick(controlThatWasClicked);
                                    controlThatWasClicked.Focus();
                                    focusedNonConnection = true;
                                }
                                else if (controlThatWasClicked is AutoHideStripBase)
                                {
                                    // only focus the autohide toolstrip
                                    controlThatWasClicked.Focus();
                                    focusedNonConnection = true;
                                }
                                else if (controlThatWasClicked.GetType().Namespace?.Contains("WinFormsUI", StringComparison.Ordinal) == true)
                                {
                                    // DockPanel infrastructure controls (splitters, pane dividers) handle their
                                    // own mouse drag. Calling ActivateConnection() here would refocus the
                                    // embedded connection (e.g. PuTTY via SetForegroundWindow) and break the
                                    // panel resize drag operation. (#2179)
                                    focusedNonConnection = true;
                                }
                                else
                                {
                                    // This handles activations from clicks that did not start a size/move operation
                                    ActivateConnection();
                                }

                                // Cancel the pending reactivation restore when the click already focused a
                                // non-connection control. Otherwise the next WM_WINDOWPOSCHANGED would
                                // re-run ActivateConnection() and yank focus back to the protocol — making
                                // the tree / PropertyGrid unusable while a connection is open.
                                if (focusedNonConnection)
                                    _pendingActivateConnectionOnAppReactivation = false;
                            }
                        }
                        break;
                    case NativeMethods.WM_WINDOWPOSCHANGED:
                        if (!_isApplicationActivated || !_pendingActivateConnectionOnAppReactivation)
                            break;

                        if (WindowState == FormWindowState.Minimized)
                            break;

                        // Ignore this message if the window wasn't activated
                        var windowPos = Marshal.PtrToStructure<NativeMethods.WINDOWPOS>(m.LParam);
                        if ((windowPos.flags & NativeMethods.SWP_NOACTIVATE) == 0)
                            TryRestorePendingConnectionFocus();
                        break;
                    case NativeMethods.WM_SYSCOMMAND:
                        if (m.WParam == new IntPtr(0))
                            ShowHideMenu();
                        Screen? screen = _advancedWindowMenu.GetScreenById(m.WParam.ToInt32());
                        if (screen != null)
                        {
                            Screens.SendFormToScreen(screen);
                            Console.WriteLine(screen.ToString());
                        }
                        // Block restore/maximize while session is locked (#1666):
                        // Prompt for password BEFORE base.WndProc makes the window visible.
                        if (_isAutoLocked)
                        {
                            int syscmd = m.WParam.ToInt32() & 0xFFF0;
                            if (syscmd == NativeMethods.SC_RESTORE || syscmd == NativeMethods.SC_MAXIMIZE)
                            {
                                if (!TryUnlockIfNeeded())
                                    return; // suppress the restore/maximize — window stays minimized
                            }
                        }
                        break;
                    case NativeMethods.WM_DPICHANGED:
                        {
                            // Fix #1174: Do not manually set Bounds if maximized, as this can cause
                            // the window to enter an invalid state or render incorrectly.
                            // The OS and WinForms (PerMonitorV2) handle maximized scaling.
                            int dpiX = unchecked((int)(long)m.WParam) & 0xFFFF;
                            int dpiY = (unchecked((int)(long)m.WParam) >> 16) & 0xFFFF;
                            Rect32 suggested = Marshal.PtrToStructure<Rect32>(m.LParam);
                            bool applyBounds = WindowState != FormWindowState.Maximized;
                            try
                            {
                                Runtime.MessageCollector.AddMessage(MessageClass.InformationMsg,
                                    string.Create(CultureInfo.InvariantCulture,
                                        $"[#198-diag] dpi message: suggested DPI {dpiX}x{dpiY}, window {WindowState}, " +
                                        $"bounds {Bounds.X},{Bounds.Y} {Bounds.Width}x{Bounds.Height}, " +
                                        $"suggested {suggested.left},{suggested.top} {suggested.right - suggested.left}x{suggested.bottom - suggested.top}, " +
                                        $"apply bounds {applyBounds}"),
                                    true);
                            }
                            catch (Exception ex) when (ex is ObjectDisposedException or InvalidOperationException or ExternalException)
                            {
                                // Diagnostics must never take the window down with them.
                            }

                            if (applyBounds)
                                Bounds = new Rectangle(suggested.left, suggested.top, suggested.right - suggested.left, suggested.bottom - suggested.top);

                            // Force layout refresh for DockPanel to fix missing tabs/config
                            pnlDock.PerformLayout();
                            pnlDock.Refresh();
                        }
                        break;
                    case NativeMethods.WM_HOTKEY:
                        if (m.WParam.ToInt32() == HOTKEY_ID_ACTIVATE)
                        {
                            if (WindowState == FormWindowState.Minimized)
                            {
                                Show();
                                ShowInTaskbar = true;
                                WindowState = PreviousWindowState == FormWindowState.Maximized
                                    ? FormWindowState.Maximized
                                    : FormWindowState.Normal;
                            }

                            Activate();
                            BringToFront();
                            NativeMethods.SetForegroundWindow(Handle);
                        }
                        break;
                    case NativeMethods.WM_CLIPBOARDUPDATE:
                        _clipboardChangedEvent?.Invoke();
                        break;
                }
            }
            catch (Exception ex)
            {
                Runtime.MessageCollector.AddExceptionStackTrace("frmMain WndProc failed", ex);
            }

            base.WndProc(ref m);
        }

        protected override bool ProcessCmdKey(ref System.Windows.Forms.Message msg, Keys keyData)
        {
            if (keyData == (Keys.Alt | Keys.Menu))
            {
                if (!msMain.Visible)
                {
                    msMain.Visible = true;
                }
            }
            else if (keyData == (Keys.Shift | Keys.F11))
            {
                // Ensure PresentationMode is initialized (it might be null if called too early, though unlikely for this shortcut)
                if (PresentationMode != null)
                {
                    PresentationMode.Active = !PresentationMode.Active;

                    // This branch returns before base.ProcessCmdKey runs, so the menu item's own
                    // ShortcutKeys registration for the same combination never fires and its Click
                    // handler -- the only other place that keeps the checkmark in sync -- never
                    // runs either. Without this, the View menu still shows "Presentation Mode"
                    // unchecked (or checked) after the keyboard shortcut flips the real state,
                    // which is what a user sees if they toggle with Shift+F11 and then open View.
                    viewMenu._mMenViewPresentationMode.Checked = PresentationMode.Active;
                    return true;
                }
            }
            else if (keyData == (Keys.Control | Keys.F))
            {
                if (pnlDock.ActiveDocument is ConnectionWindow connectionWindow)
                {
                    connectionWindow.FindInSession();
                    return true;
                }
            }

            return base.ProcessCmdKey(ref msg, keyData);
        }

        private void HandleStartupArgs(string? argsMessage)
        {
            if (string.IsNullOrEmpty(argsMessage))
                return;

            string[] args = argsMessage.Split('\n');

            CommandLineParser commandLineParser = new(args);
            commandLineParser.ApplySwitches(applyLogPathToActiveLogger: true);

            StartupArgumentsInterpreter.ResetConnectionArgs();
            StartupArgumentsInterpreter interpreter = new(Runtime.MessageCollector);
            interpreter.ParseArguments(args);

            RootNodeInfo? root = GetConnectionRootNodeInfo();

            if (root == null)
                return;

            if (!string.IsNullOrEmpty(StartupArgumentsInterpreter.ConnectTo))
            {
                new CommandLineConnectionOpener(Runtime.ConnectionInitiator, StartupArgumentsInterpreter.ConnectTo, "--connect").Execute(root);
            }

            if (!string.IsNullOrEmpty(StartupArgumentsInterpreter.StartupConnectTo))
            {
                new CommandLineConnectionOpener(Runtime.ConnectionInitiator, StartupArgumentsInterpreter.StartupConnectTo, "--startup").Execute(root);
            }

            if (!string.IsNullOrEmpty(StartupArgumentsInterpreter.QuickConnectTo))
            {
                string protocol = StartupArgumentsInterpreter.QuickConnectProtocol
                    ?? Properties.Settings.Default.QuickConnectProtocol;
                ConnectionInfo? connectionInfo = ConnectionsService.CreateQuickConnect(
                    StartupArgumentsInterpreter.QuickConnectTo, Converter.StringToProtocol(protocol));
                if (connectionInfo != null)
                    Runtime.ConnectionInitiator.OpenConnection(connectionInfo, ConnectionInfo.Force.DoNotJump);
            }

            // Bring window to front
            if (WindowState == FormWindowState.Minimized)
            {
                WindowState = PreviousWindowState == FormWindowState.Minimized ? FormWindowState.Normal : PreviousWindowState;
            }
            Activate();
        }

        private static void SimulateClick(Control control)
        {
            Point clientMousePosition = control.PointToClient(MousePosition);
            int temp_wLow = clientMousePosition.X;
            int temp_wHigh = clientMousePosition.Y;
            NativeMethods.SendMessage(control.Handle, NativeMethods.WM_LBUTTONDOWN, (IntPtr)NativeMethods.MK_LBUTTON,
                                      (IntPtr)NativeMethods.MAKELPARAM(ref temp_wLow, ref temp_wHigh));
            clientMousePosition.X = temp_wLow;
            clientMousePosition.Y = temp_wHigh;
        }

        private void QueueActivateConnection()
        {
            if (IsDisposed || Disposing || !IsHandleCreated)
                return;

            try
            {
                BeginInvoke((MethodInvoker)TryRestorePendingConnectionFocus);
            }
            catch (ObjectDisposedException)
            {
                _ = 0; // Intentionally empty — control may be disposed
            }
            catch (InvalidOperationException)
            {
                _ = 0; // Intentionally empty — control may be disposed
            }
        }

        // Guarded reactivation restore. Called both from the BeginInvoke posted by
        // QueueActivateConnection (Alt+Tab path) and from WM_WINDOWPOSCHANGED. Only
        // refocuses the active connection if the pending flag is still set — so that
        // a click on a non-connection control (WA_CLICKACTIVE branch) can cancel the
        // restore by clearing the flag and keep the user's chosen focus.
        private void TryRestorePendingConnectionFocus()
        {
            if (!_pendingActivateConnectionOnAppReactivation) return;
            if (!_isApplicationActivated) return;
            if (WindowState == FormWindowState.Minimized) return;
            if (_inMouseActivate || _inSizeMove) return;

            if (_suppressConnectionFocusRestoreForNonClientClose)
            {
                _pendingActivateConnectionOnAppReactivation = false;
                _suppressConnectionFocusRestoreForNonClientClose = false;
                return;
            }

            if (IsCursorOverMainWindowNonClientArea())
            {
                _pendingActivateConnectionOnAppReactivation = false;
                return;
            }

            // Don't restore protocol focus while the user is interacting with the
            // PropertyGrid / ConfigWindow — editing a cell needs keyboard focus to
            // stay on the in-place editor. Clear the flag so later WM_WINDOWPOSCHANGED
            // messages don't retry the restore behind the user's back.
            if (IsCursorOverConfigWindow())
            {
                _pendingActivateConnectionOnAppReactivation = false;
                return;
            }

            _pendingActivateConnectionOnAppReactivation = false;
            ActivateConnection();
        }

        private static bool IsInsidePropertyGrid(Control? c)
        {
            for (Control? cur = c; cur != null; cur = cur.Parent)
                if (cur is PropertyGrid) return true;
            return false;
        }

        internal static bool IsCursorOverConfigWindow()
        {
            try
            {
                Control? ctrl = FromChildHandle(NativeMethods.WindowFromPoint(MousePosition));
                for (Control? c = ctrl; c != null; c = c.Parent)
                    if (c is ConfigWindow) return true;
            }
            catch (Exception ex)
            {
                _ = ex; // ignore — best-effort guard
            }
            return false;
        }

        internal bool IsCursorOverMainWindowNonClientArea()
        {
            try
            {
                if (NativeMethods.WindowFromPoint(MousePosition) != Handle)
                    return false;

                return !ClientRectangle.Contains(PointToClient(MousePosition));
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static ConnectionTab? GetActiveConnectionTab(ConnectionWindow connectionWindow)
        {
            if (connectionWindow == null)
                return null;

            if (connectionWindow.ActiveControl is DockPane activePane &&
                activePane.ActiveContent is ConnectionTab activePaneTab)
            {
                return activePaneTab;
            }

            foreach (Control control in connectionWindow.Controls)
            {
                if (control is not DockPanel dockPanel)
                    continue;

                if (dockPanel.ActiveContent is ConnectionTab activeDockTab)
                    return activeDockTab;

                foreach (IDockContent document in dockPanel.DocumentsToArray())
                {
                    if (document is ConnectionTab activatedDocument &&
                        activatedDocument.DockHandler.IsActivated)
                    {
                        return activatedDocument;
                    }
                }
            }

            return null;
        }

        private static ConnectionInfo? GetConnectionInfoForTab(ConnectionTab? connectionTab)
        {
            if (connectionTab == null)
                return null;

            if (connectionTab.Tag is InterfaceControl interfaceControl)
                return interfaceControl.Info;

            if (connectionTab.Tag is ConnectionInfo connectionInfo)
                return connectionInfo;

            return connectionTab.TrackedConnectionInfo;
        }

        private void UpdateSelectedConnectionFromActiveDocument()
        {
            if (pnlDock.ActiveDocument is not ConnectionWindow connectionWindow)
                return;

            ConnectionTab? activeConnectionTab = GetActiveConnectionTab(connectionWindow);
            ConnectionInfo? activeConnectionInfo = GetConnectionInfoForTab(activeConnectionTab);
            if (activeConnectionInfo != null)
                SelectedConnection = activeConnectionInfo;
        }

        private void ActivateConnection()
        {
            // Never steal focus from the PropertyGrid while the user is editing
            // a connection property. Multiple paths call ActivateConnection()
            // (reactivation, size/move end, tab changes) — guard all of them.
            if (IsCursorOverConfigWindow()) return;

            ConnectionWindow? cw = pnlDock.ActiveDocument as ConnectionWindow;
            if (cw == null) return;
            ConnectionTab? tab = GetActiveConnectionTab(cw);
            if (tab == null) return;
            InterfaceControl? ifc = InterfaceControl.FindInterfaceControl(tab);
            if (ifc == null) return;

            DevLog.Write($"protocol={ifc.Protocol?.GetType().Name} connection={ifc.Info?.Name}");

            if (ifc.Protocol is PuttyBase puttyProtocol)
                puttyProtocol.RequestPostOpenLayoutResizePass();

            ifc.Protocol?.Focus();
            Form? conFormWindow = ifc.FindForm();
            (conFormWindow as ConnectionTab)?.RefreshInterfaceController();
        }

        private void PnlDock_ActiveDocumentChanged(object sender, EventArgs e)
        {
            UpdateSelectedConnectionFromActiveDocument();
            // Do NOT call ActivateConnection() here — it steals focus from the
            // connection tree (and any other non-protocol control) by calling
            // Protocol.Focus() every time the active document changes. Focus
            // should only be given to protocols on explicit user action (click
            // on the protocol area, Alt+Tab back, etc.), not on tab switches
            // triggered by tree selection or other UI navigation.
            sessionsMenu.UpdateMenuState();
        }

        internal void UpdateWindowTitle()
        {
            if (InvokeRequired)
            {
                Invoke(new MethodInvoker(UpdateWindowTitle));
                return;
            }

            StringBuilder titleBuilder = new($"{Application.ProductName} v{GeneralAppInfo.DisplayVersion}");

            if (Runtime.IsDevMode)
            {
                try
                {
                    var asm = System.Reflection.Assembly.GetExecutingAssembly().Location;
                    if (!string.IsNullOrEmpty(asm))
                        titleBuilder.Append(CultureInfo.CurrentCulture,
                                            $" [DEV {System.IO.File.GetLastWriteTime(asm):HH:mm}]");
                    else
                        titleBuilder.Append(" [DEV]");
                }
                catch { titleBuilder.Append(" [DEV]"); }
            }

            const string separator = " - ";

            if (Runtime.ConnectionsService.IsConnectionsFileLoaded)
            {
                if (Runtime.ConnectionsService.UsingDatabase)
                {
                    titleBuilder.Append(separator);
                    titleBuilder.Append(Language.SQLServer.TrimEnd(':'));
                }
                else
                {
                    if (!string.IsNullOrEmpty(Runtime.ConnectionsService.ConnectionFileName))
                    {
                        titleBuilder.Append(separator);
                        titleBuilder.Append(WindowTitleConnectionsPath.For(
                            Runtime.ConnectionsService.ConnectionFileName,
                            Properties.OptionsAppearancePage.Default.ShowCompleteConsPathInTitle));
                    }
                }
            }

            if (!string.IsNullOrEmpty(SelectedConnection?.Name))
            {
                titleBuilder.Append(separator);
                titleBuilder.Append(SelectedConnection!.Name);

                // Only jump to the active connection if the tree doesn't have focus.
                // Without this check, RDP ActiveX focus oscillation causes JumpToNode
                // to override the user's tree selection after every click (#68).
                // Also respect an explicit user selection: when the tree already has a
                // different node selected, don't clobber it when focus is in the
                // PropertyGrid editing that node's fields.
                if (Settings.TrackActiveConnectionInConnectionTree)
                {
                    var treeForm = AppWindows.TreeForm;
                    var tree = treeForm?.ConnectionTree;
                    if (tree?.Focused != true)
                    {
                        bool userPickedOtherNode =
                            tree?.SelectedObject is ConnectionInfo sel &&
                            sel != SelectedConnection;
                        if (!userPickedOtherNode)
                            treeForm?.JumpToNode(SelectedConnection, suppressPreview: true);
                    }
                }
            }

            Text = titleBuilder.ToString();
        }

        public void ShowHidePanelTabs(DockContent? closingDocument = null)
        {
            DocumentStyle newDocumentStyle;

            if (Properties.OptionsTabsPanelsPage.Default.AlwaysShowPanelTabs)
            {
                newDocumentStyle = DocumentStyle.DockingWindow; // Show the panel tabs
            }
            else
            {
                int nonConnectionPanelCount = 0;
                foreach (IDockContent dockContent in pnlDock.Documents)
                {
                    DockContent document = (DockContent)dockContent;
                    if ((closingDocument == null || document != closingDocument) && document is not ConnectionWindow)
                    {
                        nonConnectionPanelCount++;
                    }
                }

                newDocumentStyle = nonConnectionPanelCount == 0
                    ? DocumentStyle.DockingSdi
                    : DocumentStyle.DockingWindow;
            }

            if (pnlDock.DocumentStyle == newDocumentStyle) return;
            pnlDock.DocumentStyle = newDocumentStyle;
            pnlDock.Size = new Size(1, 1);
        }

        public static void ShowHideConnectionTabs()
        {
            if (Runtime.WindowList == null) return;

            foreach (var window in Runtime.WindowList.OfType<ConnectionWindow>())
            {
                if (!window.IsDisposed)
                    window.ShowHideConnectionTabs();
            }
        }

        public void SetPanelLock()
        {
            if (pnlDock.Contents.Count == 0) return;

            var lockPanels = !Properties.OptionsTabsPanelsPage.Default.LockPanels;
            foreach (IDockContent dc in pnlDock.Contents)
            {
                if (dc.DockHandler != null)
                {
                    dc.DockHandler.AllowEndUserDocking = lockPanels;
                }
            }
        }

        public void SetDefaultLayout()
        {
            pnlDock.Visible = false;

            AppWindows.TreeForm?.Show(pnlDock, DockState.DockLeft);
            // Only choose the initial split. Restoring a saved layout keeps the user's split.
            bool largeText = Properties.OptionsAppearancePage.Default.UIFontSize >= 18;
            if (largeText)
                pnlDock.DockLeftPortion = 0.37;
            // Show ConfigForm in its own pane below the Connections pane (#725)
            if (AppWindows.TreeForm?.DockHandler.Pane != null)
                AppWindows.ConfigForm.Show(AppWindows.TreeForm.DockHandler.Pane, DockAlignment.Bottom, largeText ? 0.39 : 0.35);
            else
                AppWindows.ConfigForm.Show(pnlDock, DockState.DockLeft);
            AppWindows.ErrorsForm.Show(pnlDock, DockState.DockBottomAutoHide);
            _screenshotsBottomTab.Show(pnlDock, DockState.DockBottomAutoHide);
            viewMenu._mMenViewErrorsAndInfos.Checked = true;

            ShowFileMenu();

            pnlDock.Visible = true;
        }

        public void ShowFileMenu()
        {
            msMain.Visible = true;
            viewMenu._mMenViewFileMenu.Checked = true;
        }

        public void HideFileMenu()
        {
            msMain.Visible = false;
            viewMenu._mMenViewFileMenu.Checked = false;
            MessageBox.Show(Language.FileMenuWillBeHiddenNow, string.Empty, MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        public void SetLayout()
        {
            pnlDock.Visible = false;

            if (Settings.ViewMenuMessages == true)
            {
                AppWindows.ErrorsForm.Show(pnlDock, DockState.DockBottomAutoHide);
                _screenshotsBottomTab.Show(pnlDock, DockState.DockBottomAutoHide);
                viewMenu._mMenViewErrorsAndInfos.Checked = true;
            }
            else
            {
                _screenshotsBottomTab.Hide();
                viewMenu._mMenViewErrorsAndInfos.Checked = false;
            }


            if (Settings.ViewMenuExternalTools == true)
            {
                if (viewMenu.TsExternalTools is not null) viewMenu.TsExternalTools.Visible = true;
                viewMenu._mMenViewExtAppsToolbar.Checked = true;
            }
            else
            {
                if (viewMenu.TsExternalTools is not null) viewMenu.TsExternalTools.Visible = false;
                viewMenu._mMenViewExtAppsToolbar.Checked = false;
            }

            if (Settings.ViewMenuMultiSSH == true)
            {
                if (viewMenu.TsMultiSsh is not null) viewMenu.TsMultiSsh.Visible = true;
                viewMenu._mMenViewMultiSshToolbar.Checked = true;
            }
            else
            {
                if (viewMenu.TsMultiSsh is not null) viewMenu.TsMultiSsh.Visible = false;
                viewMenu._mMenViewMultiSshToolbar.Checked = false;
            }

            if (Settings.QuickyTBVisible)
            {
                if (viewMenu.TsQuickConnect is not null) viewMenu.TsQuickConnect.Visible = true;
                viewMenu._mMenViewQuickConnectToolbar.Checked = true;
            }
            else
            {
                if (viewMenu.TsQuickConnect is not null) viewMenu.TsQuickConnect.Visible = false;
                viewMenu._mMenViewQuickConnectToolbar.Checked = false;
            }

            if (Settings.LockToolbars == true)
            {
                Settings.LockToolbars = true;
                viewMenu._mMenViewLockToolbars.Checked = true;
            }
            else
            {
                Settings.LockToolbars = false;
                viewMenu._mMenViewLockToolbars.Checked = false;
            }

            pnlDock.Visible = true;
        }

        public void ShowHideMenu() => tsContainer.TopToolStripPanelVisible = !tsContainer.TopToolStripPanelVisible;

        #endregion

        #region Events

        public delegate void ClipboardchangeEventHandler();

        public static event ClipboardchangeEventHandler ClipboardChanged
        {
            add =>
                _clipboardChangedEvent =
                    (ClipboardchangeEventHandler)Delegate.Combine(_clipboardChangedEvent, value);
            remove =>
                _clipboardChangedEvent =
                    (ClipboardchangeEventHandler?)Delegate.Remove(_clipboardChangedEvent, value);
        }


        #endregion

        private void ViewMenu_Opening(object sender, EventArgs e)
        {
            viewMenu.mMenView_DropDownOpening(sender, e);
        }

        private void TsModeUser_Click(object sender, EventArgs e)
        {
            Properties.OptionsRbac.Default.ActiveRole = "UserRole";
        }

        private void TsModeAdmin_Click(object sender, EventArgs e)
        {
            Properties.OptionsRbac.Default.ActiveRole = "AdminRole";
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct Rect32
        {
            public int left;
            public int top;
            public int right;
            public int bottom;
        }
    }
}
