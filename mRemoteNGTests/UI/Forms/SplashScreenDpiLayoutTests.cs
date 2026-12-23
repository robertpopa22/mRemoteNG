using System.Drawing;
using mRemoteNG.UI.Forms;
using NUnit.Framework;

namespace mRemoteNGTests.UI.Forms
{
    /// <summary>
    /// #208: at 200% the splash text overlapped because the canvas and line positions stayed at
    /// 96-DPI pixels while the point-sized fonts doubled.
    /// </summary>
    [TestFixture]
    public class SplashScreenDpiLayoutTests
    {
        [TestCase(96, 1920)]
        [TestCase(120, 1920)]
        [TestCase(144, 1920)]
        [TestCase(192, 1920)]
        [TestCase(192, 800)]
        public void ArtworkAndBothLinesRenderSeparately(int dpi, int availableWidth)
        {
            Size canvas = FrmSplashScreenNew.FittedCanvasSize(dpi, new Size(availableWidth, 1080));
            Assert.That(canvas.Width, Is.LessThanOrEqualTo(availableWidth));
            using Bitmap bitmap = new(canvas.Width, canvas.Height);
            bitmap.SetResolution(dpi, dpi);
            using Graphics g = Graphics.FromImage(bitmap);
            FrmSplashScreenNew.DrawSplash(g, canvas, "12.345.678");

            bool HasInk(int left, int top, int right, int bottom)
            {
                for (int y = top * canvas.Height / 240; y < bottom * canvas.Height / 240; y++)
                    for (int x = left * canvas.Width / 900; x < right * canvas.Width / 900; x++)
                        if (bitmap.GetPixel(x, y).B > 160) return true;
                return false;
            }

            Assert.Multiple(() =>
            {
                Assert.That(HasInk(100, 40, 350, 200), Is.True, "missing monogram");
                Assert.That(HasInk(445, 55, 875, 135), Is.True, "missing title");
                Assert.That(HasInk(445, 132, 875, 137), Is.False, "lines overlap");
                Assert.That(HasInk(445, 137, 875, 179), Is.True, "missing edition");
                Assert.That(HasInk(875, 0, 900, 240), Is.False, "right edge clipped");
            });
        }

        [Test]
        public void TheCanvasScalesWithTheDpi()
        {
            Assert.That(FrmSplashScreenNew.CanvasSize(96), Is.EqualTo(new Size(900, 240)));
            Assert.That(FrmSplashScreenNew.CanvasSize(192), Is.EqualTo(new Size(1800, 480)));
        }
    }
}
