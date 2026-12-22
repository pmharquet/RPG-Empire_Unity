using System;
using RpgEmpire.Domain.Monsters;

namespace RpgEmpire.Runtime.Monsters
{
    /// <summary>
    /// Ce qu'un monstre montre à chaque frame : clip, flash au coup, recul et disparition. Déduit du seul
    /// <see cref="MonsterActor"/>, sans dépendance à Unity.
    /// </summary>
    internal sealed class MonsterVisual
    {
        // Deux disparitions pendant VanishSeconds : plus rapide, le clignotement gênerait les personnes photosensibles.
        private const float BlinkSeconds = 0.1f;

        private readonly MonsterActor _actor;
        private int _seenHits;
        private int _seenAttacks;
        private float _flashLeft;
        private float _hurtLeft;
        private float _deadSeconds;
        private float _deathDuration;
        private bool _wasAlive;

        public MonsterVisual(MonsterActor actor)
        {
            _actor = actor;
            Synchronize();
        }

        public MonsterClip Clip { get; private set; }

        /// <summary>Vrai à la frame où le clip doit repartir du début.</summary>
        public bool Restarts { get; private set; }

        public bool IsFlashing => _flashLeft > 0f;

        /// <summary>Faux une frame sur deux du clignotement, et une fois le monstre disparu.</summary>
        public bool IsVisible { get; private set; }

        /// <summary>Vrai tant qu'il reste quelque chose à montrer.</summary>
        public bool IsPresent => _actor.IsAlive || _deadSeconds < _deathDuration + MonsterViews.VanishSeconds;

        /// <summary>
        /// Oublie les effets en cours, à appeler quand le monstre n'est pas à l'écran : une mort ou un coup survenus
        /// hors champ ne se rejouent pas à son entrée.
        /// </summary>
        public void Synchronize()
        {
            _seenHits = _actor.HitCount;
            _seenAttacks = _actor.AttackCount;
            _flashLeft = 0f;
            _hurtLeft = 0f;
            _wasAlive = _actor.IsAlive;
            _deathDuration = 0f;
            _deadSeconds = _actor.IsAlive ? 0f : MonsterViews.VanishSeconds;
            Clip = MonsterClip.Idle;
            Restarts = true;
            IsVisible = _actor.IsAlive;
        }

        /// <summary>
        /// Éteint le flash et termine le clignotement de la mort. Le clip en cours reste où il est et reprendra.
        /// </summary>
        public void StopEffects()
        {
            _flashLeft = 0f;
            if (!_wasAlive && _deadSeconds >= _deathDuration)
            {
                _deadSeconds = _deathDuration + MonsterViews.VanishSeconds;
                IsVisible = false;
            }
        }

        public void Update(float deltaSeconds, IMonsterSprite sprite)
        {
            if (_actor.IsAlive && !_wasAlive)
            {
                Synchronize();
            }

            Restarts = false;
            _flashLeft = Math.Max(0f, _flashLeft - deltaSeconds);
            _hurtLeft = Math.Max(0f, _hurtLeft - deltaSeconds);
            bool wasHit = _actor.HitCount != _seenHits;
            _seenHits = _actor.HitCount;
            if (wasHit)
            {
                _flashLeft = MonsterViews.FlashSeconds;
            }

            if (_actor.IsAlive)
            {
                UpdateAlive(wasHit, sprite);
            }
            else
            {
                UpdateDead(deltaSeconds, sprite);
            }
        }

        private void UpdateAlive(bool wasHit, IMonsterSprite sprite)
        {
            IsVisible = true;
            bool attacks = _actor.AttackCount != _seenAttacks;
            _seenAttacks = _actor.AttackCount;

            // Le recul n'interrompt ni une attaque ni une course : le monstre glisserait sur place.
            bool canRecoil = _actor.Animation == MonsterAnimation.Idle;
            if (wasHit && canRecoil)
            {
                _hurtLeft = sprite.DurationOf(MonsterClip.Hurt);
                Restarts = _hurtLeft > 0f;
            }

            if (_hurtLeft > 0f && canRecoil)
            {
                Clip = MonsterClip.Hurt;
                return;
            }

            _hurtLeft = 0f;
            Clip = _actor.Animation switch
            {
                MonsterAnimation.Attack => MonsterClip.Attack,
                MonsterAnimation.Run => MonsterClip.Run,
                _ => MonsterClip.Idle,
            };
            Restarts = attacks && Clip == MonsterClip.Attack;
        }

        private void UpdateDead(float deltaSeconds, IMonsterSprite sprite)
        {
            if (_wasAlive)
            {
                _wasAlive = false;
                _deadSeconds = 0f;
                _deathDuration = sprite.DurationOf(MonsterClip.Death);
                Clip = _deathDuration > 0f ? MonsterClip.Death : MonsterClip.Idle;
                Restarts = true;
            }
            else
            {
                _deadSeconds += deltaSeconds;
            }

            float vanishing = _deadSeconds - _deathDuration;
            IsVisible = IsPresent && (vanishing < 0f || (int)(vanishing / BlinkSeconds) % 2 == 0);
        }
    }
}
