using System;
using System.Collections.Generic;
using System.Linq;

namespace RpgEmpire.Domain.Lighting
{
    /// <summary>
    /// Trajet de contrôle des lumières : de lampadaire en lampadaire, toujours vers le plus proche pas encore vu, à la
    /// vitesse de course du joueur, puis retour. Positions (x, ligne) en tuiles.
    /// </summary>
    public sealed class LampRoute
    {
        /// <summary>Course du joueur, en tuiles par seconde : 300 pixels d'art.</summary>
        public const float RunSpeed = 6.25f;

        private readonly List<(float X, float Row)> _stops = new List<(float X, float Row)>();
        private readonly List<double> _arrivals = new List<double>();

        public LampRoute(IEnumerable<PointLightDefinition> lights)
        {
            var left = lights.Where(light => light.Kind.Name == "lamp").Select(light => (light.X, Row: light.Y)).ToList();
            if (left.Count < 2)
            {
                throw new ArgumentException("Il faut au moins deux lampadaires.", nameof(lights));
            }

            var next = left[0];
            var time = 0d;
            while (true)
            {
                left.Remove(next);
                _stops.Add(next);
                _arrivals.Add(time);
                if (left.Count == 0)
                {
                    break;
                }

                var last = next;
                next = left.OrderBy(lamp => Distance(last, lamp)).First();
                time += Distance(last, next) / RunSpeed;
            }
        }

        /// <summary>Durée de l'aller, en secondes.</summary>
        public double Seconds => _arrivals[_arrivals.Count - 1];

        public (float X, float Row) At(double seconds)
        {
            var time = Math.Max(0d, seconds) % (2d * Seconds);
            time = Math.Min(time, (2d * Seconds) - time);
            var next = 1;
            while (next < _arrivals.Count - 1 && _arrivals[next] < time)
            {
                next++;
            }

            var (from, to) = (_stops[next - 1], _stops[next]);
            var length = _arrivals[next] - _arrivals[next - 1];
            var part = length > 0d ? (float)((time - _arrivals[next - 1]) / length) : 1f;
            return (from.X + ((to.X - from.X) * part), from.Row + ((to.Row - from.Row) * part));
        }

        private static double Distance((float X, float Row) a, (float X, float Row) b)
        {
            double x = a.X - b.X, row = a.Row - b.Row;
            return Math.Sqrt((x * x) + (row * row));
        }
    }
}
