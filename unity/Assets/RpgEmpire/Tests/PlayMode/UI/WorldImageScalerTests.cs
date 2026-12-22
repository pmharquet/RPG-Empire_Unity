using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using NUnit.Framework;
using RpgEmpire.Domain.Common;
using RpgEmpire.Runtime.UI;
using RpgEmpire.Runtime.World;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.TestTools;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;
using Object = UnityEngine.Object;

namespace RpgEmpire.Tests.PlayMode.UI
{
    /// <summary>
    /// Rend de vraies images, donc exige un GPU. La réduction finale, faite à l'écran par UI Toolkit, est ici un
    /// Blit bilinéaire vers une texture de la taille affichée.
    /// </summary>
    public sealed class WorldImageScalerTests
    {
        private const int ColorTolerance = 2;

        /// <summary>
        /// Arrondis permis à la carte graphique, en lumière : 1/512 par axe sur le poids du filtrage, 0,004 à la lecture
        /// sRGB et 0,6 pas de 8 bits, soit 0,005, à l'écriture. Une RTX 5080 atteint 0,012 selon l'image ; un mélange
        /// sans sRGB, un filtre Point ou un mauvais facteur dépassent 0,2.
        /// </summary>
        private const float LightTolerance = 0.015f;

        private static readonly MapPosition Focus = new MapPosition(173f, 53f);

        /// <summary>Partie comparée, en pixels d'écran : tient dans la plus petite image testée.</summary>
        private static readonly RectInt Sample = new RectInt(600, 300, 640, 360);

        private readonly List<Object> _created = new List<Object>();
        private Texture2D _art = null!;
        private Camera _unityCamera = null!;
        private RenderTexture _image = null!;
        private WorldImageScaler _scaler = null!;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            GameObject cameraObject = Track(new GameObject("Camera"));
            _unityCamera = cameraObject.AddComponent<Camera>();
            _unityCamera.clearFlags = CameraClearFlags.SolidColor;
            _unityCamera.backgroundColor = Color.black;
            var worldCamera = cameraObject.AddComponent<WorldCamera>();
            worldCamera.Follow(Focus);
            _image = worldCamera.Image;

            // Un mur couvre l'image : chaque pixel d'art a une couleur au hasard, donc différente de ses voisins.
            _art = Track(new Texture2D(_image.width, _image.height, TextureFormat.RGBA32, false));
            _art.filterMode = FilterMode.Point;
            PaintArt(seed: 1);
            GameObject wall = Track(GameObject.CreatePrimitive(PrimitiveType.Quad));
            wall.transform.localScale = new Vector3(
                (float)_image.width / MapPosition.PixelsPerTile, (float)_image.height / MapPosition.PixelsPerTile, 1f);
            wall.transform.position = WorldProjection.ToWorld(Focus);
            Material material = Track(new Material(Shader.Find("Universal Render Pipeline/Unlit")));
            material.mainTexture = _art;
            wall.GetComponent<Renderer>().sharedMaterial = material;

            _scaler = new WorldImageScaler(_image);
            yield return null;
            yield return null;

            RenderWorld();
            Color32[] pixels = Read(_image, new RectInt(0, 0, _image.width, _image.height));
            Assert.That(pixels.Distinct().Take(100).Count(), Is.EqualTo(100), "l'image du monde est vide ou uniforme");
        }

        [TearDown]
        public void TearDown()
        {
            _scaler.Dispose();
            foreach (Object created in _created)
            {
                Object.Destroy(created);
            }

            _created.Clear();
        }

        [TestCase(1920, 1080)]
        [TestCase(3840, 2160)]
        [Timeout(60000)]
        public void ExactFactor_ShowsTheWorldImageItself(int width, int height)
        {
            _scaler.Fit(PixelScale.Fill(new Vector2Int(2560, 1440), ImageSize));

            RenderTexture output = _scaler.Fit(PixelScale.Fill(new Vector2Int(width, height), ImageSize));

            Assert.That(output, Is.SameAs(_image));
            Assert.That(output.filterMode, Is.EqualTo(FilterMode.Point));
        }

