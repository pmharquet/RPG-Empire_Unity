using System.Collections;
using NUnit.Framework;
using RpgEmpire.Domain.Common;
using RpgEmpire.Runtime.World;
using UnityEngine;
using UnityEngine.TestTools;

namespace RpgEmpire.Tests.PlayMode.Rendering
{
    /// <summary>Un personnage reçoit au moins la lumière de lampe du sol à ses pieds.</summary>
    [Timeout(120000)]
    public sealed class CharacterLampRenderingTests : ShaderRenderingTest
    {
        /// <summary>Loin du centre de l'image : Forward+ range les lampes par zone de l'écran.</summary>
        private const int FeetRight = -6 * Tile;

        private const int FeetUp = 3 * Tile;

        private static readonly MapPosition Feet = new MapPosition(Focus.X - 6f, Focus.Row + 3f);

        /// <summary>Lampe à la profondeur du personnage : elle éclaire son quad par la tranche.</summary>
        [UnityTest]
        public IEnumerator Character_IsLitLikeTheGroundAtItsFeet(
            [Values(LightShadows.None, LightShadows.Hard)] LightShadows shadows)
        {
            TurnOffTheSky();
            AddGround();
            AddLamp(new Vector3(1f, 1.5f, 0.1f), shadows);
            yield return null;
            int ground = RenderImage()[PixelAt(FeetRight, FeetUp)].g;
            Assert.That(ground, Is.InRange(80, 250), "sol aux pieds : ni noir, ni saturé");

            AddCharacter(Feet);
            yield return null;
            Color32[] image = RenderImage();
            for (int up = 2; up < Tile; up++)
            {
                int body = image[PixelAt(FeetRight, FeetUp + up)].g;
                Assert.That(body, Is.EqualTo(ground).Within(3), $"{up} pixels au-dessus des pieds, sol {ground}");
            }
        }

        [UnityTest]
        public IEnumerator Character_BehindAWall_StaysInItsShadow()
        {
            TurnOffTheSky();
            AddGround();
            AddLamp(new Vector3(0f, 1f, 2f), LightShadows.Hard);
            Material material = NewMaterial("RpgEmpire/Decor", Color.white);
            for (int x = -2; x < 2; x++)
            {
                Transform wall = AddTiles(material, (0, 0f)).transform;
                wall.position = WorldProjection.ToWorld(new MapPosition(Feet.X + x, Feet.Row + 1f));
                wall.rotation = Quaternion.Euler(-90f, 0f, 0f);
            }

            AddCharacter(Feet);
            yield return null;

            Color32[] image = RenderImage();
            Assert.That(
                (int)image[PixelAt(FeetRight, FeetUp + (5 * Tile / 2))].g, Is.GreaterThan(80), "sol derrière le mur");
            for (int up = 2; up < Tile / 2; up++)
            {
                Assert.That((int)image[PixelAt(FeetRight, FeetUp + up)].g, Is.LessThanOrEqualTo(2), $"{up} pixels");
            }
        }

        private void AddGround()
        {
            Material material = NewMaterial("RpgEmpire/Decor", Color.white);
            for (int row = -2; row <= 2; row++)
            {
                for (int x = -2; x < 2; x++)
                {
                    AddTiles(material, (0, 0f)).transform.position =
                        WorldProjection.ToWorld(new MapPosition(Feet.X + x, Feet.Row + row), 0f);
                }
            }
        }

        private void AddLamp(Vector3 fromFeet, LightShadows shadows)
        {
            Light lamp = Track(new GameObject("Lamp")).AddComponent<Light>();
            lamp.type = LightType.Point;
            lamp.range = 3f;
            lamp.intensity = 1.5f;
            lamp.shadows = shadows;
            lamp.shadowStrength = 1f;
            lamp.transform.position = WorldProjection.ToWorld(Feet, 0f) + fromFeet;
        }
    }
}
