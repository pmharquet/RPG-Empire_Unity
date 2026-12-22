using System;
using System.Collections.Generic;
using RpgEmpire.Domain.Common;
using RpgEmpire.Domain.World;

namespace RpgEmpire.Domain.Monsters
{
    /// <summary>Un monstre de la carte : points de vie, machine d'états et décisions.</summary>
    public sealed class Monster
    {
        private const int SpawnSearchRadius = 4;
        private const int WanderTries = 10;
        private const int FleeDirections = 8;
        private const int ShortSearchBudget = 128;
        private const int ChaseSearchBudget = 256;
        private const int ReturnSearchBudget = 1200;

        // En deçà, un point du chemin est atteint.
        private const float ArrivalDistance = 0.01f;

        // Part du déplacement demandé sous laquelle le monstre est tenu pour bloqué.
        private const float StallRatio = 0.25f;
        private const float StallAnimationSeconds = 0.1f;
        private const float StallGiveUpSeconds = 0.4f;

        // Le long d'une diagonale, l'axe regardé ne change que si l'autre domine nettement.
        private const float FacingBias = 1.25f;

        // Rapprochement toléré vers le joueur le long d'un chemin de fuite.
        private const float FleeApproachTolerance = 0.75f;

        private readonly MonsterAiSettings _ai;
        private readonly PathFinder _pathFinder;
        private readonly IRandom _random;
        private readonly Footprint _footprint;
        private readonly TilePath _path = new TilePath();

        private MonsterFacing _facing;
        private float _cooldown;
        private float _swingRemaining;
        private bool _hitPending;
        private float _wanderTimer;

        // Distance à la destination sous laquelle la minuterie d'errance s'écoule.
        private float _wanderTimerRange;
        private float _repathDelay;
        private float _deathElapsed;
        private float _expectedStep;
        private float _stalledSeconds;
        private bool _hadDirectLine;
        private bool _cannotCloseIn;
        private bool _hasNoWayLeft;
        private bool _isProvoked;
        private int _pathGoalX;
        private int _pathGoalY;

        /// <param name="definition">Type du monstre.</param>
        /// <param name="ai">Réglages du catalogue.</param>
        /// <param name="spawn">Pieds à l'apparition ; ramenés à la tuile libre la plus proche si le lieu est bloqué.</param>
        /// <param name="pathFinder">Recherche de chemin, partagée entre les monstres.</param>
        /// <param name="random">Hasard de l'errance et du butin.</param>
        public Monster(MonsterDefinition definition, MonsterAiSettings ai, TileVector spawn, PathFinder pathFinder, IRandom random)
        {
            Definition = definition;
            _ai = ai;
            _pathFinder = pathFinder;
            _random = random;
            _footprint = new Footprint(definition.BoxSize);
            bool isFree = _footprint.CanSweep(pathFinder.Grid, spawn, spawn);
            SpawnPosition = !isFree && _footprint.TryFindNearest(pathFinder.Grid, spawn, SpawnSearchRadius, out TileVector free)
                ? free
                : spawn;
            Reset();
        }

        public MonsterDefinition Definition { get; }

        public TileVector SpawnPosition { get; }

        /// <summary>Dernière position reçue par <see cref="Tick"/>, ou l'apparition après une réinitialisation.</summary>
        public TileVector Position { get; private set; }

        public int Health { get; private set; }

        public MonsterState State { get; private set; }

        public bool IsAlive => Health > 0;

        /// <summary>
        /// Points encore à atteindre, sans copie ; à lire avant le prochain <see cref="Tick"/>. Vide à l'arrêt, et
        /// pendant une poursuite en ligne droite, qui vise directement le joueur.
        /// </summary>
        public ReadOnlySpan<TileVector> RemainingPath => _path.Remaining;

        /// <summary>Remet le monstre à neuf à son apparition (mort du joueur, nouvelle partie).</summary>
        public void Reset()
        {
            Position = SpawnPosition;
            Health = Definition.MaxHealth;
            _facing = MonsterFacing.Down;
            _cooldown = 0f;
            _swingRemaining = 0f;
            _hitPending = false;
            _repathDelay = 0f;
            _deathElapsed = 0f;
            _isProvoked = false;
            StopTrackingMotion();
            Enter(MonsterState.Wander);
            _wanderTimer = _ai.WanderPauseSeconds;
        }

