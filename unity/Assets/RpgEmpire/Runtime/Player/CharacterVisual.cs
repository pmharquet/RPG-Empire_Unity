using RpgEmpire.Domain.Combat;
using RpgEmpire.Runtime.Animation;
using UnityEngine;

namespace RpgEmpire.Runtime.Player
{
    /// <summary>
    /// Apparence du joueur, d'un PNJ ou d'un monstre : sprite à calques et ombre ronde (CHOIX-03). Seuls les clips
    /// d'attaque ont des calques d'outils : les armes n'apparaissent donc que pendant une attaque.
    /// </summary>
    public sealed class CharacterVisual : IPlayerVisual
    {
        private static readonly int HitFlash = Shader.PropertyToID("_HitFlash");

        private readonly CharacterSpriteRenderer _sprite;
        private readonly GroundShadow _shadow;
        private readonly Renderer _renderer;
        private readonly MaterialPropertyBlock _flash = new MaterialPropertyBlock();
        private bool _flashing;

        /// <param name="sprite">
        /// Composant déjà initialisé avec le personnage, sous le shader RpgEmpire/Character.
        /// </param>
        /// <param name="shadow">Matériau RpgEmpire/GroundShadow, partagé.</param>
        public CharacterVisual(CharacterSpriteRenderer sprite, Material shadow)
        {
            _sprite = sprite;
            _sprite.AutoTick = false;
            _shadow = new GroundShadow(shadow, sprite.transform);
            _renderer = sprite.GetComponent<Renderer>();
            _flash.SetFloat(HitFlash, 1f);
        }

        public void Show(PlayerState state, string? attackId, Facing facing, bool restart) =>
            _sprite.Play(attackId ?? ClipOf(state), facing.ToSprite(), restart);

        public void Animate(float deltaSeconds) => _sprite.Tick(deltaSeconds);

        public void SetFlash(bool visible)
        {
            if (_flashing == visible)
            {
                return;
            }

            _flashing = visible;

            // Le bloc sort le sprite du SRP Batcher : il n'est posé que le temps du flash.
            _renderer.SetPropertyBlock(visible ? _flash : null);
        }

        public void Dispose() => _shadow.Dispose();

        private static string ClipOf(PlayerState state) => state switch
        {
            PlayerState.Walking => ClipIds.Walk,
            PlayerState.Running => ClipIds.Run,
            _ => ClipIds.Idle,
        };
    }
}
