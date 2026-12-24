using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using FlaUI.Core.AutomationElements;
using FlaUI.Core.Capturing;
using FlaUI.Core.Definitions;
using FlaUI.Core.Input;
using FlaUI.Core.WindowsAPI;
using mRemoteNGSpecs.Support;
using NUnit.Framework;
using Microsoft.Win32;

namespace mRemoteNGSpecs.Fixtures;

[TestFixture]
[NonParallelizable]
[SupportedOSPlatform("windows")]
public class VisualLayoutAuditAcceptanceTests : UiAcceptanceTestBase
{
    private const string PersonalizeKey = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
    private object? _originalWindowsTheme;
    private bool _changedWindowsTheme;
    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(IntPtr hwnd, IntPtr insertAfter, int x, int y, int width, int height, uint flags);
    [DllImport("user32.dll")]
    private static extern uint GetDpiForWindow(IntPtr hwnd);
    [DllImport("user32.dll")]
    private static extern IntPtr SetThreadDpiAwarenessContext(IntPtr context);

    private sealed class DpiScope : IDisposable
    {
        private readonly IntPtr _original = SetThreadDpiAwarenessContext(new IntPtr(-4));
        public void Dispose() => SetThreadDpiAwarenessContext(_original);
    }

    protected override void SeedSettings()
    {
        int windowsLight = (int)(TestContext.CurrentContext.Test.Arguments[0] ?? throw new InvalidOperationException("Missing Windows theme"));
        bool followWindows = (bool)(TestContext.CurrentContext.Test.Arguments[1] ?? throw new InvalidOperationException("Missing follow preference"));
        double fontSize = (double)(TestContext.CurrentContext.Test.Arguments[2] ?? throw new InvalidOperationException("Missing font size"));
        using var key = Registry.CurrentUser.CreateSubKey(PersonalizeKey);
        _originalWindowsTheme = key.GetValue("AppsUseLightTheme");
        key.SetValue("AppsUseLightTheme", windowsLight, RegistryValueKind.DWord);
        _changedWindowsTheme = true;
        Deployment.WriteConnectionsFile(new ConnectionsSeeder().Add("Synthetic connection", "127.0.0.1", mRemoteNG.Connection.Protocol.ProtocolType.RDP, 1).Build());
        var settings = new Dictionary<string, string>(StringComparer.Ordinal) { ["CheckForUpdatesAsked"] = "True", ["UIFontSize"] = fontSize.ToString(System.Globalization.CultureInfo.InvariantCulture) };
        if (!followWindows)
        {
            settings["FollowOsTheme"] = "False";
            settings["ThemeName"] = "vs2015Light";
        }
        Deployment.WriteSettings(settings);
    }

    [TearDown]
    public void RestoreLabWindowsTheme()
    {
        if (!_changedWindowsTheme) return;
        using var key = Registry.CurrentUser.CreateSubKey(PersonalizeKey);
        if (_originalWindowsTheme is null) key.DeleteValue("AppsUseLightTheme", false);
        else key.SetValue("AppsUseLightTheme", _originalWindowsTheme, RegistryValueKind.DWord);
        _changedWindowsTheme = false;
    }

    [TestCase(1, true, 8.25)]
    public void QuickConnectSharedRowSurvivesResizeAndRestart(int windowsLight, bool followWindows, double fontSize)
    {
        using var dpiScope = new DpiScope();
        void CheckRow(int width, bool shared)
        {
            MainWindow.Patterns.Window.Pattern.SetWindowVisualState(WindowVisualState.Normal);
            var hwnd = new IntPtr(MainWindow.Properties.NativeWindowHandle.ValueOrDefault);
            Assert.That(SetWindowPos(hwnd, IntPtr.Zero, 0, 0, width, 600, 0x0040), Is.True);
            UiWait.Settle(MainWindow);
            var menu = UiWait.FindRequired(MainWindow, cf => cf.ByAutomationId("msMain").And(cf.ByName("Main Menu")), "main menu");
            var quick = UiWait.FindRequired(MainWindow, cf => cf.ByAutomationId("_quickConnectToolStrip"), "Quick Connect");
            var help = UiWait.FindRequired(menu, cf => cf.ByName("Help"), "Help");
            Assert.That(MainWindow.BoundingRectangle.Contains(help.BoundingRectangle), Is.True);
            Assert.That(Math.Abs(menu.BoundingRectangle.Top - quick.BoundingRectangle.Top) <= 2, Is.EqualTo(shared),
                $"width {width}, menu {menu.BoundingRectangle}, toolbar {quick.BoundingRectangle}");
        }

        CheckRow(1000, true);
        CheckRow(600, false);
        CheckRow(1000, true);
        CheckRow(600, false);
        RestartApplication();
        CheckRow(1000, true);
        AssertNoCrash($"after resizing, Windows theme {windowsLight}, sync={followWindows}, {fontSize} pt");
    }

