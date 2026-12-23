using System;
using System.Drawing;
using mRemoteNG.Themes;
using mRemoteNG.UI.Forms.OptionsPages;
using NUnit.Framework;

namespace mRemoteNGTests.Themes;

public class PaletteLabelTests
{
    [TestCase(255, "#0012AF")]
    [TestCase(128, "#800012AF")]
    [TestCase(0, "#000012AF")]
    public void CompactLabelKeepsTheColorAndPreservesTheEditableKey(int alpha, string expected)
    {
        var entry = new PseudoKeyColor("Dialog_Background", Color.FromArgb(alpha, 0, 18, 175));
        Assert.That(ThemePage.PaletteText(entry, true), Is.EqualTo($"Dialog Background{Environment.NewLine}{expected}"));
        Assert.That(ThemePage.PaletteText(entry, false), Is.EqualTo("Dialog_Background"));
        Assert.That(entry.Key, Is.EqualTo("Dialog_Background"));
    }
}
