using System;
using System.Collections.Generic;
using System.Globalization;
using RpgEmpire.Domain.Common;
using RpgEmpire.Runtime.World;
using UnityEngine;

namespace RpgEmpire.Runtime.Diagnostics
{
    public readonly struct DebugLabel
    {
        public DebugLabel(string text, Vector2 pixel, Color32 color)
        {
            Text = text;
            Pixel = pixel;
            Color = color;
        }

        public string Text { get; }

        /// <summary>Coin haut gauche du texte, en pixels de l'image du monde, Y vers le bas.</summary>
        public Vector2 Pixel { get; }

        public Color32 Color { get; }
    }

    /// <summary>
    /// Surface de dessin du mode debug, en coordonnées de carte. Ce qui est hors de <see cref="View"/> est ignoré.
    /// </summary>
    public sealed class DebugCanvas
    {
        public const float FontSize = 10f;

        private const float LineHeight = FontSize + 2f;
        private const float DirectionLength = 50f / MapPosition.PixelsPerTile;
        private const float GroundInset = 0.08f;
        private const int CircleSides = 24;

        private readonly List<DebugLabel> _labels = new List<DebugLabel>();

        /// <summary>Partie de la carte à l'écran.</summary>
        public MapArea View { get; private set; }

        public DebugLines Lines { get; } = new DebugLines();

        public IReadOnlyList<DebugLabel> Labels => _labels;

        public void Begin(MapArea view)
        {
            View = view;
            Lines.Clear();
            _labels.Clear();
        }

        public void Line(MapPosition from, MapPosition to, Color32 color) =>
            Line(WorldProjection.ToWorld(from), WorldProjection.ToWorld(to), color);

        /// <summary>Segment en coordonnées du monde Unity.</summary>
        public void Line(Vector3 from, Vector3 to, Color32 color)
        {
            MapPosition start = WorldProjection.ToMap(from);
            MapPosition end = WorldProjection.ToMap(to);
            if (View.Touches(
                Math.Min(start.X, end.X), Math.Min(start.Row, end.Row), Math.Max(start.X, end.X), Math.Max(start.Row, end.Row)))
            {
                Lines.Add(from, to, color);
            }
        }

        /// <summary>Vrai si une boîte, en coordonnées du monde Unity, touche l'image.</summary>
        public bool Shows(Bounds bounds)
        {
            // Une boîte s'affiche entre les lignes min.y + min.z et max.y + max.z.
            MapPosition min = WorldProjection.ToMap(bounds.min);
            MapPosition max = WorldProjection.ToMap(bounds.max);
            return View.Touches(min.X, min.Row, max.X, max.Row);
        }

        public void Rectangle(MapArea area, Color32 color)
        {
            if (!View.Touches(area.X, area.Row, area.Right, area.Top))
            {
                return;
            }

            var bottomLeft = new MapPosition(area.X, area.Row);
            var bottomRight = new MapPosition(area.Right, area.Row);
            var topRight = new MapPosition(area.Right, area.Top);
            var topLeft = new MapPosition(area.X, area.Top);
            Line(bottomLeft, bottomRight, color);
            Line(bottomRight, topRight, color);
            Line(topRight, topLeft, color);
            Line(topLeft, bottomLeft, color);
        }

        /// <summary>Ellipse inscrite dans ce rectangle.</summary>
        public void Ellipse(MapArea area, Color32 color)
        {
            if (!View.Touches(area.X, area.Row, area.Right, area.Top))
            {
                return;
            }

            MapPosition center = area.Center;
            var previous = new MapPosition(area.Right, center.Row);
            for (int side = 1; side <= CircleSides; side++)
            {
                float angle = side * 2f * Mathf.PI / CircleSides;
                var next = new MapPosition(
                    center.X + (Mathf.Cos(angle) * area.Width / 2f), center.Row + (Mathf.Sin(angle) * area.Height / 2f));
                Line(previous, next, color);
                previous = next;
            }
        }

        /// <summary>Ligne brisée, refermée si <paramref name="closed"/>.</summary>
        public void Polyline(IReadOnlyList<MapPosition> points, Color32 color, bool closed = false)
        {
            for (int i = 1; i < points.Count; i++)
            {
                Line(points[i - 1], points[i], color);
            }

            if (closed && points.Count > 2)
            {
                Line(points[points.Count - 1], points[0], color);
            }
        }

        /// <summary>Texte dont le bas gauche est à cette position, décalé de <paramref name="line"/> lignes vers le haut.</summary>
        public void Label(string text, MapPosition position, Color32 color, int line = 0)
        {
            if (!View.Touches(position.X, position.Row, position.X, position.Row))
            {
                return;
            }

            float left = (position.X - View.X) * MapPosition.PixelsPerTile;
            float bottom = (View.Top - position.Row) * MapPosition.PixelsPerTile;
            _labels.Add(new DebugLabel(text, new Vector2(left, bottom - ((line + 1) * LineHeight)), color));
        }

