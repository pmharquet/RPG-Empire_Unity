using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using RpgEmpire.Domain.Common;

namespace RpgEmpire.Tests.PlayMode.Journeys
{
    public sealed partial class Pilot
    {
        // Un monstre erre à 5 tuiles de son apparition et voit à 6,25 : au-delà, un voisin ne se mêle pas du duel.
        private const float DuelRadius = 12f;

        // Un voisin de moins vaut un détour de 15 tuiles.
        private const float CompanionCost = 15f;
        private const float RoomRadius = 5f;
        private const float ElbowRoom = 1.5f;
        private const int MaxTaunts = 4;
        private const float TauntSeconds = 4f;

        // Plus large que l'élan d'une image au pas, plus étroit que le corps d'un monstre.
        private const float LineTolerance = 0.15f;

        /// <summary>
        /// Tue les voisins d'un monstre de ce type jusqu'à ce qu'il soit seul. Un coup large peut le tuer aussi : le
        /// choix est refait après chaque combat.
        /// </summary>
        /// <param name="type">Type du monstre à garder.</param>
        /// <param name="report">Reçoit l'indice du monstre gardé, intact.</param>
        public IEnumerator IsolateOne(string type, Action<int> report)
        {
            int deaths = Deaths;
            while (true)
            {
                int kept = FindLeastSurrounded(type);
                Check(kept >= 0, $"un {type} intact près d'un endroit dégagé");
                MapPosition lair = View.Monsters[kept].Spawn;
                int companion = FindNearest(monster => IsCompanion(monster, lair));
                if (companion < 0)
                {
                    report(kept);
                    yield break;
                }

                yield return Defeat(companion, 2);
                CheckEqual(deaths, Deaths, $"morts en isolant un {type}");
            }
        }

        /// <summary>Attire ce monstre, sans le frapper, là où rien ne gêne un pas de côté.</summary>
        public IEnumerator Provoke(int monster)
        {
            MapPosition lair = View.Monsters[monster].Spawn;
            string type = View.Monsters[monster].Type;
            for (int i = 0; i < MaxTaunts; i++)
            {
                // Il erre : l'endroit dégagé peut être hors de sa vue au premier essai.
                yield return WalkTo($"un {type} seul", View.Monsters[monster].Center, RoomRadius);
                yield return WalkUntil(
                    "un endroit dégagé", position => position.DistanceTo(lair) < RoomRadius && HasElbowRoom(position));
                int end = Frame + (int)(TauntSeconds * FramesPerSecond);
                while (Frame < end)
                {
                    if (View.Monsters[monster].Center.DistanceTo(View.Player.Position) < 2f)
                    {
                        yield break;
                    }

                    yield return null;
                }
            }

            throw new JourneyFailure($"Le {type} ne poursuit pas le joueur en {MaxTaunts} approches");
        }

        /// <summary>
        /// Se place, au pas, bien en face d'un monstre arrêté au contact : il est alors franchement d'un seul côté.
        /// </summary>
        public IEnumerator LineUpWith(int monster)
        {
            int end = Frame + (2 * FramesPerSecond);
            while (true)
            {
                Offset offset = OffsetTo(monster);
                float drift = offset.IsBeside ? offset.Y : offset.X;
                if (Math.Abs(drift) <= LineTolerance)
                {
                    break;
                }

                Check(Frame < end, $"aligné avec le {View.Monsters[monster].Type} en 2 s");
                Steer(offset.IsBeside ? 0 : Math.Sign(drift), offset.IsBeside ? Math.Sign(drift) : 0, false);
                yield return null;
            }

            StopWalking();
            yield return null;
        }

        /// <summary>Côté du joueur où se trouve ce monstre.</summary>
        public LookDirection SideOf(int monster)
        {
            Offset offset = OffsetTo(monster);
            if (offset.IsBeside)
            {
                return offset.X > 0f ? LookDirection.Right : LookDirection.Left;
            }

            return offset.Y > 0f ? LookDirection.Up : LookDirection.Down;
        }

        /// <summary>Indice du monstre intact de ce type le plus proche et le moins entouré, ou -1.</summary>
        private int FindLeastSurrounded(string type)
        {
            IReadOnlyList<MonsterView> monsters = View.Monsters;
            MapPosition here = View.Player.Position;
            int best = -1;
            float bestScore = float.PositiveInfinity;
            for (int i = 0; i < monsters.Count; i++)
            {
                MonsterView candidate = monsters[i];
                if (candidate.Type != type || candidate.Health < candidate.MaxHealth)
                {
                    continue;
                }

                int companions = monsters.Count(
                    monster => monster.IsAlive && IsCompanion(monster, candidate.Spawn));
                float score = candidate.Spawn.DistanceTo(here) + (CompanionCost * companions);
                if (score < bestScore && HasElbowRoomNear(candidate.Spawn))
                {
                    best = i;
                    bestScore = score;
                }
            }

            return best;
        }

        private static bool IsCompanion(MonsterView monster, MapPosition lair)
        {
            float distance = monster.Spawn.DistanceTo(lair);
            return monster.IsHostile && distance > 0f && distance < DuelRadius;
        }

        private bool HasElbowRoomNear(MapPosition lair)
        {
            for (float x = -RoomRadius; x <= RoomRadius; x += 0.5f)
            {
                for (float y = -RoomRadius; y <= RoomRadius; y += 0.5f)
                {
                    var position = new MapPosition(lair.X + x, lair.Row + y);
                    if (position.DistanceTo(lair) < RoomRadius && HasElbowRoom(position))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        private bool HasElbowRoom(MapPosition position)
        {
            return IsOpen(position, new MapPosition(position.X + ElbowRoom, position.Row))
                && IsOpen(position, new MapPosition(position.X - ElbowRoom, position.Row))
                && IsOpen(position, new MapPosition(position.X, position.Row + ElbowRoom))
                && IsOpen(position, new MapPosition(position.X, position.Row - ElbowRoom));
        }

        private Offset OffsetTo(int monster)
        {
            var player = View.Player.Box;
            var target = View.Monsters[monster].Box;
            double x = target.Center.X - player.Center.X;
            double y = target.Center.L - player.Center.L;
            double gapX = Math.Abs(x) - ((target.Width + player.Width) / 2);
            double gapY = Math.Abs(y) - ((target.Depth + player.Depth) / 2);
            return new Offset((float)x, (float)y, gapX >= gapY);
        }

        /// <summary>Écart du centre du joueur à celui d'un monstre.</summary>
        private readonly struct Offset
        {
            public Offset(float x, float y, bool isBeside)
            {
                X = x;
                Y = y;
                IsBeside = isBeside;
            }

            public float X { get; }

            public float Y { get; }

            /// <summary>Vrai si le monstre est à gauche ou à droite, faux s'il est au-dessus ou au-dessous.</summary>
            public bool IsBeside { get; }
        }
    }
}
