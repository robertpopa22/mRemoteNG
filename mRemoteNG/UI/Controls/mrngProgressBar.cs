using mRemoteNG.Themes;
using System.Drawing;
using System.Runtime.Versioning;
using System.Windows.Forms;

namespace mRemoteNG.UI.Controls
{
    [SupportedOSPlatform("windows")]
    // Repaint of a ProgressBar on a flat style
    internal class MrngProgressBar : ProgressBar
    {
        private ThemeManager? _themeManager;


        public MrngProgressBar()
        {
            ThemeManager.getInstance().ThemeChanged += ApplyTheme;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
                ThemeManager.getInstance().ThemeChanged -= ApplyTheme;
            base.Dispose(disposing);
        }

        protected override void OnCreateControl()
        {
            base.OnCreateControl();
            ApplyTheme();
        }

        private void ApplyTheme()
        {
            if (IsDisposed) return;
            _themeManager = ThemeManager.getInstance();
            bool active = _themeManager.ActiveAndExtended;
            SetStyle(ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, active);
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (_themeManager is null || !_themeManager.ActiveAndExtended)
            {
                base.OnPaint(e);
                return;
            }

            var palette = _themeManager.ActiveTheme.ExtendedPalette;
            if (palette is null)
            {
                base.OnPaint(e);
                return;
            }

            Color progressFill = palette.getColor("ProgressBar_Fill");
            Color back = palette.getColor("ProgressBar_Background");
            int doneProgress = (int)(e.ClipRectangle.Width * ((double)Value / Maximum));
            using var fillBrush = new SolidBrush(progressFill);
            using var backBrush = new SolidBrush(back);
            e.Graphics.FillRectangle(fillBrush, 0, 0, doneProgress, e.ClipRectangle.Height);
            e.Graphics.FillRectangle(backBrush, doneProgress, 0, e.ClipRectangle.Width,
                                     e.ClipRectangle.Height);
        }
    }
}