using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using RpgEmpire.Domain.Common;
using RpgEmpire.Domain.World;
using RpgEmpire.Runtime.Monsters;
using RpgEmpire.Runtime.Player;
using RpgEmpire.Runtime.World;
using RpgEmpire.Tests.EditMode.Interaction;
using RpgEmpire.Tests.EditMode.Relief;
using RpgEmpire.Tests.EditMode.World;
using UnityEditor;
using UnityEngine;

namespace RpgEmpire.Tests.EditMode.MonstersRuntime
{
    /// <summary>MOB-22 : la barre de vie affichée a la taille, la place et l'image de celle de MobUI.java.</summary>
    public sealed class MonsterHealthBarTests
    {
        // Huit points par pixel de carte : les bords des images du jeu Java passent entre deux points.
        private const int PointsPerPixel = 8;

        // En pixels de carte, depuis la position du monstre dans le jeu Java : la barre et une marge tout autour.
        private static readonly RectInt Area = new RectInt(4, 76, 61, 25);

        private TestSprites _sprites = null!;
        private GameObject _view = null!;
        private Material _frame = null!;
        private Material _gauge = null!;

        [SetUp]
        public void SetUp()
        {
            _sprites = new TestSprites();
            _view = new GameObject("Monsters");
            _frame = LoadMaterial("monster-health-frame");
            _gauge = LoadMaterial("monster-health-gauge");
        }

        [TearDown]
        public void TearDown()
        {
            TestSprites.DestroyViews(_view);
            _sprites.Dispose();
        }

        [Test]
        public void Bar_HasTheSamePixelsAtTheSamePlaceAsInTheJavaGame(
            [Values("goblin", "ogre", "orc", "lucas", "rabbit", "rabbit-horned")] string typeId,
            [Values(1f, 0.5f, 0.1f, 0f)] float health)
        {
            var stage = new Stage(Maps.Open(60), Stage.At(typeId, 10f, 10f));
            var monsters = new CharacterMonsterSprites(
                _sprites.CreateLibrary(),
                new MonsterMaterials(TestSprites.LoadShadow(), _frame, _gauge),
                new FlatGround(),
                _view.transform);
            var views = new MonsterViews(stage.Simulation, monsters);
            int maxHealth = stage[0].Definition.MaxHealth;
            stage.Simulation.Damage(0, maxHealth - Mathf.RoundToInt(maxHealth * health));

            views.Render(1f / 60f, 1f, stage.Camera, stage.CameraSize);

            TileVector position = stage.Spawns[0].Position - monsters.FeetOffsetOf(typeId);
            int[] java = Paint(JavaBar(health));
            Assert.That(java.Any(color => color != 0), Is.EqualTo(health > 0f), "barre du jeu Java");
            Assert.That(Differences(Paint(ShownBar(position)), java), Is.Empty);
        }

        /// <summary>MobUI.java : le fond, puis la jauge étirée selon les PV ; rien pour un mort.</summary>
        private static IEnumerable<Picture> JavaBar(float health)
        {
            if (health > 0f)
            {
                yield return JavaPicture("enemy_health.png", 8.25f, 80f, 52.5f, 16.5f);
                yield return JavaPicture("enemy_health_bar.png", 24.125f, 85f, 31.5f * health, 6f);
            }
        }

        private static Picture JavaPicture(string file, float x, float y, float width, float height) => new Picture(
            PngImage.Read(TmxTestMap.FindInRepository("assets/UI/" + file)),
            new Rect(x, y, width, height),
            new Rect(0f, 0f, 1f, 1f),
            0.5f);

        /// <summary>Ce que la scène montre de la barre : vue d'en haut, la partie la plus haute passe devant.</summary>
        private IEnumerable<Picture> ShownBar(TileVector position) => _view
            .GetComponentsInChildren<MeshRenderer>()
            .Where(part => part.enabled && (part.sharedMaterial == _frame || part.sharedMaterial == _gauge))
            .OrderBy(part => part.transform.position.y)
            .Select(part => ShownPicture(part, position));

