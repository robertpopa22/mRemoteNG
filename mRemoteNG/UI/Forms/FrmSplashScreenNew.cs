using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.Versioning;
using System.Windows.Forms;
using mRemoteNG.App.Info;

namespace mRemoteNG.UI.Forms
{
    [SupportedOSPlatform("windows")]
    public class FrmSplashScreenNew : Form
    {
        private static FrmSplashScreenNew? instance;
        // The resource manager deserializes a full-resolution image on each lookup.
        // Splash and About paint the same immutable artwork, possibly on different UI threads.
        private static readonly Lazy<Bitmap> Artwork = new(() => Properties.Resources.OpticalGlass);
        private static readonly System.Threading.Lock ArtworkLock = new();

        public FrmSplashScreenNew()
        {
            DoubleBuffered = true;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = false;
            BackColor = Color.FromArgb(14, 3, 25);
            Size = FittedCanvasSize(DeviceDpi, (Screen.PrimaryScreen?.WorkingArea ?? new Rectangle(0, 0, 1920, 1080)).Size);
            CenterOnPrimaryScreen();
        }

        internal const int DesignWidth = 900;
        internal const int DesignHeight = 240;

        internal static Size CanvasSize(int dpi) =>
            new((int)Math.Round(DesignWidth * dpi / 96f), (int)Math.Round(DesignHeight * dpi / 96f));

        internal static Size FittedCanvasSize(int dpi, Size available)
        {
            float scale = Math.Min(dpi / 96f, Math.Min(available.Width / (float)DesignWidth, available.Height / (float)DesignHeight));
            return new Size((int)Math.Floor(DesignWidth * scale), (int)Math.Floor(DesignHeight * scale));
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            Size = FittedCanvasSize(DeviceDpi, Screen.FromControl(this).WorkingArea.Size);
            CenterOnPrimaryScreen();
        }

        protected override void OnDpiChanged(DpiChangedEventArgs e)
        {
            base.OnDpiChanged(e);
            Size = FittedCanvasSize(e.DeviceDpiNew, Screen.FromControl(this).WorkingArea.Size);
            Invalidate();
        }

        private void CenterOnPrimaryScreen()
        {
            Rectangle workArea = Screen.PrimaryScreen?.WorkingArea ?? new Rectangle(0, 0, 1920, 1080);
            Left = workArea.Left + (workArea.Width - Width) / 2;
            Top = workArea.Top + (workArea.Height - Height) / 2;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            DrawSplash(e.Graphics, ClientSize, GeneralAppInfo.GetBaseVersion(GeneralAppInfo.ApplicationVersion));
        }

        internal static void DrawSplash(Graphics g, Size size, string version)
        {
            if (size.Width <= 0 || size.Height <= 0) return;

            var art = Artwork.Value;
            using var artworkScope = ArtworkLock.EnterScope();
            // Keep the glass proportional and crop only the unlit margins above and below it.
            int height = (int)Math.Round((double)art.Height * size.Width / art.Width);
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            g.DrawImage(art, new Rectangle(0, (size.Height - height) / 2, size.Width, height));

            float scale = size.Width / (float)DesignWidth;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            using Font title = new("Segoe UI Semibold", 65 * scale, FontStyle.Regular, GraphicsUnit.Pixel);
            using Font edition = new("Segoe UI", 23 * scale, FontStyle.Regular, GraphicsUnit.Pixel);
            using SolidBrush lavender = new(Color.FromArgb(210, 192, 242));
            using StringFormat format = StringFormat.GenericTypographic;
            format.FormatFlags |= StringFormatFlags.NoWrap;
            format.Trimming = StringTrimming.EllipsisCharacter;
            g.DrawString("mRemoteNG", title, Brushes.White, new RectangleF(445 * scale, 55 * scale, 430 * scale, 90 * scale), format);
            g.DrawString($"Community Edition  ·  v{version}", edition, lavender, new RectangleF(448 * scale, 137 * scale, 425 * scale, 42 * scale), format);
        }

        public static FrmSplashScreenNew GetInstance()
        {
            instance ??= new FrmSplashScreenNew();
            return instance;
        }

        public new void Show()
        {
            base.Show();
            Application.DoEvents();
        }

        public new void Close()
        {
            base.Close();
            instance = null;
        }

        protected override CreateParams CreateParams
        {
            get
            {
                // Keep the splash out of Alt+Tab.
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= 0x00000080;
                return cp;
            }
        }
    }
}
