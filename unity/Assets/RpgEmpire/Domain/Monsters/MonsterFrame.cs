using System;
using RpgEmpire.Domain.World;

namespace RpgEmpire.Domain.Monsters
{
    /// <summary>Ce que tous les monstres perçoivent pendant un pas : le joueur et la zone active.</summary>
    public readonly struct MonsterFrame
    {
        private readonly TileVector _areaMin;
        private readonly TileVector _areaMax;

        /// <param name="playerCenter">Centre de la boîte de collision du joueur.</param>
        /// <param name="playerBoxSize">Taille de cette boîte.</param>
        /// <param name="playerAlive">Un joueur mort n'est ni poursuivi, ni fui, ni frappé.</param>
        /// <param name="cameraCenter">Centre du cadre caméra, en coordonnées logiques.</param>
        /// <param name="cameraSize">Taille du cadre caméra, sans la marge.</param>
        /// <param name="activeMargin">Voir <see cref="MonsterAiSettings.ActiveMargin"/>.</param>
        public MonsterFrame(
            TileVector playerCenter,
            TileVector playerBoxSize,
            bool playerAlive,
            TileVector cameraCenter,
            TileVector cameraSize,
            float activeMargin)
        {
            PlayerCenter = playerCenter;
            PlayerBoxSize = playerBoxSize;
            PlayerAlive = playerAlive;
            var half = new TileVector((cameraSize.X * 0.5f) + activeMargin, (cameraSize.Y * 0.5f) + activeMargin);
            _areaMin = cameraCenter - half;
            _areaMax = cameraCenter + half;
        }

        public TileVector PlayerCenter { get; }

        public TileVector PlayerBoxSize { get; }

        public bool PlayerAlive { get; }

        public bool IsActive(TileVector position) =>
            position.X >= _areaMin.X && position.X <= _areaMax.X && position.Y >= _areaMin.Y && position.Y <= _areaMax.Y;

        /// <summary>Écart entre la boîte du joueur et une autre, nul si elles se touchent.</summary>
        public float GapTo(TileVector center, TileVector boxSize)
        {
            float x = MathF.Abs(PlayerCenter.X - center.X) - ((PlayerBoxSize.X + boxSize.X) * 0.5f);
            float y = MathF.Abs(PlayerCenter.Y - center.Y) - ((PlayerBoxSize.Y + boxSize.Y) * 0.5f);
            return new TileVector(Math.Max(0f, x), Math.Max(0f, y)).Length;
        }
    }
}
