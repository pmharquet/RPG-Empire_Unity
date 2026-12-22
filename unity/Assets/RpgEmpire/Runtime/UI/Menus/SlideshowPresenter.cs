using RpgEmpire.Runtime.Flow;
using RpgEmpire.Runtime.UI.Common;

namespace RpgEmpire.Runtime.UI.Menus
{
    /// <summary>Diaporama de soutenance, ouvert depuis une zone de la carte.</summary>
    public sealed class SlideshowPresenter : UiScreen
    {
        public const int SlideCount = 6;

        private readonly IGameFlow _flow;

        public SlideshowPresenter(GameFlow flow)
            : base(flow.Screens)
        {
            _flow = flow;
        }

        public override UiAction? ToggleAction => UiAction.Interact;

        public int Index { get; private set; }

        public bool HasPrevious => Index > 0;

        /// <summary>Ouvre sur la première image ; refusé hors partie ou si un autre écran la bloque.</summary>
        public bool TryOpen()
        {
            if (!_flow.WorldAdvances)
            {
                return false;
            }

            OpenOnStack();
            return true;
        }

        protected override bool HandleAction(UiAction action)
        {
            switch (action)
            {
                case UiAction.Use:
                case UiAction.Submit:
                case UiAction.Right:
                    Next();
                    return true;
                case UiAction.Left:
                case UiAction.PreviousImage:
                    Previous();
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>Image suivante ; ferme après la dernière.</summary>
        public void Next()
        {
            if (!IsOpen)
            {
                return;
            }

            if (Index == SlideCount - 1)
            {
                Close();
                return;
            }

            Index++;
            NotifyChanged();
        }

        public void Previous()
        {
            if (IsOpen && HasPrevious)
            {
                Index--;
                NotifyChanged();
            }
        }

        protected override void OnOpened() => Index = 0;
    }
}
