using System;
using System.Collections.Generic;
using RpgEmpire.Domain.Combat;
using RpgEmpire.Domain.World;

namespace RpgEmpire.Runtime.Player
{
    /// <summary>
    /// Déplacement avec collisions, X puis Y, ce qui fait glisser le long des murs. En diagonale contre un angle ou un
    /// arbre, où les deux axes se bloquent ensemble, le joueur le contourne au lieu de s'arrêter. Un pas de simulation
    /// (5 px en course) est plus court que l'emprise du joueur : aucun obstacle ne peut être sauté.
    /// </summary>
    public static class PlayerMotion
    {
        // Un contact au 1/256 du pas : bien en dessous du pixel.
        private const int ContactIterations = 8;

        // En tuiles : au-dessus des arrondis d'une position, très en dessous du pixel.
        private const float MinimumLeft = 1e-4f;

        // Part de l'avance que le recul doit laisser au joueur.
        private const float MinimumProgress = 0.02f;

        public static TileVector Move(
            TileVector position,
            TileVector displacement,
            IPlayerObstacles obstacles,
            IReadOnlyList<ArrowTarget> monsters)
        {
            // Une position de départ dans un mur (sauvegarde d'une autre carte) ne doit pas être un piège.
            bool ignoreObstacles = obstacles.IsBlocked(PlayerBody.At(position));
            IPlayerObstacles? walls = ignoreObstacles ? null : obstacles;
            TileVector wanted = position + displacement;
            position = MoveAlong(position, new TileVector(displacement.X, 0f), walls, monsters);
            position = MoveAlong(position, new TileVector(0f, displacement.Y), walls, monsters);

            TileVector left = wanted - position;
            return Math.Abs(left.X) > MinimumLeft && Math.Abs(left.Y) > MinimumLeft
                ? MoveAround(position, displacement, left, walls, monsters)
                : position;
        }

        /// <summary>
        /// Les deux axes sont bloqués : l'un finit son pas, l'autre recule juste assez pour le laisser passer. Le recul ne
        /// dépasse pas un pas, donc le joueur ne va jamais plus vite qu'en terrain libre. Dans un coin rentrant, aucun
        /// recul ne suffit et le joueur reste sur place. Face à une pente, le recul annulerait l'avance : le joueur s'arrête
        /// aussi, au lieu de partir de côté.
        /// </summary>
        private static TileVector MoveAround(
            TileVector start, TileVector displacement, TileVector left, IPlayerObstacles? walls,
            IReadOnlyList<ArrowTarget> monsters)
        {
            var alongY = new TileVector(0f, left.Y);
            var backX = new TileVector(-displacement.X, 0f);
            float retreatX = SmallestRetreat(start, alongY, backX, displacement, walls, monsters);

            var alongX = new TileVector(left.X, 0f);
            var backY = new TileVector(0f, -displacement.Y);
            float retreatY = SmallestRetreat(start, alongX, backY, displacement, walls, monsters);

            if (retreatX > 1f && retreatY > 1f)
            {
                return start;
            }

            return retreatX <= retreatY ? start + alongY + (backX * retreatX) : start + alongX + (backY * retreatY);
        }

        /// <returns>
        /// Part du recul qui libère l'avance, entre 0 et 1, ou l'infini si le recul entier ne suffit pas ou s'il annule
        /// l'avance dans la direction voulue.
        /// </returns>
        private static float SmallestRetreat(
            TileVector start, TileVector advance, TileVector retreat, TileVector wanted, IPlayerObstacles? walls,
            IReadOnlyList<ArrowTarget> monsters)
        {
            if (IsBlocked(start, start + advance + retreat, walls, monsters))
            {
                return float.PositiveInfinity;
            }

            float blocked = 0f;
            float free = 1f;
            for (int i = 0; i < ContactIterations; i++)
            {
                float middle = (blocked + free) / 2f;
                if (IsBlocked(start, start + advance + (retreat * middle), walls, monsters))
                {
                    blocked = middle;
                }
                else
                {
                    free = middle;
                }
            }

            float progress = TileVector.Dot(advance + (retreat * free), wanted);
            return progress > MinimumProgress * TileVector.Dot(advance, wanted) ? free : float.PositiveInfinity;
        }

        private static TileVector MoveAlong(
            TileVector start, TileVector move, IPlayerObstacles? walls, IReadOnlyList<ArrowTarget> monsters)
        {
            if (move.Equals(TileVector.Zero))
            {
                return start;
            }

            if (!IsBlocked(start, start + move, walls, monsters))
            {
                return start + move;
            }

            float free = 0f;
            float blocked = 1f;
            for (int i = 0; i < ContactIterations; i++)
            {
                float middle = (free + blocked) / 2f;
                if (IsBlocked(start, start + (move * middle), walls, monsters))
                {
                    blocked = middle;
                }
                else
                {
                    free = middle;
                }
            }

            return free > 0f ? start + (move * free) : start;
        }

        private static bool IsBlocked(
            TileVector start, TileVector end, IPlayerObstacles? walls, IReadOnlyList<ArrowTarget> monsters)
        {
            TileRect body = PlayerBody.At(end);
            if (walls != null && walls.IsBlocked(body))
            {
                return true;
            }

            TileVector startCenter = PlayerBody.At(start).Center;
            for (int i = 0; i < monsters.Count; i++)
            {
                TileRect monster = monsters[i].Bounds;

                // Un monstre peut venir recouvrir le joueur : s'en éloigner reste toujours permis.
                if (body.Overlaps(monster) && Approaches(startCenter, body.Center, monster.Center))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Vrai si le déplacement rapproche de la cible sur au moins un axe.</summary>
        private static bool Approaches(TileVector start, TileVector end, TileVector target) =>
            Math.Abs(end.X - target.X) < Math.Abs(start.X - target.X)
            || Math.Abs(end.Y - target.Y) < Math.Abs(start.Y - target.Y);
    }
}
