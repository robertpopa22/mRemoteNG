using System.ComponentModel;
using System.Runtime.Versioning;
using System.Windows.Forms;
using mRemoteNG.Themes;

namespace mRemoteNG.UI.Controls
{
    [SupportedOSPlatform("windows")]
    public partial class MrngPictureBox : PictureBox
    {
        private ThemeManager? _themeManager;

        public MrngPictureBox()
        {
            ThemeManager.getInstance().ThemeChanged += ApplyTheme;
        }

        public MrngPictureBox(IContainer container) : this()
        {
            container.Add(this);

            InitializeComponent();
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
            BackColor = palette.getColor("TextBox_Background");
            Invalidate();
        }
    }
}