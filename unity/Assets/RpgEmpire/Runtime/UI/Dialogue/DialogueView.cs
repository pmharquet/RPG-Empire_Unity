using RpgEmpire.Runtime.UI.Common;
using UnityEngine.UIElements;
using UnityEngine.UIElements.Experimental;

namespace RpgEmpire.Runtime.UI.Dialogue
{
    /// <summary>Boîte de dialogue. Fait elle-même avancer le texte : ne pas appeler Tick ailleurs.</summary>
    public sealed class DialogueView : UiScreenView
    {
        private const long TickMilliseconds = 16;
        private const int TextWidth = 430;

        // À la manette, seul Retour refuse.
        private const string Answers = " [{Accept} = Oui / {Refuse|Back} = Non]";
        private const string AcceptLink = "accept";
        private const string RefuseLink = "refuse";
        private const string RawStart = "<noparse>";
        private const string RawEnd = "</noparse>";
        private const string HiddenStart = RawEnd + "<alpha=#00>" + RawStart;

        private readonly DialoguePresenter _presenter;
        private readonly KeyHints _hints;
        private readonly Label _speaker;
        private readonly Label _text;
        private readonly IVisualElementScheduledItem _ticker;
        private string? _pressedLink;

        // Réplique affichée, nulle cadre fermé, et son texte entièrement révélé.
        private string? _line;
        private bool _canAnswer;
        private string _revealed = string.Empty;

        public DialogueView(VisualElement root, DialoguePresenter presenter, KeyHints hints)
            : base(root, presenter)
        {
            _presenter = presenter;
            _hints = hints;
            _speaker = Root.Require<Label>("speaker");
            _text = Root.Require<Label>("text");

            // L'appui vise d'abord tout l'écran, puis la réponse sous le pointeur ; le clic vient ensuite.
            Root.RegisterCallback<PointerDownEvent>(_ => _pressedLink = null, TrickleDown.TrickleDown);
            _text.RegisterCallback<PointerDownLinkTagEvent>(evt => _pressedLink = evt.linkID);
            Root.RegisterCallback<ClickEvent>(_ => OnClick());
            _ticker = Root.schedule
                .Execute(time => presenter.Tick(time.deltaTime / 1000f))
                .Every(TickMilliseconds);
        }

        public override void Dispose()
        {
            _ticker.Pause();
            base.Dispose();
        }

        protected override void Render()
        {
            // Une lettre de plus ne change ni les touches citées, ni les retours à la ligne.
            if (_presenter.Line == _line && _presenter.CanAnswer == _canAnswer)
            {
                _text.text = HideRest();
                return;
            }

            _line = _presenter.Line;
            _canAnswer = _presenter.CanAnswer;
            _speaker.text = $"{_presenter.Speaker} :";
            _hints.SetText(_text, _canAnswer ? _line + Answers : _line, Format);
        }

        protected override void OnHidden() => _line = null;

        // Rappelé aussi quand le joueur change de périphérique, au milieu d'une réplique.
        private string Format(string text)
        {
            string wrapped = WindowText.Wrap(text, TextWidth);
            _revealed = _canAnswer ? AddLinks(wrapped) : RawStart + wrapped + RawEnd;
            return HideRest();
        }

        // La suite est présente mais transparente.
        private string HideRest()
        {
            int hidden = _presenter.HiddenLength;
            return hidden == 0 ? _revealed : _revealed.Insert(_revealed.Length - RawEnd.Length - hidden, HiddenStart);
        }

        // Les deux réponses se cliquent aussi.
        private static string AddLinks(string text)
        {
            int accept = text.LastIndexOf('[');
            int refuse = text.LastIndexOf('/');
            return $"{RawStart}{text.Substring(0, accept)}{RawEnd}"
                + $"<link=\"{AcceptLink}\">{text.Substring(accept, refuse - accept)}</link>"
                + $"<link=\"{RefuseLink}\">{text.Substring(refuse)}</link>";
        }

        private void OnClick()
        {
            switch (_pressedLink)
            {
                case AcceptLink:
                    _presenter.Accept();
                    break;
                case RefuseLink:
                    _presenter.Refuse();
                    break;
                default:
                    _presenter.Advance();
                    break;
            }
        }
    }
}
