using mRemoteNG.Themes;
using WeifenLuo.WinFormsUI.Docking;
using System.Drawing;
using System.Runtime.Versioning;
using System.Windows.Forms;
using mRemoteNG.Messages;
using mRemoteNG.UI.Window;

namespace mRemoteNG.UI.Window
{
    [SupportedOSPlatform("windows")]
    public class BaseWindow : DockContent
    {
        private Bitmap? _windowGlyph;
        private Icon? _windowIcon;

        protected void SetWindowGlyph(Bitmap glyph)
        {
            _windowGlyph = glyph;
            var previous = _windowIcon;
            Icon = _windowIcon = Resources.ImageConverter.GetImageAsIcon(glyph);
            previous?.Dispose();
        }

        private void OnThemeChanged()
        {
            if (IsDisposed || Disposing) return;
            if (_windowGlyph != null) SetWindowGlyph(_windowGlyph);
            ApplyTheme();
        }

        public BaseWindow()
        {
            ThemeManager.getInstance().ThemeChanged += OnThemeChanged;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                ThemeManager.getInstance().ThemeChanged -= OnThemeChanged;
                _windowIcon?.Dispose();
                _windowIcon = null;
            }
            base.Dispose(disposing);
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            base.OnFormClosed(e);
            if (this is not ConnectionWindow)
                InterfaceFont.ReleaseNativeFonts(this);
        }

        protected override void OnLoad(System.EventArgs e)
        {
            bool options = this is OptionsWindow;
            using (options ? new App.Diagnostics.OptionsLoadSpan(App.Diagnostics.OptionsLoadStage.WindowLoadHandlers) : null)
                base.OnLoad(e);
            if (this is not ConnectionWindow)
            {
                using (var font = InterfaceFont.Create(Properties.OptionsAppearancePage.Default.UIFontFamily,
                    Properties.OptionsAppearancePage.Default.UIFontSize, (System.Drawing.FontStyle)Properties.OptionsAppearancePage.Default.UIFontStyle))
                using (options ? new App.Diagnostics.OptionsLoadSpan(App.Diagnostics.OptionsLoadStage.LoadFontApply) : null)
                    InterfaceFont.Apply(this, font, layoutWhenUnchanged: false);
                using (options ? new App.Diagnostics.OptionsLoadSpan(App.Diagnostics.OptionsLoadStage.LoadAdaptive) : null)
                    AdaptiveLayout.Prepare(this);
                using (options ? new App.Diagnostics.OptionsLoadSpan(App.Diagnostics.OptionsLoadStage.LoadFit) : null)
                    AdaptiveLayout.FitWorkingArea(this);
            }
        }

        protected override void OnDpiChanged(DpiChangedEventArgs e)
        {
            base.OnDpiChanged(e);
            if (this is not ConnectionWindow)
            {
                using var font = InterfaceFont.Create(Properties.OptionsAppearancePage.Default.UIFontFamily,
                    Properties.OptionsAppearancePage.Default.UIFontSize, (System.Drawing.FontStyle)Properties.OptionsAppearancePage.Default.UIFontStyle);
                InterfaceFont.Apply(this, font);
                AdaptiveLayout.FitWorkingArea(this);
            }
        }

        #region Private Variables

        //private WindowType _WindowType;
        //private DockContent _DockPnl;
        private ThemeManager? _themeManager;

        #endregion

        #region Public Properties

        protected WindowType WindowType { get; set; }

        protected DockContent? DockPnl { get; set; }

        #endregion

        #region Public Methods

        public void SetFormText(string t)
        {
            Text = t;
            TabText = t;
        }

        protected override bool ProcessCmdKey(ref System.Windows.Forms.Message msg, Keys keyData)
        {
            // Handle Ctrl+Tab and Ctrl+PgDn to navigate to next tab
            if (keyData == (Keys.Control | Keys.Tab) || keyData == (Keys.Control | Keys.PageDown))
            {
                if (this is ConnectionWindow connectionWindow)
                {
                    connectionWindow.NavigateToNextTab();
                    return true;
                }
            }

            // Handle Ctrl+Shift+Tab and Ctrl+PgUp to navigate to previous tab
            if (keyData == (Keys.Control | Keys.Shift | Keys.Tab) || keyData == (Keys.Control | Keys.PageUp))
            {
                if (this is ConnectionWindow connectionWindow)
                {
                    connectionWindow.NavigateToPreviousTab();
                    return true;
                }
            }

            // Handle Ctrl+F to find in session output (SSH/Telnet)
            if (keyData == (Keys.Control | Keys.F))
            {
                if (this is ConnectionWindow connectionWindow)
                {
                    connectionWindow.FindInSession();
                    return true;
                }
            }

            return base.ProcessCmdKey(ref msg, keyData);
        }

        #endregion

        protected internal virtual void ApplyTheme()
        {
            if (IsDisposed || Disposing) return;
            _themeManager = ThemeManager.getInstance();
            if (!_themeManager.ActiveAndExtended || _themeManager.ActiveTheme.ExtendedPalette is not { } palette)
            {
                ResetBackColor();
                ResetForeColor();
                return;
            }
            BackColor = palette.getColor("Dialog_Background");
            ForeColor = palette.getColor("Dialog_Foreground");
        }


        #region Private Methods

        /*
                private void Base_Load(object sender, EventArgs e)
                {
                    FrmMain.Default.ShowHidePanelTabs();
                }
        */

        /*
                private void Base_FormClosed(object sender, System.Windows.Forms.FormClosedEventArgs e)
                {
                    FrmMain.Default.ShowHidePanelTabs(this);
                }
        */

        #endregion

        private void InitializeComponent()
        {
            this.SuspendLayout();
            // 
            // BaseWindow
            // 
            this.ClientSize = new System.Drawing.Size(284, 261);
            this.Font = new System.Drawing.Font("Segoe UI", 8.25F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point, ((byte)(0)));
            this.Name = "BaseWindow";
            this.ResumeLayout(false);
        }
    }
}
