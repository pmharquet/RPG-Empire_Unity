using System.Collections.Generic;

namespace RpgEmpire.Domain.Monsters
{
    /// <summary>Forme brute de <c>Data/monsters.json</c>. À convertir en <see cref="MonsterCatalog"/>.</summary>
    public sealed class MonsterCatalogData
    {
        public MonsterAiData Ai { get; set; } = new MonsterAiData();

        public List<MonsterData> Monsters { get; set; } = new List<MonsterData>();
    }

    public sealed class MonsterAiData
    {
        public float AggroRadius { get; set; }

        public float LoseAggroRadius { get; set; }

        public float LeashRadius { get; set; }

        public float ReturnStopRadius { get; set; }

        public float StopDistance { get; set; }

        public float RepathSeconds { get; set; }

        public float WanderPauseSeconds { get; set; }

        public float WanderRadius { get; set; }

        public float FleeDistance { get; set; }

        public float ActiveMargin { get; set; }

        public float DeathSeconds { get; set; }

        public float RespawnSeconds { get; set; }
    }

    public sealed class MonsterData
    {
        public string Id { get; set; } = "";

        public string Name { get; set; } = "";

        public string Behaviour { get; set; } = "";

        public int MaxHealth { get; set; }

        public float Speed { get; set; }

        public float BoxWidth { get; set; }

        public float BoxHeight { get; set; }

        public MonsterAttackData? Attack { get; set; }

        public List<LootEntryData> Loot { get; set; } = new List<LootEntryData>();
    }

    public sealed class MonsterAttackData
    {
        public int Damage { get; set; }

        public float CooldownSeconds { get; set; }

        public float DurationSeconds { get; set; }

        public float Range { get; set; }
    }

    public sealed class LootEntryData
    {
        public string ItemId { get; set; } = "";

        public int Quantity { get; set; } = 1;

        public double Chance { get; set; } = 1.0;
    }
}
