using System;
using System.Collections.Generic;
using System.Globalization;

namespace RpgEmpire.Runtime.Diagnostics.Performance
{
    /// <summary>
    /// Additionne le compteur Windows « GPU Engine » par moteur graphique. Il a une valeur par programme et par moteur,
    /// nommée <c>pid_1234_luid_0x00000000_0x0000C2F5_phys_0_eng_0_engtype_3D</c>.
    /// </summary>
    public sealed class GpuEngineLoad
    {
        private const string ProcessPrefix = "pid_";

        private readonly HashSet<int> _ignored;
        private readonly Dictionary<string, double> _engines = new Dictionary<string, double>();

        /// <param name="ignoredProcesses">Le jeu, et ce qui ne travaille que pour l'afficher.</param>
        public GpuEngineLoad(IEnumerable<int> ignoredProcesses)
        {
            _ignored = new HashSet<int>(ignoredProcesses);
        }

        /// <param name="percent">Occupation du moteur par ce programme, de 0 à 100.</param>
        /// <exception cref="FormatException">Nom inconnu : la charge ne peut pas être attribuée.</exception>
        public void Add(string instance, double percent)
        {
            int end = instance.IndexOf('_', Math.Min(ProcessPrefix.Length, instance.Length));
            if (!instance.StartsWith(ProcessPrefix, StringComparison.Ordinal) || end < 0
                || !int.TryParse(
                    instance.Substring(ProcessPrefix.Length, end - ProcessPrefix.Length),
                    NumberStyles.None,
                    CultureInfo.InvariantCulture,
                    out int process))
            {
                throw new FormatException($"Compteur GPU au nom inattendu : {instance}");
            }

            if (!_ignored.Contains(process))
            {
                string engine = instance.Substring(end + 1);
                _engines.TryGetValue(engine, out double sum);
                _engines[engine] = sum + percent;
            }
        }

        /// <summary>Part du moteur le plus pris, de 0 à 1.</summary>
        public double Highest()
        {
            double highest = 0d;
            foreach (double percent in _engines.Values)
            {
                highest = Math.Max(highest, percent);
            }

            return Math.Min(1d, highest / 100d);
        }
    }
}
