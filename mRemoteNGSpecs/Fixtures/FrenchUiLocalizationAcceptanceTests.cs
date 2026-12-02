using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.Versioning;
using FlaUI.Core.AutomationElements;
using FlaUI.Core.Capturing;
using FlaUI.Core.Definitions;
using mRemoteNGSpecs.Support;
using NUnit.Framework;

namespace mRemoteNGSpecs.Fixtures;

/// <summary>
/// #258: with a French UI culture configured, the main menu bar, dropdown menus, Quick Connect
/// toolbar, Smart Groups root, and Options pages render in French directly on startup without any
/// theme-switching step.
/// </summary>
[TestFixture]
[NonParallelizable]
[SupportedOSPlatform("windows")]
public class FrenchUiLocalizationAcceptanceTests : UiAcceptanceTestBase
{
    private static readonly string[] ExpectedTopMenus = ["Fichier", "Sessions", "Affichage", "Connexions", "Outils", "Aide"];

    protected override void SeedSettings() => Deployment.WriteSettings(new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["CheckForUpdatesAsked"] = "True",
        ["OverrideUICulture"] = "fr",
    });

    [Test]
    [Issues("#258")]
    public void FrenchUiTranslatesMenusToolbarsSmartGroupsAndOptionsOnStartup()
    {
        string directory = Path.Combine(AppContext.BaseDirectory, "_uiscenarios", "_evidence", nameof(FrenchUiLocalizationAcceptanceTests));
        Directory.CreateDirectory(directory);

        string[] menuNames = UiWait.FindRequired(MainWindow, cf => cf.ByAutomationId("msMain").And(cf.ByName("Main Menu")), "main menu")
            .FindAllChildren(cf => cf.ByControlType(ControlType.MenuItem))
            .Select(item => item.Name)
            .ToArray();
        Assert.That(menuNames, Is.SupersetOf(ExpectedTopMenus), "top-level menus must be French at startup");

        UiWait.FindRequired(MainWindow, cf => cf.ByName("Connexion rapide"), "French Quick Connect label");
        UiWait.FindRequired(MainWindow, cf => cf.ByName("Groupes intelligents"), "French Smart Groups tree node");
        Capture.Element(MainWindow).ToFile(Path.Combine(directory, "startup-fr.png"));

        UiWait.FindRequired(MainWindow, cf => cf.ByName("Sessions").And(cf.ByControlType(ControlType.MenuItem)), "Sessions menu")
            .Patterns.ExpandCollapse.Pattern.Expand();
        UiWait.FindRequired(Driver.Automation.GetDesktop(), cf => cf.ByName("Session suivante").And(cf.ByControlType(ControlType.MenuItem)), "French Next Session item");

        UiWait.FindRequired(MainWindow, cf => cf.ByName("Affichage").And(cf.ByControlType(ControlType.MenuItem)), "View menu")
            .Patterns.ExpandCollapse.Pattern.Expand();
        UiWait.FindRequired(Driver.Automation.GetDesktop(), cf => cf.ByName("Connexions actives").And(cf.ByControlType(ControlType.MenuItem)), "French Active Connections item");

        UiWait.FindRequired(MainWindow, cf => cf.ByName("Outils").And(cf.ByControlType(ControlType.MenuItem)), "Tools menu")
            .Patterns.ExpandCollapse.Pattern.Expand();
        UiWait.FindRequired(Driver.Automation.GetDesktop(), cf => cf.ByName("Testeur de connexion").And(cf.ByControlType(ControlType.MenuItem)), "French Connection Tester item");

        UiWait.FindRequired(MainWindow, cf => cf.ByName("Aide").And(cf.ByControlType(ControlType.MenuItem)), "Help menu")
            .Patterns.ExpandCollapse.Pattern.Expand();
        UiWait.FindRequired(Driver.Automation.GetDesktop(), cf => cf.ByName("Raccourcis clavier...").And(cf.ByControlType(ControlType.MenuItem)), "French Keyboard Shortcuts item");

        UiWait.FindRequired(MainWindow, cf => cf.ByName("Fichier").And(cf.ByControlType(ControlType.MenuItem)), "File menu")
            .Patterns.ExpandCollapse.Pattern.Expand();
        UiWait.FindRequired(Driver.Automation.GetDesktop(), cf => cf.ByName("Connexions récentes").And(cf.ByControlType(ControlType.MenuItem)), "French Recent Connections item");
        UiWait.FindRequired(Driver.Automation.GetDesktop(), cf => cf.ByName("Options...").And(cf.ByControlType(ControlType.MenuItem)), "Options").Click();
        UiWait.Settle(MainWindow);

        AutomationElement pages = UiWait.FindRequired(MainWindow, cf => cf.ByAutomationId("lstOptionPages"), "Options pages");
        UiWait.FindRequired(pages, cf => cf.ByName("Démarrer/Quitter"), "Startup/Exit page");
        UiWait.FindRequired(pages, cf => cf.ByName("Apparence"), "Appearance page");
        UiWait.FindRequired(pages, cf => cf.ByName("Connexions"), "Connections page");
        UiWait.FindRequired(pages, cf => cf.ByName("Onglets & panneaux"), "Tabs & Panels page");
        UiWait.FindRequired(pages, cf => cf.ByName("Sécurité"), "Security page");
        UiWait.FindRequired(pages, cf => cf.ByName("Avancé"), "Advanced page");
        UiWait.FindRequired(pages, cf => cf.ByName("Sauvegarde"), "Backup page");
        UiWait.FindRequired(pages, cf => cf.ByName("Configuration"), "Configuration page");
        Capture.Element(MainWindow).ToFile(Path.Combine(directory, "options-fr.png"));

        UiWait.FindRequired(MainWindow, cf => cf.ByAutomationId("btnCancel"), "Cancel").Click();
        UiWait.Settle(MainWindow);
        AssertNoCrash("after inspecting French menus and Options");
    }
}
