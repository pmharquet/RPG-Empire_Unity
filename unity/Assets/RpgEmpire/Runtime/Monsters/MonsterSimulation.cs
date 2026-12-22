using System;
using System.Collections.Generic;
using RpgEmpire.Domain.Common;
using RpgEmpire.Domain.Monsters;
using RpgEmpire.Domain.World;
using RpgEmpire.Runtime.Player;

namespace RpgEmpire.Runtime.Monsters
{
    /// <summary>
    /// Tous les monstres de la carte, avancés à pas fixe. Sans dépendance à Unity, et sans allocation par frame
    /// hors de la mort d'un monstre.
    /// </summary>
    public sealed class MonsterSimulation
    {
        private readonly IMonsterTarget _target;
        private readonly Func<Monster, int, bool> _damageMonster;
        private readonly MonsterCrowd _crowd;
        private readonly MonsterActor[] _actors;
        private readonly MonsterActor[] _active;
        private readonly Strike[] _strikes;
        private int _resetCount;

        /// <param name="catalog">Types de monstres.</param>
        /// <param name="spawns">Points d'apparition, positions données aux pieds.</param>
        /// <param name="map">Obstacles de la carte.</param>
        /// <param name="target">Le joueur.</param>
        /// <param name="damageMonster">
        /// Blesse un monstre et rend vrai s'il en meurt : <c>GameSession.DamageMonster</c>, qui donne aussi le butin
        /// et avance les quêtes.
        /// </param>
        /// <param name="random">Hasard de l'errance et du butin.</param>
        /// <exception cref="KeyNotFoundException">Type de monstre inconnu.</exception>
        public MonsterSimulation(
            MonsterCatalog catalog,
            IReadOnlyList<MonsterSpawn> spawns,
            CollisionMap map,
            IMonsterTarget target,
            Func<Monster, int, bool> damageMonster,
            IRandom random)
        {
            Ai = catalog.Ai;
            _target = target;
            _damageMonster = damageMonster;
            var grid = new CollisionGrid(map);
            _crowd = new MonsterCrowd(map, grid);
            _actors = new MonsterActor[spawns.Count];
            _active = new MonsterActor[spawns.Count];
            _strikes = new Strike[spawns.Count];
            var pathFinder = new PathFinder(grid);
            for (int i = 0; i < _actors.Length; i++)
            {
                MonsterDefinition definition = catalog.Get(spawns[i].TypeId);
                _actors[i] = new MonsterActor(i, new Monster(definition, Ai, spawns[i].Position, pathFinder, random));
            }
        }

        /// <summary>Émis une fois par mort, après le butin et les quêtes.</summary>
        public event Action<MonsterDeath>? Died;

        /// <summary>Début d'une attaque, pour le son.</summary>
        public event Action<MonsterActor>? AttackStarted;

        /// <summary>Coup reçu et points de vie perdus, coup fatal compris.</summary>
        public event Action<MonsterActor, int>? Damaged;

        /// <summary>Réglages communs : rayons d'aggro et de laisse, délais.</summary>
        public MonsterAiSettings Ai { get; }

        /// <summary>Tous les monstres, morts compris ; l'indice est leur identifiant.</summary>
        public IReadOnlyList<MonsterActor> Actors => _actors;

        /// <summary>Pas joués depuis la création : deux simulations se comparent au même pas.</summary>
        public int StepCount { get; private set; }

        /// <summary>Change à chaque pas, mort ou remise à neuf : la liste des vivants est à relire.</summary>
        internal int Revision { get; private set; }

        /// <summary>Remet tous les monstres à neuf : mort du joueur, nouvelle partie, chargement (SAV-03).</summary>
        public void ResetAll()
        {
            _resetCount++;
            Revision++;
            foreach (MonsterActor actor in _actors)
            {
                actor.Monster.Reset();
                actor.Facing = MonsterFacing.Down;
                actor.Animation = MonsterAnimation.Idle;
                actor.Place(actor.Monster.Position);
            }
        }

        /// <summary>Blesse un monstre. Sans effet sur un mort.</summary>
        /// <returns>Points de vie perdus.</returns>
        public int Damage(int id, int amount)
        {
            MonsterActor actor = _actors[id];
            int before = actor.Health;
            bool died = _damageMonster(actor.Monster, amount);
            int lost = before - actor.Health;
            if (lost == 0)
            {
                return 0;
            }

            actor.HitCount++;
            Damaged?.Invoke(actor, lost);
            if (died)
            {
                Revision++;
                Died?.Invoke(new MonsterDeath(id, actor.Definition.Id, actor.Position));
            }

            return lost;
        }

        /// <summary>
        /// Avance tous les monstres d'un pas de <see cref="FixedStepClock.StepSeconds"/>, après celui du joueur.
        /// </summary>
        /// <param name="cameraCenter">Centre du cadre caméra, en tuiles.</param>
        /// <param name="cameraSize">Taille du cadre caméra, sans la marge d'activité.</param>
        public void Step(TileVector cameraCenter, TileVector cameraSize)
        {
            var frame = new MonsterFrame(
                _target.BoxCenter, _target.BoxSize, _target.IsAlive, cameraCenter, cameraSize, Ai.ActiveMargin);
            int activeCount = 0;
            int strikeCount = 0;
            foreach (MonsterActor actor in _actors)
            {
                actor.PreviousPosition = actor.Position;
                MonsterIntent intent = actor.Monster.Tick(FixedStepClock.StepSeconds, actor.Position, frame);
                actor.Facing = intent.Facing;
                actor.Animation = intent.Animation;
                actor.Wish = intent.Velocity * FixedStepClock.StepSeconds;
                if (intent.Respawned)
                {
                    actor.Place(actor.Monster.Position);
                }

                if (intent.AttackStarted || intent.Damage > 0)
                {
                    actor.AttackCount += intent.AttackStarted ? 1 : 0;
                    _strikes[strikeCount++] = new Strike(actor, intent.AttackStarted, intent.Damage);
                }

                if (actor.IsAlive && actor.Monster.IsActive(actor.Position, frame))
                {
                    _active[activeCount++] = actor;
                }
            }

            _crowd.Move(_active, activeCount, _target, FixedStepClock.StepSeconds);
            StepCount++;
            Revision++;
            ApplyStrikes(strikeCount);
        }

        // Après les déplacements : un coup peut tuer le joueur et réinitialiser tous les monstres.
        private void ApplyStrikes(int count)
        {
            int resetCount = _resetCount;
            for (int i = 0; i < count && resetCount == _resetCount; i++)
            {
                Strike strike = _strikes[i];
                if (strike.Starts)
                {
                    AttackStarted?.Invoke(strike.Actor);
                }

                if (strike.Damage > 0 && resetCount == _resetCount)
                {
                    _target.TakeHit(strike.Damage, strike.Actor.Position);
                }
            }
        }

        private readonly struct Strike
        {
            public Strike(MonsterActor actor, bool starts, int damage)
            {
                Actor = actor;
                Starts = starts;
                Damage = damage;
            }

            public MonsterActor Actor { get; }

            public bool Starts { get; }

            public int Damage { get; }
        }
    }
}
