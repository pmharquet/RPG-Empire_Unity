using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using RpgEmpire.Domain.Common;
using RpgEmpire.Domain.Relief;
using RpgEmpire.Runtime.World;
using UnityEngine;
using UnityEngine.TestTools;

namespace RpgEmpire.Tests.PlayMode.Rendering
{
    /// <summary>
    /// Un personnage (rouge) passe devant les calques du bas (vert) et derrière ceux du haut (bleu), quel que soit
    /// le relief. Rend une vraie image, donc exige un GPU.
    /// </summary>
    [Timeout(120000)]
    public sealed class DepthOrderRenderingTests : ShaderRenderingTest
    {
        private const int Width = 24;
        private const int Height = 12;
        private const int GroundTile = 0;
        private const int CliffTile = 1;
        private const int StairsTile = 2;
        private const int AboveTile = 3;

        // Sprite de deux tuiles de haut, dont le quart du bas est sous les pieds, rabattu au sol.
        private const int SpriteRows = 2 * Tile;
        private const float Fold = 0.5f;

        private GroundRelief _ground = null!;

        [UnityTest]
        public IEnumerator Character_IsBetweenLowerAndUpperLayers_OnAnyRelief([Values] bool instanced)
        {
            // Pieds au bas d'une case ; la case du dessus porte une tuile du haut, à hauteur du buste.
            var onFlat = new MapPosition(5.5f, 8f);
            var onTerrace = new MapPosition(12.5f, 8f);
            var onStairs = new MapPosition(19.5f, 5f);
            BuildMap(onFlat, onTerrace, onStairs);
            Assert.That(_ground.HeightAt(onFlat.X, onFlat.Row), Is.EqualTo(0f), "sol plat");
            Assert.That(_ground.HeightAt(onTerrace.X, onTerrace.Row), Is.EqualTo(2f), "terrasse");
            Assert.That(_ground.HeightAt(onStairs.X, onStairs.Row), Is.EqualTo(1f), "milieu de l'escalier");
            Assert.That(_ground[(int)onStairs.X, (int)onStairs.Row].IsUpright, "escalier vertical");

            yield return null;

            DrawCharacters(instanced, onFlat, onTerrace, onStairs);
            Color32[] image = RenderImage();
            AssertOrder(image, onFlat, "sol plat");
            AssertOrder(image, onTerrace, "terrasse");
            AssertOrder(image, onStairs, "escalier vertical");
        }

        [UnityTest]
        public IEnumerator DecorDepthOffset_AloneDecidesWhichTileIsInFront([Values] bool firstAhead)
        {
            // Deux tuiles exactement au même endroit : sans l'avance, la seconde dessinée gagnerait toujours.
            float first = firstAhead ? 1f : 0f;
            AddTiles(NewMaterial("RpgEmpire/Decor", Color.green, Color.blue), (0, first), (1, 1f - first));
            yield return null;

            Color32[] image = RenderImage();
            Assert.That(image.Count(color => IsPure(color, firstAhead ? 1 : 2)), Is.EqualTo(Tile * Tile), "devant");
            Assert.That(image.Count(color => IsPure(color, firstAhead ? 2 : 1)), Is.Zero, "derrière");
        }

        [UnityTest]
        public IEnumerator EquipmentLayers_InOnePlane_FollowTriangleOrder([Values(0f, 1f / 512f)] float spacing)
        {
            // Corps rouge, puis arme bleue à gauche et transparente à droite. L'espacement, le long de l'axe de vue
            // comme dans CharacterSpriteRenderer, ne doit rien changer.
            const int HalfSprite = Tile * SpriteRows / 2;
            Material material = NewMaterial("RpgEmpire/Character", Color.red, Color.red, Color.blue, Color.clear);
            GameObject sprite = AddCharacter(NewCharacterMesh(2, spacing), material, Vector3.zero);
            yield return null;

            for (int step = 0; step < 16; step++)
            {
                var feet = new MapPosition(Focus.X + (step * 7f / Tile), Focus.Row - (step * 5f / Tile));
                sprite.transform.position = WorldProjection.ToWorld(feet, step * 3f / Tile);
                Color32[] image = RenderImage();
                Assert.That(image.Count(color => IsPure(color, 2)), Is.EqualTo(HalfSprite), $"arme, pas {step}");
                Assert.That(image.Count(color => IsPure(color, 0)), Is.EqualTo(HalfSprite), $"corps, pas {step}");
            }
        }

