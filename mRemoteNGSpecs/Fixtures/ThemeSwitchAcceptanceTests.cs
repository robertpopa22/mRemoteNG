using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.Versioning;
using FlaUI.Core.AutomationElements;
using FlaUI.Core.Capturing;
using FlaUI.Core.Definitions;
using Microsoft.Win32;
using mRemoteNGSpecs.Support;
using NUnit.Framework;

namespace mRemoteNGSpecs.Fixtures;

/// <summary>
/// #258/#259: with a French interface following a dark Windows theme, turning "Match the Windows
/// app theme" off in Options switches to the light theme live. The main menu must keep its French
/// captions, and the screens before and after are kept as evidence of what changed colour.
/// </summary>
[TestFixture]
[NonParallelizable]
[SupportedOSPlatform("windows")]
public class ThemeSwitchAcceptanceTests : UiAcceptanceTestBase
{
    private const string PersonalizeKey = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
    private static readonly string[] FrenchMenus = ["Fichier", "Sessions", "Affichage", "Connexions", "Outils", "Aide"];
    private object? _originalWindowsTheme;
    private bool _changedWindowsTheme;

    protected override void SeedSettings()
    {
        using var key = Registry.CurrentUser.CreateSubKey(PersonalizeKey);
        _originalWindowsTheme = key.GetValue("AppsUseLightTheme");
        key.SetValue("AppsUseLightTheme", 0, RegistryValueKind.DWord);
        _changedWindowsTheme = true;
        Deployment.WriteSettings(new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["CheckForUpdatesAsked"] = "True",
            ["OverrideUICulture"] = "fr",
            ["FollowOsTheme"] = "True",
            ["ThemeName"] = "vs2015Light",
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
    [Issues("#258", "#259")]
    public void TurningOffMatchWindowsThemeKeepsTheMenuInFrench()
    {
        string directory = Path.Combine(AppContext.BaseDirectory, "_uiscenarios", "_evidence", nameof(ThemeSwitchAcceptanceTests));
        Directory.CreateDirectory(directory);
        var observations = new List<string>();

        Assert.That(MenuNames(), Is.SupersetOf(FrenchMenus), "the menu is not French at startup");
        UiWait.FindRequired(MainWindow, cf => cf.ByName("Fichier").And(cf.ByControlType(ControlType.MenuItem)), "File menu")
            .Patterns.ExpandCollapse.Pattern.Expand();
        UiWait.FindRequired(Driver.Automation.GetDesktop(), cf => cf.ByName("Options...").And(cf.ByControlType(ControlType.MenuItem)), "Options").Click();
        UiWait.Settle(MainWindow);
        AutomationElement list = UiWait.FindRequired(MainWindow, cf => cf.ByAutomationId("lstOptionPages"), "Options pages");
        UiWait.FindRequired(list, cf => cf.ByName("Thème"), "Theme page").Patterns.SelectionItem.Pattern.Select();
        UiWait.Settle(MainWindow);
        Observe("before", observations, directory);

        var follow = UiWait.FindRequired(MainWindow, cf => cf.ByAutomationId("chkFollowOsTheme"), "Match the Windows app theme").AsCheckBox();
        Assert.That(follow.IsChecked, Is.True, "the scenario starts following Windows");
        follow.Toggle();
        UiWait.Settle(MainWindow);
        observations.Add($"theme after={UiWait.FindRequired(MainWindow, cf => cf.ByAutomationId("cboTheme"), "theme").Patterns.Value.Pattern.Value.Value}");
        Observe("after", observations, directory);
        File.WriteAllLines(Path.Combine(directory, "observations.txt"), observations);

        Assert.That(MenuNames(), Is.SupersetOf(FrenchMenus), "switching the theme turned the menu captions back to English");
        UiWait.FindRequired(MainWindow, cf => cf.ByName("Connexion rapide"), "French Quick Connect label");
        UiWait.FindRequired(MainWindow, cf => cf.ByName("Groupes intelligents"), "French Smart Groups tree node");

        UiWait.FindRequired(MainWindow, cf => cf.ByName("Outils").And(cf.ByControlType(ControlType.MenuItem)), "Tools menu")
            .Patterns.ExpandCollapse.Pattern.Expand();
        UiWait.FindRequired(Driver.Automation.GetDesktop(), cf => cf.ByName("Testeur de connexion").And(cf.ByControlType(ControlType.MenuItem)), "French Connection Tester item");
        UiWait.FindRequired(MainWindow, cf => cf.ByName("Aide").And(cf.ByControlType(ControlType.MenuItem)), "Help menu")
            .Patterns.ExpandCollapse.Pattern.Expand();
        UiWait.FindRequired(Driver.Automation.GetDesktop(), cf => cf.ByName("Raccourcis clavier...").And(cf.ByControlType(ControlType.MenuItem)), "French Keyboard Shortcuts item");
        MainWindow.Click();
        UiWait.Settle(MainWindow);

        using (Bitmap after = Capture.Element(MainWindow).Bitmap)
        {
            // #259: the auto-hide strip at the bottom left belongs to the dock panel; on the light theme it must not stay dark.
            Color strip = after.GetPixel(60, after.Height - 26);
            Assert.That(strip.GetBrightness(), Is.GreaterThan(0.5f), $"the dock panel kept the dark theme: {strip}");
        }
        AssertNoCrash("after switching the theme");
    }

    private string[] MenuNames() =>
        UiWait.FindRequired(MainWindow, cf => cf.ByAutomationId("msMain").And(cf.ByName("Main Menu")), "main menu")
            .FindAllChildren(cf => cf.ByControlType(ControlType.MenuItem)).Select(item => item.Name).ToArray();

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
        observations.Add($"{stage}: menus=[{string.Join(", ", MenuNames())}] pnlBottom={bottomColour} " +
                         $"frameLeft={window.GetPixel(1, window.Height / 2)} frameBottom={window.GetPixel(window.Width / 2, window.Height - 3)}");
    }
}
