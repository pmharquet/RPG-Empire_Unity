namespace RpgEmpire.Domain.Quests
{
    /// <summary>État d'une quête. Les valeurs sont persistées : ne pas les renuméroter.</summary>
    public enum QuestState
    {
        Available = 0,
        Accepted = 1,
        Ready = 2,

        /// <summary>Rendue. État durable pour une quête unique, seulement de passage pour une répétable.</summary>
        TurnedIn = 3
    }
}
