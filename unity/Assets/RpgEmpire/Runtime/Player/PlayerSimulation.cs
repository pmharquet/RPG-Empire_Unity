using System;
using System.Collections.Generic;
using RpgEmpire.Domain.Combat;
using RpgEmpire.Domain.World;

namespace RpgEmpire.Runtime.Player
{
    /// <summary>
    /// Joueur sans affichage : déplacement, coups et flèches. Avance par pas fixes et ne dépend pas de Unity. La
    /// partie possède ses PV, son combat et sa mort : voir <see cref="SessionPlayer"/>.
    /// </summary>
    public sealed class PlayerSimulation
    {
        public const float FlashSeconds = 0.12f;

        /// <summary>
        /// Temps minimal entre deux débuts de flash, même si plusieurs monstres frappent : plus de trois par seconde
        /// gêneraient les personnes photosensibles.
        /// </summary>
        public const float FlashInterval = 0.5f;

        private readonly PlayerCombat _combat;
        private readonly IPlayerObstacles _obstacles;
        private readonly IArrowObstacles _arrowObstacles;
        private readonly IPlayerTargets _targets;
        private readonly List<FlyingArrow> _arrows = new List<FlyingArrow>();

        private TileVector _previousPosition;
        private float _flashLeft;
        private float _nextFlashIn;

        /// <param name="combat">Combat de la partie, équipement compris.</param>
        /// <param name="health">PV de la partie, qui vivent aussi longtemps que ce joueur.</param>
        /// <param name="position">Pieds du joueur au départ.</param>
        public PlayerSimulation(
            PlayerCombat combat,
            Health health,
            IPlayerObstacles obstacles,
            IArrowObstacles arrowObstacles,
            IPlayerTargets targets,
            TileVector position)
        {
            _combat = combat ?? throw new ArgumentNullException(nameof(combat));
            _obstacles = obstacles ?? throw new ArgumentNullException(nameof(obstacles));
            _arrowObstacles = arrowObstacles ?? throw new ArgumentNullException(nameof(arrowObstacles));
            _targets = targets ?? throw new ArgumentNullException(nameof(targets));
            if (health == null)
            {
                throw new ArgumentNullException(nameof(health));
            }

            health.Damaged += _ => Flash();
            Place(position);
        }

        /// <summary>Une attaque commence : son à jouer.</summary>
        public event Action<ActiveAttack>? AttackStarted;

        /// <summary>Pieds du joueur.</summary>
        public TileVector Position { get; private set; }

        /// <summary>Emprise au sol, 30×20 px aux pieds.</summary>
        public TileRect Body => PlayerBody.At(Position);

        public PlayerState State => _combat.State;

        public Facing Facing => _combat.Facing;

        public int SetIndex => _combat.SetIndex;

        public ActiveAttack? CurrentAttack => _combat.CurrentAttack;

        /// <summary>Flèches en vol. Liste réutilisée : à lire avant le pas suivant.</summary>
        public IReadOnlyList<FlyingArrow> Arrows => _arrows;

        /// <summary>Vrai juste après un coup reçu, sauf s'il suit de trop près le flash précédent.</summary>
        public bool IsFlashing => _flashLeft > 0f;

        /// <summary>
        /// Pose le joueur sans transition et annule attaque, flèches et déplacement en cours. Garde l'orientation et
        /// le set d'armes.
        /// </summary>
        public void Place(TileVector position)
        {
            CancelAttack();
            _arrows.Clear();
            _flashLeft = 0f;
            Position = position;
            _previousPosition = position;
        }

        /// <summary>Éteint le flash du coup, sans avancer ni combat ni recharge.</summary>
        public void StopFlash() => _flashLeft = 0f;

        /// <summary>Position lissée entre les deux derniers pas.</summary>
        public TileVector PositionAt(float alpha) => _previousPosition + ((Position - _previousPosition) * alpha);

        public void Step(float deltaSeconds, PlayerInput input)
        {
            _flashLeft = Math.Max(0f, _flashLeft - deltaSeconds);
            _nextFlashIn = Math.Max(0f, _nextFlashIn - deltaSeconds);
            PlayerTick tick = _combat.Tick(deltaSeconds, input, Body);
            _previousPosition = Position;
            Position = PlayerMotion.Move(Position, tick.Displacement, _obstacles, _targets.Living);

            for (int i = 0; i < tick.StartedAttacks.Count; i++)
            {
                AttackStarted?.Invoke(tick.StartedAttacks[i]);
            }

            for (int i = 0; i < tick.ActiveAttacks.Count; i++)
            {
                Strike(tick.ActiveAttacks[i]);
            }

            for (int i = 0; i < tick.ReleasedArrows.Count; i++)
            {
                ArrowFlight flight = tick.ReleasedArrows[i];
                _arrows.Add(new FlyingArrow(flight, flight.Position));
            }

            AdvanceArrows(deltaSeconds);
        }

        private void Flash()
        {
            if (_nextFlashIn <= 0f)
            {
                _flashLeft = FlashSeconds;
                _nextFlashIn = FlashInterval;
            }
        }

        private void CancelAttack()
        {
            if (_combat.CurrentAttack == null)
            {
                return;
            }

            // Le combat n'annule une attaque qu'en remettant tout à zéro : deux pas de durée nulle rendent
            // l'orientation et le set, puis le repos.
            Facing facing = _combat.Facing;
            int setIndex = _combat.SetIndex;
            _combat.Reset();
            _combat.Tick(0f, new PlayerInput(facing.ToVector(), selectedSet: setIndex), default);
            _combat.Tick(0f, default, default);
        }

        private void Strike(ActiveAttack attack)
        {
            // À rebours : la cible tuée peut quitter la liste.
            for (int i = _targets.Living.Count - 1; i >= 0; i--)
            {
                ArrowTarget target = _targets.Living[i];
                if (attack.TryHit(target.Id, target.Bounds))
                {
                    _targets.Hurt(target.Id, attack.Damage);
                }
            }
        }

        private void AdvanceArrows(float deltaSeconds)
        {
            for (int i = _arrows.Count - 1; i >= 0; i--)
            {
                ArrowFlight flight = _arrows[i].Flight;
                TileVector previous = flight.Position;
                ArrowStatus status = flight.Advance(deltaSeconds, _targets.Living, _arrowObstacles);
                if (status == ArrowStatus.Flying)
                {
                    _arrows[i] = new FlyingArrow(flight, previous);
                    continue;
                }

                _arrows.RemoveAt(i);
                if (flight.HitTargetId is int targetId)
                {
                    _targets.Hurt(targetId, flight.Damage);
                }
            }
        }
    }
}
