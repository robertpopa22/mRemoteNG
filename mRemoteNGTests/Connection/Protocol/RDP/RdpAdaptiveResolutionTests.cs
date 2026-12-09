using mRemoteNG.Connection.Protocol.RDP;
using NUnit.Framework;

namespace mRemoteNGTests.Connection.Protocol.RDP
{
    [TestFixture]
    public class RdpAdaptiveResolutionTests
    {
        private static void Probes(RdpAdaptiveResolution c, long fromMs, long toMs, int rttMs)
        {
            for (long t = fromMs; t <= toMs; t += 15_000)
                c.Sample(t, rttMs);
        }

        [Test]
        public void AQuietRelayedLinkStaysAtTheFullPanel()
        {
            var c = new RdpAdaptiveResolution(3);
            Probes(c, 0, 1_800_000, 125); // the motorway median between tunnels
            Assert.That(c.Level, Is.EqualTo(0));
        }

        [Test]
        public void OneTunnelPeakDoesNotSwitch()
        {
            var c = new RdpAdaptiveResolution(3);
            Probes(c, 0, 60_000, 125);
            Assert.That(c.Sample(75_000, 1_580), Is.Null);
            Assert.That(c.Level, Is.EqualTo(0));
        }

        [Test]
        public void RepeatedPeaksStepDownOneLevel()
        {
            var c = new RdpAdaptiveResolution(3);
            Probes(c, 0, 60_000, 125);
            c.Sample(75_000, 1_297);
            RdpAdaptiveResolutionDecision? d = c.Sample(90_000, 900);

            Assert.That(d, Is.Not.Null);
            Assert.That(d!.FromLevel, Is.EqualTo(0));
            Assert.That(d.ToLevel, Is.EqualTo(1));
            Assert.That(d.Reason, Does.Contain("peaks"));
        }

        [Test]
        public void ItDoesNotStepDownAgainInsideTheDownDwell()
        {
            var c = new RdpAdaptiveResolution(3);
            c.Sample(0, 900);
            c.Sample(15_000, 900); // level 0 -> 1
            Assert.That(c.Sample(30_000, 900), Is.Null, "a second step inside 60 s would re-lay out twice");
            Assert.That(c.Level, Is.EqualTo(1));

            RdpAdaptiveResolutionDecision? d = c.Sample(75_000, 900);
            Assert.That(d?.ToLevel, Is.EqualTo(2));
        }

        [Test]
        public void ItNeverGoesBelowTheLowestLevel()
        {
            var c = new RdpAdaptiveResolution(3);
            for (long t = 0; t <= 600_000; t += 15_000)
                c.Sample(t, 1_500);
            Assert.That(c.Level, Is.EqualTo(2));
        }

        [Test]
        public void ItStepsBackUpOneLevelAfterFiveCalmMinutes()
        {
            var c = new RdpAdaptiveResolution(3);
            c.Sample(0, 900);
            c.Sample(15_000, 900); // -> level 1 at 15 s, last bad at 15 s
            Probes(c, 30_000, 300_000, 120);
            Assert.That(c.Level, Is.EqualTo(1), "not calm for 300 s yet");

            RdpAdaptiveResolutionDecision? d = c.Sample(315_000, 120);
            Assert.That(d, Is.Not.Null);
            Assert.That(d!.ToLevel, Is.EqualTo(0));
            Assert.That(d.Reason, Is.EqualTo("calm"));
        }

        [Test]
        public void AModeratePeakRestartsTheCalmClock()
        {
            var c = new RdpAdaptiveResolution(3);
            c.Sample(0, 900);
            c.Sample(15_000, 900); // -> level 1
            Probes(c, 30_000, 200_000, 120);
            c.Sample(210_000, 520); // a spike on its own, not enough to step down, and not calm
            Probes(c, 225_000, 500_000, 120);
            Assert.That(c.Level, Is.EqualTo(1));
            Probes(c, 515_000, 525_000, 120);
            Assert.That(c.Level, Is.EqualTo(0));
        }

        [Test]
        public void TwoLostProbesStepDown()
        {
            var c = new RdpAdaptiveResolution(3);
            Probes(c, 0, 30_000, 120);
            c.Loss(45_000);
            Assert.That(c.Loss(60_000)?.Reason, Is.EqualTo("loss"));
        }

        [Test]
        public void ADropStepsDown()
        {
            var c = new RdpAdaptiveResolution(3);
            Probes(c, 0, 30_000, 120);
            Assert.That(c.Drop(40_000)?.ToLevel, Is.EqualTo(1));
        }

        [Test]
        public void ASlowMedianStepsDownOnlyOverASpanOfAMinute()
        {
            var c = new RdpAdaptiveResolution(3);
            c.Sample(0, 300);
            c.Sample(15_000, 300);
            c.Sample(30_000, 300);
            Assert.That(c.Sample(45_000, 300), Is.Null, "four samples over 45 s are too short a span");
            Assert.That(c.Sample(60_000, 300)?.Reason, Is.EqualTo("rtt"));
        }

