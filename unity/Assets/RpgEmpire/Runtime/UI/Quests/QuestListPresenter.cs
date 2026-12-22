using System;
using System.Collections.Generic;
using System.Linq;
using RpgEmpire.Runtime.UI.Common;
using RpgEmpire.Runtime.UI.Quests.Contracts;

namespace RpgEmpire.Runtime.UI.Quests
{
    /// <summary>Liste de quêtes filtrée avec sélection et détail, commune au tableau et au journal.</summary>
    public abstract class QuestListPresenter : UiScreen, IDisposable
    {
        private readonly IQuestSource _source;
        private readonly List<QuestEntry> _quests = new List<QuestEntry>();
        private readonly ListSelection _selection = new ListSelection();

        protected QuestListPresenter(UiScreenStack screens, IQuestSource source)
            : base(screens)
        {
            _source = source ?? throw new ArgumentNullException(nameof(source));
            _source.Changed += OnSourceChanged;
        }

        public IReadOnlyList<QuestEntry> Quests => _quests;

        /// <summary>Index dans <see cref="Quests"/>, ou -1 sans sélection.</summary>
        public int SelectedIndex => _selection.Index;

        public QuestEntry? Selected => _selection.HasSelection ? _quests[SelectedIndex] : null;

        public bool ShowDetails { get; private set; }

        /// <summary>Quête dont le détail est affiché, ou null.</summary>
        public QuestEntry? Detailed => ShowDetails ? Selected : null;

        public void Open() => OpenOnStack();

        public void SelectNext() => Move(1);

        public void SelectPrevious() => Move(-1);

        public void ToggleDetails()
        {
            if (!IsOpen || Selected == null)
            {
                return;
            }

            ShowDetails = !ShowDetails;
            NotifyChanged();
        }

        /// <summary>
        /// Clic sur une ligne : la sélectionne avec son détail ; un autre, plus tard, replie le détail. Un double-clic
        /// active la ligne, détail ouvert.
        /// </summary>
        /// <param name="clickCount">Clics rapprochés sur cette ligne, celui-ci compris.</param>
        public void Click(int index, int clickCount = 1)
        {
            bool wasSelected = index == SelectedIndex;
            if (!IsOpen || !_selection.TrySelect(index))
            {
                return;
            }

            bool isDoubleClick = clickCount == 2;
            ShowDetails = isDoubleClick || !wasSelected || !ShowDetails;
            NotifyChanged();
            if (isDoubleClick)
            {
                Confirm();
            }
        }

        public void Dispose() => _source.Changed -= OnSourceChanged;

        protected abstract bool IsListed(QuestEntry quest);

        /// <summary>Entrée sur la quête choisie.</summary>
        public virtual void Confirm()
        {
        }

        /// <summary>L'écran rouvre comme il a été fermé : même quête choisie, détail ouvert ou replié.</summary>
        protected override void OnOpened() => Reload();

        protected override bool HandleAction(UiAction action)
        {
            switch (action)
            {
                case UiAction.Up:
                    SelectPrevious();
                    return true;
                case UiAction.Down:
                    SelectNext();
                    return true;
                case UiAction.Right:
                    ToggleDetails();
                    return true;
                case UiAction.Submit:
                case UiAction.Use:
                    Confirm();
                    return true;
                default:
                    return false;
            }
        }

        protected void ClearSelection()
        {
            _selection.Clear();
            Reload();
            NotifyChanged();
        }

        private void Move(int step)
        {
            if (IsOpen && _selection.Move(step))
            {
                NotifyChanged();
            }
        }

        private void OnSourceChanged()
        {
            if (!IsOpen)
            {
                return;
            }

            Reload();
            NotifyChanged();
        }

        /// <summary>Relit les quêtes en gardant celle choisie, ou sa voisine si elle n'est plus listée.</summary>
        private void Reload()
        {
            int previousIndex = SelectedIndex;
            int? selectedId = Selected?.Id;
            _quests.Clear();
            _quests.AddRange(_source.GetQuests().Where(IsListed));
            _selection.SetRows(_quests.Select(_ => true));
            if (selectedId == null)
            {
                return;
            }

            int index = _quests.FindIndex(quest => quest.Id == selectedId);
            _selection.SelectNearest(index >= 0 ? index : previousIndex);
        }
    }
}
