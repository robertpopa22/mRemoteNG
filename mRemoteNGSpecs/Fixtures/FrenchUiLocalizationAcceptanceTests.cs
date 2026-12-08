using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.Versioning;
using FlaUI.Core.AutomationElements;
using FlaUI.Core.Capturing;
using FlaUI.Core.Definitions;
using mRemoteNG.Connection.Protocol;
using mRemoteNGSpecs.Support;
using NUnit.Framework;

namespace mRemoteNGSpecs.Fixtures;

/// <summary>
/// #258: with a French UI culture configured, the main menu bar, dropdown menus, Quick Connect
/// toolbar, Smart Groups root, Options pages, and the Configuration panel (Properties, Inheritance,
/// Default Properties, Default Inheritance) render in French directly on startup without any
/// theme-switching step.
/// </summary>
[TestFixture]
[NonParallelizable]
[SupportedOSPlatform("windows")]
public class FrenchUiLocalizationAcceptanceTests : UiAcceptanceTestBase
{
    private static readonly string[] ExpectedTopMenus = ["Fichier", "Sessions", "Affichage", "Connexions", "Outils", "Aide"];

    private static readonly string[] ForbiddenEnglishConfigLabels =
    [
        "Is Template",
        "Tab Color",
        "Connection Frame Color",
        "IP Address",
        "Primary Address",
        "Alternative Hostname/IP",
        "External Credential Provider",
        "External Address Provider",
        "Always Prompt For Credentials",
        "Private Key File",
        "Opening Command",
        "User Field 1",
        "Environment Tags",
        "Retry On First Connect",
        "Wait For IP Availability",
        "Wait For IP Timeout",
        "Inherit Automatic Sort",
        "Inherit IP Address",
        "Inherit Primary Address",
        "Inherit Alternative Hostname/IP",
        "Inherit Private Key File",
        "Inherit RDP Sign Scope",
        "Inherit RDP Signature",
        "Inherit Suppress Script Errors",
        "Hériter Tab Color",
        "Hériter Connection Frame Color",
        "Hériter Entra ID Authentication",
        "Hériter External Credential Provider",
        "Hériter API User ID",
        "Hériter Opening Command",
        "Hériter Use Restricted Admin",
        "Hériter Use Remote Credential Guard",
        "RDP Sign Scope",
        "RDP Signature",
        "Suppress Script Errors",
        "Use Persistent Browser",
        "RDP-Gateway",
    ];

