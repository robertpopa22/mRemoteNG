using System.Drawing;
using System.Windows.Forms;

namespace mRemoteNG.UI.Forms
{
    public partial class frmAbout
    {
        private readonly UserControl page = new() { Dock = DockStyle.Top, AutoScaleMode = AutoScaleMode.None };
        private readonly PictureBox pbLogo = new() { Name = nameof(pbLogo), TabStop = false };
        private readonly Label lblVersion = new() { Name = nameof(lblVersion), TextAlign = ContentAlignment.MiddleCenter };
        private readonly Label lblStats = new() { Name = nameof(lblStats), TextAlign = ContentAlignment.MiddleCenter };
        private readonly Label lblForkHeader = new() { Name = nameof(lblForkHeader) };
        private readonly Label lblOriginalHeader = new() { Name = nameof(lblOriginalHeader) };
        private readonly Label lblStory = new() { Name = nameof(lblStory) };
        private readonly Label lblCopyright = new() { Name = nameof(lblCopyright) };
        private readonly Label lblLicense = new() { Name = nameof(lblLicense) };
        private readonly Label lblMaintainedBy = new() { Name = nameof(lblMaintainedBy) };
        private readonly LinkLabel lblStarAsk = new() { Name = nameof(lblStarAsk) };
        private readonly LinkLabel llForkGitHub = new() { Name = nameof(llForkGitHub) };
        private readonly LinkLabel llForkReleases = new() { Name = nameof(llForkReleases) };
        private readonly LinkLabel llForkChangelog = new() { Name = nameof(llForkChangelog) };
        private readonly LinkLabel llMaintainerWebsite = new() { Name = nameof(llMaintainerWebsite) };
        private readonly LinkLabel llLicense = new() { Name = nameof(llLicense) };
        private readonly LinkLabel llChangelog = new() { Name = nameof(llChangelog) };
        private readonly LinkLabel llCredits = new() { Name = nameof(llCredits) };
        private readonly LinkLabel llStar = new() { Name = nameof(llStar) };
        private readonly LinkLabel llDonate = new() { Name = nameof(llDonate) };
        private readonly Panel divider = new() { TabStop = false };

        private void InitializeComponent()
        {
            SuspendLayout();
            AutoScaleDimensions = new SizeF(96F, 96F);
            AutoScaleMode = AutoScaleMode.Dpi;
            AutoScroll = true;
            ClientSize = new Size(800, 640);
            Name = "frmAbout";
            page.Controls.AddRange([
                pbLogo, lblVersion, lblStats,
                lblForkHeader, llForkGitHub, llForkReleases, llForkChangelog, lblStory,
                lblMaintainedBy, llMaintainerWebsite,
                lblOriginalHeader, llCredits, llChangelog, llLicense, lblCopyright, lblLicense,
                divider, llStar, llDonate, lblStarAsk
            ]);
            foreach (Control control in page.Controls)
                if (control is Label label) label.UseMnemonic = false;

            pbLogo.Paint += PaintBrand;
            pbLogo.SizeChanged += (_, _) => pbLogo.Invalidate();
            llLicense.LinkClicked += llLicense_LinkClicked;
            llChangelog.LinkClicked += llChangelog_LinkClicked;
            llCredits.LinkClicked += llCredits_LinkClicked;
            llForkGitHub.LinkClicked += llForkGitHub_LinkClicked;
            llForkReleases.LinkClicked += llForkReleases_LinkClicked;
            llForkChangelog.LinkClicked += llForkChangelog_LinkClicked;
            llMaintainerWebsite.LinkClicked += llMaintainerWebsite_LinkClicked;
            llDonate.LinkClicked += llDonate_LinkClicked;
            llStar.LinkClicked += llStar_LinkClicked;
            lblStarAsk.LinkClicked += (_, _) => OpenUrl("https://docs.qodo.ai/open-source-program");
            Controls.Add(page);
            ResumeLayout(false);
        }
    }
}
