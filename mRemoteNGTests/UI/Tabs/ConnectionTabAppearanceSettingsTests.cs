using System.Drawing;
using mRemoteNG.Properties;
using mRemoteNG.UI.Tabs;
using NUnit.Framework;

namespace mRemoteNGTests.UI.Tabs
{
    [TestFixture]
    public class ConnectionTabAppearanceSettingsTests
    {
        private bool _originalUseCustomFont;
        private string _originalFontName = string.Empty;
        private float _originalFontSize;
        private bool _originalUseCustomColor;
        private string _originalColor = string.Empty;

        [SetUp]
        public void SetUp()
        {
            _originalUseCustomFont = OptionsTabsPanelsPage.Default.UseCustomConnectionTabFont;
            _originalFontName = OptionsTabsPanelsPage.Default.ConnectionTabFontName;
            _originalFontSize = OptionsTabsPanelsPage.Default.ConnectionTabFontSize;
            _originalUseCustomColor = OptionsTabsPanelsPage.Default.UseCustomConnectionTabColor;
            _originalColor = OptionsTabsPanelsPage.Default.ConnectionTabColor;
            ConnectionTabAppearanceSettings.ResetCache();
        }

        [TearDown]
        public void TearDown()
        {
            OptionsTabsPanelsPage.Default.UseCustomConnectionTabFont = _originalUseCustomFont;
            OptionsTabsPanelsPage.Default.ConnectionTabFontName = _originalFontName;
            OptionsTabsPanelsPage.Default.ConnectionTabFontSize = _originalFontSize;
            OptionsTabsPanelsPage.Default.UseCustomConnectionTabColor = _originalUseCustomColor;
            OptionsTabsPanelsPage.Default.ConnectionTabColor = _originalColor;
            ConnectionTabAppearanceSettings.ResetCache();
        }

        [Test]
        public void MeasurementFontIsSharedAcrossEquivalentStripsAndReplacedOnSizeChange()
        {
            using var first = new Font("Segoe UI", 9f);
            using var equivalent = (Font)first.Clone();
            using var large = new Font(first.FontFamily, 24f);

            var measured = ConnectionTabAppearanceSettings.GetMeasurementFont(first);
            Assert.That(measured.Bold, Is.True);
            Assert.That(ConnectionTabAppearanceSettings.GetMeasurementFont(equivalent), Is.SameAs(measured));

            var resized = ConnectionTabAppearanceSettings.GetMeasurementFont(large);
            Assert.That(resized, Is.Not.SameAs(measured));
            Assert.That(resized.Size, Is.EqualTo(large.Size));
            ConnectionTabAppearanceSettings.ResetCache();
            Assert.That(ConnectionTabAppearanceSettings.GetMeasurementFont(large), Is.Not.SameAs(resized));
            Assert.That(first.Height, Is.Positive, "the caller still owns the original font");
        }

        [Test]
        public void MeasurementFontIgnoresRoundingNoiseButTracksFractionalSizes()
        {
            using var original = new Font("Segoe UI", 9f);
            using var rounded = new Font(original.FontFamily, System.MathF.BitIncrement(9f));
            using var larger = new Font(original.FontFamily, 9.25f);
            var measured = ConnectionTabAppearanceSettings.GetMeasurementFont(original);
            Assert.That(ConnectionTabAppearanceSettings.GetMeasurementFont(rounded), Is.SameAs(measured));
            Assert.That(ConnectionTabAppearanceSettings.GetMeasurementFont(larger), Is.Not.SameAs(measured));
        }

        [Test]
        public void GetTabColorOverride_ReturnsConnectionColor_WhenProvided()
        {
            OptionsTabsPanelsPage.Default.UseCustomConnectionTabColor = true;
            OptionsTabsPanelsPage.Default.ConnectionTabColor = "#112233";

            Color? result = ConnectionTabAppearanceSettings.GetTabColorOverride(Color.OrangeRed);

            Assert.That(result, Is.EqualTo(Color.OrangeRed));
        }

        [Test]
        public void GetTabColorOverride_ReturnsConfiguredColor_WhenEnabled()
        {
            OptionsTabsPanelsPage.Default.UseCustomConnectionTabColor = true;
            OptionsTabsPanelsPage.Default.ConnectionTabColor = "#112233";

            Color? result = ConnectionTabAppearanceSettings.GetTabColorOverride(null);

            Assert.That(result, Is.EqualTo(Color.FromArgb(0x11, 0x22, 0x33)));
        }

        [Test]
        public void GetTabColorOverride_ReturnsNull_WhenDisabled()
        {
            OptionsTabsPanelsPage.Default.UseCustomConnectionTabColor = false;
            OptionsTabsPanelsPage.Default.ConnectionTabColor = "#112233";

            Color? result = ConnectionTabAppearanceSettings.GetTabColorOverride(null);

            Assert.That(result, Is.Null);
        }

        [Test]
        public void GetTabFont_ReturnsThemeFont_WhenDisabled()
        {
            OptionsTabsPanelsPage.Default.UseCustomConnectionTabFont = false;

            using Font themeFont = new("Segoe UI", 9f);
            Font result = ConnectionTabAppearanceSettings.GetTabFont(themeFont);

            Assert.That(result, Is.SameAs(themeFont));
        }

        [Test]
        public void GetTabFont_ReturnsConfiguredFont_WhenEnabled()
        {
            using Font themeFont = new("Segoe UI", 9f);

            OptionsTabsPanelsPage.Default.UseCustomConnectionTabFont = true;
            OptionsTabsPanelsPage.Default.ConnectionTabFontName = themeFont.Name;
            OptionsTabsPanelsPage.Default.ConnectionTabFontSize = 11f;

            Font result = ConnectionTabAppearanceSettings.GetTabFont(themeFont);

            Assert.That(result.Name, Is.EqualTo(themeFont.Name));
            Assert.That(result.SizeInPoints, Is.EqualTo(11f).Within(0.01f));
        }
    }
}
