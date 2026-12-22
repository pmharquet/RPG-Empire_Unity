using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace RpgEmpire.Tests.PlayMode.Journeys
{
    /// <summary>
    /// Objets, maillages et matériaux en mémoire, comptés par nom. Unity ne libère pas seul ceux que le code crée : un
    /// compte qui monte d'une partie à l'autre est une fuite.
    /// </summary>
    internal sealed class SceneInventory
    {
        private readonly SortedDictionary<string, int> _counts = new SortedDictionary<string, int>();

        private SceneInventory()
        {
        }

        public static SceneInventory Take()
        {
            var inventory = new SceneInventory();

            // Sans scène, c'est un prefab du projet.
            inventory.Add("objet", Resources.FindObjectsOfTypeAll<GameObject>().Where(item => item.scene.IsValid()));
            inventory.Add("maillage", Resources.FindObjectsOfTypeAll<Mesh>());
            inventory.Add("matériau", Resources.FindObjectsOfTypeAll<Material>());
            return inventory;
        }

        /// <summary>Ce qui est plus nombreux qu'avant ; vide si rien n'est resté.</summary>
        public string GrowthSince(SceneInventory before) => string.Join(" ; ", _counts
            .Select(entry => (
                Name: entry.Key,
                Was: before._counts.TryGetValue(entry.Key, out int was) ? was : 0,
                Now: entry.Value))
            .Where(entry => entry.Now > entry.Was)
            .Select(entry => $"{entry.Name} : {entry.Was} -> {entry.Now}"));

        private void Add(string kind, IEnumerable<Object> items)
        {
            foreach (Object item in items)
            {
                string key = $"{kind} {item.name}";
                _counts[key] = _counts.TryGetValue(key, out int count) ? count + 1 : 1;
            }
        }
    }
}
