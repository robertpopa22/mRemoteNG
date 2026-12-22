using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.Versioning;
using System.Security.Cryptography;
using FlaUI.Core.AutomationElements;
using FlaUI.Core.Capturing;
using FlaUI.Core.Definitions;
using mRemoteNG.Connection.Protocol;
using mRemoteNG.Connection.Protocol.VNC;
using mRemoteNGSpecs.Support;
using NUnit.Framework;

namespace mRemoteNGSpecs.Fixtures
{
    /// <summary>
    /// End-to-end UI and live wire verification for UltraVNC MS-Logon (upstream #444):
    /// 1. Configuration property grid exposes 'Authentication mode', showing 'Username' and
    ///    'Domain' when set to 'Windows' and hiding them when set to 'VNC'.
    /// 2. Live connection against an UltraVNC 1.8.3.4+ server configured for MS-Logon negotiates
    ///    MS-Logon IV (0x77), authenticates the Windows user, opens the desktop session tab,
    ///    and cleanly rejects invalid credentials without crashing or looping.
    /// </summary>
    [TestFixture]
    [NonParallelizable]
    [SupportedOSPlatform("windows")]
    public class VncMsLogonAcceptanceTests : UiAcceptanceTestBase
    {
        private const string WinConnName = "uvnc-mslogon-ok";
        private const string ClassicConnName = "uvnc-classic-mode";
        private const string BadCredConnName = "uvnc-mslogon-badpw";

        private static string UltraVncHost =>
            Environment.GetEnvironmentVariable("MRNG_LAB_UVNC_HOST") is { Length: > 0 } h ? h : "127.0.0.1";

        private static int UltraVncPort =>
            int.TryParse(Environment.GetEnvironmentVariable("MRNG_LAB_UVNC_PORT"), out int p) && p > 0 ? p : 5925;

        private static string UltraVncDomain =>
            Environment.GetEnvironmentVariable("MRNG_LAB_UVNC_DOMAIN") is { Length: > 0 } d ? d : Environment.MachineName;

        protected override void SeedSettings()
        {
            var seeder = new ConnectionsSeeder();
            seeder.Add(
                WinConnName,
                UltraVncHost,
                ProtocolType.VNC,
                UltraVncPort,
                LabTargets.WindowsUser,
                LabTargets.WindowsPassword,
                UltraVncDomain,
                c =>
                {
                    c.VNCAuthMode = ProtocolVNC.AuthMode.AuthWin;
                    c.VNCViewOnly = true;
                });

            seeder.Add(
                ClassicConnName,
                UltraVncHost,
                ProtocolType.VNC,
                UltraVncPort,
                username: "",
                password: "",
                domain: "",
                c =>
                {
                    c.VNCAuthMode = ProtocolVNC.AuthMode.AuthVNC;
                    c.VNCViewOnly = true;
                });

            // Use a non-existent probe username so testing wrong-credential rejection
            // never increments the failed-logon counter of a real account in the guest.
            seeder.Add(
                BadCredConnName,
                UltraVncHost,
                ProtocolType.VNC,
                UltraVncPort,
                "mrng-nonexistent-uvnc-probe",
                "WrongPass#2026!",
                ".",
                c =>
                {
                    c.VNCAuthMode = ProtocolVNC.AuthMode.AuthWin;
                    c.VNCViewOnly = true;
                });

            Deployment.WriteConnectionsFile(seeder.Build());
        }

        [Test]
        [Issues("#444")]
        public void VncConfigurationGridTogglesUsernameAndDomainByAuthenticationMode()
        {
            string evidenceDir = Path.Combine(AppContext.BaseDirectory, "_uiscenarios", "_evidence", "vnc-mslogon");
            Directory.CreateDirectory(evidenceDir);

            if (MainWindow.Patterns.Window.IsSupported)
            {
                MainWindow.Patterns.Window.Pattern.SetWindowVisualState(WindowVisualState.Maximized);
                UiWait.Settle(MainWindow);
            }

            AutomationElement tree = UiWait.FindRequired(MainWindow, cf => cf.ByAutomationId("ConnectionTree"), "connection tree");
            SelectSingleTreeRow(tree, WinConnName);

            AutomationElement pGrid = UiWait.FindRequired(MainWindow, cf => cf.ByAutomationId("_pGrid"), "Config PropertyGrid");
            string[] winRows = ReadPropertyGridRowNames(pGrid);
            Capture.Element(pGrid).ToFile(Path.Combine(evidenceDir, "config-grid-windows-mode.png"));

            Assert.That(winRows, Does.Contain("Authentication mode"), "VNC connection must expose 'Authentication mode'");
            Assert.That(winRows, Does.Contain("Username"), "Windows auth mode must expose 'Username'");
            Assert.That(winRows, Does.Contain("Domain"), "Windows auth mode must expose 'Domain'");

            SelectSingleTreeRow(tree, ClassicConnName);
            string[] vncRows = ReadPropertyGridRowNames(pGrid);
            Capture.Element(pGrid).ToFile(Path.Combine(evidenceDir, "config-grid-vnc-mode.png"));

            Assert.That(vncRows, Does.Contain("Authentication mode"), "VNC connection must still expose 'Authentication mode' in VNC mode");
            Assert.That(vncRows, Does.Not.Contain("Username"), "Standard VNC auth mode must hide 'Username'");
            Assert.That(vncRows, Does.Not.Contain("Domain"), "Standard VNC auth mode must hide 'Domain'");

            File.WriteAllLines(
                Path.Combine(evidenceDir, "config-grid-rows.txt"),
                [
                    "=== Windows mode ===",
                    .. winRows,
                    "=== VNC mode ===",
                    .. vncRows,
                ]);

            AssertNoCrash("after inspecting VNC Authentication mode rows in Config panel");
        }

