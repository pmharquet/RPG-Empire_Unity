using NUnit.Framework;
using RpgEmpire.Domain.Common;
using RpgEmpire.Runtime.World;
using UnityEngine;

namespace RpgEmpire.Tests.EditMode.World
{
    public sealed class WorldProjectionTests
    {
        private const float PixelTolerance = 0.01f;

        private RenderTexture _image = null!;
        private Camera _camera = null!;

        [SetUp]
        public void SetUp()
        {
            _image = new RenderTexture(WorldCamera.ImageWidth, WorldCamera.ImageHeight, 24);
            _camera = new GameObject("Camera").AddComponent<Camera>();
            _camera.targetTexture = _image;
            WorldProjection.Configure(_camera, _image.width, _image.height);
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_camera.gameObject);
            Object.DestroyImmediate(_image);
        }

        [TestCase(1f, 0f, 0f, 48f, 0f)]
        [TestCase(0f, 1f, 0f, 0f, 48f)]
        [TestCase(0f, 0f, 1f, 0f, 48f)]
        [TestCase(0f, 1f, -1f, 0f, 0f)]
        public void OneUnit_Is48PixelsOnScreen(float x, float y, float z, float expectedX, float expectedY)
        {
            var focus = new MapPosition(173f, 53f);
            _camera.transform.position = WorldProjection.CameraPosition(focus);
            Vector3 origin = WorldProjection.ToWorld(focus);

            Vector3 delta = _camera.WorldToScreenPoint(origin + new Vector3(x, y, z)) - _camera.WorldToScreenPoint(origin);

            Assert.That(delta.x, Is.EqualTo(expectedX).Within(PixelTolerance));
            Assert.That(delta.y, Is.EqualTo(expectedY).Within(PixelTolerance));
        }

        [TestCase(0f)]
        [TestCase(12f)]
        [TestCase(1f / 256f)]
        public void Focus_IsAtImageCenter_WhateverHeight(float height)
        {
            var focus = new MapPosition(199f, 199f);
            _camera.transform.position = WorldProjection.CameraPosition(focus);

            Vector3 screen = _camera.WorldToScreenPoint(WorldProjection.ToWorld(focus, height));

            Assert.That(screen.x, Is.EqualTo(480f).Within(PixelTolerance));
            Assert.That(screen.y, Is.EqualTo(270f).Within(PixelTolerance));
        }

        [Test]
        public void HigherPoint_IsCloserToCamera()
        {
            var focus = new MapPosition(10f, 10f);
            _camera.transform.position = WorldProjection.CameraPosition(focus);

            float below = _camera.WorldToScreenPoint(WorldProjection.ToWorld(focus, 0f)).z;
            float above = _camera.WorldToScreenPoint(WorldProjection.ToWorld(focus, 1f / 256f)).z;

            Assert.That(above, Is.LessThan(below));
        }

        [Test]
        public void ToMap_InvertsToWorld()
        {
            MapPosition result = WorldProjection.ToMap(WorldProjection.ToWorld(new MapPosition(12.5f, 30f), 4f));

            Assert.That(result.X, Is.EqualTo(12.5f));
            Assert.That(result.Row, Is.EqualTo(30f).Within(1e-4f));
        }

        [Test]
        public void Sun_LightsFloorsAndWallsEqually()
        {
            float floor = Vector3.Dot(Vector3.up, -WorldLighting.SunDirection);
            float wall = Vector3.Dot(Vector3.back, -WorldLighting.SunDirection);

            Assert.That(floor, Is.EqualTo(wall).Within(1e-6f));
            Assert.That(WorldLighting.Ambient + (WorldLighting.SunIntensity * floor), Is.EqualTo(1f).Within(1e-5f));
        }

        [TestCase("Obstacle", PhysicsLayers.Obstacle)]
        [TestCase("Player", PhysicsLayers.Player)]
        [TestCase("Monster", PhysicsLayers.Monster)]
        [TestCase("Projectile", PhysicsLayers.Projectile)]
        public void PhysicsLayers_MatchProjectSettings(string layerName, int expected)
        {
            Assert.That(LayerMask.NameToLayer(layerName), Is.EqualTo(expected));
        }
    }
}
