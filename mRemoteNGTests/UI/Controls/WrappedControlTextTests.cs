using System.Drawing;
using System.Threading;
using System.Windows.Forms;
using mRemoteNG.UI.Controls;
using NUnit.Framework;

namespace mRemoteNGTests.UI.Controls
{
    [TestFixture]
    [Apartment(ApartmentState.STA)]
    public class WrappedControlTextTests
    {
        [Test]
        public void PreferredCacheHitsAndInvalidatesOnInputChanges()
        {
            using var control = new MrngCheckBox
            {
                Text = "Initial label text",
                AutoSize = true,
                MaximumSize = new Size(300, 0)
            };

            Size proposed = Size.Empty;
            const int textOffset = 13;

            Assert.That(WrappedControlText.TryGetPreferred(control, proposed, textOffset, out _), Is.False);

            Size computed = WrappedControlText.Preferred(control, proposed, new Size(20, 16), textOffset);
            WrappedControlText.StorePreferred(control, proposed, textOffset, computed);

            Assert.That(WrappedControlText.TryGetPreferred(control, proposed, textOffset, out Size cached), Is.True);
            Assert.That(cached, Is.EqualTo(computed));

            // Alternating proposed sizes should coexist in the per-control cache
            Size constrained = new(120, 0);
            Size computedConstrained = WrappedControlText.Preferred(control, constrained, new Size(20, 16), textOffset);
            WrappedControlText.StorePreferred(control, constrained, textOffset, computedConstrained);

            Assert.That(WrappedControlText.TryGetPreferred(control, proposed, textOffset, out Size stillCached), Is.True);
            Assert.That(stillCached, Is.EqualTo(computed));
            Assert.That(WrappedControlText.TryGetPreferred(control, constrained, textOffset, out Size constrainedCached), Is.True);
            Assert.That(constrainedCached, Is.EqualTo(computedConstrained));

            // Widening MaximumSize above an already-unwrapped label stays a cache hit
            control.MaximumSize = new Size(800, 0);
            Assert.That(WrappedControlText.TryGetPreferred(control, proposed, textOffset, out Size widenedCached), Is.True);
            Assert.That(widenedCached, Is.EqualTo(computed));

            // Shrinking MaximumSize below the unwrapped width forces re-measurement
            control.MaximumSize = new Size(40, 0);
            Assert.That(WrappedControlText.TryGetPreferred(control, proposed, textOffset, out _), Is.False);

            // Returning to a wide MaximumSize reuses the previously cached unwrapped measurement
            Size wrapped = WrappedControlText.Preferred(control, proposed, new Size(20, 16), textOffset);
            WrappedControlText.StorePreferred(control, proposed, textOffset, wrapped);
            control.MaximumSize = new Size(500, 0);
            Assert.That(WrappedControlText.TryGetPreferred(control, proposed, textOffset, out Size restoredUnwrapped), Is.True);
            Assert.That(restoredUnwrapped, Is.EqualTo(computed));

            // A control only ever measured while wrapped must miss when widened so text can unwrap
            using var narrowControl = new MrngCheckBox
            {
                Text = "A checkbox label that wraps when placed in a very narrow column",
                AutoSize = true,
                MaximumSize = new Size(40, 0)
            };
            Size narrowWrapped = WrappedControlText.Preferred(narrowControl, proposed, new Size(20, 16), textOffset);
            WrappedControlText.StorePreferred(narrowControl, proposed, textOffset, narrowWrapped);
            narrowControl.MaximumSize = new Size(500, 0);
            Assert.That(WrappedControlText.TryGetPreferred(narrowControl, proposed, textOffset, out _), Is.False);

            // Changing text invalidates the match
            control.Text = "A significantly longer label text that wraps across lines";
            Assert.That(WrappedControlText.TryGetPreferred(control, proposed, textOffset, out _), Is.False);

            // Re-store and verify Font invalidation
            Size narrow = WrappedControlText.Preferred(control, proposed, new Size(20, 16), textOffset);
            WrappedControlText.StorePreferred(control, proposed, textOffset, narrow);
            Assert.That(WrappedControlText.TryGetPreferred(control, proposed, textOffset, out _), Is.True);

            using var largerFont = new Font("Segoe UI", 14f, FontStyle.Bold, GraphicsUnit.Point);
            control.Font = largerFont;
            Assert.That(WrappedControlText.TryGetPreferred(control, proposed, textOffset, out _), Is.False);
        }

        [Test]
        public void MeasureSampleCharWidthMatchesTextRendererAndTracksFontChanges()
        {
            using var smallFont = new Font("Segoe UI", 8.25f, FontStyle.Regular, GraphicsUnit.Point);
            using var largeFont = new Font("Segoe UI", 16f, FontStyle.Bold, GraphicsUnit.Point);

            int smallFirst = WrappedControlText.MeasureSampleCharWidth(smallFont, 96);
            int smallSecond = WrappedControlText.MeasureSampleCharWidth(smallFont, 96);
            int largeWidth = WrappedControlText.MeasureSampleCharWidth(largeFont, 96);

            Assert.That(smallSecond, Is.EqualTo(smallFirst));
            Assert.That(smallFirst, Is.EqualTo(TextRenderer.MeasureText("W", smallFont).Width));
            Assert.That(largeWidth, Is.GreaterThan(smallFirst));
        }
    }
}
