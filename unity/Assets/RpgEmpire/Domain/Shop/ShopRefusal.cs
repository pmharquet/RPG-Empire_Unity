namespace RpgEmpire.Domain.Shop
{
    public enum ShopRefusal
    {
        None,

        /// <summary>Achat : l'article n'est pas proposé par cette boutique.</summary>
        NotForSale,

        /// <summary>Achat : pas assez de pièces astrales.</summary>
        NotEnoughMoney,

        /// <summary>Vente : le joueur ne possède pas la quantité demandée.</summary>
        NotOwned,

        /// <summary>Vente : l'objet n'a pas de prix de reprise (monnaie, valeur nulle).</summary>
        NotSellable,

        /// <summary>La pile d'arrivée dépasserait la quantité maximale.</summary>
        StackFull
    }
}
