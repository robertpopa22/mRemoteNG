using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Versioning;
using System.Threading;
using System.Windows.Forms;
using mRemoteNG.Themes;
using mRemoteNG.UI.Controls;
using mRemoteNG.UI.Forms.OptionsPages;
using mRemoteNG.UI.Window;
using NUnit.Framework;

namespace mRemoteNGTests.Themes;

[TestFixture]
[Apartment(ApartmentState.STA)]
[SupportedOSPlatform("windows")]
public class LiveThemePropagationTests
{
    private ThemeInfo? _originalActiveField;
    private bool _originalThemingActive;
    private string _originalThemeName = "";
    private bool _originalFollowOs;
    private ThemeInfo _lightTheme = null!;
    private ThemeInfo _darkTheme = null!;

    private static string FindThemeFile(string fileName)
    {
        for (DirectoryInfo? dir = new(TestContext.CurrentContext.TestDirectory); dir != null; dir = dir.Parent)
        {
            string candidate = Path.Combine(dir.FullName, "mRemoteNG", "Themes", fileName);
            if (File.Exists(candidate))
                return candidate;
        }
        throw new FileNotFoundException("Theme file not found above test directory", fileName);
    }

    [SetUp]
    public void SetUp()
    {
        ThemeManager manager = ThemeManager.getInstance();
        FieldInfo activeField = typeof(ThemeManager).GetField("_activeTheme", BindingFlags.Instance | BindingFlags.NonPublic)!;
        FieldInfo flagField = typeof(ThemeManager).GetField("_themeActive", BindingFlags.Instance | BindingFlags.NonPublic)!;

        _originalActiveField = (ThemeInfo?)activeField.GetValue(manager);
        _originalThemingActive = (bool)flagField.GetValue(manager)!;
        _originalThemeName = mRemoteNG.Properties.OptionsThemePage.Default.ThemeName ?? "";
        _originalFollowOs = mRemoteNG.Properties.OptionsThemePage.Default.FollowOsTheme;

        ThemeInfo defaultLight = ThemeSerializer.LoadFromXmlFile(FindThemeFile("vs2015light.vstheme"));
        ThemeInfo darkLoaded = ThemeSerializer.LoadFromXmlFile(FindThemeFile("vs2015dark.vstheme"), defaultLight);
        _lightTheme = new ThemeInfo("vs2015Light", defaultLight.Theme, "", WeifenLuo.WinFormsUI.Docking.VisualStudioToolStripExtender.VsVersion.Vs2015, defaultLight.ExtendedPalette);
        _darkTheme = new ThemeInfo("vs2015Dark", darkLoaded.Theme, "", WeifenLuo.WinFormsUI.Docking.VisualStudioToolStripExtender.VsVersion.Vs2015, darkLoaded.ExtendedPalette);

        flagField.SetValue(manager, true);
        activeField.SetValue(manager, _darkTheme);
    }

    [TearDown]
    public void TearDown()
    {
        ThemeManager manager = ThemeManager.getInstance();
        FieldInfo activeField = typeof(ThemeManager).GetField("_activeTheme", BindingFlags.Instance | BindingFlags.NonPublic)!;
        FieldInfo flagField = typeof(ThemeManager).GetField("_themeActive", BindingFlags.Instance | BindingFlags.NonPublic)!;

        activeField.SetValue(manager, _originalActiveField);
        flagField.SetValue(manager, _originalThemingActive);
        mRemoteNG.Properties.OptionsThemePage.Default.ThemeName = _originalThemeName;
        mRemoteNG.Properties.OptionsThemePage.Default.FollowOsTheme = _originalFollowOs;
    }

    [Test]
    public void OpticalGlassSwitchesExistingGlyphsAndTheTreeWithoutChangingKeys()
    {
        var manager = ThemeManager.getInstance();
        var light = ThemeSerializer.LoadFromXmlFile(FindThemeFile(OsAppTheme.LightThemeName + ".vstheme"));
        var dark = ThemeSerializer.LoadFromXmlFile(FindThemeFile(OsAppTheme.DarkThemeName + ".vstheme"));
        manager.ActiveTheme = light;
        var glyph = mRemoteNG.Properties.Resources.Settings_16x;
        using var tree = new mRemoteNG.UI.StatusImageList();
        using var panel = new ErrorAndInfoWindow();
        static int BrightPixels(Bitmap bitmap)
        {
            int count = 0;
            for (int x = 0; x < bitmap.Width; x++)
            for (int y = 0; y < bitmap.Height; y++)
            {
                var pixel = bitmap.GetPixel(x, y);
                if (pixel.A > 100 && pixel.R > 210 && pixel.G > 210) count++;
            }
            return count;
        }
        foreach (var target in new[] { light, dark, light })
        {
            manager.ActiveTheme = target;
            tree.RefreshTheme();
            using var folder = (Bitmap)tree.ImageList.Images["Folder"]!;
            using var caption = panel.Icon!.ToBitmap();
            Assert.That(BrightPixels(caption) > 0, Is.EqualTo(target == dark));
            Assert.That(BrightPixels(glyph) > 0, Is.EqualTo(target == dark));
            Assert.That(BrightPixels(folder) > 0, Is.EqualTo(target == dark));
        }
    }