        [UnityTest]
        public IEnumerator LowerCharacterOnScreen_IsInFront_FoldIncluded(
            [Values(1, 12, 39)] int pixelsApart, [Values] bool frontDrawnFirst)
        {
            Mesh mesh = NewCharacterMesh(1, 0f);
            GameObject back = AddCharacter(mesh, NewMaterial("RpgEmpire/Character", Color.red),
                WorldProjection.ToWorld(new MapPosition(Focus.X, Focus.Row + ((float)pixelsApart / Tile)), 0f));
            GameObject front = AddCharacter(mesh, NewMaterial("RpgEmpire/Character", Color.blue),
                WorldProjection.ToWorld(Focus, 0f));
            back.GetComponent<Renderer>().sortingOrder = frontDrawnFirst ? 1 : 0;
            front.GetComponent<Renderer>().sortingOrder = frontDrawnFirst ? 0 : 1;
            yield return null;

            Color32[] image = RenderImage();
            Assert.That(image.Count(color => IsPure(color, 2)), Is.EqualTo(Tile * SpriteRows), "devant, entier");
            Assert.That(image.Count(color => IsPure(color, 0)), Is.EqualTo(Tile * pixelsApart), "derrière, dépasse");
        }

        [UnityTest]
        public IEnumerator SameFeetLine_SortBiasDecides([Values] bool frontDrawnFirst)
        {
            Mesh mesh = NewCharacterMesh(1, 0f);
            Material backMaterial = NewMaterial("RpgEmpire/Character", Color.red);
            Material frontMaterial = NewMaterial("RpgEmpire/Character", Color.blue);
            backMaterial.SetFloat("_SortBias", 1f / 1024f);
            frontMaterial.SetFloat("_SortBias", 2f / 1024f);
            Vector3 feet = WorldProjection.ToWorld(Focus, 0f);
            AddCharacter(mesh, backMaterial, feet).GetComponent<Renderer>().sortingOrder = frontDrawnFirst ? 1 : 0;
            AddCharacter(mesh, frontMaterial, feet).GetComponent<Renderer>().sortingOrder = frontDrawnFirst ? 0 : 1;
            yield return null;

            Color32[] image = RenderImage();
            Assert.That(image.Count(color => IsPure(color, 2)), Is.EqualTo(Tile * SpriteRows), "devant, entier");
            Assert.That(image.Count(color => IsPure(color, 0)), Is.Zero, "derrière, caché");
        }

        private static void AssertOrder(Color32[] image, MapPosition feet, string place)
        {
            int x = (int)feet.X;
            int line = (int)feet.Row;
            Assert.That(CountOther(image, x, line, 0), Is.Zero, $"{place} : personnage caché par le bas");
            Assert.That(CountOther(image, x, line + 1, 2), Is.Zero, $"{place} : personnage devant le haut");
            Assert.That(CountOther(image, x - 1, line, 1), Is.Zero, $"{place} : sol voisin");
        }

        /// <summary>Pixels de la case qui ne sont pas de la couleur pure attendue (0 rouge, 1 vert, 2 bleu).</summary>
        private static int CountOther(Color32[] image, int column, int line, int channel)
        {
            int corner = PixelAt((int)((column - Focus.X) * Tile), (int)((line - Focus.Row) * Tile));
            int other = 0;
            for (int y = 0; y < Tile; y++)
            {
                for (int x = 0; x < Tile; x++)
                {
                    other += IsPure(image[corner + (y * WorldCamera.ImageWidth) + x], channel) ? 0 : 1;
                }
            }

            return other;
        }

        private static bool IsPure(Color32 color, int channel) =>
            color[channel] > 0 && color[(channel + 1) % 3] == 0 && color[(channel + 2) % 3] == 0;

        /// <summary>De gauche à droite : sol plat, terrasse de deux tuiles, escalier vertical vers elle.</summary>
        private void BuildMap(params MapPosition[] characters)
        {
            var ground = new TileDefinition(0, GroundTile, TileKind.Floor);
            var cliff = new TileDefinition(0, CliffTile, TileKind.Cliff);
            var stairs = new TileDefinition(0, StairsTile, TileKind.Stairs);
            var above = new TileDefinition(0, AboveTile, TileKind.Prop);
            var lower = new ReliefLayer("sol-1", false, Width, Height);
            var upper = new ReliefLayer("deco-3", true, Width, Height);
            var survey = new List<string>();
            for (int line = 0; line < Height; line++)
            {
                bool isStep = line == 4 || line == 5;
                string level = line < 4 ? "0" : "2";
                survey.Add(new string('0', 8) + Repeat(isStep ? "#" : level) + Repeat(isStep ? "|" : level));
                for (int x = 0; x < Width; x++)
                {
                    lower[x, line] = new MapTile(!isStep || x < 8 ? ground : x < 16 ? cliff : stairs);
                }
            }

            foreach (MapPosition feet in characters)
            {
                upper[(int)feet.X, (int)feet.Row + 1] = new MapTile(above);
            }

            var map = new ReliefMap(new[] { lower, upper });
            _ground = GroundSolver.Solve(map, new ReliefSurvey(survey));
            Material material = NewMaterial("RpgEmpire/Decor", Color.green, Color.green, Color.green, Color.blue);
            foreach (ReliefMeshBlock block in ReliefMeshBuilder.Build(map, ReliefSurfaces.Build(map, _ground)))
            {
                foreach (ReliefMeshPart part in block.Parts)
                {
                    AddMesh(ToMesh(part), material);
                }
            }
        }