        [Test]
        [Issues("#444")]
        public void UltraVncMsLogonIVAuthenticatesLiveDesktopAndRejectsInvalidCredentials()
        {
            if (string.IsNullOrEmpty(LabTargets.WindowsPassword))
                Assert.Ignore("MRNG_LAB_WINDOWS_PASSWORD is not visible to the isolated lab battery process.");

            if (!LabTargets.IsReachable(UltraVncHost, UltraVncPort, 3000))
                Assert.Ignore($"UltraVNC MS-Logon target {LabTargets.Describe(UltraVncHost, UltraVncPort)} is not reachable.");

            string evidenceDir = Path.Combine(AppContext.BaseDirectory, "_uiscenarios", "_evidence", "vnc-mslogon");
            Directory.CreateDirectory(evidenceDir);

            if (MainWindow.Patterns.Window.IsSupported)
            {
                MainWindow.Patterns.Window.Pattern.SetWindowVisualState(WindowVisualState.Maximized);
                UiWait.Settle(MainWindow);
            }

            AutomationElement tree = UiWait.FindRequired(MainWindow, cf => cf.ByAutomationId("ConnectionTree"), "connection tree");
            AutomationElement okRow = UiWait.FindRequired(
                tree,
                cf => cf.ByName(WinConnName).And(cf.ByControlType(ControlType.ListItem)),
                WinConnName);

            Win32Mouse.DoubleClick(okRow);

            UiWait.Until(() =>
            {
                string log = Deployment.ReadAppLog() ?? string.Empty;
                return log.Contains("Protocol Event Connected", StringComparison.Ordinal) ||
                       log.Contains($"Connection to \"{UltraVncHost}\" via \"VNC\" established", StringComparison.Ordinal);
            }, "live UltraVNC MS-Logon IV session to report connected", TimeSpan.FromSeconds(25));

            // Allow initial VNC framebuffer update rectangles to paint in the tab.
            System.Threading.Thread.Sleep(2000);
            string connectedShot = Path.Combine(evidenceDir, "live-session-mslogon4.png");
            Capture.Element(MainWindow).ToFile(connectedShot);
            TestContext.AddTestAttachment(connectedShot, "Live VNC tab authenticated via UltraVNC MS-Logon IV");

            string logAfterConnect = Deployment.ReadAppLog() ?? string.Empty;
            Assert.That(logAfterConnect, Does.Not.Contain("VNC authentication failed"));
            Assert.That(
                logAfterConnect,
                Does.Contain("used UltraVNC MS-Logon without an SSH tunnel"),
                "Expected transport security notice when MS-Logon runs without an SSH tunnel");
            AssertNoCrash("after live UltraVNC MS-Logon IV connection");

            // Now verify invalid Windows credentials fail cleanly without crashing.
            AutomationElement badRow = UiWait.FindRequired(
                tree,
                cf => cf.ByName(BadCredConnName).And(cf.ByControlType(ControlType.ListItem)),
                BadCredConnName);
            Win32Mouse.DoubleClick(badRow);

            UiWait.Until(() =>
            {
                string log = Deployment.ReadAppLog() ?? string.Empty;
                return log.Contains("VNC authentication failed", StringComparison.Ordinal);
            }, "invalid UltraVNC MS-Logon credentials to be rejected cleanly", TimeSpan.FromSeconds(20));

            string rejectedShot = Path.Combine(evidenceDir, "rejected-bad-credentials.png");
            Capture.Element(MainWindow).ToFile(rejectedShot);
            TestContext.AddTestAttachment(rejectedShot, "Clean rejection of invalid UltraVNC MS-Logon credentials");

            string finalLog = Deployment.ReadAppLog() ?? string.Empty;
            File.WriteAllText(Path.Combine(evidenceDir, "app-log.txt"), finalLog);
            AssertNoCrash("after rejected UltraVNC MS-Logon attempt");

            // Also verify MS-Logon III (0x76, X25519 + SHA-256 + BCrypt DES-CBC) live wire
            // interoperability against the same native UltraVNC 1.8.3.4 server when 0x76 is selected.
            string ms3Summary = VerifyLiveMsLogonIIIAgainstNativeServer();
            File.WriteAllText(Path.Combine(evidenceDir, "mslogon-iii-native.txt"), ms3Summary);
            TestContext.Out.WriteLine(ms3Summary);
        }

