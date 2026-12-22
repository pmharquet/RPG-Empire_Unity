using System.Collections.Generic;
using RpgEmpire.Domain.World;

namespace RpgEmpire.Domain.Monsters
{
    /// <summary>Type de monstre, immuable. Distances en tuiles, vitesse en tuiles par seconde.</summary>
    public sealed class MonsterDefinition
    {
        private readonly LootEntry[] _loot;

        internal MonsterDefinition(MonsterData data, MonsterAiSettings ai)
        {
            Id = data.Id;
            Name = data.Name;
            MaxHealth = data.MaxHealth;
            Speed = data.Speed;
            BoxSize = new TileVector(data.BoxWidth, data.BoxHeight);

            DataCheck.That(!string.IsNullOrEmpty(Id), "?", "id est vide");
            DataCheck.That(!string.IsNullOrEmpty(Name), Id, "name est vide");
            DataCheck.Positive(MaxHealth, Id, "maxHealth");
            DataCheck.Positive(Speed, Id, "speed");
            DataCheck.Positive(BoxSize.X, Id, "boxWidth");
            DataCheck.Positive(BoxSize.Y, Id, "boxHeight");
            DataCheck.That(TryParseBehaviour(data.Behaviour, out MonsterBehaviour behaviour), Id, $"comportement « {data.Behaviour} » inconnu");
            Behaviour = behaviour;

            DataCheck.That((behaviour == MonsterBehaviour.Pursue) == (data.Attack != null), Id, "une attaque va avec le comportement pursue, et lui seul");
            if (data.Attack != null)
            {
                Attack = new MonsterAttackDefinition(data.Attack, Id);
                DataCheck.That(Attack.Range > ai.StopDistance, Id, "attack.range doit dépasser ai.stopDistance");
            }

            _loot = new LootEntry[data.Loot.Count];
            for (int i = 0; i < _loot.Length; i++)
            {
                _loot[i] = new LootEntry(data.Loot[i], Id);
            }
        }

        public string Id { get; }

        public string Name { get; }

        public MonsterBehaviour Behaviour { get; }

        public int MaxHealth { get; }

        public float Speed { get; }

        /// <summary>Boîte de collision au sol, centrée sur la position (les pieds).</summary>
        public TileVector BoxSize { get; }

        /// <summary>Nul pour les monstres qui n'attaquent pas.</summary>
        public MonsterAttackDefinition? Attack { get; }

        public IReadOnlyList<LootEntry> Loot => _loot;

        private static bool TryParseBehaviour(string text, out MonsterBehaviour behaviour)
        {
            switch (text)
            {
                case "wander":
                    behaviour = MonsterBehaviour.Wander;
                    return true;
                case "pursue":
                    behaviour = MonsterBehaviour.Pursue;
                    return true;
                case "flee":
                    behaviour = MonsterBehaviour.Flee;
                    return true;
                default:
                    behaviour = default;
                    return false;
            }
        }
    }
}
