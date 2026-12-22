using System;
using RpgEmpire.Domain.Combat;
using RpgEmpire.Domain.Common;
using RpgEmpire.Runtime.World;
using UnityEngine;

namespace RpgEmpire.Runtime.Player
{
    /// <summary>
    /// Joueur dans la scène, origine aux pieds et à la hauteur du sol : le shader en tire l'ordre d'affichage. Affiche
    /// l'état lissé d'une simulation que l'appelant fait avancer par pas fixes. N'a pas d'Update : la racine de
    /// composition appelle <see cref="Render"/>, puis cadre la caméra sur <see cref="CameraFocus"/> dans la même image.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PlayerActor : MonoBehaviour
    {
        private IGroundHeight _ground = null!;
        private IPlayerVisual _visual = null!;
        private ArrowPool _arrows = null!;
        private bool _attackStarted;

        public PlayerSimulation Simulation { get; private set; } = null!;

        /// <summary>Centre du sprite, calé sur la grille de pixels.</summary>
        public MapPosition CameraFocus { get; private set; }

        /// <summary>À appeler une fois, avant <see cref="Render"/>.</summary>
        /// <param name="visual">Libérée avec le joueur.</param>
        /// <param name="arrows">Libérées avec le joueur.</param>
        public void Initialize(
            PlayerSimulation simulation,
            IGroundHeight ground,
            IPlayerVisual visual,
            ArrowPool arrows)
        {
            if (Simulation != null)
            {
                throw new InvalidOperationException("Le joueur est déjà initialisé.");
            }

            Simulation = simulation ?? throw new ArgumentNullException(nameof(simulation));
            _ground = ground ?? throw new ArgumentNullException(nameof(ground));
            _visual = visual ?? throw new ArgumentNullException(nameof(visual));
            _arrows = arrows ?? throw new ArgumentNullException(nameof(arrows));
            Simulation.AttackStarted += OnAttackStarted;
            Show(0f);
        }

        /// <summary>Affiche une image, une fois <see cref="Simulation"/> avancée par l'appelant.</summary>
        /// <param name="alpha">Avancée entre les deux derniers pas, de 0 à 1.</param>
        public void Render(float deltaSeconds, float alpha)
        {
            _visual.Animate(deltaSeconds);
            Show(alpha);
        }

        /// <summary>
        /// À appeler tant que le monde est arrêté, à la place de <see cref="Render"/> : sans cela, un joueur touché
        /// resterait éclairci.
        /// </summary>
        public void StopEffects()
        {
            Simulation.StopFlash();
            _visual.SetFlash(false);
        }

        private void OnDestroy()
        {
            if (Simulation != null)
            {
                Simulation.AttackStarted -= OnAttackStarted;
                _arrows.Dispose();
                _visual.Dispose();
            }
        }

        private void OnAttackStarted(ActiveAttack attack) => _attackStarted = true;

        private void Show(float alpha)
        {
            MapPosition feet = PlayerPlacement.OnPixelGrid(Simulation.PositionAt(alpha));
            CameraFocus = PlayerPlacement.CameraFocus(feet);
            transform.position = WorldProjection.ToWorld(feet, _ground.HeightAt(feet));

            _visual.Show(Simulation.State, Simulation.CurrentAttack?.Definition.Id, Simulation.Facing, _attackStarted);
            _visual.SetFlash(Simulation.IsFlashing);
            _attackStarted = false;
            _arrows.Show(Simulation.Arrows, alpha, _ground);
        }
    }
}
