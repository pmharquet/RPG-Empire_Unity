using System;
using System.Collections.Generic;
using System.Linq;
using RpgEmpire.Domain.Common;

namespace RpgEmpire.Runtime.Diagnostics.Performance
{
    /// <summary>Un travail demandé au jeu, selon l'endroit où se tient le joueur.</summary>
    public sealed class PlaceLoad
    {
        /// <param name="name">Nom écrit dans le rapport.</param>
        /// <param name="at">Quantité pour cette position des pieds, jamais négative.</param>
        public PlaceLoad(string name, Func<MapPosition, double> at)
        {
            Name = name;
            At = at;
        }

        public string Name { get; }

        public Func<MapPosition, double> At { get; }
    }

    /// <summary>
    /// Endroit le plus chargé parmi plusieurs. Les charges n'ont pas la même unité : chacune compte pour sa part du
    /// maximum trouvé, à égalité avec les autres. C'est un choix d'endroit, pas une estimation du temps d'image.
    /// </summary>
    public sealed class BusiestPlace
    {
        private BusiestPlace(
            MapPosition feet,
            double score,
            IReadOnlyDictionary<string, double> amounts,
            IReadOnlyDictionary<string, double> highest)
        {
            Feet = feet;
            Score = score;
            Amounts = amounts;
            Highest = highest;
        }

        public MapPosition Feet { get; }

        /// <summary>Somme des parts : le nombre de charges si toutes sont ici à leur maximum.</summary>
        public double Score { get; }

        /// <summary>Quantité de chaque charge ici.</summary>
        public IReadOnlyDictionary<string, double> Amounts { get; }

        /// <summary>Plus grande quantité de chaque charge, tous endroits confondus.</summary>
        public IReadOnlyDictionary<string, double> Highest { get; }

        /// <exception cref="ArgumentException">Aucun endroit, ou aucune charge nulle part.</exception>
        public static BusiestPlace Find(IReadOnlyList<MapPosition> places, IReadOnlyList<PlaceLoad> loads)
        {
            if (places.Count == 0)
            {
                throw new ArgumentException("Aucun endroit à comparer.", nameof(places));
            }

            double[][] amounts = loads.Select(load => places.Select(load.At).ToArray()).ToArray();
            double[] highest = amounts.Select(values => values.Max()).ToArray();
            if (highest.All(value => value <= 0d))
            {
                throw new ArgumentException("Aucune charge à comparer.", nameof(loads));
            }

            int best = 0;
            double bestScore = double.NegativeInfinity;
            for (int place = 0; place < places.Count; place++)
            {
                double score = 0d;
                for (int load = 0; load < loads.Count; load++)
                {
                    score += highest[load] > 0d ? amounts[load][place] / highest[load] : 0d;
                }

                if (score > bestScore)
                {
                    best = place;
                    bestScore = score;
                }
            }

            return new BusiestPlace(
                places[best],
                bestScore,
                Enumerable.Range(0, loads.Count).ToDictionary(load => loads[load].Name, load => amounts[load][best]),
                Enumerable.Range(0, loads.Count).ToDictionary(load => loads[load].Name, load => highest[load]));
        }
    }
}
