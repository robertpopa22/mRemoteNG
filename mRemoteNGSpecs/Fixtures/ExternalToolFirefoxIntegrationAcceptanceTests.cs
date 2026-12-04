using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Security;
using System.Text.RegularExpressions;
using FlaUI.Core.AutomationElements;
using FlaUI.Core.Capturing;
using mRemoteNGSpecs.Drivers;
using mRemoteNGSpecs.Support;
using NUnit.Framework;

namespace mRemoteNGSpecs.Fixtures
{
    /// <summary>
    /// #260: an external tool with "Try integration" whose initial launcher process spawns a child
    /// GUI process and exits immediately (such as Mozilla Firefox on Windows) triggered
    /// <c>ProcessExited</c> during <c>Connect()</c>, closing and disposing <c>InterfaceControl</c>
    /// before <c>SetParent</c> ran and then killing the newly spawned child window.
    /// </summary>
    [TestFixture]
    [SupportedOSPlatform("windows")]
    [NonParallelizable]
    public class ExternalToolFirefoxIntegrationAcceptanceTests : UiAcceptanceTestBase
    {
        private const string LauncherTool = "LauncherNotepad";
        private const string FirefoxTool = "FirefoxKiosk";
        private const string NotDockable = "no window that can be docked";
        private const string Docked = "Int App Handle: ";
        private const string DisposedError = "Cannot access a disposed object";

        private readonly List<int> _startedPids = [];
        private string _firefoxProfileSubpath = "";

        private static string? FirefoxPath
        {
            get
            {
                foreach (string candidate in new[]
                {
                    Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Mozilla Firefox", "firefox.exe"),
                    Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Mozilla Firefox", "firefox.exe"),
                    @"C:\mRNG-Lab\_firefox\firefox.exe"
                })
                {
                    if (File.Exists(candidate))
                        return candidate;
                }

                return null;
            }
        }

