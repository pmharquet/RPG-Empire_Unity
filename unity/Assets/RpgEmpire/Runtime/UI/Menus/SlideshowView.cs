using System;
using System.Collections.Generic;
using RpgEmpire.Runtime.UI.Common;
using UnityEngine.UIElements;

namespace RpgEmpire.Runtime.UI.Menus
{
    public sealed class SlideshowView : UiScreenView
    {
        private readonly SlideshowPresenter _presenter;
        private readonly List<VisualElement> _slides;

        public SlideshowView(VisualElement root, SlideshowPresenter presenter)
            : base(root, presenter)
        {
            _presenter = presenter;
            _slides = Root.Query(className: "rpg-slideshow__slide").ToList();
            if (_slides.Count != SlideshowPresenter.SlideCount)
            {
                throw new InvalidOperationException(
                    $"Le diaporama a {_slides.Count} images au lieu de {SlideshowPresenter.SlideCount}.");
            }

            Root.RegisterCallback<ClickEvent>(_ => presenter.Next());
        }

        protected override void Render()
        {
            for (int i = 0; i < _slides.Count; i++)
            {
                _slides[i].SetHidden(i != _presenter.Index);
            }
        }
    }
}
