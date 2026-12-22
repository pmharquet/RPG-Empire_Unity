using System;
using System.Collections.Generic;
using System.Linq;
using RpgEmpire.Domain.Combat;
using RpgEmpire.Domain.World;
using RpgEmpire.Runtime.Player;
using RpgEmpire.Tests.EditMode.Combat;
using RpgEmpire.Tests.EditMode.World;

namespace RpgEmpire.Tests.EditMode.Reference
{
    /// <summary>Joue les entrées d'un essai avec notre joueur, sur la vraie carte.</summary>
    internal sealed class PlayerReplay
    {
        private const float PixelsPerTile = 48f;

        /// <summary>Du centre du sprite Java aux pieds, en pixels.</summary>
        private const float FeetOffset = 24f;

        private readonly CombatCatalog _weapons = CombatTestData.LoadCatalog();
        private readonly MapObstacles _map = new MapObstacles(TmxTestMap.Instance.Collisions);

        /// <param name="timeScale">1,02 rend le joueur 2 % trop rapide.</param>
        public ActorTrack Play(PlayerTrial trial, float timeScale = 1f)
        {
            var combat = new PlayerCombat(_weapons);
            combat.Tick(0f, new PlayerInput(Direction(trial.Face)), default);
            combat.Tick(0f, default, default);
            var targets = new Targets(trial.Targets);
            var feet = new TileVector(trial.X / PixelsPerTile, (trial.Y - FeetOffset) / PixelsPerTile);
            var player = new PlayerSimulation(
                combat, new Health(PlayerMetrics.MaxHealth), _map, _map, targets, feet);

            var samples = new List<ActorSample>(trial.Keys.Length);
            for (int image = 0; image < trial.Keys.Length; image++)
            {
                targets.Image = image;
                player.Step(timeScale / 60f, Input(trial.Keys[image], trial.Presses[image]));
                samples.Add(new ActorSample(
                    player.Position.X * PixelsPerTile, (player.Position.Y * PixelsPerTile) + FeetOffset, State(player)));
            }

            return new ActorTrack(samples, targets.Hits);
        }

        private static PlayerInput Input(string keys, string presses)
        {
            int set = presses.IndexOfAny(new[] { '1', '2', '3' });
            return new PlayerInput(
                Direction(keys),
                run: keys.Contains("+"),
                primaryPressed: presses.Contains("C"),
                secondaryPressed: presses.Contains("P"),
                selectedSet: set < 0 ? (int?)null : presses[set] - '1');
        }

        private static TileVector Direction(string keys) => new TileVector(
            (keys.Contains("D") ? 1f : 0f) - (keys.Contains("G") ? 1f : 0f),
            (keys.Contains("H") ? 1f : 0f) - (keys.Contains("B") ? 1f : 0f));

        /// <summary>État, orientation, set et attaque, comme dans l'enregistrement.</summary>
        private static string State(PlayerSimulation player)
        {
            string state = player.State switch
            {
                PlayerState.Standing => "R",
                PlayerState.Walking => "M",
                PlayerState.Running => "C",
                _ => "A"
            };
            string face = player.Facing switch
            {
                Facing.Up => "H",
                Facing.Down => "B",
                Facing.Left => "G",
                _ => "D"
            };
            return $"{state} {face} {player.SetIndex + 1} {player.CurrentAttack?.Definition.Id ?? "-"}";
        }

        private sealed class Targets : IPlayerTargets
        {
            private readonly List<ArrowTarget> _living;
            private readonly Dictionary<int, int> _health;

            public Targets(IReadOnlyList<TrialTarget> targets)
            {
                _living = targets.Select(target => new ArrowTarget(target.Id, TileRect.FromSize(
                    target.X / PixelsPerTile,
                    target.Y / PixelsPerTile,
                    target.Width / PixelsPerTile,
                    target.Height / PixelsPerTile))).ToList();
                _health = targets.ToDictionary(target => target.Id, target => target.Health);
            }

            public int Image { get; set; }

            public List<RecordedHit> Hits { get; } = new List<RecordedHit>();

            public IReadOnlyList<ArrowTarget> Living => _living;

            public void Hurt(int targetId, int damage)
            {
                int lost = Math.Min(damage, _health[targetId]);
                Hits.Add(new RecordedHit(Image, targetId, lost));
                _health[targetId] -= lost;
                if (_health[targetId] == 0)
                {
                    _living.RemoveAll(target => target.Id == targetId);
                }
            }
        }
    }
}
