using System;
using System.Collections.Generic;
using RpgEmpire.Domain.World;

namespace RpgEmpire.Domain.Combat
{
    /// <summary>
    /// Machine d'états du joueur : repos, marche, course, attaque. Chaque frame est découpée aux
    /// instants exacts des événements (lâcher, fin d'attaque), donc le résultat ne dépend pas de la
    /// fréquence d'images et aucun changement d'état ne coûte de déplacement.
    /// </summary>
    public sealed class PlayerCombat
    {
        private readonly CombatCatalog catalog;
        private readonly Dictionary<string, double> cooldowns = new Dictionary<string, double>(StringComparer.Ordinal);
        private readonly List<string> cooldownIds = new List<string>();
        private readonly List<ActiveAttack> started = new List<ActiveAttack>();
        private readonly List<ActiveAttack> active = new List<ActiveAttack>();
        private readonly List<ArrowFlight> arrows = new List<ArrowFlight>();
        private AttackDefinition? queued;
        private int comboStep;
        private double? comboTimeLeft;

        public PlayerCombat(CombatCatalog catalog)
        {
            this.catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
        }

        public PlayerState State { get; private set; }
        public Facing Facing { get; private set; }
        public int SetIndex { get; private set; }
        public WeaponSet Set => catalog.Sets[SetIndex];

        /// <summary>Attaque en cours, ou nul.</summary>
        public ActiveAttack? CurrentAttack { get; private set; }

        public bool IsBlocking => CurrentAttack?.Definition.Kind == AttackKind.Block;

        /// <summary>Effets de l'équipement, pris en compte au début de l'attaque suivante.</summary>
        public CombatModifiers Modifiers { get; set; }

        /// <summary>Recharge restante d'une attaque, en secondes.</summary>
        public double CooldownLeft(string attackId) => cooldowns.TryGetValue(attackId, out var left) ? left : 0d;

        /// <param name="body">Hitbox du joueur au début de la frame.</param>
        public PlayerTick Tick(float deltaSeconds, PlayerInput input, TileRect body)
        {
            CombatTime.RequireValid(deltaSeconds);
            started.Clear();
            active.Clear();
            arrows.Clear();

            var move = input.InterfaceOpen ? TileVector.Zero : input.Move.Normalized();
            if (!input.InterfaceOpen)
            {
                if (input.SelectedSet.HasValue) SelectSet(input.SelectedSet.Value);
                if (CurrentAttack == null) Facing = Facing.Turn(move);
                if (input.PrimaryPressed) RequestPrimary(body);
                if (input.SecondaryPressed) RequestSecondary(body);
            }

            if (CurrentAttack != null && !active.Contains(CurrentAttack)) active.Add(CurrentAttack);

            var freeTime = Advance(deltaSeconds, body);
            if (CurrentAttack != null)
            {
                State = PlayerState.Attacking;
            }
            else
            {
                Facing = Facing.Turn(move);
                State = move.Equals(TileVector.Zero) ? PlayerState.Standing
                    : input.Run ? PlayerState.Running : PlayerState.Walking;
            }

            var speed = input.Run ? PlayerMetrics.RunSpeed : PlayerMetrics.WalkSpeed;
            return new PlayerTick(move * (float)(speed * freeTime), started, active, arrows);
        }

        /// <summary>Dégâts que le joueur subit réellement, blocage de face et armure compris.</summary>
        public int ReduceDamage(int damage, TileVector playerCenter, TileVector attackerCenter)
        {
            var blocked = CurrentAttack != null && IsBlocking && DamageReduction.IsFrontal(
                CurrentAttack.Facing, playerCenter, attackerCenter, catalog.BlockHalfAngleDegrees);
            return DamageReduction.Apply(damage,
                blocked ? Modifiers.BlockPercent ?? catalog.DefaultBlockPercent : 0, Modifiers.ArmorPercent);
        }

