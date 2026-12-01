using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using mRemoteNG.App;
using mRemoteNG.Config;
using mRemoteNG.Config.Connections;
using mRemoteNG.Properties;
using mRemoteNG.Resources.Language;
using System.Runtime.Versioning;
using mRemoteNG.Config.Settings.Registry;
using mRemoteNG.UI.Controls;

namespace mRemoteNG.UI.Forms.OptionsPages
{
    [SupportedOSPlatform("windows")]
    public sealed partial class ConnectionsPage
    {
        #region Private Fields
        private OptRegistryConnectionsPage? pageRegSettingsInstance;
        private FrmMain? _frmMain;

        #endregion

        private MrngButton? _btnResetResolver;

        public ConnectionsPage()
        {
            InitializeComponent();
            ApplyTheme();
            PageIcon = Resources.ImageConverter.GetImageAsIcon(Properties.Resources.ASPWebSite_16x);

            /*
             * Comments added: Jun 15, 2024
             * These settings are not used on the settings page. It doesn't matter if they are set or not; nothing happens:
             * 1) chkSaveConnectionsAfterEveryEdit: never used
            */
            chkSaveConnectionsAfterEveryEdit.Visible = false; // Temporary hide control, never used, added: Jun 15, 2024

            BuildResetResolverButton();

            // Reload settings when page becomes visible to reflect any changes made outside the Options dialog
            VisibleChanged += ConnectionsPage_VisibleChanged;
        }

        /// <summary>
        /// Adds a "Reset connections-file picker" button. Clears the remembered
        /// resolver state (ConnectionFilePath / ResolvedConnectionFilePath /
        /// ResolvedCandidatesFingerprint) so the startup picker reappears on the
        /// next launch. Handy for support / testing and self-service when the
        /// user wants to switch profiles without digging through user.config.
        /// </summary>
        private void BuildResetResolverButton()
        {
            _btnResetResolver = new MrngButton
            {
                Name = "btnResetResolver",
                Text = Language.ResetConnectionsFilePicker,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Padding = new Padding(8, 4, 8, 4),
                Margin = new Padding(6, 12, 6, 6),
                Anchor = AnchorStyles.Top | AnchorStyles.Left,
            };
            _btnResetResolver.Location = new Point(6, pnlOptions.Controls.Cast<Control>().Max(control => control.Bottom) + 16);
            _btnResetResolver.Click += (_, _) => ResetConnectionsFilePicker();
            pnlOptions.Controls.Add(_btnResetResolver);
        }

