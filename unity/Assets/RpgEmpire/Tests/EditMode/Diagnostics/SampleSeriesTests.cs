using System;
using System.Linq;
using NUnit.Framework;
using RpgEmpire.Runtime.Diagnostics.Performance;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace RpgEmpire.Tests.EditMode.Diagnostics
{
    public sealed class SampleSeriesTests
    {
        [Test]
        public void Summarize_InterpolatesBetweenRanks_WhateverTheOrder()
        {
            SampleSummary summary = Series(Enumerable.Range(1, 100).Reverse().Select(value => (double)value).ToArray()).Summarize();

            Assert.That(summary.Count, Is.EqualTo(100));
            Assert.That(summary.Median, Is.EqualTo(50.5).Within(1e-9));
            Assert.That(summary.Percentile99, Is.EqualTo(99.01).Within(1e-9));
            Assert.That(summary.Maximum, Is.EqualTo(100d));
        }

        [Test]
        public void Summarize_IgnoresOnePeakInAThousand_ButReportsItsMaximum()
        {
            double[] values = Enumerable.Repeat(2d, 1000).ToArray();
            values[500] = 90d;

            SampleSummary summary = Series(values).Summarize();

            Assert.That(summary.Median, Is.EqualTo(2d));
            Assert.That(summary.Percentile99, Is.EqualTo(2d));
            Assert.That(summary.Maximum, Is.EqualTo(90d));
        }

        [Test]
        public void Summarize_OfOneValue_IsThatValue()
        {
            SampleSummary summary = Series(7d).Summarize();

            Assert.That(new[] { summary.Median, summary.Percentile99, summary.Maximum }, Is.All.EqualTo(7d));
        }

        [Test]
        public void Summarize_OfNothing_Throws()
        {
            Assert.Throws<InvalidOperationException>(() => new SampleSeries(1).Summarize());
        }

        [Test]
        public void Add_StopsAtCapacity_AndRejectsNonNumbers()
        {
            var series = new SampleSeries(1);
            series.Add(1d);
            series.Add(2d);

            Assert.That(series.Count, Is.EqualTo(1));
            Assert.Throws<ArgumentOutOfRangeException>(() => series.Add(double.NaN));
        }

        [Test]
        public void Add_DoesNotAllocate()
        {
            var series = new SampleSeries(1000);
            series.Add(0d);

            // Pas GC.GetAllocatedBytesForCurrentThread : il rend toujours 0 dans l'éditeur.
            Assert.That(
                () =>
                {
                    for (int i = 0; i < 999; i++)
                    {
                        series.Add(i);
                    }
                },
                Is.Not.AllocatingGCMemory());
        }

        [Test]
        public void Above_RemovesTheBaseline_WithoutGoingNegative()
        {
            SampleSummary summary = Series(100d, 150d, 90d).Above(100d).Summarize();

            Assert.That(summary.Median, Is.Zero);
            Assert.That(summary.Maximum, Is.EqualTo(50d));
        }

        [Test]
        public void CopyFrom_KeepsValuesThatRewindForgets()
        {
            SampleSeries series = Series(1d, 2d, 3d);
            double[] copy = series.CopyFrom(1);
            series.RewindTo(1);

            Assert.That(copy, Is.EqualTo(new[] { 2d, 3d }));
            Assert.Throws<ArgumentOutOfRangeException>(() => series.CopyFrom(2));
        }

        [Test]
        public void RewindTo_ForgetsLaterValues_AndLeavesRoomForNewOnes()
        {
            SampleSeries series = Series(1d, 2d, 50d);
            series.RewindTo(2);
            series.Add(3d);

            Assert.That(series.Summarize().Maximum, Is.EqualTo(3d));
            Assert.That(series.Count, Is.EqualTo(3));
            Assert.Throws<ArgumentOutOfRangeException>(() => series.RewindTo(4));
        }

        private static SampleSeries Series(params double[] values)
        {
            var series = new SampleSeries(values.Length);
            foreach (double value in values)
            {
                series.Add(value);
            }

            return series;
        }
    }
}
