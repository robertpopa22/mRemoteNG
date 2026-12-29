using System;
using System.ComponentModel;
using System.Drawing;
using System.Runtime.Versioning;
using System.Windows.Forms;
using mRemoteNG.Themes;

namespace mRemoteNG.UI.Forms.OptionsPages
{
    [SupportedOSPlatform("windows")]
    public class OptionsPage : UserControl
    {
        protected OptionsPage()
        {
            InitializeComponent();
            ThemeManager.getInstance().ThemeChanged += ApplyTheme;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                ThemeManager.getInstance().ThemeChanged -= ApplyTheme;
                InterfaceFont.ReleaseNativeFonts(this);
                PageIcon?.Dispose();
                PageIcon = null;
            }
            base.Dispose(disposing);
        }

        #region Public Properties

        // ReSharper disable once UnusedAutoPropertyAccessor.Global
        [Browsable(false)] public virtual string PageName { get; set; } = string.Empty;

        public virtual Icon? PageIcon { get; protected set; }
        public virtual Image? IconImage => PageIcon?.ToBitmap();

        /// <summary>
        /// Indicates whether the settings on this page have been modified.
        /// </summary>
        [Browsable(false)]
        public bool HasChanges { get; set; }

        /// <summary>
        /// True while programmatic initialization or reload is populating controls,
        /// suppressing <see cref="HasChanges"/> tracking.
        /// </summary>
        [Browsable(false)]
        internal bool IsLoadingSettings { get; set; }

        #endregion

        #region Public Methods

        public virtual void ApplyLanguage()
        {
        }

        public virtual void LoadSettings()
        {
        }

        public virtual void SaveSettings()
        {
        }

        public virtual void RevertSettings()
        {
        }

        /// <summary>
        /// Checks if registry settings were applied and disables the corresponding UI controls.
        /// If any settings are applied, it also displays an information label.
        /// </summary>
        public virtual void LoadRegistrySettings()
        {
        }

        #endregion

        protected internal virtual void ApplyTheme()
        {
            if (IsDisposed || Disposing) return;
            ThemeManager themeManager = ThemeManager.getInstance();
            if (!themeManager.ActiveAndExtended || themeManager.ActiveTheme.ExtendedPalette is not { } palette)
            {
                ResetBackColor();
                ResetForeColor();
                WindowTitleBar.ApplyControlWindowTheme(this, false);
                Invalidate(true);
                return;
            }
            BackColor = palette.getColor("Dialog_Background");
            ForeColor = palette.getColor("Dialog_Foreground");
            WindowTitleBar.ApplyControlWindowTheme(this, OsAppTheme.CaptionIsDark(themeManager.ActiveTheme));
            Invalidate(true);
        }

        private void InitializeComponent()
        {
            SuspendLayout();
            // 
            // OptionsPage
            // 
            AutoScaleDimensions = new SizeF(96F, 96F);
            AutoScaleMode = AutoScaleMode.Dpi;
            Name = "OptionsPage";
            ResumeLayout(false);
            global::mRemoteNG.Themes.InterfaceFont.AssignOwned(this, new Font("Segoe UI", 8.25F, FontStyle.Regular, GraphicsUnit.Point, 0));
        }

        /// <summary>
        /// Disables the specified control by setting its Enabled property to false.
        /// For TextBox controls, additionally sets the ReadOnly property based on the Enabled state.
        /// Does nothing if the control is null.
        /// </summary>
        /// <param name="control">The control to be disabled.</param>
        protected static void DisableControl(Control control)
        {
            if (control == null) return;

            control.Enabled = false;

            if (control is TextBox)
            {
                // If it's a TextBox, set the ReadOnly property
                ((TextBox)control).ReadOnly = control.Enabled;
            }
        }
    }
    internal class DropdownList(int argIndex, string argDisplay)
    {
        public int Index { get; set; } = argIndex;
        public string DisplayString { get; set; } = argDisplay;
    }
}