using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.Versioning;
using System.Text.RegularExpressions;
using System.Threading;
using FlaUI.Core.AutomationElements;
using FlaUI.Core.Input;
using mRemoteNG.Connection.Protocol;
using mRemoteNGSpecs.Support;
using NUnit.Framework;

namespace mRemoteNGSpecs.Fixtures
{
    /// <summary>
    /// #177: dragging the DockPanel splitter between the side panels and the RDP panel leaves a
    /// stale frame in one direction. The issue's own theory was written from source and says the
    /// splitter path never reaches the protocol; the source says otherwise (ConnectionTab.Resize
    /// is wired to RdpProtocol8.Resize, which debounces into UpdateSessionDisplaySettings). So
    /// this scenario is evidence first: it drags the splitter both ways against a real RDP
    /// server, keeps a screenshot of the panel after each drag, and reads the application's
    /// verbose log to see which resize calls actually ran for each direction and with what size.
    /// </summary>
    [TestFixture]
    [SupportedOSPlatform("windows")]
    [NonParallelizable]
    public class RdpSplitterRedrawAcceptanceTests : UiAcceptanceTestBase
    {
        private const string ConnectionName = "lab-windows-rdp";
        private const int DragDistance = 160;

        private string _evidenceDir = null!;

        protected override void SeedSettings()
        {
            ConnectionsSeeder seeder = new();
            // The Windows target, not xrdp: the dynamic-resolution path in RdpProtocol8+ runs only
            // after OnLoginComplete, which xrdp never raises (traced: every drag reached
            // DoResizeClient and was skipped with "login not complete"). Domain = the target's
            // own name, or the client qualifies the user with its own hostname.
            seeder.Add(ConnectionName, LabTargets.WindowsTargetHost, ProtocolType.RDP, LabTargets.Rdp,
                       LabTargets.WindowsUser, LabTargets.WindowsPassword, LabTargets.WindowsTargetName);
            Deployment.WriteConnectionsFile(seeder.Build());
            Deployment.WriteSettings(new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["ConfirmCloseConnection"] = "1",
            });

            // DevLog writes mRemoteNG-verbose.log next to the executable when this marker exists;
            // that is where RdpProtocol8 records every Resize/Reconnect decision it makes.
            File.WriteAllText(Path.Combine(Deployment.Directory, "verbose.log.enable"), string.Empty);

            // Outside the scenario directory, which is deleted on success: the screenshots are
            // the point of this scenario whichever way the assertion goes.
            _evidenceDir = Path.Combine(AppContext.BaseDirectory, "_uiscenarios", "_evidence",
                                        TestContext.CurrentContext.Test.MethodName ?? "splitter");
            Directory.CreateDirectory(_evidenceDir);
        }

        private static void SkipUnlessReachable(string host, int port)
        {
            try
            {
                using System.Net.Sockets.TcpClient probe = new();
                if (!probe.ConnectAsync(host, port).Wait(TimeSpan.FromSeconds(3)))
                    Assert.Ignore($"lab RDP target {host}:{port} did not answer.");
            }
            catch (Exception ex)
            {
                Assert.Ignore($"lab RDP target {host}:{port} is not reachable: {ex.GetType().Name}");
            }
        }

        private int TabCount() =>
            MainWindow.FindAllDescendants(cf => cf.ByControlType(FlaUI.Core.Definitions.ControlType.TabItem))
                      .Count(t =>
                      {
                          try { return (t.Name ?? "").Contains(ConnectionName, StringComparison.OrdinalIgnoreCase); }
                          catch (Exception) { return false; }
                      });

        private AutomationElement Row(string name)
        {
            AutomationElement tree = UiWait.FindRequired(
                MainWindow, cf => cf.ByAutomationId("ConnectionTree"), "connection tree");
            return tree.FindAllDescendants(cf => cf.ByControlType(FlaUI.Core.Definitions.ControlType.ListItem))
                       .First(e =>
                       {
                           try { return (e.Name ?? "").Contains(name, StringComparison.OrdinalIgnoreCase); }
                           catch (Exception) { return false; }
                       });
        }

        private int CountInLog(string phrase)
        {
            string? log = Deployment.ReadAppLog();
            if (log is null) return 0;
            int count = 0, at = log.IndexOf(phrase, StringComparison.Ordinal);
            while (at >= 0)
            {
                count++;
                at = log.IndexOf(phrase, at + phrase.Length, StringComparison.Ordinal);
            }
            return count;
        }

