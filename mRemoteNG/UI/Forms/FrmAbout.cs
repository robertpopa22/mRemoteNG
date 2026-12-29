using System;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;
using mRemoteNG.App.Info;
using mRemoteNG.Connection.Protocol;
using mRemoteNG.Themes;
using mRemoteNG.Resources.Language;
using System.Runtime.Versioning;
using mRemoteNG.UI.Window;
using mRemoteNG.App;
using mRemoteNG.Messages;
using mRemoteNG.Tools;

namespace mRemoteNG.UI.Forms
{
    [SupportedOSPlatform("windows")]
    public partial class frmAbout : BaseWindow
    {
        private static readonly string VersionNumber = GeneralAppInfo.GetBaseVersion(GeneralAppInfo.ApplicationVersion);
        public static frmAbout Instance { get; set; } = new frmAbout();

        public frmAbout()
        {
            InitializeComponent();
            foreach (Control control in page.Controls)
                if (control is Label label) label.UseMnemonic = false;
            SetWindowGlyph(Properties.Resources.UIAboutBox_16x);
            ApplyLanguage();
            ApplyTheme();
        }

        // The live figures below are rewritten mechanically by scripts/sync-readme-metrics.py
        // (the same pass that keeps README.md honest) - do not hand-edit the numbers.
        private const string LiveStats = "4,260 automated checks · analyzer checks enabled · 121 external reports closed";
        private string[] _buildDetails = [];

        private void LogoSizeChanged(object? sender, EventArgs e) => pbLogo.Invalidate();

        private void OpenQodoProgram(object? sender, LinkLabelLinkClickedEventArgs e) =>
            OpenUrl("https://docs.qodo.ai/open-source-program");

        private void ApplyLanguage()
        {
            SetFormText(Language.MenuItem_About);
            pbLogo.AccessibleName = $"mRemoteNG Community Edition {VersionNumber}";
            pbLogo.AccessibleDescription = GeneralAppInfo.ApplicationVersion;
            var putty = PuttyTypeDetector.GetPuttyVersion(GeneralAppInfo.PuttyPath);
            string puttyVersion = putty.Major > 0 || putty.Minor > 0 ? $"  ·  PuTTY {putty.Major}.{putty.Minor}" : "";
            string portable = Runtime.ShowsAsPortable ? $"  ·  {Language.PortableEdition}" : "";
            _buildDetails = [
                $"Build {GeneralAppInfo.BuildId}  ·  {System.Runtime.InteropServices.RuntimeInformation.ProcessArchitecture}",
                $".NET {Environment.Version.ToString(3)}{puttyVersion}",
                $"{Enum.GetValues<ProtocolType>().Length} types{portable}"
            ];
            lblStats.Text = LiveStats;

            lblForkHeader.Text = $"{Language.ForkHeader}  ·  {GeneralAppInfo.ForkOwner}";
            llForkGitHub.Text = Language.ForkGitHubPage;
            llForkReleases.Text = Language.ForkReleases;
            llForkChangelog.Text = Language.ForkChangelog;
            lblStory.Text = "Organize remote desktops, terminals and web consoles in tabs. " +
                "Optical Glass 2027 follows the Windows app theme or your own choice.";
            lblMaintainedBy.Text = $"{Language.MaintainedBy} Geseidl IT Solutions";
            llMaintainerWebsite.Text = "geseidl.ro/en/servicii-it";

            lblOriginalHeader.Text = "The original mRemoteNG project";
            llCredits.Text = Language.OriginalCredits;
            llChangelog.Text = Language.OriginalChangelog;
            llLicense.Text = Language.License;
            lblCopyright.Text = $"Thank you to the original authors and contributors.\n© {GeneralAppInfo.Copyright}";
            lblLicense.Text = Language.ReleasedUnderGPL;

            llStar.Text = "Star on GitHub";
            llDonate.Text = Language.MenuItem_SupportGeseidl;
            const string plan = "Qodo's free open-source plan";
            lblStarAsk.Text = $"{plan} requires 200 stars on this repository or another in the same GitHub organization. " +
                "Other tools require more. Your star helps keep them available.";
            lblStarAsk.LinkArea = new LinkArea(0, plan.Length);
        }

        protected internal override void ApplyTheme()
        {
            base.ApplyTheme();
            if (IsDisposed || Disposing) return;
            var manager = ThemeManager.getInstance();
            var palette = manager.ActiveAndExtended ? manager.ActiveTheme.ExtendedPalette : null;
            Color accent = palette?.getColor("TextBox_Border_Focused") ?? SystemColors.HotTrack;
            lblVersion.BackColor = palette?.getColor("List_Background") ?? SystemColors.Window;
            lblVersion.ForeColor = palette?.getColor("List_Item_Foreground") ?? SystemColors.WindowText;
            divider.BackColor = palette?.getColor("List_Item_Border") ?? SystemColors.ControlDark;
            foreach (Control control in page.Controls)
            {
                if (control is not LinkLabel link) continue;
                link.LinkColor = link.VisitedLinkColor = accent;
                link.ActiveLinkColor = ForeColor;
            }
        }

