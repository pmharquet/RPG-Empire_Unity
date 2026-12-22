using System;
using System.Collections.Generic;

namespace RpgEmpire.Domain.Relief
{
    /// <summary>
    /// Hauteurs entières qui violent le moins possible un ensemble de dénivelés souhaités : minimise
    /// Σ poids × écart. C'est le dual d'une circulation de coût minimal, résolue ici exactement par
    /// phases (Dijkstra puis flot bloquant). Même entrée, même résultat.
    /// </summary>
    internal sealed class HeightNetwork
    {
        private readonly int _nodes;
        private readonly List<int> _to = new List<int>();
        private readonly List<int> _capacity = new List<int>();
        private readonly List<int> _cost = new List<int>();
        private readonly int[] _excess;
        private int[] _firstArc;
        private int[] _arcs;

        public HeightNetwork(int nodes)
        {
            _nodes = nodes;
            _excess = new int[nodes];
        }

        /// <summary>
        /// Souhaite height[to] − height[from] = step. Un dépassement coûte weightAbove par unité, un manque
        /// weightBelow.
        /// </summary>
        public void Add(int from, int to, int step, int weightAbove, int weightBelow)
        {
            if (step < 0)
            {
                Add(to, from, -step, weightBelow, weightAbove);
                return;
            }

            // Un arc retour de coût négatif est saturé d'emblée ; le flot déplacé devient un excédent.
            bool saturate = step > 0;
            AddArc(from, to, saturate ? weightAbove + weightBelow : weightAbove, step);
            AddArc(to, from, saturate ? 0 : weightBelow, -step);
            if (saturate)
            {
                _excess[from] += weightBelow;
                _excess[to] -= weightBelow;
            }
        }

        public int[] Solve()
        {
            IndexArcs();
            var heights = new int[_nodes];
            var distance = new int[_nodes];
            var level = new int[_nodes];
            var next = new int[_nodes];
            while (ShortestDistances(heights, distance))
            {
                for (int i = 0; i < _nodes; i++)
                {
                    heights[i] += distance[i];
                }

                while (Levels(heights, level))
                {
                    Array.Copy(_firstArc, next, _nodes);
                    for (int i = 0; i < _nodes; i++)
                    {
                        while (_excess[i] > 0 && Push(i, heights, level, next))
                        {
                        }
                    }
                }
            }

            return heights;
        }

        private void AddArc(int from, int to, int capacity, int cost)
        {
            _to.Add(to);
            _capacity.Add(capacity);
            _cost.Add(cost);
        }

        // L'arc k part de l'extrémité de son jumeau k ^ 1.
        private void IndexArcs()
        {
            _firstArc = new int[_nodes + 1];
            for (int arc = 0; arc < _to.Count; arc++)
            {
                _firstArc[_to[arc ^ 1] + 1]++;
            }

            for (int i = 0; i < _nodes; i++)
            {
                _firstArc[i + 1] += _firstArc[i];
            }

            _arcs = new int[_to.Count];
            var cursor = (int[])_firstArc.Clone();
            for (int arc = 0; arc < _to.Count; arc++)
            {
                _arcs[cursor[_to[arc ^ 1]]++] = arc;
            }
        }

        private int ReducedCost(int from, int arc, int[] heights) => _cost[arc] + heights[from] - heights[_to[arc]];

        /// <summary>Distances depuis les excédents, bornées à celle du déficit le plus proche. Faux s'il n'en reste pas.</summary>
        private bool ShortestDistances(int[] heights, int[] distance)
        {
            // Les coûts sont de petits entiers : une file par distance remplace le tas.
            var buckets = new SortedDictionary<int, Queue<int>>();
            void Enqueue(int node, int at)
            {
                distance[node] = at;
                if (!buckets.TryGetValue(at, out Queue<int> bucket))
                {
                    buckets[at] = bucket = new Queue<int>();
                }

                bucket.Enqueue(node);
            }

            for (int i = 0; i < _nodes; i++)
            {
                distance[i] = int.MaxValue;
                if (_excess[i] > 0)
                {
                    Enqueue(i, 0);
                }
            }

            int limit = -1;
            while (limit < 0 && buckets.Count > 0)
            {
                int current = First(buckets);
                Queue<int> bucket = buckets[current];
                while (bucket.Count > 0)
                {
                    int node = bucket.Dequeue();
                    if (distance[node] != current)
                    {
                        continue;
                    }

                    if (_excess[node] < 0)
                    {
                        limit = current;
                    }

                    for (int i = _firstArc[node]; i < _firstArc[node + 1]; i++)
                    {
                        int arc = _arcs[i];
                        if (_capacity[arc] > 0)
                        {
                            int candidate = current + ReducedCost(node, arc, heights);
                            if (candidate < distance[_to[arc]])
                            {
                                Enqueue(_to[arc], candidate);
                            }
                        }
                    }
                }

                buckets.Remove(current);
            }

            for (int i = 0; i < _nodes; i++)
            {
                distance[i] = limit < 0 ? 0 : Math.Min(distance[i], limit);
            }

            return limit >= 0;
        }

        private static int First(SortedDictionary<int, Queue<int>> buckets)
        {
            foreach (int key in buckets.Keys)
            {
                return key;
            }

            throw new InvalidOperationException();
        }

        private bool Levels(int[] heights, int[] level)
        {
            var queue = new Queue<int>();
            for (int i = 0; i < _nodes; i++)
            {
                level[i] = -1;
                if (_excess[i] > 0)
                {
                    level[i] = 0;
                    queue.Enqueue(i);
                }
            }

            bool reached = false;
            while (queue.Count > 0)
            {
                int node = queue.Dequeue();
                reached |= _excess[node] < 0;
                for (int i = _firstArc[node]; i < _firstArc[node + 1]; i++)
                {
                    int arc = _arcs[i];
                    int to = _to[arc];
                    if (_capacity[arc] > 0 && level[to] < 0 && ReducedCost(node, arc, heights) == 0)
                    {
                        level[to] = level[node] + 1;
                        queue.Enqueue(to);
                    }
                }
            }

            return reached;
        }

        // Parcours en profondeur sans récursion : les chemins dépassent mille cases.
        private bool Push(int source, int[] heights, int[] level, int[] next)
        {
            var path = new List<int>();
            int node = source;
            while (_excess[node] >= 0)
            {
                bool advanced = false;
                for (; next[node] < _firstArc[node + 1]; next[node]++)
                {
                    int arc = _arcs[next[node]];
                    if (_capacity[arc] > 0 && level[_to[arc]] == level[node] + 1
                        && ReducedCost(node, arc, heights) == 0)
                    {
                        path.Add(arc);
                        node = _to[arc];
                        advanced = true;
                        break;
                    }
                }

                if (advanced)
                {
                    continue;
                }

                if (path.Count == 0)
                {
                    return false;
                }

                node = _to[path[path.Count - 1] ^ 1];
                path.RemoveAt(path.Count - 1);
                next[node]++;
            }

            int amount = Math.Min(_excess[source], -_excess[node]);
            foreach (int arc in path)
            {
                amount = Math.Min(amount, _capacity[arc]);
            }

            foreach (int arc in path)
            {
                _capacity[arc] -= amount;
                _capacity[arc ^ 1] += amount;
            }

            _excess[source] -= amount;
            _excess[node] += amount;
            return true;
        }
    }
}
