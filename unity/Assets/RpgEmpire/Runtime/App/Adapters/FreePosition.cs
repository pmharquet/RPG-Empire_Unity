using System;
using System.Collections.Generic;
using RpgEmpire.Domain.Save;
using RpgEmpire.Domain.World;
using RpgEmpire.Runtime.Player;

namespace RpgEmpire.Runtime.App.Adapters
{
    /// <summary>
    /// Sort d'un obstacle un joueur chargé : sauvegarde modifiée à la main, ou carte corrigée depuis. Laissé dans un
    /// mur, il traverserait tout jusqu'à en sortir.
    /// </summary>
    public static class FreePosition
    {
        // 12 px : un passage d'une tuile, le plus étroit de la carte, laisse 18 px de jeu au joueur.
        private const float Step = 0.25f;
        private const int Size = (int)(SaveValidator.MapSizeInTiles / Step);

        private static readonly (int Column, int Row)[] Neighbours = { (1, 0), (-1, 0), (0, 1), (0, -1) };

        private enum Access : byte
        {
            Unknown,
            Pending,
            Open,
            Closed
        }

        /// <param name="feet">Pieds du joueur dans la sauvegarde.</param>
        /// <param name="port">Point d'apparition.</param>
        /// <param name="obstacles">Obstacles et bords de la carte.</param>
        /// <returns>
        /// <paramref name="feet"/> au bit près si la place est libre. Sinon, à 12 px près, le point le plus proche
        /// d'où l'on rejoint le Port à pied : un recoin fermé piégerait le joueur. À défaut, le Port.
        /// </returns>
        public static TileVector Nearest(TileVector feet, TileVector port, IPlayerObstacles obstacles)
        {
            if (!obstacles.IsBlocked(PlayerBody.At(feet)))
            {
                return feet;
            }

            bool isFinite = float.IsFinite(feet.X) && float.IsFinite(feet.Y);
            return isFinite && !obstacles.IsBlocked(PlayerBody.At(port))
                ? new Search(port, obstacles).NearestTo(feet)
                : port;
        }

        /// <summary>Points espacés d'un pas, alignés sur le Port.</summary>
        private sealed class Search
        {
            private readonly TileVector _port;
            private readonly IPlayerObstacles _obstacles;
            private readonly TileVector _origin;
            private readonly int _portColumn;
            private readonly int _portRow;
            private readonly Access[] _access = new Access[Size * Size];

            // Points à visiter, rangés par nombre de pas jusqu'au Port, sans compter les obstacles.
            private readonly Stack<int>[] _pending = new Stack<int>[2 * Size];

            public Search(TileVector port, IPlayerObstacles obstacles)
            {
                _port = port;
                _obstacles = obstacles;
                _origin = new TileVector(port.X % Step, port.Y % Step);
                _portColumn = (int)(port.X / Step);
                _portRow = (int)(port.Y / Step);
                _access[IndexOf(_portColumn, _portRow)] = Access.Open;
                for (int i = 0; i < _pending.Length; i++)
                {
                    _pending[i] = new Stack<int>();
                }
            }

            public TileVector NearestTo(TileVector feet)
            {
                feet = new TileVector(
                    Math.Clamp(feet.X, 0f, SaveValidator.MapSizeInTiles),
                    Math.Clamp(feet.Y, 0f, SaveValidator.MapSizeInTiles));
                int centerColumn = Math.Min((int)((feet.X - _origin.X) / Step), Size - 1);
                int centerRow = Math.Min((int)((feet.Y - _origin.Y) / Step), Size - 1);
                TileVector nearest = _port;
                float nearestDistance = (_port - feet).Length;

                // Carrés de plus en plus grands autour des pieds : aucun point du carré n n'est à moins de n - 1 pas.
                for (int ring = 0; (ring - 1) * Step < nearestDistance; ring++)
                {
                    for (int row = centerRow - ring; row <= centerRow + ring; row++)
                    {
                        // Les côtés haut et bas en entier, puis les deux extrémités de chaque ligne.
                        bool isEdge = Math.Abs(row - centerRow) == ring;
                        for (int column = centerColumn - ring; column <= centerColumn + ring; column += isEdge ? 1 : 2 * ring)
                        {
                            if (!IsOnMap(column, row))
                            {
                                continue;
                            }

                            TileVector position = PositionAt(column, row);
                            float distance = (position - feet).Length;
                            if (distance < nearestDistance && IsReachable(column, row))
                            {
                                nearest = position;
                                nearestDistance = distance;
                            }
                        }
                    }
                }

                return nearest;
            }

