using System;
using mRemoteNG.Themes;
using System.Drawing;
using System.Windows.Forms;
using System.Runtime.Versioning;

namespace mRemoteNG.UI.Controls
{
    [SupportedOSPlatform("windows")]
    //Themable label to overide the winforms behavior of drawing the forecolor of disabled with a system color
    //This class repaints the control to avoid Disabled state mismatch of the theme
    [ToolboxBitmap(typeof(Label))]
    public class MrngLabel : Label
    {
        private ThemeManager? _themeManager;
        private TextFormatFlags _textFormatFlags;

        public MrngLabel()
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
            if (!_themeManager.ActiveAndExtended || _themeManager.ActiveTheme.ExtendedPalette is not { } palette)
            {
                ResetBackColor();
                ResetForeColor();
                Invalidate();
                return;
            }
            // Use the Dialog_* colors since Labels generally have the same colors as panels/dialogs/windows/etc...
            BackColor = palette.getColor("Dialog_Background");
            ForeColor = palette.getColor("Dialog_Foreground");
            FontOverrider.FontOverride(this);
            BuildTextFormatFlags();
            Invalidate();
        }

        private void BuildTextFormatFlags()
        {
            _textFormatFlags = TextFormatFlags.TextBoxControl;

            // MaximumSize also makes an autosized label wrap. Paint with the same
            // constraint that WinForms uses when measuring its preferred height.
            if (!AutoSize || MaximumSize.Width > 0)
                _textFormatFlags |= TextFormatFlags.WordBreak;

            switch (TextAlign)
            {
                case ContentAlignment.TopLeft:
                    _textFormatFlags |= TextFormatFlags.Top | TextFormatFlags.Left;
                    break;
                case ContentAlignment.TopCenter:
                    _textFormatFlags |= TextFormatFlags.Top | TextFormatFlags.HorizontalCenter;
                    break;
                case ContentAlignment.TopRight:
                    _textFormatFlags |= TextFormatFlags.Top | TextFormatFlags.Right;
                    break;
                case ContentAlignment.MiddleLeft:
                    _textFormatFlags |= TextFormatFlags.VerticalCenter | TextFormatFlags.Left;
                    break;
                case ContentAlignment.MiddleCenter:
                    _textFormatFlags |= TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter;
                    break;
                case ContentAlignment.MiddleRight:
                    _textFormatFlags |= TextFormatFlags.VerticalCenter | TextFormatFlags.Right;
                    break;
                case ContentAlignment.BottomLeft:
                    _textFormatFlags |= TextFormatFlags.Bottom | TextFormatFlags.Left;
                    break;
                case ContentAlignment.BottomCenter:
                    _textFormatFlags |= TextFormatFlags.Bottom | TextFormatFlags.HorizontalCenter;
                    break;
                case ContentAlignment.BottomRight:
                    _textFormatFlags |= TextFormatFlags.Bottom | TextFormatFlags.Right;
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(TextAlign), TextAlign, null);
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (_themeManager is null || !_themeManager.ActiveAndExtended)
            {
                base.OnPaint(e);
                return;
            }

            // let's use the defaults - this looks terrible in my testing....
            //e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            //e.Graphics.TextRenderingHint = TextRenderingHint.AntiAlias;
            BuildTextFormatFlags();
            if (Enabled)
            {
                TextRenderer.DrawText(e.Graphics, Text, Font, ClientRectangle, ForeColor, _textFormatFlags);
            }
            else
            {
                Color disabledtextLabel =
                    _themeManager.ActiveTheme.ExtendedPalette?.getColor("TextBox_Disabled_Foreground") ?? ForeColor;
                TextRenderer.DrawText(e.Graphics, Text, Font, ClientRectangle, disabledtextLabel, _textFormatFlags);
            }
        }

        private void InitializeComponent()
        {
            this.SuspendLayout();
            // 
            // NGLabel
            // 
            this.Font = new System.Drawing.Font("Segoe UI", 8.25F, System.Drawing.FontStyle.Regular,
                                                System.Drawing.GraphicsUnit.Point, ((byte)(0)));
            this.ResumeLayout(false);
        }
    }
}
