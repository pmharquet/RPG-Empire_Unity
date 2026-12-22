using System;
using RpgEmpire.Runtime.UI.Inventory;

namespace RpgEmpire.Runtime.UI.Shop
{
    /// <summary>
    /// Lie l'inventaire et la boutique : un seul des deux est ouvert à la fois (INV-01). N'écoute aucune touche.
    /// </summary>
    public sealed class MenuCoordinator : IDisposable
    {
        public MenuCoordinator(InventoryPresenter inventory, ShopPresenter shop)
        {
            Inventory = inventory ?? throw new ArgumentNullException(nameof(inventory));
            Shop = shop ?? throw new ArgumentNullException(nameof(shop));
        }

        public InventoryPresenter Inventory { get; }

        public ShopPresenter Shop { get; }

        /// <summary>
        /// Seule entrée de la boutique, à la fin du dialogue de Jean-Benoit (BUG-20). La touche qui a fini le
        /// dialogue ne la referme pas : la pile ignore le reste de la frame.
        /// </summary>
        public void OpenShop()
        {
            Inventory.Close();
            Shop.Open();
        }

        public void Dispose()
        {
            Inventory.Close();
            Shop.Close();
            Inventory.Dispose();
            Shop.Dispose();
        }
    }
}
