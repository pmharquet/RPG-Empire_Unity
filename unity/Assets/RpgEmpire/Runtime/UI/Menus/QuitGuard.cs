using System;
using RpgEmpire.Runtime.Flow;
using RpgEmpire.Runtime.Settings;

namespace RpgEmpire.Runtime.UI.Menus
{
    /// <summary>
    /// Passage obligé de toute fermeture du jeu : par un menu, par la fenêtre ou par Windows. Écrit les réglages, et
    /// refuse une fois de fermer une partie non sauvegardée, le temps de poser la question.
    /// </summary>
    public sealed class QuitGuard : IApplicationQuitter
    {
        /// <summary>Lance le test de fumée du jeu construit, qui quitte une partie neuve.</summary>
        private const string SmokeArgument = "-rpgSmoke";

        private readonly GameFlow _flow;
        private readonly IUnsavedProgress _progress;
        private readonly LeaveConfirmationPresenter _confirmation;
        private readonly SettingsService _settings;
        private readonly IApplicationQuitter _quitter;
        private readonly bool _isAttended;
        private readonly Func<bool> _isSessionEnding;
        private bool _isConfirmed;

        /// <param name="flow">Phase du jeu, mis en pause par la question.</param>
        /// <param name="progress">Dit s'il y a une question à poser.</param>
        /// <param name="confirmation">Pose la question.</param>
        /// <param name="settings">Réglages à écrire.</param>
        /// <param name="quitter">Ferme réellement le jeu.</param>
        /// <param name="isSessionEnding">Vrai si Windows s'arrête : le jeu ne doit pas le retenir.</param>
        /// <param name="isAttended">Résultat d'<see cref="IsAttended"/>. Faux : rien n'est demandé.</param>
        public QuitGuard(
            GameFlow flow,
            IUnsavedProgress progress,
            LeaveConfirmationPresenter confirmation,
            SettingsService settings,
            IApplicationQuitter quitter,
            Func<bool> isSessionEnding,
            bool isAttended)
        {
            _flow = flow ?? throw new ArgumentNullException(nameof(flow));
            _progress = progress ?? throw new ArgumentNullException(nameof(progress));
            _confirmation = confirmation ?? throw new ArgumentNullException(nameof(confirmation));
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
            _quitter = quitter ?? throw new ArgumentNullException(nameof(quitter));
            _isSessionEnding = isSessionEnding ?? throw new ArgumentNullException(nameof(isSessionEnding));
            _isAttended = isAttended;
        }

        // La question se lit même si la confirmation vient de la pause.
        private bool IsAsking => _confirmation.IsOpen && _confirmation.Question == PausePresenter.QuitQuestion;

        private bool WouldLoseProgress =>
            (_flow.Phase == GamePhase.Playing || _flow.Phase == GamePhase.Paused) && _progress.HasUnsavedProgress;

        /// <summary>Faux dans l'éditeur, sans fenêtre et pendant le test de fumée : personne ne répondrait.</summary>
        public static bool IsAttended(bool isEditor, bool isBatchMode, string[] arguments) =>
            !isEditor && !isBatchMode && Array.IndexOf(arguments, SmokeArgument) < 0;

        /// <summary>Ferme le jeu sans rien demander : le joueur a déjà choisi.</summary>
        public void Quit()
        {
            _isConfirmed = true;
            _quitter.Quit();
        }

        /// <summary>
        /// Réponse à <see cref="UnityEngine.Application.wantsToQuit"/>. Redemander la fermeture devant la question
        /// vaut accord. L'arrêt de Windows n'est jamais retenu.
        /// </summary>
        public bool AllowsQuit()
        {
            SaveSettings();
            if (_isConfirmed || !_isAttended || _isSessionEnding() || IsAsking || !WouldLoseProgress)
            {
                return true;
            }

            // « Retour au menu ? » cède la place : sa réponse ne fermerait pas le jeu.
            _confirmation.Close();
            _flow.Pause();
            _confirmation.Request(PausePresenter.QuitQuestion, Quit);
            return false;
        }

        private void SaveSettings()
        {
            // Sans fenêtre, l'affichage relu n'est pas un choix du joueur.
            if (_isAttended)
            {
                _settings.Refresh();
            }

            _settings.TrySave();
        }
    }
}
