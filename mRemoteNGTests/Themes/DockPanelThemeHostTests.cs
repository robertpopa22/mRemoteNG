using System.Drawing;
using System.IO;
using mRemoteNG.Themes;
using NUnit.Framework;

namespace mRemoteNGTests.Themes;

public class DockPanelThemeHostTests
{
    private static MremoteNGThemeBase Load(string name)
    {
        // The .vstheme files ship with the app project, not the test output: find them in the source tree.
        for (DirectoryInfo? dir = new(TestContext.CurrentContext.TestDirectory); dir != null; dir = dir.Parent)
        {
            string path = Path.Combine(dir.FullName, "mRemoteNG", "Themes", name);
            if (File.Exists(path))
                return new MremoteNGThemeBase(File.ReadAllBytes(path));
        }
        throw new FileNotFoundException("Theme file not found above the test directory", name);
    }

    [Test]
    public void AHostTakesTheNewPaletteAndRepaintsTheBitmapsItAlreadyHandedOut()
    {
        MremoteNGThemeBase dark = Load("vs2015dark.vstheme");
        MremoteNGThemeBase light = Load("vs2015light.vstheme");
        MremoteNGThemeBase host = dark.CreateDockPanelHost();
        Bitmap captionClose = host.ImageService.DockPane_Close;
        Color darkPixel = captionClose.GetPixel(0, 0);

        host.ApplyPaletteFrom(light);

        Assert.Multiple(() =>
        {
            Assert.That(host.ColorPalette, Is.SameAs(light.ColorPalette));
            Assert.That(host.Skin, Is.SameAs(light.Skin));
            Assert.That(host.ImageService.DockPane_Close, Is.SameAs(captionClose));
            Assert.That(captionClose.GetPixel(0, 0), Is.EqualTo(light.ImageService.DockPane_Close.GetPixel(0, 0)));
            Assert.That(captionClose.GetPixel(0, 0), Is.Not.EqualTo(darkPixel));
        });
    }

    [Test]
    public void AHostKeepsTheCustomDockFactoriesOfItsTheme()
    {
        MremoteNGThemeBase theme = Load("vs2015light.vstheme");
        ThemeInfo info = new("test", theme, "", WeifenLuo.WinFormsUI.Docking.VisualStudioToolStripExtender.VsVersion.Vs2015);

        MremoteNGThemeBase host = ((MremoteNGThemeBase)info.Theme!).CreateDockPanelHost();

        Assert.Multiple(() =>
        {
            Assert.That(host.Extender.DockPaneStripFactory, Is.InstanceOf<MremoteDockPaneStripFactory>());
            Assert.That(host.Extender.FloatWindowFactory, Is.InstanceOf<MremoteFloatWindowFactory>());
            Assert.That(host.Extender.DockPaneSplitterControlFactory, Is.InstanceOf<MremoteDockPaneSplitterControlFactory>());
        });
    }
}
