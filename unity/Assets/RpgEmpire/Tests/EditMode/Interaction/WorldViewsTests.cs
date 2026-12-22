#nullable enable

using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using RpgEmpire.Domain.Common;
using RpgEmpire.Domain.Dialogue;
using RpgEmpire.Domain.Relief;
using RpgEmpire.Editor.Sprites;
using RpgEmpire.Runtime.Animation;
using RpgEmpire.Runtime.Interaction;
using RpgEmpire.Runtime.Npc;
using RpgEmpire.Runtime.World;
using UnityEngine;

namespace RpgEmpire.Tests.EditMode.Interaction
{
    /// <summary>PNJ, herbes et repères dans la scène : place à l'image, origine au sol, profondeur laissée au shader.</summary>
    public sealed class WorldViewsTests
    {
        private const float GroundHeight = 1.5f;
        private const float PixelTolerance = 0.02f;

        private List<NpcDefinition> _npcs = null!;
        private TestSprites _sprites = null!;
        private GameObject _view = null!;

        [SetUp]
        public void SetUp()
        {
            _npcs = InteractionData.LoadNpcs();
            _sprites = new TestSprites();
            _view = new GameObject("View");
        }

        [TearDown]
        public void TearDown()
        {
            TestSprites.DestroyViews(_view);
            _sprites.Dispose();
        }

        /// <summary>Coin bas gauche de l'image dans le jeu Java, en pixels de carte (PNJ-01).</summary>
        [TestCase("duc-michel", 8520, 3240)]
        [TestCase("jean-benoit", 1265, 1831)]
        [TestCase("damien", 750, 2550)]
        [TestCase("morgane", 1200, 3145)]
        [TestCase("fostine", 900, 580)]
        [TestCase("pierre", 5300, 4600)]
        [TestCase("marie", 5700, 4250)]
        [TestCase("jean", 8250, 2800)]
        [TestCase("luc", 8400, 2350)]
        [TestCase("paul", 7950, 2600)]
        [TestCase("claude", 5350, 2400)]
        [TestCase("gaspard", 6350, 3000)]
        public void Pnj_ImageALaPlaceDuJeuJava(string id, int cornerX, int cornerY)
        {
            NpcView view = CreateNpc(id, out CharacterSpriteAsset sprite);

            MapPosition shown = WorldProjection.ToMap(view.transform.position);
            float x = (shown.X - sprite.FeetOffset.x) * MapPosition.PixelsPerTile;
            float y = (shown.Row - sprite.FeetOffset.y) * MapPosition.PixelsPerTile;
            Assert.That(x, Is.EqualTo(cornerX).Within(PixelTolerance), "x");
            Assert.That(y, Is.EqualTo(cornerY).Within(PixelTolerance), "y");
        }

        [Test]
        public void Pnj_OrigineAuSol_ProfondeurLaisseeAuShader()
        {
            NpcView view = CreateNpc("jean", out CharacterSpriteAsset sprite);
            AssertOnGround(view.transform, sprite);
        }

        [Test]
        public void Herbe_OrigineAuSol_ProfondeurLaisseeAuShader()
        {
            var spot = new HerbSpot("herbe-test", new MapPosition(84.5f, 103.5f));
            CharacterSpriteAsset sprite = _sprites.Create(WorldSpriteIds.HealingHerb);
            HerbView view = _view.AddComponent<HerbView>();
            view.Initialize(new HerbPatches(new[] { spot }), spot, sprite, GroundHeight);

            AssertOnGround(view.transform, sprite);
            Assert.That(WorldProjection.ToMap(view.transform.position), Is.EqualTo(spot.Position));
        }

        [TestCase(WorldSpriteIds.KeyF)]
        [TestCase(WorldSpriteIds.Exclamation)]
        public void Repere_CacheAuDepart_PuisDevantLesCalquesDuHaut(string id)
        {
            CharacterSpriteAsset sprite = _sprites.Create(id);
            OverheadSprite marker = _view.AddComponent<OverheadSprite>();
            marker.Initialize(sprite);
            var renderer = marker.GetComponent<MeshRenderer>();
            Assert.That(renderer.enabled, Is.False);

            var position = new MapPosition(52f, 47.5f);
            marker.ShowAt(position);
            Assert.That(renderer.enabled, Is.True);
            Assert.That(WorldProjection.ToMap(marker.transform.position), Is.EqualTo(position));
            Assert.That(marker.transform.position.y, Is.GreaterThan(DepthOrder.AboveCharactersLevel + 1f));
            AssertNoDepthOverride(renderer, sprite);

            marker.Hide();
            Assert.That(renderer.enabled, Is.False);
        }

        /// <summary>
        /// Le shader des personnages ramène tout au niveau des pieds : un repère qui l'utiliserait passerait sous les
        /// toits, quelle que soit sa hauteur.
        /// </summary>
        [Test]
        public void Shader_PersonnagePourPnjEtHerbes_PasPourLesReperes()
        {
            CharacterSpriteLibrary library = CharacterSpriteImporter.LoadLibrary();

            foreach (string id in _npcs.Select(npc => npc.Id).Append(WorldSpriteIds.HealingHerb))
            {
                Assert.That(library.Get(id).Material.shader.name, Is.EqualTo(TestSprites.CharacterShader), id);
            }

            foreach (string id in new[] { WorldSpriteIds.KeyF, WorldSpriteIds.Exclamation })
            {
                Assert.That(library.Get(id).Material.shader.name, Is.Not.EqualTo(TestSprites.CharacterShader), id);
            }
        }

        private static void AssertOnGround(Transform view, CharacterSpriteAsset sprite)
        {
            Assert.That(view.position.y, Is.EqualTo(GroundHeight));
            Assert.That(view.rotation, Is.EqualTo(Quaternion.identity));
            Assert.That(view.lossyScale, Is.EqualTo(Vector3.one));
            AssertNoDepthOverride(view.GetComponent<MeshRenderer>(), sprite);
        }

        private static void AssertNoDepthOverride(Renderer renderer, CharacterSpriteAsset sprite)
        {
            Assert.That(renderer.sharedMaterial, Is.SameAs(sprite.Material));
            Assert.That(renderer.HasPropertyBlock(), Is.False);
            Assert.That(renderer.sortingOrder, Is.Zero);
        }

        private NpcView CreateNpc(string id, out CharacterSpriteAsset sprite)
        {
            sprite = _sprites.Create(id);
            NpcView view = _view.AddComponent<NpcView>();
            view.Initialize(_npcs.Single(npc => npc.Id == id), sprite, TestSprites.LoadShadow(), GroundHeight);
            return view;
        }
    }
}
