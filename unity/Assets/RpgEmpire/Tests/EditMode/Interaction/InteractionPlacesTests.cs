#nullable enable

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using NUnit.Framework;
using RpgEmpire.Domain.Common;
using RpgEmpire.Domain.Dialogue;
using RpgEmpire.Domain.Save;
using RpgEmpire.Editor.Sprites;
using RpgEmpire.Runtime.Animation;
using RpgEmpire.Runtime.Interaction;
using RpgEmpire.Tests.EditMode.Relief;

namespace RpgEmpire.Tests.EditMode.Interaction
{
    public sealed class InteractionPlacesTests
    {
        private static InteractionSelector Selector(HerbPatches herbs, params NpcDefinition[] npcs) =>
            new InteractionSelector(InteractionPlaces.CreateTargets(npcs, herbs));

        // Position Java du joueur : ses pieds sont 24 px plus bas.
        private static MapPosition JavaPlayer(float x, float y) => MapPosition.FromPixels(x, y - 24f);

        [TestCase(8300f, 2530f)]
        [TestCase(8348f, 2530f)]
        [TestCase(8300f, 2578f)]
        [TestCase(8348f, 2578f)]
        public void Diaporama_CouvreSonCarre(float x, float y)
        {
            InteractionSelector selector = Selector(new HerbPatches(new HerbSpot[0]));
            Assert.That(selector.Select(JavaPlayer(x, y))!.Kind, Is.EqualTo(InteractionKind.Slideshow));
        }

        [TestCase(8299f, 2554f)]
        [TestCase(8349f, 2554f)]
        [TestCase(8324f, 2529f)]
        [TestCase(8324f, 2579f)]
        public void Diaporama_SArreteAuBordDeSonCarre(float x, float y)
        {
            InteractionSelector selector = Selector(new HerbPatches(new HerbSpot[0]));
            Assert.That(selector.Select(JavaPlayer(8324f, 2554f)), Is.Not.Null);
            Assert.That(selector.Select(JavaPlayer(x, y)), Is.Null);
        }

        [Test]
        public void Diaporama_CedeATouteAutreCible()
        {
            var npc = new NpcDefinition { Id = "a", X = 8300f / 48f, Y = 2450f / 48f };
            InteractionSelector selector = Selector(new HerbPatches(new HerbSpot[0]), npc);
            Assert.That(selector.Select(JavaPlayer(8300f, 2530f))!.Id, Is.EqualTo("a"));
        }

        [TestCase(69f, true)]
        [TestCase(71f, false)]
        public void Tableau_PorteeDuJeuJava(float distance, bool expected)
        {
            InteractionSelector selector = Selector(new HerbPatches(new HerbSpot[0]));
            Assert.That(selector.Select(JavaPlayer(2496f, 2205f - distance)) != null, Is.EqualTo(expected));
        }

        [TestCase(499f, true)]
        [TestCase(501f, false)]
        public void PointDExclamation_VisibleAMoinsDe500Pixels(float distance, bool expected)
        {
            Assert.That(InteractionPlaces.IsQuestBoardMarkerVisible(JavaPlayer(2496f + distance, 2205f)),
                Is.EqualTo(expected));
        }

