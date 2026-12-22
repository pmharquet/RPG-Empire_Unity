using System;
using System.Collections.Generic;
using RpgEmpire.Domain.Items;
using RpgEmpire.Domain.Quests;

namespace RpgEmpire.Tests.EditMode.Quests
{
    internal static class QuestFixtures
    {
        public const string Coin = "piece-astrale";
        public const string GoblinHide = "peau-gobelin";
        public const string DukeId = "duc-michel";
        public static readonly QuestPlace Duke = QuestPlace.Npc(DukeId);

        /// <summary>Les huit quêtes du jeu, avec les règles retenues.</summary>
        public static QuestCatalog GameCatalog()
        {
            return new QuestCatalog(new[]
            {
                Quest(1, QuestObjective.OwnItems(GoblinHide, 10), 180, true, Duke),
                Quest(2, QuestObjective.OwnItems("herbe-soin", 5), 100),
                Quest(3, QuestObjective.KillMonsters("rabbit", 5), 150),
                Quest(4, QuestObjective.KillMonsters("rabbit-horned", 5), 250),
                Quest(5, QuestObjective.OwnItems("oreille-gobelin", 5), 380),
                Quest(6, QuestObjective.OwnItems("peau-orc", 5), 850),
                Quest(7, QuestObjective.KillMonsters("rabbit", 10), 50),
                Quest(8, QuestObjective.OwnItems("pioche", 5), 200, true)
            });
        }

        public static QuestDefinition Quest(
            int id, QuestObjective objective, int coins, bool unique = false, QuestPlace? place = null)
        {
            place = place ?? QuestPlace.Board;
            return new QuestDefinition(
                id, "Quête " + id, "Description", "Auteur", unique, place, place, objective, new QuestReward(Coin, coins));
        }
    }

    internal sealed class FakeItemStore : IItemStore
    {
        private readonly Dictionary<string, int> _counts = new Dictionary<string, int>();

        public Action? Changed { get; set; }

        /// <summary>Objet dont l'ajout échoue.</summary>
        public string? RejectedItemId { get; set; }

        public bool RefuseRemoval { get; set; }

        public int Count(string itemId)
        {
            return _counts.TryGetValue(itemId, out int count) ? count : 0;
        }

        public void Add(string itemId, int quantity)
        {
            if (itemId == RejectedItemId)
            {
                throw new InvalidOperationException("Ajout refusé.");
            }

            _counts[itemId] = Count(itemId) + quantity;
            Changed?.Invoke();
        }

        public bool TryRemove(string itemId, int quantity)
        {
            if (RefuseRemoval || Count(itemId) < quantity)
            {
                return false;
            }

            _counts[itemId] = Count(itemId) - quantity;
            Changed?.Invoke();
            return true;
        }
    }
}
