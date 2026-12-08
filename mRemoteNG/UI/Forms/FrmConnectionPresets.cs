using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Runtime.Versioning;
using System.Windows.Forms;
using mRemoteNG.Config;
using mRemoteNG.Connection;
using mRemoteNG.Resources.Language;

namespace mRemoteNG.UI.Forms
{
    [SupportedOSPlatform("windows")]
    public class FrmConnectionPresets : ResponsiveForm
    {
        private readonly ConnectionPresetService _presetService;
        private readonly IReadOnlyList<ConnectionInfo> _selectedConnections;

        private readonly ListBox _presetListBox = new();
        private readonly TextBox _presetNameTextBox = new();
        private readonly Button _savePresetButton = new();
        private readonly Button _applyPresetButton = new();
        private readonly Button _deletePresetButton = new();
        private readonly Button _closeButton = new();
        private readonly Label _statusLabel = new();

        public bool PresetApplied { get; private set; }

        public FrmConnectionPresets(
            ConnectionPresetService presetService,
            IEnumerable<ConnectionInfo> selectedConnections)
        {
            _presetService = presetService ?? throw new ArgumentNullException(nameof(presetService));
            _selectedConnections = selectedConnections?.Where(connection => connection != null).ToList() ?? [];

            InitializeComponent();
            LoadPresetNames();
            UpdateButtonState();

            if (_selectedConnections.Count == 0)
            {
                SetStatus(Language.PresetNoConnectionsSelected);
            }
        }

