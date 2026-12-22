using System;
using RpgEmpire.Domain.Monsters;
using RpgEmpire.Domain.World;

namespace RpgEmpire.Runtime.Monsters
{
    /// <summary>
    /// Applique les déplacements voulus (MOB-19). Entre eux, les monstres sont des disques qui glissent l'un contre
    /// l'autre. La carte les arrête par <see cref="CollisionMap.Move"/>. Ce qu'ils n'ont pas choisi, être repoussé
    /// ou contourner, les laisse en plus sur les tuiles praticables, pour que la recherche de chemin puisse
    /// toujours les en ramener. Aucune allocation.
    /// </summary>
    internal sealed class MonsterCrowd
    {
        // Chevauchement laissé en place : le corriger ferait trembler deux monstres au contact.
        private const float Slop = 0.02f;

        // Part du chevauchement résorbée par seconde : assez lente pour ne jamais dépasser l'équilibre.
        private const float SeparationRate = 10f;

        // En deçà de cette part du déplacement voulu, il faut contourner.
        private const float BypassThreshold = 0.3f;
        private const float BypassSpeed = 0.7f;
        private const float BlockedRatio = 0.25f;

        // Sans avancer pendant l'essai, le monstre cesse de contourner : il piétinerait dans un creux entre voisins.
        private const float BypassTrialSeconds = 0.4f;
        private const float BypassRestSeconds = 1f;
        private const float PassThroughDelay = 0.5f;

        // Écart au joueur au-delà duquel son contournement est fini.
        private const float PlayerClearance = 0.1f;
        private const float Tiny = 1e-5f;

        private readonly CollisionMap _map;
        private readonly IWalkabilityGrid _grid;
        private TileVector _playerCenter;
        private TileVector _playerSize;
        private bool _playerBlocks;

        public MonsterCrowd(CollisionMap map, IWalkabilityGrid grid)
        {
            _map = map;
            _grid = grid;
        }

        public void Move(MonsterActor[] actors, int count, IMonsterTarget player, float deltaSeconds)
        {
            _playerCenter = player.BoxCenter;
            _playerSize = player.BoxSize;
            _playerBlocks = player.IsAlive;

            for (int i = 0; i < count; i++)
            {
                MoveOne(actors[i], actors, count, deltaSeconds);
            }

            float share = 0.5f * Math.Min(1f, SeparationRate * deltaSeconds);
            for (int i = 0; i < count; i++)
            {
                for (int j = i + 1; j < count; j++)
                {
                    Separate(actors[i], actors[j], share);
                }

                LeavePlayer(actors[i], 2f * share);
            }
        }

        private void MoveOne(MonsterActor actor, MonsterActor[] actors, int count, float deltaSeconds)
        {
            // Un poursuivant attend son tour derrière les autres ; un monstre qui rentre ou fuit doit passer. Dès qu'il
            // se bat, il redevient solide : sinon il resterait superposé à un autre tout le combat.
            bool mayPassThrough = actor.State == MonsterState.Return || actor.State == MonsterState.Flee;
            if (actor.IsPassingThrough && !(mayPassThrough && TouchesAny(actor, actors, count)))
            {
                actor.IsPassingThrough = false;
            }

            if (actor.State != MonsterState.Return || !IsNearPlayer(actor))
            {
                actor.PlayerTurn = 0;
            }

            float wanted = actor.Wish.Length;
            if (wanted <= Tiny)
            {
                actor.BlockedSeconds = 0f;
                actor.ResetBypass();
                return;
            }

            TileVector start = actor.Position;
            if (actor.State == MonsterState.Return && actor.BypassRest <= 0f && IsBarredByPlayer(actor))
            {
                GoAroundPlayer(actor, actors, count);
            }
            else if (actor.IsPassingThrough)
            {
                Shift(actor, actor.Wish, isWalk: true);
            }
            else
            {
                Shift(actor, Slide(actor, actor.Wish, actors, count), isWalk: true);
                if (actor.BypassRest <= 0f && start.DistanceTo(actor.Position) < wanted * BypassThreshold)
                {
                    Bypass(actor, actors, count);
                }
            }

            TrackBypass(actor, wanted, deltaSeconds);
            bool isBlocked = start.DistanceTo(actor.Position) < wanted * BlockedRatio;
            actor.BlockedSeconds = isBlocked ? actor.BlockedSeconds + deltaSeconds : 0f;

            if (mayPassThrough && actor.BlockedSeconds >= PassThroughDelay && TouchesAny(actor, actors, count))
            {
                actor.IsPassingThrough = true;
                actor.BlockedSeconds = 0f;
            }
        }

