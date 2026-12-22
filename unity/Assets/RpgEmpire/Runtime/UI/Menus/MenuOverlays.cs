using System;
using RpgEmpire.Runtime.UI.Options;

namespace RpgEmpire.Runtime.UI.Menus
{
    /// <summary>Écran des options, confirmation de départ et échec de chargement.</summary>
    public sealed class MenuOverlays : IMenuOverlays
    {
        private readonly OptionsPresenter _options;
        private readonly LeaveConfirmationPresenter _confirmation;
        private readonly LoadFailurePresenter _loadFailure;

        public MenuOverlays(
            OptionsPresenter options,
            LeaveConfirmationPresenter confirmation,
            LoadFailurePresenter loadFailure)
        {
            _options = options ?? throw new ArgumentNullException(nameof(options));
            _confirmation = confirmation ?? throw new ArgumentNullException(nameof(confirmation));
            _loadFailure = loadFailure ?? throw new ArgumentNullException(nameof(loadFailure));
        }

        public bool CanOpenOptions => true;

        public void OpenOptions() => _options.Open();

        /// <summary>Accepte sans rien demander si toute la progression est sauvegardée.</summary>
        public void Confirm(string question, Action onConfirmed) => _confirmation.Request(question, onConfirmed);

        public void ExplainLoadFailure(LoadFailure failure) => _loadFailure.Explain(failure);

        public void AnnounceBackup() => _loadFailure.AnnounceBackup();
    }
}
