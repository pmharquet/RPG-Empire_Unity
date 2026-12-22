using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using NUnit.Framework;
using RpgEmpire.Domain.Combat;
using RpgEmpire.Domain.Common;
using RpgEmpire.Domain.Lighting;
using RpgEmpire.Domain.World;
using RpgEmpire.Runtime.App;
using RpgEmpire.Runtime.Diagnostics.Performance;
using RpgEmpire.Runtime.Lighting;
using RpgEmpire.Tests.PlayMode.Journeys;
using UnityEngine;
using Object = UnityEngine.Object;

namespace RpgEmpire.Tests.PlayMode.Performance
{
    /// <summary>
    /// Le joueur court en aller-retour à l'endroit le plus chargé d'une zone, poursuivi par ses monstres, à une heure
    /// qui ne change pas. C'est une mesure, pas un parcours : il y est posé et soigné d'office.
    /// </summary>
    internal sealed class ZoneScenario : IPerformanceScenario, IDisposable
    {
        /// <summary>Un aller prend 1 s ; au-delà, un monstre barre la route.</summary>
        private const double MaxRunSeconds = 1.5;

        private readonly BootstrapScenario _game = new BootstrapScenario();
        private readonly string _zone;
        private readonly float _hour;
        private VirtualHands? _hands;
        private BusiestPlace _place = null!;
        private PhysicalKey _direction = PhysicalKey.D;
        private double _turnedAt;

        /// <param name="zone">Nom de la zone dans la carte.</param>
        /// <param name="hour">Heure du jeu, de 0 à 24.</param>
        public ZoneScenario(string zone, float hour)
        {
            _zone = zone;
            _hour = hour;
        }

        public float MapWidth => _game.MapWidth;

        public float MapHeight => _game.MapHeight;

        public bool IsPlaying => _game.IsPlaying;

        /// <summary>Monstres vivants que la simulation fait agir en ce moment.</summary>
        public int ActiveMonsters => ZoneSurvey.CountActive(
            World.Monsters.Simulation.Actors.Where(actor => actor.IsAlive).Select(actor => actor.Position),
            Feet,
            World.Monsters.Simulation.Ai.ActiveMargin);

        private GameWorld World => _game.Game.World!;

        private MapPosition Feet
        {
            get
            {
                TileVector position = World.Player.Simulation.Position;
                return new MapPosition(position.X, position.Y);
            }
        }

        public IEnumerator Load()
        {
            yield return _game.Load();
            var sun = Object.FindAnyObjectByType<SunController>();
            var lamps = Object.FindAnyObjectByType<PointLightPool>();
            Assert.That(sun != null && lamps != null, Is.True, "ni soleil ni lampes dans la scène");

            // Personne n'avance l'horloge donnée au soleil.
            sun!.Bind(new GameClock(startHour: _hour));
            var survey = new ZoneSurvey(
                _game.Game.Map,
                World,
                (int)MapWidth,
                (int)MapHeight,
                lamps!.Lights,
                sun.NightFactor);
            _place = survey.Find(_zone);

            var feet = new TileVector(_place.Feet.X, _place.Feet.Row);
            World.Player.Simulation.Place(feet);
            _game.Game.Session!.MoveTo(feet);
            _hands = new VirtualHands();
            _hands.Press(PhysicalKey.LeftShift);
            _hands.Press(_direction);
            _turnedAt = Time.unscaledTimeAsDouble;
            yield return null;
        }

        public void LookAt(MapPosition center) => _game.LookAt(center);

        /// <summary>À chaque image : fait demi-tour au bout de la course et garde le joueur en vie.</summary>
        public void Run()
        {
            Health health = _game.Game.Session!.Health;
            if (health.Current * 2 < health.Max)
            {
                health.Heal(health.Max);
            }

            bool isGoingRight = _direction == PhysicalKey.D;
            float done = isGoingRight ? Feet.X - _place.Feet.X : _place.Feet.X - Feet.X;
            double now = Time.unscaledTimeAsDouble;
            if (done >= ZoneSurvey.HalfRun || now - _turnedAt >= MaxRunSeconds)
            {
                _hands!.Release(_direction);
                _direction = isGoingRight ? PhysicalKey.A : PhysicalKey.D;
                _hands.Press(_direction);
                _turnedAt = now;
            }
        }

        /// <summary>Écrit l'endroit choisi et ses charges, à côté du maximum de la zone.</summary>
        public void Describe(IDictionary<string, string> report)
        {
            report["zone"] = _zone;
            report["hour"] = _hour.ToString(CultureInfo.InvariantCulture);
            report["place"] = _place.Feet.ToString();
            foreach (KeyValuePair<string, double> load in _place.Amounts)
            {
                report[load.Key] = FormattableString.Invariant(
                    $"{load.Value:0.##}, maximum de la zone {_place.Highest[load.Key]:0.##}");
            }

            report["monstresActifsALaFin"] = ActiveMonsters.ToString(CultureInfo.InvariantCulture);
        }

        public void Dispose() => _hands?.Dispose();
    }
}
