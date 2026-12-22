namespace RpgEmpire.Runtime.UI.Quests.Contracts
{
    public interface IQuestBoardActions
    {
        /// <returns>Faux si la quête n'a pas pu être acceptée ; rien ne change alors.</returns>
        bool TryAccept(int questId);

        /// <returns>Faux si la quête n'a pas pu être rendue ; rien ne change alors.</returns>
        bool TryTurnIn(int questId);
    }
}
