namespace RpgEmpire.Domain.Items
{
    /// <summary>Réserve d'objets identifiés par leur identifiant kebab-case.</summary>
    public interface IItemStore
    {
        /// <summary>Quantité possédée, 0 si l'objet est absent ou inconnu.</summary>
        int Count(string itemId);

        void Add(string itemId, int quantity);

        /// <summary>Retire la quantité demandée en entier, ou ne retire rien et renvoie false.</summary>
        bool TryRemove(string itemId, int quantity);
    }
}
