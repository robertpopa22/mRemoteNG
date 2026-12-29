using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;
using BrightIdeasSoftware;
using mRemoteNG.Themes;
using mRemoteNG.UI.TaskDialog;
using NUnit.Framework;

namespace mRemoteNGTests.UI.Window;

[TestFixture, NonParallelizable, Apartment(ApartmentState.STA)]
public sealed class ResourceLifetimeTests
{
    [Test]
    public void ClosingOneHundredDialogsReleasesTheThemeSubscriptions()
    {
        var manager = ThemeManager.getInstance();
        var field = typeof(ThemeManager).GetField("ThemeChangedEvent", BindingFlags.Instance | BindingFlags.NonPublic)!;
        int Subscribers() => ((Delegate?)field.GetValue(manager))?.GetInvocationList().Length ?? 0;
        BuildAndDispose();
        int before = Subscribers();
        var references = Enumerable.Range(0, 100).Select(_ => BuildAndDispose()).ToArray();
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        Assert.That(Subscribers(), Is.EqualTo(before));
        Assert.That(references.Count(r => r.IsAlive), Is.Zero);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference BuildAndDispose()
    {
        using var dialog = new frmTaskDialog { MainInstruction = "Synthetic confirmation" };
        dialog.BuildForm();
        return new WeakReference(dialog);
    }

    [Test]
    public void RowHeightReleasesResizedCopiesButNeverTheCallersImageList()
    {
        using var original = new ImageList { ImageSize = new Size(16, 16) };
        bool sourceDisposed = false;
        original.Disposed += (_, _) => sourceDisposed = true;
        using (var list = new ObjectListView { View = View.Details })
        {
            list.SetSmallImageList(original);
            ListView native = list;
            list.RowHeight = 32;
            var first = native.SmallImageList!;
            Assert.That(first, Is.Not.SameAs(original));
            bool released = false;
            first.Disposed += (_, _) => released = true;
            list.RowHeight = 48;
            Assert.That(released, Is.True);
            bool secondReleased = false;
            native.SmallImageList!.Disposed += (_, _) => secondReleased = true;
            list.RowHeight = -1;
            Assert.That(secondReleased, Is.True);
            Assert.That(native.SmallImageList, Is.SameAs(original));
        }
        Assert.That(sourceDisposed, Is.False);
    }

    [Test]
    public void ReplacingOwnedFontLeavesBorrowedFontsUsable()
    {
        using var shared = new Font("Segoe UI", 9);
        using var owner = new Label { Font = shared };
        using var other = new Label { Font = shared };
        using var large = new Font("Segoe UI", 24);
        using var small = new Font("Segoe UI", 8);
        for (int i = 0; i < 100; i++)
            InterfaceFont.Apply(owner, i % 2 == 0 ? large : small);
        owner.Dispose();
        Assert.That(other.Font.GetHeight(96), Is.Positive);
        Assert.That(large.GetHeight(96), Is.Positive);
        Assert.That(small.GetHeight(96), Is.Positive);
    }

    [Test]
    public void SwitchingInputBrushOwnershipPreservesThemeAndCustomColours()
    {
        using var input = new TextBox();
        using var list = new ListBox();
        using var combo = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
        foreach (var control in new Control[] { input, list, combo })
        {
            var original = control.BackColor;
            WindowTitleBar.ApplyInputBackground(control, true);
            Assert.That(control.BackColor.ToArgb(), Is.EqualTo(original.ToArgb()));
            if (!SystemInformation.HighContrast)
                Assert.That(control.BackColor.IsSystemColor, Is.False);
            WindowTitleBar.ApplyInputBackground(control, false);
            Assert.That(control.BackColor, Is.EqualTo(original));
            WindowTitleBar.ApplyInputBackground(control, true);
            control.BackColor = Color.Orange;
            WindowTitleBar.ApplyInputBackground(control, false);
            Assert.That(control.BackColor, Is.EqualTo(Color.Orange));
        }
    }

    [Test]
    public void PropertyGridBrushTracksViewColourWithoutOverwritingCustomColours()
    {
        using var grid = new PropertyGrid { ViewBackColor = SystemColors.Window };
        WindowTitleBar.ApplyInputBackground(grid, true);
        Assert.That(grid.ViewBackColor.ToArgb(), Is.EqualTo(SystemColors.Window.ToArgb()));
        if (!SystemInformation.HighContrast)
            Assert.That(grid.ViewBackColor.IsSystemColor, Is.False);
        WindowTitleBar.ApplyInputBackground(grid, false);
        Assert.That(grid.ViewBackColor, Is.EqualTo(SystemColors.Window));
        WindowTitleBar.ApplyInputBackground(grid, true);
        grid.ViewBackColor = Color.Orange;
        WindowTitleBar.ApplyInputBackground(grid, false);
        Assert.That(grid.ViewBackColor, Is.EqualTo(Color.Orange));
    }

    [Test]
    public void DisposingConnectionTreeReleasesTheMenuAndGlobalSubscription()
    {
        var manager = mRemoteNG.Config.Putty.PuttySessionsManager.Instance;
        var field = manager.GetType().GetField("PuttySessionsCollectionChanged", BindingFlags.Instance | BindingFlags.NonPublic)!;
        int Subscribers() => ((Delegate?)field.GetValue(manager))?.GetInvocationList().Length ?? 0;
        int before = Subscribers();
        using var tree = new mRemoteNG.UI.Controls.ConnectionTree.ConnectionTree();
        tree.ConnectionTreeModel = new mRemoteNG.Tree.ConnectionTreeModel();
        var menu = tree.ContextMenuStrip!;
        Assert.That(Subscribers(), Is.EqualTo(before + 1));
        tree.Dispose();
        Assert.That(Subscribers(), Is.EqualTo(before));
        Assert.That(menu.IsDisposed, Is.True);
    }

    [Test]
    public void SpinnerReleasesOriginalButtonsWhenThemedArrowsReplaceThem()
    {
        using var spinner = new mRemoteNG.UI.Controls.MrngNumericUpDown();
        var originalControls = spinner.Controls.Cast<Control>().ToArray();
        spinner.CreateControl();
        Assert.That(originalControls, Is.Not.Empty);
        spinner.Dispose();
        Assert.That(originalControls.All(c => c.IsDisposed), Is.True);
    }

    [Test]
    public void ProductSourcesRespectResourceLifetimeRules()
    {
        var directory = new DirectoryInfo(TestContext.CurrentContext.TestDirectory);
        while (directory != null && !File.Exists(Path.Combine(directory.FullName, "mRemoteNG.sln")))
            directory = directory.Parent;
        Assert.That(directory, Is.Not.Null, "Run this source check from the built solution");
        var issues = new List<string>();
        var sources = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var project in new[] { "mRemoteNG", "ObjectListView", "ExternalConnectors", "mRemoteNG.Plugins" })
        {
            var root = Path.Combine(directory!.FullName, project);
            foreach (string file in Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories))
            {
                string relative = Path.GetRelativePath(directory.FullName, file).Replace('\\', '/');
                if (relative.Contains("/obj/", StringComparison.OrdinalIgnoreCase) ||
                    relative.Contains("/bin/", StringComparison.OrdinalIgnoreCase)) continue;
                string group = relative.Replace(".designer.cs", ".cs", StringComparison.OrdinalIgnoreCase);
                sources[group] = sources.GetValueOrDefault(group) + "\n" + File.ReadAllText(file);
            }
        }
        foreach (var (file, source) in sources)
        {
            bool paused = false, dpi = false;
            foreach (string raw in source.Split('\n'))
            {
                string line = raw.Trim();
                if (line.StartsWith("//", StringComparison.Ordinal) || line.StartsWith('*')) continue;
                if (Matches(line, @"^(?:this\.)?SuspendLayout\(")) { paused = true; dpi = false; }
                if (Matches(line, @"^(?:this\.)?ResumeLayout\(")) paused = false;
                if (Matches(line, @"^(?:this\.)?AutoScaleMode\s*=.*\bDpi\b")) dpi = true;
                if (paused && dpi && Matches(line, @"^(?:this\.)?Font\s*=\s*new\b"))
                    issues.Add($"{file} assigns a font before DPI layout resumes");
                if (Matches(line, @"\.(?:Draw|Fill)\w+\(.*(?:new (?:SolidBrush|Pen|Font)\(|\.ToBitmap\()"))
                    issues.Add($"{file} creates an unowned drawing object: {line}");
                if (Matches(line, @"\.ToHfont\(") && !source.Contains("DeleteObject(", StringComparison.Ordinal))
                    issues.Add($"{file} creates an HFONT without a release path");
                if (Matches(line, @"\.GetHicon\(") && !source.Contains("DestroyIcon(", StringComparison.Ordinal))
                    issues.Add($"{file} creates an HICON without a release path");
                if (Matches(line, @"\.GetHbitmap\(") && !source.Contains("DeleteObject(", StringComparison.Ordinal))
                    issues.Add($"{file} creates an HBITMAP without a release path");
                if (Matches(line, @"^\s*(?:var|Graphics)\s+\w+\s*=\s*Graphics\.FromImage\("))
                    issues.Add($"{file} must scope Graphics.FromImage with using");
                const string subscription = @"\.ThemeChanged\s*\+=\s*(?<handler>\w+)\s*;";
                var match = Regex.Match(line, subscription, RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture, TimeSpan.FromSeconds(1));
                if (match.Success && !Matches(source, @"\.ThemeChanged\s*-=\s*" + Regex.Escape(match.Groups["handler"].Value) + @"\s*;"))
                    issues.Add($"{file} does not detach {match.Groups["handler"].Value}");
            }
        }
        Assert.That(issues, Is.Empty, string.Join(Environment.NewLine, issues));

        static bool Matches(string input, string pattern) =>
            Regex.IsMatch(input, pattern, RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture, TimeSpan.FromSeconds(1));
    }
}