        /// <summary>
        /// PNJ-03 et CHOIX-64 : le jeu Java dessine l'invite en 24×24 au coin du PNJ + (52, 78). Le portage garde ce
        /// milieu, à + 64, et ce bas, avec une image de 26×26.
        /// </summary>
        [TestCase("duc-michel", 8520f, 3240f)]
        [TestCase("jean-benoit", 1265f, 1831f)]
        public void Invite_AuDessusDuPnj_En26Pixels(string id, float cornerX, float cornerY)
        {
            List<NpcDefinition> npcs = InteractionData.LoadNpcs();
            NpcDefinition npc = npcs.Single(candidate => candidate.Id == id);
            InteractionTarget target = Selector(new HerbPatches(new HerbSpot[0]), npcs.ToArray())
                .Select(new MapPosition(npc.X, npc.Y - 1f))!;
            Assert.That(target.Id, Is.EqualTo(id));

            // Comme InteractionDriver, puis OverheadSprite.
            MapPosition shown = new MapPosition(target.Position.X, target.Position.Row + target.PromptHeight).SnappedToPixel();
            CharacterEntry key = InteractionData.LoadSprite("key-f");
            var layout = new SpriteQuadLayout(key.Cell[0], key.Cell[1], key.Pivot[0], key.Pivot[1], key.Scale / 48f);

            // La case déborde de l'image du jeu Java de 2 px à gauche, à droite et en bas.
            float left = ((shown.X + layout.Left) * 48f) + 2f;
            float right = ((shown.X + layout.Right) * 48f) - 2f;
            float bottom = ((shown.Row - layout.Fold) * 48f) + 2f;
            float top = (shown.Row + layout.Top) * 48f;

            Assert.That((left + right) / 2f, Is.EqualTo(cornerX + 64f).Within(0.02f), "milieu");
            Assert.That(bottom, Is.EqualTo(cornerY + 78f).Within(0.02f), "bas");
            Assert.That(right - left, Is.EqualTo(26f).Within(0.02f), "largeur");
            Assert.That(top - bottom, Is.EqualTo(26f).Within(0.02f), "hauteur");
        }

        /// <summary>TAB-02 : exclamation.png, 12×32, son coin bas gauche en (2515, 2269) sur la carte.</summary>
        [Test]
        public void PointDExclamation_MemesPixelsAuMemeEndroitQueLeJeuJava()
        {
            string root = Path.GetFullPath(Path.Combine(SourceFolder(), "../../../../../.."));
            PngImage java = PngImage.Read(Path.Combine(root, "assets/exclamation.png"));
            Assert.That((java.Width, java.Height), Is.EqualTo((12, 32)));

            PngImage atlas = PngImage.Read(Path.Combine(root, "unity", CharacterSpriteImporter.TextureFolder, "exclamation.png"));
            CharacterEntry image = SpriteCatalog
                .Parse(File.ReadAllText(Path.Combine(root, "unity", CharacterSpriteImporter.CatalogPath)))
                .Characters.Single(entry => entry.Id == WorldSpriteIds.Exclamation);
            Assert.That(image.Scale, Is.EqualTo(1f));
            Assert.That(image.Cell, Is.EqualTo(new[] { atlas.Width, atlas.Height }));

            MapPosition bottom = InteractionPlaces.QuestBoardMarker;
            float left = (bottom.X * MapPosition.PixelsPerTile) - image.Pivot[0];
            float low = (bottom.Row * MapPosition.PixelsPerTile) - image.Pivot[1];
            Assert.That(PixelsOnMap(atlas, left, low), Is.EquivalentTo(PixelsOnMap(java, 2515f, 2269f)));
        }

        /// <summary>Pixels visibles et leur couleur, l'image posée par son coin bas gauche.</summary>
        private static List<(int X, int Y, int Color)> PixelsOnMap(PngImage image, float left, float bottom)
        {
            var pixels = new List<(int X, int Y, int Color)>();
            for (int i = 0; i < image.Width * image.Height; i++)
            {
                if (image.Pixels[(4 * i) + 3] > 0)
                {
                    pixels.Add((
                        (int)Math.Round(left) + (i % image.Width),
                        (int)Math.Round(bottom) + image.Height - 1 - (i / image.Width),
                        BitConverter.ToInt32(image.Pixels, 4 * i)));
                }
            }

            return pixels;
        }

        private static string SourceFolder([CallerFilePath] string path = "") => Path.GetDirectoryName(path)!;

        [Test]
        public void Herbe_CibleSeulementSiElleAPousse()
        {
            var herbs = new HerbPatches(new[] { new HerbSpot("herbe-1", new MapPosition(10f, 10f)) });
            List<InteractionTarget> targets = InteractionPlaces.CreateTargets(new NpcDefinition[0], herbs);
            InteractionTarget herb = targets.Single(t => t.Kind == InteractionKind.Herb);
            Assert.That(herb.IsAvailable, Is.True);
            herbs.Restore(new[] { new SaveHerb { HerbId = "herbe-1", RemainingSeconds = 5f } });
            Assert.That(herb.IsAvailable, Is.False);
        }
    }
}