    [Test]
    public void DetachedOptionsPages_UpdateBackColorAndChildSurfacesOnLiveThemeSwitch()
    {
        ThemeManager manager = ThemeManager.getInstance();
        Color darkBg = _darkTheme.ExtendedPalette!.getColor("Dialog_Background");
        Color lightBg = _lightTheme.ExtendedPalette!.getColor("Dialog_Background");

        using var appearance = new AppearancePage();
        using var backup = new BackupPage();
        using var sql = new SqlServerPage();

        Assert.Multiple(() =>
        {
            Assert.That(appearance.BackColor, Is.EqualTo(darkBg));
            Assert.That(backup.BackColor, Is.EqualTo(darkBg));
            Assert.That(sql.BackColor, Is.EqualTo(darkBg));
        });

        manager.ActiveTheme = _lightTheme;

        Assert.Multiple(() =>
        {
            Assert.That(appearance.BackColor, Is.EqualTo(lightBg));
            Assert.That(backup.BackColor, Is.EqualTo(lightBg));
            Assert.That(sql.BackColor, Is.EqualTo(lightBg));
        });
    }

    [Test]
    public void ConfigAndListWindows_UpdatePaletteAndNeverUseMissingPinkForegroundKey()
    {
        ThemeManager manager = ThemeManager.getInstance();
        using var config = new ConfigWindow();
        using var activeConnections = new ActiveConnectionsWindow();
        using var shortcuts = new KeyboardShortcutsWindow();
        using var tester = new ConnectionTesterWindow();
        using var errors = new ErrorAndInfoWindow();

        PropertyGrid grid = config.Controls.Find("_pGrid", true).OfType<PropertyGrid>().Single();
        ListView activeList = activeConnections.Controls.OfType<ListView>().Single();
        ListView shortcutsList = shortcuts.Controls.OfType<ListView>().Single();

        manager.ActiveTheme = _lightTheme;

        Color expectedLine = _lightTheme.ExtendedPalette!.getColor("List_Item_Border");
        Color expectedFg = _lightTheme.ExtendedPalette.getColor("List_Item_Foreground");
        Color expectedDialogBg = _lightTheme.ExtendedPalette.getColor("Dialog_Background");

        Assert.Multiple(() =>
        {
            Assert.That(grid.LineColor, Is.EqualTo(expectedLine));
            Assert.That(grid.CategorySplitterColor, Is.EqualTo(expectedLine));
            Assert.That(grid.ViewBorderColor, Is.EqualTo(expectedLine));
            Assert.That(grid.HelpBorderColor, Is.EqualTo(expectedLine));
            Assert.That(activeList.ForeColor, Is.EqualTo(expectedFg));
            Assert.That(activeList.ForeColor, Is.Not.EqualTo(Color.Pink));
            Assert.That(shortcutsList.ForeColor, Is.EqualTo(expectedFg));
            Assert.That(shortcutsList.ForeColor, Is.Not.EqualTo(Color.Pink));
            Assert.That(tester.BackColor, Is.EqualTo(expectedDialogBg));
            Assert.That(errors.BackColor, Is.EqualTo(expectedDialogBg));
        });
    }

    [Test]
    public void DisabledControlsAndNativeHandleRefresh_StayConsistentAndIsolateFaultyListeners()
    {
        ThemeManager manager = ThemeManager.getInstance();
        using var host = new Form();
        using var scrollPanel = new Panel { AutoScroll = true, Size = new Size(100, 100) };
        using var disabledText = new MrngTextBox { Enabled = false };
        using var disabledNum = new MrngNumericUpDown { Enabled = false };
        using var check = new MrngCheckBox { Text = "Check" };
        using var list = new MrngListView();
        using var tabs = new TabControl();
        tabs.TabPages.Add("One");

        host.Controls.Add(scrollPanel);
        host.Controls.Add(disabledText);
        host.Controls.Add(disabledNum);
        host.Controls.Add(check);
        host.Controls.Add(list);
        host.Controls.Add(tabs);
        _ = host.Handle;
        foreach (Control c in host.Controls)
            _ = c.Handle;

        int tailListenerCalls = 0;
        void ThrowingListener() => throw new InvalidOperationException("simulated listener failure");
        void TailListener() => tailListenerCalls++;

        manager.ThemeChanged += ThrowingListener;
        manager.ThemeChanged += TailListener;
        try
        {
            manager.ActiveTheme = _lightTheme;
            WindowTitleBar.ApplyControlWindowTheme(host, dark: false);
            WindowTitleBar.ApplyControlWindowTheme(host, dark: true);
        }
        finally
        {
            manager.ThemeChanged -= ThrowingListener;
            manager.ThemeChanged -= TailListener;
        }

        Color expectedDisabledBg = _lightTheme.ExtendedPalette!.getColor("TextBox_Disabled_Background");
        Assert.Multiple(() =>
        {
            Assert.That(tailListenerCalls, Is.EqualTo(1), "a throwing listener must not block subsequent ThemeChanged listeners");
            Assert.That(disabledText.BackColor, Is.EqualTo(expectedDisabledBg));
            Assert.That(disabledNum.BackColor, Is.EqualTo(expectedDisabledBg));
        });
    }
}
