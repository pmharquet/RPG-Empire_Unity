namespace RpgEmpire.Runtime.UI.Inventory
{
    /// <summary>Ligne affichée dans la colonne des objets.</summary>
    public readonly struct CatalogRow
    {
        public CatalogRow(int index, string label, bool isSelected)
        {
            Index = index;
            Label = label;
            IsSelected = isSelected;
        }

        /// <summary>Position dans la liste complète, défilement compris.</summary>
        public int Index { get; }

        public string Label { get; }

        public bool IsSelected { get; }
    }
}
