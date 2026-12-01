using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.Versioning;
using System.Runtime.CompilerServices;
using System.Windows.Forms;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using mRemoteNG.UI.Tabs;
using WeifenLuo.WinFormsUI.Docking;
using WeifenLuo.WinFormsUI.ThemeVS2015;

namespace mRemoteNG.Themes
{
    [SupportedOSPlatform("windows")]

    /// <summary>
    /// Visual Studio 2015 Light theme.
    /// </summary>
    public class MremoteNGThemeBase : VS2015ThemeBase
    {
        private static readonly ConditionalWeakTable<ThemeBase, ToolStripRenderer> TransientRenderers = new();
        private static readonly ConditionalWeakTable<ToolStrip, HashSet<ThemeBase>> TransientThemes = new();
        // DockPanelSuite 3.1.1 has no per-strip cleanup API. Its DockContentHandler also
        // registers tab menus automatically, even when we assign their renderer directly.
        private static readonly FieldInfo StripRestorationField = typeof(ThemeBase)
            .GetField("_stripBefore", BindingFlags.Instance | BindingFlags.NonPublic)
            ?? throw new NotSupportedException("DockPanelSuite ToolStrip ownership contract changed.");

        internal static void ApplyToTransientToolStrip(ThemeBase? theme, ToolStrip strip)
        {
            if (theme != null && TransientThemes.GetOrCreateValue(strip).Add(theme))
            {
                if (StripRestorationField.GetValue(theme) is not Dictionary<ToolStrip,
                        KeyValuePair<ToolStripRenderMode, ToolStripRenderer>> restoration)
                    throw new NotSupportedException("DockPanelSuite ToolStrip restoration contract changed.");
                strip.Disposed += (_, _) => restoration.Remove(strip);
            }
            // ThemeBase.ApplyTo stores the strip in a strong dictionary until the whole theme
            // changes. Session menus must not keep closed panels and their RDP objects alive.
            if (theme is MremoteNGThemeBase ownTheme)
                strip.Renderer = ownTheme.ToolStripRenderer;
            else if (theme?.ColorPalette != null)
                strip.Renderer = TransientRenderers.GetValue(theme,
                    key => new VisualStudioToolStripRenderer(key.ColorPalette) { UseGlassOnMenuStrip = false });
            else
                strip.RenderMode = ToolStripRenderMode.ManagerRenderMode;
        }

        private readonly byte[] _themeResource;
        private bool _isDockPanelHost;

        public MremoteNGThemeBase(byte[] themeResource)
            : base(themeResource)
        {
            _themeResource = themeResource;
            Measures.SplitterSize = Properties.OptionsTabsPanelsPage.Default.SplitterSize;
            Measures.AutoHideSplitterSize = Properties.OptionsTabsPanelsPage.Default.SplitterSize;
            Measures.DockPadding = Properties.OptionsTabsPanelsPage.Default.DockPadding;
            ShowAutoHideContentOnHover = false;
        }

        /// <summary>
        /// Applies a theme to a dock panel without recreating its windows (#259).
        /// DockPanel.Theme ignores a theme of the type it already has, and ThemeBase.ApplyTo
        /// refuses a panel that holds panes. So each panel gets its own host theme while it is
        /// still empty, and later themes only replace that host's palette, keeping open sessions.
        /// A theme of another type (High Contrast) still goes through DockPanel.Theme.
        /// </summary>
        internal static void ApplyToDockPanel(DockPanel panel, ThemeBase? theme)
        {
            if (theme is not MremoteNGThemeBase source)
            {
                panel.Theme = theme;
                return;
            }
            if (panel.Theme is not MremoteNGThemeBase { _isDockPanelHost: true } host)
            {
                panel.Theme = source.CreateDockPanelHost();
                return;
            }

            host.ApplyPaletteFrom(source);
            Color background = host.ColorPalette.MainWindowActive.Background;
            panel.DockBackColor = background;
            foreach (AutoHideStripBase strip in panel.Controls.OfType<AutoHideStripBase>())
                strip.BackColor = background;
            panel.Invalidate(true);
            foreach (FloatWindow floatWindow in panel.FloatWindows)
                floatWindow.Invalidate(true);
        }

        internal MremoteNGThemeBase CreateDockPanelHost()
        {
            MremoteNGThemeBase host = new(_themeResource) { _isDockPanelHost = true };
            host.Extender.DockPaneStripFactory = Extender.DockPaneStripFactory;
            host.Extender.FloatWindowFactory = Extender.FloatWindowFactory;
            host.Extender.DockPaneSplitterControlFactory = Extender.DockPaneSplitterControlFactory;
            return host;
        }

        /// <summary>
        /// Takes over the palette of another theme. The glyph bitmaps are copied into this theme's
        /// own bitmaps because caption and tab-strip buttons keep the bitmap objects they were given.
        /// </summary>
        internal void ApplyPaletteFrom(MremoteNGThemeBase source)
        {
            ColorPalette = source.ColorPalette;
            Skin = source.Skin;
            ToolStripRenderer = source.ToolStripRenderer;
            foreach (PropertyInfo property in typeof(IImageService).GetProperties())
            {
                if (property.GetValue(ImageService) is not Bitmap target ||
                    property.GetValue(source.ImageService) is not Bitmap image ||
                    ReferenceEquals(target, image) || target.Size != image.Size ||
                    (target.PixelFormat & PixelFormat.Indexed) != 0)
                    continue;
                using Graphics graphics = Graphics.FromImage(target);
                graphics.CompositingMode = CompositingMode.SourceCopy;
                graphics.InterpolationMode = InterpolationMode.NearestNeighbor;
                graphics.PixelOffsetMode = PixelOffsetMode.Half;
                graphics.DrawImage(image, new Rectangle(Point.Empty, target.Size));
            }
        }
    }

    [SupportedOSPlatform("windows")]
    public class MremoteDockPaneSplitterControlFactory : DockPanelExtender.IDockPaneSplitterControlFactory
    {
        public DockPane.SplitterControlBase CreateSplitterControl(DockPane pane) => new DockPaneSplitterNG(pane);

        // The stock VS2013 splitter caches its brush when it is created; this one reads the palette
        // on every paint so a live theme change reaches it (#259).
        private sealed class DockPaneSplitterNG : DockPane.SplitterControlBase
        {
            public DockPaneSplitterNG(DockPane pane)
                : base(pane)
            {
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                base.OnPaint(e);
                if (ClientRectangle.Width <= 0 || ClientRectangle.Height <= 0 ||
                    DockPane.DockPanel.Theme is not { ColorPalette: { } palette } theme) return;
                e.Graphics.FillRectangle(theme.PaintingService.GetBrush(palette.MainWindowActive.Background), ClientRectangle);
            }
        }
    }

    [SupportedOSPlatform("windows")]
    public class MremoteDockPaneStripFactory : DockPanelExtender.IDockPaneStripFactory
    {
        public DockPaneStripBase CreateDockPaneStrip(DockPane pane) => new DockPaneStripNG(pane);
    }

    public class MremoteFloatWindowFactory : DockPanelExtender.IFloatWindowFactory
    {
        public FloatWindow CreateFloatWindow(DockPanel dockPanel, DockPane pane, Rectangle bounds)
        {
            Rectangle? activeDocumentBounds = (dockPanel.ActiveDocument as ConnectionTab)?.Bounds;

            return new FloatWindowNG(dockPanel, pane, activeDocumentBounds ?? bounds);
        }

        public FloatWindow CreateFloatWindow(DockPanel dockPanel, DockPane pane)
        {
            return new FloatWindowNG(dockPanel, pane);
        }
    }
}
