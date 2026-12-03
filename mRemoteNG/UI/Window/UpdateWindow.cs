using mRemoteNG.App;
using mRemoteNG.App.Update;
using mRemoteNG.Messages;
using mRemoteNG.Resources.Language;
using mRemoteNG.Themes;

using System;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.Versioning;
using System.Threading.Tasks;
using System.Windows.Forms;

using WeifenLuo.WinFormsUI.Docking;

namespace mRemoteNG.UI.Window
{
    [SupportedOSPlatform("windows")]
    public partial class UpdateWindow : BaseWindow
    {
        private AppUpdater? _appUpdate;
        private ThemeManager? _themeManager;
        //private bool _isUpdateDownloadHandlerDeclared;

        #region Public Methods

        public UpdateWindow() : this(new DockContent())
        {
        }

        public UpdateWindow(DockContent panel)
        {
            WindowType = WindowType.Update;
            DockPnl = panel;
            InitializeComponent();
            Icon = Resources.ImageConverter.GetImageAsIcon(Properties.Resources.RunUpdate_16x);
            FontOverrider.FontOverride(this);
        }

        /// <summary>
        /// Checks for updates and displays the results in the window.
        /// Call this method when you want to trigger an update check.
        /// </summary>
        public async Task PerformUpdateCheckAsync()
        {
            await CheckForUpdateAsync();
        }

        #endregion

        #region Form Stuff

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _themeManager = null;
            }

            base.Dispose(disposing);
        }

        private async void Update_Load(object sender, EventArgs e)
        {
            _themeManager = ThemeManager.getInstance();
            ApplyTheme();
            ApplyLanguage();
        }

        protected internal override void ApplyTheme()
        {
            base.ApplyTheme();
            if (txtChangeLog == null || IsDisposed || Disposing) return;
            ThemeManager themeManager = ThemeManager.getInstance();
            if (!themeManager.ActiveAndExtended || themeManager.ActiveTheme.ExtendedPalette is not { } palette)
            {
                txtChangeLog.ResetBackColor();
                txtChangeLog.ResetForeColor();
                return;
            }
            txtChangeLog.BackColor = palette.getColor("Dialog_Background");
            txtChangeLog.ForeColor = palette.getColor("Dialog_Foreground");
        }

        private void ApplyLanguage()
        {
            Text = Language.MenuItem_CheckForUpdates;
            TabText = Language.MenuItem_CheckForUpdates;
            btnCheckForUpdate.Text = Language.CheckAgain;
            btnDownload.Text = Language.Download;
            lblChangeLogLabel.Text = Language.Changelog;
            lblInstalledVersion.Text = Language.Version;
            lblInstalledVersionLabel.Text = $"{Language.Version}:";
            lblLatestVersion.Text = Language.Version;
            lblLatestVersionLabel.Text = $"{Language.AvailableVersion}:";
        }

        private async void btnCheckForUpdate_Click(object sender, EventArgs e)
        {
            await CheckForUpdateAsync();
        }

        private void btnDownload_Click(object sender, EventArgs e)
        {
            OpenReleasePage();
        }

        #endregion

        #region Private Methods

        private async Task CheckForUpdateAsync()
        {
            if (_appUpdate == null)
            {
                _appUpdate = new AppUpdater();
                //_appUpdate.Load += _appUpdate.Update_Load;
            }
            else if (_appUpdate.IsGetUpdateInfoRunning)
            {
                return;
            }

            lblStatus.Text = Language.MenuItem_CheckForUpdates;
            lblStatus.ForeColor = SystemColors.WindowText;
            lblLatestVersionLabel.Visible = false;
            lblInstalledVersion.Visible = false;
            lblInstalledVersionLabel.Visible = false;
            lblLatestVersion.Visible = false;
            btnCheckForUpdate.Visible = false;

            SetVisibilityOfUpdateControls(false);

            try
            {
                await _appUpdate.GetUpdateInfoAsync();

                lblInstalledVersion.Text = Application.ProductVersion;
                lblInstalledVersion.Visible = true;
                lblInstalledVersionLabel.Visible = true;
                btnCheckForUpdate.Visible = true;

                if (_appUpdate.IsUpdateAvailable())
                {
                    lblStatus.Text = Language.UpdateAvailable;
                    lblStatus.ForeColor = Color.OrangeRed;
                    SetVisibilityOfUpdateControls(true);

                    UpdateInfo? updateInfo = _appUpdate.CurrentUpdateInfo;
                    if (updateInfo == null) return;
                    lblLatestVersion.Text = updateInfo.Version?.ToString() ?? string.Empty;
                    lblLatestVersionLabel.Visible = true;
                    lblLatestVersion.Visible = true;

                    if (updateInfo.IsGitHubSource && !string.IsNullOrEmpty(updateInfo.ChangeLogBody))
                    {
                        txtChangeLog.Text = updateInfo.ChangeLogBody.Replace("\n", Environment.NewLine);
                    }
                    else
                    {
                        try
                        {
                            string changeLog = await _appUpdate.GetChangeLogAsync();
                            txtChangeLog.Text = changeLog.Replace("\n", Environment.NewLine);
                        }
                        catch (Exception ex)
                        {
                            Runtime.MessageCollector?.AddExceptionStackTrace(Language.UpdateGetChangeLogFailed, ex);
                        }
                    }

                    btnDownload.Focus();
                }
                else
                {
                    lblStatus.Text = Language.NoUpdateAvailable;
                    lblStatus.ForeColor = Color.ForestGreen;

                    if (_appUpdate.CurrentUpdateInfo == null) return;
                    UpdateInfo updateInfo = _appUpdate.CurrentUpdateInfo;
                    if (!updateInfo.IsValid || updateInfo.Version == null) return;
                    lblLatestVersion.Text = updateInfo.Version.ToString();
                    lblLatestVersionLabel.Visible = true;
                    lblLatestVersion.Visible = true;
                }
            }
            catch (Exception ex)
            {
                lblStatus.Text = Language.CheckFailed;
                lblStatus.ForeColor = Color.OrangeRed;

                Runtime.MessageCollector?.AddExceptionStackTrace(Language.UpdateCheckCompleteFailed, ex);
            }
        }

        private void SetVisibilityOfUpdateControls(bool visible)
        {
            lblChangeLogLabel.Visible = visible;
            txtChangeLog.Visible = visible;
            btnDownload.Visible = visible;
        }

        // This fork distributes via GitHub Releases; "download" opens the release page in the
        // browser rather than fetching/installing an MSI in-app.
        private void OpenReleasePage()
        {
            try
            {
                Uri? releasePageUrl = _appUpdate?.CurrentUpdateInfo?.ReleasePageUrl;
                if (releasePageUrl != null && !releasePageUrl.IsFile && !releasePageUrl.IsUnc && !releasePageUrl.IsLoopback
                    && (releasePageUrl.Scheme.Equals("https", StringComparison.OrdinalIgnoreCase)
                        || releasePageUrl.Scheme.Equals("http", StringComparison.OrdinalIgnoreCase)))
                    Process.Start(new ProcessStartInfo { FileName = releasePageUrl.ToString(), UseShellExecute = true });
            }
            catch (Exception ex)
            {
                Runtime.MessageCollector?.AddExceptionStackTrace(Language.UpdateDownloadFailed, ex);
                Runtime.MessageCollector?.AddMessage(MessageClass.ErrorMsg, ex.Message);
            }
        }

        #endregion
    }
}
