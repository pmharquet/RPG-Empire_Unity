namespace RpgEmpire.Runtime.UI.Common
{
    /// <summary>Textes et état d'une ligne de liste, prêts à afficher.</summary>
    public readonly struct ListRowData
    {
        public ListRowData(string label, string detail = "", bool isEnabled = true)
        {
            Label = label;
            Detail = detail;
            IsEnabled = isEnabled;
        }

        public string Label { get; }

        /// <summary>Texte aligné à droite, comme la valeur d'une option.</summary>
        public string Detail { get; }

        /// <summary>Faux : la ligne est grisée et ne peut être ni sélectionnée ni activée.</summary>
        public bool IsEnabled { get; }
    }
}