        /// <summary>
        /// Retire des points de vie. Au coup fatal, ajoute le butin tiré au sort à <paramref name="loot"/>.
        /// Un survivant réagit même si le joueur est hors de vue : sinon l'arc tuerait sans risque.
        /// </summary>
        /// <returns>Vrai si ce coup a tué le monstre.</returns>
        public bool ApplyDamage(int amount, ICollection<LootDrop> loot)
        {
            if (amount < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(amount));
            }

            if (!IsAlive)
            {
                return false;
            }

            Health = Math.Max(0, Health - amount);
            if (IsAlive)
            {
                // Le lapin brun ignore le joueur, même quand il est touché (MOB-12).
                _isProvoked |= amount > 0
                    && State != MonsterState.Return
                    && Definition.Behaviour != MonsterBehaviour.Wander;
                return false;
            }

            Enter(MonsterState.Dead);
            _deathElapsed = 0f;
            _swingRemaining = 0f;
            for (int i = 0; i < Definition.Loot.Count; i++)
            {
                LootEntry entry = Definition.Loot[i];
                if (entry.Chance >= 1.0 || _random.NextDouble() < entry.Chance)
                {
                    loot.Add(new LootDrop(entry.ItemId, entry.Quantity));
                }
            }

            return true;
        }

        /// <summary>
        /// Vrai si le monstre agit : dans la zone active, ou provoqué. L'arc porte plus loin que la zone vers le
        /// bas de l'image, et un monstre figé s'y laisserait tuer.
        /// </summary>
        public bool IsActive(TileVector position, in MonsterFrame frame) => _isProvoked || frame.IsActive(position);

        /// <summary>Avance d'un pas et rend l'intention du monstre, sans rien déplacer.</summary>
        /// <param name="deltaSeconds">Durée du pas.</param>
        /// <param name="position">Position réelle des pieds, après les collisions du pas précédent.</param>
        /// <param name="frame">Joueur et zone active.</param>
        public MonsterIntent Tick(float deltaSeconds, TileVector position, in MonsterFrame frame)
        {
            if (!(deltaSeconds >= 0f))
            {
                throw new ArgumentOutOfRangeException(nameof(deltaSeconds));
            }

            if (!IsAlive)
            {
                return TickDeath(deltaSeconds, frame);
            }

            _cooldown = Math.Max(0f, _cooldown - deltaSeconds);
            _repathDelay = Math.Max(0f, _repathDelay - deltaSeconds);
            if (!IsActive(position, frame))
            {
                Position = position;
                _swingRemaining = 0f;
                StopTrackingMotion();
                return new MonsterIntent(TileVector.Zero, _facing, MonsterAnimation.Idle);
            }

            TrackMotion(deltaSeconds, position);
            float gap = frame.GapTo(position, Definition.BoxSize);
            if (_swingRemaining <= 0f)
            {
                MonsterState next = ChooseState(frame, gap);
                if (next != State)
                {
                    Enter(next);
                }
            }

            if (State == MonsterState.Attack)
            {
                return TickAttack(deltaSeconds, frame, gap);
            }

            TileVector velocity = State switch
            {
                MonsterState.Chase => Chase(deltaSeconds, frame.PlayerCenter),
                MonsterState.Flee => Flee(deltaSeconds, frame.PlayerCenter),
                MonsterState.Return => ReturnToSpawn(deltaSeconds, frame),
                _ => Wander(deltaSeconds),
            };

            _expectedStep = velocity.Length * deltaSeconds;

            // Faute de chemin, un poursuivant attend tourné vers le joueur.
            bool waits = State == MonsterState.Chase && velocity.IsZero;
            _facing = FacingAlong(waits ? frame.PlayerCenter - Position : velocity);
            bool isRunning = !velocity.IsZero && _stalledSeconds < StallAnimationSeconds;
            return new MonsterIntent(velocity, _facing, isRunning ? MonsterAnimation.Run : MonsterAnimation.Idle);
        }

        private MonsterIntent TickDeath(float deltaSeconds, in MonsterFrame frame)
        {
            _deathElapsed += deltaSeconds;
            if (State == MonsterState.Dead && _deathElapsed >= _ai.DeathSeconds)
            {
                Enter(MonsterState.AwaitingRespawn);
            }

            bool respawns = State == MonsterState.AwaitingRespawn
                && _deathElapsed >= _ai.RespawnSeconds
                && !frame.IsActive(SpawnPosition);
            if (respawns)
            {
                Reset();
            }

            return new MonsterIntent(TileVector.Zero, _facing, MonsterAnimation.Idle, respawned: respawns);
        }

