using System;
using UnityEngine.UIElements;

namespace RpgEmpire.Runtime.UI.Common
{
    /// <summary>
    /// Base des vues d'écran : visible exactement quand son présentateur est ouvert. À construire avant
    /// d'ouvrir l'écran.
    /// </summary>
    public abstract class UiScreenView : IDisposable
    {
        private const string ScreenClass = "rpg-screen";

        private readonly UiScreen _screen;

        protected UiScreenView(VisualElement root, UiScreen screen)
        {
            Root = root ?? throw new ArgumentNullException(nameof(root));
            _screen = screen ?? throw new ArgumentNullException(nameof(screen));
            Root.SetHidden(true);
            _screen.Changed += Refresh;
        }

        protected VisualElement Root { get; }

        public virtual void Dispose()
        {
            _screen.Changed -= Refresh;
            Root.RemoveFromHierarchy();
        }

        /// <summary>Relit tout l'état du présentateur ; jamais appelé quand l'écran est fermé.</summary>
        protected abstract void Render();

        /// <summary>Un clic hors du cadre ferme l'écran, qui n'a pas de bouton pour cela.</summary>
        protected void CloseOnClickOutside() =>
            Root.RegisterCallback<ClickEvent>(evt =>
            {
                if (evt.target is VisualElement target && target.ClassListContains(ScreenClass))
                {
                    _screen.Close();
                }
            });

        protected virtual void OnHidden()
        {
        }

        private void Refresh()
        {
            Root.SetHidden(!_screen.IsOpen);
            if (_screen.IsOpen)
            {
                Render();
            }
            else
            {
                OnHidden();
            }
        }
    }
}
