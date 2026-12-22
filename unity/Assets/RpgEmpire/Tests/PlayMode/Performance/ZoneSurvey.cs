using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using RpgEmpire.Domain.Common;
using RpgEmpire.Domain.Lighting;
using RpgEmpire.Domain.Monsters;
using RpgEmpire.Domain.World;
using RpgEmpire.Runtime.App;
using RpgEmpire.Runtime.Diagnostics;
using RpgEmpire.Runtime.Diagnostics.Performance;
using RpgEmpire.Runtime.Player;
using RpgEmpire.Runtime.World;
using UnityEngine;
using UnityEngine.Rendering;

namespace RpgEmpire.Tests.PlayMode.Performance
{
    /// <summary>
    /// Cherche dans la carte chargée l'endroit le plus chargé d'une zone, voir « Plaine et Forêt » dans
    /// docs/performances.md.
    /// </summary>
    internal sealed class ZoneSurvey
    {
        /// <summary>Course libre demandée de chaque côté, en tuiles.</summary>
        public const float HalfRun = 3f;

        // Le joueur dépasse un peu son demi-tour, d'une image de course.
        private const float RunMargin = 0.5f;

        private const float Sqrt2 = 1.41421356f;

        private static readonly TileVector ViewSize =
            new TileVector(PerformanceMeasure.ViewWidth, PerformanceMeasure.ViewHeight);

        private readonly IWorldMap _map;
        private readonly int _width;
        private readonly int _depth;
        private readonly IReadOnlyList<PlaceLoad> _loads;

        /// <param name="lights">Toutes les lampes de la carte.</param>
        /// <param name="nightFactor">0 en plein jour, 1 la nuit : une lampe éteinte ne compte pas.</param>
        public ZoneSurvey(
            IWorldMap map,
            GameWorld world,
            int width,
            int depth,
            IReadOnlyList<PointLightDefinition> lights,
            float nightFactor)
        {
            _map = map;
            _width = width;
            _depth = depth;

            // Pas map.Monsters : la carte donne le coin de leur image, pas leurs pieds.
            TileVector[] monsters = world.Monsters.Simulation.Actors.Select(actor => actor.SpawnPosition).ToArray();
            float activeMargin = world.Monsters.Simulation.Ai.ActiveMargin;
            List<Triangle> triangles = ReadDecor(world.Decor);
            TileCounts decor = Count(triangles.Where(triangle => !triangle.IsShadow));
            TileCounts animated = Count(triangles.Where(triangle => !triangle.IsShadow && triangle.IsAnimated));
            TileCounts shadows = Count(triangles.Where(triangle => triangle.IsShadow));
            PointLightDefinition[] lit = lights.Where(light => light.Kind.Weight(nightFactor) > 0f).ToArray();
            _loads = new[]
            {
                new PlaceLoad("monstres", feet => CountActive(monsters, feet, activeMargin)),
                new PlaceLoad("trianglesAnimes", feet => InView(animated, feet)),
                new PlaceLoad("trianglesDecor", feet => InView(decor, feet)),
                new PlaceLoad("trianglesOmbre", feet => InView(shadows, feet)),
                new PlaceLoad("lampesParPixel", feet => lit.Sum(light => LitShare(light, feet))),
            };
        }

        public BusiestPlace Find(string zone)
        {
            var places = new List<MapPosition>();
            for (int row = 0; row < _depth; row++)
            {
                for (int column = 0; column < _width; column++)
                {
                    var feet = new TilePoint(column + 0.5, row + 0.5);
                    if (_map.Zones.FindAt(feet)?.Name == zone && IsRunFree(feet))
                    {
                        places.Add(new MapPosition((float)feet.X, (float)feet.L));
                    }
                }
            }

            Assert.That(places, Is.Not.Empty, $"aucun endroit où courir dans la zone « {zone} »");
            return BusiestPlace.Find(places, _loads);
        }

        /// <summary>Nombre de monstres que la simulation fait agir quand le joueur a les pieds ici.</summary>
        public static int CountActive(IEnumerable<TileVector> monsters, MapPosition feet, float activeMargin)
        {
            MapPosition focus = PlayerPlacement.CameraFocus(feet);
            var frame = new MonsterFrame(
                new TileVector(feet.X, feet.Row),
                default,
                true,
                new TileVector(focus.X, focus.Row),
                ViewSize,
                activeMargin);
            return monsters.Count(position => frame.IsActive(position));
        }

