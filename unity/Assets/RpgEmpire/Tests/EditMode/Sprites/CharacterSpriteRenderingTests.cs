using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using RpgEmpire.Domain.Common;
using RpgEmpire.Editor.Sprites;
using RpgEmpire.Runtime.Animation;
using RpgEmpire.Runtime.Player;
using RpgEmpire.Runtime.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace RpgEmpire.Tests.EditMode.Sprites
{
    /// <summary>
    /// Rend chaque image de chaque personnage importé, donc exige un GPU, et la compare à l'atlas pixel à pixel.
    /// L'atlas et le catalogue sont comparés au jeu Java par « unity/tools/sprites/animations.py verifier ».
    /// </summary>
    public sealed class CharacterSpriteRenderingTests
    {
        private const int ImageSize = 160;
        private const int FeetX = 80;
        private const int FeetY = 40;
        private const int ColorTolerance = 1;
        private const float PixelsBehind = 12f;

        private static readonly MapPosition Feet = new MapPosition(173f, 53f);
        private static readonly Color32 Background = new Color32(255, 0, 255, 255);

        private RenderTexture _image = null!;
        private Texture2D _copy = null!;
        private Camera _camera = null!;
        private Light _sun = null!;
        private CharacterSpriteRenderer _sprite = null!;
        private CharacterSpriteRenderer? _other;

        private static IEnumerable<string> Ids => LoadCatalog().Characters.Select(character => character.Id);

        [SetUp]
        public void SetUp()
        {
            Assert.That(ShaderUtil.allowAsyncCompilation, Is.False, "ShaderCompilationSetUp");
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            _sun = new GameObject("Sun").AddComponent<Light>();
            WorldLighting.Apply(_sun);

            _image = new RenderTexture(
                ImageSize, ImageSize, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            _copy = new Texture2D(ImageSize, ImageSize, TextureFormat.RGBA32, false);
            _camera = new GameObject("Camera").AddComponent<Camera>();
            _camera.clearFlags = CameraClearFlags.SolidColor;
            _camera.backgroundColor = Background;
            _camera.targetTexture = _image;
            WorldProjection.Configure(_camera, ImageSize, ImageSize);
            const float half = ImageSize / 2f;
            _camera.transform.position = WorldProjection.CameraPosition(new MapPosition(
                Feet.X + ((half - FeetX) / MapPosition.PixelsPerTile),
                Feet.Row + ((half - FeetY) / MapPosition.PixelsPerTile)));

            _sprite = new GameObject("Sprite").AddComponent<CharacterSpriteRenderer>();
            _sprite.transform.position = WorldProjection.ToWorld(Feet);
        }

        [TearDown]
        public void TearDown()
        {
            _camera.targetTexture = null;
            UnityEngine.Object.DestroyImmediate(_sprite.GetComponent<MeshFilter>().sharedMesh);
            if (_other != null)
            {
                UnityEngine.Object.DestroyImmediate(_other.GetComponent<MeshFilter>().sharedMesh);
            }

            UnityEngine.Object.DestroyImmediate(_image);
            UnityEngine.Object.DestroyImmediate(_copy);
        }

        [TestCaseSource(nameof(Ids))]
        public void ChaqueImageRendueEgaleLArt(string id)
        {
            CharacterEntry entry = LoadCatalog().Characters.Single(character => character.Id == id);
            CharacterSpriteLibrary library = CharacterSpriteImporter.LoadLibrary();
            var atlas = new Texture2D(2, 2);
            atlas.LoadImage(File.ReadAllBytes($"{CharacterSpriteImporter.TextureFolder}/{id}.png"));
            Color32[] art = atlas.GetPixels32();
            UnityEngine.Object.DestroyImmediate(atlas);

            _sprite.Initialize(library.Get(id));
            LightShadows shadows = _sun.shadows;
            foreach (ClipEntry clip in entry.Clips)
            {
                // Un calque debout projette son ombre sur celui posé à plat dessous, comme sur le sol.
                bool shadesItself = entry.HasFlatLayer && clip.Layers.Count > 1;
                foreach (KeyValuePair<string, int[]> pair in clip.Frames)
                {
                    var direction = (SpriteDirection)Enum.Parse(typeof(SpriteDirection), pair.Key, true);
                    _sprite.Play(clip.Id, direction, restart: true);
                    for (int i = 0; i < pair.Value.Length; i++)
                    {
                        string name = $"{id}/{clip.Id}/{pair.Key}/{i}";
                        Assert.That(_sprite.Animator.FrameIndex, Is.EqualTo(i), name);
                        Assert.That(CountDifferences(entry, clip, pair.Value[i], art, shadesItself), Is.Zero, name);
                        if (shadesItself)
                        {
                            _sun.shadows = LightShadows.None;
                            Assert.That(
                                CountDifferences(entry, clip, pair.Value[i], art), Is.Zero, $"{name}, sans ombre");
                            _sun.shadows = shadows;
                        }

                        _sprite.Tick(clip.Durations[i]);
                    }
                }
            }
        }

        /// <summary>La motte fait partie du sol : seule la plante cache un personnage placé derrière.</summary>
        [Test]
        public void PersonnageDerriereUneHerbe_DevantLaMotte_DerriereLaPlante()
        {
            _sun.shadows = LightShadows.None; // seul l'ordre est comparé
            _sprite.Initialize(CharacterSpriteImporter.LoadLibrary().Get(WorldSpriteIds.HealingHerb));
            Color32[] grown = Render();
            _sprite.Play(ClipIds.Picked, SpriteDirection.Down);
            Color32[] soil = Render();

            AddOther("goblin", PixelsBehind);
            _sprite.gameObject.SetActive(false);
            Color32[] alone = Render();
            _sprite.gameObject.SetActive(true);
            Color32[] onSoil = Render();
            _sprite.Play(ClipIds.Idle, SpriteDirection.Down);
            Color32[] behindPlant = Render();

            int[] body = Indices(i => !Same(alone[i], Background));
            int[] plant = Indices(i => !Same(grown[i], soil[i]));
            Assert.That(body.Count(i => !Same(soil[i], Background)), Is.Positive, "le personnage touche la motte");
            Assert.That(body.Intersect(plant), Is.Not.Empty, "le personnage touche la plante");
            Assert.That(body.Count(i => !Same(onSoil[i], alone[i])), Is.Zero, "pixels cachés par la motte");
            Assert.That(plant.Count(i => !Same(behindPlant[i], grown[i])), Is.Zero, "pixels de plante cachés");
        }

        /// <summary>
        /// Avec les vrais sprites et leurs matériaux. À 1 px près, le plus bas à l'écran passe devant ; sur la même
        /// ligne, le joueur passe devant les PNJ, eux-mêmes devant les monstres.
        /// </summary>
        [TestCase("player", "duc-michel", 1)]
        [TestCase("player", "goblin", 1)]
        [TestCase("duc-michel", "player", 1)]
        [TestCase("duc-michel", "goblin", 1)]
        [TestCase("goblin", "player", 1)]
        [TestCase("goblin", "duc-michel", 1)]
        [TestCase("player", "duc-michel", 0)]
        [TestCase("player", "goblin", 0)]
        [TestCase("duc-michel", "goblin", 0)]
        public void PersonnagesProches_LePremierCacheLeSecond(string front, string back, int pixelsApart)
        {
            _sun.shadows = LightShadows.None; // seul l'ordre est comparé
            _sprite.Initialize(CharacterSpriteImporter.LoadLibrary().Get(front));
            Color32[] frontAlone = Render();
            Renderer other = AddOther(back, pixelsApart).GetComponent<Renderer>();
            _sprite.gameObject.SetActive(false);
            Color32[] backAlone = Render();
            _sprite.gameObject.SetActive(true);

            Color32[] expected = frontAlone
                .Select((color, i) => Same(color, Background) ? backAlone[i] : color)
                .ToArray();
            int[] disputed = Indices(i => !Same(expected[i], backAlone[i]) && !Same(backAlone[i], Background));
            Assert.That(disputed.Length, Is.GreaterThan(100), "les deux personnages se recouvrent");
            foreach (int drawOrder in new[] { -1, 1 })
            {
                other.sortingOrder = drawOrder;
                Color32[] both = Render();
                Assert.That(
                    both.Where((color, i) => !Same(color, expected[i])).Count(),
                    Is.Zero,
                    $"pixels faux, {back} dessiné {(drawOrder < 0 ? "avant" : "après")} {front}");
            }
        }

        /// <summary>L'ombre ovale d'un personnage placé derrière l'herbe se voit aussi sur la motte.</summary>
        [Test]
        public void OmbreOvaleDerriereUneHerbe_AssombritLaMotte()
        {
            const int blendTolerance = 2; // le mélange arrondit une fois de plus
            _sprite.Initialize(CharacterSpriteImporter.LoadLibrary().Get(WorldSpriteIds.HealingHerb));
            _sprite.Play(ClipIds.Picked, SpriteDirection.Down);
            Color32[] soil = Render();

            var material = new Material(Shader.Find("RpgEmpire/GroundShadow"));
            var feet = new GameObject("Feet");
            feet.transform.position = WorldProjection.ToWorld(
                new MapPosition(Feet.X, Feet.Row + (PixelsBehind / MapPosition.PixelsPerTile)));
            _ = new GroundShadow(material, feet.transform);
            Mesh mesh = feet.GetComponentInChildren<MeshFilter>().sharedMesh;
            try
            {
                Color32 Shaded(Color32 color) => (((Color)color).linear * (1f - material.color.a)).gamma;

                _sprite.gameObject.SetActive(false);
                Color32[] alone = Render();
                _sprite.gameObject.SetActive(true);
                Color32[] onSoil = Render();

                int[] shaded = Indices(i =>
                    Same(alone[i], Shaded(Background), blendTolerance) && !Same(soil[i], Background));
                Assert.That(shaded, Is.Not.Empty, "l'ombre touche la motte");
                Assert.That(
                    shaded.Count(i => !Same(onSoil[i], Shaded(soil[i]), blendTolerance)),
                    Is.Zero,
                    "pixels d'ombre cachés par la motte");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(feet);
                UnityEngine.Object.DestroyImmediate(mesh);
                UnityEngine.Object.DestroyImmediate(material);
            }
        }

        private CharacterSpriteRenderer AddOther(string id, float pixelsBehind)
        {
            _other = new GameObject(id).AddComponent<CharacterSpriteRenderer>();
            _other.transform.position = WorldProjection.ToWorld(
                new MapPosition(Feet.X, Feet.Row + (pixelsBehind / MapPosition.PixelsPerTile)));
            _other.Initialize(CharacterSpriteImporter.LoadLibrary().Get(id));
            return _other;
        }

        private static int[] Indices(Func<int, bool> predicate) =>
            Enumerable.Range(0, ImageSize * ImageSize).Where(predicate).ToArray();

        private static bool Same(Color32 a, Color32 b, int tolerance = ColorTolerance) =>
            Mathf.Abs(a.r - b.r) <= tolerance
            && Mathf.Abs(a.g - b.g) <= tolerance
            && Mathf.Abs(a.b - b.b) <= tolerance;

        private static bool Darker(Color32 a, Color32 b) =>
            a.r <= b.r + ColorTolerance && a.g <= b.g + ColorTolerance && a.b <= b.b + ColorTolerance;

        private static SpriteCatalog LoadCatalog() =>
            SpriteCatalog.Parse(File.ReadAllText(CharacterSpriteImporter.CatalogPath));

        private Color32[] Render()
        {
            _camera.Render();
            RenderTexture previous = RenderTexture.active;
            RenderTexture.active = _image;
            _copy.ReadPixels(new Rect(0, 0, ImageSize, ImageSize), 0, 0);
            RenderTexture.active = previous;
            return _copy.GetPixels32();
        }

        /// <param name="shaded">Le calque du dessous peut être assombri, jamais éclairci.</param>
        private int CountDifferences(
            CharacterEntry entry, ClipEntry clip, int frame, Color32[] art, bool shaded = false)
        {
            Color32[] rendered = Render();
            int different = 0;
            for (int y = 0; y < ImageSize; y++)
            {
                for (int x = 0; x < ImageSize; x++)
                {
                    Color32 expected = Expected(entry, clip, frame, art, x, y, out int layer);
                    Color32 actual = rendered[(y * ImageSize) + x];
                    if (!Same(expected, actual) && !(shaded && layer == 0 && Darker(actual, expected)))
                    {
                        different++;
                    }
                }
            }

            return different;
        }

        /// <summary>Couleur du calque opaque le plus en avant, lue dans l'atlas sans passer par les UV du jeu.</summary>
        /// <param name="layer">Rang de ce calque, −1 pour le fond.</param>
        private static Color32 Expected(
            CharacterEntry entry, ClipEntry clip, int frame, Color32[] art, int x, int y, out int layer)
        {
            layer = -1;
            int column = Mathf.FloorToInt(((x + 0.5f - FeetX) / entry.Scale) + entry.Pivot[0]);
            int row = Mathf.FloorToInt(((y + 0.5f - FeetY) / entry.Scale) + entry.Pivot[1]);
            if (column < 0 || row < 0 || column >= entry.Cell[0] || row >= entry.Cell[1])
            {
                return Background;
            }

            for (int i = clip.Layers.Count - 1; i >= 0; i--)
            {
                int cellRow = entry.Atlas.Layers[clip.Layers[i]] + (frame / entry.Atlas.Columns);
                int atlasX = (frame % entry.Atlas.Columns * entry.Cell[0]) + column;
                int atlasY = entry.Atlas.Height - ((cellRow + 1) * entry.Cell[1]) + row;
                Color32 color = art[(atlasY * entry.Atlas.Width) + atlasX];
                if (color.a > 127)
                {
                    layer = i;
                    return color;
                }
            }

            return Background;
        }
    }
}
