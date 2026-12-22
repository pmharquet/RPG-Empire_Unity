using System.Collections;
using System.Linq;
using NUnit.Framework;
using RpgEmpire.Domain.Common;
using RpgEmpire.Runtime.World;
using RpgEmpire.Tests.PlayMode.Rendering;
using UnityEngine;
using UnityEngine.TestTools;

namespace RpgEmpire.Tests.PlayMode.World
{
    /// <summary>
    /// Sol, toit et mur dessinés par le shader du décor, comparés pixel à pixel avec la texture d'origine, et ombre
    /// portée d'un mur. Loin de l'origine de la carte : la précision des positions compte aussi.
    /// </summary>
    [Timeout(120000)]
    public sealed class WorldRenderingTests : ShaderRenderingTest
    {
        private const string DecorShader = "RpgEmpire/Decor";
        private const int ColorTolerance = 1;

        private static readonly MapPosition Corner = new MapPosition(173f, 53f);

        [UnityTest]
        public IEnumerator LitTiles_KeepArtPixels_OnFloorRoofAndWall()
        {
            var random = new System.Random(1);
            Color32[] art = Enumerable.Range(0, Tile * Tile)
                .Select(_ => new Color32((byte)random.Next(256), (byte)random.Next(256), (byte)random.Next(256), 255))
                .ToArray();
            Material material = NewMaterial(DecorShader, 1, (x, y) => art[(y * Tile) + x]);
            LookAt(Corner);

            // Écartées pour qu'aucune ne projette son ombre sur une autre.
            AddFloor(material, new MapPosition(Corner.X - 8f, Corner.Row), 0f);
            AddFloor(material, Corner, 3f);
            AddWall(material, new MapPosition(Corner.X + 5f, Corner.Row));
            yield return null;

            Color32[] image = RenderSunlitImage();
            AssertShowsArt(image, art, -8 * Tile, "sol");
            AssertShowsArt(image, art, 0, "toit");
            AssertShowsArt(image, art, 5 * Tile, "mur");
        }

        [UnityTest]
        public IEnumerator Wall_CastsShadowOnFloor_WithNarrowEdge()
        {
            Material material = NewMaterial(DecorShader, Color.white);
            LookAt(Corner);
            for (int row = 0; row < 3; row++)
            {
                for (int x = 0; x < 3; x++)
                {
                    AddFloor(material, new MapPosition(Corner.X + x, Corner.Row + row), 0f);
                }
            }

            AddWall(material, Corner);
            yield return null;

            // À droite du mur, à mi-hauteur de tuile : l'ombre s'avance de la moitié de la profondeur, soit 12 pixels.
            Color32[] image = RenderSunlitImage();
            float[] light = Enumerable.Range(0, Tile)
                .Select(x => Mathf.GammaToLinearSpace(image[PixelAt(Tile + x, Tile / 2)].g / 255f))
                .ToArray();
            string profile = string.Join(" ", light.Take(24).Select(value => value.ToString("0.00")));
            TestContext.WriteLine(profile);

            Assert.That(light[4], Is.EqualTo(WorldLighting.Ambient).Within(0.01f), $"à l'ombre : {profile}");
            Assert.That(light[20], Is.EqualTo(1f).Within(0.01f), $"éclairé : {profile}");
            int edge = light.Count(value => value > WorldLighting.Ambient + 0.02f && value < 0.98f);
            Assert.That(edge, Is.LessThanOrEqualTo(3), $"largeur du bord : {profile}");
            int shadowEnd = System.Array.FindIndex(light, value => value > (1f + WorldLighting.Ambient) / 2f);
            Assert.That(shadowEnd, Is.EqualTo(12).Within(2), $"position du bord : {profile}");
        }

        private static void AssertShowsArt(Color32[] image, Color32[] art, int left, string surface)
        {
            int different = 0;
            for (int y = 0; y < Tile; y++)
            {
                for (int x = 0; x < Tile; x++)
                {
                    Color32 a = image[PixelAt(left + x, y)];
                    Color32 b = art[(y * Tile) + x];
                    if (Mathf.Abs(a.r - b.r) > ColorTolerance
                        || Mathf.Abs(a.g - b.g) > ColorTolerance
                        || Mathf.Abs(a.b - b.b) > ColorTolerance)
                    {
                        different++;
                    }
                }
            }

            Assert.That(different, Is.Zero, $"pixels différents de l'art : {surface}");
        }

        private Color32[] RenderSunlitImage()
        {
            int lights = Object.FindObjectsByType<Light>(FindObjectsSortMode.None).Length;
            Assert.That(lights, Is.EqualTo(1), "seul le soleil du test doit éclairer la scène");
            return RenderImage();
        }

        /// <summary>Tuile dont le coin bas gauche s'affiche à cette position.</summary>
        private void AddFloor(Material material, MapPosition corner, float height) =>
            AddTiles(material, (0, 0f)).transform.position = WorldProjection.ToWorld(corner, height);

        /// <summary>La tuile de sol, redressée face à la caméra.</summary>
        private void AddWall(Material material, MapPosition corner) =>
            AddTiles(material, (0, 0f)).transform.SetPositionAndRotation(
                WorldProjection.ToWorld(corner), Quaternion.Euler(-90f, 0f, 0f));
    }
}