            private bool IsReachable(int column, int row)
            {
                int index = IndexOf(column, row);
                if (_access[index] == Access.Unknown)
                {
                    if (_obstacles.IsBlocked(PlayerBody.At(PositionAt(column, row))))
                    {
                        _access[index] = Access.Closed;
                    }
                    else
                    {
                        Explore(index);
                    }
                }

                return _access[index] == Access.Open;
            }

            /// <summary>
            /// Cherche le Port de proche en proche, au plus près de lui d'abord. Tous les points visités communiquent :
            /// ils partagent le résultat, et une zone fermée n'est parcourue qu'une fois.
            /// </summary>
            private void Explore(int start)
            {
                var visited = new List<int>();
                Visit(start, visited);
                bool isOpen = false;
                int distance = DistanceToPort(start);
                while (!isOpen && distance < _pending.Length)
                {
                    if (_pending[distance].Count == 0)
                    {
                        distance++;
                        continue;
                    }

                    int index = _pending[distance].Pop();
                    int column = index % Size;
                    int row = index / Size;
                    foreach ((int columnStep, int rowStep) in Neighbours)
                    {
                        int nextColumn = column + columnStep;
                        int nextRow = row + rowStep;
                        if (!IsOnMap(nextColumn, nextRow))
                        {
                            continue;
                        }

                        int next = IndexOf(nextColumn, nextRow);
                        Access access = _access[next];
                        if (access == Access.Pending || access == Access.Closed
                            || _obstacles.IsBlocked(Sweep(PositionAt(column, row), PositionAt(nextColumn, nextRow))))
                        {
                            continue;
                        }

                        if (access == Access.Open)
                        {
                            isOpen = true;
                            break;
                        }

                        Visit(next, visited);
                        distance = Math.Min(distance, DistanceToPort(next));
                    }
                }

                foreach (int index in visited)
                {
                    _access[index] = isOpen ? Access.Open : Access.Closed;
                    _pending[DistanceToPort(index)].Clear();
                }
            }

            private void Visit(int index, List<int> visited)
            {
                _access[index] = Access.Pending;
                visited.Add(index);
                _pending[DistanceToPort(index)].Push(index);
            }

            private int DistanceToPort(int index) =>
                Math.Abs((index % Size) - _portColumn) + Math.Abs((index / Size) - _portRow);

            private TileVector PositionAt(int column, int row) =>
                new TileVector(_origin.X + (column * Step), _origin.Y + (row * Step));

            private static int IndexOf(int column, int row) => (row * Size) + column;

            private static bool IsOnMap(int column, int row) => column >= 0 && column < Size && row >= 0 && row < Size;

            /// <summary>Surface balayée par le joueur : tester l'arrivée seule laisserait passer un mur mince.</summary>
            private static TileRect Sweep(TileVector from, TileVector to)
            {
                TileRect start = PlayerBody.At(from);
                TileRect end = PlayerBody.At(to);
                return TileRect.FromBounds(
                    Math.Min(start.MinX, end.MinX),
                    Math.Min(start.MinL, end.MinL),
                    Math.Max(start.MaxX, end.MaxX),
                    Math.Max(start.MaxL, end.MaxL));
            }
        }
    }
}
