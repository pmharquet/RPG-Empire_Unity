namespace RpgEmpire.Domain.Quests
{
    public enum QuestAcceptResult
    {
        Accepted,
        UnknownQuest,

        /// <summary>La quête ne se prend pas ici.</summary>
        WrongPlace,

        /// <summary>Déjà acceptée, ou unique et déjà rendue.</summary>
        NotAvailable
    }

    public enum QuestTurnInResult
    {
        TurnedIn,
        UnknownQuest,

        /// <summary>La quête ne se rend pas ici.</summary>
        WrongPlace,

        /// <summary>La quête n'est pas en cours.</summary>
        NotInProgress,

        /// <summary>L'objectif n'est pas atteint.</summary>
        NotReady
    }
}
