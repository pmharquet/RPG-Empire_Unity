using RpgEmpire.Domain.Common;

namespace RpgEmpire.Runtime.Diagnostics
{
    /// <summary>Rectangle de la carte, en tuiles, repéré par son coin bas gauche.</summary>
    public readonly struct MapArea
    {
        public MapArea(float x, float row, float width, float height)
        {
            X = x;
            Row = row;
            Width = width;
            Height = height;
        }

        public float X { get; }

        public float Row { get; }

        public float Width { get; }

        public float Height { get; }

        public float Right => X + Width;

        public float Top => Row + Height;

        public MapPosition Center => new MapPosition(X + (Width / 2f), Row + (Height / 2f));

        /// <summary>Vrai aussi pour un simple contact : une ligne n'a pas d'épaisseur.</summary>
        public bool Touches(float left, float bottom, float right, float top) =>
            left <= Right && right >= X && bottom <= Top && top >= Row;
    }
}
