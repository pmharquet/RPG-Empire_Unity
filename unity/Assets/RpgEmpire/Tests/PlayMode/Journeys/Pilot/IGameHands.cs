namespace RpgEmpire.Tests.PlayMode.Journeys
{
    /// <summary>Seul moyen d'agir du pilote : les périphériques, jamais une méthode du jeu.</summary>
    public interface IGameHands
    {
        void Press(PhysicalKey key);

        void Release(PhysicalKey key);

        /// <summary>Vrai quand un champ de texte a le clavier. Sinon, les lettres frappées sont perdues.</summary>
        bool CanType { get; }

        /// <summary>Frappe un caractère, comme au clavier, dans le champ qui a le clavier.</summary>
        /// <exception cref="System.InvalidOperationException">Aucun champ n'a le clavier.</exception>
        void Type(char character);
    }
}
