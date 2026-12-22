using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using NUnit.Framework;
using RpgEmpire.Domain.Relief;
using RpgEmpire.Editor.Sprites;
using RpgEmpire.Runtime.Animation;

namespace RpgEmpire.Tests.EditMode.Sprites
{
    public sealed class SpriteCatalogTests
    {
        private static readonly string Json = File.ReadAllText(
            Path.Combine(SourceFolder(), "../../../Data/animations.json"));

        private static string SourceFolder([CallerFilePath] string path = "") => Path.GetDirectoryName(path)!;

        private static ClipEntry Clip(string character, string clip) =>
            SpriteCatalog.Parse(Json).Characters.Single(c => c.Id == character).Clips.Single(c => c.Id == clip);

        [Test]
        public void PersonnagesEtObjetsDuMonde()
        {
            var catalog = SpriteCatalog.Parse(Json);

            Assert.That(catalog.Characters.Select(c => c.Id), Is.EqualTo(new[]
            {
                "player", "goblin", "ogre", "orc", "lucas", "rabbit", "rabbit-horned",
                "duc-michel", "jean-benoit", "damien", "morgane", "fostine", "pierre",
                "marie", "jean", "luc", "paul", "claude", "gaspard",
                "arrow", "healing-herb", "exclamation", "key-f",
                "health-bar", "health-bar-fill",
            }));
        }

        [Test]
        public void CourseReprendLesAppuisDeLaMarcheEtDeuxFoulees()
        {
            var walk = Clip("player", "walk").Frames["left"];
            var run = Clip("player", "run");

            foreach (var i in new[] { 0, 1, 3, 4 })
            {
                Assert.That(run.Frames["left"][i], Is.EqualTo(walk[i]));
            }

            foreach (var i in new[] { 2, 5 })
            {
                Assert.That(walk, Has.No.Member(run.Frames["left"][i]));
            }

            Assert.That(run.Durations.Sum(), Is.EqualTo(0.5f).Within(1e-5));
        }

        [Test]
        public void OutilsSeulementPendantLesAttaques()
        {
            Assert.That(Clip("player", "walk").Layers, Is.EqualTo(new[] { "body", "outfit", "hair" }));
            Assert.That(Clip("player", "POL_SLASH1").Layers, Is.EqualTo(new[] { "body", "outfit", "hair", "tool1" }));
            Assert.That(Clip("player", "BOW_SHOOT1").Layers,
                Is.EqualTo(new[] { "body", "outfit", "hair", "tool1", "tool2" }));
        }

        [TestCase("down")]
        [TestCase("up")]
        [TestCase("left")]
        [TestCase("right")]
        public void CourseDeLucasSansImageDoublee(string direction) =>
            Assert.That(Clip("lucas", "run").Frames[direction], Is.Unique.And.Length.EqualTo(6));

        [TestCase("goblin")]
        [TestCase("ogre")]
        [TestCase("orc")]
        public void OrcsBlessesEtMortsDansLesQuatreDirections(string orc)
        {
            foreach (var id in new[] { "hurt", "death" })
            {
                Assert.That(Clip(orc, id).Loop, Is.False);
                Assert.That(Clip(orc, id).Frames.Count, Is.EqualTo(4));
            }
        }

        [Test]
        public void HerbeCueillieNeGardeQueLaMotte()
        {
            Assert.That(Clip("healing-herb", "idle").Layers, Is.EqualTo(new[] { "ground", "body" }));
            Assert.That(Clip("healing-herb", "picked").Layers, Is.EqualTo(new[] { "ground" }));
        }

        [Test]
        public void PersonnagesDansLaPlageDeProfondeurReservee()
        {
            var catalog = SpriteCatalog.Parse(Json);
            foreach (var character in catalog.Characters.Where(c => c.Lit))
            {
                float unit = character.Scale / catalog.PixelsPerUnit;
                float above = (character.Cell[1] - character.Pivot[1]) * unit;

                Assert.That(above, Is.LessThan(DepthOrder.MaxAboveFeet), character.Id);
                Assert.That(character.Pivot[1] * unit, Is.LessThan(DepthOrder.MaxBelowFeet), character.Id);
            }
        }