        [TestCase(1366, 768)]
        [TestCase(2560, 1440)]
        [Timeout(60000)]
        public void OtherFactor_FollowsTheWorld_AndMatchesPointThenBilinear(int width, int height)
        {
            PixelScale scale = PixelScale.Fill(new Vector2Int(width, height), ImageSize);
            _scaler.Fit(scale);

            // Peint après Fit : l'agrandissement doit suivre de lui-même le rendu de la caméra.
            PaintArt(seed: 2);
            RenderWorld();
            Color32[] actual = Read(Display(scale), Sample);
            Color32[] art = Read(_image, new RectInt(0, 0, _image.width, _image.height));

            float worst = 0f;
            for (int y = 0; y < Sample.height; y++)
            {
                for (int x = 0; x < Sample.width; x++)
                {
                    Vector3 expected = ExpectedLight(art, scale, Sample.x + x, Sample.y + y);
                    Vector3 difference = ToLight(actual[(y * Sample.width) + x]) - expected;
                    worst = Mathf.Max(
                        worst, Mathf.Abs(difference.x), Mathf.Abs(difference.y), Mathf.Abs(difference.z));
                }
            }

            Assert.That(worst, Is.LessThan(LightTolerance), "écart en lumière linéaire");
        }

        [Test]
        [Timeout(60000)]
        public void PixelEdges_BlurOneScreenPixelAtMost_At1440p()
        {
            PixelScale scale = PixelScale.Fill(new Vector2Int(2560, 1440), ImageSize);
            _scaler.Fit(scale);
            Color32[] actual = Read(Display(scale), Sample);
            Color32[] art = Read(_image, new RectInt(0, 0, _image.width, _image.height));

            var sharp = new bool[Sample.width, Sample.height];
            for (int y = 0; y < Sample.height; y++)
            {
                for (int x = 0; x < Sample.width; x++)
                {
                    int artX = (int)((Sample.x + x + 0.5f) * _image.width / scale.Size.x);
                    int artY = (int)((Sample.y + y + 0.5f) * _image.height / scale.Size.y);
                    sharp[x, y] = AreClose(actual[(y * Sample.width) + x], art[(artY * _image.width) + artX]);
                }
            }

            // Un bord flou plus large qu'un pixel donnerait au moins un carré de 2x2 sans aucun pixel net.
            int blurred = 0;
            for (int y = 0; y < Sample.height - 1; y++)
            {
                for (int x = 0; x < Sample.width - 1; x++)
                {
                    if (!sharp[x, y] && !sharp[x + 1, y] && !sharp[x, y + 1] && !sharp[x + 1, y + 1])
                    {
                        blurred++;
                    }
                }
            }

            Assert.That(blurred, Is.Zero, "carrés de 2x2 pixels entièrement flous");
        }

        [Test]
        [Timeout(60000)]
        public void KeepsItsTexture_UntilTheFactorChanges()
        {
            RenderTexture first = _scaler.Fit(PixelScale.Fill(new Vector2Int(2560, 1440), ImageSize));
            Assert.That((first.width, first.height), Is.EqualTo((2880, 1620)));
            Assert.That(first.sRGB, Is.EqualTo(_image.sRGB));

            Assert.That(_scaler.Fit(PixelScale.Fill(new Vector2Int(2500, 1400), ImageSize)), Is.SameAs(first));
            Assert.That(_scaler.Fit(PixelScale.Fill(new Vector2Int(1366, 768), ImageSize)), Is.Not.SameAs(first));
        }

        [Test]
        [Timeout(60000)]
        public void Refresh_AllocatesNothing_AndRestoresTheActiveTexture()
        {
            _scaler.Fit(PixelScale.Fill(new Vector2Int(2560, 1440), ImageSize));
            RenderTexture previous = RenderTexture.active;
            RenderTexture.active = _image;
            _scaler.Refresh();
            RenderTexture active = RenderTexture.active;
            RenderTexture.active = previous;

            Assert.That(active, Is.SameAs(_image));
            Assert.That(() => _scaler.Refresh(), Is.Not.AllocatingGCMemory());
        }

