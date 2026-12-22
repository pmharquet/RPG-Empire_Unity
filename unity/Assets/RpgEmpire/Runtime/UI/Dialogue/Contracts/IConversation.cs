namespace RpgEmpire.Runtime.UI.Dialogue.Contracts
{
    /// <summary>
    /// Conversation en cours. Le domaine la déroule et décide de son issue ; l'interface affiche la réplique
    /// courante et transmet les choix.
    /// </summary>
    public interface IConversation
    {
        /// <summary>Nom affiché tel quel, suivi de « : ».</summary>
        string Speaker { get; }

        /// <summary>Réplique courante ; nul une fois la conversation finie.</summary>
        string? CurrentText { get; }

        /// <summary>Vrai si la réplique courante attend d'accepter ou de refuser.</summary>
        bool HasChoice { get; }

        void Advance();

        void Accept();

        void Refuse();
    }
}