        private string ResolvedFirefoxProfilePath =>
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), _firefoxProfileSubpath);

        protected override void SeedSettings()
        {
            _firefoxProfileSubpath = Path.Combine("mRemoteNG", "Firefox-Lab-" + Guid.NewGuid().ToString("N")[..8]);
            string firefox = FirefoxPath ?? @"C:\Program Files\Mozilla Firefox\firefox.exe";
            string psExe = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), @"WindowsPowerShell\v1.0\powershell.exe");

            Deployment.WriteSettings(new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["ViewMenuExternalTools"] = "True",
            });

            string launcherArgs = "-NoProfile -NonInteractive -WindowStyle Hidden -Command \"Start-Process notepad.exe; exit 0\"";
            string firefoxArgs = $"-new-instance -no-remote -profile \"%LOCALAPPDATA%\\{_firefoxProfileSubpath}\" --kiosk about:blank";

            File.WriteAllText(Path.Combine(Deployment.SettingsPath, "extApps.xml"),
                "<?xml version=\"1.0\" encoding=\"utf-8\"?>\r\n<Apps>\r\n" +
                Tool(LauncherTool, psExe, launcherArgs) +
                Tool(FirefoxTool, firefox, firefoxArgs) +
                "</Apps>\r\n");
        }

        private static string Tool(string name, string fileName, string arguments) =>
            $"    <App DisplayName=\"{name}\" FileName=\"{SecurityElement.Escape(fileName)}\" IconPath=\"\" " +
            $"Arguments=\"{SecurityElement.Escape(arguments)}\" WorkingDir=\"\" WaitForExit=\"False\" " +
            "TryToIntegrate=\"True\" RunElevated=\"False\" ShowOnToolbar=\"True\" Category=\"\" Hidden=\"False\" />\r\n";

        [TearDown]
        public void CleanupProcessesAndProfile()
        {
            foreach (int pid in _startedPids)
            {
                try
                {
                    using Process proc = Process.GetProcessById(pid);
                    proc.Kill(entireProcessTree: true);
                }
                catch (ArgumentException) { }
                catch (InvalidOperationException) { }
                catch (System.ComponentModel.Win32Exception) { }
            }

            foreach (Process ff in Process.GetProcessesByName("firefox"))
            {
                using (ff)
                {
                    try { ff.Kill(entireProcessTree: true); }
                    catch (InvalidOperationException) { }
                    catch (System.ComponentModel.Win32Exception) { }
                }
            }

            try
            {
                if (!string.IsNullOrEmpty(_firefoxProfileSubpath) && Directory.Exists(ResolvedFirefoxProfilePath))
                    Directory.Delete(ResolvedFirefoxProfilePath, recursive: true);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }

            // Let ProcessExited close the embedded tab before base TearDown closes the main window,
            // avoiding the "close open connections?" confirmation prompt.
            UiWait.Happened(() => false, TimeSpan.FromMilliseconds(400));
        }

        [Test]
        [Issues("#260")]
        public void LauncherProcessThatSpawnsChildWindowAndExitsIsDockedWithoutDisposingTab()
        {
            string log = ClickToolAndObserve(LauncherTool, watchAliveSeconds: 5);
            IntPtr dockedHandle = ParseDockedHandle(log);

            Assert.Multiple(() =>
            {
                Assert.That(log, Does.Not.Contain(DisposedError), "InterfaceControl was disposed while launcher exited");
                Assert.That(log, Does.Not.Contain("Connection failed"), "Connect() reported Connection failed");
                Assert.That(log, Does.Contain(Docked), "Child GUI window spawned by exiting launcher was not docked");
                Assert.That(log, Does.Not.Contain(NotDockable));
                Assert.That(dockedHandle, Is.Not.EqualTo(IntPtr.Zero), "Docked window handle was zero");
                if (dockedHandle != IntPtr.Zero)
                {
                    Assert.That(IsWindow(dockedHandle), Is.True, "Docked child window was killed after Connect()");
                    Assert.That(HasAncestorWindow(dockedHandle, MainWindow.Properties.NativeWindowHandle.Value), Is.True,
                                "Docked child window is not parented inside mRemoteNG MainWindow");
                }
            });

            AssertNoCrash("after launcher->child external tool integration");
        }

        [Test]
        [Issues("#260")]
        public void FirefoxWithDedicatedProfileAndKioskModeIsDockedAndStaysOpen()
        {
            if (FirefoxPath is null)
                Assert.Inconclusive("Mozilla Firefox is not installed on this machine.");

            string log = ClickToolAndObserve(FirefoxTool, watchAliveSeconds: 8);
            IntPtr dockedHandle = ParseDockedHandle(log);

            Assert.Multiple(() =>
            {
                Assert.That(Directory.Exists(ResolvedFirefoxProfilePath), Is.True,
                            $"Firefox did not create profile folder '{ResolvedFirefoxProfilePath}' via %LOCALAPPDATA%");
                Assert.That(log, Does.Not.Contain(DisposedError), "InterfaceControl was disposed when Firefox launcher exited");
                Assert.That(log, Does.Not.Contain("Connection failed"), "Firefox integration logged Connection failed");
                Assert.That(log, Does.Contain(Docked), "Firefox window was not docked");
                Assert.That(log, Does.Not.Contain(NotDockable));
                Assert.That(dockedHandle, Is.Not.EqualTo(IntPtr.Zero), "Firefox docked handle was zero");
                if (dockedHandle != IntPtr.Zero)
                {
                    Assert.That(IsWindow(dockedHandle), Is.True, "Firefox window closed immediately after popping up");
                    Assert.That(HasAncestorWindow(dockedHandle, MainWindow.Properties.NativeWindowHandle.Value), Is.True,
                                "Firefox window is not parented inside mRemoteNG MainWindow");
                    if (GetWindowRect(dockedHandle, out RECT ffRect) &&
                        GetWindowRect(MainWindow.Properties.NativeWindowHandle.Value, out RECT mainRect))
                    {
                        int style = GetWindowLong(dockedHandle, -16);
                        int ffWidth = ffRect.Right - ffRect.Left;
                        int mainWidth = mainRect.Right - mainRect.Left;
                        TestContext.Out.WriteLine(
                            $"Firefox HWND=0x{dockedHandle.ToInt64():X} style=0x{style:X8} rect=({ffRect.Left},{ffRect.Top})-({ffRect.Right},{ffRect.Bottom}) " +
                            $"mainRect=({mainRect.Left},{mainRect.Top})-({mainRect.Right},{mainRect.Bottom})");
                        Assert.That(ffWidth, Is.LessThanOrEqualTo(mainWidth),
                                    "Docked Firefox --kiosk window stayed monitor-sized instead of fitting inside the mRemoteNG panel");
                    }
                }
            });

            AssertNoCrash("after Firefox kiosk external tool integration");
        }

        private string ClickToolAndObserve(string toolName, int watchAliveSeconds)
        {
            AnswerExpectedPrompts(TimeSpan.FromSeconds(3));
            AutomationElement toolbar = UiWait.FindRequired(MainWindow, cf => cf.ByAutomationId("_externalToolsToolStrip"), "External Tools toolbar");
            AutomationElement button = UiWait.FindRequired(toolbar, cf => cf.ByName(toolName), $"toolbar button '{toolName}'");
            button.Patterns.Invoke.Pattern.Invoke();

            string log = "";
            UiWait.Happened(() =>
            {
                log = Deployment.ReadAppLog() ?? "";
                return log.Contains(NotDockable, StringComparison.Ordinal)
                    || log.Contains(Docked, StringComparison.Ordinal)
                    || log.Contains("Connection failed", StringComparison.Ordinal);
            }, TimeSpan.FromSeconds(35));

            UiWait.Happened(() => false, TimeSpan.FromSeconds(watchAliveSeconds));
            log = Deployment.ReadAppLog() ?? "";
            UiWait.Settle(MainWindow);
            AnswerExpectedPrompts(TimeSpan.FromSeconds(2));

            IntPtr handle = ParseDockedHandle(log);
            if (handle != IntPtr.Zero)
            {
                _ = GetWindowThreadProcessId(handle, out uint ownerPid);
                if (ownerPid != 0)
                    _startedPids.Add((int)ownerPid);
            }

            SaveEvidence(toolName, log);

            foreach (string line in log.Split('\n'))
            {
                if (line.Contains("Attempting to start", StringComparison.Ordinal)
                    || line.Contains(NotDockable, StringComparison.Ordinal)
                    || line.Contains("Int App", StringComparison.Ordinal)
                    || line.Contains("Internal Program", StringComparison.Ordinal)
                    || line.Contains("Tracking process", StringComparison.Ordinal)
                    || line.Contains("Connection failed", StringComparison.Ordinal)
                    || line.Contains(DisposedError, StringComparison.Ordinal)
                    || line.Contains("Event Connection", StringComparison.Ordinal))
                {
                    TestContext.Out.WriteLine(line.TrimEnd());
                }
            }

            return log;
        }

        private void SaveEvidence(string toolName, string log)
        {
            try
            {
                string evidenceDir = Path.Combine(Path.GetDirectoryName(Deployment.Directory)!, "_evidence", TestContext.CurrentContext.Test.Name);
                Directory.CreateDirectory(evidenceDir);
                string shotPath = Path.Combine(evidenceDir, $"{toolName}.png");
                FlaUI.Core.Capturing.Capture.Element(MainWindow).ToFile(shotPath);
                File.WriteAllText(Path.Combine(evidenceDir, $"{toolName}.log"), log);
                TestContext.AddTestAttachment(shotPath, $"{toolName} main window capture");
            }
            catch (IOException ex)
            {
                TestContext.Out.WriteLine($"Evidence capture note: {ex.Message}");
            }
            catch (ExternalException ex)
            {
                TestContext.Out.WriteLine($"Evidence capture note: {ex.Message}");
            }
        }

        private static IntPtr ParseDockedHandle(string log)
        {
            // Matches "Int App Handle: 12345" or localized equivalent ending in digits
            Match match = Regex.Match(
                log,
                @"(?:Int App Handle|Internal Program Handle):\s*(?<handle>\d+)",
                RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture,
                TimeSpan.FromSeconds(1));
            if (match.Success && long.TryParse(match.Groups["handle"].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out long val))
                return new IntPtr(val);
            return IntPtr.Zero;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        private static bool HasAncestorWindow(IntPtr hWnd, IntPtr expectedAncestor)
        {
            const uint GaParent = 1;
            IntPtr current = hWnd;
            for (int depth = 0; depth < 16 && current != IntPtr.Zero; depth++)
            {
                current = GetAncestor(current, GaParent);
                if (current == expectedAncestor)
                    return true;
            }
            return false;
        }

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool IsWindow(IntPtr hWnd);

        [DllImport("user32.dll", ExactSpelling = true)]
        private static extern IntPtr GetAncestor(IntPtr hwnd, uint gaFlags);

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

        [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern int GetWindowLong(IntPtr hWnd, int nIndex);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);
    }
}
