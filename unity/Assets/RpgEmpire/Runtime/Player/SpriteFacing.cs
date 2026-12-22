using System;
using RpgEmpire.Domain.Combat;
using RpgEmpire.Runtime.Animation;

namespace RpgEmpire.Runtime.Player
{
    internal static class SpriteFacing
    {
        public static SpriteDirection ToSprite(this Facing facing) => facing switch
        {
            Facing.Down => SpriteDirection.Down,
            Facing.Up => SpriteDirection.Up,
            Facing.Left => SpriteDirection.Left,
            Facing.Right => SpriteDirection.Right,
            _ => throw new ArgumentOutOfRangeException(nameof(facing)),
        };
    }
}
