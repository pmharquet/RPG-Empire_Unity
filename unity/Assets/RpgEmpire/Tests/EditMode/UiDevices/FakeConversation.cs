using RpgEmpire.Runtime.UI.Dialogue.Contracts;

namespace RpgEmpire.Tests.EditMode.UiDevices
{
    /// <summary>Une réplique puis un choix ; passer le choix vaut refus, comme dans le domaine.</summary>
    internal sealed class FakeConversation : IConversation
    {
        public const string Greeting = "Bonjour.";
        public const string Offer = "Acceptez-vous ?";

        private readonly string[] _lines = { Greeting, Offer };
        private int _index;

        public string Speaker => "Damien";

        public string? CurrentText => _index < _lines.Length ? _lines[_index] : null;

        public bool HasChoice => CurrentText == Offer;

        /// <summary>Nul tant que le joueur n'a pas choisi.</summary>
        public bool? IsAccepted { get; private set; }

        public void Advance()
        {
            if (HasChoice)
            {
                Refuse();
            }
            else
            {
                _index++;
            }
        }

        public void Accept() => Answer(true);

        public void Refuse() => Answer(false);

        private void Answer(bool isAccepted)
        {
            IsAccepted = isAccepted;
            _index = _lines.Length;
        }
    }
}
