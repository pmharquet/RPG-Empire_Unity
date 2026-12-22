using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;
using Newtonsoft.Json.Serialization;

namespace RpgEmpire.Runtime.Diagnostics.Performance
{
    public enum PerformanceStatistic
    {
        Median,
        Percentile99,
        Maximum,
    }

    /// <summary>Limite à ne pas dépasser, valeur comprise.</summary>
    public sealed class PerformanceRule
    {
        [JsonConstructor]
        public PerformanceRule(string metric, PerformanceStatistic statistic, double limit)
        {
            Metric = metric;
            Statistic = statistic;
            Limit = limit;
        }

        [JsonProperty(Required = Required.Always)]
        public string Metric { get; }

        [JsonProperty(Required = Required.Always)]
        public PerformanceStatistic Statistic { get; }

        [JsonProperty(Required = Required.Always)]
        public double Limit { get; }
    }

    /// <summary>Durée du parcours et limites. Un budget JSON remplace entièrement <see cref="Default"/>.</summary>
    public sealed class PerformanceBudget
    {
        internal static readonly JsonSerializerSettings Json = new JsonSerializerSettings
        {
            ContractResolver = new CamelCasePropertyNamesContractResolver(),
            Converters = { new StringEnumConverter(new CamelCaseNamingStrategy()) },
            MissingMemberHandling = MissingMemberHandling.Error,
            Formatting = Formatting.Indented,
        };

        [JsonConstructor]
        public PerformanceBudget(
            int baselineFrames, int warmupFrames, int measuredFrames, int minimumSamples, IReadOnlyList<PerformanceRule> rules)
        {
            BaselineFrames = baselineFrames;
            WarmupFrames = warmupFrames;
            MeasuredFrames = measuredFrames;
            MinimumSamples = minimumSamples;
            Rules = rules;
        }

        /// <summary>
        /// 60 images par seconde laissent 16,7 ms : 4 ms en temps courant, et la moitié d'une image pour le centième
        /// le plus lent.
        /// </summary>
        public static PerformanceBudget Default { get; } = new PerformanceBudget(
            300,
            1200,
            3600,
            3000,
            new[]
            {
                new PerformanceRule(PerformanceMetrics.CpuTime, PerformanceStatistic.Median, 4d),
                new PerformanceRule(PerformanceMetrics.CpuTime, PerformanceStatistic.Percentile99, 8.3),
                new PerformanceRule(PerformanceMetrics.GpuTime, PerformanceStatistic.Median, 4d),
                new PerformanceRule(PerformanceMetrics.GpuTime, PerformanceStatistic.Percentile99, 8.3),
                new PerformanceRule(PerformanceMetrics.Allocated, PerformanceStatistic.Percentile99, 0d),
            });

        /// <summary>Images relevées sans le jeu, pour connaître les allocations de l'environnement.</summary>
        [JsonProperty(Required = Required.Always)]
        public int BaselineFrames { get; }

        /// <summary>Images du premier parcours, non mesuré.</summary>
        [JsonProperty(Required = Required.Always)]
        public int WarmupFrames { get; }

        [JsonProperty(Required = Required.Always)]
        public int MeasuredFrames { get; }

        /// <summary>En dessous, une mesure limitée est jugée absente et la règle échoue.</summary>
        [JsonProperty(Required = Required.Always)]
        public int MinimumSamples { get; }

        [JsonProperty(Required = Required.Always)]
        public IReadOnlyList<PerformanceRule> Rules { get; }

        /// <exception cref="JsonException">JSON mal formé, champ absent ou inconnu.</exception>
        /// <exception cref="ArgumentException">Valeur impossible.</exception>
        public static PerformanceBudget Parse(string json)
        {
            PerformanceBudget budget = JsonConvert.DeserializeObject<PerformanceBudget>(json, Json)
                ?? throw new ArgumentException("Budget vide.");
            if (budget.BaselineFrames < 1 || budget.WarmupFrames < 1 || budget.MeasuredFrames < 1)
            {
                throw new ArgumentException("Budget : chaque nombre d'images doit être positif.");
            }

            if (budget.MinimumSamples < 1 || budget.MinimumSamples > budget.MeasuredFrames)
            {
                throw new ArgumentException("Budget : minimumSamples doit être entre 1 et measuredFrames.");
            }

            if (budget.Rules.Count == 0)
            {
                throw new ArgumentException("Budget : aucune règle.");
            }

            return budget;
        }

        public string ToJson() => JsonConvert.SerializeObject(this, Json);
    }
}