        private string VerboseLog()
        {
            string path = Path.Combine(Deployment.Directory, "mRemoteNG-verbose.log");
            if (!File.Exists(path)) return string.Empty;
            using FileStream stream = new(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            using StreamReader reader = new(stream);
            return reader.ReadToEnd();
        }

        /// <summary>The splitter sits on the right edge of the docked connection tree window.</summary>
        private Point SplitterGrip()
        {
            AutomationElement treeWindow = UiWait.FindRequired(
                MainWindow, cf => cf.ByAutomationId("ConnectionTreeWindow"), "connection tree window");
            Rectangle bounds = treeWindow.BoundingRectangle;
            return new Point(bounds.Right + 2, bounds.Y + bounds.Height / 2);
        }

        /// <summary>A real drag: press, move in steps so the splitter tracks, release.</summary>
        private static void Drag(Point from, int dx)
        {
            Mouse.MoveTo(from);
            Wait.UntilInputIsProcessed();
            Mouse.Down(MouseButton.Left);
            Wait.UntilInputIsProcessed();
            int steps = 8;
            for (int i = 1; i <= steps; i++)
            {
                Mouse.MoveTo(new Point(from.X + dx * i / steps, from.Y));
                Thread.Sleep(30);
            }
            Wait.UntilInputIsProcessed();
            Mouse.Up(MouseButton.Left);
            Wait.UntilInputIsProcessed();
        }

        private void Snapshot(string name)
        {
            string path = Path.Combine(_evidenceDir, name);
            FlaUI.Core.Capturing.Capture.Element(MainWindow).ToFile(path);
            TestContext.AddTestAttachment(path, name);
        }

        [Test]
        [Issues("#177")]
        public void DraggingTheSplitterEitherWayResizesTheRdpSession()
        {
            SkipUnlessReachable(LabTargets.WindowsTargetHost, LabTargets.Rdp);
            Assert.That(LabTargets.WindowsPassword, Is.Not.Empty, "MRNG_LAB_WINDOWS_PASSWORD is not visible to the battery process");

            Win32Mouse.DoubleClick(Row(ConnectionName));
            UiWait.Settle(MainWindow);
            AnswerExpectedPrompts(TimeSpan.FromSeconds(20));
            UiWait.Until(() => CountInLog("established by user") >= 1, "the RDP session to connect", TimeSpan.FromSeconds(90));
            AnswerExpectedPrompts(TimeSpan.FromSeconds(5));
            // A Windows logon takes a while to reach the desktop; the resize path waits for it.
            UiWait.Until(() => CountInLog("phase=login_complete") >= 1,
                         "the RDP logon to complete", TimeSpan.FromSeconds(90));
            Thread.Sleep(TimeSpan.FromSeconds(5));
            Snapshot("0-connected.png");

            // The lab's Windows target currently replaces this session moments after logon
            // (RDP disconnect reason 3, extended 5 -- "another connection was made"), a target
            // provisioning problem unrelated to #177. When that happens there is no live session
            // to drag against, so the run proves nothing: say so instead of failing. The xrdp
            // target cannot exercise this path either -- it never raises OnLoginComplete, so the
            // resize handler skips with "login not complete" -- which is why this needs Windows.
            if (CountInLog("closed by user") >= 1 || TabCount() == 0)
                Assert.Ignore("the lab RDP session dropped before the splitter could be dragged "
                              + "(target replaced the session); nothing to measure here.");

            int resizesBefore = ResizeCalls(VerboseLog()).Count;
            TestContext.Out.WriteLine($"resize calls before any drag: {resizesBefore}");

            // Four drags: tree wider (RDP panel shrinks), back (grows), tree narrower (RDP grows),
            // back (shrinks). Each direction is therefore exercised twice, from different starts.
            (string Name, int Dx)[] drags =
            [
                ("1-rdp-shrinks", +DragDistance),
                ("2-rdp-grows", -DragDistance),
                ("3-rdp-grows-more", -DragDistance / 2),
                ("4-rdp-shrinks-back", +DragDistance / 2),
            ];

            List<string> observed = [];
            foreach ((string name, int dx) in drags)
            {
                Point grip = SplitterGrip();
                int treeWidthBefore = grip.X;
                int priorCalls = ResizeCalls(VerboseLog()).Count;
                Drag(grip, dx);
                Thread.Sleep(TimeSpan.FromSeconds(3));
                int treeWidthAfter = SplitterGrip().X;
                Snapshot($"{name}.png");

                List<(int W, int H)> calls = ResizeCalls(VerboseLog());
                string line = $"{name}: splitter x {treeWidthBefore} -> {treeWidthAfter}; resize calls so far: "
                              + string.Join(", ", calls.Select(c => $"{c.W}x{c.H}"));
                TestContext.Out.WriteLine(line);
                observed.Add(line);
                Assert.That(calls.Count, Is.GreaterThan(priorCalls), name + " did not trigger a resize");
                Assert.That(Math.Sign(treeWidthAfter - treeWidthBefore), Is.EqualTo(Math.Sign(dx)), name);
                if (priorCalls > 0)
                    Assert.That(Math.Sign(calls[^1].W - calls[priorCalls - 1].W), Is.EqualTo(-Math.Sign(dx)), name);
            }

            string verbose = VerboseLog();
            string resizeTrace = string.Join(Environment.NewLine,
                verbose.Split('\n').Where(l => l.Contains("Resize", StringComparison.Ordinal)
                                            || l.Contains("Reconnect", StringComparison.Ordinal)).TakeLast(60));
            TestContext.Out.WriteLine("--- verbose resize trace (tail) ---");
            TestContext.Out.WriteLine(resizeTrace);
            File.WriteAllText(Path.Combine(_evidenceDir, "resize-trace.txt"), verbose);

            List<(int W, int H)> all = ResizeCalls(verbose);
            Assert.That(all.Count - resizesBefore, Is.GreaterThanOrEqualTo(drags.Length),
                        "fewer session resizes than splitter drags — at least one drag never reached the RDP session:"
                        + Environment.NewLine + string.Join(Environment.NewLine, observed));

            // The last two drags moved the panel by the same amount in opposite directions, so the
            // last two resizes must differ in width: a stale second-to-last width means the
            // shrinking drag was resized to the growing drag's size, or not at all.
            List<(int W, int H)> after = all.Skip(resizesBefore).ToList();
            Assert.That(after[^1].W, Is.LessThan(after[^2].W),
                        "the shrinking drag did not produce a narrower session than the growing drag before it");
        }

        private static List<(int W, int H)> ResizeCalls(string verbose) =>
            Regex.Matches(verbose, @"Calling (?:Reconnect\((?<width>\d+), (?<height>\d+)\)|UpdateSessionDisplaySettings\((?<width>\d+), (?<height>\d+), scale \d+\))",
                 RegexOptions.ExplicitCapture | RegexOptions.CultureInvariant, TimeSpan.FromSeconds(2))
                 .Select(m => (int.Parse(m.Groups["width"].Value), int.Parse(m.Groups["height"].Value)))
                 .ToList();
    }
}