    [TestCase(1, true, 24.0)]
    [TestCase(0, true, 24.0)]
    public void QuickConnectAndAllMenusAt800By600(int windowsLight, bool followWindows, double fontSize)
    {
        using var dpiScope = new DpiScope();
        string mode = windowsLight == 1 ? "Light" : "Dark";
        string directory = Path.Combine(AppContext.BaseDirectory, "_uiscenarios", "_evidence", "QuickConnect", mode);
        Directory.CreateDirectory(directory);
        MainWindow.Patterns.Window.Pattern.SetWindowVisualState(WindowVisualState.Normal);
        var hwnd = new IntPtr(MainWindow.Properties.NativeWindowHandle.ValueOrDefault);
        Assert.That(SetWindowPos(hwnd, IntPtr.Zero, 0, 0, 800, 600, 0x0040), Is.True);
        UiWait.Settle(MainWindow);
        var bounds = MainWindow.BoundingRectangle;
        Assert.That(bounds.Size, Is.EqualTo(new Size(800, 600)));
        Capture.Element(MainWindow).ToFile(Path.Combine(directory, "main.png"));
        var menu = UiWait.FindRequired(MainWindow, cf => cf.ByAutomationId("msMain").And(cf.ByName("Main Menu")), "main menu");
        var quick = UiWait.FindRequired(MainWindow, cf => cf.ByAutomationId("_quickConnectToolStrip"), "Quick Connect");
        var host = UiWait.FindRequired(quick, cf => cf.ByControlType(ControlType.ComboBox), "hostname");
        var items = menu.FindAllChildren(cf => cf.ByControlType(ControlType.MenuItem));
        string[] names = ["File", "Sessions", "View", "Connections", "Tools", "Help"];
        File.WriteAllLines(Path.Combine(directory, "bounds.txt"),
            new[] { $"Menu {menu.BoundingRectangle}", $"Quick Connect {quick.BoundingRectangle}" }
                .Concat(items.Select(i => $"{i.Name} {i.BoundingRectangle}")));
        Assert.That(items.Select(i => i.Name), Is.EqualTo(names));
        Assert.That(bounds.Contains(quick.BoundingRectangle), Is.True);
        Assert.That(quick.BoundingRectangle.Contains(host.BoundingRectangle), Is.True);
        Assert.That(quick.BoundingRectangle.IntersectsWith(menu.BoundingRectangle), Is.False);
        host.Focus();
        foreach (var item in items)
        {
            Assert.That(!item.IsOffscreen && bounds.Contains(item.BoundingRectangle), Is.True, item.Name);
            var popup = item.Patterns.ExpandCollapse.Pattern;
            popup.Expand();
            UiWait.Settle(MainWindow);
            Capture.Screen().ToFile(Path.Combine(directory, item.Name + ".png"));
            Assert.That(popup.ExpandCollapseState.Value, Is.EqualTo(ExpandCollapseState.Expanded), item.Name);
            popup.Collapse();
            UiWait.Settle(MainWindow);
        }
        AssertNoCrash($"Quick Connect, {mode}, {fontSize} pt, Windows sync={followWindows}");
    }

