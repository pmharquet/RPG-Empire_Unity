using System;
using RpgEmpire.Domain.World;

namespace RpgEmpire.Domain.Combat
{
    public enum Facing
    {
        Down,
        Up,
        Left,
        Right
    }

    public static class FacingExtensions
    {
        /// <summary>Une diagonale reste horizontale malgré les arrondis.</summary>
        private const float DiagonalTolerance = 1e-3f;

        public static TileVector ToVector(this Facing facing)
        {
            switch (facing)
            {
                case Facing.Up: return new TileVector(0f, 1f);
                case Facing.Down: return new TileVector(0f, -1f);
                case Facing.Left: return new TileVector(-1f, 0f);
                case Facing.Right: return new TileVector(1f, 0f);
                default: throw new ArgumentOutOfRangeException(nameof(facing));
            }
        }

        /// <summary>
        /// Orientation d'un déplacement : celle de l'axe dominant, l'horizontal en diagonale. Sans
        /// déplacement, la dernière orientation est conservée.
        /// </summary>
        public static Facing Turn(this Facing current, TileVector move)
        {
            if (Math.Abs(move.X) + DiagonalTolerance >= Math.Abs(move.Y))
            {
                if (move.X < 0f) return Facing.Left;
                if (move.X > 0f) return Facing.Right;
            }

            if (move.Y > 0f) return Facing.Up;
            if (move.Y < 0f) return Facing.Down;
            return current;
        }

        /// <summary>Milieu du bord avant de la hitbox d'un combattant.</summary>
        public static TileVector FrontEdge(this Facing facing, TileRect body)
        {
            TileVector center = body.Center;
            var forward = facing.ToVector();
            return new TileVector(
                center.X + forward.X * (float)body.Width / 2f,
                center.Y + forward.Y * (float)body.Height / 2f);
        }

        /// <summary>
        /// Rectangle d'attaque partant du bord avant de la hitbox du combattant : `depth` vers
        /// l'avant, `width` centré en travers.
        /// </summary>
        public static TileRect HitboxInFront(this Facing facing, TileRect body, float width, float depth)
        {
            var edge = facing.FrontEdge(body);
            switch (facing)
            {
                case Facing.Up: return TileRect.FromSize(edge.X - width / 2f, edge.Y, width, depth);
                case Facing.Down: return TileRect.FromSize(edge.X - width / 2f, edge.Y - depth, width, depth);
                case Facing.Left: return TileRect.FromSize(edge.X - depth, edge.Y - width / 2f, depth, width);
                default: return TileRect.FromSize(edge.X, edge.Y - width / 2f, depth, width);
            }
        }
    }
}
