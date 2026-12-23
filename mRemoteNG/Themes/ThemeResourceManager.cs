using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Resources;
using System.Runtime.Versioning;

namespace mRemoteNG.Themes
{
    // ToolStrip items retain the bitmap they received from the designer. Keep one
    // mutable surface per glyph, as the dock panel does for its caption buttons.
    [SupportedOSPlatform("windows")]
    internal sealed class ThemeResourceManager : ResourceManager
    {
        private readonly Dictionary<string, Bitmap> _glyphs = new(StringComparer.Ordinal);
        private string? _palette;

        internal ThemeResourceManager() : base("mRemoteNG.Properties.Resources", typeof(Properties.Resources).Assembly)
        {
        }

        internal static int Revision { get; private set; }

        internal static void ApplyPalette(bool dark, bool highContrast)
        {
            if (Properties.Resources.ResourceManager is not ThemeResourceManager manager) return;
            manager.SwitchTo(highContrast ? null : dark ? "Dark" : "Light");
        }

        private void SwitchTo(string? palette)
        {
            lock (_glyphs)
            {
                if (_palette == palette) return;
                _palette = palette;
                foreach (var (name, glyph) in _glyphs)
                {
                    using var source = LoadGlyph(name, null);
                    if (source != null) CopyPixels(source, glyph);
                }
                Revision++;
            }
        }

        public override object? GetObject(string name, CultureInfo? culture)
        {
            if (!name.EndsWith("_16x", StringComparison.Ordinal))
                return base.GetObject(name, culture);

            lock (_glyphs)
            {
                if (_glyphs.TryGetValue(name, out var glyph)) return glyph;
                using var source = LoadGlyph(name, culture);
                if (source == null) return null;
                glyph = new Bitmap(source.Width, source.Height);
                CopyPixels(source, glyph);
                _glyphs.Add(name, glyph);
                return glyph;
            }
        }

        private Bitmap? LoadGlyph(string name, CultureInfo? culture)
        {
            if (_palette != null)
            {
                using var stream = typeof(ThemeResourceManager).Assembly.GetManifestResourceStream(
                    $"mRemoteNG.Resources.{_palette}.{name}.png");
                if (stream != null)
                {
                    using var png = new Bitmap(stream);
                    return new Bitmap(png);
                }
            }
            return base.GetObject(name, culture) as Bitmap;
        }

        private static void CopyPixels(Bitmap source, Bitmap target)
        {
            using var graphics = Graphics.FromImage(target);
            graphics.CompositingMode = CompositingMode.SourceCopy;
            graphics.DrawImage(source, new Rectangle(Point.Empty, target.Size), 0, 0,
                               source.Width, source.Height, GraphicsUnit.Pixel);
        }
    }
}
