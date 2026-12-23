using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Runtime.Versioning;
using FlaUI.Core.AutomationElements;
using FlaUI.Core.Capturing;
using FlaUI.Core.Definitions;
using Microsoft.Win32;
using mRemoteNGSpecs.Support;
using NUnit.Framework;

namespace mRemoteNGSpecs.Fixtures;

/// <summary>
/// #259: when following a dark Windows theme, turning "Match the Windows app theme" off in
/// Options switches the dock panel, auto-hide strip, captions, Options bottom bar, and buttons to
/// the configured light theme live without restarting.
/// </summary>
[TestFixture]
[NonParallelizable]
[SupportedOSPlatform("windows")]
public class ThemeSwitchAcceptanceTests : UiAcceptanceTestBase
{
    private const string PersonalizeKey = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
    private object? _originalWindowsTheme;
    private bool _changedWindowsTheme;

    protected override void SeedSettings()
    {
        using var key = Registry.CurrentUser.CreateSubKey(PersonalizeKey);
        _originalWindowsTheme = key.GetValue("AppsUseLightTheme");
        key.SetValue("AppsUseLightTheme", 0, RegistryValueKind.DWord);
        _changedWindowsTheme = true;
        Deployment.WriteConnectionsFile(new ConnectionsSeeder().AddUnreachable("srv", 1).Build());
        Deployment.WriteSettings(new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["CheckForUpdatesAsked"] = "True",
            ["FollowOsTheme"] = "True",
            ["ThemeName"] = "Optical Glass 2027 Light",
        });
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

    [Test]
    [Issues("#259")]
    public void TurningOffMatchWindowsThemeSwitchesDockAndPanelsToLightLive()
    {
        string directory = Path.Combine(AppContext.BaseDirectory, "_uiscenarios", "_evidence", nameof(ThemeSwitchAcceptanceTests));
        Directory.CreateDirectory(directory);
        var observations = new List<string>();

        // Select a connection first so ConfigWindow's PropertyGrid creates and shows its vertical scrollbar in dark mode.
        var tree = UiWait.FindRequired(MainWindow, cf => cf.ByAutomationId("ConnectionTree"), "connections tree");
        var srvRow = UiWait.FindRequired(tree, cf => cf.ByName("srv-00").And(cf.ByControlType(ControlType.ListItem)), "seeded connection row");
        (srvRow.FindFirstChild(cf => cf.ByControlType(ControlType.Text)) ?? srvRow).Click();
        UiWait.Settle(MainWindow);

        UiWait.FindRequired(MainWindow, cf => cf.ByName("File").And(cf.ByControlType(ControlType.MenuItem)), "File menu")
            .Patterns.ExpandCollapse.Pattern.Expand();
        UiWait.FindRequired(Driver.Automation.GetDesktop(), cf => cf.ByName("Options...").And(cf.ByControlType(ControlType.MenuItem)), "Options").Click();
        UiWait.Settle(MainWindow);
        AutomationElement list = UiWait.FindRequired(MainWindow, cf => cf.ByAutomationId("lstOptionPages"), "Options pages");
        UiWait.FindRequired(list, cf => cf.ByName("Theme"), "Theme page").Patterns.SelectionItem.Pattern.Select();
        UiWait.Settle(MainWindow);
        Observe("before", observations, directory);
        AssertPalette("Dark", list);

        var follow = UiWait.FindRequired(MainWindow, cf => cf.ByAutomationId("chkFollowOsTheme"), "Match the Windows app theme").AsCheckBox();
        Assert.That(follow.IsChecked, Is.True, "the scenario starts following Windows");
        follow.Toggle();
        UiWait.Settle(MainWindow);
        observations.Add($"theme after={UiWait.FindRequired(MainWindow, cf => cf.ByAutomationId("cboTheme"), "theme").Patterns.Value.Pattern.Value.Value}");
        Observe("after", observations, directory);
        AssertPalette("Light", list);

        // Switch across multiple prebuilt Options pages (Appearance, Backup, SQL Server) to verify non-Theme pages switched to light.
        AutomationElement pnlMain = UiWait.FindRequired(MainWindow, cf => cf.ByAutomationId("pnlMain"), "Options page host");
        Color appearanceBg = MeasurePageBackground(list, pnlMain, "Appearance", "after-appearance.png", directory, observations);
        Color backupBg = MeasurePageBackground(list, pnlMain, "Backup", "after-backup.png", directory, observations);
        Color sqlBg = MeasurePageBackground(list, pnlMain, "SQL Server", "after-sql.png", directory, observations);

        AutomationElement pGrid = UiWait.FindRequired(MainWindow, cf => cf.ByAutomationId("_pGrid"), "Config PropertyGrid");
        Color configScrollBg;
        using (Bitmap pGridBmp = Capture.Element(pGrid).Bitmap)
        {
            pGridBmp.Save(Path.Combine(directory, "after-config-grid.png"));
            // Sample the vertical scrollbar track near the right edge of the PropertyGrid view area (below the toolbar, above HelpPane).
            configScrollBg = pGridBmp.GetPixel(pGridBmp.Width - 8, pGridBmp.Height / 2);
        }
        observations.Add($"configScrollBg={configScrollBg} brightness={configScrollBg.GetBrightness():F2}");
        File.WriteAllLines(Path.Combine(directory, "observations.txt"), observations);

        Color strip;
        using (Bitmap after = Capture.Element(MainWindow).Bitmap)
        {
            after.Save(Path.Combine(directory, "after-appearance-full.png"));
            strip = after.GetPixel(60, after.Height - 26);
        }

        Assert.Multiple(() =>
        {
            Assert.That(strip.GetBrightness(), Is.GreaterThan(0.5f), $"the dock panel kept the dark theme: {strip}");
            Assert.That(appearanceBg.GetBrightness(), Is.GreaterThan(0.5f), $"Options Appearance page kept dark background: {appearanceBg}");
            Assert.That(backupBg.GetBrightness(), Is.GreaterThan(0.5f), $"Options Backup page kept dark background: {backupBg}");
            Assert.That(sqlBg.GetBrightness(), Is.GreaterThan(0.5f), $"Options SQL Server page kept dark background: {sqlBg}");
            Assert.That(configScrollBg.GetBrightness(), Is.GreaterThan(0.5f), $"Configuration PropertyGrid scrollbar kept dark theme: {configScrollBg}");
        });
        UiWait.FindRequired(list, cf => cf.ByName("Theme"), "Theme page").Patterns.SelectionItem.Pattern.Select();
        UiWait.Settle(MainWindow);
        follow.Toggle();
        UiWait.Settle(MainWindow);
        Observe("restored", observations, directory);
        AssertPalette("Dark", list);
        AssertNoCrash("after switching the theme and inspecting Options pages and Config scrollbar");
    }

