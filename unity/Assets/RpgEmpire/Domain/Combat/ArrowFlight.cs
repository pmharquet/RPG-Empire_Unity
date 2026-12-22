using System;
using System.Collections.Generic;
using RpgEmpire.Domain.World;

namespace RpgEmpire.Domain.Combat
{
    public readonly struct ArrowTarget
    {
        public ArrowTarget(int id, TileRect bounds)
        {
            Id = id;
            Bounds = bounds;
        }

        public int Id { get; }
        public TileRect Bounds { get; }
    }

    /// <summary>Décor qui arrête les flèches, implémenté par la carte.</summary>
    public interface IArrowObstacles
    {
        /// <summary>Premier contact d'un cercle allant de `from` à `to`, distance mesurée depuis `from`.</summary>
        bool TryGetContact(TileVector from, TileVector to, float radius, out float distance);
    }

    public enum ArrowStatus
    {
        Flying,
        HitTarget,
        HitObstacle,
        OutOfRange
    }

    /// <summary>
    /// Trajet rectiligne d'une flèche. Elle s'arrête sur la première cible, sur un obstacle ou en
    /// bout de portée. Le balayage continu empêche de traverser une cible à basse fréquence.
    /// </summary>
    public sealed class ArrowFlight
    {
        private readonly float radius;
        private readonly float range;
        private readonly float speed;
        private double flightTime;

        /// <param name="launchDelay">Attente avant le départ, décomptée par <see cref="Advance"/>.</param>
        public ArrowFlight(TileVector origin, Facing facing, ProjectileDefinition definition, int damage,
            double launchDelay = 0d)
        {
            if (definition == null) throw new ArgumentNullException(nameof(definition));
            if (damage < 0) throw new ArgumentOutOfRangeException(nameof(damage));
            if (!(launchDelay >= 0d)) throw new ArgumentOutOfRangeException(nameof(launchDelay));
            Origin = origin;
            Facing = facing;
            Damage = damage;
            radius = definition.Radius;
            range = definition.Range;
            speed = definition.Speed;
            flightTime = -launchDelay;
        }

        public TileVector Origin { get; }
        public Facing Facing { get; }
        public int Damage { get; }
        public float Travelled { get; private set; }
        public TileVector Position => At(Travelled);
        public ArrowStatus Status { get; private set; }

        /// <summary>Cible touchée, si <see cref="Status"/> vaut <see cref="ArrowStatus.HitTarget"/>.</summary>
        public int? HitTargetId { get; private set; }

        /// <summary>
        /// Avance la flèche. Le changement de <see cref="Status"/> n'a lieu qu'une fois : les
        /// dégâts sont à appliquer à l'appel qui renvoie <see cref="ArrowStatus.HitTarget"/>.
        /// </summary>
        /// <exception cref="InvalidOperationException">La flèche est déjà arrêtée.</exception>
        public ArrowStatus Advance(float deltaSeconds, IReadOnlyList<ArrowTarget> targets,
            IArrowObstacles? obstacles = null)
        {
            CombatTime.RequireValid(deltaSeconds);
            if (targets == null) throw new ArgumentNullException(nameof(targets));
            if (Status != ArrowStatus.Flying) throw new InvalidOperationException("La flèche est déjà arrêtée.");

            flightTime += deltaSeconds;
            if (flightTime < 0d) return Status;

            var start = Travelled;
            var end = (float)Math.Min(range, flightTime * speed);
            var stop = end;
            var status = end >= range ? ArrowStatus.OutOfRange : ArrowStatus.Flying;

            if (obstacles != null && obstacles.TryGetContact(At(start), At(end), radius, out var blockedAt))
            {
                stop = Math.Max(start, Math.Min(end, start + blockedAt));
                status = ArrowStatus.HitObstacle;
            }

            for (var i = 0; i < targets.Count; i++)
            {
                if (!TryGetContact(targets[i].Bounds, start, stop, out var contact)) continue;
                // À distance égale, une cible passe avant l'obstacle et la première de la liste avant les autres.
                if (HitTargetId.HasValue && contact >= stop) continue;
                stop = contact;
                status = ArrowStatus.HitTarget;
                HitTargetId = targets[i].Id;
            }

            Travelled = stop;
            Status = status;
            return status;
        }

        private TileVector At(float distance) => Origin + Facing.ToVector() * distance;

        /// <summary>Distance du premier contact, mesurée depuis l'origine, entre deux points du trajet.</summary>
        private bool TryGetContact(TileRect target, float start, float end, out float contact)
        {
            contact = 0f;
            if (target.Width <= 0f || target.Height <= 0f) return false;

            float near, far, lateralGap;
            switch (Facing)
            {
                case Facing.Up:
                    near = target.Y - Origin.Y;
                    far = target.Top - Origin.Y;
                    lateralGap = Gap(Origin.X, target.X, target.Right);
                    break;
                case Facing.Down:
                    near = Origin.Y - target.Top;
                    far = Origin.Y - target.Y;
                    lateralGap = Gap(Origin.X, target.X, target.Right);
                    break;
                case Facing.Left:
                    near = Origin.X - target.Right;
                    far = Origin.X - target.X;
                    lateralGap = Gap(Origin.Y, target.Y, target.Top);
                    break;
                default:
                    near = target.X - Origin.X;
                    far = target.Right - Origin.X;
                    lateralGap = Gap(Origin.Y, target.Y, target.Top);
                    break;
            }

            if (lateralGap >= radius) return false;
            var reach = (float)Math.Sqrt(radius * radius - lateralGap * lateralGap);
            contact = Math.Max(start, near - reach);
            return contact <= end && far + reach > start;
        }

        private static float Gap(float value, float min, float max) => Math.Max(0f, Math.Max(min - value, value - max));
    }
}
