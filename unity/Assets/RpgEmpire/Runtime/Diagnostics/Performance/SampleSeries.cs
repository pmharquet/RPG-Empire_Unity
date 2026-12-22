using System;

namespace RpgEmpire.Runtime.Diagnostics.Performance
{
    /// <summary>Une mesure par image, dans un tableau alloué d'avance pour ne pas fausser les allocations relevées.</summary>
    public sealed class SampleSeries
    {
        private readonly double[] _values;

        public SampleSeries(int capacity)
        {
            if (capacity <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(capacity));
            }

            _values = new double[capacity];
        }

        public int Count { get; private set; }

        /// <summary>Ajoute une mesure ; sans effet une fois la série pleine.</summary>
        public void Add(double value)
        {
            if (double.IsNaN(value) || double.IsInfinity(value))
            {
                throw new ArgumentOutOfRangeException(nameof(value));
            }

            if (Count < _values.Length)
            {
                _values[Count++] = value;
            }
        }

        /// <summary>Copie des mesures à partir de celle-ci.</summary>
        public double[] CopyFrom(int first)
        {
            if (first < 0 || first > Count)
            {
                throw new ArgumentOutOfRangeException(nameof(first));
            }

            var copy = new double[Count - first];
            Array.Copy(_values, first, copy, 0, copy.Length);
            return copy;
        }

        /// <summary>Oublie les mesures ajoutées depuis que la série en comptait autant.</summary>
        public void RewindTo(int count)
        {
            if (count < 0 || count > Count)
            {
                throw new ArgumentOutOfRangeException(nameof(count));
            }

            Count = count;
        }

        /// <summary>Série diminuée d'un niveau de référence, sans descendre sous zéro.</summary>
        public SampleSeries Above(double baseline)
        {
            var result = new SampleSeries(_values.Length);
            for (int i = 0; i < Count; i++)
            {
                result.Add(Math.Max(0d, _values[i] - baseline));
            }

            return result;
        }

        /// <exception cref="InvalidOperationException">La série est vide.</exception>
        public SampleSummary Summarize()
        {
            if (Count == 0)
            {
                throw new InvalidOperationException("Aucune mesure à résumer.");
            }

            var sorted = new double[Count];
            Array.Copy(_values, sorted, Count);
            Array.Sort(sorted);
            return new SampleSummary(Count, Percentile(sorted, 0.5), Percentile(sorted, 0.99), sorted[Count - 1]);
        }

        /// <summary>Centile par interpolation linéaire entre les deux rangs voisins.</summary>
        private static double Percentile(double[] sorted, double fraction)
        {
            double rank = fraction * (sorted.Length - 1);
            int below = (int)rank;
            int above = Math.Min(below + 1, sorted.Length - 1);
            return sorted[below] + ((sorted[above] - sorted[below]) * (rank - below));
        }
    }

    public readonly struct SampleSummary
    {
        public SampleSummary(int count, double median, double percentile99, double maximum)
        {
            Count = count;
            Median = median;
            Percentile99 = percentile99;
            Maximum = maximum;
        }

        public int Count { get; }

        public double Median { get; }

        public double Percentile99 { get; }

        public double Maximum { get; }
    }
}
