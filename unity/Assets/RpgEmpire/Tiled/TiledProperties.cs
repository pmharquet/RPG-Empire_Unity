using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;

namespace RpgEmpire.Tiled
{
    /// <summary>Propriétés personnalisées typées : string, int, float (double en C#) ou bool.</summary>
    public sealed class TiledProperties
    {
        public static readonly TiledProperties Empty = new TiledProperties(new Dictionary<string, object>());

        private readonly IReadOnlyDictionary<string, object> _values;

        internal TiledProperties(IReadOnlyDictionary<string, object> values) => _values = values;

        public int Count => _values.Count;

        public IEnumerable<string> Names => _values.Keys;

        public bool Contains(string name) => _values.ContainsKey(name);

        /// <summary>Faux si la propriété est absente ; exception si elle existe avec un autre type.</summary>
        public bool TryGet<T>(string name, [MaybeNullWhen(false)] out T value)
        {
            if (!_values.TryGetValue(name, out object raw))
            {
                value = default;
                return false;
            }

            if (!(raw is T typed))
            {
                throw new InvalidCastException(
                    $"La propriété « {name} » est de type {raw.GetType().Name}, pas {typeof(T).Name}.");
            }

            value = typed;
            return true;
        }

        public T Get<T>(string name) => TryGet(name, out T? value)
            ? value!
            : throw new KeyNotFoundException($"Propriété « {name} » absente.");
    }
}
