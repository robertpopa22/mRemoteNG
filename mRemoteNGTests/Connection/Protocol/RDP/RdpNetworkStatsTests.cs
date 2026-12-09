using System.Collections.Generic;
using NUnit.Framework;
using mRemoteNG.Connection.Protocol.RDP;

namespace mRemoteNGTests.Connection.Protocol.RDP
{
    [TestFixture]
    public class RdpNetworkStatsTests
    {
        [Test]
        public void FirstSampleIsAlwaysWritten()
        {
            var stats = new RdpNetworkStats();

            RdpNetworkSample? sample = stats.Record(1_000, 6, 5_000, 40);

            Assert.That(sample, Is.Not.Null);
            Assert.That(sample!.Reason, Is.EqualTo("first"));
            Assert.That(sample.PreviousQuality, Is.Null);
            Assert.That(sample.BandwidthKbps, Is.EqualTo(5_000));
            Assert.That(sample.RttMs, Is.EqualTo(40));
        }

        [Test]
        public void SamplesInsideTheThrottleWindowAreFoldedIntoTheNextLine()
        {
            var stats = new RdpNetworkStats();
            stats.Record(0, 4, 1_000, 100);

            Assert.That(stats.Record(5_000, 4, 300, 700), Is.Null);
            Assert.That(stats.Record(10_000, 4, 2_000, 60), Is.Null);
            RdpNetworkSample? line = stats.Record(RdpNetworkStats.ThrottleMs, 4, 900, 120);

            Assert.That(line, Is.Not.Null);
            Assert.That(line!.Reason, Is.EqualTo("interval"));
            Assert.That(line.WindowSamples, Is.EqualTo(3));
            Assert.That(line.WindowBandwidthMinKbps, Is.EqualTo(300));
            Assert.That(line.WindowBandwidthMaxKbps, Is.EqualTo(2_000));
            Assert.That(line.WindowRttMinMs, Is.EqualTo(60));
            Assert.That(line.WindowRttMaxMs, Is.EqualTo(700));
        }

        [Test]
        public void AChangeOfQualityIsWrittenAtOnce()
        {
            var stats = new RdpNetworkStats();
            stats.Record(0, 6, 10_000, 30);

            RdpNetworkSample? line = stats.Record(2_000, 2, 200, 900);

            Assert.That(line, Is.Not.Null);
            Assert.That(line!.Reason, Is.EqualTo("quality_change"));
            Assert.That(line.PreviousQuality, Is.EqualTo(6u));
            Assert.That(line.Quality, Is.EqualTo(2u));
        }

        /// <summary>
        /// Field log: every session opened with 56 kbps / 150 ms before the control measured
        /// anything, and 56 kbps came back on later quality changes next to real round trips. Those
        /// made bw_min read 56 kbps on a link that measured 5 to 13 Mbps.
        /// </summary>
        [Test]
        public void UnmeasuredPlaceholdersStayOutOfTheSummary()
        {
            var stats = new RdpNetworkStats();
            stats.Record(0, 3, 56, 150);          // nothing measured yet
            stats.Record(10_000, 4, 56, 95);      // round trip measured, bandwidth not
            stats.Record(40_000, 4, 5_000, 105);
            stats.Record(80_000, 4, 0, 0);        // nothing measured
            stats.Record(120_000, 4, 13_000, 115);

            RdpNetworkSummary? summary = stats.Summary(150_000);

            Assert.That(summary, Is.Not.Null);
            Assert.Multiple(() =>
            {
                Assert.That(summary!.Samples, Is.EqualTo(5));
                Assert.That(summary.BandwidthSamples, Is.EqualTo(2));
                Assert.That(summary.RttSamples, Is.EqualTo(3));
                Assert.That(summary.BandwidthMinKbps, Is.EqualTo(5_000));
                Assert.That(summary.BandwidthAvgKbps, Is.EqualTo(9_000));
                Assert.That(summary.BandwidthMaxKbps, Is.EqualTo(13_000));
                Assert.That(summary.RttMinMs, Is.EqualTo(95));
                Assert.That(summary.RttAvgMs, Is.EqualTo(105));
                Assert.That(summary.RttMaxMs, Is.EqualTo(115));
            });
        }

        [Test]
        public void OnlyPlaceholdersGiveZeroesNotFakeReadings()
        {
            var stats = new RdpNetworkStats();
            stats.Record(0, 3, 56, 150);

            RdpNetworkSummary? summary = stats.Summary(10_000);

            Assert.That(summary, Is.Not.Null);
            Assert.That(summary!.BandwidthMinKbps, Is.Zero);
            Assert.That(summary.BandwidthAvgKbps, Is.Zero);
            Assert.That(summary.RttMinMs, Is.Zero);
            Assert.That(summary.RttAvgMs, Is.Zero);
            Assert.That(summary.BandwidthSamples, Is.Zero);
        }