    private void AssertPalette(string variant, AutomationElement list)
    {
        var theme = UiWait.FindRequired(MainWindow, cf => cf.ByAutomationId("cboTheme"), "theme");
        Assert.That(theme.Patterns.Value.Pattern.Value.Value, Is.EqualTo($"Optical Glass 2027 {variant}"));
        using Bitmap icons = Capture.Element(list).Bitmap;
        int accentPixels = 0;
        for (int x = 0; x < Math.Min(icons.Width, 32); x++)
        for (int y = 0; y < icons.Height; y++)
        {
            Color p = icons.GetPixel(x, y);
            if (string.Equals(variant, "Dark", StringComparison.Ordinal) ? p.R < 100 && p.G > 200 && p.B > 205
                                  : p.R is > 95 and < 155 && p.G < 75 && p.B > 175)
                accentPixels++;
        }
        Assert.That(accentPixels, Is.GreaterThan(4), $"missing {variant} glyph accents on Options pages");
    }

    private Color MeasurePageBackground(AutomationElement list, AutomationElement pnlMain, string pageTitle, string fileName, string directory, List<string> observations)
    {
        UiWait.FindRequired(list, cf => cf.ByName(pageTitle), $"{pageTitle} page").Patterns.SelectionItem.Pattern.Select();
        UiWait.Settle(MainWindow);
        using Bitmap bmp = Capture.Element(pnlMain).Bitmap;
        bmp.Save(Path.Combine(directory, fileName));
        Color bg = bmp.GetPixel(bmp.Width / 2, bmp.Height - 20);
        observations.Add($"{pageTitle}Bg={bg} brightness={bg.GetBrightness():F2}");
        return bg;
    }

    private void Observe(string stage, List<string> observations, string directory)
    {
        using Bitmap window = Capture.Element(MainWindow).Bitmap;
        window.Save(Path.Combine(directory, $"{stage}-main.png"));
        var bottom = UiWait.FindOptional(MainWindow, cf => cf.ByAutomationId("pnlBottom"), TimeSpan.FromSeconds(2));
        string bottomColour = "absent";
        if (bottom is not null)
        {
            using Bitmap panel = Capture.Element(bottom).Bitmap;
            bottomColour = panel.GetPixel(4, panel.Height / 2).ToString();
        }
        observations.Add($"{stage}: pnlBottom={bottomColour} " +
                         $"frameLeft={window.GetPixel(1, window.Height / 2)} frameBottom={window.GetPixel(window.Width / 2, window.Height - 3)}");
    }
}