    protected override void SeedSettings()
    {
        Deployment.WriteSettings(new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["CheckForUpdatesAsked"] = "True",
            ["OverrideUICulture"] = "fr",
        });
        Deployment.WriteConnectionsFile(new ConnectionsSeeder()
            .Add("srv-ssh", "127.0.0.1", ProtocolType.SSH2, 22)
            .Add("srv-rdp", "127.0.0.1", ProtocolType.RDP, 3389)
            .Build());
    }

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

    [Test]
    [Issues("#258")]
    public void FrenchUiTranslatesConfigurationPanelAcrossAllFourModes()
    {
        string directory = Path.Combine(AppContext.BaseDirectory, "_uiscenarios", "_evidence", nameof(FrenchUiLocalizationAcceptanceTests));
        Directory.CreateDirectory(directory);

        if (MainWindow.Patterns.Window.IsSupported)
        {
            MainWindow.Patterns.Window.Pattern.SetWindowVisualState(WindowVisualState.Maximized);
            UiWait.Settle(MainWindow);
        }

        AutomationElement tree = UiWait.FindRequired(MainWindow, cf => cf.ByAutomationId("ConnectionTree"), "connections tree");
        AutomationElement sshRow = UiWait.FindRequired(tree, cf => cf.ByName("srv-ssh").And(cf.ByControlType(ControlType.ListItem)), "seeded SSH row");
        (sshRow.FindFirstChild(cf => cf.ByControlType(ControlType.Text)) ?? sshRow).Click();
        UiWait.Settle(MainWindow);

        AutomationElement pGrid = UiWait.FindRequired(MainWindow, cf => cf.ByAutomationId("_pGrid"), "Config PropertyGrid");
        AutomationElement toolBar = UiWait.FindRequired(pGrid, cf => cf.ByControlType(ControlType.ToolBar), "PropertyGrid toolbar");
        var reportLines = new List<string>();
        var allModeItems = new Dictionary<string, string[]>(StringComparer.Ordinal);
        var allModeCategories = new Dictionary<string, List<(string Category, string[] Rows)>>(StringComparer.Ordinal);

        (string ButtonName, string FileTag)[] modes =
        [
            ("Propriétés", "config-properties-fr"),
            ("Héritage", "config-inheritance-fr"),
            ("Propriétés par défaut", "config-default-properties-fr"),
            ("Héritage par défaut", "config-default-inheritance-fr"),
        ];

        foreach ((string buttonName, string fileTag) in modes)
        {
            AutomationElement btn = UiWait.FindRequired(toolBar, cf => cf.ByName(buttonName), buttonName);
            if (btn.ControlType != ControlType.CheckBox)
            {
                btn.Click();
                UiWait.Settle(MainWindow);
            }

            Capture.Element(pGrid).ToFile(Path.Combine(directory, $"{fileTag}.png"));

            AutomationElement gridTable = UiWait.FindRequired(pGrid, cf => cf.ByControlType(ControlType.Table), "PropertyGrid table");
            AutomationElement[] categoryElements = gridTable.FindAllChildren(cf => cf.ByControlType(ControlType.TreeItem));
            var categories = new List<(string Category, string[] Rows)>();
            foreach (AutomationElement cat in categoryElements)
            {
                string catName = (cat.Name ?? string.Empty).Trim();
                string[] rowNames = cat.FindAllChildren(cf => cf.ByControlType(ControlType.TreeItem))
                    .Select(r => (r.Name ?? string.Empty).Trim())
                    .Where(n => !string.IsNullOrWhiteSpace(n))
                    .ToArray();
                categories.Add((catName, rowNames));
            }
            allModeCategories[buttonName] = categories;

            string[] names = pGrid.FindAllDescendants()
                .Select(el =>
                {
                    try { return $"{el.ControlType}:{(el.Name ?? string.Empty).Trim()}"; }
                    catch { return string.Empty; }
                })
                .Where(n => !string.IsNullOrWhiteSpace(n))
                .ToArray();

            allModeItems[buttonName] = names;
            reportLines.Add($"=== MODE: {buttonName} (categories={categories.Count}, items={names.Length}) ===");
            foreach ((string catName, string[] rowNames) in categories)
            {
                reportLines.Add($"  [CATEGORY] {catName}");
                foreach (string rowName in rowNames)
                {
                    reportLines.Add($"    - {rowName}");
                }
            }
        }

        File.WriteAllLines(Path.Combine(directory, "config-grid-items.txt"), reportLines);

        Assert.Multiple(() =>
        {
            foreach ((string mode, string[] items) in allModeItems)
            {
                string[] plainNames = items
                    .Select(entry => entry.Contains(':', StringComparison.Ordinal) ? entry[(entry.IndexOf(':') + 1)..].Trim() : entry.Trim())
                    .ToArray();

                foreach (string forbidden in ForbiddenEnglishConfigLabels)
                {
                    Assert.That(plainNames, Does.Not.Contain(forbidden),
                        $"Configuration mode '{mode}' still contains untranslated English label '{forbidden}'");
                }
            }

            foreach ((string mode, List<(string Category, string[] Rows)> categories) in allModeCategories)
            {
                string[] duplicateCategories = categories
                    .GroupBy(c => c.Category, StringComparer.Ordinal)
                    .Where(g => g.Count() > 1)
                    .Select(g => g.Key)
                    .ToArray();
                Assert.That(duplicateCategories, Is.Empty,
                    $"Configuration mode '{mode}' has duplicate category headers: {string.Join(", ", duplicateCategories)}");

                foreach ((string catName, string[] rows) in categories)
                {
                    string[] duplicateRows = rows
                        .GroupBy(r => r, StringComparer.Ordinal)
                        .Where(g => g.Count() > 1)
                        .Select(g => g.Key)
                        .ToArray();
                    Assert.That(duplicateRows, Is.Empty,
                        $"Configuration mode '{mode}' category '{catName}' has duplicate property captions: {string.Join(", ", duplicateRows)}");
                }
            }
        });

        AssertNoCrash("after inspecting French Configuration panel modes");
    }
}
