using System;
using RpgEmpire.Domain.World;

namespace RpgEmpire.Domain.Monsters
{
    /// <summary>
    /// A* en quatre directions dans une fenêtre centrée sur le départ. Les tampons sont alloués une fois :
    /// une instance se partage entre tous les monstres, sur un seul fil d'exécution.
    /// </summary>
    public sealed class PathFinder
    {
        private const int Blocked = -1;
        private const int NoParent = -1;

        private readonly int _radius;
        private readonly int _side;

        // Une case n'est valide que si son tampon porte le numéro de la recherche en cours : rien à effacer.
        private readonly int[] _stamp;
        private readonly int[] _cost;
        private readonly int[] _parent;
        private readonly bool[] _closed;
        private readonly int[] _corners;

        // Tas binaire. Priorité : estimation totale, puis distance restante.
        private readonly long[] _heap;
        private int _heapCount;
        private int _search;

        public PathFinder(IWalkabilityGrid grid, int radius = 16)
        {
            if (radius < 1 || radius > 100)
            {
                throw new ArgumentOutOfRangeException(nameof(radius));
            }

            Grid = grid;
            _radius = radius;
            _side = (2 * radius) + 1;
            int size = _side * _side;
            _stamp = new int[size];
            _cost = new int[size];
            _parent = new int[size];
            _closed = new bool[size];
            _corners = new int[size];
            _heap = new long[(4 * size) + 1];
        }

        public IWalkabilityGrid Grid { get; }

        /// <summary>Nœuds développés par la dernière recherche.</summary>
        public int LastExpandedNodes { get; private set; }

        /// <summary>
        /// Remplit <paramref name="path"/> d'un plus court chemin entre les tuiles contenant les deux positions.
        /// La tuile de départ est admise même bloquée, pour pouvoir en sortir.
        /// </summary>
        /// <param name="areaCenter">Centre du disque dont le chemin ne sort pas.</param>
        /// <param name="areaRadius">Rayon de ce disque ; infini par défaut.</param>
        public PathResult Find(
            TileVector from, TileVector to, Footprint footprint, int nodeBudget, TilePath path,
            TileVector areaCenter = default, float areaRadius = float.PositiveInfinity)
        {
            path.Clear();
            BeginSearch();

            int startX = Footprint.TileOf(from.X);
            int startY = Footprint.TileOf(from.Y);
            int originX = startX - _radius;
            int originY = startY - _radius;
            int goalX = Footprint.TileOf(to.X) - originX;
            int goalY = Footprint.TileOf(to.Y) - originY;
            bool goalFits = Fits(goalX, goalY);

            int start = (_radius * _side) + _radius;
            _stamp[start] = _search;
            _cost[start] = 0;
            _parent[start] = NoParent;
            _closed[start] = false;
            int best = start;
            int bestDistance = Distance(_radius, _radius, goalX, goalY);
            Push(bestDistance, bestDistance, start);

            bool reached = false;
            while (_heapCount > 0)
            {
                int node = Pop();
                if (_closed[node])
                {
                    continue;
                }

                _closed[node] = true;
                int x = node % _side;
                int y = node / _side;
                int distance = Distance(x, y, goalX, goalY);
                if (distance < bestDistance)
                {
                    best = node;
                    bestDistance = distance;
                }

                if (distance == 0)
                {
                    reached = true;
                    break;
                }

                // But bloqué (joueur collé à un obstacle) : une tuile voisine suffit, inutile d'épuiser le budget.
                if ((distance == 1 && !goalFits) || LastExpandedNodes >= nodeBudget)
                {
                    break;
                }

                LastExpandedNodes++;
                int cost = _cost[node] + 1;
                Visit(x + 1, y, node, cost);
                Visit(x - 1, y, node, cost);
                Visit(x, y + 1, node, cost);
                Visit(x, y - 1, node, cost);
            }

            if (best == start && !reached)
            {
                return PathResult.None;
            }

            WritePath(best, originX, originY, path);
            return reached ? PathResult.Complete : PathResult.Partial;

            bool Fits(int x, int y) =>
                areaCenter.DistanceTo(Footprint.CenterOf(x + originX, y + originY)) <= areaRadius
                && footprint.FitsTile(Grid, x + originX, y + originY);

            void Visit(int x, int y, int parent, int cost)
            {
                if (x < 0 || y < 0 || x >= _side || y >= _side)
                {
                    return;
                }

                int node = (y * _side) + x;
                if (_stamp[node] != _search)
                {
                    _stamp[node] = _search;
                    _closed[node] = false;
                    _cost[node] = Fits(x, y) ? int.MaxValue : Blocked;
                }

                if (cost < _cost[node])
                {
                    _cost[node] = cost;
                    _parent[node] = parent;
                    int remaining = Distance(x, y, goalX, goalY);
                    Push(cost + remaining, remaining, node);
                }
            }
        }

        // Distance de Manhattan : jamais supérieure au coût réel en quatre directions, donc admissible.
        private static int Distance(int x, int y, int goalX, int goalY) => Math.Abs(goalX - x) + Math.Abs(goalY - y);

        private void BeginSearch()
        {
            if (_search == int.MaxValue)
            {
                Array.Clear(_stamp, 0, _stamp.Length);
                _search = 0;
            }

            _search++;
            _heapCount = 0;
            LastExpandedNodes = 0;
        }

        private void WritePath(int end, int originX, int originY, TilePath path)
        {
            int count = 0;
            int previousStep = 0;
            for (int node = end; node != NoParent; node = _parent[node])
            {
                int step = _parent[node] == NoParent ? 0 : node - _parent[node];
                if (node == end || step != previousStep)
                {
                    _corners[count++] = node;
                }

                previousStep = step;
            }

            bool hasRoom = true;
            for (int i = count - 1; i >= 0 && hasRoom; i--)
            {
                int node = _corners[i];
                hasRoom = path.TryAdd(Footprint.CenterOf((node % _side) + originX, (node / _side) + originY));
            }
        }

        private void Push(int total, int remaining, int node)
        {
            long entry = ((long)total << 40) | ((long)Math.Min(remaining, 0xFFFFF) << 20) | (uint)node;
            int index = _heapCount++;
            while (index > 0)
            {
                int parent = (index - 1) / 2;
                if (_heap[parent] <= entry)
                {
                    break;
                }

                _heap[index] = _heap[parent];
                index = parent;
            }

            _heap[index] = entry;
        }

        private int Pop()
        {
            long top = _heap[0];
            long last = _heap[--_heapCount];
            int index = 0;
            while (true)
            {
                int child = (2 * index) + 1;
                if (child >= _heapCount)
                {
                    break;
                }

                if (child + 1 < _heapCount && _heap[child + 1] < _heap[child])
                {
                    child++;
                }

                if (_heap[child] >= last)
                {
                    break;
                }

                _heap[index] = _heap[child];
                index = child;
            }

            _heap[index] = last;
            return (int)(top & 0xFFFFF);
        }
    }
}
