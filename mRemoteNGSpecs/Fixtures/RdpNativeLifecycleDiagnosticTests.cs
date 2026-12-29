using System;
using System.Drawing;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Linq.Expressions;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using mRemoteNG.App;
using mRemoteNG.Connection;
using mRemoteNG.Connection.Protocol;
using mRemoteNG.Connection.Protocol.RDP;
using mRemoteNGSpecs.Support;
using NUnit.Framework;

namespace mRemoteNGSpecs.Fixtures;

[TestFixture, NonParallelizable, Apartment(ApartmentState.STA)]
public class RdpNativeLifecycleDiagnosticTests
{
    [DllImport("user32.dll")]
    private static extern uint GetGuiResources(IntPtr process, uint flags);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr FindWindow(string className, string title);
    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr window, out uint process);
    [DllImport("user32.dll")]
    private static extern IntPtr GetDlgItem(IntPtr window, int id);
    [DllImport("user32.dll")]
    private static extern IntPtr SendMessage(IntPtr window, uint message, IntPtr wParam, IntPtr lParam);
    private sealed class NativeProtocol : RdpProtocol11
    {
        public AxHost Host => Control as AxHost ?? throw new InvalidOperationException("The RDP ActiveX host is unavailable.");
        public void DetachProtocolEvents() => RemoveEventHandlers();
    }

    // Keep every ActiveX operation on the form's owner thread, including after each wait.
    // The test pumps messages as in MicrosoftRdpControl, so the certificate timer and COM events run.
    private static void PumpFor(int milliseconds)
    {
        long end = Environment.TickCount64 + milliseconds;
        while (Environment.TickCount64 < end)
        {
            Application.DoEvents();
            Thread.Sleep(20);
        }
    }

    private static void RequireEvent(Task signal, int timeoutSeconds, string phase)
    {
        long end = Environment.TickCount64 + timeoutSeconds * 1000L;
        while (!signal.IsCompleted && Environment.TickCount64 < end)
            PumpFor(20);
        Assert.That(signal.IsCompletedSuccessfully, Is.True, phase + " event did not complete");
    }

    [TestCase(false)]
    [TestCase(true)]
    public void CompareImmediateAndCompletedNativeDisconnectWithoutUiAutomation(bool waitForDisconnect)
    {
        Assert.That(LabTargets.WindowsPassword, Is.Not.Empty);
        string evidence = Path.Combine(AppContext.BaseDirectory, "_uiscenarios", "_evidence",
            $"native-disconnect-wait-{waitForDisconnect}");
        Directory.CreateDirectory(evidence);
        using Form pump = new() { Width = 1100, Height = 750, StartPosition = FormStartPosition.Manual,
            Location = new Point(30, 30), Text = "RDP native lifecycle diagnostic" };
        Exception? failure = null;
        using System.Windows.Forms.Timer certificatePrompt = new() { Interval = 300 };
        certificatePrompt.Tick += (_, _) =>
        {
            IntPtr dialog = FindWindow("#32770", "Remote Desktop Connection");
            if (dialog != IntPtr.Zero && GetWindowThreadProcessId(dialog, out uint owner) != 0 &&
                owner == Environment.ProcessId)
            {
                string certificateName = Win32Dialogs.TextOf(GetDlgItem(dialog, 13456));
                IntPtr yes = GetDlgItem(dialog, 14004);
                if (yes != IntPtr.Zero && certificateName.Length > 0 &&
                    string.Equals(certificateName, LabTargets.WindowsTargetName, StringComparison.Ordinal))
                    SendMessage(yes, 0x00F5, IntPtr.Zero, IntPtr.Zero);
            }
        };
        certificatePrompt.Start();
        pump.Shown += (_, _) =>
        {
            int ownerThread = Environment.CurrentManagedThreadId;
            try
            {
                for (int cycle = 1; cycle <= 3; cycle++)
                {
                    Assert.That(Thread.CurrentThread.GetApartmentState(), Is.EqualTo(ApartmentState.STA));
                    using NativeProtocol protocol = new();
                    ConnectionInfo info = new() { Name = "native-lifecycle", Hostname = LabTargets.WindowsTargetHost,
                        Port = LabTargets.Rdp, Protocol = ProtocolType.RDP, Username = LabTargets.WindowsUser,
                        Password = LabTargets.WindowsPassword, Domain = LabTargets.WindowsTargetName,
                        RdpVersion = RdpVersion.Rdc11 };
                    using InterfaceControl parent = new(pump, protocol, info) { Dock = DockStyle.Fill };
                    protocol.InterfaceControl = parent;
                    Assert.That(protocol.Initialize(), Is.True);
                    AxHost host = protocol.Host;
                    var login = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                    var disconnected = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                    EventHandler loggedIn = (_, _) => login.TrySetResult();
                    var loginEvent = host.GetType().GetEvent("OnLoginComplete")!;
                    var endEvent = host.GetType().GetEvent("OnDisconnected")!;
                    var parameters = endEvent.EventHandlerType!.GetMethod("Invoke")!.GetParameters()
                        .Select(parameter => Expression.Parameter(parameter.ParameterType, parameter.Name)).ToArray();
                    Action onDisconnected = () => disconnected.TrySetResult();
                    Delegate endHandler = Expression.Lambda(endEvent.EventHandlerType,
                        Expression.Invoke(Expression.Constant(onDisconnected)), parameters).Compile();
                    loginEvent.AddEventHandler(host, loggedIn);
                    endEvent.AddEventHandler(host, endHandler);
                    dynamic native = host.GetOcx()!;
                    Assert.That(protocol.Connect(), Is.True);
                    PumpFor(3000);
                    using (Bitmap pending = new(pump.Width, pump.Height))
                    {
                        using Graphics graphics = Graphics.FromImage(pending);
                        graphics.CopyFromScreen(pump.Location, Point.Empty, pending.Size);
                        pending.Save(Path.Combine(evidence, $"connecting-{cycle}.png"));
                    }
                    TestContext.Out.WriteLine($"before login wait: connected={native.Connected}, login={login.Task.IsCompleted}, disconnected={disconnected.Task.IsCompleted}");
                    RequireEvent(login.Task, 60, "login");
                    PumpFor(2000);
                    using (Bitmap desktop = new(pump.Width, pump.Height))
                    {
                        using Graphics graphics = Graphics.FromImage(desktop);
                        graphics.CopyFromScreen(pump.Location, Point.Empty, desktop.Size);
                        desktop.Save(Path.Combine(evidence, $"desktop-{cycle}.png"));
                    }
                    Assert.That(Environment.CurrentManagedThreadId, Is.EqualTo(ownerThread));
                    protocol.DetachProtocolEvents();
                    Assert.That(Thread.CurrentThread.GetApartmentState(), Is.EqualTo(ApartmentState.STA));
                    native.Disconnect();
                    if (waitForDisconnect) RequireEvent(disconnected.Task, 20, "disconnect");
                    loginEvent.RemoveEventHandler(host, loggedIn);
                    endEvent.RemoveEventHandler(host, endHandler);
                    parent.Dispose();
                    PumpFor(10000);
                    using var process = Process.GetCurrentProcess();
                    TestContext.Out.WriteLine($"cycle={cycle}, waited={waitForDisconnect}, nativeEvent={disconnected.Task.IsCompleted}, handles={process.HandleCount}, gdi={GetGuiResources(process.Handle, 0)}");
                    foreach (var message in Runtime.MessageCollector.Messages.Where(x => x.Text.Contains("native references", StringComparison.Ordinal)))
                        TestContext.Out.WriteLine(message.Text);
                    Runtime.MessageCollector.ClearMessages();
                }
            }
            catch (Exception ex) { failure = ex; }
            finally { pump.Close(); }
        };
        Application.Run(pump);
        if (failure != null) System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(failure).Throw();
    }
}
