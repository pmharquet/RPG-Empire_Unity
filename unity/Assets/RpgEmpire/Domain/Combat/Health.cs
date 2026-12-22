using System;

namespace RpgEmpire.Domain.Combat
{
    /// <summary>Points de vie d'un combattant. La mort n'est annoncée qu'une fois.</summary>
    public sealed class Health
    {
        public Health(int max) : this(max, max)
        {
        }

        public Health(int max, int current)
        {
            if (max <= 0) throw new ArgumentOutOfRangeException(nameof(max));
            if (current < 0 || current > max) throw new ArgumentOutOfRangeException(nameof(current));
            Max = max;
            Current = current;
        }

        /// <summary>Points de vie réellement perdus.</summary>
        public event Action<int>? Damaged;

        /// <summary>Points de vie réellement rendus.</summary>
        public event Action<int>? Healed;

        public event Action? Died;

        public int Max { get; }
        public int Current { get; private set; }
        public bool IsDead => Current == 0;

        /// <summary>Retire des points de vie et renvoie la perte réelle. Sans effet sur un mort.</summary>
        public int TakeDamage(int amount)
        {
            if (amount < 0) throw new ArgumentOutOfRangeException(nameof(amount));
            var lost = Math.Min(amount, Current);
            if (lost == 0) return 0;
            Current -= lost;
            var died = IsDead;
            Damaged?.Invoke(lost);
            if (died) Died?.Invoke();
            return lost;
        }

        /// <summary>Rend des points de vie et renvoie le gain réel. Sans effet sur un mort.</summary>
        public int Heal(int amount)
        {
            if (amount < 0) throw new ArgumentOutOfRangeException(nameof(amount));
            return IsDead ? 0 : Restore(Math.Min(amount, Max - Current));
        }

        /// <summary>Remet tous les points de vie, y compris à un mort (réapparition).</summary>
        public void Revive() => Restore(Max - Current);

        private int Restore(int gained)
        {
            if (gained == 0) return 0;
            Current += gained;
            Healed?.Invoke(gained);
            return gained;
        }
    }
}