        /// <summary>Suspend le contournement d'un monstre qui bouge sans aller nulle part.</summary>
        private static void TrackBypass(MonsterActor actor, float wanted, float deltaSeconds)
        {
            actor.BypassRest = Math.Max(0f, actor.BypassRest - deltaSeconds);
            actor.TrialSeconds += deltaSeconds;
            actor.TrialWanted += wanted;
            if (actor.TrialSeconds < BypassTrialSeconds)
            {
                return;
            }

            bool goesNowhere = actor.TrialStart.DistanceTo(actor.Position) < actor.TrialWanted * BlockedRatio;
            if (goesNowhere && actor.BypassRest <= 0f)
            {
                actor.BypassRest = BypassRestSeconds;
            }

            actor.StartTrial();
        }

        /// <summary>Pas de côté autour d'un monstre qui barre la route, du même côté tant qu'il est libre.</summary>
        private void Bypass(MonsterActor actor, MonsterActor[] actors, int count)
        {
            if (!TouchesAny(actor, actors, count))
            {
                return;
            }

            TileVector start = actor.Position;
            for (int attempt = 0; attempt < 2; attempt++)
            {
                var side = new TileVector(actor.Wish.Y, -actor.Wish.X) * (BypassSpeed * actor.BypassSide);
                Shift(actor, Slide(actor, side, actors, count), isWalk: false);
                if (start.DistanceTo(actor.Position) >= actor.Wish.Length * BlockedRatio)
                {
                    return;
                }

                actor.BypassSide = -actor.BypassSide;
            }
        }

        /// <summary>
        /// Longe la boîte du joueur, qui barre la route d'un monstre de retour chez lui : il ne l'attaque pas (CHOIX-40)
        /// et ne le traverse pas (CHOIX-41). Le sens reste le même jusqu'au bout, sauf contre un mur.
        /// </summary>
        private void GoAroundPlayer(MonsterActor actor, MonsterActor[] actors, int count)
        {
            if (actor.PlayerTurn == 0)
            {
                // Par le côté où passe déjà sa route.
                TileVector toPlayer = _playerCenter - actor.Position;
                bool isOnTheLeft = (actor.Wish.X * toPlayer.Y) - (actor.Wish.Y * toPlayer.X) >= 0f;
                actor.PlayerTurn = isOnTheLeft ? 1 : -1;
            }

            TileVector start = actor.Position;
            float length = actor.Wish.Length;
            for (int attempt = 0; attempt < 2; attempt++)
            {
                TileVector along = AlongPlayer(actor) * (length * BypassSpeed * actor.PlayerTurn);
                Shift(actor, actor.IsPassingThrough ? along : Slide(actor, along, actors, count), isWalk: false);
                if (start.DistanceTo(actor.Position) >= length * BlockedRatio)
                {
                    return;
                }

                actor.PlayerTurn = -actor.PlayerTurn;
            }
        }

        /// <summary>Direction du côté de la boîte du joueur que longe le monstre, dans le sens inverse des aiguilles.</summary>
        private TileVector AlongPlayer(MonsterActor actor)
        {
            TileVector offset = actor.Position - _playerCenter;
            TileVector reach = (actor.Definition.BoxSize + _playerSize) * 0.5f;
            bool isBeside = MathF.Abs(offset.X) - reach.X >= MathF.Abs(offset.Y) - reach.Y;
            return isBeside
                ? new TileVector(0f, offset.X < 0f ? -1f : 1f)
                : new TileVector(offset.Y < 0f ? 1f : -1f, 0f);
        }