        [Test]
        public void MotteEntreLesCalquesDuBasEtLesOmbresSousTousLesPieds()
        {
            const int lowerLayers = 12;
            const float roundShadowLevel = 1f; // RPG_SHADOW_LEVEL de RpgGroundShadow.shader
            var catalog = SpriteCatalog.Parse(Json);

            Assert.That(catalog.Characters.Where(c => c.HasGroundLayer).Select(c => c.Id),
                Is.EqualTo(new[] { WorldSpriteIds.HealingHerb }));
            Assert.That(SpriteQuadLayout.GroundLevel,
                Is.GreaterThan(DepthOrder.Lift(lowerLayers)).And.LessThan(roundShadowLevel));
            foreach (var character in catalog.Characters.Where(c => c.Lit))
            {
                float fold = character.Pivot[1] * character.Scale / catalog.PixelsPerUnit;
                Assert.That(
                    DepthOrder.CharacterLevel - fold, Is.GreaterThan(SpriteQuadLayout.GroundLevel), character.Id);
            }
        }

        /// <summary>npcs.json place les pieds au coin du dessin Java + (64, 8) px.</summary>
        [Test]
        public void PiedsDesPnjAccordesAvecLeursPositions()
        {
            var npcs = SpriteCatalog.Parse(Json).Characters.Where(c => c.Kind == "npc").ToArray();

            Assert.That(npcs, Has.Length.EqualTo(12));
            foreach (var npc in npcs)
            {
                Assert.That(npc.FeetOffset, Is.EqualTo(new[] { 64f / 48f, 8f / 48f }).Within(1e-5), npc.Id);
            }
        }

        [TestCase("player", DepthOrder.PlayerBias)]
        [TestCase("duc-michel", DepthOrder.NpcBias)]
        [TestCase("goblin", DepthOrder.MonsterBias)]
        [TestCase("healing-herb", DepthOrder.MonsterBias)]
        [TestCase("arrow", DepthOrder.MonsterBias)]
        public void DepartageAMemeLigneDePieds(string id, float bias) =>
            Assert.That(SpriteCatalog.Parse(Json).Characters.Single(c => c.Id == id).SortBias, Is.EqualTo(bias));

        /// <summary>À plat, toute l'image a le même niveau de profondeur : la hauteur où elle est posée.</summary>
        [TestCase(WorldSpriteIds.HealthBar)]
        [TestCase(WorldSpriteIds.HealthBarFill)]
        public void BarreDeVieAPlatEtNonEclairee(string id)
        {
            var catalog = SpriteCatalog.Parse(Json);
            var entry = catalog.Characters.Single(c => c.Id == id);
            var layout = new SpriteQuadLayout(entry.Cell[0], entry.Cell[1], entry.Pivot[0], entry.Pivot[1],
                entry.Scale / catalog.PixelsPerUnit, entry.HasFlatLayer);
            var heights = Enumerable.Range(0, SpriteQuadLayout.VerticesPerLayer).Select(vertex =>
            {
                layout.GetPosition(0, vertex, out _, out float y, out _);
                return y;
            });

            Assert.That(entry.Lit, Is.False);
            Assert.That(heights, Is.All.Zero);
        }

        [TestCase("\"version\": 2", "\"version\": 1")]
        [TestCase("\"kind\": \"npc\"", "\"kind\": \"inconnu\"")]
        [TestCase("\"layers\": [\"flat\"]", "\"layers\": [\"body\"]")]
        [TestCase("\"layers\": [\"body\", \"outfit\", \"hair\"]", "\"layers\": [\"outfit\", \"body\", \"hair\"]")]
        [TestCase("\"frames\": {\"down\": [0]}", "\"frames\": {\"down\": [99]}")]
        [TestCase("\"durations\": [1.0]", "\"durations\": [1.0, 1.0]")]
        public void CatalogueIncoherentRefuse(string text, string replacement)
        {
            Assert.That(Json, Does.Contain(text));
            Assert.Throws<InvalidDataException>(() => SpriteCatalog.Parse(Json.Replace(text, replacement)));
        }
    }
}