        private MonsterState ChooseState(in MonsterFrame frame, float gap)
        {
            float home = Position.DistanceTo(SpawnPosition);
            if (home > (State == MonsterState.Return ? _ai.ReturnStopRadius : _ai.LeashRadius))
            {
                _isProvoked = false;
                return MonsterState.Return;
            }

            if (Definition.Behaviour == MonsterBehaviour.Wander)
            {
                return MonsterState.Wander;
            }

            _isProvoked &= frame.PlayerAlive;
            bool isAlerted = State == MonsterState.Chase || State == MonsterState.Attack || State == MonsterState.Flee;
            float sight = isAlerted ? _ai.LoseAggroRadius : _ai.AggroRadius;
            bool perceivesPlayer = frame.PlayerAlive && Position.DistanceTo(frame.PlayerCenter) <= sight;
            if (_isProvoked && !perceivesPlayer && _hasNoWayLeft)
            {
                // Le tireur est parti et plus rien ne mène à lui : sans cela, le monstre attendrait là, éveillé
                // hors du cadre, sans jamais atteindre sa laisse.
                _isProvoked = false;
                return home > _ai.ReturnStopRadius ? MonsterState.Return : MonsterState.Wander;
            }

            if (!perceivesPlayer && !_isProvoked)
            {
                return MonsterState.Wander;
            }

            if (Definition.Behaviour == MonsterBehaviour.Flee)
            {
                return MonsterState.Flee;
            }

            // S'arrêter de près et ne repartir que hors de portée évite d'osciller. Un monstre qui ne peut pas
            // approcher davantage frappe dès que la portée le permet.
            bool holdsPosition = State == MonsterState.Attack || _cannotCloseIn || _stalledSeconds >= StallGiveUpSeconds;
            float engageGap = holdsPosition ? Definition.Attack!.Range : _ai.StopDistance;
            return gap <= engageGap ? MonsterState.Attack : MonsterState.Chase;
        }

        private void Enter(MonsterState state)
        {
            State = state;
            _path.Clear();
            _hadDirectLine = false;
            _cannotCloseIn = false;
            _hasNoWayLeft = false;
        }

        private MonsterIntent TickAttack(float deltaSeconds, in MonsterFrame frame, float gap)
        {
            _expectedStep = 0f;
            MonsterAttackDefinition attack = Definition.Attack!;
            bool canHit = frame.PlayerAlive && gap <= attack.Range;
            bool starts = false;
            if (_swingRemaining <= 0f)
            {
                _facing = FacingAlong(frame.PlayerCenter - Position);
                if (_cooldown <= 0f && canHit)
                {
                    starts = true;
                    _cooldown = attack.CooldownSeconds;
                    _swingRemaining = attack.DurationSeconds;
                    _hitPending = true;
                }
            }

            bool isSwinging = _swingRemaining > 0f;
            int damage = 0;
            if (isSwinging)
            {
                if (_hitPending && canHit)
                {
                    damage = attack.Damage;
                    _hitPending = false;
                }

                _swingRemaining = Math.Max(0f, _swingRemaining - deltaSeconds);
            }

            MonsterAnimation animation = isSwinging ? MonsterAnimation.Attack : MonsterAnimation.Idle;
            return new MonsterIntent(TileVector.Zero, _facing, animation, starts, damage);
        }

        private TileVector Chase(float deltaSeconds, TileVector player)
        {
            if (_footprint.CanSweep(_pathFinder.Grid, Position, player))
            {
                _path.Clear();
                _hadDirectLine = true;
                _cannotCloseIn = false;
                _hasNoWayLeft = false;
                return VelocityTo(player, deltaSeconds);
            }

            // Le chemin suit le joueur : il est refait dès que celui-ci a changé de tuile, à la cadence de recalcul.
            int goalX = Footprint.TileOf(player.X);
            int goalY = Footprint.TileOf(player.Y);
            bool isStale = _path.IsDone || goalX != _pathGoalX || goalY != _pathGoalY || _stalledSeconds >= StallGiveUpSeconds;
            bool isSearching = _hadDirectLine || (isStale && _repathDelay <= 0f);
            if (isSearching)
            {
                _hadDirectLine = false;
                _pathGoalX = goalX;
                _pathGoalY = goalY;

                // Un détour hors de la laisse le ferait rentrer, revoir le joueur et repartir, sans fin.
                SearchPath(player, ChaseSearchBudget, _ai.LeashRadius);
            }

            TileVector velocity = FollowPath(deltaSeconds);
            _cannotCloseIn = _path.IsDone;

            // Un chemin terminé ne suffit pas : la recherche est bornée, la suivante peut mener plus loin.
            _hasNoWayLeft = isSearching && (_path.IsDone || _stalledSeconds >= StallGiveUpSeconds);
            return velocity;
        }