        private void InitializeComponent()
        {
            Text = Language.ConnectionPresetsTitle;
            ClientSize = new Size(460, 360);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;

            Label presetsLabel = new()
            {
                AutoSize = true,
                Location = new Point(12, 12),
                Text = Language.AvailablePresets
            };

            _presetListBox.Location = new Point(12, 32);
            _presetListBox.Size = new Size(200, 250);
            _presetListBox.SelectedIndexChanged += PresetListBox_SelectedIndexChanged;

            Label presetNameLabel = new()
            {
                AutoSize = true,
                Location = new Point(225, 12),
                Text = Language.PresetNameLabel
            };

            _presetNameTextBox.Location = new Point(225, 32);
            _presetNameTextBox.Size = new Size(220, 23);
            _presetNameTextBox.TextChanged += PresetNameTextBox_TextChanged;

            _savePresetButton.Location = new Point(225, 67);
            _savePresetButton.Size = new Size(220, 30);
            _savePresetButton.Text = Language.PresetSaveUpdateFromSelection;
            _savePresetButton.Click += SavePresetButton_Click;

            _applyPresetButton.Location = new Point(225, 107);
            _applyPresetButton.Size = new Size(220, 30);
            _applyPresetButton.Text = Language.PresetApplyToSelection;
            _applyPresetButton.Click += ApplyPresetButton_Click;

            _deletePresetButton.Location = new Point(225, 147);
            _deletePresetButton.Size = new Size(220, 30);
            _deletePresetButton.Text = Language.PresetDelete;
            _deletePresetButton.Click += DeletePresetButton_Click;

            _statusLabel.Location = new Point(12, 292);
            _statusLabel.Size = new Size(433, 52);
            _statusLabel.AutoEllipsis = true;
            _statusLabel.TextAlign = ContentAlignment.MiddleLeft;

            _closeButton.Location = new Point(370, 324);
            _closeButton.Size = new Size(75, 25);
            _closeButton.Text = Language._Close;
            _closeButton.Click += CloseButton_Click;

            AcceptButton = _applyPresetButton;
            CancelButton = _closeButton;

            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 7, Padding = new Padding(12) };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 45));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 55));
            for (int row = 0; row < 7; row++)
                layout.RowStyles.Add(new RowStyle(row == 5 ? SizeType.Percent : SizeType.AutoSize, row == 5 ? 100 : 0));
            layout.Controls.Add(presetsLabel, 0, 0);
            layout.Controls.Add(presetNameLabel, 1, 0);
            _presetListBox.Dock = DockStyle.Fill;
            layout.Controls.Add(_presetListBox, 0, 1);
            layout.SetRowSpan(_presetListBox, 5);
            _presetNameTextBox.Dock = DockStyle.Fill;
            layout.Controls.Add(_presetNameTextBox, 1, 1);
            Button[] actions = [_savePresetButton, _applyPresetButton, _deletePresetButton];
            for (int index = 0; index < actions.Length; index++)
            {
                actions[index].AutoSize = true;
                actions[index].Dock = DockStyle.Top;
                layout.Controls.Add(actions[index], 1, index + 2);
            }
            _statusLabel.AutoSize = true;
            _statusLabel.Dock = DockStyle.Fill;
            layout.Controls.Add(_statusLabel, 0, 6);
            _closeButton.AutoSize = true;
            _closeButton.Anchor = AnchorStyles.Right;
            layout.Controls.Add(_closeButton, 1, 6);
            Controls.Add(layout);
        }

        private void LoadPresetNames(string? selectedPresetName = null)
        {
            IReadOnlyList<string> presetNames = _presetService.GetPresetNames();

            _presetListBox.BeginUpdate();
            _presetListBox.Items.Clear();
            foreach (string presetName in presetNames)
            {
                _presetListBox.Items.Add(presetName);
            }
            _presetListBox.EndUpdate();

            if (!string.IsNullOrWhiteSpace(selectedPresetName))
            {
                int selectedIndex = _presetListBox.FindStringExact(selectedPresetName);
                if (selectedIndex >= 0)
                {
                    _presetListBox.SelectedIndex = selectedIndex;
                }
            }

            UpdateButtonState();
        }

        private void PresetListBox_SelectedIndexChanged(object? sender, EventArgs e)
        {
            if (_presetListBox.SelectedItem is string presetName)
            {
                _presetNameTextBox.Text = presetName;
            }

            UpdateButtonState();
        }

        private void PresetNameTextBox_TextChanged(object? sender, EventArgs e)
        {
            UpdateButtonState();
        }

        private void SavePresetButton_Click(object? sender, EventArgs e)
        {
            if (_selectedConnections.Count == 0)
            {
                SetStatus(Language.PresetNoConnectionsSelected);
                return;
            }

            string presetName = _presetNameTextBox.Text.Trim();
            if (string.IsNullOrWhiteSpace(presetName))
            {
                SetStatus(Language.PresetNameRequired);
                return;
            }

            bool saveSucceeded = _presetService.SavePreset(presetName, _selectedConnections[0]);
            if (!saveSucceeded)
            {
                SetStatus(Language.PresetSaveFailed);
                return;
            }

            LoadPresetNames(presetName);
            SetStatus(string.Format(CultureInfo.CurrentCulture, Language.PresetSavedFormat, presetName));
        }

        private void ApplyPresetButton_Click(object? sender, EventArgs e)
        {
            if (_presetListBox.SelectedItem is not string presetName)
            {
                SetStatus(Language.PresetSelectToApply);
                return;
            }

            bool applySucceeded = _presetService.ApplyPreset(presetName, _selectedConnections);
            if (!applySucceeded)
            {
                SetStatus(string.Format(CultureInfo.CurrentCulture, Language.PresetApplyFailedFormat, presetName));
                return;
            }

            PresetApplied = true;
            SetStatus(string.Format(CultureInfo.CurrentCulture, Language.PresetAppliedFormat, presetName, _selectedConnections.Count));
        }

        private void DeletePresetButton_Click(object? sender, EventArgs e)
        {
            if (_presetListBox.SelectedItem is not string presetName)
            {
                SetStatus(Language.PresetSelectToDelete);
                return;
            }

            bool deleted = _presetService.DeletePreset(presetName);
            if (!deleted)
            {
                SetStatus(string.Format(CultureInfo.CurrentCulture, Language.PresetDeleteFailedFormat, presetName));
                return;
            }

            _presetNameTextBox.Clear();
            LoadPresetNames();
            SetStatus(string.Format(CultureInfo.CurrentCulture, Language.PresetDeletedFormat, presetName));
        }

        private void CloseButton_Click(object? sender, EventArgs e)
        {
            Close();
        }

        private void SetStatus(string message)
        {
            _statusLabel.Text = message;
        }

        private void UpdateButtonState()
        {
            bool hasSelectedConnections = _selectedConnections.Count > 0;
            bool hasPresetName = !string.IsNullOrWhiteSpace(_presetNameTextBox.Text);
            bool hasSelectedPreset = _presetListBox.SelectedItem is string;

            _savePresetButton.Enabled = hasSelectedConnections && hasPresetName;
            _applyPresetButton.Enabled = hasSelectedConnections && hasSelectedPreset;
            _deletePresetButton.Enabled = hasSelectedPreset;
        }
    }
}