    [TestCase(1, true, 8.25)]
    [TestCase(0, true, 8.25)]
    [TestCase(1, true, 24.0)]
    [TestCase(0, true, 24.0)]
    public void AboutPageLayout(int windowsLight, bool followWindows, double fontSize)
    {
        using var dpiScope = new DpiScope();
        string mode = windowsLight == 1 ? "Light" : "Dark";
        string directory = Path.Combine(AppContext.BaseDirectory, "_uiscenarios", "_evidence", "About", mode);
        Directory.CreateDirectory(directory);
        MainWindow.Patterns.Window.Pattern.SetWindowVisualState(WindowVisualState.Normal);
        var hwnd = new IntPtr(MainWindow.Properties.NativeWindowHandle.ValueOrDefault);
        int width = fontSize > 20 ? 800 : 1000;
        int height = fontSize > 20 ? 600 : 700;
        Assert.That(SetWindowPos(hwnd, IntPtr.Zero, 0, 0, width, height, 0x0040), Is.True);
        UiWait.Settle(MainWindow);
        UiWait.FindRequired(MainWindow, cf => cf.ByName("Help").And(cf.ByControlType(ControlType.MenuItem)), "Help")
            .Patterns.ExpandCollapse.Pattern.Expand();
        UiWait.FindRequired(Driver.Automation.GetDesktop(), cf => cf.ByName("About...").And(cf.ByControlType(ControlType.MenuItem)), "About")
            .Patterns.Invoke.Pattern.Invoke();
        var about = UiWait.FindRequired(MainWindow, cf => cf.ByAutomationId("frmAbout"), "About pane");
        UiWait.Settle(MainWindow);
        Assert.That(MainWindow.BoundingRectangle.Size, Is.EqualTo(new Size(width, height)));
        Capture.Element(MainWindow).ToFile(Path.Combine(directory, $"{width}.png"));
        var details = UiWait.FindRequired(about, cf => cf.ByAutomationId("lblVersion"), "Build details");
        Assert.That(details.Name, Does.Contain($".NET {Environment.Version.ToString(3)}"));
        Assert.That(details.Name, Does.Contain("20 types"));
        var logo = UiWait.FindRequired(about, cf => cf.ByAutomationId("pbLogo"), "Optical Glass emblem");
        Assert.That(logo.Name, Does.StartWith("mRemoteNG Community Edition"));
        Assert.That(about.BoundingRectangle.Contains(logo.BoundingRectangle), Is.True);
        var links = about.FindAllDescendants(cf => cf.ByControlType(ControlType.Hyperlink));
        Assert.That(links.Select(l => l.Name), Does.Contain("Original Credits").And.Contain("Star on GitHub"));
        if (fontSize > 20)
        {
            var support = UiWait.FindRequired(about, cf => cf.ByAutomationId("llDonate"), "Support link");
            support.Focus();
            UiWait.Settle(MainWindow);
            Capture.Element(MainWindow).ToFile(Path.Combine(directory, "links.png"));
            Assert.That(about.BoundingRectangle.Contains(support.BoundingRectangle), Is.True);
        }
        AssertNoCrash($"About page, {mode}, {fontSize} pt, Windows sync={followWindows}");
    }

