using System.Collections;
using System.Linq;
using NUnit.Framework;
using RpgEmpire.Runtime.Monsters;
using RpgEmpire.Tests.PlayMode.Rendering;
using UnityEngine;
using UnityEngine.TestTools;

namespace RpgEmpire.Tests.PlayMode.Monsters
{
    /// <summary>
    /// Deux monstres sur la même ligne de pieds gardent le même ordre, quel que soit celui où Unity les dessine. Rend
    /// une vraie image, donc exige un GPU.
    /// </summary>
    [Timeout(120_000)]
    public sealed class MonsterRankRenderingTests : ShaderRenderingTest
    {
        [UnityTest]
        public IEnumerator SameFeetLine_NextRankIsInFront(
            [Values(0, MonsterPlacement.Ranks - 2)] int rank, [Values(0f, 1.5f)] float ground,
            [Values] bool frontDrawnFirst)
        {
            // Deux silhouettes différentes : leurs profondeurs ne s'arrondissent pas pareil.
            AddMonster(Color.red, 72, 144, rank, ground, frontDrawnFirst ? 1 : 0);
            AddMonster(Color.blue, 48, 96, rank + 1, ground, frontDrawnFirst ? 0 : 1);
            yield return null;

            Color32[] image = RenderImage();
            Assert.That(image.Count(color => color.b > 0 && color.r == 0), Is.EqualTo(48 * 96), "devant, entier");
            Assert.That(
                image.Count(color => color.r > 0 && color.b == 0), Is.EqualTo((72 * 144) - (48 * 96)), "derrière, dépasse");
        }

        private void AddMonster(Color color, int width, int height, int rank, float ground, int drawOrder)
        {
            float right = width / (2f * Tile);
            float top = height / (float)Tile;
            Mesh mesh = Track(new Mesh
            {
                vertices = new[]
                {
                    new Vector3(-right, 0f, 0f), new Vector3(right, 0f, 0f),
                    new Vector3(-right, top, 0f), new Vector3(right, top, 0f),
                },
                uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f) },
                triangles = new[] { 0, 2, 1, 1, 2, 3 },
            });
            GameObject monster = AddMesh(mesh, NewMaterial("RpgEmpire/Character", color));
            monster.transform.position = MonsterPlacement.Body(Focus, ground, rank);
            monster.GetComponent<Renderer>().sortingOrder = drawOrder;
        }
    }
}