        [TestCase(56, 150, false)]
        [TestCase(56, 95, true)]
        [TestCase(0, 0, false)]
        [TestCase(5_000, 150, true)]
        [TestCase(5_000, 0, true)]   // sub-millisecond LAN
        [TestCase(0, 1, true)]
        [TestCase(0, 150, false)]
        public void MeasuredRoundTrip(int bandwidthKbps, int rttMs, bool measured) =>
            Assert.That(RdpNetworkStats.IsMeasuredRtt(bandwidthKbps, rttMs), Is.EqualTo(measured));

        [TestCase(0, false)]
        [TestCase(56, false)]
        [TestCase(57, true)]
        [TestCase(5_000, true)]
        public void MeasuredBandwidth(int bandwidthKbps, bool measured) =>
            Assert.That(RdpNetworkStats.IsMeasuredBandwidth(bandwidthKbps), Is.EqualTo(measured));

        [Test]
        public void SummaryCoversTheWholeConnection()
        {
            var stats = new RdpNetworkStats();
            stats.Record(0, 6, 4_000, 20);
            stats.Record(60_000, 3, 1_000, 200);
            stats.Record(90_000, 3, 1_000, 200);

            RdpNetworkSummary? summary = stats.Summary(120_000);

            Assert.That(summary, Is.Not.Null);
            Assert.That(summary!.Samples, Is.EqualTo(3));
            Assert.That(summary.BandwidthMinKbps, Is.EqualTo(1_000));
            Assert.That(summary.BandwidthAvgKbps, Is.EqualTo(2_000));
            Assert.That(summary.BandwidthMaxKbps, Is.EqualTo(4_000));
            Assert.That(summary.RttMinMs, Is.EqualTo(20));
            Assert.That(summary.RttAvgMs, Is.EqualTo(140));
            Assert.That(summary.RttMaxMs, Is.EqualTo(200));
            Assert.That(summary.QualitySeconds, Is.EqualTo("3:60,6:60"));
        }

        [Test]
        public void OutageRunsFromTheFirstAttemptToTheReconnect()
        {
            var stats = new RdpNetworkStats();
            stats.ReconnectAttempt(10_000);
            stats.ReconnectAttempt(15_000);

            long outage = stats.Reconnected(22_000);
            RdpNetworkSummary? summary = stats.Summary(30_000);

            Assert.That(outage, Is.EqualTo(12_000));
            Assert.That(summary!.ReconnectAttempts, Is.EqualTo(2));
            Assert.That(summary.Reconnects, Is.EqualTo(1));
            Assert.That(summary.OutageMs, Is.EqualTo(12_000));
            Assert.That(summary.OutageOpen, Is.False);
        }

        [Test]
        public void AnOutageStillOpenAtTheEndIsCountedAndFlagged()
        {
            var stats = new RdpNetworkStats();
            stats.Record(0, 5, 3_000, 50);
            stats.ReconnectAttempt(40_000);

            RdpNetworkSummary? summary = stats.Summary(55_000);

            Assert.That(summary!.OutageMs, Is.EqualTo(15_000));
            Assert.That(summary.OutageOpen, Is.True);
            Assert.That(summary.Reconnects, Is.EqualTo(0));
        }

        [Test]
        public void CancelOpenOutageDiscardsSleepInterruptedOutageWhileKeepingCompletedOnes()
        {
            var stats = new RdpNetworkStats();
            stats.Record(0, 5, 3_000, 50);
            stats.ReconnectAttempt(10_000);
            Assert.That(stats.Reconnected(22_000), Is.EqualTo(12_000));

            stats.ReconnectAttempt(40_000);
            stats.CancelOpenOutage();

            RdpNetworkSummary? summary = stats.Summary(66_184_000);

            Assert.That(summary, Is.Not.Null);
            Assert.Multiple(() =>
            {
                Assert.That(summary!.OutageMs, Is.EqualTo(12_000));
                Assert.That(summary.OutageOpen, Is.False);
                Assert.That(summary.ReconnectAttempts, Is.EqualTo(2));
                Assert.That(summary.Reconnects, Is.EqualTo(1));
            });
        }

        [Test]
        public void ReconnectedWithoutAnAttemptReportsNoOutage()
        {
            var stats = new RdpNetworkStats();

            Assert.That(stats.Reconnected(5_000), Is.EqualTo(0));
        }

