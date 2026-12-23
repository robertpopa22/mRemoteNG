using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.Versioning;
using System.Xml.Linq;
using FlaUI.Core.AutomationElements;
using FlaUI.Core.Capturing;
using FlaUI.Core.Definitions;
using FlaUI.Core.Input;
using FlaUI.Core.WindowsAPI;
using mRemoteNG.Connection.Protocol;
using mRemoteNGSpecs.Support;
using NUnit.Framework;

namespace mRemoteNGSpecs.Fixtures;

[TestFixture]
[NonParallelizable]
[SupportedOSPlatform("windows")]
public class ConnectionTreeRootDeletionAcceptanceTests : UiAcceptanceTestBase
{
    protected override void SeedSettings()
    {
        ConnectionsSeeder seeder = new();
        seeder.Add("z-last", "127.0.0.1", ProtocolType.SSH2, 1);
        seeder.Add("a-first", "127.0.0.1", ProtocolType.SSH2, 1);
        Deployment.WriteConnectionsFile(seeder.Build());
        Deployment.WriteSettings(new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["CheckForUpdatesAsked"] = "True"
        });
    }

    private AutomationElement Tree() =>
        UiWait.FindRequired(MainWindow, cf => cf.ByAutomationId("ConnectionTree"), "connection tree");

    private static string SafeName(AutomationElement element)
    {
        try { return element.Name ?? ""; }
        catch (Exception) { return ""; }
    }

    private string[] VisibleConnectionRows() =>
        Tree().FindAllDescendants(cf => cf.ByControlType(ControlType.ListItem))
              .Select(SafeName)
              .Where(name => name.Length > 0)
              .ToArray();

    private bool HasRowStartingWith(string prefix) =>
        VisibleConnectionRows().Any(name => name.StartsWith(prefix, StringComparison.Ordinal));

    private AutomationElement FindRowStartingWith(string prefix) =>
        Tree().FindAllDescendants(cf => cf.ByControlType(ControlType.ListItem))
              .First(row => SafeName(row).StartsWith(prefix, StringComparison.Ordinal));

    private AutomationElement TreeToolbarButton(string nameOrText)
    {
        AutomationElement treeWindow = UiWait.FindRequired(
            MainWindow, cf => cf.ByAutomationId("ConnectionTreeWindow"), "ConnectionTreeWindow");
        AutomationElement strip = UiWait.FindRequired(
            treeWindow, cf => cf.ByAutomationId("msMain"), "tree toolbar");
        return UiWait.FindRequired(
            strip, cf => cf.ByName(nameOrText), $"tree toolbar item '{nameOrText}'");
    }

    private AutomationElement? TryFindDeleteConfirmation()
    {
        int pid = Driver.Application.ProcessId;
        return Driver.Automation.GetDesktop()
            .FindAllDescendants(cf => cf.ByAutomationId("frmTaskDialog"))
            .FirstOrDefault(window =>
            {
                try { return window.Properties.ProcessId.ValueOrDefault == pid; }
                catch (Exception) { return false; }
            });
    }

    [Test]
    [Issues("#262")]
    public void PrimaryConnectionsRootSurvivesDeleteWhileAdditionalFileCanBeClosedAndToolbarStaysSafe()
    {
        UiWait.Until(() =>
        {
            string[] rows = VisibleConnectionRows();
            return HasRowStartingWith("Connections") && rows.Contains("Smart Groups")
                   && rows.Contains("z-last") && rows.Contains("a-first");
        }, "seeded tree rows and Smart Groups to load", TimeSpan.FromSeconds(20));

        // 1. Select the primary "Connections" root and press Delete.
        // On the buggy baseline (where Smart Groups makes RootNodes.Count == 2 > 1), Delete
        // asks for confirmation, removes the sole RootNodeInfo, and the next "Collapse all folders"
        // toolbar click throws InvalidOperationException in ConnectionTree.GetRootConnectionNode().
        AutomationElement primaryRootRow = FindRowStartingWith("Connections");
        Win32Mouse.LeftClick(primaryRootRow.FindFirstChild(cf => cf.ByControlType(ControlType.Text)) ?? primaryRootRow);
        UiWait.Settle(MainWindow);

        Keyboard.Press(VirtualKeyShort.DELETE);
        Keyboard.Release(VirtualKeyShort.DELETE);

        if (UiWait.Happened(() => TryFindDeleteConfirmation() is not null, TimeSpan.FromSeconds(2)))
        {
            AutomationElement? confirm = TryFindDeleteConfirmation();
            AutomationElement? yesButton = confirm?.FindAllDescendants(cf => cf.ByControlType(ControlType.Button))
                .FirstOrDefault(b => string.Equals(SafeName(b).Trim(), "Yes", StringComparison.OrdinalIgnoreCase));
            yesButton?.AsButton().Invoke();
            UiWait.Settle(MainWindow);
        }

        // Click "Collapse all folders" on the ConnectionTreeWindow toolbar (the exact #262 trigger).
        Win32Mouse.LeftClick(TreeToolbarButton("Collapse all folders"));
        UiWait.Settle(MainWindow);

        AssertNoCrash("after pressing Delete on the primary Connections root and clicking Collapse all folders");
        Assert.That(HasRowStartingWith("Connections"), Is.True,
            "the primary Connections root must never be deleted even when Smart Groups is present");
        Assert.That(VisibleConnectionRows(), Does.Contain("z-last"),
            "Collapse all folders must re-expand the primary Connections root");

        // 2. Click "Sort Connections" on the ConnectionTreeWindow toolbar and verify ascending order.
        Win32Mouse.LeftClick(TreeToolbarButton("Sort Connections"));
        UiWait.Settle(MainWindow);
        AssertNoCrash("after clicking Sort Connections on the tree toolbar");

        UiWait.Until(() =>
        {
            string[] rows = VisibleConnectionRows();
            int aIdx = Array.IndexOf(rows, "a-first");
            int zIdx = Array.IndexOf(rows, "z-last");
            return aIdx >= 0 && zIdx > aIdx;
        }, "Sort Connections to order a-first before z-last", TimeSpan.FromSeconds(10));

        // 3. Open an additional connection file alongside the primary one, then close/delete the
        // additional root via Delete and confirm the primary Connections root remains intact.
        XDocument extraDoc = XDocument.Parse(new ConnectionsSeeder()
            .Add("extra-conn", "127.0.0.1", ProtocolType.SSH2, 1).Build());
        extraDoc.Root!.SetAttributeValue("Name", "ExtraRoot");
        string extraPath = Path.Combine(Deployment.Directory, "extra-connections.xml");
        File.WriteAllText(extraPath, extraDoc.Declaration + Environment.NewLine + extraDoc);

        MainWindow.Focus();
        Keyboard.TypeSimultaneously(VirtualKeyShort.CONTROL, VirtualKeyShort.KEY_O);
        UiWait.Until(() => Win32Dialogs.Find([Driver.Application.ProcessId]).Any(d => string.Equals(d.Title, "Open", StringComparison.Ordinal)),
            "connection file picker", TimeSpan.FromSeconds(15));
        Keyboard.TypeSimultaneously(VirtualKeyShort.ALT, VirtualKeyShort.KEY_N);
        Keyboard.Type(extraPath);
        Keyboard.Press(VirtualKeyShort.RETURN);
        Keyboard.Release(VirtualKeyShort.RETURN);

        UiWait.Until(() => Win32Dialogs.Find([Driver.Application.ProcessId])
            .Any(d => d.Text.StartsWith("Replace current connections with this file", StringComparison.Ordinal)),
            "replace-or-add question", TimeSpan.FromSeconds(15));
        // No = Add as additional file
        Keyboard.TypeSimultaneously(VirtualKeyShort.ALT, VirtualKeyShort.KEY_N);

        UiWait.Until(() => HasRowStartingWith("ExtraRoot"),
            "additional root 'ExtraRoot' to appear in the tree", TimeSpan.FromSeconds(15));

        // Even with two connection roots loaded, the primary root still cannot be deleted.
        primaryRootRow = FindRowStartingWith("Connections");
        Win32Mouse.LeftClick(primaryRootRow.FindFirstChild(cf => cf.ByControlType(ControlType.Text)) ?? primaryRootRow);
        UiWait.Settle(MainWindow);
        Keyboard.Press(VirtualKeyShort.DELETE);
        Keyboard.Release(VirtualKeyShort.DELETE);
        Assert.That(UiWait.Happened(() => TryFindDeleteConfirmation() is not null, TimeSpan.FromSeconds(1.5)), Is.False,
            "pressing Delete on the primary Connections root must not ask to delete it even when an additional file is open");
        Assert.That(HasRowStartingWith("Connections"), Is.True);

        // Selecting the additional root and pressing Delete closes it after confirmation.
        AutomationElement extraRootRow = FindRowStartingWith("ExtraRoot");
        Win32Mouse.LeftClick(extraRootRow.FindFirstChild(cf => cf.ByControlType(ControlType.Text)) ?? extraRootRow);
        UiWait.Settle(MainWindow);
        Keyboard.Press(VirtualKeyShort.DELETE);
        Keyboard.Release(VirtualKeyShort.DELETE);

        UiWait.Until(() => TryFindDeleteConfirmation() is not null,
            "delete confirmation for additional connection file root", TimeSpan.FromSeconds(10));
        AutomationElement? extraConfirm = TryFindDeleteConfirmation();
        AutomationElement yesExtra = extraConfirm!.FindAllDescendants(cf => cf.ByControlType(ControlType.Button))
            .First(b => string.Equals(SafeName(b).Trim(), "Yes", StringComparison.OrdinalIgnoreCase));
        yesExtra.AsButton().Invoke();

        UiWait.Until(() => !HasRowStartingWith("ExtraRoot"),
            "additional root 'ExtraRoot' to be removed", TimeSpan.FromSeconds(10));
        Assert.That(HasRowStartingWith("Connections"), Is.True);

        Win32Mouse.LeftClick(TreeToolbarButton("Collapse all folders"));
        UiWait.Settle(MainWindow);
        AssertNoCrash("after closing additional root and clicking Collapse all folders");

        string evidence = Path.Combine(AppContext.BaseDirectory, "_uiscenarios", "_evidence", "issue-262");
        Directory.CreateDirectory(evidence);
        string screenshot = Path.Combine(evidence, "after-root-delete-guard.png");
        Capture.Element(MainWindow).ToFile(screenshot);
        TestContext.AddTestAttachment(screenshot, "primary Connections root intact after Delete and Collapse all folders");
    }
}
