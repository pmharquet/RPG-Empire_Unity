#nullable enable

using System;

namespace RpgEmpire.Domain.Dialogue
{
    /// <summary>Déroulement d'un dialogue, de la première réplique à son résultat.</summary>
    public sealed class Conversation
    {
        private readonly DialogueDefinition _definition;
        private int _index;

        public Conversation(DialogueDefinition definition)
        {
            _definition = definition ?? throw new ArgumentNullException(nameof(definition));
            if (definition.Lines.Count == 0)
            {
                FinishWithOutcome();
            }
        }

        public string NpcId => _definition.NpcId;

        /// <summary>Réplique affichée ; null une fois la conversation finie.</summary>
        public string? CurrentText => IsFinished ? null : _definition.Lines[_index].Text;

        /// <summary>Accepter et refuser ne sont possibles que sur la réplique qui porte le choix.</summary>
        public bool HasChoice => !IsFinished && _definition.Lines[_index].Choice;

        public bool IsFinished => Result.HasValue;

        /// <summary>Null tant que la conversation n'est pas finie.</summary>
        public DialogueResult? Result { get; private set; }

        /// <summary>Réplique suivante, ou fin après la dernière. Passer un choix sans répondre vaut refus.</summary>
        public void Advance()
        {
            if (IsFinished)
            {
                return;
            }

            if (HasChoice)
            {
                Close();
            }
            else if (_index < _definition.Lines.Count - 1)
            {
                _index++;
            }
            else
            {
                FinishWithOutcome();
            }
        }

        /// <summary>Sans effet, et renvoie false, si la réplique courante ne porte pas de choix.</summary>
        public bool Accept()
        {
            if (!HasChoice)
            {
                return false;
            }

            FinishWithOutcome();
            return true;
        }

        /// <summary>Sans effet, et renvoie false, si la réplique courante ne porte pas de choix.</summary>
        public bool Decline()
        {
            if (!HasChoice)
            {
                return false;
            }

            Close();
            return true;
        }

        /// <summary>Interrompt la conversation sans conséquence.</summary>
        public void Close()
        {
            if (!IsFinished)
            {
                Result = new DialogueResult(DialogueResultKind.Close);
            }
        }

        private void FinishWithOutcome()
        {
            var kind = _definition.Outcome;
            var concernsQuest = kind == DialogueResultKind.QuestOffer || kind == DialogueResultKind.QuestTurnIn;
            Result = new DialogueResult(kind, concernsQuest ? _definition.QuestId : null);
        }
    }
}