        private static string VerifyLiveMsLogonIIIAgainstNativeServer()
        {
            UltraVncMsLogonAuthenticator.BuildCredentialBuffers(
                UltraVncDomain,
                LabTargets.WindowsUser,
                LabTargets.WindowsPassword,
                ansiEncoding: null,
                out byte[] user256,
                out byte[] pass64);

            byte[] clientSk = new byte[32];
            try
            {
                RandomNumberGenerator.Fill(clientSk);
                using var tcp = new System.Net.Sockets.TcpClient { ReceiveTimeout = 5000, SendTimeout = 5000 };
                tcp.Connect(UltraVncHost, UltraVncPort);
                using System.Net.Sockets.NetworkStream stream = tcp.GetStream();

                int minor = UltraVncMsLogonAuthenticator.NegotiateProtocolVersion(stream);
                Assert.That(minor, Is.EqualTo(8));

                int count = stream.ReadByte();
                Assert.That(count, Is.GreaterThan(0));
                byte[] offered = new byte[count];
                stream.ReadExactly(offered);
                Assert.That(offered, Does.Contain(UltraVncMsLogonAuthenticator.SecurityTypeMsLogonIII));

                stream.WriteByte(UltraVncMsLogonAuthenticator.SecurityTypeMsLogonIII);
                stream.Flush();

                byte[] serverPk = new byte[32];
                stream.ReadExactly(serverPk);

                byte[] payload = UltraVncMsLogonAuthenticator.BuildMsLogonIIIClientPayload(serverPk, clientSk, user256, pass64);
                Assert.That(payload.Length, Is.EqualTo(352));
                stream.Write(payload);
                stream.Flush();

                Span<byte> resBytes = stackalloc byte[4];
                stream.ReadExactly(resBytes);
                uint authRes = BinaryPrimitives.ReadUInt32BigEndian(resBytes);
                Assert.That(authRes, Is.Zero, "Native UltraVNC server must accept MS-Logon III (0x76) payload");

                // Send ClientInit (shared=1) and read ServerInit header to prove full session readiness.
                stream.WriteByte(1);
                stream.Flush();
                byte[] srvInit = new byte[24];
                stream.ReadExactly(srvInit);
                ushort width = BinaryPrimitives.ReadUInt16BigEndian(srvInit.AsSpan(0, 2));
                ushort height = BinaryPrimitives.ReadUInt16BigEndian(srvInit.AsSpan(2, 2));
                uint nameLen = BinaryPrimitives.ReadUInt32BigEndian(srvInit.AsSpan(20, 4));
                byte[] nameBytes = new byte[Math.Min(nameLen, 256u)];
                stream.ReadExactly(nameBytes);
                string desktopName = System.Text.Encoding.UTF8.GetString(nameBytes);

                Assert.That(width, Is.GreaterThan(0));
                Assert.That(height, Is.GreaterThan(0));
                return $"MS-Logon III (0x76) native UltraVNC interoperability: AuthOK (0), ServerInit={width}x{height} '{desktopName}'";
            }
            finally
            {
                CryptographicOperations.ZeroMemory(clientSk);
                CryptographicOperations.ZeroMemory(user256);
                CryptographicOperations.ZeroMemory(pass64);
            }
        }

        private void SelectSingleTreeRow(AutomationElement tree, string connectionName)
        {
            AutomationElement row = UiWait.FindRequired(
                tree,
                cf => cf.ByName(connectionName).And(cf.ByControlType(ControlType.ListItem)),
                connectionName);

            AutomationElement target = row.FindFirstChild(cf => cf.ByControlType(ControlType.Text)) ?? row;
            Win32Mouse.LeftClick(target);
            UiWait.Settle(MainWindow);
            UiWait.Until(
                () => ReadPropertyGridRowNames(UiWait.FindRequired(MainWindow, cf => cf.ByAutomationId("_pGrid"), "Config PropertyGrid")).Length > 0,
                $"Config PropertyGrid to populate for {connectionName}",
                TimeSpan.FromSeconds(10));
        }

        private static string[] ReadPropertyGridRowNames(AutomationElement pGrid)
        {
            AutomationElement gridTable = UiWait.FindRequired(pGrid, cf => cf.ByControlType(ControlType.Table), "PropertyGrid table");
            AutomationElement[] categories = gridTable.FindAllChildren(cf => cf.ByControlType(ControlType.TreeItem));
            var rows = new List<string>();
            foreach (AutomationElement cat in categories)
            {
                foreach (AutomationElement item in cat.FindAllChildren(cf => cf.ByControlType(ControlType.TreeItem)))
                {
                    string name = (item.Name ?? string.Empty).Trim();
                    if (!string.IsNullOrEmpty(name))
                        rows.Add(name);
                }
            }
            return rows.ToArray();
        }
    }
}
