#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using RpgEmpire.Domain.Common;
using RpgEmpire.Domain.Items;
using RpgEmpire.Domain.Save;

namespace RpgEmpire.Runtime.Interaction
{
    public sealed class HerbSpot
    {
        public HerbSpot(string id, MapPosition position)
        {
            Id = id;
            Position = position;
        }

        public string Id { get; }

        public MapPosition Position { get; }
    }

    /// <summary>Herbes de soin récoltables et leur repousse.</summary>
    public sealed class HerbPatches
    {
        public const string ItemId = "herbe-soin";
        public const float RegrowthSeconds = (float)SaveValidator.HerbRegrowSeconds;

        private readonly HerbSpot[] _spots;
        private readonly Dictionary<string, float> _remaining = new Dictionary<string, float>();

        public HerbPatches(IEnumerable<HerbSpot> spots)
        {
            _spots = spots.ToArray();
            foreach (HerbSpot spot in _spots)
            {
                _remaining.Add(spot.Id, 0f);
            }
        }

        public IReadOnlyList<HerbSpot> Spots => _spots;

        public bool IsGrown(string spotId) => _remaining.TryGetValue(spotId, out float remaining) && remaining <= 0f;

        /// <summary>Ajoute une herbe à la réserve. Renvoie false si l'herbe n'a pas repoussé.</summary>
        public bool TryHarvest(string spotId, IItemStore items)
        {
            if (!IsGrown(spotId))
            {
                return false;
            }

            items.Add(ItemId, 1);
            _remaining[spotId] = RegrowthSeconds;
            return true;
        }

        public void Tick(float deltaSeconds)
        {
            // Appelé à chaque image : le tableau se parcourt sans allouer, et les herbes poussées sont passées.
            foreach (HerbSpot spot in _spots)
            {
                float remaining = _remaining[spot.Id];
                if (remaining > 0f)
                {
                    _remaining[spot.Id] = Math.Max(0f, remaining - deltaSeconds);
                }
            }
        }

        /// <summary>Seules les herbes qui repoussent sont listées.</summary>
        public List<SaveHerb> Capture() => Spots
            .Where(spot => !IsGrown(spot.Id))
            .Select(spot => new SaveHerb { HerbId = spot.Id, RemainingSeconds = _remaining[spot.Id] })
            .ToList();

        /// <summary>Remplace tout l'état. Un emplacement inconnu est ignoré, une durée hors limites est ramenée.</summary>
        public void Restore(IEnumerable<SaveHerb> herbs)
        {
            foreach (HerbSpot spot in Spots)
            {
                _remaining[spot.Id] = 0f;
            }

            foreach (SaveHerb herb in herbs)
            {
                if (_remaining.ContainsKey(herb.HerbId))
                {
                    double seconds = double.IsNaN(herb.RemainingSeconds) ? 0d : herb.RemainingSeconds;
                    _remaining[herb.HerbId] = (float)Math.Clamp(seconds, 0d, RegrowthSeconds);
                }
            }
        }
    }
}
