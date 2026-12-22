using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using RpgEmpire.Domain.Common;

namespace RpgEmpire.Tests.PlayMode.Journeys
{
    /// <summary>
    /// Un gobelin seul frappe de tous les côtés (BUG-04), à sa cadence (BUG-05), jusqu'à la mort et la réapparition
    /// au Port.
    /// </summary>
    public static class DeathAndRespawn
    {
        private const float GoblinCooldown = 2f;
        private const float OneFrame = 1f / Pilot.FramesPerSecond;
        private const float LoneRadius = 12f;
        private const float RunLength = 3f;
        private const float ClearingRadius = 5f;

        public static IEnumerator Run(Pilot pilot)
        {
            yield return Opening.StartNewGame(pilot);
            yield return IsolateGoblin(pilot);
            int goblin = FindGoblinInTheOpen(pilot);
            MapPosition lair = pilot.View.Monsters[goblin].Spawn;
            yield return pilot.WalkTo("un gobelin seul", pilot.View.Monsters[goblin].Center, 5f);
            yield return pilot.WalkUntil("une clairière", position => IsClearing(pilot, position, lair));
            yield return pilot.WaitUntil(
                "poursuite du gobelin",
                () => pilot.View.Monsters[goblin].Center.DistanceTo(pilot.View.Player.Position) < 2f, 10f);

            pilot.HealBelow = 0;
            var hits = new List<int>();
            int health = pilot.View.Player.Health;
            Action watch = () =>
            {
                if (pilot.View.Player.Health < health)
                {
                    hits.Add(pilot.Frame);
                }

                health = pilot.View.Player.Health;
            };
            pilot.FrameEnded += watch;

            // En carré : le gobelin barre le chemin du retour.
            foreach (LookDirection flight in new[]
            {
                LookDirection.Right, LookDirection.Up, LookDirection.Left, LookDirection.Down
            })
            {
                yield return TakeHitFromBehind(pilot, goblin, flight, hits);
            }

            pilot.Note("attend la mort");
            pilot.StopWalking();
            IReadOnlyDictionary<string, string> before = GameReport.Capture(pilot.View);
            yield return pilot.WaitUntil("mort du joueur", () => pilot.Deaths == 1, 40f);
            pilot.FrameEnded -= watch;

            for (int i = 1; i < hits.Count; i++)
            {
                float interval = (hits[i] - hits[i - 1]) / (float)Pilot.FramesPerSecond;
                Pilot.Check(
                    interval >= GoblinCooldown - (2f * OneFrame), $"un coup toutes les 2 s au plus, pas {interval:0.00} s");
            }

            yield return pilot.WaitForScreen(ScreenKind.Playing);
            PlayerView player = pilot.View.Player;
            Pilot.Check(player.Position.DistanceTo(Opening.Port) < 0.6f, $"réapparition au Port, pas en {player.Position}");
            Pilot.CheckEqual(player.MaxHealth, player.Health, "PV après la réapparition");
            foreach (KeyValuePair<string, string> entry in GameReport.Capture(pilot.View))
            {
                if (entry.Key.StartsWith("objet", StringComparison.Ordinal)
                    || entry.Key.StartsWith("quête", StringComparison.Ordinal))
                {
                    Pilot.CheckEqual(before[entry.Key], entry.Value, $"{entry.Key} après la mort");
                }
            }

            MonsterView killer = pilot.View.Monsters[goblin];
            Pilot.CheckEqual(killer.MaxHealth, killer.Health, "PV du gobelin après la mort du joueur");
        }

        /// <summary>
        /// Tue les voisins du gobelin retenu jusqu'à ce qu'il soit seul. Un coup large peut le tuer aussi : le choix
        /// est refait après chaque combat.
        /// </summary>
        private static IEnumerator IsolateGoblin(Pilot pilot)
        {
            while (true)
            {
                int goblin = FindGoblinInTheOpen(pilot);
                MapPosition lair = pilot.View.Monsters[goblin].Spawn;
                int companion = pilot.FindNearest(monster => IsCompanion(monster, lair));
                if (companion < 0)
                {
                    yield break;
                }

                yield return pilot.Defeat(companion, 2);
                Pilot.CheckEqual(0, pilot.Deaths, "morts avant la mesure");
            }
        }

