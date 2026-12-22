using System;
using RpgEmpire.Runtime.Flow;
using RpgEmpire.Runtime.UI.Common;

namespace RpgEmpire.Runtime.App.Adapters
{
    /// <summary>
    /// Seul à ouvrir un écran sur une touche de jeu : E l'inventaire, G le journal. À donner à <c>UiInput</c>, qui
    /// confie Échap à <see cref="GameFlow.HandleEscape"/>. Rien n'est mémorisé ici : la pile sait ce qui est ouvert.
    /// </summary>
    public sealed class ScreenRouter
    {
        private readonly GameFlow _flow;
        private readonly IUiScreen _inventory;
        private readonly IUiScreen _journal;

        public ScreenRouter(GameFlow flow, IUiScreen inventory, IUiScreen journal)
        {
            _flow = flow ?? throw new ArgumentNullException(nameof(flow));
            _inventory = inventory ?? throw new ArgumentNullException(nameof(inventory));
            _journal = journal ?? throw new ArgumentNullException(nameof(journal));
        }

        /// <returns>Faux si l'action n'a servi à rien ici, par exemple F, qui revient au monde.</returns>
        public bool Handle(UiAction action)
        {
            if (_flow.Screens.Handle(action))
            {
                return true;
            }

            if (!_flow.WorldAdvances)
            {
                return false;
            }

            switch (action)
            {
                case UiAction.Inventory:
                    _flow.Screens.Open(_inventory);
                    return true;
                case UiAction.Journal:
                    _flow.Screens.Open(_journal);
                    return true;
                default:
                    return false;
            }
        }
    }
}