        /// <summary>Retire du déplacement ce qui enfoncerait le monstre dans un voisin.</summary>
        private static TileVector Slide(MonsterActor actor, TileVector move, MonsterActor[] actors, int count)
        {
            float reach = move.Length;
            TileVector result = move;
            bool isDeflected = false;
            for (int i = 0; i < count; i++)
            {
                if (TryGetContact(actor, actors[i], reach, out TileVector normal, out float room))
                {
                    float excess = Dot(result, normal) - room;
                    if (excess > 0f)
                    {
                        result -= normal * excess;
                        isDeflected = true;
                    }
                }
            }

            if (!isDeflected)
            {
                return result;
            }

            // Glisser contre un voisin peut enfoncer dans un autre : dans ce creux, mieux vaut s'arrêter que trembler.
            for (int i = 0; i < count; i++)
            {
                if (TryGetContact(actor, actors[i], reach, out TileVector normal, out float room)
                    && Dot(result, normal) > room + Tiny)
                {
                    return TileVector.Zero;
                }
            }

            return result;
        }

        private static bool TryGetContact(
            MonsterActor actor, MonsterActor other, float reach, out TileVector normal, out float room)
        {
            normal = TileVector.Zero;
            room = 0f;
            if (ReferenceEquals(actor, other) || other.IsPassingThrough)
            {
                return false;
            }

            TileVector offset = other.Position - actor.Position;
            float distance = offset.Length;
            float gap = distance - actor.Radius - other.Radius;
            if (gap >= reach)
            {
                return false;
            }

            normal = distance > Tiny ? offset * (1f / distance) : ApartFrom(actor, other);
            room = Math.Max(0f, gap);
            return true;
        }

        private static bool TouchesAny(MonsterActor actor, MonsterActor[] actors, int count)
        {
            for (int i = 0; i < count; i++)
            {
                MonsterActor other = actors[i];
                if (!ReferenceEquals(actor, other)
                    && actor.Position.DistanceTo(other.Position) < actor.Radius + other.Radius + Slop)
                {
                    return true;
                }
            }

            return false;
        }

        private void Separate(MonsterActor a, MonsterActor b, float share)
        {
            if (a.IsPassingThrough || b.IsPassingThrough)
            {
                return;
            }

            TileVector offset = b.Position - a.Position;
            float distance = offset.Length;
            float overlap = a.Radius + b.Radius - Slop - distance;
            if (overlap <= 0f)
            {
                return;
            }

            TileVector normal = distance > Tiny ? offset * (1f / distance) : ApartFrom(a, b);
            TileVector push = normal * (overlap * share);
            Shift(a, push * -1f, isWalk: false);
            Shift(b, push, isWalk: false);
        }

        /// <summary>Écarte par le côté le plus proche un monstre sur lequel le joueur a été posé.</summary>
        private void LeavePlayer(MonsterActor actor, float share)
        {
            if (!_playerBlocks || !OverlapsPlayer(actor, actor.Position))
            {
                return;
            }

            TileVector offset = actor.Position - _playerCenter;
            TileVector size = actor.Definition.BoxSize;
            float depthX = ((size.X + _playerSize.X) * 0.5f) - MathF.Abs(offset.X);
            float depthY = ((size.Y + _playerSize.Y) * 0.5f) - MathF.Abs(offset.Y);
            var alongX = new TileVector((offset.X < 0f ? -1f : 1f) * depthX * share, 0f);
            var alongY = new TileVector(0f, (offset.Y < 0f ? -1f : 1f) * depthY * share);
            bool xFirst = depthX <= depthY;
            if (!TryShift(actor, xFirst ? alongX : alongY, isWalk: false))
            {
                TryShift(actor, xFirst ? alongY : alongX, isWalk: false);
            }
        }

