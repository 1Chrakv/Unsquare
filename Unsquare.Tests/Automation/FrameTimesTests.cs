using System;
using NUnit.Framework;
using Unsquare.Core.Automation;

namespace Unsquare.Tests.Automation
{
    public class FrameTimesTests
    {
        [Test]
        public void Summarize_HundredFrames_GivesNearestRankPercentiles()
        {
            var times = new FrameTimes(100);
            for (int i = 100; i >= 1; i--)
                times.Add(i);
            var summary = times.Summarize();
            Assert.That(summary.Frames, Is.EqualTo(100));
            Assert.That(summary.Median, Is.EqualTo(50f));
            Assert.That(summary.P95, Is.EqualTo(95f));
            Assert.That(summary.P99, Is.EqualTo(99f));
            Assert.That(summary.Max, Is.EqualTo(100f));
            Assert.That(summary.Mean, Is.EqualTo(50.5f).Within(1e-4f));
        }

        [Test]
        public void Summarize_SlowFrames_CountsThresholds()
        {
            var times = new FrameTimes(4);
            foreach (var ms in new[] { 16f, 40f, 60f, 120f })
                times.Add(ms);
            var summary = times.Summarize();
            Assert.That(summary.Over33, Is.EqualTo(3));
            Assert.That(summary.Over50, Is.EqualTo(2));
            Assert.That(summary.Over100, Is.EqualTo(1));
            Assert.That(summary.Seconds, Is.EqualTo(0.236f).Within(1e-5f));
        }

        [Test]
        public void Add_BeyondCapacity_IsIgnored()
        {
            var times = new FrameTimes(2);
            times.Add(1);
            times.Add(2);
            times.Add(1000);
            Assert.That(times.IsFull, Is.True);
            Assert.That(times.Summarize().Max, Is.EqualTo(2f));
        }

        [Test]
        public void Summarize_NoFrames_IsEmpty() =>
            Assert.That(new FrameTimes(3).Summarize().Frames, Is.EqualTo(0));

        [Test]
        public void Constructor_NoCapacity_Throws() =>
            Assert.Throws<ArgumentException>(() => new FrameTimes(0));
    }
}
