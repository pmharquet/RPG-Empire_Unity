using System;

namespace RpgEmpire.Runtime.Settings
{
    /// <summary>Réglages en vigueur : appliqués dès qu'ils changent, écrits à la demande.</summary>
    public sealed class SettingsService
    {
        private readonly ISettingsStore _store;
        private readonly ISettingsTarget _target;
        private GameSettings _saved;

        /// <summary>Lit les réglages enregistrés et les applique.</summary>
        public SettingsService(ISettingsStore store, ISettingsTarget target)
        {
            _store = store ?? throw new ArgumentNullException(nameof(store));
            _target = target ?? throw new ArgumentNullException(nameof(target));
            _saved = _store.Load();
            Current = _saved;
            _target.Apply(Current);
        }

        public GameSettings Current { get; private set; }

        public void Change(GameSettings settings)
        {
            if (settings.Equals(Current))
            {
                return;
            }

            Current = settings;
            _target.Apply(settings);
        }

        /// <summary>À appeler avant de montrer ou d'écrire les réglages : Alt+Entrée a pu changer l'affichage.</summary>
        public void Refresh() => Current = _target.ReadBack(Current);

        /// <summary>N'écrit que si un réglage a changé. Faux si l'écriture échoue.</summary>
        public bool TrySave()
        {
            if (Current.Equals(_saved))
            {
                return true;
            }

            if (!_store.TrySave(Current))
            {
                return false;
            }

            _saved = Current;
            return true;
        }
    }
}
