using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Newtonsoft.Json;

namespace RpgEmpire.Runtime.Diagnostics.Performance
{
    /// <summary>Résultat d'une règle du budget.</summary>
    public sealed class PerformanceCheck
    {
        internal PerformanceCheck(PerformanceRule rule, double? measured, bool passed)
        {
            Metric = rule.Metric;
            Statistic = rule.Statistic;
            Limit = rule.Limit;
            Measured = measured;
            Passed = passed;
        }

        public string Metric { get; }

        public PerformanceStatistic Statistic { get; }

        public double Limit { get; }

        /// <summary>Nul si les mesures manquent, ce qui est un échec.</summary>
        public double? Measured { get; }

        public bool Passed { get; }

        public override string ToString()
        {
            string measured = Measured?.ToString("0.###", CultureInfo.InvariantCulture) ?? "mesures insuffisantes";
            string limit = Limit.ToString("0.###", CultureInfo.InvariantCulture);
            return $"{Metric} {Statistic} : {measured} (limite {limit})";
        }
    }

    /// <summary>Mesures d'un parcours et verdict.</summary>
    public sealed class PerformanceReport
    {
        private PerformanceReport(
            IReadOnlyDictionary<string, string> environment,
            IReadOnlyDictionary<string, SampleSummary> metrics,
            IReadOnlyList<PerformanceCheck> checks,
            BlockPlan? plan)
        {
            Environment = environment;
            Metrics = metrics;
            Checks = checks;
            IsDisturbed = plan?.IsDisturbed ?? false;
            Blocks = plan?.Blocks ?? Array.Empty<MeasuredBlock>();
        }

        /// <summary>Un budget tenu malgré d'autres programmes est accepté : ils ralentissent le jeu.</summary>
        public bool Passed => Checks.All(check => check.Passed);

        /// <summary>Vrai si d'autres programmes ont chargé la machine pendant des images comptées.</summary>
        public bool IsDisturbed { get; }

        /// <summary>
        /// Vrai si seuls des temps dépassent le budget pendant que d'autres programmes chargeaient la machine : rien ne
        /// dit si le jeu en est la cause.
        /// </summary>
        public bool IsInconclusive => IsDisturbed && !Passed
            && Checks.Where(check => !check.Passed).All(check => check.Measured != null && IsTime(check.Metric));

        /// <summary>Machine et conditions de mesure : sans elles les temps ne se comparent pas.</summary>
        public IReadOnlyDictionary<string, string> Environment { get; }

        /// <summary>Une mesure indisponible sur la machine est absente, jamais à zéro.</summary>
        public IReadOnlyDictionary<string, SampleSummary> Metrics { get; }

        public IReadOnlyList<PerformanceCheck> Checks { get; }

        /// <summary>Blocs mesurés et charge des autres programmes, blocs jetés compris.</summary>
        public IReadOnlyList<MeasuredBlock> Blocks { get; }

        /// <param name="plan">Découpage de la mesure ; null si la machine n'a pas été surveillée.</param>
        public static PerformanceReport Create(
            PerformanceBudget budget,
            IReadOnlyDictionary<string, SampleSeries> series,
            IReadOnlyDictionary<string, string> environment,
            BlockPlan? plan = null)
        {
            Dictionary<string, SampleSummary> metrics = series
                .Where(entry => entry.Value.Count > 0)
                .ToDictionary(entry => entry.Key, entry => entry.Value.Summarize());
            PerformanceCheck[] checks = budget.Rules.Select(rule => Check(rule, metrics, budget.MinimumSamples)).ToArray();
            return new PerformanceReport(environment, metrics, checks, plan);
        }

        public string ToJson() => JsonConvert.SerializeObject(this, PerformanceBudget.Json);

        /// <summary>Une ligne par règle non respectée.</summary>
        public string DescribeFailures() =>
            string.Join("\n", Checks.Where(check => !check.Passed).Select(check => check.ToString()));

        private static bool IsTime(string metric) =>
            metric == PerformanceMetrics.CpuTime || metric == PerformanceMetrics.GpuTime;

        private static PerformanceCheck Check(
            PerformanceRule rule, IReadOnlyDictionary<string, SampleSummary> metrics, int minimumSamples)
        {
            if (!metrics.TryGetValue(rule.Metric, out SampleSummary summary) || summary.Count < minimumSamples)
            {
                return new PerformanceCheck(rule, null, false);
            }

            double measured = rule.Statistic switch
            {
                PerformanceStatistic.Median => summary.Median,
                PerformanceStatistic.Percentile99 => summary.Percentile99,
                _ => summary.Maximum,
            };
            return new PerformanceCheck(rule, measured, measured <= rule.Limit);
        }
    }
}