        /// <summary>Le gobelin qui a le moins de voisins, parmi ceux qui vivent près d'une clairière.</summary>
        private static int FindGoblinInTheOpen(Pilot pilot)
        {
            IReadOnlyList<MonsterView> monsters = pilot.View.Monsters;
            int best = -1;
            float bestScore = float.PositiveInfinity;
            for (int i = 0; i < monsters.Count; i++)
            {
                MonsterView goblin = monsters[i];
                if (!goblin.IsAlive || goblin.Type != "goblin")
                {
                    continue;
                }

                // Un voisin de moins vaut un détour de 15 tuiles.
                float score = goblin.Spawn.DistanceTo(pilot.View.Player.Position)
                    + (15f * monsters.Count(monster => monster.IsAlive && IsCompanion(monster, goblin.Spawn)));
                if (score < bestScore && HasClearing(pilot, goblin.Spawn))
                {
                    best = i;
                    bestScore = score;
                }
            }

            Pilot.Check(best >= 0, "un gobelin vivant près d'une clairière");
            return best;
        }

        private static bool IsCompanion(MonsterView monster, MapPosition lair)
        {
            float distance = monster.Spawn.DistanceTo(lair);
            return monster.IsHostile && distance > 0f && distance < LoneRadius;
        }

        private static bool HasClearing(Pilot pilot, MapPosition lair)
        {
            for (float x = -ClearingRadius; x <= ClearingRadius; x += 0.5f)
            {
                for (float y = -ClearingRadius; y <= ClearingRadius; y += 0.5f)
                {
                    if (IsClearing(pilot, new MapPosition(lair.X + x, lair.Row + y), lair))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        /// <summary>Fuit d'un trait : le gobelin rattrape le joueur par l'autre côté et doit l'atteindre.</summary>
        private static IEnumerator TakeHitFromBehind(Pilot pilot, int goblin, LookDirection flight, List<int> hits)
        {
            pilot.Note($"fuit vers {flight}");
            MapPosition start = pilot.View.Player.Position;
            pilot.Hold(pilot.Controls.Run, true);
            pilot.Hold(pilot.Controls.Towards(flight), true);
            yield return pilot.WaitUntil(
                "quelques pas de fuite", () => pilot.View.Player.Position.DistanceTo(start) >= RunLength, 2f);
            pilot.StopWalking();

            int before = hits.Count;
            yield return pilot.WaitUntil($"coup reçu en fuyant vers {flight}", () => hits.Count > before, 10f);
            LookDirection side = SideOf(pilot.View.Player.Position, pilot.View.Monsters[goblin].Center);
            Pilot.CheckEqual(Opposite(flight), side, "côté d'où vient le coup");
        }

        private static bool IsClearing(Pilot pilot, MapPosition position, MapPosition lair)
        {
            const float Side = RunLength + 0.7f;
            var right = new MapPosition(position.X + Side, position.Row);
            var corner = new MapPosition(position.X + Side, position.Row + Side);
            var top = new MapPosition(position.X, position.Row + Side);
            return position.DistanceTo(lair) < ClearingRadius
                && pilot.IsOpen(position, right)
                && pilot.IsOpen(right, corner)
                && pilot.IsOpen(corner, top)
                && pilot.IsOpen(top, position);
        }

        private static LookDirection SideOf(MapPosition player, MapPosition monster)
        {
            float dx = monster.X - player.X;
            float dy = monster.Row - player.Row;
            if (Math.Abs(dx) > Math.Abs(dy))
            {
                return dx > 0f ? LookDirection.Right : LookDirection.Left;
            }

            return dy > 0f ? LookDirection.Up : LookDirection.Down;
        }

        private static LookDirection Opposite(LookDirection direction)
        {
            switch (direction)
            {
                case LookDirection.Up: return LookDirection.Down;
                case LookDirection.Down: return LookDirection.Up;
                case LookDirection.Left: return LookDirection.Right;
                default: return LookDirection.Left;
            }
        }
    }
}
