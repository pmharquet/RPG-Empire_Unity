using System;
using System.Collections.Generic;

namespace RpgEmpire.Domain.Lighting
{
    /// <summary>État d'un emplacement de la réserve de lumières.</summary>
    public readonly struct LightSlot
    {
        public LightSlot(int lightIndex, float fade, float shadow)
        {
            LightIndex = lightIndex;
            Fade = fade;
            Shadow = shadow;
        }

        public static LightSlot Empty => new LightSlot(-1, 0f, 0f);

        /// <summary>Indice de la source affectée, ou -1.</summary>
        public int LightIndex { get; }

        /// <summary>Fondu d'entrée ou de sortie, de 0 à 1. Toujours 1 hors de l'image.</summary>
        public float Fade { get; }

        /// <summary>Force de l'ombre, de 0 (aucune, aucun coût) à 1.</summary>
        public float Shadow { get; }

        public bool IsEmpty => LightIndex < 0;
    }

    /// <summary>
    /// Répartit un nombre fixe d'emplacements entre les sources dont le halo touche l'image, puis celles qui en sont
    /// le plus près ; les ombres vont aux sources les plus proches du centre. Une source garde sa place tant qu'une
    /// autre n'est pas nettement mieux placée. À l'image, elle n'en change qu'après un fondu ; hors de l'image, où
    /// rien ne se voit, dès que son ombre est effacée : un halo est donc déjà allumé quand il y entre. Aucune
    /// allocation après la construction.
    /// </summary>
    public sealed class LightBudget
    {
        private readonly IReadOnlyList<PointLightDefinition> _lights;
        private readonly LightSlot[] _slots;
        private readonly bool[] _held;
        private readonly bool[] _shadowed;
        private readonly bool[] _outOfView;
        private readonly int[] _nearest;
        private readonly float[] _nearestDistance;
        private readonly int[] _nearestShadow;
        private readonly float[] _nearestShadowDistance;
        private readonly float _fadeSeconds;
        private readonly float _keepMargin;
        private readonly float _viewWidth;
        private readonly float _viewHeight;

        /// <param name="keepMargin">Avance, en tuiles, accordée aux sources déjà actives.</param>
        /// <param name="viewWidth">Largeur de l'image, en tuiles.</param>
        /// <param name="viewHeight">Hauteur de l'image, en tuiles.</param>
        public LightBudget(
            IReadOnlyList<PointLightDefinition> lights,
            int maxLights,
            int maxShadows,
            float fadeSeconds = 0.6f,
            float keepMargin = 1.5f,
            float viewWidth = 20f,
            float viewHeight = 11.25f)
        {
            _lights = lights ?? throw new ArgumentNullException(nameof(lights));
            if (maxLights < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(maxLights));
            }

            if (maxShadows < 0 || maxShadows > maxLights)
            {
                throw new ArgumentOutOfRangeException(nameof(maxShadows));
            }

            _slots = new LightSlot[maxLights];
            _nearest = new int[maxLights];
            _nearestDistance = new float[maxLights];
            _nearestShadow = new int[maxShadows];
            _nearestShadowDistance = new float[maxShadows];
            _held = new bool[lights.Count];
            _shadowed = new bool[lights.Count];
            _outOfView = new bool[lights.Count];
            _fadeSeconds = Math.Max(fadeSeconds, 0.001f);
            _keepMargin = keepMargin;
            _viewWidth = viewWidth;
            _viewHeight = viewHeight;
            Clear();
        }

        public int SlotCount => _slots.Length;

        public LightSlot GetSlot(int index) => _slots[index];

        /// <summary>Fait évoluer la réserve. Le centre est donné en coordonnées d'écran (x, y + hauteur).</summary>
        public void Tick(float centerX, float centerScreenY, float nightFactor, float deltaSeconds)
        {
            Select(centerX, centerScreenY, nightFactor);
            var step = Math.Max(0f, deltaSeconds) / _fadeSeconds;

            for (var i = 0; i < _slots.Length; i++)
            {
                var slot = _slots[i];
                if (slot.IsEmpty)
                {
                    continue;
                }

                var wantsShadow = Contains(_nearestShadow, slot.LightIndex);
                var shadow = wantsShadow ? slot.Shadow : Approach(slot.Shadow, 0f, step);
                var stays = Contains(_nearest, slot.LightIndex);
                var fade = _outOfView[slot.LightIndex]
                    ? (stays || shadow > 0f ? 1f : 0f)
                    : Approach(slot.Fade, stays ? 1f : 0f, step);
                if (fade <= 0f)
                {
                    _held[slot.LightIndex] = false;
                    _shadowed[slot.LightIndex] = false;
                    _slots[i] = LightSlot.Empty;
                    continue;
                }

                if (shadow <= 0f)
                {
                    _shadowed[slot.LightIndex] = false;
                }

                _slots[i] = new LightSlot(slot.LightIndex, fade, shadow);
            }

            AssignFreeSlots();
            GrowShadows(step);
        }

