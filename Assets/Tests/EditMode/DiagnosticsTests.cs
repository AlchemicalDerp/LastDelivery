using LastDelivery.Core;
using LastDelivery.Diagnostics;
using LastDelivery.Weather;
using NUnit.Framework;

namespace LastDelivery.Tests
{
    public class DiagnosticsTests
    {
        [Test]
        public void FrameStatsMeanAndPercentiles()
        {
            var stats = new FrameStats(100);
            for (int i = 1; i <= 100; i++)
                stats.Add(i);
            Assert.That(stats.Mean, Is.EqualTo(50.5f).Within(1e-4f));
            Assert.That(stats.Percentile(50), Is.EqualTo(50f));
            Assert.That(stats.Percentile(95), Is.EqualTo(95f));
            Assert.That(stats.Percentile(100), Is.EqualTo(100f));
            Assert.That(stats.Max, Is.EqualTo(100f));
        }

        [Test]
        public void FrameStatsKeepsOnlyTheLatestWindow()
        {
            var stats = new FrameStats(3);
            foreach (float ms in new[] { 100f, 1f, 2f, 3f })
                stats.Add(ms);
            Assert.That(stats.Count, Is.EqualTo(3));
            Assert.That(stats.Max, Is.EqualTo(3f));
        }

        [Test]
        public void EmptyFrameStatsAreZero()
        {
            var stats = new FrameStats(10);
            Assert.That(stats.Mean, Is.Zero);
            Assert.That(stats.Percentile(99), Is.Zero);
        }

        [Test]
        public void PerfArgsParse()
        {
            var args = PerfRunArgs.Parse(new[]
            {
                "LastDelivery.exe", "-ld-perf", "-ld-quality", "Low", "-ld-seconds", "12.5", "-ld-warmup", "2",
                "-ld-out", "out.json", "-ld-screenshot", "shot.png", "-ld-shots", "4",
            });
            Assert.That(args.Enabled, Is.True);
            Assert.That(args.Quality, Is.EqualTo("Low"));
            Assert.That(args.Seconds, Is.EqualTo(12.5f));
            Assert.That(args.WarmupSeconds, Is.EqualTo(2f));
            Assert.That(args.OutputPath, Is.EqualTo("out.json"));
            Assert.That(args.ScreenshotPath, Is.EqualTo("shot.png"));
            Assert.That(args.MidRunShots, Is.EqualTo(4));
        }

        [Test]
        public void MidRunShotsAreNumberedBesideTheFinalShot()
        {
            Assert.That(PerfRun.ShotPath("Logs/shot-normal.png", 2).Replace('\\', '/'), Is.EqualTo("Logs/shot-normal-2.png"));
            Assert.That(PerfRun.ShotPath("shot.png", 1), Is.EqualTo("shot-1.png"));
        }

        [Test]
        public void PerfArgsOffByDefaultAndIgnoreBadNumbers()
        {
            var args = PerfRunArgs.Parse(new[] { "LastDelivery.exe", "-ld-seconds", "abc" });
            Assert.That(args.Enabled, Is.False);
            Assert.That(args.Seconds, Is.EqualTo(30f));
        }

        [Test]
        public void QualityCyclesBetweenTheTwoPresets()
        {
            Assert.That(QualityPresets.Next(QualityPresets.Normal), Is.EqualTo(QualityPresets.Low));
            Assert.That(QualityPresets.Next(QualityPresets.Low), Is.EqualTo(QualityPresets.Normal));
        }

        [Test]
        public void RainRateScalesWithIntensityAndPreset()
        {
            Assert.That(RainController.ScaledRate(1000f, 0.5f, lowPreset: false, 0.4f), Is.EqualTo(500f).Within(1e-3f));
            Assert.That(RainController.ScaledRate(1000f, 1f, lowPreset: true, 0.4f), Is.EqualTo(400f).Within(1e-3f));
            Assert.That(RainController.ScaledRate(1000f, 2f, lowPreset: false, 0.4f), Is.EqualTo(1000f).Within(1e-3f));
        }
    }
}