        /// <summary>Direction arbitraire mais opposée pour deux monstres exactement superposés.</summary>
        private static TileVector ApartFrom(MonsterActor actor, MonsterActor other) =>
            new TileVector(actor.Id < other.Id ? 1f : -1f, 0f);

        /// <summary>Déplace, ou glisse le long du plus grand axe libre si le trajet direct est barré.</summary>
        private void Shift(MonsterActor actor, TileVector move, bool isWalk)
        {
            if (move.IsZero || TryShift(actor, move, isWalk))
            {
                return;
            }

            var alongX = new TileVector(move.X, 0f);
            var alongY = new TileVector(0f, move.Y);
            bool xFirst = MathF.Abs(move.X) >= MathF.Abs(move.Y);
            if (!TryShift(actor, xFirst ? alongX : alongY, isWalk))
            {
                TryShift(actor, xFirst ? alongY : alongX, isWalk);
            }
        }

        private bool TryShift(MonsterActor actor, TileVector move, bool isWalk)
        {
            if (move.IsZero)
            {
                return false;
            }

            // La carte arrête tout déplacement, même subi : elle seule garde l'écart qui évite de rester collé au mur.
            TileVector target = StopAtWalls(actor, move);
            if (target.Equals(actor.Position)
                || EntersPlayer(actor, target)
                || (!isWalk && !actor.Body.CanSweep(_grid, actor.Position, target)))
            {
                return false;
            }

            actor.Position = target;
            return true;
        }

        private TileVector StopAtWalls(MonsterActor actor, TileVector move)
        {
            MoveResult result = _map.Move(BodyOf(actor), move.X, move.Y);
            return actor.Position + new TileVector((float)result.DeltaX, (float)result.DeltaL);
        }

        /// <summary>Boîte confrontée à la carte, avec le même jeu que la recherche de chemin.</summary>
        private static TileRect BodyOf(MonsterActor actor) => TileRect.FromCenter(
            actor.Position.X,
            actor.Position.Y,
            actor.Definition.BoxSize.X - (2f * Footprint.Slack),
            actor.Definition.BoxSize.Y - (2f * Footprint.Slack));

        // Le joueur est arrêté par les monstres : s'ils entraient dans sa boîte, il ne pourrait plus en sortir.
        private bool EntersPlayer(MonsterActor actor, TileVector target)
        {
            return _playerBlocks
                && OverlapsPlayer(actor, target)
                && !(OverlapsPlayer(actor, actor.Position)
                    && _playerCenter.DistanceTo(target) > _playerCenter.DistanceTo(actor.Position));
        }

        private bool IsBarredByPlayer(MonsterActor actor) =>
            _playerBlocks
            && OverlapsPlayer(actor, actor.Position + actor.Wish)
            && !OverlapsPlayer(actor, actor.Position);

        private bool IsNearPlayer(MonsterActor actor)
        {
            const float Margin = 2f * PlayerClearance;
            TileVector size = actor.Definition.BoxSize + new TileVector(Margin, Margin);
            return _playerBlocks && Boxes.Overlap(actor.Position, size, _playerCenter, _playerSize);
        }

        private bool OverlapsPlayer(MonsterActor actor, TileVector position) =>
            Boxes.Overlap(position, actor.Definition.BoxSize, _playerCenter, _playerSize);

        private static float Dot(TileVector a, TileVector b) => (a.X * b.X) + (a.Y * b.Y);
    }

    internal static class Boxes
    {
        /// <summary>Vrai si deux boîtes données par leur centre se recouvrent ; le contact ne compte pas.</summary>
        public static bool Overlap(TileVector centerA, TileVector sizeA, TileVector centerB, TileVector sizeB) =>
            MathF.Abs(centerA.X - centerB.X) * 2f < sizeA.X + sizeB.X
            && MathF.Abs(centerA.Y - centerB.Y) * 2f < sizeA.Y + sizeB.Y;
    }
}