    [TestCase(1, true, 24.0)]
    [TestCase(0, true, 24.0)]
    public void LargeLabelsAt800By600(int windowsLight, bool followWindows, double fontSize)
    {
        using var dpiScope = new DpiScope();
        string mode = windowsLight == 1 ? "Light" : "Dark";
        string directory = Path.Combine(AppContext.BaseDirectory, "_uiscenarios", "_evidence", "LargeLabels", mode);
        Directory.CreateDirectory(directory);
        MainWindow.Patterns.Window.Pattern.SetWindowVisualState(WindowVisualState.Normal);
        var hwnd = new IntPtr(MainWindow.Properties.NativeWindowHandle.ValueOrDefault);
        Assert.That(SetWindowPos(hwnd, IntPtr.Zero, 0, 0, 800, 600, 0x0040), Is.True);
        UiWait.Settle(MainWindow);
        Assert.That(MainWindow.BoundingRectangle.Size, Is.EqualTo(new Size(800, 600)));
        Capture.Element(MainWindow).ToFile(Path.Combine(directory, "root.png"));
        var tree = UiWait.FindRequired(MainWindow, cf => cf.ByAutomationId("ConnectionTree"), "connections tree");
        var row = UiWait.FindRequired(tree, cf => cf.ByName("Synthetic connection").And(cf.ByControlType(ControlType.ListItem)), "connection");
        tree.Focus();
        Keyboard.Press(VirtualKeyShort.HOME);
        Keyboard.Release(VirtualKeyShort.HOME);
        Keyboard.Press(VirtualKeyShort.DOWN);
        Keyboard.Release(VirtualKeyShort.DOWN);
        UiWait.Settle(MainWindow);
        Capture.Element(MainWindow).ToFile(Path.Combine(directory, "connection.png"));
        Assert.That(row.Patterns.SelectionItem.Pattern.IsSelected.Value, Is.True);
        Assert.That(tree.BoundingRectangle.Contains(row.BoundingRectangle), Is.True, "The selected row must fit the tree viewport.");
        UiWait.FindRequired(MainWindow, cf => cf.ByName("File").And(cf.ByControlType(ControlType.MenuItem)), "File menu")
            .Patterns.ExpandCollapse.Pattern.Expand();
        UiWait.FindRequired(Driver.Automation.GetDesktop(), cf => cf.ByName("Options...").And(cf.ByControlType(ControlType.MenuItem)), "Options").Click();
        UiWait.Settle(MainWindow);
        var list = UiWait.FindRequired(MainWindow, cf => cf.ByAutomationId("lstOptionPages"), "Options pages");
        UiWait.FindRequired(list, cf => cf.ByName("Theme"), "Theme page").Patterns.SelectionItem.Pattern.Select();
        UiWait.Settle(MainWindow);
        Capture.Element(MainWindow).ToFile(Path.Combine(directory, "theme.png"));
        var theme = UiWait.FindRequired(MainWindow, cf => cf.ByAutomationId("cboTheme"), "selected theme");
        var palette = UiWait.FindRequired(MainWindow, cf => cf.ByAutomationId("listPalette"), "palette");
        var firstColor = palette.FindFirstChild(cf => cf.ByControlType(ControlType.ListItem));
        Assert.That(firstColor, Is.Not.Null);
        Assert.That(firstColor!.Name, Does.Contain("Dialog Foreground").And.Contain("#"));
        Assert.That(theme.Patterns.Value.Pattern.Value.Value, Is.EqualTo($"Optical Glass 2027 {mode}"));
        AssertNoCrash($"after inspecting {mode} at {fontSize} pt with Windows sync={followWindows}");
    }

