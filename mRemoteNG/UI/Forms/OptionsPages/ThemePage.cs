using System;
using System.Windows.Forms;
using mRemoteNG.Themes;
using System.Linq;
using System.Collections.Generic;
using BrightIdeasSoftware;
using mRemoteNG.Properties;
using mRemoteNG.UI.TaskDialog;
using mRemoteNG.Resources.Language;
using mRemoteNG.UI.Controls;
using System.Runtime.Versioning;

namespace mRemoteNG.UI.Forms.OptionsPages
{
    [SupportedOSPlatform("windows")]
    public sealed partial class ThemePage
    {
        #region Private Fields

        private readonly ThemeManager _themeManager;
        private bool _oriActiveTheming;
        private bool _originalFollowOs;
        private string _originalManualThemeName = "";
        private ThemeInfo? _oriActiveTheme;
        // A live preview changed the theme settings since they were last loaded or saved.
        private bool _previewPending;
        private readonly List<ThemeInfo> modifiedThemes = [];
        private MrngCheckBox? chkFollowOsTheme;
        private readonly Label _paletteHint = new()
        {
            AutoSize = true, Dock = DockStyle.Top, Padding = new Padding(8),
            Text = Language.ThemeNoEditableColors
        };
        private bool _followOsChanging;

        #endregion

        public ThemePage()
        {
            InitializeComponent();
            tlpMain.Controls.Add(_paletteHint, 0, 1);
            AddFollowOsCheckbox();
            PageIcon = Resources.ImageConverter.GetImageAsIcon(Properties.Resources.AppearanceEditor_16x);
            _themeManager = ThemeManager.getInstance();
            CaptureCommittedState();
        }

        public override string PageName
        {
            get => Language.Theme;
            set { }
        }

        public override void ApplyLanguage()
        {
            base.ApplyLanguage();

            btnThemeDelete.Text = Language._Delete;
            btnThemeNew.Text = Language._New;
            labelRestart.Text = Language.ThemeChangesAppliedLive;
            keyCol.Text = Language.ThemeElementColumn;
            ColorCol.Text = Language.Color;
            ColorNameCol.Text = Language.ThemeColorNameColumn;
            _paletteHint.Text = Language.ThemeNoEditableColors;
            if (chkFollowOsTheme != null)
                chkFollowOsTheme.Text = Language.MatchWindowsAppTheme;
        }

        protected internal override void ApplyTheme()
        {
            base.ApplyTheme();
            ThemeManager themeManager = ThemeManager.getInstance();
            if (!themeManager.ThemingActive)
                return;
            // Only when the OS theme actually moved the selection: LoadSettings has just selected
            // the active theme and filled its palette, and refilling it here doubled that work.
            if (Properties.OptionsThemePage.Default.FollowOsTheme && cboTheme.Items.Count > 0 &&
                !ReferenceEquals(cboTheme.SelectedItem, themeManager.ActiveTheme))
            {
                cboTheme.SelectedItem = themeManager.ActiveTheme;
                cboTheme_SelectionChangeCommitted(this, EventArgs.Empty);
            }
        }

