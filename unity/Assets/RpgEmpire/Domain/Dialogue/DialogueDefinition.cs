#nullable enable

using System.Collections.Generic;

namespace RpgEmpire.Domain.Dialogue
{
    /// <summary>État d'une quête vu par les dialogues.</summary>
    public enum DialogueQuestState
    {
        Available,
        InProgress,
        ReadyToTurnIn,
        TurnedIn
    }

    /// <summary>Contenu de Data/dialogues.json.</summary>
    public sealed class DialogueFile
    {
        public int Version { get; set; }
        public List<DialogueDefinition> Dialogues { get; set; } = new List<DialogueDefinition>();
    }

    public sealed class DialogueDefinition
    {
        public string Id { get; set; } = "";
        public string NpcId { get; set; } = "";

        /// <summary>Texte conservé mais jamais joué (Radagast).</summary>
        public bool Unused { get; set; }

        public int? QuestId { get; set; }

        /// <summary>État de <see cref="QuestId"/> pour lequel ce dialogue est joué ; null : toujours.</summary>
        public DialogueQuestState? QuestState { get; set; }

        /// <summary>
        /// Résultat obtenu en acceptant le choix s'il y en a un, sinon en passant la dernière réplique.
        /// </summary>
        public DialogueResultKind Outcome { get; set; }

        /// <summary>Peut être vide : le résultat est alors immédiat (marchand).</summary>
        public List<DialogueLine> Lines { get; set; } = new List<DialogueLine>();
    }

    public sealed class DialogueLine
    {
        public string Text { get; set; } = "";

        /// <summary>La réplique propose d'accepter ou de refuser. Admis sur la dernière seulement.</summary>
        public bool Choice { get; set; }
    }
}
