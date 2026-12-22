using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using RpgEmpire.Domain.World;

namespace RpgEmpire.Tests.PlayMode.World.Collisions
{
    /// <summary>Balayages de la physique, jugés un par un par <see cref="SweepRule"/>.</summary>
    public sealed class SweepReport
    {
        private const double Pixel = 1d / MapCoordinates.PixelsPerTile;

        private readonly string _name;
        private readonly CollisionMap _map;
        private readonly List<(SweepGap Gap, string Sweep)> _gaps = new List<(SweepGap, string)>();
        private int _startedBlocked;
        private int _stopped;
        private int _early;
        private double _worst;

        public SweepReport(string name, CollisionMap map)
        {
            _name = name;
            _map = SweepRule.AsVolumes(map);
        }

        /// <summary>Balayages partis d'un point libre.</summary>
        public int Count { get; private set; }

        /// <param name="stop">Distance d'arrêt de la physique, ou l'infini si rien ne l'arrête.</param>
        public void Add(TileRect body, double halfHeight, TilePoint direction, double length, double stop)
        {
            if (SweepRule.FindGap(_map, body, halfHeight, direction, length, stop) is SweepGap gap)
            {
                _gaps.Add((gap, FormattableString.Invariant(
                    $"départ {body.MinX:R} ; {body.MinL:R}, taille {body.Width:R} x {body.Depth:R}, sens {direction}, longueur {length:R}")));
            }

            if (_map.IsBlocked(body))
            {
                _startedBlocked++;
                return;
            }

            Count++;
            double exact = Math.Min(length, SweepRule.ContactOf(_map, body, direction, length));
            double early = exact - Math.Min(length, stop);
            _stopped += exact < length ? 1 : 0;
            _early += early > Pixel ? 1 : 0;
            _worst = Math.Max(_worst, early);
        }

        /// <param name="minimumStopped">Part de balayages arrêtés sous laquelle le test ne prouverait rien.</param>
        public void AssertRight(double minimumStopped)
        {
            string[] errors = _gaps.Where(entry => entry.Gap.IsError).Select(entry => $"{entry.Gap} ; {entry.Sweep}").ToArray();
            string worstShare = SweepGap.FormatShare(_gaps.Select(entry => entry.Gap.Share).DefaultIfEmpty(0).Max());
            TestContext.WriteLine(FormattableString.Invariant(
                $"ARRETS {_name} : {Count} balayages, {_stopped} arrêtés par le domaine, {_early} arrêtés trop tôt de plus d'un pixel par la physique, au pire de {_worst:0.###} tuiles ; {_startedBlocked} de plus partis d'un obstacle ; {_gaps.Count} écarts, au plus {worstShare} ; {errors.Length} erreurs"));
            foreach ((SweepGap gap, string sweep) in _gaps.OrderByDescending(entry => entry.Gap.Share))
            {
                TestContext.WriteLine($"ECART {gap} ; {sweep}");
            }

            Assert.That(_stopped, Is.GreaterThan(Count * minimumStopped), "trop peu de balayages rencontrent un obstacle");
            Assert.That(errors, Is.Empty);
        }
    }
}
