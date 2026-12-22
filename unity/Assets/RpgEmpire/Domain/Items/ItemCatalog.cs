using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;

namespace RpgEmpire.Domain.Items
{
    /// <summary>Toutes les définitions d'objets, dans l'ordre des données.</summary>
    public sealed class ItemCatalog
    {
        private readonly List<ItemDefinition> _items = new List<ItemDefinition>();
        private readonly Dictionary<string, ItemDefinition> _byId = new Dictionary<string, ItemDefinition>(StringComparer.Ordinal);

        public ItemCatalog(IEnumerable<ItemDefinition> items)
        {
            if (items == null)
            {
                throw new ArgumentNullException(nameof(items));
            }

            foreach (var item in items)
            {
                if (item == null)
                {
                    throw new ArgumentException("Définition d'objet nulle.", nameof(items));
                }

                if (!_byId.TryAdd(item.Id, item))
                {
                    throw new ArgumentException($"Objet « {item.Id} » défini deux fois.", nameof(items));
                }

                _items.Add(item);
            }

            Items = _items.AsReadOnly();
        }

        public IReadOnlyList<ItemDefinition> Items { get; }

        public bool TryGet(string? itemId, [NotNullWhen(true)] out ItemDefinition? item)
        {
            item = null;
            return itemId != null && _byId.TryGetValue(itemId, out item);
        }

        /// <exception cref="ArgumentException">Objet inconnu.</exception>
        public ItemDefinition Get(string itemId)
        {
            return TryGet(itemId, out var item)
                ? item
                : throw new ArgumentException($"Objet inconnu : « {itemId} ».", nameof(itemId));
        }
    }
}
