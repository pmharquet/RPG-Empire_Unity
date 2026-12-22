using System.Collections.Generic;
using RpgEmpire.Runtime.UI.Common;
using RpgEmpire.Runtime.UI.Dialogue;
using RpgEmpire.Runtime.UI.Inventory;
using RpgEmpire.Runtime.UI.Quests;
using RpgEmpire.Runtime.UI.Shop;
using UnityEngine;
using UnityEngine.UIElements;

namespace RpgEmpire.Runtime.UI
{
    /// <summary>Assemble les vues des écrans de jeu : inventaire, boutique, quêtes, dialogue.</summary>
    [DisallowMultipleComponent]
    public sealed class WindowsRoot : MonoBehaviour
    {
        [SerializeField] private UiHost _host = null!;
        [SerializeField] private VisualTreeAsset _inventory = null!;
        [SerializeField] private VisualTreeAsset _shop = null!;
        [SerializeField] private VisualTreeAsset _questBoard = null!;
        [SerializeField] private VisualTreeAsset _questJournal = null!;
        [SerializeField] private VisualTreeAsset _dialogue = null!;

        private readonly List<UiScreenView> _views = new List<UiScreenView>();
        private readonly List<VisualElement> _roots = new List<VisualElement>();

        /// <summary>
        /// À appeler à chaque partie, avant d'ouvrir un écran : remplace les vues de la partie précédente. Les
        /// présentateurs restent à l'appelant.
        /// </summary>
        public void Initialize(
            MenuCoordinator menus,
            QuestBoardPresenter questBoard,
            QuestJournalPresenter questJournal,
            DialoguePresenter dialogue)
        {
            Clear();
            _views.Add(new CatalogScreenView(Add(_inventory), menus.Inventory));
            _views.Add(new ShopScreenView(Add(_shop), menus.Shop));
            _views.Add(new QuestBoardView(Add(_questBoard), questBoard, _host.Hints));
            _views.Add(new QuestJournalView(Add(_questJournal), questJournal));
            _views.Add(new DialogueView(Add(_dialogue), dialogue, _host.Hints));
        }

        /// <summary>Retire les vues de la partie en cours, avant de libérer leurs présentateurs.</summary>
        public void Clear()
        {
            foreach (UiScreenView view in _views)
            {
                view.Dispose();
            }

            _views.Clear();
            foreach (VisualElement root in _roots)
            {
                _host.Hints.Detach(root);
            }

            _roots.Clear();
        }

        private VisualElement Add(VisualTreeAsset template)
        {
            VisualElement root = _host.Add(template, UiLayer.Screen);
            _roots.Add(root);
            return root;
        }

        private void OnDestroy() => Clear();
    }
}