        private static Picture ShownPicture(MeshRenderer part, TileVector position)
        {
            Material material = part.sharedMaterial;
            Texture texture = material.mainTexture;
            PngImage image = PngImage.Read(TmxTestMap.FindInRepository("unity/" + AssetDatabase.GetAssetPath(texture)));
            Assert.That(
                (texture.width, texture.height, texture.filterMode),
                Is.EqualTo((image.Width, image.Height, FilterMode.Point)));
            Assert.That(material.color, Is.EqualTo(Color.white));

            Mesh mesh = part.GetComponent<MeshFilter>().sharedMesh;
            Vector2[] corners = mesh.vertices
                .Select(vertex => OnImage(part.transform.TransformPoint(vertex), position)).ToArray();
            Vector2[] uv = mesh.uv
                .Select(corner => Vector2.Scale(corner, material.mainTextureScale) + material.mainTextureOffset)
                .ToArray();
            int[] order = Enumerable.Range(0, corners.Length).OrderBy(i => corners[i].x + corners[i].y).ToArray();
            int first = order[0];
            int last = order[order.Length - 1];
            return new Picture(
                image,
                new Rect(corners[first], corners[last] - corners[first]),
                new Rect(uv[first], uv[last] - uv[first]),
                material.IsKeywordEnabled("_ALPHATEST_ON") ? material.GetFloat("_Cutoff") : 0f);
        }

        private static Vector2 OnImage(Vector3 world, TileVector position)
        {
            MapPosition shown = WorldProjection.ToMap(world);
            return new Vector2(shown.X - position.X, shown.Row - position.Y) * MapPosition.PixelsPerTile;
        }

        /// <summary>Couleur de chaque point de la zone, 0 là où rien n'est dessiné.</summary>
        private static int[] Paint(IEnumerable<Picture> pictures)
        {
            var colors = new int[Area.width * Area.height * PointsPerPixel * PointsPerPixel];
            foreach (Picture picture in pictures)
            {
                for (int i = 0; i < colors.Length; i++)
                {
                    int color = picture.ColorAt(PointAt(i));
                    colors[i] = color != 0 ? color : colors[i];
                }
            }

            return colors;
        }

        private static Vector2 PointAt(int index)
        {
            int columns = Area.width * PointsPerPixel;
            var point = new Vector2((index % columns) + 0.5f, (index / columns) + 0.5f);
            return Area.position + (point / PointsPerPixel);
        }

        private static string[] Differences(int[] shown, int[] java) => Enumerable.Range(0, java.Length)
            .Where(i => shown[i] != java[i])
            .Take(5)
            .Select(i => $"{PointAt(i):F2} : {shown[i]:X8} au lieu de {java[i]:X8}")
            .ToArray();

        private static Material LoadMaterial(string name)
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>($"Assets/RpgEmpire/Content/World/{name}.mat");
            Assert.That(material != null, Is.True, name);
            return material!;
        }

        private sealed class FlatGround : IGroundHeight
        {
            public float HeightAt(MapPosition ground) => 1.5f;
        }

        /// <summary>Image étirée sur un rectangle, au texel le plus proche.</summary>
        private sealed class Picture
        {
            private readonly PngImage _image;
            private readonly Rect _place;
            private readonly Rect _uv;
            private readonly float _cutoff;

            public Picture(PngImage image, Rect place, Rect uv, float cutoff)
            {
                _image = image;
                _place = place;
                _uv = uv;
                _cutoff = cutoff;
            }

            /// <returns>ARVB opaque, ou 0 hors de l'image et dans ses parties découpées.</returns>
            public int ColorAt(Vector2 point)
            {
                if (!_place.Contains(point))
                {
                    return 0;
                }

                Vector2 uv = _uv.position + (_uv.size * (point - _place.position) / _place.size);
                int column = Mathf.Clamp((int)(uv.x * _image.Width), 0, _image.Width - 1);
                int line = Mathf.Clamp((int)(uv.y * _image.Height), 0, _image.Height - 1);
                int texel = 4 * (((_image.Height - 1 - line) * _image.Width) + column);
                byte[] pixels = _image.Pixels;
                return pixels[texel + 3] < 255f * _cutoff
                    ? 0
                    : (255 << 24) | (pixels[texel] << 16) | (pixels[texel + 1] << 8) | pixels[texel + 2];
            }
        }
    }
}
