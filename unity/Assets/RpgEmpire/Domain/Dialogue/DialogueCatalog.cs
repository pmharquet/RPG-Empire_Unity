#nullable enable

using System;
using System.Collections.Generic;

namespace RpgEmpire.Domain.Dialogue
{
    /// <summary>Choisit le dialogue d'un PNJ selon l'état des quêtes.</summary>
    public sealed class DialogueCatalog
    {
        private readonly List<DialogueDefinition> _dialogues = new List<DialogueDefinition>();

        /// <exception cref="ArgumentException">Une définition est incohérente.</exception>
        public DialogueCatalog(IEnumerable<DialogueDefinition> dialogues)
        {
            if (dialogues == null)
            {
                throw new ArgumentNullException(nameof(dialogues));
            }

            var ids = new HashSet<string>();
            var triggers = new HashSet<(string, int?, DialogueQuestState?)>();
            foreach (var dialogue in dialogues)
            {
                Validate(dialogue);
                if (!ids.Add(dialogue.Id))
                {
                    throw Invalid(dialogue, "identifiant en double");
                }

                if (dialogue.Unused)
                {
                    continue;
                }

                if (!triggers.Add((dialogue.NpcId, dialogue.QuestId, dialogue.QuestState)))
                {
                    throw Invalid(dialogue, "même PNJ et même condition qu'un autre dialogue");
                }

                _dialogues.Add(dialogue);
            }
        }

        /// <summary>
        /// Commence une nouvelle conversation à la première réplique. Un dialogue lié à l'état d'une quête
        /// passe avant le dialogue sans condition. Renvoie false si le PNJ n'a rien à dire.
        /// </summary>
        public bool TryStart(string npcId, Func<int, DialogueQuestState> questState, out Conversation? conversation)
        {
            if (questState == null)
            {
                throw new ArgumentNullException(nameof(questState));
            }

            DialogueDefinition? selected = null;
            foreach (var dialogue in _dialogues)
            {
                if (dialogue.NpcId != npcId)
                {
                    continue;
                }

                if (dialogue.QuestState == null)
                {
                    selected ??= dialogue;
                }
                else if (questState(dialogue.QuestId!.Value) == dialogue.QuestState)
                {
                    selected = dialogue;
                    break;
                }
            }

            conversation = selected == null ? null : new Conversation(selected);
            return conversation != null;
        }

        private static void Validate(DialogueDefinition dialogue)
        {
            if (string.IsNullOrEmpty(dialogue.Id) || string.IsNullOrEmpty(dialogue.NpcId))
            {
                throw Invalid(dialogue, "identifiant manquant");
            }

            var offersQuest = dialogue.Outcome == DialogueResultKind.QuestOffer;
            var needsQuest = offersQuest
                || dialogue.Outcome == DialogueResultKind.QuestTurnIn
                || dialogue.QuestState != null;
            if (needsQuest && dialogue.QuestId == null)
            {
                throw Invalid(dialogue, "quête manquante");
            }

            for (var i = 0; i < dialogue.Lines.Count; i++)
            {
                var line = dialogue.Lines[i];
                if (string.IsNullOrWhiteSpace(line.Text))
                {
                    throw Invalid(dialogue, "réplique vide");
                }

                if (line.Choice && i < dialogue.Lines.Count - 1)
                {
                    throw Invalid(dialogue, "choix ailleurs que sur la dernière réplique");
                }
            }

            var hasChoice = dialogue.Lines.Count > 0 && dialogue.Lines[dialogue.Lines.Count - 1].Choice;
            if (offersQuest && !hasChoice)
            {
                throw Invalid(dialogue, "quête proposée sans choix");
            }
        }

        private static ArgumentException Invalid(DialogueDefinition dialogue, string reason) =>
            new ArgumentException($"Dialogue « {dialogue.Id} » : {reason}.");
    }
}