        public override void LoadSettings()
        {
            //At first we cannot create or delete themes, depends later on the type of selected theme
            btnThemeNew.Enabled = false;
            btnThemeDelete.Enabled = false;
            //Load the list of themes
            using (new App.Diagnostics.OptionsLoadSpan(App.Diagnostics.OptionsLoadStage.ThemeList, nameof(ThemePage)))
            {
                cboTheme.Items.Clear();
                cboTheme.DisplayMember = "Name";
                // ReSharper disable once CoVariantArrayConversion
                cboTheme.Items.AddRange(_themeManager.LoadThemes().OrderBy(x => x.Name, StringComparer.Ordinal).ToArray());
                cboTheme.SelectedItem = _themeManager.ActiveTheme;
            }
            // Store the original state for reverting, unless a preview is still pending
            if (!_previewPending)
                CaptureCommittedState();
            if (chkFollowOsTheme != null)
            {
                _followOsChanging = true;
                chkFollowOsTheme.Checked = Properties.OptionsThemePage.Default.FollowOsTheme;
                _followOsChanging = false;
                cboTheme.Enabled = !chkFollowOsTheme.Checked;
            }
            using (new App.Diagnostics.OptionsLoadSpan(App.Diagnostics.OptionsLoadStage.ThemeSelect, nameof(ThemePage)))
                cboTheme_SelectionChangeCommitted(this, EventArgs.Empty);

            // Every load used to add one more copy of this handler (each reopen and each Cancel),
            // so after N loads every palette cell was formatted N times.
            listPalette.FormatCell -= ListPalette_FormatCell;
            listPalette.FormatCell += ListPalette_FormatCell; //Color cell formatter

            // Apply the current theme to the panel on load
            using (new App.Diagnostics.OptionsLoadSpan(App.Diagnostics.OptionsLoadStage.ThemeApply, nameof(ThemePage)))
                ApplyTheme();
        }

        private void ListPalette_FormatCell(object sender, FormatCellEventArgs e)
        {
            if (e.ColumnIndex != ColorCol.Index) return;
            PseudoKeyColor colorElem = (PseudoKeyColor)e.Model;
            e.SubItem.BackColor = colorElem.Value;
        }


        public override void SaveSettings()
        {
            base.SaveSettings();

            Properties.OptionsThemePage.Default.ThemingActive = true;
            if (chkFollowOsTheme != null)
                Properties.OptionsThemePage.Default.FollowOsTheme = chkFollowOsTheme.Checked;

            // Apply the selected theme live without requiring a restart
            if (cboTheme.SelectedItem != null && !Properties.OptionsThemePage.Default.FollowOsTheme)
            {
                ThemeInfo selectedTheme = (ThemeInfo)cboTheme.SelectedItem;
                if (!Properties.OptionsThemePage.Default.ThemeName.Equals(selectedTheme.Name, StringComparison.Ordinal))
                {
                    Properties.OptionsThemePage.Default.ThemeName = selectedTheme.Name;
                    _themeManager.ActiveTheme = selectedTheme;
                }
            }

            foreach (ThemeInfo updatedTheme in modifiedThemes)
            {
                ThemeManager.updateTheme(updatedTheme);
            }

            Properties.OptionsThemePage.Default.Save();
            _previewPending = false;
            CaptureCommittedState();
        }

        private void CaptureCommittedState()
        {
            _originalFollowOs = Properties.OptionsThemePage.Default.FollowOsTheme;
            _originalManualThemeName = Properties.OptionsThemePage.Default.ThemeName ?? "";
            _oriActiveTheming = _themeManager.ThemingActive;
            _oriActiveTheme = _themeManager.ActiveTheme;
        }

        public override void RevertSettings()
        {
            base.RevertSettings();
            // Clear the modified themes list without saving
            modifiedThemes.Clear();
            if (!_previewPending)
                return;
            _previewPending = false;

            if (_themeManager.ThemingActive != _oriActiveTheming)
                _themeManager.ThemingActive = _oriActiveTheming;
            Properties.OptionsThemePage.Default.FollowOsTheme = _originalFollowOs;
            if (chkFollowOsTheme != null)
            {
                _followOsChanging = true;
                chkFollowOsTheme.Checked = _originalFollowOs;
                _followOsChanging = false;
                cboTheme.Enabled = !_originalFollowOs;
            }

            // Restore the original theme: the current Windows theme when following it, else the
            // theme that was active, unless it was deleted meanwhile
            ThemeInfo[] themes = _themeManager.LoadThemes().OrderBy(x => x.Name, StringComparer.Ordinal).ToArray();
            if (_originalFollowOs)
                _themeManager.ApplyOperatingSystemTheme();
            else if (_oriActiveTheme != null &&
                     themes.FirstOrDefault(t => string.Equals(t.Name, _oriActiveTheme.Name, StringComparison.Ordinal)) is { } original)
                _themeManager.ActiveTheme = original;
            // Reload the theme list to reflect the original state
            cboTheme.Items.Clear();
            cboTheme.Items.AddRange(themes);
            cboTheme.SelectedItem = _themeManager.ActiveTheme;
            cboTheme_SelectionChangeCommitted(this, EventArgs.Empty);
            Properties.OptionsThemePage.Default.ThemeName = _originalManualThemeName;
        }

