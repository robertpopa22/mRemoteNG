using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.Versioning;
using System.Windows.Forms;
using mRemoteNG.Themes;

namespace mRemoteNG.UI.Controls
{
    [SupportedOSPlatform("windows")]
    [ToolboxBitmap(typeof(Button))]
    //Extended button class, the button onPaint completely repaint the control
    public class MrngButton : Button
    {
        private ThemeManager? _themeManager;
        private FlatStyle? _unthemedFlatStyle;

        public override Size GetPreferredSize(Size proposedSize)
        {
            if (!ThemeManager.getInstance().ActiveAndExtended)
                return base.GetPreferredSize(proposedSize);

            if (WrappedControlText.TryGetPreferred(this, proposedSize, 0, out Size cached))
                return cached;

            Size preferred = WrappedControlText.Preferred(this, proposedSize, base.GetPreferredSize(proposedSize), 0);
            WrappedControlText.StorePreferred(this, proposedSize, 0, preferred);
            return preferred;
        }

        /// <summary>
        /// Store the mouse state, required for coloring the component according to the mouse state
        /// </summary>
        public enum MouseState
        {
            HOVER,
            DOWN,
            OUT
        }

        public MrngButton()
        {
            ThemeManager.getInstance().ThemeChanged += ApplyTheme;
            MouseEnter += (sender, args) =>
            {
                _mice = MouseState.HOVER;
                Invalidate();
            };
            MouseLeave += (sender, args) =>
            {
                _mice = MouseState.OUT;
                Invalidate();
            };
            MouseDown += (sender, args) =>
            {
                if (args.Button == MouseButtons.Left)
                {
                    _mice = MouseState.DOWN;
                    Invalidate();
                }
            };
            MouseUp += (sender, args) =>
            {
                _mice = MouseState.OUT;

                Invalidate();
            };
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
                ThemeManager.getInstance().ThemeChanged -= ApplyTheme;
            base.Dispose(disposing);
        }

#pragma warning disable CA1707 // Designer-generated code uses this name; renaming would break .Designer.cs files
        public MouseState _mice { get; set; }
#pragma warning restore CA1707

        /// <summary>
        /// Rewrite the function to allow for coloring the component depending on the mouse state
        /// </summary>
        protected override void OnCreateControl()
        {
            base.OnCreateControl();
            ApplyTheme();
        }

        private void ApplyTheme()
        {
            if (IsDisposed) return;
            _themeManager = ThemeManager.getInstance();
            // #259: in dark mode .NET paints a Standard button natively and keeps doing so after
            // the app leaves dark mode, so a themed button stays Flat to keep OnPaint in charge.
            if (_themeManager.ActiveAndExtended)
            {
                _unthemedFlatStyle ??= FlatStyle;
                FlatStyle = FlatStyle.Flat;
            }
            else if (_unthemedFlatStyle is { } unthemed)
            {
                FlatStyle = unthemed;
            }
            _mice = MouseState.OUT;
            Invalidate();
        }


        /// <summary>
        /// Repaint the componente, the elements considered are the clipping rectangle, text and an icon
        /// </summary>
        /// <param name="e"></param>
        protected override void OnPaint(PaintEventArgs pevent)
        {
            var themeManager = _themeManager;
            if (themeManager is null || !themeManager.ActiveAndExtended)
            {
                base.OnPaint(pevent);
                return;
            }

            // ActiveAndExtended guarantees ExtendedPalette is non-null
            var palette = themeManager.ActiveTheme.ExtendedPalette!;

            Color back;
            Color fore;
            Color border;
            if (Enabled)
            {
                switch (_mice)
                {
                    case MouseState.HOVER:
                        back = palette.getColor("Button_Hover_Background");
                        fore = palette.getColor("Button_Hover_Foreground");
                        border = palette.getColor("Button_Hover_Border");
                        break;
                    case MouseState.DOWN:
                        back = palette.getColor("Button_Pressed_Background");
                        fore = palette.getColor("Button_Pressed_Foreground");
                        border = palette.getColor("Button_Pressed_Border");
                        break;
                    default:
                        back = palette.getColor("Button_Background");
                        fore = palette.getColor("Button_Foreground");
                        border = palette.getColor("Button_Border");
                        break;
                }
            }
            else
            {
                back = palette.getColor("Button_Disabled_Background");
                fore = palette.getColor("Button_Disabled_Foreground");
                border = palette.getColor("Button_Disabled_Border");
            }


            using (SolidBrush backBrush = new(back))
                pevent.Graphics.FillRectangle(backBrush, pevent.ClipRectangle);

            // Draw a thicker, brighter border when the button is focused or is the
            // form's default (AcceptButton) so the user can see which button is active.
            bool isFocusedOrDefault = Focused || (IsDefault && FindForm()?.AcceptButton == this);
            float borderWidth = isFocusedOrDefault ? 2f : 1f;
            Color actualBorder = isFocusedOrDefault ? palette.getColor("Button_Hover_Border") : border;
            using (Pen borderPen = new(actualBorder, borderWidth))
                pevent.Graphics.DrawRectangle(borderPen, 1, 1, Width - 2, Height - 2);
            pevent.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            pevent.Graphics.TextRenderingHint = TextRenderingHint.AntiAlias;
            // Scale when painting so the button retains the live theme bitmap.
            if (Image != null)
            {
                SizeF stringSize = pevent.Graphics.MeasureString(Text, Font);
                Size size = LogicalToDeviceUnits(Image.Size);
                pevent.Graphics.DrawImage(Image, (Width - (int)stringSize.Width) / 2 - size.Width,
                                          (Height - size.Height) / 2, size.Width, size.Height);
            }

            TextRenderer.DrawText(pevent.Graphics, Text, Font, ClientRectangle, fore,
                                  TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl);
        }

        private void InitializeComponent()
        {
            this.SuspendLayout();
            // 
            // NGButton
            // 
            this.Font = new System.Drawing.Font("Segoe UI", 8.25F, System.Drawing.FontStyle.Regular,
                                                System.Drawing.GraphicsUnit.Point, ((byte)(0)));
            this.ResumeLayout(false);
        }
    }
}