        /// <summary>Collision, direction, position, nom, identifiant et vie d'un personnage.</summary>
        public void Actor(in DebugActor actor)
        {
            MapArea body = actor.Body;
            Rectangle(body, DebugPalette.Collision);
            MapPosition center = body.Center;
            Line(
                center,
                new MapPosition(
                    center.X + (actor.DirectionX * DirectionLength), center.Row + (actor.DirectionRow * DirectionLength)),
                DebugPalette.Direction);

            var anchor = new MapPosition(body.X, body.Top);
            if (!View.Touches(anchor.X, anchor.Row, anchor.X, anchor.Row))
            {
                return;
            }

            Label(
                string.Format(CultureInfo.InvariantCulture, "X: {0:0.00} Y: {1:0.00}", actor.Position.X, actor.Position.Row),
                anchor,
                DebugPalette.Text);
            Label($"Health: {actor.Health}/{actor.MaxHealth}", anchor, DebugPalette.Text, 1);
            Label($"Name: {actor.Name} [{actor.Id}]", anchor, DebugPalette.Text, 2);
        }

        /// <summary>Zone d'effet d'une attaque en cours.</summary>
        public void Attack(string id, int damage, MapArea hitbox)
        {
            Rectangle(hitbox, DebugPalette.Attack);
            Label($"ID: {id} Damage: {damage}", hitbox.Center, DebugPalette.Text);
        }

        /// <summary>Chemin restant d'un monstre, sa position comprise.</summary>
        public void Path(IReadOnlyList<MapPosition> points) => Polyline(points, DebugPalette.Path);

        /// <summary>Boîte englobante d'un bloc de carte, en coordonnées du monde Unity.</summary>
        public void Chunk(string id, Bounds bounds)
        {
            if (!Shows(bounds))
            {
                return;
            }

            Vector3 min = bounds.min;
            Vector3 max = bounds.max;
            for (int i = 0; i < 4; i++)
            {
                float a = i & 1;
                float b = i >> 1;
                float x = Mathf.Lerp(min.x, max.x, a);
                float y = Mathf.Lerp(min.y, max.y, b);
                float z = Mathf.Lerp(min.z, max.z, b);
                float yAlongX = Mathf.Lerp(min.y, max.y, a);
                Lines.Add(new Vector3(min.x, yAlongX, z), new Vector3(max.x, yAlongX, z), DebugPalette.Chunk);
                Lines.Add(new Vector3(x, min.y, z), new Vector3(x, max.y, z), DebugPalette.Chunk);
                Lines.Add(new Vector3(x, y, min.z), new Vector3(x, y, max.z), DebugPalette.Chunk);
            }

            Label(id, WorldProjection.ToMap(min), DebugPalette.Chunk);
        }

        /// <summary>
        /// Halo d'une lampe : vue à 45°, une sphère de rayon r couvre r en largeur et r√2 en hauteur.
        /// </summary>
        /// <param name="position">En coordonnées du monde Unity.</param>
        /// <param name="shadow">Force de son ombre, de 0 à 1.</param>
        public void Lamp(string id, Vector3 position, float range, float intensity, float shadow)
        {
            MapPosition center = WorldProjection.ToMap(position);
            float up = range * Mathf.Sqrt(2f);
            Ellipse(new MapArea(center.X - range, center.Row - up, 2f * range, 2f * up), DebugPalette.Lamp);
            Label(
                string.Format(CultureInfo.InvariantCulture, "{0} : {1:0.0}, ombre {2:0} %", id, intensity, shadow * 100f),
                center,
                DebugPalette.Lamp);
        }

        /// <summary>
        /// Hauteur du sol par tuile. La projection rend la hauteur invisible : elle est donnée par la couleur, et par
        /// un texte là où elle change.
        /// </summary>
        public void GroundHeights(IDebugGround ground)
        {
            int left = Mathf.FloorToInt(View.X);
            int bottom = Mathf.FloorToInt(View.Row);
            for (int row = bottom; row < View.Top; row++)
            {
                for (int x = left; x < View.Right; x++)
                {
                    float height = ground.HeightAt(TileCenter(x, row));
                    bool changes = height != ground.HeightAt(TileCenter(x - 1, row))
                        || height != ground.HeightAt(TileCenter(x, row - 1));
                    if (height == 0f && !changes)
                    {
                        continue;
                    }

                    Color32 color = DebugPalette.Ground(height);
                    const float Size = 1f - (2f * GroundInset);
                    Rectangle(new MapArea(x + GroundInset, row + GroundInset, Size, Size), color);
                    if (changes)
                    {
                        Label(height.ToString("0.##", CultureInfo.InvariantCulture), new MapPosition(x + (2f * GroundInset), row + GroundInset), color);
                    }
                }
            }
        }

        private static MapPosition TileCenter(int x, int row) => new MapPosition(x + 0.5f, row + 0.5f);
    }
}
