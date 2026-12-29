using mRemoteNG.App.Update;
using mRemoteNG.App.Info;
using mRemoteNG.Config.Settings;
using mRemoteNG.UI.Forms;
using mRemoteNG.Resources.Language;
using System;
using System.Collections.Generic;
using System.Configuration;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using WeifenLuo.WinFormsUI.Docking;



namespace mRemoteNG.App
{
    [SupportedOSPlatform("windows")]
    public static class ProgramRoot
    {
        private static Mutex? _mutex;
        private static string customResourcePath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Languages");

        private static FrmSplashScreenNew? _splash;

        [STAThread]
        public static void Main(string[] args)
        {
            // Smoke test: --version prints version and exits immediately (no GUI)
            if (args.Length > 0 && string.Equals(args[0], "--version", StringComparison.Ordinal))
            {
                // Reading custom attributes here can load dependencies before the Assemblies resolver runs.
                var assembly = Assembly.GetExecutingAssembly();
                var version = FileVersionInfo.GetVersionInfo(assembly.Location).ProductVersion
                    ?? assembly.GetName().Version?.ToString()
                    ?? "unknown";
                Console.WriteLine(version);
                Environment.Exit(0);
            }

            // Must be called before any other WinForms API usage so that
            // per-monitor font scaling is initialised correctly from the very
            // first UI operation (upstream: 193cfd5c2).
            Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);

            // Initialize dev-mode verbose logging (active only if verbose.log.enable exists)
            DevLog.Initialize();

            // Ensure the real entry point is definitely STA
            MainAsync(args).GetAwaiter().GetResult();
        }

        private static Task MainAsync(string[] args)
        {
            System.Text.Encoding.RegisterProvider(System.Text.CodePagesEncodingProvider.Instance);
            AppDomain.CurrentDomain.AssemblyResolve += OnAssemblyResolve;
            MigrateStaleCultureFolders();

            CommandLineParser commandLineParser = new(args);
            commandLineParser.ApplySwitches();
            args = commandLineParser.GetNormalizedArguments();

            // Runtime checks only needed for framework-dependent deployments.
            // Self-contained builds embed coreclr.dll next to the exe — skip checks.
            bool isSelfContained = File.Exists(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "coreclr.dll"));

