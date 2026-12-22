namespace RpgEmpire.Runtime.UI.Inventory
{
    /// <summary>Contenu de la colonne de détail.</summary>
    public sealed class ItemDetail
    {
        public ItemDetail(string name, string description, int value, string effect)
        {
            Name = name;
            Description = description;
            Value = value;
            Effect = effect;
        }

        public string Name { get; }

        public string Description { get; }

        /// <summary>Prix en pièces ; 0 s'il ne s'affiche pas.</summary>
        public int Value { get; }

        /// <summary>Vide si l'objet n'en a pas.</summary>
        public string Effect { get; }
    }
}
