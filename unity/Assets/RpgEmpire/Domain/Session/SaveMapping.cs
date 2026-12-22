using System;
using System.Collections.Generic;
using RpgEmpire.Domain.Combat;
using RpgEmpire.Domain.Items;
using RpgEmpire.Domain.Quests;
using RpgEmpire.Domain.Save;

namespace RpgEmpire.Domain.Session
{
    /// <summary>Adaptateurs entre l'état des sous-domaines et les DTO de sauvegarde.</summary>
    internal static class SaveMapping
    {
        public static List<SaveItem> ToSave(InventoryState state)
        {
            var items = new List<SaveItem>();
            foreach (ItemStackState stack in state.Items)
            {
                items.Add(new SaveItem
                {
                    ItemId = stack.ItemId,
                    Quantity = stack.Quantity,
                    Equipped = state.EquippedItemIds.Contains(stack.ItemId)
                });
            }

            return items;
        }

        public static InventoryState ToInventoryState(List<SaveItem> items)
        {
            var state = new InventoryState();
            foreach (SaveItem item in items)
            {
                state.Items.Add(new ItemStackState { ItemId = item.ItemId, Quantity = item.Quantity });
                if (item.Equipped)
                {
                    state.EquippedItemIds.Add(item.ItemId);
                }
            }

            return state;
        }

        public static List<SaveQuest> ToSave(QuestJournalSnapshot snapshot)
        {
            var quests = new List<SaveQuest>();
            foreach (QuestSnapshot quest in snapshot.Quests)
            {
                quests.Add(new SaveQuest
                {
                    QuestId = quest.Id,
                    State = ToSave(quest.State),
                    Progress = quest.Progress,
                    TimesTurnedIn = quest.TimesTurnedIn
                });
            }

            return quests;
        }

        public static QuestJournalSnapshot ToQuestSnapshot(List<SaveQuest> quests)
        {
            var snapshot = new QuestJournalSnapshot();
            foreach (SaveQuest quest in quests)
            {
                snapshot.Quests.Add(new QuestSnapshot
                {
                    Id = quest.QuestId,
                    State = ToQuestState(quest.State),
                    Progress = quest.Progress,
                    TimesTurnedIn = quest.TimesTurnedIn
                });
            }

            return snapshot;
        }

        public static string ToSave(Facing facing)
        {
            switch (facing)
            {
                case Facing.Up: return SaveFacing.Up;
                case Facing.Down: return SaveFacing.Down;
                case Facing.Left: return SaveFacing.Left;
                case Facing.Right: return SaveFacing.Right;
                default: throw new ArgumentOutOfRangeException(nameof(facing), facing, "Orientation inconnue.");
            }
        }

        /// <summary>PlayerCombat ne se restaure pas directement : on lui fait jouer une frame de durée nulle.</summary>
        public static void RestoreCombat(PlayerCombat combat, string facing, int weaponSet)
        {
            var input = new PlayerInput(move: ToFacing(facing).ToVector(), selectedSet: weaponSet - 1);
            combat.Tick(0f, input, default);
            combat.Tick(0f, default, default);
        }

        public static List<SaveHerb> Copy(IEnumerable<SaveHerb> herbs)
        {
            var copy = new List<SaveHerb>();
            foreach (SaveHerb herb in herbs)
            {
                copy.Add(new SaveHerb { HerbId = herb.HerbId, RemainingSeconds = herb.RemainingSeconds });
            }

            return copy;
        }

        private static string ToSave(QuestState state)
        {
            switch (state)
            {
                case QuestState.Available: return SaveQuestState.Available;
                case QuestState.Accepted: return SaveQuestState.Accepted;
                case QuestState.Ready: return SaveQuestState.Ready;
                case QuestState.TurnedIn: return SaveQuestState.Completed;
                default: throw new ArgumentOutOfRangeException(nameof(state), state, "État de quête inconnu.");
            }
        }

        private static QuestState ToQuestState(string state)
        {
            switch (state)
            {
                case SaveQuestState.Available: return QuestState.Available;
                case SaveQuestState.Accepted: return QuestState.Accepted;
                case SaveQuestState.Ready: return QuestState.Ready;
                case SaveQuestState.Completed: return QuestState.TurnedIn;
                default: throw new ArgumentException($"État de quête inconnu : {state}.", nameof(state));
            }
        }

        private static Facing ToFacing(string facing)
        {
            switch (facing)
            {
                case SaveFacing.Up: return Facing.Up;
                case SaveFacing.Down: return Facing.Down;
                case SaveFacing.Left: return Facing.Left;
                case SaveFacing.Right: return Facing.Right;
                default: throw new ArgumentException($"Orientation inconnue : {facing}.", nameof(facing));
            }
        }
    }
}
