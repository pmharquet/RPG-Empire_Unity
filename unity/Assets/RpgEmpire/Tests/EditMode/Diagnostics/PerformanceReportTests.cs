using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using RpgEmpire.Runtime.Diagnostics.Performance;

namespace RpgEmpire.Tests.EditMode.Diagnostics
{
    public sealed class PerformanceReportTests
    {
        private const string BudgetJson = @"{
            'baselineFrames': 1, 'warmupFrames': 1, 'measuredFrames': 10, 'minimumSamples': 5,
            'rules': [{ 'metric': 'cpuMs', 'statistic': 'median', 'limit': 4 }]
        }";

        [TestCase(3.9, true)]
        [TestCase(4d, true)]
        [TestCase(4.1, false)]
        public void Rule_AcceptsTheLimitItself(double value, bool expected)
        {
            PerformanceReport report = Report(5, value);

            Assert.That(report.Passed, Is.EqualTo(expected));
            Assert.That(report.Checks.Single().Measured, Is.EqualTo(value).Within(1e-9));
        }

        [TestCase(0)]
        [TestCase(4)]
        public void MissingSamples_FailInsteadOfPassingSilently(int count)
        {
            PerformanceReport report = Report(count, 1d);

            Assert.That(report.Passed, Is.False);
            Assert.That(report.Checks.Single().Measured, Is.Null);
            Assert.That(report.DescribeFailures(), Does.Contain("cpuMs").And.Contain("insuffisantes"));
        }

        [Test]
        public void UnknownMetric_Fails()
        {
            PerformanceBudget budget = PerformanceBudget.Parse(BudgetJson.Replace("cpuMs", "inconnue"));

            Assert.That(Report(5, 1d, budget).Passed, Is.False);
        }

        [TestCase("median", true)]
        [TestCase("percentile99", false)]
        [TestCase("maximum", false)]
        public void Rule_ReadsItsOwnStatistic(string statistic, bool expected)
        {
            PerformanceBudget budget = PerformanceBudget.Parse(BudgetJson.Replace("median", statistic));
            var series = new SampleSeries(10);
            for (int i = 0; i < 10; i++)
            {
                series.Add(i == 0 ? 50d : 1d);
            }

            Assert.That(Create(budget, series).Passed, Is.EqualTo(expected));
        }

        [Test]
        public void OneBrokenRule_FailsTheReport_AndIsTheOnlyOneDescribed()
        {
            var budget = new PerformanceBudget(1, 1, 10, 5, new[]
            {
                new PerformanceRule("cpuMs", PerformanceStatistic.Median, 4d),
                new PerformanceRule("cpuMs", PerformanceStatistic.Maximum, 2d),
            });
            PerformanceReport report = Report(5, 3d, budget);

            Assert.That(report.Passed, Is.False);
            Assert.That(report.DescribeFailures(), Is.EqualTo("cpuMs Maximum : 3 (limite 2)"));
        }

        [TestCase(1d, true, true, false, Description = "budget tenu malgré les autres programmes")]
        [TestCase(9d, true, false, true, Description = "les autres programmes ont pu ralentir le jeu")]
        [TestCase(9d, false, false, false, Description = "le jeu seul est trop lent")]
        public void DisturbedMachine_ExcusesOnlyAnExceededTime(
            double cpuMs, bool isDisturbed, bool passed, bool isInconclusive)
        {
            JObject json = JObject.Parse(DisturbedReport(isDisturbed, cpuMs, 0d).ToJson());

            Assert.That((bool)json["passed"]!, Is.EqualTo(passed));
            Assert.That((bool)json["isDisturbed"]!, Is.EqualTo(isDisturbed));
            Assert.That((bool)json["isInconclusive"]!, Is.EqualTo(isInconclusive));
            Assert.That((bool)json["blocks"]![0]!["isKept"]!, Is.True);
        }

        [Test]
        public void DisturbedMachine_DoesNotExcuseAnAllocation()
        {
            // Un autre programme n'alloue pas dans le jeu.
            PerformanceReport report = DisturbedReport(true, 9d, 64d);

            Assert.That(report.Passed, Is.False);
            Assert.That(report.IsInconclusive, Is.False);
        }

        [Test]
        public void ToJson_HoldsVerdictMeasuresAndEnvironment()
        {
            JObject json = JObject.Parse(Report(5, 3d).ToJson());

            Assert.That((bool)json["passed"]!, Is.True);
            Assert.That((double)json["metrics"]!["cpuMs"]!["percentile99"]!, Is.EqualTo(3d));
            Assert.That((string)json["checks"]![0]!["statistic"]!, Is.EqualTo("median"));
            Assert.That((string)json["environment"]!["gpu"]!, Is.EqualTo("test"));
        }

        [Test]
        public void DefaultBudget_RoundTripsThroughJson()
        {
            string json = PerformanceBudget.Default.ToJson();

            Assert.That(PerformanceBudget.Parse(json).ToJson(), Is.EqualTo(json));
            Assert.That(PerformanceBudget.Parse(json).Rules.Count, Is.EqualTo(5));
        }

        [TestCase("'limit': 4", "")]
        [TestCase("limit", "limite")]
        [TestCase("median", "moyenne")]
        [TestCase("'warmupFrames': 1,", "")]
        public void Parse_RejectsUnreadableBudgets(string text, string replacement)
        {
            Assert.That(() => PerformanceBudget.Parse(BudgetJson.Replace(text, replacement)), Throws.InstanceOf<JsonException>());
        }

        [TestCase("'measuredFrames': 10", "'measuredFrames': 0")]
        [TestCase("'minimumSamples': 5", "'minimumSamples': 11")]
        [TestCase("{ 'metric': 'cpuMs', 'statistic': 'median', 'limit': 4 }", "")]
        public void Parse_RejectsImpossibleBudgets(string text, string replacement)
        {
            Assert.Throws<ArgumentException>(() => PerformanceBudget.Parse(BudgetJson.Replace(text, replacement)));
        }

        private static PerformanceReport DisturbedReport(bool isDisturbed, double cpuMs, double allocatedBytes)
        {
            var budget = new PerformanceBudget(1, 1, 10, 1, new[]
            {
                new PerformanceRule("cpuMs", PerformanceStatistic.Median, 4d),
                new PerformanceRule("allocatedBytes", PerformanceStatistic.Percentile99, 0d),
            });
            var plan = new BlockPlan(300);
            double load = isDisturbed ? 1d : 0d;
            plan.Judge(new MachineLoad(load, load, null), canRetry: false);
            var cpu = new SampleSeries(1);
            cpu.Add(cpuMs);
            var allocated = new SampleSeries(1);
            allocated.Add(allocatedBytes);
            return PerformanceReport.Create(
                budget,
                new Dictionary<string, SampleSeries> { ["cpuMs"] = cpu, ["allocatedBytes"] = allocated },
                new Dictionary<string, string>(),
                plan);
        }

        private static PerformanceReport Report(int count, double value, PerformanceBudget? budget = null)
        {
            var series = new SampleSeries(10);
            for (int i = 0; i < count; i++)
            {
                series.Add(value);
            }

            return Create(budget ?? PerformanceBudget.Parse(BudgetJson), series);
        }

        private static PerformanceReport Create(PerformanceBudget budget, SampleSeries series) => PerformanceReport.Create(
            budget,
            new Dictionary<string, SampleSeries> { ["cpuMs"] = series },
            new Dictionary<string, string> { ["gpu"] = "test" });
    }
}