        private static string Repeat(string symbol) => string.Concat(Enumerable.Repeat(symbol, 8));

        /// <summary>Format de vertex de docs/rendu.md.</summary>
        private Mesh ToMesh(ReliefMeshPart part)
        {
            var tile = new List<Vector4>();
            var firstFrames = new List<Vector4>();
            var lastFramesAndDepth = new List<Vector3>();
            for (int i = 0; i < part.Positions.Count; i++)
            {
                TileDefinition definition = part.Tiles[i / 4];
                float Pair(int first) => Frame(definition, first) + (4096f * Frame(definition, first + 1));
                Point2 inTile = part.TilePositions[i];
                tile.Add(new Vector4(inTile.X, inTile.Y, definition.Frames.Count, definition.FrameDuration));
                firstFrames.Add(new Vector4(Pair(0), Pair(2), Pair(4), Pair(6)));
                lastFramesAndDepth.Add(new Vector3(Pair(8), Pair(10), part.DepthOffsets[i]));
            }

            Mesh mesh = Track(new Mesh());
            mesh.SetVertices(part.Positions.Select(ToVector).ToList());
            mesh.SetNormals(part.Normals.Select(ToVector).ToList());
            mesh.SetUVs(0, tile);
            mesh.SetUVs(1, firstFrames);
            mesh.SetUVs(2, lastFramesAndDepth);
            mesh.SetTriangles(part.Indices, 0);
            return mesh;
        }

        private static int Frame(TileDefinition tile, int index) =>
            index < tile.Frames.Count ? tile.Frames[index] : 0;

        private static Vector3 ToVector(Point3 point) => new Vector3(point.X, point.Y, point.Z);

        /// <summary>
        /// Même matériau pour tous : le shader tire l'avance de l'origine de chaque objet, posée aux pieds.
        /// </summary>
        private void DrawCharacters(bool instanced, params MapPosition[] characters)
        {
            Mesh mesh = NewCharacterMesh(1, 0f);
            Material material = NewMaterial("RpgEmpire/Character", Color.red);
            material.enableInstancing = instanced;
            Matrix4x4[] places = characters
                .Select(feet => Matrix4x4.Translate(
                    WorldProjection.ToWorld(feet, _ground.HeightAt(feet.X, feet.Row))))
                .ToArray();
            if (instanced)
            {
                Graphics.RenderMeshInstanced(new RenderParams(material), mesh, 0, places);
                return;
            }

            foreach (Matrix4x4 place in places)
            {
                AddCharacter(mesh, material, place.GetPosition());
            }
        }

        private GameObject AddCharacter(Mesh mesh, Material material, Vector3 position)
        {
            GameObject sprite = AddMesh(mesh, material);
            sprite.transform.position = position;
            return sprite;
        }

        /// <summary>
        /// Même géométrie que CharacterSpriteRenderer : origine aux pieds, bas du sprite rabattu à plat vers la
        /// caméra. Les calques, du fond vers l'avant, se partagent la largeur de la texture.
        /// </summary>
        private Mesh NewCharacterMesh(int layers, float spacing)
        {
            var vertices = new List<Vector3>();
            var uvs = new List<Vector2>();
            var triangles = new List<int>();
            for (int layer = 0; layer < layers; layer++)
            {
                int first = vertices.Count;
                triangles.AddRange(new[] { 0, 2, 1, 1, 2, 3, 2, 4, 3, 3, 4, 5 }.Select(index => first + index));
                Vector3 towardsCamera = new Vector3(0f, 1f, -1f) * (layer * spacing);
                AddRow(new Vector3(0f, 0f, -Fold), 0f);
                AddRow(Vector3.zero, Fold / 2f);
                AddRow(new Vector3(0f, 2f - Fold, 0f), 1f);

                void AddRow(Vector3 center, float v)
                {
                    vertices.Add(center + towardsCamera + (Vector3.left / 2f));
                    vertices.Add(center + towardsCamera + (Vector3.right / 2f));
                    uvs.Add(new Vector2((float)layer / layers, v));
                    uvs.Add(new Vector2((layer + 1f) / layers, v));
                }
            }

            Mesh mesh = Track(new Mesh());
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            return mesh;
        }
    }
}
