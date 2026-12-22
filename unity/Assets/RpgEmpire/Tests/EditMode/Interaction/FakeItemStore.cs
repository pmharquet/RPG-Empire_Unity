#nullable enable

using System.Collections.Generic;
using RpgEmpire.Domain.Items;

namespace RpgEmpire.Tests.EditMode.Interaction
{
    internal sealed class FakeItemStore : IItemStore
    {
        private readonly Dictionary<string, int> _items = new Dictionary<string, int>();

        public int Count(string itemId) => _items.TryGetValue(itemId, out int count) ? count : 0;

        public void Add(string itemId, int quantity) => _items[itemId] = Count(itemId) + quantity;

        public bool TryRemove(string itemId, int quantity)
        {
            if (Count(itemId) < quantity)
            {
                return false;
            }

            _items[itemId] -= quantity;
            return true;
        }
    }
}
