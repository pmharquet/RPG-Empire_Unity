using System;

namespace RpgEmpire.Runtime.UI.Hud
{
    /// <summary>Jauge de vie et icône de l'arme en main (HUD-02, HUD-03).</summary>
    public sealed class PlayerStatusPresenter
    {
        private readonly IPlayerStatusView _view;
        private float _ratio = -1f;
        private string? _toolId;
        private bool _hasWeapon;

        public PlayerStatusPresenter(IPlayerStatusView view)
        {
            _view = view ?? throw new ArgumentNullException(nameof(view));
        }

        /// <summary>Peut être appelé à chaque frame : la vue n'est touchée que si la valeur change.</summary>
        public void SetHealth(int current, int max)
        {
            float ratio = max <= 0 ? 0f : Fade.Clamp01((float)current / max);
            if (ratio != _ratio)
            {
                _ratio = ratio;
                _view.RenderHealth(ratio);
            }
        }

        /// <summary>Comme <see cref="SetHealth"/>, à chaque frame si besoin.</summary>
        /// <param name="toolId">Outil principal du set : SW01, HB01 ou BO02. Vide ou nul pour aucun.</param>
        public void SetWeapon(string? toolId)
        {
            if (!_hasWeapon || toolId != _toolId)
            {
                _hasWeapon = true;
                _toolId = toolId;
                _view.RenderWeapon((toolId ?? string.Empty).ToLowerInvariant());
            }
        }
    }
}
