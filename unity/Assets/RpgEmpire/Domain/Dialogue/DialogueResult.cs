#nullable enable

namespace RpgEmpire.Domain.Dialogue
{
    public enum DialogueResultKind
    {
        /// <summary>Fermeture sans effet.</summary>
        Close,

        /// <summary>Le joueur a accepté la quête proposée.</summary>
        QuestOffer,

        /// <summary>Le joueur rend la quête.</summary>
        QuestTurnIn,

        OpenShop
    }

    /// <summary>Issue d'une conversation, à appliquer par l'appelant.</summary>
    public readonly struct DialogueResult
    {
        public DialogueResult(DialogueResultKind kind, int? questId = null)
        {
            Kind = kind;
            QuestId = questId;
        }

        public DialogueResultKind Kind { get; }

        /// <summary>Renseigné pour <see cref="DialogueResultKind.QuestOffer"/> et <see cref="DialogueResultKind.QuestTurnIn"/>.</summary>
        public int? QuestId { get; }
    }
}
