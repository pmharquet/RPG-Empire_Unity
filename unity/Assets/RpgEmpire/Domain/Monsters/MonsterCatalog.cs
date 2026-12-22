using System;
using System.Collections.Generic;

namespace RpgEmpire.Domain.Monsters
{
    /// <summary>Tous les types de monstres et leurs réglages communs, validés.</summary>
    public sealed class MonsterCatalog
    {
        private readonly Dictionary<string, MonsterDefinition> _byId;

        /// <exception cref="ArgumentException">Donnée absente, incohérente ou en double.</exception>
        public MonsterCatalog(MonsterCatalogData data)
        {
            Ai = new MonsterAiSettings(data.Ai);

            // Les noms du calque Tiled se lisent sans tenir compte de la casse (MOB-01).
            _byId = new Dictionary<string, MonsterDefinition>(StringComparer.OrdinalIgnoreCase);
            foreach (MonsterData monster in data.Monsters)
            {
                var definition = new MonsterDefinition(monster, Ai);
                DataCheck.That(_byId.TryAdd(definition.Id, definition), definition.Id, "identifiant en double");
            }
        }

        public MonsterAiSettings Ai { get; }

        public IReadOnlyCollection<MonsterDefinition> All => _byId.Values;

        public MonsterDefinition Get(string id) =>
            TryGet(id, out MonsterDefinition? definition) ? definition! : throw new KeyNotFoundException($"Monstre « {id} » inconnu.");

        public bool TryGet(string id, out MonsterDefinition? definition) => _byId.TryGetValue(id, out definition);
    }
}