        private TileVector ReturnToSpawn(float deltaSeconds, in MonsterFrame frame)
        {
            // Un joueur debout sur une étape la rend inaccessible : le chemin est refait jusqu'à pouvoir la sauter.
            bool isCovered = !_path.IsDone
                && frame.PlayerAlive
                && frame.GapTo(_path.Next, Definition.BoxSize) <= 0f;
            if ((_path.IsDone || isCovered || _stalledSeconds >= StallGiveUpSeconds) && _repathDelay <= 0f)
            {
                PlanRoute(SpawnPosition, ReturnSearchBudget);
            }

            return FollowPath(deltaSeconds);
        }

        // Règle du jeu d'origine : la minuterie repart à chaque tirage et s'écoule dès le dernier trajet, donc
        // pendant la marche. Une poursuite ou une sortie du cadre la suspend sans la remettre.
        private TileVector Wander(float deltaSeconds)
        {
            if (_stalledSeconds >= StallGiveUpSeconds)
            {
                _path.Clear();
            }

            if (_wanderTimer <= 0f)
            {
                _wanderTimer = _ai.WanderPauseSeconds;
                PickWanderPath();
            }
            else if (_path.IsDone || IsOnLastWanderLeg())
            {
                _wanderTimer -= deltaSeconds;
            }

            return FollowPath(deltaSeconds);
        }

        private bool IsOnLastWanderLeg() =>
            _path.Remaining.Length == 1 && Position.DistanceTo(_path.Next) <= _wanderTimerRange;

        private void PickWanderPath()
        {
            int reach = (int)_ai.WanderRadius;
            int originX = Footprint.TileOf(Position.X);
            int originY = Footprint.TileOf(Position.Y);
            for (int i = 0; i < WanderTries; i++)
            {
                int x = originX + _random.Next(-reach, reach + 1);
                int y = originY + _random.Next(-reach, reach + 1);
                TileVector target = Footprint.CenterOf(x, y);
                bool isAcceptable = (x != originX || y != originY)
                    && Position.DistanceTo(target) <= _ai.WanderRadius
                    && SpawnPosition.DistanceTo(target) < _ai.LeashRadius
                    && _footprint.FitsTile(_pathFinder.Grid, x, y);
                if (isAcceptable)
                {
                    // Une cible inaccessible attend la prochaine pause plutôt que de relancer une recherche.
                    if (PlanRoute(target, ShortSearchBudget) != PathResult.Complete)
                    {
                        _path.Clear();
                    }

                    // Le jeu d'origine passait toujours par une tuile voisine : son dernier trajet ne commence
                    // qu'après elle, sauf si elle est la destination.
                    bool isNeighbour = Math.Abs(x - originX) + Math.Abs(y - originY) == 1;
                    bool isDirect = _path.Remaining.Length == 1 && !isNeighbour;
                    _wanderTimerRange = isDirect ? Position.DistanceTo(target) - 1f : float.MaxValue;
                    return;
                }
            }
        }

        private TileVector Flee(float deltaSeconds, TileVector player)
        {
            bool needsPath = _path.IsDone
                || _stalledSeconds >= StallGiveUpSeconds
                || player.DistanceTo(_path.Next) < player.DistanceTo(Position) - FleeApproachTolerance;
            _hasNoWayLeft = false;
            if (needsPath && _repathDelay <= 0f)
            {
                PickFleePath(player);
                _hasNoWayLeft = _path.IsDone;
            }

            return FollowPath(deltaSeconds);
        }