        /// <summary>Remet l'état de départ : set 1, vers le bas, aucune attaque ni recharge.</summary>
        public void Reset()
        {
            CancelAttack();
            cooldowns.Clear();
            SetIndex = 0;
            Facing = Facing.Down;
            State = PlayerState.Standing;
        }

        private void SelectSet(int index)
        {
            if (index < 0 || index >= catalog.Sets.Count) throw new ArgumentOutOfRangeException(nameof(index));
            if (index == SetIndex) return;
            SetIndex = index;
            CancelAttack();
        }

        private void CancelAttack()
        {
            CurrentAttack = null;
            queued = null;
            comboStep = 0;
            comboTimeLeft = null;
        }

        private void RequestPrimary(TileRect body)
        {
            var attacks = Set.Primary.Attacks;
            if (queued != null || attacks.Count == 0) return;
            var attack = attacks[comboStep];
            // Un clic refusé ne touche ni au combo ni à la file.
            if (CooldownLeft(attack.Id) > 0d) return;

            cooldowns[attack.Id] = attack.Cooldown;
            comboStep = (comboStep + 1) % attacks.Count;
            comboTimeLeft = null;
            if (CurrentAttack == null) Start(attack, Set.Primary, body);
            else queued = attack;
        }

        private void RequestSecondary(TileRect body)
        {
            var tool = Set.Secondary;
            if (CurrentAttack != null || tool == null || tool.Attacks.Count == 0) return;
            var attack = tool.Attacks[0];
            if (CooldownLeft(attack.Id) > 0d) return;
            cooldowns[attack.Id] = attack.Cooldown;
            Start(attack, tool, body);
        }

        private void Start(AttackDefinition attack, ToolDefinition tool, TileRect body)
        {
            CurrentAttack = new ActiveAttack(attack, tool, Facing, body, Modifiers.DamageBonus(tool.Style));
            started.Add(CurrentAttack);
            active.Add(CurrentAttack);
        }

        /// <summary>Fait passer le temps et renvoie la durée pendant laquelle le joueur était libre.</summary>
        private double Advance(double delta, TileRect body)
        {
            var remaining = delta;
            while (CurrentAttack != null)
            {
                var attack = CurrentAttack;
                var projectile = attack.ArrowReleased ? null : attack.Definition.Projectile;
                var eventTime = projectile?.ReleaseTime ?? attack.Definition.Duration;
                var step = Math.Max(0d, eventTime - attack.Elapsed);
                if (step > remaining + CombatTime.Tolerance)
                {
                    attack.Elapsed += remaining;
                    AdvanceTimers(remaining);
                    return 0d;
                }

                step = Math.Min(step, remaining);
                remaining -= step;
                attack.Elapsed = eventTime;
                AdvanceTimers(step);
                if (projectile != null) Release(attack, projectile, delta - remaining);
                else Finish(attack, body);
            }

            AdvanceTimers(remaining);
            return remaining;
        }

        private void Release(ActiveAttack attack, ProjectileDefinition projectile, double launchDelay)
        {
            attack.ArrowReleased = true;
            arrows.Add(new ArrowFlight(attack.Origin, attack.Facing, projectile, attack.Damage, launchDelay));
        }

        private void Finish(ActiveAttack attack, TileRect body)
        {
            CurrentAttack = null;
            if (queued != null)
            {
                var next = queued;
                queued = null;
                Start(next, Set.Primary, body);
            }
            else if (attack.Tool == Set.Primary && comboStep > 0)
            {
                comboTimeLeft = catalog.ComboWindow;
            }
        }

        private void AdvanceTimers(double elapsed)
        {
            cooldownIds.Clear();
            cooldownIds.AddRange(cooldowns.Keys);
            foreach (var id in cooldownIds)
            {
                var left = cooldowns[id] - elapsed;
                if (left > CombatTime.Tolerance) cooldowns[id] = left;
                else cooldowns.Remove(id);
            }

            comboTimeLeft -= elapsed;
            if (comboTimeLeft < -CombatTime.Tolerance)
            {
                comboStep = 0;
                comboTimeLeft = null;
            }
        }
    }
}
