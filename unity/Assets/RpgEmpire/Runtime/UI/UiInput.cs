using System;
using RpgEmpire.Runtime.Flow;
using RpgEmpire.Runtime.Input;
using RpgEmpire.Runtime.UI.Common;

namespace RpgEmpire.Runtime.UI
{
    /// <summary>
    /// Traduit <see cref="IPlayerInput"/> en <see cref="UiAction"/> et règle son mode selon
    /// <see cref="GameFlow.WorldAdvances"/>. Seul à appeler <see cref="IPlayerInput.SwitchTo"/>. Signale aussi à
    /// l'interface le périphérique utilisé, pour les noms de touches.
    /// </summary>
    public sealed class UiInput : IDisposable
    {
        private static readonly UiAction[] Actions = (UiAction[])Enum.GetValues(typeof(UiAction));

        private readonly IPlayerInput _input;
        private readonly GameFlow _flow;
        private readonly Func<UiAction, bool> _handleAction;
        private readonly Action<Func<InputButtons, string>> _useLabels;
        private ScreenToggle _toggle;
        private bool? _usesGamepad;
        private int _labelsVersion;

        /// <param name="handleAction">
        /// Reçoit toutes les actions sauf Échap, réservé à <see cref="GameFlow.HandleEscape"/> ; doit les proposer
        /// à <see cref="UiScreenStack.Handle"/> avant de s'en servir.
        /// </param>
        /// <param name="useLabels">Reçoit les noms de touches à chaque changement : <see cref="KeyHints.Use"/>.</param>
        public UiInput(
            IPlayerInput input,
            GameFlow flow,
            Func<UiAction, bool> handleAction,
            Action<Func<InputButtons, string>> useLabels)
        {
            _input = input ?? throw new ArgumentNullException(nameof(input));
            _flow = flow ?? throw new ArgumentNullException(nameof(flow));
            _handleAction = handleAction ?? throw new ArgumentNullException(nameof(handleAction));
            _useLabels = useLabels ?? throw new ArgumentNullException(nameof(useLabels));
            _flow.Screens.Changed += UpdateMode;
        }

        public void Dispose() => _flow.Screens.Changed -= UpdateMode;

        /// <summary>À appeler une fois par frame, juste après la lecture des touches.</summary>
        public void Tick()
        {
            UpdateLabels();
            UpdateMode();
            foreach (UiAction action in Actions)
            {
                if (!WasPressed(action))
                {
                    continue;
                }

                if (action == UiAction.Cancel)
                {
                    _flow.HandleEscape();
                }
                else
                {
                    _handleAction(action);
                }
            }

            UpdateMode();
        }

        private bool WasPressed(UiAction action)
        {
            switch (action)
            {
                case UiAction.Up:
                    return _input.Navigation == NavigationDirection.Up;
                case UiAction.Down:
                    return _input.Navigation == NavigationDirection.Down;
                case UiAction.Left:
                    return _input.Navigation == NavigationDirection.Left;
                case UiAction.Right:
                    return _input.Navigation == NavigationDirection.Right;
                case UiAction.Submit:
                    return _input.SubmitPressed;
                case UiAction.Cancel:
                    return _input.CancelPressed || _input.PausePressed;
                case UiAction.Inventory:
                    return _input.InventoryPressed;
                case UiAction.NextTab:
                    return _input.NextTabPressed;
                case UiAction.PreviousTab:
                    return _input.PreviousTabPressed;
                case UiAction.Interact:
                    return _input.InteractPressed;
                case UiAction.Journal:
                    return _input.JournalPressed;
                case UiAction.Accept:
                    return _input.AcceptPressed;
                case UiAction.Refuse:
                    return _input.RefusePressed;
                case UiAction.PreviousImage:
                    return _input.PreviousImagePressed;
                default:
                    return false;
            }
        }

        private void UpdateLabels()
        {
            bool usesGamepad = _input.UsesGamepad;
            int labelsVersion = _input.LabelsVersion;
            if (_usesGamepad != usesGamepad || _labelsVersion != labelsVersion)
            {
                _usesGamepad = usesGamepad;
                _labelsVersion = labelsVersion;
                _useLabels(LabelsOf(usesGamepad));
            }
        }

        // À part : une lambda qui capture une variable de UpdateLabels lui ferait créer un objet à chaque image.
        private Func<InputButtons, string> LabelsOf(bool usesGamepad) =>
            button => _input.GetLabel(button, usesGamepad);

        // SwitchTo et TextEntry vident la frame en cours : ne les toucher que s'ils changent. SwitchTo d'abord,
        // la saisie de texte exige le mode Interface.
        private void UpdateMode()
        {
            var screen = _flow.Screens.Current as UiScreen;
            InputMode mode = _flow.WorldAdvances ? InputMode.Game : InputMode.Interface;
            ScreenToggle toggle = ToggleOf(screen);
            if (_input.Mode != mode || _toggle != toggle)
            {
                _toggle = toggle;
                _input.SwitchTo(mode, toggle);
            }

            bool isTextEntry = mode == InputMode.Interface && screen != null && screen.IsTextEntry;
            if (_input.TextEntry != isTextEntry)
            {
                _input.TextEntry = isTextEntry;
            }
        }

        private static ScreenToggle ToggleOf(UiScreen? screen)
        {
            switch (screen?.ToggleAction)
            {
                case UiAction.Interact: return ScreenToggle.Interact;
                case UiAction.Inventory: return ScreenToggle.Inventory;
                case UiAction.Journal: return ScreenToggle.Journal;
                default: return ScreenToggle.None;
            }
        }
    }
}