            if (!isSelfContained)
            {
                var checkFail = false;

                // The .NET runtime presence check was removed (#130): reaching managed
                // code here proves the host already resolved a compatible framework per
                // runtimeconfig.json. The old registry probe (sharedhost\Version) could
                // only false-fail on valid installs (e.g. runtime laid down via ZIP/script
                // that never wrote HKLM), wrongly blocking startup.

                // Checking Visual C++ Redistributable version
                if (VCppRuntimeCheck.GetInstalledVcRedistVersions().Count == 0)
                {
                    var downloadUrl2 = VCppRuntimeCheck.DownloadUrl(GeneralAppInfo.ProcessPlatform);
                    bool validUrl2 = Uri.TryCreate(downloadUrl2, UriKind.Absolute, out var uri2) && uri2.Scheme == Uri.UriSchemeHttps;
                    try
                    {
                        var result = ShowDownloadCancelDialog(
                            $"A Visual C++ (MSVC) " + Language.MsgRuntimeIsRequired + "\n\n" +
                            Language.MsgDownloadLatestRuntime + "\n" + downloadUrl2 + "\n\n" +
                            Language.MsgExit + "\n\n",
                            Language.MsgMissingRuntime + " Visual C++ Redistributable " + GeneralAppInfo.ProcessPlatform);

                        if (result == DialogResult.OK && InternetConnection.IsPosible())
                        {
                            try
                            {
                                if (validUrl2)
                                    Process.Start(new ProcessStartInfo(fileName: downloadUrl2) { UseShellExecute = true });
                            }
                            catch (Exception ex)
                            {
                                MessageBox.Show($"Unable to open download link: {ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                            }
                        }
                    }
                    catch { }
                    checkFail = true;
                }

                if (checkFail)
                {
                    Environment.Exit(0);
                }
            }

            // Wire portable settings provider before any settings access
            Config.Settings.Providers.PortableSettingsInitializer.EnsureInitialized();

            bool singleInstance = false;
            try
            {
                singleInstance = Properties.OptionsStartupExitPage.Default.SingleInstance;
            }
            catch (ConfigurationErrorsException ex)
            {
                HandleCorruptedUserConfig(ex);
            }

            if (singleInstance)
                StartApplicationAsSingleInstance(args);
            else
                StartApplication(args);

            return Task.CompletedTask;
        }

        // Assembly resolve handler — constrained to application directory only.
        // Only loads assemblies from known subdirectories (Languages/, Assemblies/)
        // under the application base path to avoid loading from arbitrary locations.
        private static readonly string _appBaseDir = AppDomain.CurrentDomain.BaseDirectory;

        /// <summary>
        /// What the resolve handler was asked for and what it did about it, newest last.
        ///
        /// A failed assembly load is the one crash that arrives with nothing to work with. It
        /// happens before any log writer is attached, and the report that reaches us names the
        /// assembly and nothing else - not where we looked, not what was actually on disk beside
        /// the executable. Four such reports (#175, #191, #192 and the closed #180/#181) named
        /// ExternalConnectors and none of them could be taken further, because the same report is
        /// produced whether the file was never installed, was quarantined by antivirus after
        /// install, or was overwritten by a partial extract.
        ///
        /// This is a fixed-size in-memory record with no I/O of its own: the crash reporter reads
        /// it when there is something to report. It never holds anything but assembly names and
        /// paths under the application directory.
        /// </summary>
        private static readonly System.Collections.Concurrent.ConcurrentQueue<string> _resolveLog = new();

        private const int ResolveLogLimit = 40;

        private static void RecordResolveAttempt(string line)
        {
            _resolveLog.Enqueue(line);
            while (_resolveLog.Count > ResolveLogLimit && _resolveLog.TryDequeue(out _))
            {
            }
        }

        /// <summary>
        /// The resolve history, for a crash report. Empty when nothing ever failed to load.
        /// </summary>
        internal static IReadOnlyList<string> AssemblyResolveHistory => [.. _resolveLog];

        /// <summary>
        /// What is actually sitting beside the executable and in Assemblies\, for a crash report.
        ///
        /// The question a loader failure raises is whether the file is there at all, and only the
        /// user's machine can answer it. Names only - no sizes, no versions, nothing from outside
        /// the application directory.
        /// </summary>
        internal static IReadOnlyList<string> ShippedAssemblySnapshot()
        {
            List<string> found = [];
            try
            {
                foreach (string dir in new[] { _appBaseDir, Path.Combine(_appBaseDir, "Assemblies") })
                {
                    if (!Directory.Exists(dir))
                    {
                        found.Add($"{Path.GetFileName(dir.TrimEnd(Path.DirectorySeparatorChar))}\\ : (missing)");
                        continue;
                    }

                    string[] names = [.. Directory.EnumerateFiles(dir, "*.dll").Select(Path.GetFileName).Where(n => n is not null)!];
                    Array.Sort(names, StringComparer.OrdinalIgnoreCase);
                    found.Add($"{(dir == _appBaseDir ? "." : "Assemblies")}\\ ({names.Length} dll): {string.Join(", ", names)}");
                }
            }
            catch (Exception ex)
            {
                found.Add($"(could not list: {ex.GetType().Name})");
            }
            return found;
        }

        private static Assembly? OnAssemblyResolve(object? sender, ResolveEventArgs args)
        {
            try
            {
                AssemblyName asmName = new(args.Name);
                string name = asmName.Name ?? string.Empty;

                if (name.EndsWith(".resources", StringComparison.OrdinalIgnoreCase))
                {
                    // Satellite assemblies: probe Languages/{culture}/
                    string? culture = asmName.CultureName;
                    if (!string.IsNullOrEmpty(culture))
                    {
                        string satPath = Path.Combine(customResourcePath, culture, name + ".dll");
                        if (File.Exists(satPath) && IsUnderAppBase(satPath))
                            return Assembly.LoadFrom(satPath);
                    }
                    return null;
                }

                // Non-resource assemblies: probe Assemblies/ subfolder
                string assemblyFile = name + ".dll";
                string assemblyPath = Path.Combine(_appBaseDir, "Assemblies", assemblyFile);

                if (File.Exists(assemblyPath) && IsUnderAppBase(assemblyPath))
                {
                    RecordResolveAttempt($"{name}: resolved from Assemblies\\");
                    return Assembly.LoadFrom(assemblyPath);
                }

                // Nothing was found and the runtime is about to throw. Record where we looked and
                // whether the file the caller wanted is beside the executable, because that single
                // fact separates "never shipped" from "removed after install" - and the crash
                // report cannot be read without it.
                RecordResolveAttempt(
                    $"{name}: NOT FOUND (probed Assemblies\\; beside exe: "
                    + (File.Exists(Path.Combine(_appBaseDir, assemblyFile)) ? "present" : "absent") + ")");
            }
            catch (Exception ex)
            {
                // Resolution must never throw into the runtime's loader. Recording that it went
                // wrong is still worth more than silence.
                RecordResolveAttempt($"(resolve handler failed: {ex.GetType().Name})");
            }
            return null;
        }

        /// <summary>
        /// Validates that a resolved assembly path is under the application base directory.
        /// Prevents loading assemblies from arbitrary/untrusted locations.
        /// </summary>
        private static bool IsUnderAppBase(string path) => IsUnderDirectory(path, _appBaseDir);

        /// <summary>
        /// True when <paramref name="path"/> lies inside <paramref name="directory"/>.
        ///
        /// Both sides go through <see cref="Path.GetFullPath(string)"/>, because that call expands
        /// 8.3 short names: launched as C:\Users\ROBERT~1.POP\...\mRemoteNG.exe, the base directory
        /// keeps the short form while every candidate came back long, so nothing in Assemblies\
        /// matched and startup died on the first assembly it needed. The trailing separator is
        /// added explicitly so a sibling such as "app2" never passes for "app".
        /// </summary>
        internal static bool IsUnderDirectory(string path, string directory)
        {
            string fullPath = Path.GetFullPath(path);
            string fullDirectory = Path.GetFullPath(directory);
            if (!Path.EndsInDirectorySeparator(fullDirectory))
                fullDirectory += Path.DirectorySeparatorChar;
            return fullPath.StartsWith(fullDirectory, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Migrates satellite assemblies left in stale per-culture folders (de/, fr/, hu/ etc.)
        /// into the Languages/ subfolder. This handles upgrades from older builds where the
        /// MSBuild MoveSatelliteAssemblies target didn't clean up during incremental builds.
        /// </summary>
        private static void MigrateStaleCultureFolders()
        {
            try
            {
                string langDir = Path.Combine(_appBaseDir, "Languages");
                foreach (string dir in Directory.GetDirectories(_appBaseDir))
                {
                    string folderName = Path.GetFileName(dir);
                    // Skip known non-culture folders
                    if (folderName is "Assemblies" or "Icons" or "Languages" or "Plugins"
                        or "runtimes" or "Schemas" or "Settings" or "Themes"
                        or "publish" or "ref")
                        continue;

                    // Check if this looks like a culture folder (contains .resources.dll)
                    string[] resourceDlls = Directory.GetFiles(dir, "*.resources.dll");
                    if (resourceDlls.Length == 0) continue;

                    // Move to Languages/{culture}/
                    string targetDir = Path.Combine(langDir, folderName);
                    if (!Directory.Exists(targetDir))
                        Directory.CreateDirectory(targetDir);

                    foreach (string file in resourceDlls)
                    {
                        string dest = Path.Combine(targetDir, Path.GetFileName(file));
                        if (!File.Exists(dest))
                            File.Move(file, dest);
                        else
                            File.Delete(file); // Already migrated, just clean up
                    }

                    // Remove the stale culture folder if it's now empty
                    if (Directory.GetFiles(dir).Length == 0 && Directory.GetDirectories(dir).Length == 0)
                        Directory.Delete(dir);
                }
            }
            catch
            {
                // Best-effort cleanup — don't crash on failure
            }
        }

        private static void CheckLockalDB()
        {
            LocalDBManager settingsManager = new LocalDBManager(dbPath: "mRemoteNG.appSettings", useEncryption: false, schemaFilePath: "");
        }

        private static void StartApplication(string[]? args = null)
        {
            CatchAllUnhandledExceptions();
            StartupLoadTrace.Start();
            RuntimeDiagnostics.Initialize();

            // Fix #2062: ensure DockPanelSuite computes drag indicators correctly
            // across secondary monitors with different DPI/scaling.
            PatchController.EnablePerScreenDpi = true;

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            // Pass command-line args to Startup AFTER Application.Set* calls
            // to avoid premature Control/handle creation (fix fork#19)
            Startup.Instance.CommandLineArgs = args;

            ShowSplashOnStaThread();

            try
            {
                Application.Run(FrmMain.Default);
            }
            finally
            {
                RuntimeDiagnostics.Shutdown();
            }
        }

        public static void CloseSingletonInstanceMutex()
        {
            _mutex?.Close();
        }

        private static void StartApplicationAsSingleInstance(string[] args)
        {
            const string mutexID = "mRemoteNG_SingleInstanceMutex";
            _mutex = new Mutex(false, mutexID, out bool newInstanceCreated);
            if (!newInstanceCreated)
            {
                SwitchToCurrentInstance(args);
                return;
            }

            StartApplication(args);
            GC.KeepAlive(_mutex);
        }

        private static void SwitchToCurrentInstance(string[] args)
        {
            IntPtr singletonInstanceWindowHandle = GetRunningSingletonInstanceWindowHandle();
            if (singletonInstanceWindowHandle == IntPtr.Zero) return;
            if (NativeMethods.IsIconic(singletonInstanceWindowHandle) != 0)
                _ = NativeMethods.ShowWindow(singletonInstanceWindowHandle, (int)NativeMethods.SW_RESTORE);
            NativeMethods.SetForegroundWindow(singletonInstanceWindowHandle);

            // Always send an activate signal so the running instance can bring itself
            // to front from its own context. SetForegroundWindow from another process
            // is blocked by Windows focus-stealing prevention; the running instance
            // calling SetForegroundWindow on itself is reliable.
            SendActivateToRunningInstance(singletonInstanceWindowHandle);

            if (args != null && args.Length > 0)
            {
                SendArgsToRunningInstance(singletonInstanceWindowHandle, args);
            }
        }

        private static void SendActivateToRunningInstance(IntPtr hWnd)
        {
            NativeMethods.COPYDATASTRUCT cds;
            cds.dwData = (IntPtr)2; // dwData == 2: "bring to front" signal
            cds.cbData = 0;
            cds.lpData = IntPtr.Zero;
            NativeMethods.SendMessage(hWnd, NativeMethods.WM_COPYDATA, IntPtr.Zero, ref cds);
        }

        private static void SendArgsToRunningInstance(IntPtr hWnd, string[] args)
        {
            string[] normalizedArgs = new CommandLineParser(args).GetNormalizedArguments();
            string message = string.Join("\n", normalizedArgs);

            NativeMethods.COPYDATASTRUCT cds;
            cds.dwData = (IntPtr)1; // ID for args
            cds.cbData = (message.Length + 1) * 2;
            cds.lpData = Marshal.StringToHGlobalUni(message);
            
            try
            {
                NativeMethods.SendMessage(hWnd, NativeMethods.WM_COPYDATA, IntPtr.Zero, ref cds);
            }
            finally
            {
                Marshal.FreeHGlobal(cds.lpData);
            }
        }

        private static IntPtr GetRunningSingletonInstanceWindowHandle()
        {
            IntPtr windowHandle = IntPtr.Zero;
            Process currentProcess = Process.GetCurrentProcess();
            foreach (Process enumeratedProcess in Process.GetProcessesByName(currentProcess.ProcessName))
            {
                // Safely check for null MainModule and FileName
                string? enumeratedFileName = null;
                string? currentFileName = null;
                try
                {
                    enumeratedFileName = enumeratedProcess.MainModule?.FileName;
                    currentFileName = currentProcess.MainModule?.FileName;
                }
                catch
                {
                    // Access to MainModule can throw exceptions for some processes; ignore and continue
                    continue;
                }

                if (enumeratedProcess.Id != currentProcess.Id &&
                    !string.IsNullOrEmpty(enumeratedFileName) &&
                    !string.IsNullOrEmpty(currentFileName) &&
                    enumeratedFileName == currentFileName &&
                    enumeratedProcess.MainWindowHandle != IntPtr.Zero)
                    windowHandle = enumeratedProcess.MainWindowHandle;
            }

            return windowHandle;
        }

        /// <summary>
        /// Handles a corrupted user.config file by logging diagnostics, backing up the
        /// corrupted file, and deleting it so the application can continue with defaults.
        /// </summary>
        internal static void HandleCorruptedUserConfig(ConfigurationErrorsException ex)
        {
            string configPath = GetConfigFilePathFromException(ex);
            string logPath = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                Application.ProductName ?? "mRemoteNG",
                "user.config-error.log");

            try
            {
                string? logDir = Path.GetDirectoryName(logPath);
                if (!string.IsNullOrEmpty(logDir))
                    Directory.CreateDirectory(logDir);
            }
            catch { /* best effort */ }

            string logEntry =
                $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] user.config load failed{Environment.NewLine}" +
                $"  Config file: {configPath}{Environment.NewLine}" +
                $"  Error: {ex.Message}{Environment.NewLine}" +
                $"  Inner: {ex.InnerException?.Message}{Environment.NewLine}" +
                $"  Stack: {ex.Demystify().StackTrace}{Environment.NewLine}{Environment.NewLine}";

            try { File.AppendAllText(logPath, logEntry); }
            catch { /* best effort */ }

            if (!string.IsNullOrEmpty(configPath) && File.Exists(configPath))
            {
                try
                {
                    string backup = configPath + ".corrupted." + DateTime.Now.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture);
                    File.Copy(configPath, backup, true);
                    File.Delete(configPath);
                }
                catch { /* best effort */ }
            }

            MessageBox.Show(
                $"Your settings file was corrupted and could not be loaded.{Environment.NewLine}{Environment.NewLine}" +
                $"File: {configPath}{Environment.NewLine}" +
                $"Error: {ex.InnerException?.Message ?? ex.Message}{Environment.NewLine}{Environment.NewLine}" +
                $"The corrupted file has been backed up and settings have been reset to defaults.{Environment.NewLine}" +
                $"Diagnostic details logged to: {logPath}",
                "mRemoteNG - Settings Reset",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
        }

        private static string GetConfigFilePathFromException(ConfigurationErrorsException ex)
        {
            if (!string.IsNullOrEmpty(ex.Filename))
                return ex.Filename;
            if (ex.InnerException is ConfigurationErrorsException inner && !string.IsNullOrEmpty(inner.Filename))
                return inner.Filename;
            try { return Info.SettingsFileInfo.UserSettingsFilePath; }
            catch { return "(unknown path)"; }
        }

        private static void CatchAllUnhandledExceptions()
        {
            Application.ThreadException += ApplicationOnThreadException;
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            AppDomain.CurrentDomain.UnhandledException += CurrentDomainOnUnhandledException;
            TaskScheduler.UnobservedTaskException += TaskSchedulerOnUnobservedTaskException;
        }

        private static void ApplicationOnThreadException(object sender, ThreadExceptionEventArgs e)
        {
            // AxHost.PreProcessMessage can race with COM RCW disposal during RDP
            // disconnect/close — the message pump delivers a message to the ActiveX
            // control after Marshal.FinalReleaseComObject detached the RCW.
            // This is benign (the control is being torn down) so suppress the crash dialog.
            if (e.Exception is System.Runtime.InteropServices.InvalidComObjectException)
            {
                RuntimeDiagnostics.SafeException("ui_thread_ignored_com", e.Exception);
                return;
            }

            RuntimeDiagnostics.SafeException("ui_thread", e.Exception);

            CloseSplash();
            ShowExceptionDialog(e.Exception, false);
        }

        private static void CurrentDomainOnUnhandledException(object sender, UnhandledExceptionEventArgs e)
        {
            Exception exception = e.ExceptionObject as Exception ?? new InvalidOperationException("Non-Exception object raised");
            RuntimeDiagnostics.SafeException("app_domain", exception, e.IsTerminating);
            ShowExceptionDialog(exception, e.IsTerminating);
        }

        // #255: an exception raised while FrmMain is still being constructed reaches the handlers
        // from inside its Lazy factory. Reading FrmMain.Default there re-enters the factory, and the
        // resulting InvalidOperationException escaped OnThreadException and killed the process.
        private static void ShowExceptionDialog(Exception exception, bool fatal)
        {
            try
            {
                FrmMain? main = FrmMain.IsCreated ? FrmMain.Default : null;
                if (main is { IsDisposed: true }) return;
                FrmUnhandledException window = new(exception, fatal);
                window.ShowDialog(main is { IsHandleCreated: true, InvokeRequired: false } ? main : null);
            }
            catch (Exception dialogFailure)
            {
                RuntimeDiagnostics.SafeException("exception_dialog", dialogFailure, fatal);
            }
        }

        private static void TaskSchedulerOnUnobservedTaskException(object? sender, UnobservedTaskExceptionEventArgs e)
        {
            RuntimeDiagnostics.SafeException("unobserved_task", e.Exception);
        }

        private static void ShowSplashOnStaThread()
        {
            _splash = FrmSplashScreenNew.GetInstance();
            _splash.Show();
        }

        public static void CloseSplash()
        {
            if (_splash == null) return;

            try
            {
                if (!_splash.IsDisposed)
                    _splash.Close();
            }
            catch { /* Intentionally empty */ }
            finally
            {
                _splash = null;
            }
        }

        // Helper to show a dialog with "Download" and "Cancel" buttons.
        // Returns DialogResult.OK if Download clicked, otherwise DialogResult.Cancel.
        private static DialogResult ShowDownloadCancelDialog(string message, string caption)
        {
            using Form dialog = new Form()
            {
                Text = caption,
                StartPosition = FormStartPosition.CenterScreen,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                MinimizeBox = false,
                MaximizeBox = false,
                ShowInTaskbar = false,
                ClientSize = new Size(560, 200),
                Icon = SystemIcons.Information
            };

            // Try to find a URL in the message (very simple heuristic: first "http" until whitespace/newline)
            int urlStart = message.IndexOf("http", StringComparison.OrdinalIgnoreCase);
            string? url = null;
            if (urlStart >= 0)
            {
                int urlEnd = message.IndexOfAny(new char[] { ' ', '\r', '\n', '\t' }, urlStart);
                if (urlEnd == -1) urlEnd = message.Length;
                url = message.Substring(urlStart, urlEnd - urlStart);
            }

            LinkLabel lbl = new LinkLabel()
            {
                AutoSize = false,
                Text = message,
                Location = new Point(12, 12),
                Size = new Size(dialog.ClientSize.Width - 24, dialog.ClientSize.Height - 60),
                TextAlign = ContentAlignment.TopLeft,
                LinkBehavior = LinkBehavior.SystemDefault
            };
            lbl.MaximumSize = new Size(dialog.ClientSize.Width - 24, 0);

            if (!string.IsNullOrEmpty(url) && urlStart >= 0)
            {
                // Ensure link indices are within bounds of the LinkLabel text
                int linkStartInLabel = urlStart;
                int linkLength = url.Length;
                if (linkStartInLabel + linkLength <= lbl.Text.Length)
                {
                    lbl.Links.Add(linkStartInLabel, linkLength, url);
                }
            }

            lbl.LinkClicked += (s, e) =>
            {
                string? linkUrl = e.Link?.LinkData as string;
                if (string.IsNullOrEmpty(linkUrl))
                    return;
                if (!InternetConnection.IsPosible())
                {
                    MessageBox.Show("No internet connection is available.", "Network", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                // Treat clicking the link the same as clicking the "Download" button:
                // set DialogResult to OK so the caller receives DialogResult.OK and can proceed to open the download URL.
                dialog.DialogResult = DialogResult.OK;
                // Do not call Process.Start here to avoid duplicate launches; caller already opens the URL when it sees DialogResult.OK.
            };

            Button btnDownload = new Button()
            {
                Text = "Download",
                DialogResult = DialogResult.OK,
                Size = new Size(100, 28),
            };
            Button btnCancel = new Button()
            {
                Text = "Cancel",
                DialogResult = DialogResult.Cancel,
                Size = new Size(100, 28),
            };

            // Position buttons
            int padding = 12;
            btnCancel.Location = new Point(dialog.ClientSize.Width - padding - btnCancel.Width, dialog.ClientSize.Height - padding - btnCancel.Height);
            btnDownload.Location = new Point(btnCancel.Left - 8 - btnDownload.Width, btnCancel.Top);

            // Set dialog defaults
            dialog.Controls.Add(lbl);
            dialog.Controls.Add(btnDownload);
            dialog.Controls.Add(btnCancel);
            dialog.AcceptButton = btnDownload;
            dialog.CancelButton = btnCancel;

            // Adjust label height to wrap text properly
            lbl.Height = btnCancel.Top - lbl.Top - 8;

            return dialog.ShowDialog();
        }
    }
}