        [Test]
        public void NothingRecordedMeansNoSummary()
        {
            Assert.That(new RdpNetworkStats().Summary(1_000), Is.Null);
        }

        [Test]
        public void NegativeReadingsFromTheControlAreClampedToZero()
        {
            var stats = new RdpNetworkStats();

            RdpNetworkSample? sample = stats.Record(0, 1, -1, -5);

            Assert.That(sample!.BandwidthKbps, Is.EqualTo(0));
            Assert.That(sample.RttMs, Is.EqualTo(0));
        }

        [Test]
        public void QualityTimeIsListedLowestLevelFirst()
        {
            var perQuality = new Dictionary<uint, long> { [6] = 3_600_000, [2] = 45_500 };

            Assert.That(RdpNetworkStats.FormatQualityTime(perQuality), Is.EqualTo("2:45,6:3600"));
            Assert.That(RdpNetworkStats.FormatQualityTime(new Dictionary<uint, long>()), Is.EqualTo("none"));
        }

        [Test]
        public void ThrottleAndQualitySpansUseElapsedTimeFromNonZeroStart()
        {
            var stats = new RdpNetworkStats();
            Assert.That(stats.Record(10_000, 6, 4_000, 20)?.Reason, Is.EqualTo("first"));
            Assert.That(stats.Record(10_000 + RdpNetworkStats.ThrottleMs - 1, 6, 4_000, 20), Is.Null);
            Assert.That(stats.Record(10_000 + RdpNetworkStats.ThrottleMs, 6, 4_000, 20)?.Reason, Is.EqualTo("interval"));
            Assert.That(stats.Record(70_000, 3, 1_000, 200)?.Reason, Is.EqualTo("quality_change"));

            RdpNetworkSummary? summary = stats.Summary(100_000);
            Assert.Multiple(() =>
            {
                Assert.That(summary?.QualitySeconds, Is.EqualTo("3:30,6:60"));
                Assert.That(summary?.ProbeSamples, Is.Zero);
                Assert.That(summary?.ProbeRttAvgMs, Is.Null);
                Assert.That(summary?.ProbeLossPct, Is.Null);
                Assert.That(summary?.ProbeJitterMs, Is.Null);
            });
        }

        [Test]
        public void ComputeProbeWindowHandlesEmptySingleLossAndAsymmetricMedians()
        {
            RdpProbeWindow empty = RdpNetworkStats.ComputeProbeWindow([]);
            Assert.Multiple(() =>
            {
                Assert.That(empty.Samples, Is.Zero);
                Assert.That(empty.Lost, Is.Zero);
                Assert.That(empty.LossPct, Is.Zero);
                Assert.That(empty.RttMedianMs, Is.Null);
                Assert.That(empty.JitterMs, Is.Null);
            });

            RdpProbeWindow single = RdpNetworkStats.ComputeProbeWindow([45]);
            Assert.Multiple(() =>
            {
                Assert.That(single.Samples, Is.EqualTo(1));
                Assert.That(single.RttMinMs, Is.EqualTo(45));
                Assert.That(single.RttMedianMs, Is.EqualTo(45));
                Assert.That(single.RttMaxMs, Is.EqualTo(45));
                Assert.That(single.JitterMs, Is.Null);
            });

            // Answered [100, 10, 40, 20]: sorted [10, 20, 40, 100] -> median index 2 is 40; diffs |10-100|+|40-10|+|20-40| = 140 / 3 = 47.
            RdpProbeWindow asymmetric = RdpNetworkStats.ComputeProbeWindow([100, null, 10, 40, 20]);
            Assert.Multiple(() =>
            {
                Assert.That(asymmetric.Samples, Is.EqualTo(5));
                Assert.That(asymmetric.Lost, Is.EqualTo(1));
                Assert.That(asymmetric.LossPct, Is.EqualTo(20));
                Assert.That(asymmetric.RttMinMs, Is.EqualTo(10));
                Assert.That(asymmetric.RttMedianMs, Is.EqualTo(40));
                Assert.That(asymmetric.RttMaxMs, Is.EqualTo(100));
                Assert.That(asymmetric.JitterMs, Is.EqualTo(47));
            });
        }