        private void AddFollowOsCheckbox()
        {
            chkFollowOsTheme = new MrngCheckBox
            {
                Name = "chkFollowOsTheme",
                AutoSize = true,
                Dock = DockStyle.Fill,
                Text = Language.MatchWindowsAppTheme
            };
            tableLayoutPanel1.RowCount = 3;
            tableLayoutPanel1.RowStyles[0].SizeType = SizeType.AutoSize;
            tableLayoutPanel1.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            tableLayoutPanel1.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            tableLayoutPanel1.Controls.Add(chkFollowOsTheme, 0, 2);
            tableLayoutPanel1.SetColumnSpan(chkFollowOsTheme, 3);
            tlpMain.RowStyles[0] = new RowStyle(SizeType.AutoSize);
            tableLayoutPanel1.AutoSize = true;
            tableLayoutPanel1.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            tableLayoutPanel1.SizeChanged += FitThemePicker;
            cboTheme.FontChanged += FitThemePicker;
            VisibleChanged += FitThemePicker;
            keyCol.AspectGetter = model => PaletteText((PseudoKeyColor)model, _stackPalette);
            listPalette.ClientSizeChanged += FitPalette;
            listPalette.FontChanged += FitPalette;
            listPalette.VisibleChanged += FitPalette;
            FitThemePicker(this, EventArgs.Empty);
            chkFollowOsTheme.CheckedChanged += (_, _) =>
            {
                if (_followOsChanging || chkFollowOsTheme == null)
                    return;
                _previewPending = true;
                Properties.OptionsThemePage.Default.FollowOsTheme = chkFollowOsTheme.Checked;
                cboTheme.Enabled = !chkFollowOsTheme.Checked;
                if (chkFollowOsTheme.Checked)
                    _themeManager.ApplyOperatingSystemTheme();
                else
                {
                    string saved = Properties.OptionsThemePage.Default.ThemeName ?? "";
                    ThemeInfo? savedTheme = _themeManager.LoadThemes()
                        .FirstOrDefault(t => string.Equals(t.Name, saved, StringComparison.Ordinal));
                    if (savedTheme != null)
                        _themeManager.ActiveTheme = savedTheme;
                }
                cboTheme.SelectedItem = _themeManager.ActiveTheme;
                cboTheme_SelectionChangeCommitted(this, EventArgs.Empty);
            };
        }

        private bool _stackPalette;
        private bool _fittingPalette;

        internal static string PaletteText(PseudoKeyColor entry, bool stacked)
        {
            if (!stacked) return entry.Key;
            var color = entry.Value;
            string hex = color.A == 255 ? $"{color.ToArgb() & 0xFFFFFF:X6}" : $"{color.ToArgb():X8}";
            return $"{entry.Key.Replace('_', ' ')}{Environment.NewLine}#{hex}";
        }