        private static void PaintBrand(object sender, PaintEventArgs e)
        {
            if (sender is PictureBox logo)
                FrmSplashScreenNew.DrawSplash(e.Graphics, logo.ClientSize, VersionNumber);
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            page.Layout += LayoutPage;
            page.PerformLayout();
        }

        private Font? _heading;
        private Font? _body;

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            page.Layout -= LayoutPage;
            base.OnFormClosed(e);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                page.Layout -= LayoutPage;
                _heading?.Dispose();
                _body?.Dispose();
            }
            base.Dispose(disposing);
        }

        private void LayoutPage(object sender, LayoutEventArgs args)
        {
            if (page.ClientSize.Width <= 0 || Disposing || IsDisposed) return;
            int Px(int units) => LogicalToDeviceUnits(units);
            int width = Math.Min(page.ClientSize.Width, Px(FrmSplashScreenNew.DesignWidth));
            int left = (page.ClientSize.Width - width) / 2;
            int gap = Math.Min(Px(24), width / 12);
            int available = Math.Max(1, width - gap * 2);
            bool columns = available >= Math.Max(Px(560), 36 * Font.Height);
            int columnWidth = columns ? (available - gap) / 2 : available;

            float bodySize = Math.Abs(Font.SizeInPoints - InterfaceFont.DefaultSize) < 0.05f ? 10f : Font.SizeInPoints;
            if (_body == null || !_body.FontFamily.Equals(Font.FontFamily) || _body.Style != Font.Style ||
                Math.Abs(_body.SizeInPoints - bodySize) > 0.05f)
            {
                _heading?.Dispose();
                _body?.Dispose();
                _body = new Font(Font.FontFamily, bodySize, Font.Style);
                _heading = new Font(Font.FontFamily, Math.Min(InterfaceFont.MaxSize, bodySize * 1.2f), Font.Style | FontStyle.Bold);
            }
            foreach (Control control in page.Controls)
                if (control is Label)
                    control.Font = control == lblForkHeader || control == lblOriginalHeader ? _heading : _body;

            // Measure the actual localized text. Links wrap as a group first, then individually.
            int TextRow(Label label, int x, int y, int space, int padding = 0)
            {
                int height = label.GetPreferredSize(new Size(space, 0)).Height + 2 * padding;
                label.SetBounds(x, y, space, height);
                return y + height;
            }

            int Links(int x, int y, int space, params LinkLabel[] links)
            {
                int next = x, bottom = y;
                foreach (var link in links)
                {
                    int w = Math.Min(space, link.GetPreferredSize(Size.Empty).Width + Px(4));
                    if (next != x && next + w > x + space)
                    {
                        next = x;
                        y = bottom + Px(6);
                    }
                    bottom = Math.Max(bottom, TextRow(link, next, y, w));
                    next += w + Px(12);
                }
                return bottom;
            }

            int header = width * FrmSplashScreenNew.DesignHeight / FrmSplashScreenNew.DesignWidth;
            pbLogo.SetBounds(left, 0, width, header);
            string details = string.Join("   ·   ", _buildDetails);
            lblVersion.Text = TextRenderer.MeasureText(details, lblVersion.Font).Width <= width
                ? details : string.Join(Environment.NewLine, _buildDetails);
            int y = TextRow(lblVersion, left, header, width, Px(10));
            if (columns) y = TextRow(lblStats, left + gap, y + Px(12), available);
            y += gap;
            int first = left + gap;
            int fork = TextRow(lblForkHeader, first, y, columnWidth);
            fork = Links(first, fork + Px(9), columnWidth, llForkGitHub, llForkReleases, llForkChangelog);
            fork = TextRow(lblStory, first, fork + Px(12), columnWidth);
            fork = TextRow(lblMaintainedBy, first, fork + Px(10), columnWidth);
            fork = Links(first, fork + Px(4), columnWidth, llMaintainerWebsite);

            int second = columns ? first + columnWidth + gap : first;
            int original = TextRow(lblOriginalHeader, second, columns ? y : fork + gap, columnWidth);
            original = Links(second, original + Px(9), columnWidth, llCredits, llChangelog, llLicense);
            original = TextRow(lblCopyright, second, original + Px(12), columnWidth);
            original = TextRow(lblLicense, second, original + Px(10), columnWidth);

            y = Math.Max(fork, original) + gap;
            if (!columns) y = TextRow(lblStats, first, y, available) + gap;
            divider.SetBounds(first, y, available, Math.Max(1, Px(1)));
            y = Links(first, divider.Bottom + Px(16), available, llStar, llDonate);
            page.Height = TextRow(lblStarAsk, first, y + Px(8), available) + gap;
        }

        private void llLicense_LinkClicked(object sender, LinkLabelLinkClickedEventArgs e)
        {
            OpenUrl($"https://raw.githubusercontent.com/{GeneralAppInfo.ForkOwner}/mRemoteNG/main/COPYING.txt");
            Close();
        }

        private void llChangelog_LinkClicked(object sender, LinkLabelLinkClickedEventArgs e)
        {
            // "Original" changelog = the upstream mRemoteNG project (the fork's own changelog is llForkChangelog).
            // HEAD resolves to upstream's default branch, so this stays valid without a version/channel tag.
            OpenUrl("https://raw.githubusercontent.com/mRemoteNG/mRemoteNG/HEAD/CHANGELOG.md");
            Close();
        }

        private void llCredits_LinkClicked(object sender, LinkLabelLinkClickedEventArgs e)
        {
            // "Original" credits = the upstream mRemoteNG project.
            OpenUrl("https://raw.githubusercontent.com/mRemoteNG/mRemoteNG/HEAD/CREDITS.md");
            Close();
        }

        private void llForkGitHub_LinkClicked(object sender, LinkLabelLinkClickedEventArgs e)
        {
            OpenUrl(GeneralAppInfo.UrlForkHome);
        }

        private void llForkReleases_LinkClicked(object sender, LinkLabelLinkClickedEventArgs e)
        {
            OpenUrl(GeneralAppInfo.UrlForkReleases);
        }

        private void llForkChangelog_LinkClicked(object sender, LinkLabelLinkClickedEventArgs e)
        {
            OpenUrl(GeneralAppInfo.UrlForkChangelog);
        }

        private void llMaintainerWebsite_LinkClicked(object sender, LinkLabelLinkClickedEventArgs e)
        {
            OpenUrl("https://geseidl.ro/en/servicii-it");
        }

        private void llDonate_LinkClicked(object sender, LinkLabelLinkClickedEventArgs e)
        {
            OpenUrl(GeneralAppInfo.UrlDonate);
        }

        private void llStar_LinkClicked(object sender, LinkLabelLinkClickedEventArgs e)
        {
            OpenUrl(GeneralAppInfo.UrlForkStars);
        }

        private static void OpenUrl(string url)
        {
            // Validate URL format to prevent injection
            if (string.IsNullOrWhiteSpace(url))
                return;

            // Basic URL validation - ensure it starts with http:// or https://
            if (!url.StartsWith("http://", StringComparison.OrdinalIgnoreCase) &&
                !url.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            {
                // Invalid URL format - don't try to open it
                return;
            }

            try
            {
                // Use the standard .NET approach for opening URLs securely
                // UseShellExecute=true delegates to the OS default handler
                var startInfo = new ProcessStartInfo
                {
                    FileName = url,
                    UseShellExecute = true
                };
                Process.Start(startInfo);
            }
            catch
            {
                // Fallback for older .NET Core versions with bug: https://github.com/dotnet/corefx/issues/10361
                // Use platform-specific URL launchers
                try
                {
                    if (OperatingSystem.IsWindows())
                    {
                        // Use rundll32 with url.dll as fallback
                        var startInfo = new ProcessStartInfo
                        {
                            FileName = "rundll32.exe",
                            UseShellExecute = false,
                            CreateNoWindow = true
                        };
                        startInfo.ArgumentList.Add("url.dll,FileProtocolHandler");
                        startInfo.ArgumentList.Add(url);
                        Process.Start(startInfo);
                    }
                    else if (OperatingSystem.IsLinux())
                    {
                        var startInfo = new ProcessStartInfo
                        {
                            FileName = "xdg-open",
                            UseShellExecute = false
                        };
                        startInfo.ArgumentList.Add(url);
                        Process.Start(startInfo);
                    }
                    else if (OperatingSystem.IsMacOS())
                    {
                        var startInfo = new ProcessStartInfo
                        {
                            FileName = "open",
                            UseShellExecute = false
                        };
                        startInfo.ArgumentList.Add(url);
                        Process.Start(startInfo);
                    }
                }
                catch
                {
                    // Unable to open URL - notify the user
                    Runtime.MessageCollector?.AddMessage(MessageClass.WarningMsg,
                        "Unable to open URL in browser. Please open manually: " + url, true);
                }
            }
        }
    }
}
