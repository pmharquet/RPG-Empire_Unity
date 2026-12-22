using System.Collections.Generic;
using RpgEmpire.Domain.Relief;

namespace RpgEmpire.Editor.Map.Planning
{
    /// <summary>Sommet au format de docs/rendu.md.</summary>
    public readonly struct DecorVertex
    {
        public DecorVertex(Point3 position, Point3 normal, Point2 tilePosition, AtlasTile tile, float depthOffset)
        {
            Position = position;
            Normal = normal;
            TilePosition = tilePosition;
            Tile = tile;
            DepthOffset = depthOffset;
        }

        public Point3 Position { get; }

        public Point3 Normal { get; }

        /// <summary>De 0 à 1 dans la tuile, origine en bas à gauche, retournements appliqués.</summary>
        public Point2 TilePosition { get; }

        public AtlasTile Tile { get; }

        /// <summary>Avance vers la caméra, pour la profondeur seulement (voir DepthOrder).</summary>
        public float DepthOffset { get; }
    }

    /// <summary>Géométrie d'un bloc carré de tuiles pour un matériau.</summary>
    public sealed class BlockGeometry
    {
        private readonly List<DecorVertex> _vertices = new List<DecorVertex>();
        private readonly List<int> _triangles = new List<int>();

        public BlockGeometry(int column, int line, DecorSurface surface)
        {
            Column = column;
            Line = line;
            Surface = surface;
        }

        /// <summary>Colonne du bloc, en blocs.</summary>
        public int Column { get; }

        /// <summary>Ligne du bloc depuis le bas, en blocs.</summary>
        public int Line { get; }

        public DecorSurface Surface { get; }

        public IReadOnlyList<DecorVertex> Vertices => _vertices;

        /// <summary>Indices, sens horaire vu de face (convention Unity), dans l'ordre de dessin.</summary>
        public IReadOnlyList<int> Triangles => _triangles;

        internal void AddVertex(DecorVertex vertex) => _vertices.Add(vertex);

        internal void AddTriangle(int a, int b, int c)
        {
            _triangles.Add(a);
            _triangles.Add(b);
            _triangles.Add(c);
        }

        /// <summary>Reprend une tuile du relief.</summary>
        /// <param name="shift">Déplacement, nul par défaut.</param>
        /// <param name="normal">Remplace la normale du relief.</param>
        internal void AddQuad(
            ReliefMeshPart part, int quad, AtlasTile tile, Point3 shift = default, Point3? normal = null)
        {
            int source = quad * 4;
            int offset = _vertices.Count - source;
            for (int i = source; i < source + 4; i++)
            {
                Point3 position = part.Positions[i];
                _vertices.Add(new DecorVertex(
                    new Point3(position.X + shift.X, position.Y + shift.Y, position.Z + shift.Z),
                    normal ?? part.Normals[i], part.TilePositions[i], tile, part.DepthOffsets[i]));
            }

            for (int i = quad * 6; i < (quad + 1) * 6; i++)
            {
                _triangles.Add(part.Indices[i] + offset);
            }
        }
    }
}
