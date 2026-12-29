using System;
using System.Drawing;
using mRemoteNG.Properties;

namespace mRemoteNG.UI.Tabs
{
    internal static class ConnectionTabAppearanceSettings
    {
        // TextRenderer keeps native font handles by instance. Recreating the same bold font
        // for every short-lived strip grows that cache even after the strip is disposed.
        [ThreadStatic] private static Font? _measurementFont;

        internal static Font GetMeasurementFont(Font font)
        {
            if (_measurementFont is { } cached &&
                cached.Name == font.Name && MathF.Abs(cached.Size - font.Size) < 0.001f && cached.Unit == font.Unit &&
                cached.GdiCharSet == font.GdiCharSet && cached.GdiVerticalFont == font.GdiVerticalFont)
                return cached;

            Font replacement = new(font, FontStyle.Bold);
            _measurementFont?.Dispose();
            _measurementFont = replacement;
            return replacement;
        }

        private static Font? _cachedTabFont;
        private static string _cachedFontKey = string.Empty;

        public static Font GetTabFont(Font themeFont)
        {
            if (!OptionsTabsPanelsPage.Default.UseCustomConnectionTabFont)
                return themeFont;

            string fontName = OptionsTabsPanelsPage.Default.ConnectionTabFontName?.Trim() ?? string.Empty;
            float fontSize = OptionsTabsPanelsPage.Default.ConnectionTabFontSize;

            if (string.IsNullOrWhiteSpace(fontName) || fontSize <= 0)
                return themeFont;

            string requestedKey = $"{fontName}|{fontSize}|{themeFont.Style}|{themeFont.Unit}";
            if (_cachedTabFont != null && string.Equals(_cachedFontKey, requestedKey, StringComparison.Ordinal))
                return _cachedTabFont;

            ResetCache();

            try
            {
                _cachedTabFont = new Font(fontName, fontSize, themeFont.Style, themeFont.Unit, themeFont.GdiCharSet);
                _cachedFontKey = requestedKey;
                return _cachedTabFont;
            }
            catch
            {
                return themeFont;
            }
        }

        public static Color? GetTabColorOverride(Color? connectionTabColor)
        {
            if (connectionTabColor.HasValue)
                return connectionTabColor;

            if (!OptionsTabsPanelsPage.Default.UseCustomConnectionTabColor)
                return null;

            string customColor = OptionsTabsPanelsPage.Default.ConnectionTabColor?.Trim() ?? string.Empty;
            if (string.IsNullOrWhiteSpace(customColor))
                return null;

            try
            {
                ColorConverter converter = new();
                object? converted = converter.ConvertFromString(customColor);
                return converted is Color color && !color.IsEmpty
                    ? color
                    : null;
            }
            catch
            {
                return null;
            }
        }

        public static void ResetCache()
        {
            _measurementFont?.Dispose();
            _measurementFont = null;
            if (_cachedTabFont != null)
            {
                _cachedTabFont.Dispose();
                _cachedTabFont = null;
            }

            _cachedFontKey = string.Empty;
        }
    }
}
