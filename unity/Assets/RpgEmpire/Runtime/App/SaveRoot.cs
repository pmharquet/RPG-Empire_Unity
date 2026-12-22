using System;
using RpgEmpire.Domain.Save;
using RpgEmpire.Domain.Session;
using RpgEmpire.Runtime.App.Adapters;
using RpgEmpire.Runtime.Interaction;
using RpgEmpire.Runtime.Player;
using RpgEmpire.Runtime.Save;
using UnityEngine;

namespace RpgEmpire.Runtime.App
{
    /// <summary>
    /// Assemble la sauvegarde. Seul endroit qui connaît le dossier du joueur : l'éditeur et la ligne de commande
    /// en choisissent un autre.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SaveRoot : MonoBehaviour
    {
        private const int RefusedDirectoryExitCode = 1;

        /// <summary>Disponible après <see cref="Initialize"/>. Les réglages s'écrivent dans ce même dossier.</summary>
        public string Directory { get; private set; } = null!;

        /// <summary>Disponible après <see cref="Initialize"/>, pour le menu principal et la pause.</summary>
        public SavedGameAdapter Game { get; private set; } = null!;

        /// <summary>À appeler une seule fois au démarrage. Un dossier refusé lève une exception et ferme le jeu.</summary>
        /// <param name="obstacles">Obstacles de la carte, pour en sortir le joueur d'une partie chargée.</param>
        /// <param name="sessionStarted">Relie chaque partie commencée ou chargée au monde et à l'interface.</param>
        public void Initialize(
            GameDefinitions definitions,
            HerbPatches herbs,
            IPlayerObstacles obstacles,
            Action<GameSession> sessionStarted)
        {
            Directory = ResolveDirectory();
            var repository = new SaveRepository(Directory, new SaveValidator(definitions.SaveCatalog));
            Game = new SavedGameAdapter(definitions, repository, herbs, obstacles, sessionStarted, Debug.LogWarning);
        }

        private static string ResolveDirectory()
        {
            try
            {
                return SaveDirectory.Resolve(
                    Environment.GetCommandLineArgs(), Application.persistentDataPath, Application.isEditor);
            }
            catch (ArgumentException)
            {
                // L'exception arrête le montage et va au journal ; sans cet appel, la fenêtre resterait ouverte et vide.
                Application.Quit(RefusedDirectoryExitCode);
                throw;
            }
        }
    }
}