        [Test]
        public void RecordProbeTracksThrottleLossBandsWindowBoundsAndSummaries()
        {
            // Loss-only summary keeps RTT and jitter null.
            var lossOnly = new RdpNetworkStats();
            RdpLinkProbeSample? firstLoss = lossOnly.RecordProbe(10_000, null);
            Assert.That(firstLoss?.Reason, Is.EqualTo("first"));
            Assert.That(firstLoss?.Window.LossPct, Is.EqualTo(100));
            RdpNetworkSummary? lossSummary = lossOnly.Summary(20_000);
            Assert.Multiple(() =>
            {
                Assert.That(lossSummary!.ProbeSamples, Is.EqualTo(1));
                Assert.That(lossSummary.ProbeLossPct, Is.EqualTo(100));
                Assert.That(lossSummary.ProbeRttAvgMs, Is.Null);
                Assert.That(lossSummary.ProbeJitterMs, Is.Null);
            });

            // Single answered negative reading clamps to 0 and keeps jitter null.
            var oneAnswered = new RdpNetworkStats();
            RdpLinkProbeSample? clamped = oneAnswered.RecordProbe(10_000, -15);
            Assert.That(clamped?.Window.RttMinMs, Is.Zero);
            RdpNetworkSummary? oneSummary = oneAnswered.Summary(20_000);
            Assert.Multiple(() =>
            {
                Assert.That(oneSummary!.ProbeRttAvgMs, Is.Zero);
                Assert.That(oneSummary.ProbeLossPct, Is.Zero);
                Assert.That(oneSummary.ProbeJitterMs, Is.Null);
            });

            // Throttle, loss-band transitions (0 -> <50 -> >=50), and summary aggregation.
            var stats = new RdpNetworkStats();
            Assert.That(stats.RecordProbe(10_000, 40)?.Reason, Is.EqualTo("first"));       // 0/1 = 0% -> band 0
            Assert.That(stats.RecordProbe(20_000, 60), Is.Null);                            // 0/2 = 0% -> band 0, inside throttle
            Assert.That(stats.RecordProbe(25_000, null)?.Reason, Is.EqualTo("loss_change"));// 1/3 = 33% -> band 1
            Assert.That(stats.RecordProbe(25_000 + RdpNetworkStats.ThrottleMs - 1, 50), Is.Null); // 1/4 = 25% -> band 1, 1 ms before throttle
            RdpLinkProbeSample? interval = stats.RecordProbe(25_000 + RdpNetworkStats.ThrottleMs, 50); // 1/5 = 20% -> band 1, throttle elapsed
            Assert.That(interval?.Reason, Is.EqualTo("interval"));
            Assert.That(stats.RecordProbe(60_000, null), Is.Null);                          // 2/6 = 33% -> band 1
            Assert.That(stats.RecordProbe(65_000, null), Is.Null);                          // 3/7 = 43% -> band 1
            RdpLinkProbeSample? highLoss = stats.RecordProbe(70_000, null);                 // 4/8 = 50% -> band 2
            Assert.That(highLoss?.Reason, Is.EqualTo("loss_change"));
            Assert.That(highLoss?.Window.LossPct, Is.EqualTo(50));

            RdpNetworkSummary? fullSummary = stats.Summary(80_000);
            Assert.Multiple(() =>
            {
                Assert.That(fullSummary!.ProbeSamples, Is.EqualTo(8));
                Assert.That(fullSummary.ProbeLossPct, Is.EqualTo(50));
                Assert.That(fullSummary.ProbeRttAvgMs, Is.EqualTo(50)); // (40+60+50+50)/4
                Assert.That(fullSummary.ProbeJitterMs, Is.EqualTo(10)); // (|60-40|+|50-60|+|50-50|)/3 = 30/3
            });

            // Window size cap (20) and exact time cap (ProbeWindowMs = 300_000).
            var windowCap = new RdpNetworkStats();
            windowCap.RecordProbe(10_000, null);
            Assert.That(windowCap.RecordProbe(10_000 + RdpNetworkStats.ProbeWindowMs, 30)?.Window.Samples, Is.EqualTo(2));
            Assert.That(windowCap.RecordProbe(10_000 + RdpNetworkStats.ProbeWindowMs + 1, 30)?.Window.Samples, Is.EqualTo(2),
                "first probe at 10_000 aged out at 310_001, leaving 310_000 and 310_001");

            var countCap = new RdpNetworkStats();
            for (int i = 0; i < 20; i++)
                countCap.RecordProbe(10_000 + i * 1_000, i == 0 ? null : 20);
            RdpLinkProbeSample? twentyFirst = countCap.RecordProbe(50_000, 20); // drops i==0 loss -> band 1 -> band 0
            Assert.Multiple(() =>
            {
                Assert.That(twentyFirst?.Reason, Is.EqualTo("loss_change"));
                Assert.That(twentyFirst?.Window.Samples, Is.EqualTo(RdpNetworkStats.ProbeWindowSize));
                Assert.That(twentyFirst?.Window.Lost, Is.Zero);
            });
        }
    }
}
