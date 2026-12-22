using System;
using RpgEmpire.Domain.Combat;
using RpgEmpire.Domain.Session;
using RpgEmpire.Domain.World;
using RpgEmpire.Runtime.Flow;
using RpgEmpire.Runtime.Monsters;
using RpgEmpire.Runtime.Player;

namespace RpgEmpire.Runtime.Audio
{
    /// <summary>
    /// Traduit ce qui arrive en jeu en sons. Écoute les événements du joueur, des monstres et de la partie ; les
    /// parades, qui n'en ont pas, sont reconnues au passage par <see cref="DamagePlayer"/>. Ni le jeu ni les domaines
    /// ne savent qu'ils font du bruit.
    /// </summary>
    public sealed class GameSounds : IDisposable
    {
        private readonly IAudioService _audio;
        private readonly float _blockHalfAngleDegrees;

        private PlayerSimulation? _player;
        private GameSession? _session;
        private MonsterSimulation? _monsters;
        private ActiveAttack? _shot;
        private ReceivedHit _received;
        private bool _parrying;
        private WorldAudio _world;

        /// <param name="audio">Service de lecture.</param>
        /// <param name="blockHalfAngleDegrees">Celui du catalogue de combat, pour reconnaître une parade.</param>
        public GameSounds(IAudioService audio, float blockHalfAngleDegrees)
        {
            _audio = audio ?? throw new ArgumentNullException(nameof(audio));
            _blockHalfAngleDegrees = blockHalfAngleDegrees;
        }

        private enum ReceivedHit
        {
            None,
            Parried,
            Hurt,
            Fatal
        }

        /// <summary>À mettre à jour à chaque changement de phase du jeu.</summary>
        public WorldAudio World
        {
            get => _world;
            set
            {
                if (_world == value)
                {
                    return;
                }

                _world = value;
                if (value == WorldAudio.Silent)
                {
                    _audio.StopEffects();
                    _shot = null;
                    _received = ReceivedHit.None;
                }

                _audio.EffectsPaused = value == WorldAudio.Frozen || value == WorldAudio.Paused;
                _audio.AmbienceActive = value == WorldAudio.Playing || value == WorldAudio.Frozen;
            }
        }

        public static WorldAudio WorldOf(IGameFlow flow)
        {
            switch (flow.Phase)
            {
                case GamePhase.Playing: return flow.WorldAdvances ? WorldAudio.Playing : WorldAudio.Frozen;
                case GamePhase.Paused: return WorldAudio.Paused;
                default: return WorldAudio.Silent;
            }
        }

        /// <summary>
        /// Transmet un coup de monstre à <see cref="GameSession.DamagePlayer"/> en notant s'il est paré. Un coup donné
        /// directement à la partie s'entend aussi, mais toujours comme une blessure.
        /// </summary>
        public int DamagePlayer(GameSession session, int damage, TileVector attackerCenter)
        {
            _parrying = ReferenceEquals(session, _session) && !session.Health.IsDead && IsParried(session, attackerCenter);
            int lost = session.DamagePlayer(damage, attackerCenter);
            if (_parrying)
            {
                Receive(ReceivedHit.Parried);
                _parrying = false;
            }

            return lost;
        }

        /// <summary>
        /// Écoute cette partie, à la place de la précédente. Sans effet si elle est déjà suivie ; sans joueur ou sans
        /// partie, n'écoute plus rien.
        /// </summary>
        public void Follow(PlayerSimulation? player, GameSession? session, MonsterSimulation? monsters)
        {
            if (ReferenceEquals(player, _player) && ReferenceEquals(session, _session) && ReferenceEquals(monsters, _monsters))
            {
                return;
            }

            Unfollow();
            if (player == null || session == null)
            {
                return;
            }

            _player = player;
            _session = session;
            _monsters = monsters;
            player.AttackStarted += OnAttackStarted;
            session.Health.Damaged += OnPlayerHurt;
            session.PlayerDied += OnPlayerDied;
            if (monsters != null)
            {
                monsters.Damaged += OnMonsterHurt;
            }
        }

        /// <summary>À appeler une fois par image de jeu, après le joueur, les monstres et la partie.</summary>
        public void Tick()
        {
            if (_player == null)
            {
                return;
            }

            _audio.SetListener(_player.Position.X, _player.Position.Y);
            if (_shot != null && !ReferenceEquals(_player.CurrentAttack, _shot))
            {
                EndShot(_shot);
            }

            PlayReceivedHit();
        }

        public void Dispose() => Unfollow();

        private void Unfollow()
        {
            if (_player != null)
            {
                _player.AttackStarted -= OnAttackStarted;
            }

            if (_session != null)
            {
                _session.Health.Damaged -= OnPlayerHurt;
                _session.PlayerDied -= OnPlayerDied;
            }

            if (_monsters != null)
            {
                _monsters.Damaged -= OnMonsterHurt;
            }

            _player = null;
            _session = null;
            _monsters = null;
            _shot = null;
            _received = ReceivedHit.None;
        }

        private void OnAttackStarted(ActiveAttack attack)
        {
            if (_shot != null)
            {
                EndShot(_shot);
            }

            _audio.Play(attack.Definition.Id);
            _shot = attack.Definition.Projectile != null ? attack : null;
        }

        /// <summary>Le son du tir se termine sur le lâcher de la corde : interrompu avant, le tir n'a pas lieu.</summary>
        private void EndShot(ActiveAttack shot)
        {
            _shot = null;
            if (shot.Elapsed < shot.Definition.Projectile!.ReleaseTime)
            {
                _audio.Stop(shot.Definition.Id);
            }
        }

        private void OnMonsterHurt(MonsterActor monster, int lost) =>
            _audio.PlayAt(monster.IsAlive ? AudioEvents.Hit : AudioEvents.Death, monster.Position.X, monster.Position.Y);

        private bool IsParried(GameSession session, TileVector attackerCenter)
        {
            ActiveAttack? attack = session.Combat.CurrentAttack;
            return attack != null && session.Combat.IsBlocking && DamageReduction.IsFrontal(
                attack.Facing, PlayerMetrics.HitboxAt(session.Position).Center, attackerCenter, _blockHalfAngleDegrees);
        }

        private void OnPlayerHurt(int lost)
        {
            if (!_parrying)
            {
                Receive(ReceivedHit.Hurt);
            }
        }

        private void OnPlayerDied(PlayerDied died) => Receive(ReceivedHit.Fatal);

        /// <summary>Un seul son par image, le plus grave : le coup fatal ne s'entend pas aussi comme une blessure.</summary>
        private void Receive(ReceivedHit hit)
        {
            if (hit > _received)
            {
                _received = hit;
            }
        }

        private void PlayReceivedHit()
        {
            switch (_received)
            {
                case ReceivedHit.Parried:
                    _audio.Play(AudioEvents.Parry);
                    break;
                case ReceivedHit.Hurt:
                    _audio.Play(AudioEvents.Hurt);
                    break;
                case ReceivedHit.Fatal:
                    _audio.Play(AudioEvents.PlayerDeath);
                    break;
            }

            _received = ReceivedHit.None;
        }
    }
}
