using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Text.Json;
using System.Windows.Forms;
using mRemoteNG.App;
using mRemoteNG.Themes;
using mRemoteNG.UI;
using mRemoteNG.UI.Forms;
using mRemoteNG.UI.Forms.OptionsPages;
using mRemoteNG.UI.TaskDialog;
using mRemoteNG.UI.Window;
using NUnit.Framework;

namespace mRemoteNGSpecs.Fixtures;

public partial class FormGalleryAuditTests
{
    private const int Repetitions = 100;

    [DllImport("user32.dll")]
    private static extern uint GetGuiResources(IntPtr process, uint flags);

    [DllImport("imm32.dll")]
    private static extern bool ImmDisableIME(uint threadId);

    private sealed record Resources(uint Gdi, uint User, int Handles, long PrivateBytes)
    {
        public static Resources Read()
        {
            using var process = Process.GetCurrentProcess();
            var gdi = GetGuiResources(process.Handle, 0);
            var user = GetGuiResources(process.Handle, 1);
            Assert.That(gdi, Is.Positive, "GDI counters unavailable");
            Assert.That(user, Is.Positive, "USER counters unavailable");
            return new Resources(gdi, user, process.HandleCount, process.PrivateMemorySize64);
        }
    }

    private static IEnumerable<TestCaseData> RetentionCases()
    {
        foreach (var type in typeof(FrmOptions).Assembly.GetTypes()
                     .Where(t => !t.IsAbstract && t != typeof(ResponsiveForm) && t != typeof(BaseWindow)
                                 && t != typeof(OptionsPage) && t != typeof(FrmMain)
                                 && (typeof(Form).IsAssignableFrom(t) || typeof(OptionsPage).IsAssignableFrom(t)))
                     .OrderBy(t => t.FullName, StringComparer.Ordinal))
            yield return new TestCaseData(type).SetName("Retention_" + type.Name);
    }