    [TestCase(1, true, 8.25)]
    [TestCase(0, true, 8.25)]
    [TestCase(0, false, 8.25)]
    [TestCase(0, true, 14.0)]
    [TestCase(0, true, 24.0)]
    public void CaptureEveryOptionsPageAtSmallAndLargeWindowSizes(int windowsLight, bool followWindows, double fontSize)
    {
        using var dpiScope = new DpiScope();
        string directory = Path.Combine(AppContext.BaseDirectory, "_uiscenarios", "_evidence", "VisualLayoutAudit", $"windows-{windowsLight}-follow-{followWindows}-font-{fontSize}");
        Directory.CreateDirectory(directory);
        var observations = new List<string>();
        var picker = UiWait.FindOptional(MainWindow, cf => cf.ByName("mRemoteNG — choose connections file"), TimeSpan.FromSeconds(2));
        if (picker is not null)
        {
            Capture.Element(picker).ToFile(Path.Combine(directory, "00-startup-picker.png"));
            UiWait.FindRequired(picker, cf => cf.ByName("Portable (exe\\Settings)").And(cf.ByControlType(ControlType.ListItem)), "synthetic profile")
                .Patterns.SelectionItem.Pattern.Select();
            UiWait.FindRequired(picker, cf => cf.ByName("Load").And(cf.ByControlType(ControlType.Button)), "Load synthetic profile").AsButton().Invoke();
            UiWait.Until(() => MainWindow.IsEnabled, "main window after profile selection");
        }
        MainWindow.Patterns.Window.Pattern.SetWindowVisualState(WindowVisualState.Normal);
        var hwnd = new IntPtr(MainWindow.Properties.NativeWindowHandle.ValueOrDefault);
        observations.Add($"Window DPI={GetDpiForWindow(hwnd)}; font={fontSize}; Windows app theme={windowsLight}; follow={followWindows}");
        SetWindowPos(hwnd, IntPtr.Zero, 0, 0, 1000, 720, 0x0040);
        UiWait.Settle(MainWindow);
        Capture.Element(MainWindow).ToFile(Path.Combine(directory, "00-main.png"));
        UiWait.FindRequired(MainWindow, cf => cf.ByName("File").And(cf.ByControlType(ControlType.MenuItem)), "File menu")
            .Patterns.ExpandCollapse.Pattern.Expand();
        UiWait.FindRequired(Driver.Automation.GetDesktop(), cf => cf.ByName("Options...").And(cf.ByControlType(ControlType.MenuItem)), "Options").Click();
        UiWait.Settle(MainWindow);
        string[] pages = ["Startup/Exit", "Appearance", "Connections", "Tabs & Panels", "Notifications", "Credentials",
            "SQL Server", "Updates", "Theme", "Security", "Advanced", "Backup", "Config"];
        int sequence = 1;
        foreach (var size in new[] { new Size(1000, 720), new Size(800, 600) })
        {
            SetWindowPos(hwnd, IntPtr.Zero, 0, 0, size.Width, size.Height, 0x0040);
            UiWait.Settle(MainWindow);
            AutomationElement list = UiWait.FindRequired(MainWindow, cf => cf.ByAutomationId("lstOptionPages"), "Options pages");
            foreach (string page in pages)
            {
                UiWait.FindRequired(list, cf => cf.ByName(page), page).Patterns.SelectionItem.Pattern.Select();
                UiWait.Settle(MainWindow);
                string file = $"{sequence++:00}-{size.Width}x{size.Height}-{page.Replace('/', '-').Replace('&', '-').Replace(' ', '-')}.png";
                Capture.Element(MainWindow).ToFile(Path.Combine(directory, file));
                var apply = UiWait.FindRequired(MainWindow, cf => cf.ByAutomationId("btnApply"), "Apply button");
                observations.Add($"{file}: window={MainWindow.BoundingRectangle}; Apply={apply.BoundingRectangle}; offscreen={apply.IsOffscreen}");
                Assert.That(MainWindow.BoundingRectangle.Contains(apply.BoundingRectangle), Is.True, $"Apply remains reachable: {file}");
                if (string.Equals(page, "Theme", StringComparison.Ordinal))
                {
                    var checkbox = UiWait.FindRequired(MainWindow, cf => cf.ByAutomationId("chkFollowOsTheme"), "Follow Windows theme");
                    var header = UiWait.FindRequired(MainWindow, cf => cf.ByAutomationId("tableLayoutPanel1"), "Theme header");
                    observations.Add($"Theme checkbox={checkbox.BoundingRectangle}; header={header.BoundingRectangle}; visible height={Rectangle.Intersect(checkbox.BoundingRectangle, header.BoundingRectangle).Height}");
                    Assert.That(header.BoundingRectangle.Contains(checkbox.BoundingRectangle), Is.True,
                        $"Windows theme checkbox {checkbox.BoundingRectangle} fits header {header.BoundingRectangle}");
                    Assert.That(checkbox.AsCheckBox().IsChecked, Is.EqualTo(followWindows));
                    string expected = followWindows ? (windowsLight == 0 ? "Optical Glass 2027 Dark" : "Optical Glass 2027 Light") : "vs2015Light";
                    var theme = UiWait.FindRequired(MainWindow, cf => cf.ByAutomationId("cboTheme"), "selected theme");
                    Assert.That(theme.Patterns.Value.Pattern.Value.Value, Is.EqualTo(expected));
                    apply.AsButton().Invoke();
                    var settings = System.Xml.Linq.XDocument.Load(Path.Combine(Deployment.SettingsPath, "mRemoteNG.settings"));
                    string? savedManualTheme = settings.Descendants("setting").FirstOrDefault(s => string.Equals((string?)s.Attribute("name"), "ThemeName", StringComparison.Ordinal))?.Value;
                    Assert.That(savedManualTheme, Is.EqualTo(followWindows ? "Optical Glass 2027 Light" : "vs2015Light"),
                        "following Windows preserves the manual choice when applying Options");
                }
            }
        }
        File.WriteAllLines(Path.Combine(directory, "observations.txt"), observations);
        AssertNoCrash("after capturing all Options pages");
    }
}
