using System;
using System.Drawing;
using System.Runtime.CompilerServices;
using System.Runtime.Versioning;
using System.Windows.Forms;

namespace mRemoteNG.UI.Controls;

[SupportedOSPlatform("windows")]
internal static class WrappedControlText
{
    private const int PerControlCacheSlots = 4;

    private struct CacheSlot
    {
        public bool Valid;
        public int EffectiveLimit;
        public bool Unwrapped;
        public int MinUnwrappedLimit;
        public int ProposedHeight;
        public int MaxHeight;
        public int TextOffset;
        public string? Text;
        public WeakReference<Font>? FontRef;
        public int DeviceDpi;
        public Size MinimumSize;
        public Padding Padding;
        public bool AutoSize;
        public RightToLeft RightToLeft;
        public FlatStyle FlatStyle;
        public Size Result;
    }

    private sealed class PreferredCache
    {
        public readonly CacheSlot[] Slots = new CacheSlot[PerControlCacheSlots];
        public int NextIndex;
    }

    private sealed class SampleWidthBox
    {
        public int DeviceDpi;
        public int Width;
    }

    private static readonly ConditionalWeakTable<Control, PreferredCache> PreferredCaches = new();
    private static readonly ConditionalWeakTable<Font, SampleWidthBox> SampleWidths = new();

    private static int ComputeEffectiveLimit(Control control, Size proposed)
    {
        int limit = proposed.Width > 0 ? proposed.Width : int.MaxValue;
        if (control.MaximumSize.Width > 0) limit = Math.Min(limit, control.MaximumSize.Width);
        if (!control.AutoSize && proposed.Width == 0 && control.Width > 0) limit = Math.Min(limit, control.Width);
        return limit;
    }

    public static bool TryGetPreferred(Control control, Size proposed, int textOffset, out Size cached)
    {
        if (control is ButtonBase { Image: not null })
        {
            cached = Size.Empty;
            return false;
        }

        if (PreferredCaches.TryGetValue(control, out PreferredCache? cache))
        {
            int effectiveLimit = ComputeEffectiveLimit(control, proposed);
            string? text = control.Text;
            Font font = control.Font;
            int dpi = control.DeviceDpi;
            int maxHeight = control.MaximumSize.Height;
            Size min = control.MinimumSize;
            Padding padding = control.Padding;
            bool autoSize = control.AutoSize;
            RightToLeft rtl = control.RightToLeft;
            FlatStyle flatStyle = control is ButtonBase button ? button.FlatStyle : FlatStyle.Standard;

            CacheSlot[] slots = cache.Slots;
            for (int i = 0; i < slots.Length; i++)
            {
                ref CacheSlot slot = ref slots[i];
                if (!slot.Valid)
                    continue;
                bool limitMatches = slot.EffectiveLimit == effectiveLimit ||
                                    (slot.Unwrapped && effectiveLimit >= slot.MinUnwrappedLimit);
                if (limitMatches &&
                    slot.ProposedHeight == proposed.Height &&
                    slot.MaxHeight == maxHeight &&
                    slot.TextOffset == textOffset &&
                    slot.DeviceDpi == dpi &&
                    slot.MinimumSize == min &&
                    slot.Padding == padding &&
                    slot.AutoSize == autoSize &&
                    slot.RightToLeft == rtl &&
                    slot.FlatStyle == flatStyle &&
                    string.Equals(slot.Text, text, StringComparison.Ordinal) &&
                    slot.FontRef is not null &&
                    slot.FontRef.TryGetTarget(out Font? cachedFont) &&
                    ReferenceEquals(cachedFont, font))
                {
                    cached = slot.Result;
                    return true;
                }
            }
        }

        cached = Size.Empty;
        return false;
    }

    public static void StorePreferred(Control control, Size proposed, int textOffset, Size result)
    {
        if (control is ButtonBase { Image: not null })
            return;

        int effectiveLimit = ComputeEffectiveLimit(control, proposed);
        string text = control.Text ?? string.Empty;
        Font font = control.Font;
        int singleLineCeiling = font.Height + Math.Max(4, font.Height / 2) + 4 * control.DeviceDpi / 96 + control.Padding.Vertical;
        bool unwrapped = !text.Contains('\n', StringComparison.Ordinal) &&
                         result.Height <= singleLineCeiling &&
                         result.Width < effectiveLimit;

        PreferredCache cache = PreferredCaches.GetOrCreateValue(control);
        int index = cache.NextIndex;
        cache.NextIndex = (index + 1) % PerControlCacheSlots;
        cache.Slots[index] = new CacheSlot
        {
            Valid = true,
            EffectiveLimit = effectiveLimit,
            Unwrapped = unwrapped,
            MinUnwrappedLimit = result.Width + 1,
            ProposedHeight = proposed.Height,
            MaxHeight = control.MaximumSize.Height,
            TextOffset = textOffset,
            Text = text,
            FontRef = new WeakReference<Font>(font),
            DeviceDpi = control.DeviceDpi,
            MinimumSize = control.MinimumSize,
            Padding = control.Padding,
            AutoSize = control.AutoSize,
            RightToLeft = control.RightToLeft,
            FlatStyle = control is ButtonBase button ? button.FlatStyle : FlatStyle.Standard,
            Result = result
        };
    }

    public static int MeasureSampleCharWidth(Font font, int deviceDpi)
    {
        if (SampleWidths.TryGetValue(font, out SampleWidthBox? box) && box.DeviceDpi == deviceDpi)
            return box.Width;

        int width = TextRenderer.MeasureText("W", font).Width;
        if (box is not null)
        {
            box.DeviceDpi = deviceDpi;
            box.Width = width;
        }
        else
        {
            SampleWidths.AddOrUpdate(font, new SampleWidthBox { DeviceDpi = deviceDpi, Width = width });
        }

        return width;
    }

    public static Size Preferred(Control control, Size proposed, Size native, int textOffset)
    {
        int limit = proposed.Width > 0 ? proposed.Width : int.MaxValue;
        if (control.MaximumSize.Width > 0) limit = Math.Min(limit, control.MaximumSize.Width);
        if (!control.AutoSize && proposed.Width == 0 && control.Width > 0) limit = Math.Min(limit, control.Width);
        int textWidth = limit == int.MaxValue ? 32767 : Math.Max(1, limit - textOffset);
        Size text = TextRenderer.MeasureText(control.Text, control.Font, new Size(textWidth, 32767),
            TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl);
        int width = Math.Max(native.Width, text.Width + textOffset);
        int height = Math.Max(native.Height, text.Height + 4 * control.DeviceDpi / 96);
        return new Size(Math.Max(control.MinimumSize.Width, width), Math.Max(control.MinimumSize.Height, height));
    }
}
