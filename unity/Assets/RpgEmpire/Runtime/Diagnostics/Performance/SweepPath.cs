using System;
using RpgEmpire.Domain.Common;

namespace RpgEmpire.Runtime.Diagnostics.Performance
{
    /// <summary>
    /// Trajet en lacets du centre de l'image, qui montre toute la carte : une bande par hauteur d'image, de gauche à
    /// droite puis de droite à gauche. Distances en tuiles.
    /// </summary>
    public sealed class SweepPath
    {
        private readonly int _rows;
        private readonly double _left;
        private readonly double _bottom;
        private readonly double _span;
        private readonly double _step;

        public SweepPath(float mapWidth, float mapHeight, float viewWidth, float viewHeight)
        {
            if (!(mapWidth > 0f && mapHeight > 0f && viewWidth > 0f && viewHeight > 0f))
            {
                throw new ArgumentException("La carte et l'image doivent avoir une taille positive.");
            }

            // Une image plus grande que la carte se centre dessus.
            _span = Math.Max(0d, mapWidth - viewWidth);
            _left = (mapWidth - _span) / 2d;
            double climb = Math.Max(0d, mapHeight - viewHeight);
            _bottom = (mapHeight - climb) / 2d;
            _rows = (int)Math.Ceiling(climb / viewHeight) + 1;
            _step = _rows > 1 ? climb / (_rows - 1) : 0d;
        }

        public double Length => (_rows * _span) + ((_rows - 1) * _step);

        /// <summary>Position à cette part du trajet, de 0 à 1.</summary>
        public MapPosition At(double fraction)
        {
            double distance = Math.Max(0d, Math.Min(1d, fraction)) * Length;
            double stride = _span + _step;
            int row = stride > 0d ? Math.Min(_rows - 1, (int)(distance / stride)) : 0;
            double rest = distance - (row * stride);
            double along = Math.Min(rest, _span);
            double up = Math.Max(0d, rest - _span);
            double x = row % 2 == 0 ? along : _span - along;
            return new MapPosition((float)(_left + x), (float)(_bottom + (row * _step) + up));
        }
    }
}
