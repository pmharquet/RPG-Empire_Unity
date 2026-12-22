#nullable enable

using System;
using RpgEmpire.Domain.Dialogue;

namespace RpgEmpire.Runtime.Interaction
{
    /// <summary>Effets des interactions sur le reste du jeu, à brancher sur les quêtes, la boutique et l'interface.</summary>
    public interface IInteractionOutcomes
    {
        /// <summary>État de la quête, pour choisir la variante du dialogue.</summary>
        DialogueQuestState GetQuestState(int questId);

        /// <summary>Le joueur a accepté la quête proposée.</summary>
        void AcceptQuest(int questId);

        void TurnInQuest(int questId);

        void OpenShop();

        void OpenQuestBoard();

        void OpenSlideshow();

        /// <summary>Une herbe vient d'être ajoutée à la réserve.</summary>
        void HerbHarvested(string spotId);
    }

    /// <summary>Affiche une conversation et y répercute les touches.</summary>
    public interface IConversationView
    {
        /// <summary>
        /// Coupe les entrées du monde et montre la conversation. Une fois celle-ci finie et le cadre fermé,
        /// appelle <paramref name="closed"/>, qui applique le résultat.
        /// </summary>
        void Show(NpcDefinition npc, Conversation conversation, Action closed);
    }
}
