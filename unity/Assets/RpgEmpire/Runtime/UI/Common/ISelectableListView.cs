using System;
using System.Collections.Generic;

namespace RpgEmpire.Runtime.UI.Common
{
    public interface ISelectableListView
    {
        /// <summary>Le pointeur a réellement bougé au-dessus d'une ligne.</summary>
        event Action<int> RowHovered;

        /// <summary>Clic gauche : indice de la ligne, puis nombre de clics rapprochés.</summary>
        event Action<int, int> RowClicked;

        /// <param name="selectedIndex">-1 si aucune ligne n'est sélectionnée.</param>
        void Render(IReadOnlyList<ListRowData> rows, int selectedIndex);
    }
}