        private void PickFleePath(TileVector player)
        {
            TileVector away = Position - player;
            float angle = away.Length > ArrivalDistance ? MathF.Atan2(away.Y, away.X) : 0f;
            float current = away.Length;
            _repathDelay = _ai.RepathSeconds;
            for (float distance = _ai.FleeDistance; distance >= 1f; distance *= 0.5f)
            {
                for (int i = 0; i < FleeDirections; i++)
                {
                    // À l'opposé d'abord, puis en s'en écartant de 45° de part et d'autre.
                    int turn = (i + 1) / 2 * (i % 2 == 0 ? -1 : 1);
                    float direction = angle + (turn * MathF.PI / 4f);
                    TileVector wanted = Position + (new TileVector(MathF.Cos(direction), MathF.Sin(direction)) * distance);
                    int x = Footprint.TileOf(wanted.X);
                    int y = Footprint.TileOf(wanted.Y);
                    TileVector target = Footprint.CenterOf(x, y);
                    if (player.DistanceTo(target) > current
                        && _footprint.FitsTile(_pathFinder.Grid, x, y)
                        && PlanRoute(target, ShortSearchBudget) == PathResult.Complete
                        && PathAvoids(player, current - FleeApproachTolerance))
                    {
                        return;
                    }
                }
            }

            _path.Clear();
        }

        private bool PathAvoids(TileVector player, float minimumDistance)
        {
            for (int i = 0; i < _path.Count; i++)
            {
                if (player.DistanceTo(_path[i]) < minimumDistance)
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>Ligne droite si elle est libre, sinon recherche de chemin.</summary>
        private PathResult PlanRoute(TileVector target, int nodeBudget)
        {
            if (_footprint.CanSweep(_pathFinder.Grid, Position, target))
            {
                _path.Clear();
                _path.TryAdd(target);
                _repathDelay = _ai.RepathSeconds;
                return PathResult.Complete;
            }

            return SearchPath(target, nodeBudget);
        }

        /// <param name="homeRadius">Distance à l'apparition que le chemin ne dépasse pas.</param>
        private PathResult SearchPath(TileVector target, int nodeBudget, float homeRadius = float.PositiveInfinity)
        {
            _repathDelay = _ai.RepathSeconds;
            PathResult result = _pathFinder.Find(
                Position, target, _footprint, nodeBudget, _path, SpawnPosition, homeRadius);

            // Repasser par le centre de la tuile de départ n'est utile que pour contourner un angle. Sur une tuile
            // bloquée, où un autre monstre a pu le pousser, ce centre peut même être dans l'obstacle.
            bool isOnBlockedTile = !_footprint.FitsTile(
                _pathFinder.Grid, Footprint.TileOf(Position.X), Footprint.TileOf(Position.Y));
            if (_path.Count > 1 && (isOnBlockedTile || _footprint.CanSweep(_pathFinder.Grid, Position, _path[1])))
            {
                _path.Advance();
            }

            return result;
        }

        private TileVector FollowPath(float deltaSeconds)
        {
            while (!_path.IsDone && Position.DistanceTo(_path.Next) <= ArrivalDistance)
            {
                _path.Advance();
            }

            return _path.IsDone ? TileVector.Zero : VelocityTo(_path.Next, deltaSeconds);
        }

        // Ralentit au dernier pas pour tomber sur la cible au lieu de la dépasser.
        private TileVector VelocityTo(TileVector target, float deltaSeconds)
        {
            TileVector delta = target - Position;
            float distance = delta.Length;
            if (distance <= ArrivalDistance)
            {
                return TileVector.Zero;
            }

            float speed = deltaSeconds > 0f ? Math.Min(Definition.Speed, distance / deltaSeconds) : Definition.Speed;
            return delta * (speed / distance);
        }

        private MonsterFacing FacingAlong(TileVector direction)
        {
            if (direction.IsZero)
            {
                return _facing;
            }

            float x = MathF.Abs(direction.X);
            float y = MathF.Abs(direction.Y);
            bool wasHorizontal = _facing == MonsterFacing.Left || _facing == MonsterFacing.Right;
            bool isHorizontal = wasHorizontal ? x * FacingBias >= y : x > y * FacingBias;
            if (isHorizontal)
            {
                return direction.X < 0f ? MonsterFacing.Left : MonsterFacing.Right;
            }

            return direction.Y < 0f ? MonsterFacing.Down : MonsterFacing.Up;
        }

        private void TrackMotion(float deltaSeconds, TileVector position)
        {
            bool isStalled = _expectedStep > 0f && Position.DistanceTo(position) < _expectedStep * StallRatio;
            _stalledSeconds = isStalled ? _stalledSeconds + deltaSeconds : 0f;
            Position = position;
        }

        private void StopTrackingMotion()
        {
            _expectedStep = 0f;
            _stalledSeconds = 0f;
        }
    }
}
