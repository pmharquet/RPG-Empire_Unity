using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using RpgEmpire.Domain.Common;
using RpgEmpire.Domain.Lighting;
using RpgEmpire.Runtime.Lighting;
using Object = UnityEngine.Object;

namespace RpgEmpire.Tests.PlayMode.Performance
{
    /// <summary>Le jeu à minuit : personne n'avance l'horloge donnée au soleil.</summary>
    internal sealed class NightScenario : IPerformanceScenario
    {
        private readonly BootstrapScenario _game = new BootstrapScenario();

        public float MapWidth => _game.MapWidth;

        public float MapHeight => _game.MapHeight;

        /// <summary>Lumières de la carte, connues après <see cref="Load"/>.</summary>
        public IReadOnlyList<PointLightDefinition> Lights { get; private set; } = Array.Empty<PointLightDefinition>();

        public IEnumerator Load()
        {
            yield return _game.Load();
            var sun = Object.FindAnyObjectByType<SunController>();
            var pool = Object.FindAnyObjectByType<PointLightPool>();
            Assert.That(sun != null, Is.True, "aucun SunController dans la scène : il n'y ferait pas nuit");
            Assert.That(pool != null && pool.Lights.Count > 0, Is.True, "aucune lampe dans la scène : la mesure ne prouverait rien");
            sun!.Bind(new GameClock(startHour: 0f));
            Lights = pool!.Lights;
            yield return null;
        }

        public void LookAt(MapPosition center) => _game.LookAt(center);
    }
}
