using System;
using System.Collections.Generic;
using RpgEmpire.Runtime.UI.Dialogue.Contracts;
using RpgEmpire.Runtime.UI.Inventory.Contracts;
using RpgEmpire.Runtime.UI.Menus;
using RpgEmpire.Runtime.UI.Quests.Contracts;

namespace RpgEmpire.Tests.PlayMode.UiCaptures
{
    /// <summary>Partie figée, à remplir avant d'ouvrir un écran : l'interface la lit, rien ne la change.</summary>
    internal sealed class FixedGame : IInventoryReader, IInventoryCommands, IShopCatalog, IShopCommands,
        IQuestSource, IQuestBoardActions, IConversation, IGameStarter, IGameSaver, IApplicationQuitter, IMenuOverlays,
        IIntroPlayback
    {
        public event Action Changed
        {
            add { }
            remove { }
        }

        public int Coins { get; set; }

        public IReadOnlyList<ItemEntry> Items { get; set; } = Array.Empty<ItemEntry>();

        public IReadOnlyList<ItemEntry> Articles { get; set; } = Array.Empty<ItemEntry>();

        public IReadOnlyList<QuestEntry> Quests { get; set; } = Array.Empty<QuestEntry>();

        public string Speaker { get; set; } = string.Empty;

        public string? CurrentText { get; set; }

        public bool HasChoice { get; set; }

        public bool HasSave { get; set; }

        public bool HasBackup => false;

        public LoadSource LoadedFrom => LoadSource.Save;

        /// <summary>Réponse à « Sauvegarder ».</summary>
        public bool CanSave { get; set; } = true;

        public bool CanOpenOptions => true;

        public bool IsReady => false;

        public bool HasFailed => false;

        public IReadOnlyList<QuestEntry> GetQuests() => Quests;

        public bool TrySave() => CanSave;

        public bool TryLoadGame(out LoadFailure failure)
        {
            failure = HasSave ? LoadFailure.None : LoadFailure.Missing;
            return HasSave;
        }

        public bool TryLoadBackup(out LoadFailure failure)
        {
            failure = LoadFailure.Missing;
            return false;
        }

        public bool TryAccept(int questId) => false;

        public bool TryTurnIn(int questId) => false;

        public CommandResult Equip(string itemId) => CommandResult.Refused;

        public CommandResult Unequip(string itemId) => CommandResult.Refused;

        public CommandResult Consume(string itemId) => CommandResult.Refused;

        public CommandResult Buy(string itemId) => CommandResult.Refused;

        public CommandResult Sell(string itemId) => CommandResult.Refused;

        public void Advance()
        {
        }

        public void Accept()
        {
        }

        public void Refuse()
        {
        }

        public void StartNewGame(string playerName)
        {
        }

        public void Quit()
        {
        }

        public void OpenOptions()
        {
        }

        public void Confirm(string question, Action onConfirmed)
        {
        }

        public void ExplainLoadFailure(LoadFailure failure)
        {
        }

        public void AnnounceBackup()
        {
        }

        public void Prepare()
        {
        }

        public void PlayVideo()
        {
        }

        public void PlaySound()
        {
        }

        public void StopVideo()
        {
        }

        public void StopSound()
        {
        }
    }
}
