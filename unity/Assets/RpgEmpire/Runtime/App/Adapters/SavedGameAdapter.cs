using System;
using System.Collections.Generic;
using System.Linq;
using RpgEmpire.Domain.Save;
using RpgEmpire.Domain.Session;
using RpgEmpire.Domain.World;
using RpgEmpire.Runtime.Interaction;
using RpgEmpire.Runtime.Player;
using RpgEmpire.Runtime.Save;
using RpgEmpire.Runtime.UI.Menus;

namespace RpgEmpire.Runtime.App.Adapters
{
    /// <summary>Crée, charge et sauvegarde la partie pour le menu principal et la pause.</summary>
    public sealed class SavedGameAdapter : IGameStarter, IGameSaver, IUnsavedProgress
    {
        private readonly GameDefinitions _definitions;
        private readonly SaveRepository _repository;
        private readonly HerbPatches _herbs;
        private readonly IPlayerObstacles _obstacles;
        private readonly Action<GameSession> _sessionStarted;
        private readonly Action<string> _log;

        // Partie à son début, à son chargement ou à sa dernière sauvegarde réussie.
        private SaveData? _reference;

        /// <param name="definitions">Données du jeu.</param>
        /// <param name="repository">Emplacement de sauvegarde.</param>
        /// <param name="herbs">Herbes de la carte : leur repousse est sauvegardée avec la partie.</param>
        /// <param name="obstacles">Obstacles de la carte : une partie chargée n'y laisse jamais le joueur.</param>
        /// <param name="sessionStarted">Relie la nouvelle partie au monde et à l'interface, à la place de la précédente.</param>
        /// <param name="log">Reçoit la cause des échecs et chaque valeur corrigée, que les menus n'affichent pas.</param>
        public SavedGameAdapter(
            GameDefinitions definitions,
            SaveRepository repository,
            HerbPatches herbs,
            IPlayerObstacles obstacles,
            Action<GameSession> sessionStarted,
            Action<string> log)
        {
            _definitions = definitions ?? throw new ArgumentNullException(nameof(definitions));
            _repository = repository ?? throw new ArgumentNullException(nameof(repository));
            _herbs = herbs ?? throw new ArgumentNullException(nameof(herbs));
            _obstacles = obstacles ?? throw new ArgumentNullException(nameof(obstacles));
            _sessionStarted = sessionStarted ?? throw new ArgumentNullException(nameof(sessionStarted));
            _log = log ?? throw new ArgumentNullException(nameof(log));
        }

        /// <summary>Partie en cours, ou null avant la première.</summary>
        public GameSession? Session { get; private set; }

        public bool HasSave => _repository.HasSave();

        public bool HasBackup => _repository.HasBackup();

        public LoadSource LoadedFrom { get; private set; }

        /// <summary>
        /// Compare la partie à sa dernière sauvegarde, son chargement ou son début. Le temps, la repousse des
        /// herbes et un déplacement d'une tuile au plus ne comptent pas.
        /// </summary>
        public bool HasUnsavedProgress =>
            Session != null && _reference != null && HasProgressed(_reference, Session.Export());

        /// <summary>Ne touche pas à la sauvegarde existante : seule la pause l'écrase.</summary>
        public void StartNewGame(string playerName) =>
            Begin(GameSession.StartNew(_definitions, playerName, Guid.NewGuid()), LoadSource.None);

        public bool TryLoadGame(out LoadFailure failure) => TryBegin(_repository.Load(), out failure);

        public bool TryLoadBackup(out LoadFailure failure) => TryBegin(_repository.LoadBackup(), out failure);

        private bool TryBegin(SaveLoadResult result, out LoadFailure failure)
        {
            if (result.Error != null)
            {
                _log(result.FromBackup ? $"Copie de secours chargée. {result.Error}" : result.Error.ToString());
            }

            LogRepairs("Partie corrigée au chargement", result.Warnings);

            if (result.Data == null)
            {
                failure = Describe(result.Error?.Code);
                return false;
            }

            failure = LoadFailure.None;
            LeaveObstacle(result.Data.Position);
            Begin(
                GameSession.Restore(_definitions, result.Data),
                result.FromBackup ? LoadSource.Backup : LoadSource.Save);
            return true;
        }

        public bool TrySave()
        {
            if (Session == null)
            {
                return false;
            }

            Session.Herbs = _herbs.Capture();
            var data = Session.Export();
            var result = _repository.Save(data);
            LogRepairs("Partie corrigée à la sauvegarde", result.Warnings);
            if (result.Error != null)
            {
                _log(result.Error.ToString());
                return false;
            }

            _reference = data;
            return true;
        }

        private void Begin(GameSession session, LoadSource source)
        {
            _herbs.Restore(session.Herbs);
            Session = session;
            LoadedFrom = source;
            _reference = session.Export();
            _sessionStarted(session);
        }

        private void LeaveObstacle(SavePosition position)
        {
            var saved = new TileVector(position.X, position.Line);
            var port = new TileVector(NewGame.SpawnPosition.X, NewGame.SpawnPosition.Line);
            var free = FreePosition.Nearest(saved, port, _obstacles);
            if (!free.Equals(saved))
            {
                position.X = free.X;
                position.Line = free.Y;
                _log($"Partie corrigée au chargement. position : dans un obstacle en {saved}, joueur replacé en {free}");
            }
        }

        private void LogRepairs(string context, IEnumerable<SaveWarning> warnings)
        {
            foreach (var warning in warnings)
            {
                _log($"{context}. {warning}");
            }
        }

        private static LoadFailure Describe(SaveErrorCode? code)
        {
            switch (code)
            {
                case SaveErrorCode.NotFound:
                    return LoadFailure.Missing;
                case SaveErrorCode.AccessDenied:
                case SaveErrorCode.DiskFailure:
                    return LoadFailure.Unavailable;
                case SaveErrorCode.FutureVersion:
                    return LoadFailure.NewerVersion;
                default:
                    return LoadFailure.Damaged;
            }
        }

        private static bool HasProgressed(SaveData from, SaveData to)
        {
            var x = to.Position.X - from.Position.X;
            var line = to.Position.Line - from.Position.Line;
            return to.Health != from.Health
                || x * x + line * line > 1f
                || !Items(from).SetEquals(Items(to))
                || !Quests(from).SetEquals(Quests(to));
        }

        // L'argent est un objet de l'inventaire. Des ensembles : l'ordre des piles ne compte pas.
        private static HashSet<(string, int, bool)> Items(SaveData data) =>
            data.Inventory.Select(item => (item.ItemId, item.Quantity, item.Equipped)).ToHashSet();

        private static HashSet<(int, string, int)> Quests(SaveData data) =>
            data.Quests.Select(quest => (quest.QuestId, quest.State, quest.Progress)).ToHashSet();
    }
}