        private void FitPalette(object? sender, EventArgs e)
        {
            if (_fittingPalette || !listPalette.Visible || !listPalette.IsHandleCreated || IsDisposed || Disposing) return;
            _fittingPalette = true;
            try
            {
                var font = listPalette.Font;
                int width = listPalette.ClientSize.Width - 2;
                if (width <= font.Height) return;
                int Measure(string text) => TextRenderer.MeasureText(text, font).Width + listPalette.LogicalToDeviceUnits(12);
                int swatch = Measure(ColorCol.Text);
                int value = Math.Max(Measure(ColorNameCol.Text), Measure("Color [A=255, R=255, G=255, B=255]"));
                bool stacked = width < swatch + value + Math.Max(Measure(keyCol.Text), Measure("Dialog_Background"));
                bool rebuild = _stackPalette != stacked;
                _stackPalette = stacked;
                if (rebuild)
                {
                    listPalette.HeaderStyle = stacked ? ColumnHeaderStyle.None : ColumnHeaderStyle.Clickable;
                    keyCol.WordWrap = stacked;
                    keyCol.CellVerticalAlignment = stacked ? System.Drawing.StringAlignment.Near : null;
                }

                int chip = stacked ? font.Height : swatch;
                int name = stacked ? 0 : value;
                int key = width - chip - name;
                if (ColorNameCol.Width != name) ColorNameCol.Width = name;
                if (ColorCol.Width != chip) ColorCol.Width = chip;
                if (keyCol.Width != key) keyCol.Width = key;
                int height = -1;
                if (stacked)
                {
                    using var graphics = listPalette.CreateGraphics();
                    height = font.Height * 2 + 6;
                    foreach (PseudoKeyColor entry in listPalette.Objects ?? Array.Empty<PseudoKeyColor>())
                    {
                        var size = graphics.MeasureString(PaletteText(entry, true), font, Math.Max(font.Height, key - 10));
                        height = Math.Max(height, (int)Math.Ceiling(size.Height) + 6);
                    }
                    height = Math.Min(256, height);
                }
                if (listPalette.RowHeight != height) listPalette.RowHeight = height;
                listPalette.MinimumSize = new System.Drawing.Size(0, Math.Max(listPalette.LogicalToDeviceUnits(94), height + 6));
                if (rebuild) listPalette.BuildList();
            }
            finally
            {
                _fittingPalette = false;
            }
        }

        private void FitThemePicker(object? sender, EventArgs e)
        {
            if (!Visible || IsDisposed || Disposing) return;
            int nameWidth = Math.Max(TextRenderer.MeasureText(OsAppTheme.LightThemeName, cboTheme.Font).Width,
                                     TextRenderer.MeasureText(OsAppTheme.DarkThemeName, cboTheme.Font).Width);
            int preferred = nameWidth + cboTheme.LogicalToDeviceUnits(24);
            cboTheme.DropDownWidth = Math.Max(preferred, cboTheme.Width);
            int actions = btnThemeNew.Width + btnThemeNew.Margin.Horizontal +
                          btnThemeDelete.Width + btnThemeDelete.Margin.Horizontal;
            bool stack = tableLayoutPanel1.ClientSize.Width < preferred + actions + cboTheme.Margin.Horizontal;
            int span = stack ? 3 : 1;
            if (tableLayoutPanel1.GetColumnSpan(cboTheme) == span) return;

            tableLayoutPanel1.SuspendLayout();
            tableLayoutPanel1.SetColumnSpan(cboTheme, span);
            tableLayoutPanel1.SetRow(btnThemeNew, stack ? 1 : 0);
            tableLayoutPanel1.SetRow(btnThemeDelete, stack ? 1 : 0);
            tableLayoutPanel1.ResumeLayout();
        }

        #region Private Methods

        #region Event Handlers

        private void cboTheme_SelectionChangeCommitted(object sender, EventArgs e)
        {
            // The page calls this itself with sender == this; only the combo box event is a user choice
            if (ReferenceEquals(sender, cboTheme))
                _previewPending = true;
            btnThemeNew.Enabled = false;
            btnThemeDelete.Enabled = false;

            // don't display listPalette if it's not an Extendable theme...
            listPalette.CellClick -= ListPalette_CellClick;
            listPalette.Enabled = false;
            listPalette.Visible = false;
            _paletteHint.Visible = true;

            if (!_themeManager.ThemingActive) return;

            btnThemeNew.Enabled = true;

            ThemeInfo? selectedTheme = cboTheme.SelectedItem as ThemeInfo;

            if (selectedTheme != null && selectedTheme.IsExtendable)
            {
                // it's Extendable, so now we can do this more expensive operations...
                listPalette.ClearObjects();
                ColorMeList(selectedTheme);
                listPalette.Enabled = true;
                listPalette.Visible = true;
                _paletteHint.Visible = false;
                listPalette.CellClick += ListPalette_CellClick;
            }

            // Apply selected theme as live preview
            if (selectedTheme != null && !Properties.OptionsThemePage.Default.FollowOsTheme)
                _themeManager.ActiveTheme = selectedTheme;

            if (selectedTheme != null && selectedTheme.IsThemeBase) return;

            btnThemeDelete.Enabled = true;
        }

