using System;
using RpgEmpire.Runtime.UI.Common;
using RpgEmpire.Runtime.UI.Dialogue.Contracts;

namespace RpgEmpire.Runtime.UI.Dialogue
{
    /// <summary>Affiche la réplique courante d'une conversation, lettre à lettre si l'option est active.</summary>
    public sealed class DialoguePresenter : UiScreen
    {
        private readonly IDialogueSettings _settings;
        private readonly TextReveal _reveal = new TextReveal();
        private IConversation? _conversation;
        private Action? _closed;

        public DialoguePresenter(UiScreenStack screens, IDialogueSettings settings)
            : base(screens)
        {
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        }

        public string Speaker => _conversation?.Speaker ?? string.Empty;

        /// <summary>Réplique courante entière, révélée ou non.</summary>
        public string Line => IsOpen ? _reveal.Text : string.Empty;

        public string VisibleText => IsOpen ? _reveal.Visible : string.Empty;

        /// <summary>Longueur de la fin de la réplique, pas encore révélée.</summary>
        public int HiddenLength => IsOpen ? _reveal.HiddenLength : 0;

        /// <summary>Accepter et refuser ne sont possibles que sur un choix entièrement affiché (BUG-09).</summary>
        public bool CanAnswer => IsOpen && _reveal.IsComplete && _conversation != null && _conversation.HasChoice;

        /// <summary>Ouvre une conversation à sa réplique courante ; interrompt celle en cours.</summary>
        /// <param name="closed">
        /// Appelé une fois, cadre fermé : conversation finie, ou interrompue par Échap. Peut ouvrir un autre écran.
        /// </param>
        public void Open(IConversation conversation, Action? closed = null)
        {
            if (conversation == null)
            {
                throw new ArgumentNullException(nameof(conversation));
            }

            Close();
            _conversation = conversation;
            _closed = closed;
            OpenOnStack();
            ShowCurrentLine();
        }

        /// <summary>Affiche toute la réplique, sinon passe à la suivante.</summary>
        public void Advance()
        {
            if (!IsOpen)
            {
                return;
            }

            if (_reveal.IsComplete)
            {
                _conversation?.Advance();
                ShowCurrentLine();
            }
            else
            {
                _reveal.Complete();
                NotifyChanged();
            }
        }

        public void Accept()
        {
            if (CanAnswer)
            {
                _conversation?.Accept();
                ShowCurrentLine();
            }
        }

        public void Refuse()
        {
            if (CanAnswer)
            {
                _conversation?.Refuse();
                ShowCurrentLine();
            }
        }

        public void Tick(float deltaSeconds)
        {
            if (!IsOpen || _reveal.IsComplete)
            {
                return;
            }

            if (!_settings.ProgressiveText)
            {
                _reveal.Complete();
            }
            else if (!_reveal.Advance(_settings.CharactersPerSecond * deltaSeconds))
            {
                return;
            }

            NotifyChanged();
        }

        protected override bool HandleAction(UiAction action)
        {
            switch (action)
            {
                case UiAction.Submit:
                case UiAction.Use:
                    Advance();
                    return true;
                case UiAction.Accept:
                    Accept();
                    return true;
                case UiAction.Refuse:
                    Refuse();
                    return true;
                default:
                    return false;
            }
        }

        // Oublier la conversation d'abord : la suite peut en ouvrir une autre.
        protected override void OnClosed()
        {
            Action? closed = _closed;
            _conversation = null;
            _closed = null;
            closed?.Invoke();
        }

        private void ShowCurrentLine()
        {
            string? text = _conversation?.CurrentText;
            if (text == null)
            {
                Close();
                return;
            }

            _reveal.Start(text);
            if (!_settings.ProgressiveText)
            {
                _reveal.Complete();
            }

            NotifyChanged();
        }
    }
}