        private static void ResetConnectionsFilePicker()
        {
            OptionsConnectionsPage.Default.ConnectionFilePath = string.Empty;
            OptionsConnectionsPage.Default.ResolvedConnectionFilePath = string.Empty;
            OptionsConnectionsPage.Default.ResolvedCandidatesFingerprint = string.Empty;
            // Also force the picker on the very next launch, even when only one
            // confCons.xml candidate exists — so the button is always useful,
            // not just when multiple files are present.
            OptionsConnectionsPage.Default.ForceConnectionsFilePickerOnNextStart = true;
            OptionsConnectionsPage.Default.Save();
            MessageBox.Show(
                Language.ConnectionsFilePickerCleared,
                "mRemoteNG",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
        }

        private void ConnectionsPage_VisibleChanged(object sender, EventArgs e)
        {
            if (Visible && !HasChanges && !IsLoadingSettings)
            {
                IsLoadingSettings = true;
                try
                {
                    LoadSettings();
                }
                finally
                {
                    IsLoadingSettings = false;
                }
            }
        }

        public override string PageName
        {
            get => Language.Connections;
            set { }
        }

        public override void ApplyLanguage()
        {
            base.ApplyLanguage();

            chkSingleClickOnConnectionOpensIt.Text = Language.SingleClickOnConnectionOpensIt;
            chkSingleClickOnOpenedConnectionSwitchesToIt.Text = Language.SingleClickOnOpenConnectionSwitchesToIt;
            chkConnectionTreeTrackActiveConnection.Text = Language.TrackActiveConnectionInConnectionTree;
            chkHostnameLikeDisplayName.Text = Language.SetHostnameLikeDisplayName;
            chkUseFilterSearch.Text = Language.FilterSearchMatchesInConnectionTree;
            chkPlaceSearchBarAboveConnectionTree.Text = Language.PlaceSearchBarAboveConnectionTree;
            chkDoNotTrimUsername.Text = Language.DoNotTrimUsername;
            chkSlowClickRename.Text = Language.SlowClickRenameEnabled;
            chkWatchConnectionFile.Text = Language.WatchConnectionFile;
            chkSaveConnectionsAfterEveryEdit.Text = Language.SaveConnectionsAfterEveryEdit;
            chkDoubleClickOpensNewConnection.Text = Language.DoubleClickOpensNewConnection;
            chkDefaultInheritance.Text = Language.NewConnectionsInheritAllByDefault;
            chkDisableTreeDragAndDrop.Text = Language.DisableTreeDragAndDrop;
            chkShowHostStatus.Text = Language.ShowHostReachabilityStatus;
            chkRequireIcmpEchoForHostStatus.Text = Language.RequireIcmpEchoForHostStatus;
            chkPinSmartGroupsToTop.Text = Language.PinSmartGroupsToTop;
            if (_btnResetResolver != null)
                _btnResetResolver.Text = Language.ResetConnectionsFilePicker;

            lblRdpReconnectionCount.Text = Language.RdpReconnectCount;
            lblRDPConTimeout.Text = Language.RdpOverallConnectionTimeout;
            lblAutoSave1.Text = Language.AutoSaveEvery;

            lblClosingConnections.Text = Language.ClosingConnections;
            radCloseWarnAll.Text = Language._CloseWarnAll;
            radCloseWarnMultiple.Text = Language.RadioCloseWarnMultiple;
            radCloseWarnExit.Text = Language.RadioCloseWarnExit;
            radCloseWarnNever.Text = Language.RadioCloseWarnNever;

            lblRegistrySettingsUsedInfo.Text = Language.OptionsCompanyPolicyMessage;
        }

        public override void LoadSettings()
        {
            chkSingleClickOnConnectionOpensIt.Checked = Settings.Default.SingleClickOnConnectionOpensIt;
            chkSingleClickOnOpenedConnectionSwitchesToIt.Checked = Settings.Default.SingleClickSwitchesToOpenConnection;
            chkConnectionTreeTrackActiveConnection.Checked = Settings.Default.TrackActiveConnectionInConnectionTree;
            chkHostnameLikeDisplayName.Checked = Settings.Default.SetHostnameLikeDisplayName;

            chkUseFilterSearch.Checked = Settings.Default.UseFilterSearch;
            chkPlaceSearchBarAboveConnectionTree.Checked = Settings.Default.PlaceSearchBarAboveConnectionTree;
            chkDoNotTrimUsername.Checked = Settings.Default.DoNotTrimUsername;
            chkSlowClickRename.Checked = Settings.Default.SlowClickRenameEnabled;
            chkWatchConnectionFile.Checked = Properties.OptionsConnectionsPage.Default.WatchConnectionFile;
            chkDoubleClickOpensNewConnection.Checked = Settings.Default.DoubleClickOpensNewConnection;
            chkDefaultInheritance.Checked = Settings.Default.InhDefaultEverythingInherited;
            chkDisableTreeDragAndDrop.Checked = Settings.Default.DisableTreeDragAndDrop;
            chkShowHostStatus.Checked = Properties.OptionsConnectionsPage.Default.ShowHostStatus;
            chkRequireIcmpEchoForHostStatus.Checked = Properties.OptionsConnectionsPage.Default.RequireIcmpEchoForHostStatus;
            chkPinSmartGroupsToTop.Checked = Properties.OptionsConnectionsPage.Default.PinSmartGroupsToTop;

            numRdpReconnectionCount.Value = Convert.ToDecimal(Settings.Default.RdpReconnectionCount);
            numRDPConTimeout.Value = Convert.ToDecimal(Settings.Default.ConRDPOverallConnectionTimeout);
            numAutoSave.Value = Convert.ToDecimal(Properties.OptionsBackupPage.Default.AutoSaveEveryMinutes);

            // Load ConfirmCloseConnection setting
            switch (Settings.Default.ConfirmCloseConnection)
            {
                case (int)ConfirmCloseEnum.Never:
                    radCloseWarnNever.Checked = true;
                    break;
                case (int)ConfirmCloseEnum.Exit:
                    radCloseWarnExit.Checked = true;
                    break;
                case (int)ConfirmCloseEnum.Multiple:
                    radCloseWarnMultiple.Checked = true;
                    break;
                case (int)ConfirmCloseEnum.All:
                    radCloseWarnAll.Checked = true;
                    break;
                default:
                    radCloseWarnAll.Checked = true;
                    break;
            }

            if (Properties.OptionsBackupPage.Default.SaveConnectionsFrequency == (int)ConnectionsBackupFrequencyEnum.Unassigned)
            {
                if (Properties.OptionsBackupPage.Default.SaveConnectionsAfterEveryEdit)
                {
                    Properties.OptionsBackupPage.Default.SaveConnectionsFrequency = (int)ConnectionsBackupFrequencyEnum.OnEdit;
                }
                else if (Properties.OptionsBackupPage.Default.SaveConsOnExit)
                {
                    Properties.OptionsBackupPage.Default.SaveConnectionsFrequency = (int)ConnectionsBackupFrequencyEnum.OnExit;
                }
                else
                {
                    Properties.OptionsBackupPage.Default.SaveConnectionsFrequency = (int)ConnectionsBackupFrequencyEnum.Never;
                }
            }
        }

        public override void SaveSettings()
        {
            Properties.Settings.Default.SingleClickOnConnectionOpensIt = chkSingleClickOnConnectionOpensIt.Checked;
            Properties.Settings.Default.SingleClickSwitchesToOpenConnection = chkSingleClickOnOpenedConnectionSwitchesToIt.Checked;
            Properties.Settings.Default.TrackActiveConnectionInConnectionTree = chkConnectionTreeTrackActiveConnection.Checked;
            Properties.Settings.Default.SetHostnameLikeDisplayName = chkHostnameLikeDisplayName.Checked;

            Properties.Settings.Default.UseFilterSearch = chkUseFilterSearch.Checked;
            Properties.Settings.Default.PlaceSearchBarAboveConnectionTree = chkPlaceSearchBarAboveConnectionTree.Checked;
            Properties.Settings.Default.DoNotTrimUsername = chkDoNotTrimUsername.Checked;
            Properties.Settings.Default.SlowClickRenameEnabled = chkSlowClickRename.Checked;
            Properties.OptionsConnectionsPage.Default.WatchConnectionFile = chkWatchConnectionFile.Checked;
            Properties.Settings.Default.DoubleClickOpensNewConnection = chkDoubleClickOpensNewConnection.Checked;
            Properties.Settings.Default.InhDefaultEverythingInherited = chkDefaultInheritance.Checked;
            Properties.Settings.Default.DisableTreeDragAndDrop = chkDisableTreeDragAndDrop.Checked;
            Properties.OptionsConnectionsPage.Default.ShowHostStatus = chkShowHostStatus.Checked;
            Properties.OptionsConnectionsPage.Default.RequireIcmpEchoForHostStatus = chkRequireIcmpEchoForHostStatus.Checked;
            Properties.OptionsConnectionsPage.Default.PinSmartGroupsToTop = chkPinSmartGroupsToTop.Checked;
            Properties.OptionsConnectionsPage.Default.Save();
            Runtime.StartHostStatusMonitorIfEnabled();

            Properties.Settings.Default.RdpReconnectionCount = (int)numRdpReconnectionCount.Value;
            Properties.Settings.Default.ConRDPOverallConnectionTimeout = (int)numRDPConTimeout.Value;
            Properties.OptionsBackupPage.Default.AutoSaveEveryMinutes = (int)numAutoSave.Value;
            if (FrmMain.IsCreated)
            {
                _frmMain ??= FrmMain.Default;
                if (Properties.OptionsBackupPage.Default.AutoSaveEveryMinutes > 0)
                {
                    _frmMain.tmrAutoSave.Interval = Properties.OptionsBackupPage.Default.AutoSaveEveryMinutes * 60000;
                    _frmMain.tmrAutoSave.Enabled = true;
                }
                else
                {
                    _frmMain.tmrAutoSave.Enabled = false;
                }
            }

            // Save ConfirmCloseConnection setting
            if (radCloseWarnNever.Checked)
            {
                Settings.Default.ConfirmCloseConnection = (int)ConfirmCloseEnum.Never;
            }
            else if (radCloseWarnExit.Checked)
            {
                Settings.Default.ConfirmCloseConnection = (int)ConfirmCloseEnum.Exit;
            }
            else if (radCloseWarnMultiple.Checked)
            {
                Settings.Default.ConfirmCloseConnection = (int)ConfirmCloseEnum.Multiple;
            }
            else if (radCloseWarnAll.Checked)
            {
                Settings.Default.ConfirmCloseConnection = (int)ConfirmCloseEnum.All;
            }
        }

        public override void LoadRegistrySettings()
        {
            Type settingsType = typeof(OptRegistryConnectionsPage);
            RegistryLoader.RegistrySettings.TryGetValue(settingsType, out var settings);
            pageRegSettingsInstance = settings as OptRegistryConnectionsPage;

            // If registry settings don't exist, create a default instance to prevent null reference exceptions
            if (pageRegSettingsInstance == null)
            {
                pageRegSettingsInstance = new OptRegistryConnectionsPage();
                Logger.Instance.Log?.Debug("[ConnectionsPage.LoadRegistrySettings] pageRegSettingsInstance was null, created default instance");
            }

            RegistryLoader.Cleanup(settingsType);

            // ***
            // Disable controls based on the registry settings.
            //
            if (pageRegSettingsInstance.SingleClickOnConnectionOpensIt.IsSet)
                DisableControl(chkSingleClickOnConnectionOpensIt);

            if (pageRegSettingsInstance.SingleClickSwitchesToOpenConnection.IsSet)
                DisableControl(chkSingleClickOnOpenedConnectionSwitchesToIt);

            if (pageRegSettingsInstance.TrackActiveConnectionInConnectionTree.IsSet)
                DisableControl(chkConnectionTreeTrackActiveConnection);

            if (pageRegSettingsInstance.SetHostnameLikeDisplayName.IsSet)
                DisableControl(chkHostnameLikeDisplayName);

            if (pageRegSettingsInstance.UseFilterSearch.IsSet)
                DisableControl(chkUseFilterSearch);

            if (pageRegSettingsInstance.PlaceSearchBarAboveConnectionTree.IsSet)
                DisableControl(chkPlaceSearchBarAboveConnectionTree);

            if (pageRegSettingsInstance.DoNotTrimUsername.IsSet)
                DisableControl(chkDoNotTrimUsername);

            if (pageRegSettingsInstance.SlowClickRenameEnabled.IsSet)
                DisableControl(chkSlowClickRename);

            if (pageRegSettingsInstance.RdpReconnectionCount.IsSet)
                DisableControl(numRdpReconnectionCount);

            if (pageRegSettingsInstance.ConRDPOverallConnectionTimeout.IsSet)
                DisableControl(numRDPConTimeout);

            if (pageRegSettingsInstance.AutoSaveEveryMinutes.IsSet)
                DisableControl(numAutoSave);

            // Updates the visibility of the information label indicating whether registry settings are used.
            lblRegistrySettingsUsedInfo.Visible = ShowRegistrySettingsUsedInfo();
        }

        /// <summary>
        /// Checks if specific registry settings related to appearence page are used.
        /// </summary>
        public bool ShowRegistrySettingsUsedInfo()
        {
            if (pageRegSettingsInstance == null)
                return false;

            return pageRegSettingsInstance.SingleClickOnConnectionOpensIt.IsSet
                || pageRegSettingsInstance.SingleClickSwitchesToOpenConnection.IsSet
                || pageRegSettingsInstance.TrackActiveConnectionInConnectionTree.IsSet
                || pageRegSettingsInstance.SetHostnameLikeDisplayName.IsSet
                || pageRegSettingsInstance.UseFilterSearch.IsSet
                || pageRegSettingsInstance.PlaceSearchBarAboveConnectionTree.IsSet
                || pageRegSettingsInstance.DoNotTrimUsername.IsSet
                || pageRegSettingsInstance.SlowClickRenameEnabled.IsSet
                || pageRegSettingsInstance.RdpReconnectionCount.IsSet
                || pageRegSettingsInstance.ConRDPOverallConnectionTimeout.IsSet
                || pageRegSettingsInstance.AutoSaveEveryMinutes.IsSet;
        }
    }
}
