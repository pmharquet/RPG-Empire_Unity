using System;
using RpgEmpire.Domain.Common;
using RpgEmpire.Domain.World;

namespace RpgEmpire.Tests.PlayMode.Journeys
{
    /// <summary>
    /// Positions où le joueur tient, au quart de tuile : par tuile entière, les passages où il ne tient que décalé
    /// paraissent fermés. Calculé à la demande.
    /// </summary>
    internal sealed class WalkMap
    {
        public const float Step = 0.25f;

        // Le pilote s'arrête à un demi-pas d'image du point visé.
        private const double Margin = 0.06;

        private readonly CollisionMap _collisions;
        private readonly Footprint _footprint;
        private readonly Room[] _rooms;

        public WalkMap(CollisionMap collisions, Footprint footprint)
        {
            _collisions = collisions;
            _footprint = footprint;
            Width = (int)(collisions.Bounds.Width / Step) + 1;
            Depth = (int)(collisions.Bounds.Depth / Step) + 1;
            _rooms = new Room[Width * Depth];
        }

        public enum Room : byte
        {
            Unknown,
            Blocked,
            Tight,
            Free
        }

        public int Width { get; }

        public int Depth { get; }

        /// <summary>
        /// Place autour d'une position. Entre deux voisines qui ne sont pas bloquées, le trajet droit est libre.
        /// </summary>
        public Room At(int column, int row)
        {
            if (column < 0 || column >= Width || row < 0 || row >= Depth)
            {
                return Room.Blocked;
            }

            ref Room room = ref _rooms[(row * Width) + column];
            if (room == Room.Unknown)
            {
                TileRect body = BodyAt(PositionOf(column, row));
                room = !Fits(body, 0) ? Room.Blocked : Fits(body, Margin) ? Room.Free : Room.Tight;
            }

            return room;
        }

        public MapPosition PositionOf(int column, int row)
        {
            return new MapPosition(
                (float)_collisions.Bounds.MinX + (column * Step), (float)_collisions.Bounds.MinL + (row * Step));
        }

        public (int Column, int Row) CellAt(MapPosition position)
        {
            return ((int)Math.Round((position.X - _collisions.Bounds.MinX) / Step),
                (int)Math.Round((position.Row - _collisions.Bounds.MinL) / Step));
        }

        /// <summary>Vrai si le joueur peut aller en ligne droite d'une position à l'autre.</summary>
        public bool IsOpen(MapPosition from, MapPosition to)
        {
            int steps = (int)Math.Ceiling(from.DistanceTo(to) / Step);
            for (int i = 1; i <= steps; i++)
            {
                float t = i / (float)steps;
                var position = new MapPosition(from.X + ((to.X - from.X) * t), from.Row + ((to.Row - from.Row) * t));
                if (_collisions.IsBlocked(BodyAt(position)))
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>Place occupée au sol par le joueur à cette position.</summary>
        public TileRect BodyAt(MapPosition position)
        {
            return _footprint.At(new TilePoint(position.X, position.Row));
        }

        /// <summary>La croix couvre la moitié de chaque trajet vers les quatre voisines.</summary>
        private bool Fits(TileRect body, double margin)
        {
            TilePoint center = body.Center;
            double width = body.Width + (2 * margin);
            double depth = body.Depth + (2 * margin);
            return !_collisions.IsBlocked(TileRect.FromCenter(center.X, center.L, width + Step, depth))
                && !_collisions.IsBlocked(TileRect.FromCenter(center.X, center.L, width, depth + Step));
        }
    }
}
