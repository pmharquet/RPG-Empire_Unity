using NUnit.Framework;
using RpgEmpire.Runtime.Animation;
using RpgEmpire.Runtime.Player;
using UnityEngine;

namespace RpgEmpire.Tests.PlayMode.Player
{
    public sealed class CharacterVisualTests
    {
        private Material _shared = null!;
        private Material _shadow = null!;
        private CharacterSpriteAsset _asset = null!;
        private CharacterSpriteRenderer _sprite = null!;
        private CharacterVisual _visual = null!;

        [SetUp]
        public void SetUp()
        {
            _shared = new Material(Shader.Find("RpgEmpire/Character"));
            _shadow = new Material(Shader.Find("RpgEmpire/GroundShadow"));
            _asset = TestSprites.Create(_shared, false);
            _sprite = new GameObject("Player").AddComponent<CharacterSpriteRenderer>();
            _sprite.Initialize(_asset);
            _visual = new CharacterVisual(_sprite, _shadow);
        }

        [TearDown]
        public void TearDown()
        {
            _visual.Dispose();
            Object.Destroy(_sprite.gameObject);
            Object.Destroy(_asset);
            Object.Destroy(_shared);
            Object.Destroy(_shadow);
        }

        [Test]
        [Timeout(10000)]
        public void Flash_IsTemporary_AndLeavesTheSharedMaterialAlone()
        {
            Assert.That(_shared.HasProperty("_HitFlash"), Is.True, "propriété du shader");
            Renderer renderer = _sprite.GetComponent<Renderer>();
            var block = new MaterialPropertyBlock();

            _visual.SetFlash(true);
            renderer.GetPropertyBlock(block);
            Assert.That(block.GetFloat("_HitFlash"), Is.EqualTo(1f));
            Assert.That(renderer.sharedMaterial, Is.SameAs(_shared));
            Assert.That(_shared.GetFloat("_HitFlash"), Is.Zero);

            _visual.SetFlash(false);
            Assert.That(renderer.HasPropertyBlock(), Is.False);
        }

        [Test]
        [Timeout(10000)]
        public void Shadow_HasItsOriginAtTheFeet_AndLiesOnTheGround()
        {
            _sprite.transform.position = new Vector3(3f, 2f, 5f);
            Transform shadow = _sprite.transform.GetChild(0);
            Bounds bounds = shadow.GetComponent<MeshFilter>().sharedMesh.bounds;

            Assert.That(shadow.position, Is.EqualTo(_sprite.transform.position));
            Assert.That(bounds.size.x * 48f, Is.EqualTo(30f).Within(1e-3f));
            Assert.That(bounds.size.z * 48f, Is.EqualTo(16f).Within(1e-3f));
            Assert.That(bounds.size.y, Is.Zero);
        }
    }
}