        /// <summary>
        /// Edit an object, since KeyValuePair value cannot be set without creating a new object, a parallel object model exist in the list
        /// besides the one in the active theme, so any modification must be done to the two models
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        private void ListPalette_CellClick(object sender, CellClickEventArgs e)
        {
            if (e.Model == null) return;
            PseudoKeyColor colorElem = (PseudoKeyColor)e.Model;

            ColorDialog colorDlg = new()
            {
                AllowFullOpen = true,
                FullOpen = true,
                AnyColor = true,
                SolidColorOnly = false,
                Color = colorElem.Value
            };

            if (colorDlg.ShowDialog() != DialogResult.OK) return;
            modifiedThemes.Add(_themeManager.ActiveTheme);
            _themeManager.ActiveTheme.ExtendedPalette?.replaceColor(colorElem.Key, colorDlg.Color);
            colorElem.Value = colorDlg.Color;
            listPalette.RefreshObject(e.Model);
            _themeManager.refreshUI();
        }

        private void ColorMeList(ThemeInfo ti)
        {
            if (ti.ExtendedPalette == null) return;
            // #232: one SetObjects instead of an AddObject per colour. Each AddObject rebuilt the
            // list, which made filling the palette about 100 ms on every Options open and Cancel.
            List<PseudoKeyColor> colours = [];
            foreach (KeyValuePair<string, System.Drawing.Color> colorElem in ti.ExtendedPalette.ExtColorPalette)
                colours.Add(new PseudoKeyColor(colorElem.Key, colorElem.Value));
            listPalette.SetObjects(colours);
            FitPalette(this, EventArgs.Empty);
        }

        private void btnThemeNew_Click(object sender, EventArgs e)
        {
            using (FrmInputBox frmInputBox = new(Language.OptionsThemeNewThemeCaption, Language.OptionsThemeNewThemeText, _themeManager.ActiveTheme.Name ?? string.Empty))
            {
                DialogResult dr = frmInputBox.ShowDialog();
                if (dr != DialogResult.OK) return;
                if (frmInputBox.returnValue != null && _themeManager.isThemeNameOk(frmInputBox.returnValue))
                {
                    _previewPending = true;
                    ThemeInfo? addedTheme = _themeManager.addTheme(_themeManager.ActiveTheme, frmInputBox.returnValue);
                    if (addedTheme != null)
                        _themeManager.ActiveTheme = addedTheme;
                    LoadSettings();
                }
                else
                {
                    CTaskDialog.ShowTaskDialogBox(this, Language.Errors, Language.OptionsThemeNewThemeError, "", "", "", "", "", "", ETaskDialogButtons.Ok, ESysIcons.Error, ESysIcons.Information, 0);
                }
            }
        }

        private void btnThemeDelete_Click(object sender, EventArgs e)
        {
            DialogResult res = CTaskDialog.ShowTaskDialogBox(this, Language.Warnings,
                                                    Language.OptionsThemeDeleteConfirmation, "", "", "", "", "", "",
                                                    ETaskDialogButtons.YesNo,
                                                    ESysIcons.Question, ESysIcons.Information, 0);

            if (res != DialogResult.Yes) return;
            if (modifiedThemes.Contains(_themeManager.ActiveTheme))
                modifiedThemes.Remove(_themeManager.ActiveTheme);
            _previewPending = true;
            _themeManager.deleteTheme(_themeManager.ActiveTheme);
            LoadSettings();
        }

        #endregion

        #endregion
    }
}
