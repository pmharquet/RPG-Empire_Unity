namespace RpgEmpire.Domain.Monsters
{
    public sealed class MonsterAttackDefinition
    {
        internal MonsterAttackDefinition(MonsterAttackData data, string monsterId)
        {
            Damage = data.Damage;
            CooldownSeconds = data.CooldownSeconds;
            DurationSeconds = data.DurationSeconds;
            Range = data.Range;
            DataCheck.Positive(Damage, monsterId, "attack.damage");
            DataCheck.Positive(CooldownSeconds, monsterId, "attack.cooldownSeconds");
            DataCheck.Positive(DurationSeconds, monsterId, "attack.durationSeconds");
            DataCheck.Positive(Range, monsterId, "attack.range");
        }

        public int Damage { get; }

        /// <summary>Délai entre deux débuts d'attaque.</summary>
        public float CooldownSeconds { get; }

        public float DurationSeconds { get; }

        /// <summary>Écart maximal, en tuiles, entre la boîte du monstre et celle du joueur.</summary>
        public float Range { get; }
    }
}