        /// <summary>Le coût s'écrit dans le rapport de tests ; la limite n'arrête qu'une dérive grossière.</summary>
        [TestCase(2560, 1440)]
        [TestCase(3840, 2160)]
        [TestCase(3456, 2160)]
        [Timeout(60000)]
        public void MeasuresCostPerFrame(int width, int height)
        {
            const int frames = 200;
            PixelScale scale = PixelScale.Fill(new Vector2Int(width, height), ImageSize);
            RenderTexture output = _scaler.Fit(scale);
            WaitForGpu(output);

            Stopwatch watch = Stopwatch.StartNew();
            for (int i = 0; i < frames; i++)
            {
                _scaler.Refresh();
            }

            double cpu = watch.Elapsed.TotalMilliseconds / frames;
            WaitForGpu(output);
            double total = watch.Elapsed.TotalMilliseconds / frames;

            string texture = scale.IsWhole
                ? "aucune texture intermédiaire"
                : $"intermédiaire {output.width}x{output.height}, {output.width * output.height * 4 / 1e6:0.0} Mo";
            TestContext.WriteLine(
                $"{width}x{height} : {total:0.000} ms par image dont {cpu:0.000} ms de CPU, {texture}, "
                + SystemInfo.graphicsDeviceName);
            Assert.That(total, Is.LessThan(4.0));
        }

        private Vector2Int ImageSize => new Vector2Int(_image.width, _image.height);

        private void PaintArt(int seed)
        {
            var random = new System.Random(seed);
            var pixels = new Color32[_art.width * _art.height];
            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = new Color32((byte)random.Next(256), (byte)random.Next(256), (byte)random.Next(256), 255);
            }

            _art.SetPixels32(pixels);
            _art.Apply();
        }

        private void RenderWorld()
        {
            var request = new UniversalRenderPipeline.SingleCameraRequest { destination = _image };
            Assert.That(RenderPipeline.SupportsRenderRequest(_unityCamera, request), Is.True, "URP requis");
            RenderPipeline.SubmitRenderRequest(_unityCamera, request);
        }

        private RenderTexture Display(PixelScale scale)
        {
            RenderTexture screen = Track(new RenderTexture(
                scale.Size.x, scale.Size.y, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB));
            RenderTexture previous = RenderTexture.active;
            Graphics.Blit(_scaler.Output, screen);
            RenderTexture.active = previous;
            return screen;
        }

        private Color32[] Read(RenderTexture texture, RectInt area)
        {
            Texture2D copy = Track(new Texture2D(area.width, area.height, TextureFormat.RGBA32, false));
            RenderTexture previous = RenderTexture.active;
            RenderTexture.active = texture;
            copy.ReadPixels(new Rect(area.x, area.y, area.width, area.height), 0, 0);
            RenderTexture.active = previous;
            return copy.GetPixels32();
        }

        private void WaitForGpu(RenderTexture texture) => Read(texture, new RectInt(0, 0, 1, 1));

        /// <summary>Même calcul que le GPU, mais refait depuis l'image du monde, en lumière linéaire.</summary>
        private Vector3 ExpectedLight(Color32[] art, PixelScale scale, int x, int y)
        {
            float sampleX = ((x + 0.5f) * _image.width * scale.Factor / scale.Size.x) - 0.5f;
            float sampleY = ((y + 0.5f) * _image.height * scale.Factor / scale.Size.y) - 0.5f;
            int left = Mathf.FloorToInt(sampleX);
            int bottom = Mathf.FloorToInt(sampleY);
            return Vector3.Lerp(
                Vector3.Lerp(Texel(left, bottom), Texel(left + 1, bottom), sampleX - left),
                Vector3.Lerp(Texel(left, bottom + 1), Texel(left + 1, bottom + 1), sampleX - left),
                sampleY - bottom);

            Vector3 Texel(int column, int row) =>
                ToLight(art[(row / scale.Factor * _image.width) + (column / scale.Factor)]);
        }

        private static Vector3 ToLight(Color32 color)
        {
            Color linear = ((Color)color).linear;
            return new Vector3(linear.r, linear.g, linear.b);
        }

        private static bool AreClose(Color32 a, Color32 b) =>
            Mathf.Abs(a.r - b.r) <= ColorTolerance
            && Mathf.Abs(a.g - b.g) <= ColorTolerance
            && Mathf.Abs(a.b - b.b) <= ColorTolerance;

        private T Track<T>(T created)
            where T : Object
        {
            _created.Add(created);
            return created;
        }
    }
}
