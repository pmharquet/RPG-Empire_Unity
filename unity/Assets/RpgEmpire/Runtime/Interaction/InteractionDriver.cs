#nullable enable

using System;
using RpgEmpire.Domain.Common;
using RpgEmpire.Runtime.Input;
using UnityEngine;

namespace RpgEmpire.Runtime.Interaction
{
    /// <summary>
    /// Fait vivre les interactions dans la scène ; seul contact avec <see cref="IPlayerInput"/>. N'a pas d'Update :
    /// la racine de composition appelle <see cref="Tick"/> après le déplacement du joueur.
    /// </summary>
    public sealed class InteractionDriver : MonoBehaviour
    {
        private IPlayerInput _input = null!;
        private InteractionController _controller = null!;
        private InteractionRouter _router = null!;
        private HerbPatches _herbs = null!;
        private Func<MapPosition> _playerFeet = null!;
        private InteractionPrompt _prompt = null!;
        private OverheadSprite _questBoardMarker = null!;
        private bool _promptUsesGamepad;
        private int _promptLabelsVersion;

        public void Initialize(
            IPlayerInput input,
            InteractionController controller,
            InteractionRouter router,
            HerbPatches herbs,
            Func<MapPosition> playerFeet,
            InteractionPrompt prompt,
            OverheadSprite questBoardMarker)
        {
            _input = input;
            _controller = controller;
            _router = router;
            _herbs = herbs;
            _playerFeet = playerFeet;
            _prompt = prompt;
            _questBoardMarker = questBoardMarker;
        }

        public void Tick(float deltaSeconds)
        {
            MapPosition player = _playerFeet();
            bool worldActive = _input.Mode == InputMode.Game;
            if (worldActive)
            {
                _herbs.Tick(deltaSeconds);
            }

            InteractionTarget? activated = _controller.Tick(
                player, worldActive, _input.InteractPressed);
            if (activated != null)
            {
                _router.Activate(activated);
            }

            // L'activation a pu ouvrir un cadre ou cueillir la cible.
            InteractionTarget? current = _input.Mode == InputMode.Game ? _controller.Current : null;
            if (current != null && current.IsAvailable)
            {
                UpdatePromptLabel();
                _prompt.ShowAt(new MapPosition(current.Position.X, current.Position.Row + current.PromptHeight));
            }
            else
            {
                _prompt.Hide();
            }

            if (InteractionPlaces.IsQuestBoardMarkerVisible(player))
            {
                _questBoardMarker.ShowAt(InteractionPlaces.QuestBoardMarker);
            }
            else
            {
                _questBoardMarker.Hide();
            }
        }

        // Relu quand l'invite apparaît et quand le périphérique ou ses noms changent, pas à chaque image :
        // GetLabel alloue.
        private void UpdatePromptLabel()
        {
            bool usesGamepad = _input.UsesGamepad;
            int labelsVersion = _input.LabelsVersion;
            if (!_prompt.IsShown || _promptUsesGamepad != usesGamepad || _promptLabelsVersion != labelsVersion)
            {
                _promptUsesGamepad = usesGamepad;
                _promptLabelsVersion = labelsVersion;
                _prompt.SetLabel(_input.GetLabel(InputButtons.Interact, usesGamepad));
            }
        }
    }
}
