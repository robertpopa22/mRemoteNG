using System;
using System.Drawing;
using System.Runtime.Versioning;
using System.Windows.Forms;
using mRemoteNG.Themes;

namespace mRemoteNG.UI.Controls
{
    [SupportedOSPlatform("windows")]
    //This class is only minimally themed as textboxes onPaint are hard to theme (system wm paint control most of the drawing process
    //There are some glitches on the initial draw of some controls
    public class MrngTextBox : TextBox
    {
        private ThemeManager? _themeManager;

        public MrngTextBox()
        {
            InitializeComponent();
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
            if (!_themeManager.ActiveAndExtended || _themeManager.ActiveTheme.ExtendedPalette is not { } palette)
            {
                ResetBackColor();
                ResetForeColor();
                Invalidate();
                return;
            }
            ForeColor = palette.getColor("TextBox_Foreground");
            BackColor = palette.getColor(!Enabled || ReadOnly
                                             ? "TextBox_Disabled_Background"
                                             : "TextBox_Background");
            Invalidate();
        }

        protected override void OnEnabledChanged(EventArgs e)
        {
            _themeManager = ThemeManager.getInstance();
            _themeManager = ThemeManager.getInstance();
            if (_themeManager.ActiveAndExtended)
            {
                if (Enabled)
                {
                    ForeColor = _themeManager.ActiveTheme.ExtendedPalette?.getColor("TextBox_Foreground") ?? ForeColor;
                    BackColor = _themeManager.ActiveTheme.ExtendedPalette?.getColor("TextBox_Background") ?? BackColor;
                }
                else
                {
                    BackColor = _themeManager.ActiveTheme.ExtendedPalette?.getColor("TextBox_Disabled_Background") ?? BackColor;
                }
            }

            base.OnEnabledChanged(e);
            Invalidate();
        }

        private void InitializeComponent()
        {
            SuspendLayout();
            // 
            // NGTextBox
            // 
            Font = new Font("Segoe UI", 8.25F, FontStyle.Regular, GraphicsUnit.Point, 0);
            ResumeLayout(false);
        }
    }
}