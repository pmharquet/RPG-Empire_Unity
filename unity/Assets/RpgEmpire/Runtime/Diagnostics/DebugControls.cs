#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using RpgEmpire.Domain.Combat;
using RpgEmpire.Runtime.Input;

namespace RpgEmpire.Runtime.Diagnostics
{
    /// <summary>
    /// Touches du mode debug : F1 le bascule, P et O modifient la vie du joueur sans le tuer ni le ranimer.
    /// <see cref="IPlayerInput"/> ne transmet P et O qu'en jeu, donc jamais pendant un dialogue (BUG-28).
    /// </summary>
    public sealed class DebugControls
    {
        public const int HealthStep = 5;

        private readonly IPlayerInput _input;
        private readonly Func<Health?> _playerHealth;

        public DebugControls(IPlayerInput input, Func<Health?> playerHealth)
        {
            _input = input;
            _playerHealth = playerHealth;
        }

        public bool IsActive { get; private set; }

        /// <summary>Lit les touches, une fois par image. Coupé, ne lit que F1.</summary>
        public void Read()
        {
            if (_input.DebugTogglePressed)
            {
                IsActive = !IsActive;
            }

            if (!IsActive)
            {
                return;
            }

            if (_input.DebugHealPressed)
            {
                _playerHealth()?.Heal(HealthStep);
            }

            if (_input.DebugHurtPressed)
            {
                Hurt(_playerHealth());
            }
        }

        private static void Hurt(Health? health)
        {
            if (health != null && !health.IsDead)
            {
                health.TakeDamage(Math.Min(HealthStep, health.Current - 1));
            }
        }
    }
}
#endif
