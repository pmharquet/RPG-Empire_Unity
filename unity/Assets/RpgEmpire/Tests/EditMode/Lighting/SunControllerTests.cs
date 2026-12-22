using System;
using NUnit.Framework;
using RpgEmpire.Domain.Lighting;
using RpgEmpire.Runtime.Lighting;
using RpgEmpire.Runtime.World;
using UnityEngine;

namespace RpgEmpire.Tests.EditMode.Lighting
{
    /// <summary>Le composant réel : demande l'éditeur Unity.</summary>
    public sealed class SunControllerTests
    {
        private GameObject _object;
        private Light _light;
        private SunController _controller;
        private Color _ambientBefore;

        [SetUp]
        public void CreerLeSoleil()
        {
            _ambientBefore = RenderSettings.ambientLight;
            _object = new GameObject("Sun", typeof(Light));
            _light = _object.GetComponent<Light>();
            _controller = _object.AddComponent<SunController>();
        }

        [TearDown]
        public void DetruireLeSoleil()
        {
            UnityEngine.Object.DestroyImmediate(_object);
            RenderSettings.ambientLight = _ambientBefore;
        }

        [Test]
        public void SansHorlogeDonneLeJourDeReference()
        {
            _controller.Apply();
            Assert.That(_light.intensity, Is.EqualTo(WorldLighting.SunIntensity).Within(1e-4f));
        }

        [Test]
        public void NAvanceJamaisLHorloge()
        {
            var clock = new GameClock(startHour: 19f);
            _controller.Bind(clock);
            var time = clock.TimeOfDay;
            var intensity = _light.intensity;
            var ambient = RenderSettings.ambientLight;
            for (var i = 0; i < 100; i++)
            {
                _controller.Apply();
            }

            Assert.That(clock.TimeOfDay, Is.EqualTo(time));
            Assert.That(_light.intensity, Is.EqualTo(intensity));
            Assert.That(RenderSettings.ambientLight, Is.EqualTo(ambient));
        }

        [Test]
        public void SuitUneHeureRestauree()
        {
            var clock = new GameClock(startHour: 12f);
            _controller.Bind(clock);
            clock.Restore(0f);
            _controller.Apply();
            Assert.That(_controller.NightFactor, Is.EqualTo(1f));
            Assert.That(_light.intensity, Is.LessThan(WorldLighting.SunIntensity / 2f));
        }

        [Test]
        public void AppliqueLeJourPermanent()
        {
            var clock = new GameClock(startHour: 0f);
            _controller.Bind(clock);
            clock.PermanentDay = true;
            _controller.Apply();
            Assert.That(_controller.NightFactor, Is.EqualTo(0f));
            Assert.That(_light.intensity, Is.EqualTo(WorldLighting.SunIntensity).Within(1e-4f));
        }

        [Test]
        public void RefuseUneHorlogeNulle() => Assert.Throws<ArgumentNullException>(() => _controller.Bind(null));
    }
}