    // Run each case on an isolated desktop. FrmMain requires the real startup path below.
    [TestCaseSource(nameof(RetentionCases)), Explicit, Category("WindowRetention")]
    public void RepeatedWindowLifetime(Type type)
    {
        // On private desktops Windows waits for the unavailable input service on every focus.
        // Opt in only on a dedicated test thread that never accepts text.
        if (string.Equals(Environment.GetEnvironmentVariable("MRNG_PRIVATE_DESKTOP_NO_IME"), "1", StringComparison.Ordinal))
            Assert.That(ImmDisableIME(0), Is.True, "Cannot isolate the test thread input method");
        using var dpi = new DpiScope();
        _directory = Path.Combine(AppContext.BaseDirectory, "_uiscenarios", "_evidence", "Retention-" + type.Name);
        Directory.CreateDirectory(_directory);
        var previous = Runtime.WindowList;
        Runtime.WindowList = new WindowList();
        try
        {
            _container.AddChild(_connection);
            MeasureLifetime(type.Name, _ => ShowOnce(type));
        }
        finally
        {
            Runtime.WindowList = previous;
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private WeakReference ShowOnce(Type type)
    {
        using var control = (Control)Create(type);
        using var host = control as Form ?? new Form { ClientSize = new Size(800, 540) };
        if (control is OptionsPage page)
        {
            page.ApplyLanguage();
            page.LoadSettings();
            AdaptiveLayout.Prepare(page);
            page.Dock = DockStyle.Fill;
            host.Controls.Add(page);
        }
        if (control is frmTaskDialog dialog)
        {
            dialog.Width = CTaskDialog.EmulatedFormWidth;
            dialog.Content = "Synthetic close confirmation";
            dialog.BuildForm();
        }
        host.ShowInTaskbar = false;
        host.Show();
        Application.DoEvents();
        host.Refresh();
        var reference = new WeakReference(control);
        host.Close();
        return reference;
    }

    [Test, Explicit, Category("WindowRetention")]
    public void AlternateOpticalGlassAndFontSize()
    {
        var manager = ThemeManager.getInstance();
        var saved = manager.ActiveTheme;
        string? savedName = mRemoteNG.Properties.OptionsThemePage.Default.ThemeName;
        var light = manager.LoadThemes().Single(t => string.Equals(t.Name, OsAppTheme.LightThemeName, StringComparison.Ordinal));
        var dark = manager.LoadThemes().Single(t => string.Equals(t.Name, OsAppTheme.DarkThemeName, StringComparison.Ordinal));
        using var small = new Font("Segoe UI", 8f);
        using var large = new Font("Segoe UI", 24f);
        using var host = new Form { ClientSize = new Size(800, 540), ShowInTaskbar = false };
        using var page = new ThemePage { Dock = DockStyle.Fill };
        host.Controls.Add(page);
        page.LoadSettings();
        host.Show();
        try
        {
            MeasureLifetime("OpticalGlass", i =>
            {
                var theme = i % 2 == 0 ? dark : light;
                var font = i % 2 == 0 ? large : small;
                manager.ActiveTheme = theme;
                InterfaceFont.Apply(host, font);
                Application.DoEvents();
                host.Refresh();
                Assert.That(manager.ActiveTheme.Name, Is.EqualTo(theme.Name));
                Assert.That(page.Font.SizeInPoints, Is.EqualTo(font.SizeInPoints).Within(0.05f));
                return null;
            });
        }
        finally
        {
            manager.ActiveTheme = saved;
            mRemoteNG.Properties.OptionsThemePage.Default.ThemeName = savedName;
        }
    }

    private static void MeasureLifetime(string name, Func<int, WeakReference?> cycle)
    {
        // Warm both the renderer and the measurement path before taking the baseline.
        // Query GUI counters only after a window has initialized the GUI subsystem.
        for (int i = 0; i < 6; i++)
        {
            cycle(i);
            Application.DoEvents();
            _ = Resources.Read();
        }
        Application.DoEvents();
        CollectForOwnershipTest();
        var start = Resources.Read();
        var samples = new List<Resources> { start };
        var roots = new List<WeakReference>();
        for (int i = 0; i < Repetitions; i++)
        {
            if (cycle(i) is { } reference) roots.Add(reference);
            Application.DoEvents();
            samples.Add(Resources.Read());
        }
        var end = samples[^1];
        CollectForOwnershipTest();
        var settled = Resources.Read();
        var alive = roots.Count(reference => reference.IsAlive);
        var folder = Path.Combine(AppContext.BaseDirectory, "_uiscenarios", "_evidence", "Retention-" + name);
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "resources.json"),
            JsonSerializer.Serialize(new { samples, settled, alive, tracked = roots.Count }));
        TestContext.Out.WriteLine($"{name} {start} -> {end} -> {settled}, alive={alive}");
        Assert.Multiple(() =>
        {
            Assert.That(alive, Is.Zero, "A disposed form or page is still reachable");
            Assert.That((long)end.Gdi - start.Gdi, Is.LessThanOrEqualTo(16), "GDI growth before collection");
            Assert.That((long)end.User - start.User, Is.LessThanOrEqualTo(16), "USER growth before collection");
            Assert.That(settled.Handles - start.Handles, Is.LessThanOrEqualTo(32), "Handle growth");
            Assert.That(settled.PrivateBytes - start.PrivateBytes, Is.LessThanOrEqualTo(32L * 1024 * 1024), "Private memory growth");
        });
    }

    private static void CollectForOwnershipTest()
    {
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        Application.DoEvents();
    }
}

[TestFixture, NonParallelizable, SupportedOSPlatform("windows")]
public class MainWindowRetentionTests : UiAcceptanceTestBase
{
    [Test, Explicit, Category("WindowRetention")]
    public void MainWindowExitsCleanlyOneHundredTimes()
    {
        for (int iteration = 1; iteration <= 100; iteration++)
        {
            using var process = Process.GetProcessById(Driver.Application.ProcessId);
            // Retain a handle across driver disposal so a missing exit code cannot pass.
            _ = process.Handle;
            if (iteration < 100)
                RestartApplication(clickCloseButton: true);
            else
                AssertExitedCleanly(CloseApplicationAndWaitForExit(clickCloseButton: true), "last application exit");
            Assert.That(process.WaitForExit(1000), Is.True, $"exit {iteration}");
            Assert.That(process.ExitCode, Is.Zero, $"exit {iteration}");
            TestContext.Out.WriteLine($"close {iteration} pid={process.Id} code={process.ExitCode}");
        }
    }
}