        [Test]
        public void PeaksBeforeAStepDoNotTakeTheNextStep()
        {
            var c = new RdpAdaptiveResolution(3);
            c.Sample(0, 900);
            c.Sample(15_000, 900); // level 0 -> 1
            Probes(c, 30_000, 120_000, 120);
            Assert.That(c.Level, Is.EqualTo(1));
        }

        [Test]
        public void OnePeakAtTheBatteryCadenceStepsDown()
        {
            var c = new RdpAdaptiveResolution(3);
            c.Sample(0, 120);
            Assert.That(c.Sample(60_000, 600)?.ToLevel, Is.EqualTo(1));
            Assert.That(c.Sample(120_000, 120), Is.Null);
        }

        [Test]
        public void ASinglePanelLevelNeverSwitches()
        {
            var c = new RdpAdaptiveResolution(1);
            for (long t = 0; t <= 300_000; t += 15_000)
                Assert.That(c.Sample(t, 1_500), Is.Null);
            Assert.That(c.Level, Is.EqualTo(0));
        }

        [TestCase(100u, new uint[] { 100 })]
        [TestCase(125u, new uint[] { 125, 100 })]
        [TestCase(150u, new uint[] { 150, 125, 100 })]
        [TestCase(200u, new uint[] { 200, 175, 150 })]
        [TestCase(120u, new uint[] { 120, 100 })]
        [TestCase(300u, new uint[] { 300, 250, 200 })]
        public void TheLadderStepsThroughStandardScalesAndStopsAt100(uint baseScale, uint[] expected)
        {
            Assert.That(RdpAdaptiveResolution.RemoteScaleLadder(baseScale), Is.EqualTo(expected));
        }

        [Test]
        public void ResetStartsAtTheFullPanel()
        {
            var c = new RdpAdaptiveResolution(3);
            c.Sample(10_000, 900);
            c.Loss(12_000);
            c.Drop(15_000);
            c.Reset();

            Assert.Multiple(() =>
            {
                Assert.That(c.Level, Is.EqualTo(0));
                Assert.That(c.Levels, Is.EqualTo(3));
                Assert.That(c.Loss(20_000), Is.Null, "prior loss before Reset must not carry over");
                Assert.That(c.Sample(25_000, 900), Is.Null, "prior drop and peak before Reset must not carry over");
            });
        }

        [Test]
        public void TrimKeepsEventsAtExactWindowBoundaryAndDropsOlderOnes()
        {
            var peaks = new RdpAdaptiveResolution(3);
            peaks.Sample(10_000, 500);
            Assert.That(peaks.Sample(10_000 + RdpAdaptiveResolution.WindowMs + 1, 500), Is.Null);

            var exactPeakWindow = new RdpAdaptiveResolution(3);
            exactPeakWindow.Sample(10_000, 499); // just below SpikeRttMs
            Assert.That(exactPeakWindow.Sample(25_000, 500), Is.Null);
            // At 25_000 + 44_999 (gap < SparseGapMs), 499 did not count; add a second 500 peak at exact WindowMs from 25_000:
            var exactTwoPeaks = new RdpAdaptiveResolution(3);
            exactTwoPeaks.Sample(10_000, 500);
            for (long t = 25_000; t <= 115_000; t += 15_000)
                Assert.That(exactTwoPeaks.Sample(t, 100), Is.Null);
            Assert.That(exactTwoPeaks.Sample(10_000 + RdpAdaptiveResolution.WindowMs, 500)?.Reason, Is.EqualTo("peaks"));

            var losses = new RdpAdaptiveResolution(3);
            losses.Loss(10_000);
            Assert.That(losses.Loss(10_000 + RdpAdaptiveResolution.WindowMs + 1), Is.Null);

            var exactLossWindow = new RdpAdaptiveResolution(3);
            exactLossWindow.Loss(10_000);
            Assert.That(exactLossWindow.Loss(10_000 + RdpAdaptiveResolution.WindowMs)?.Reason, Is.EqualTo("loss"));
        }

        [Test]
        public void DropInsideDownDwellAppliesAtExactWindowAndExpiresOneMillisecondLater()
        {
            var kept = new RdpAdaptiveResolution(3);
            kept.Sample(10_000, 600);
            kept.Sample(25_000, 600); // level 0 -> 1 at 25_000
            Assert.That(kept.Drop(30_000), Is.Null, "inside DownDwellMs");
            RdpAdaptiveResolutionDecision? step2 = kept.Sample(30_000 + RdpAdaptiveResolution.WindowMs, 100);
            Assert.That(step2?.ToLevel, Is.EqualTo(2));
            Assert.That(step2?.Reason, Is.EqualTo("drop"));

            var expired = new RdpAdaptiveResolution(3);
            expired.Sample(10_000, 600);
            expired.Sample(25_000, 600);
            Assert.That(expired.Drop(30_000), Is.Null);
            Assert.That(expired.Sample(30_000 + RdpAdaptiveResolution.WindowMs + 1, 100), Is.Null);
        }

