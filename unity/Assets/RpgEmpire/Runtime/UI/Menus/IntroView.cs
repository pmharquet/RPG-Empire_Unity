using RpgEmpire.Runtime.UI.Common;
using UnityEngine.UIElements;

namespace RpgEmpire.Runtime.UI.Menus
{
    /// <summary>Un clic passe l'intro ; l'image est posée par <see cref="IntroPlayback"/>.</summary>
    public sealed class IntroView : UiScreenView
    {
        public IntroView(VisualElement root, IntroPresenter presenter)
            : base(root, presenter)
        {
            Root.RegisterCallback<ClickEvent>(_ => presenter.Skip());
        }

        protected override void Render()
        {
        }
    }
}