        /// <summary>
        /// Place directement la réserve dans son état final, sans fondu : au chargement ou après une téléportation.
        /// </summary>
        public void Snap(float centerX, float centerScreenY, float nightFactor)
        {
            Clear();
            Select(centerX, centerScreenY, nightFactor);
            AssignFreeSlots();
            for (var i = 0; i < _slots.Length; i++)
            {
                var index = _slots[i].LightIndex;
                if (index >= 0)
                {
                    _shadowed[index] = Contains(_nearestShadow, index);
                    _slots[i] = new LightSlot(index, 1f, _shadowed[index] ? 1f : 0f);
                }
            }
        }

        private void Clear()
        {
            Array.Clear(_held, 0, _held.Length);
            Array.Clear(_shadowed, 0, _shadowed.Length);
            for (var i = 0; i < _slots.Length; i++)
            {
                _slots[i] = LightSlot.Empty;
            }
        }

        private void Select(float centerX, float centerScreenY, float nightFactor)
        {
            Reset(_nearest, _nearestDistance);
            Reset(_nearestShadow, _nearestShadowDistance);
            for (var i = 0; i < _held.Length; i++)
            {
                var light = _lights[i];
                var gap = light.GapToView(centerX, centerScreenY, _viewWidth, _viewHeight);
                _outOfView[i] = gap > 0f;
                if (light.Kind.Weight(nightFactor) <= 0f)
                {
                    continue;
                }

                Insert(_nearest, _nearestDistance, i, _held[i] ? gap - _keepMargin : gap);
                if (light.Kind.CastsShadows)
                {
                    // Une source au bord haut de l'image compte comme une source au bord droit.
                    var dx = light.X - centerX;
                    var dy = (light.ScreenY - centerScreenY) * _viewWidth / _viewHeight;
                    var distance = (float)Math.Sqrt(dx * dx + dy * dy);
                    Insert(_nearestShadow, _nearestShadowDistance, i, _shadowed[i] ? distance - _keepMargin : distance);
                }
            }
        }

        private void AssignFreeSlots()
        {
            var free = 0;
            foreach (var index in _nearest)
            {
                if (index < 0)
                {
                    return;
                }

                if (_held[index])
                {
                    continue;
                }

                while (free < _slots.Length && !_slots[free].IsEmpty)
                {
                    free++;
                }

                if (free == _slots.Length)
                {
                    return;
                }

                _held[index] = true;
                _slots[free] = new LightSlot(index, _outOfView[index] ? 1f : 0f, 0f);
            }
        }

        private void GrowShadows(float step)
        {
            var active = 0;
            foreach (var slot in _slots)
            {
                if (slot.Shadow > 0f)
                {
                    active++;
                }
            }

            for (var i = 0; i < _slots.Length; i++)
            {
                var slot = _slots[i];
                if (slot.IsEmpty || !Contains(_nearestShadow, slot.LightIndex))
                {
                    continue;
                }

                // Une nouvelle ombre attend que celle qu'elle remplace ait fini de s'effacer.
                if (slot.Shadow <= 0f)
                {
                    if (active >= _nearestShadow.Length || step <= 0f)
                    {
                        continue;
                    }

                    active++;
                    _shadowed[slot.LightIndex] = true;
                }

                _slots[i] = new LightSlot(slot.LightIndex, slot.Fade, Approach(slot.Shadow, 1f, step));
            }
        }

        private static void Reset(int[] indices, float[] distances)
        {
            for (var i = 0; i < indices.Length; i++)
            {
                indices[i] = -1;
                distances[i] = float.MaxValue;
            }
        }

        private static void Insert(int[] indices, float[] distances, int index, float distance)
        {
            var position = indices.Length;
            while (position > 0 && distance < distances[position - 1])
            {
                position--;
            }

            if (position == indices.Length)
            {
                return;
            }

            for (var i = indices.Length - 1; i > position; i--)
            {
                indices[i] = indices[i - 1];
                distances[i] = distances[i - 1];
            }

            indices[position] = index;
            distances[position] = distance;
        }

        private static bool Contains(int[] indices, int index)
        {
            foreach (var candidate in indices)
            {
                if (candidate == index)
                {
                    return true;
                }
            }

            return false;
        }

        private static float Approach(float value, float target, float step) =>
            value < target ? Math.Min(target, value + step) : Math.Max(target, value - step);
    }
}