        private static double InView(TileCounts counts, MapPosition feet)
        {
            MapPosition focus = PlayerPlacement.CameraFocus(feet);
            return counts.CountIn(focus.X, focus.Row, ViewSize.X, ViewSize.Y);
        }

        /// <summary>
        /// Part de l'image que couvre le rectangle autour du halo : additionnée, le nombre de lampes par pixel.
        /// </summary>
        private static double LitShare(PointLightDefinition light, MapPosition feet)
        {
            MapPosition focus = PlayerPlacement.CameraFocus(feet);
            float row = light.ScreenY + light.Kind.Lift - light.Forward;
            double across = Overlap(light.X, light.Kind.Range, focus.X, ViewSize.X / 2f);
            double up = Overlap(row, light.Kind.Range * Sqrt2, focus.Row, ViewSize.Y / 2f);
            return across * up / (ViewSize.X * ViewSize.Y);
        }

        /// <summary>Longueur commune à deux segments donnés par leur centre et leur moitié.</summary>
        private static double Overlap(float a, float halfA, float b, float halfB) =>
            Math.Max(0d, Math.Min(a + halfA, b + halfB) - Math.Max(a - halfA, b - halfB));

        private bool IsRunFree(TilePoint feet)
        {
            TileRect body = PlayerBody.At(feet);
            return !_map.Collisions.IsBlocked(TileRect.FromBounds(
                body.MinX - HalfRun - RunMargin, body.MinL, body.MaxX + HalfRun + RunMargin, body.MaxL));
        }

        private TileCounts Count(IEnumerable<Triangle> triangles) =>
            new TileCounts(_width, _depth, triangles.Select(triangle => (triangle.X, triangle.Row, 1d)));

        /// <summary>Lit les maillages affichés, au format décrit dans docs/rendu.md.</summary>
        private static List<Triangle> ReadDecor(Transform decor)
        {
            var triangles = new List<Triangle>();
            foreach (MeshFilter part in decor.GetComponentsInChildren<MeshFilter>())
            {
                bool isShadow = part.GetComponent<MeshRenderer>().shadowCastingMode == ShadowCastingMode.ShadowsOnly;
                Vector3[] positions = GpuMesh.ReadPositions(part.sharedMesh);
                float[] frames = ReadFrameCounts(part.sharedMesh);
                int[] corners = GpuMesh.ReadTriangles(part.sharedMesh);
                for (int i = 0; i < corners.Length; i += 3)
                {
                    Vector3 sum = positions[corners[i]] + positions[corners[i + 1]] + positions[corners[i + 2]];
                    MapPosition shown = WorldProjection.ToMap(sum / 3f);
                    triangles.Add(new Triangle(shown.X, shown.Row, isShadow, frames[corners[i]] > 1f));
                }
            }

            Assert.That(triangles, Is.Not.Empty, "le décor de la partie est vide");
            return triangles;
        }

        /// <summary>Nombre d'images de la tuile de chaque sommet : troisième composante de TEXCOORD0.</summary>
        private static float[] ReadFrameCounts(Mesh mesh)
        {
            const VertexAttribute tile = VertexAttribute.TexCoord0;
            int offset = mesh.GetVertexAttributeOffset(tile) + (2 * sizeof(float));
            using GraphicsBuffer buffer = mesh.GetVertexBuffer(mesh.GetVertexAttributeStream(tile));
            var bytes = new byte[buffer.count * buffer.stride];
            buffer.GetData(bytes);
            var frames = new float[mesh.vertexCount];
            for (int i = 0; i < frames.Length; i++)
            {
                frames[i] = BitConverter.ToSingle(bytes, (i * buffer.stride) + offset);
            }

            return frames;
        }

        private readonly struct Triangle
        {
            public Triangle(float x, float row, bool isShadow, bool isAnimated)
            {
                X = x;
                Row = row;
                IsShadow = isShadow;
                IsAnimated = isAnimated;
            }

            public float X { get; }

            public float Row { get; }

            public bool IsShadow { get; }

            public bool IsAnimated { get; }
        }
    }
}