        [Test]
        public void ExactThresholdsControlCalmSparseSpikeMedianAndDecisionTelemetry()
        {
            // Drop without RTT samples reports null median/max.
            var dropOnly = new RdpAdaptiveResolution(3);
            RdpAdaptiveResolutionDecision? firstDrop = dropOnly.Drop(10_000);
            Assert.That(firstDrop, Is.Not.Null);
            Assert.That(firstDrop!.RttMedianMs, Is.Null);
            Assert.That(firstDrop.RttMaxMs, Is.Null);

            // CalmPeakMs exact boundary: 499 ms does not reset calm clock, 500 ms does.
            var calmCheck = new RdpAdaptiveResolution(3);
            calmCheck.Drop(10_000); // level 1, _lastBadMs = 10_000
            calmCheck.Sample(100_000, 499);
            Assert.That(calmCheck.Sample(10_000 + RdpAdaptiveResolution.CalmForMs, 120)?.Reason, Is.EqualTo("calm"));

            var notCalmCheck = new RdpAdaptiveResolution(3);
            notCalmCheck.Drop(10_000);
            notCalmCheck.Sample(100_000, 500);
            Assert.That(notCalmCheck.Sample(10_000 + RdpAdaptiveResolution.CalmForMs, 120), Is.Null);
            Assert.That(notCalmCheck.Sample(100_000 + RdpAdaptiveResolution.CalmForMs, 120)?.Reason, Is.EqualTo("calm"));

            // SparseGapMs exact boundary: 44_999 ms gap waits, 45_000 ms gap steps down on a 500 ms peak (not 499 ms).
            var sparse = new RdpAdaptiveResolution(3);
            sparse.Sample(10_000, 100);
            Assert.That(sparse.Sample(54_999, 500), Is.Null);
            var sparseBelow = new RdpAdaptiveResolution(3);
            sparseBelow.Sample(10_000, 100);
            Assert.That(sparseBelow.Sample(55_000, 499), Is.Null);
            var sparseExact = new RdpAdaptiveResolution(3);
            sparseExact.Sample(10_000, 100);
            Assert.That(sparseExact.Sample(55_000, 500)?.Reason, Is.EqualTo("peaks"));

            // MinMedianSamples (3 vs 4), SlowMedianMs (249 vs 250), ascending median order, and combined reason + RttMaxMs.
            var threeSlow = new RdpAdaptiveResolution(3);
            threeSlow.Sample(10_000, 300);
            threeSlow.Sample(40_000, 300);
            Assert.That(threeSlow.Sample(70_000, 300), Is.Null, "only 3 samples over 60 s");

            var shortSpanNonZeroStart = new RdpAdaptiveResolution(3);
            shortSpanNonZeroStart.Sample(20_000, 300);
            shortSpanNonZeroStart.Sample(35_000, 300);
            shortSpanNonZeroStart.Sample(50_000, 300);
            Assert.That(shortSpanNonZeroStart.Sample(65_000, 300), Is.Null, "45 s span starting at 20 s is still under 60 s");

            var median249 = new RdpAdaptiveResolution(3);
            median249.Sample(10_000, 249);
            median249.Sample(30_000, 249);
            median249.Sample(50_000, 249);
            Assert.That(median249.Sample(70_000, 249), Is.Null);

            // Asymmetric 4-sample distribution [100, 240, 250, 450]: ascending index 2 is 250 (>= SlowMedianMs); descending would pick 240.
            var asymmetric = new RdpAdaptiveResolution(3);
            asymmetric.Sample(10_000, 450);
            asymmetric.Sample(30_000, 100);
            asymmetric.Sample(50_000, 240);
            RdpAdaptiveResolutionDecision? rttStep = asymmetric.Sample(70_000, 250);
            Assert.That(rttStep, Is.Not.Null);
            Assert.Multiple(() =>
            {
                Assert.That(rttStep!.Reason, Is.EqualTo("rtt"));
                Assert.That(rttStep.RttMedianMs, Is.EqualTo(250));
                Assert.That(rttStep.RttMaxMs, Is.EqualTo(450));
            });

            // Combined degraded reasons join with "_and_".
            var combined = new RdpAdaptiveResolution(3);
            combined.Sample(10_000, 600);
            combined.Sample(25_000, 600); // level 1 at 25_000
            combined.Loss(40_000);
            combined.Loss(50_000);
            Assert.That(combined.Drop(85_000)?.Reason, Is.EqualTo("loss_and_drop"));
        }
    }
}
