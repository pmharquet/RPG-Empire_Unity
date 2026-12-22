using RpgEmpire.Runtime.UI.Common;
using RpgEmpire.Runtime.UI.Inventory;
using UnityEngine.UIElements;

namespace RpgEmpire.Runtime.UI.Shop
{
    /// <summary>Écran à trois colonnes complété des onglets Achat et Vente.</summary>
    public sealed class ShopScreenView : CatalogScreenView
    {
        private readonly ShopPresenter _presenter;
        private readonly Label _buyTab;
        private readonly Label _sellTab;

        public ShopScreenView(VisualElement root, ShopPresenter presenter)
            : base(root, presenter)
        {
            _presenter = presenter;
            _buyTab = Root.Require<Label>("tab-buy");
            _sellTab = Root.Require<Label>("tab-sell");
            _buyTab.RegisterCallback<ClickEvent>(_ => presenter.SelectTab(ShopTab.Buy));
            _sellTab.RegisterCallback<ClickEvent>(_ => presenter.SelectTab(ShopTab.Sell));
        }

        protected override void Render()
        {
            base.Render();
            _buyTab.text = Format("Achat", ShopTab.Buy);
            _sellTab.text = Format("Vente", ShopTab.Sell);
        }

        private string Format(string label, ShopTab tab) => _presenter.Tab == tab ? $"->{label}<-" : label;
    }
}
