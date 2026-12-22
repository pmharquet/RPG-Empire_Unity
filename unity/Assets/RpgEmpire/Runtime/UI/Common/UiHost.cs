using System;
using RpgEmpire.Runtime.Input;
using UnityEngine;
using UnityEngine.UIElements;

namespace RpgEmpire.Runtime.UI.Common
{
    /// <summary>
    /// Couches de l'interface et écrans ouverts, avec un seul exemplaire pour tout le jeu. Les couches remplissent
    /// <see cref="GameScreen.Frame"/> : 1280×720 à toute taille d'écran, jamais de pixels écran (BUG-30).
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(1000)]
    [RequireComponent(typeof(GameScreen))]
    public sealed class UiHost : MonoBehaviour
    {
        private readonly FocusGuard _focus = new FocusGuard();
        private VisualElement[]? _layers;
        private int _focusFrame = -1;
        private bool _isReturning;

        public UiScreenStack Screens { get; } = new UiScreenStack();

        /// <summary>Noms des touches cités par les écrans ; <see cref="UiInput"/> les tient à jour.</summary>
        public KeyHints Hints { get; } = new KeyHints();

        /// <summary>Utilisable dès <c>Awake</c>, quel que soit l'ordre des scripts.</summary>
        public VisualElement GetLayer(UiLayer layer) => (_layers ??= CreateLayers())[(int)layer];

        /// <summary>Instancie un modèle étiré sur toute la couche, transparent au pointeur.</summary>
        public TemplateContainer Add(VisualTreeAsset template, UiLayer layer)
        {
            TemplateContainer container = template.Instantiate();
            Stretch(container);
            Hints.Attach(container);
            GetLayer(layer).Add(container);
            return container;
        }

        /// <summary>Branché sur <c>Application.focusChanged</c> ; public pour les tests, sans fenêtre.</summary>
        public void OnFocusChanged(bool hasFocus) => _focus.OnFocusChanged(hasFocus);

        private void OnEnable() => Application.focusChanged += OnFocusChanged;

        private void OnDisable() => Application.focusChanged -= OnFocusChanged;

        // Après toutes les lectures d'entrées : c'est ici que se termine la frame des écrans.
        private void LateUpdate()
        {
            IsReturning();
            Screens.EndFrame();
        }

        // Demandé à chaque image, et par un appui s'il arrive avant : le garde ne doit compter l'image qu'une fois.
        private bool IsReturning()
        {
            if (_focusFrame != Time.frameCount)
            {
                _focusFrame = Time.frameCount;
                _isReturning = _focus.Mutes(Time.unscaledTimeAsDouble);
            }

            return _isReturning;
        }

        private static void Stretch(VisualElement element)
        {
            element.pickingMode = PickingMode.Ignore;
            element.StretchToParentSize();
        }

        // Au-dessus de toutes les couches, donc avant qu'un écran ne reçoive l'appui ou le clic.
        private void FilterClicks(VisualElement frame)
        {
            var filter = new ClickFilter(Screens);
            frame.RegisterCallback<PointerDownEvent>(
                evt =>
                {
                    filter.Press(evt.timestamp, evt.position);
                    if (IsReturning())
                    {
                        filter.Discard();
                    }
                },
                TrickleDown.TrickleDown);
            frame.RegisterCallback<ClickEvent>(
                evt =>
                {
                    if (!filter.Accepts())
                    {
                        evt.StopImmediatePropagation();
                    }
                },
                TrickleDown.TrickleDown);
        }

        private VisualElement[] CreateLayers()
        {
            VisualElement frame = GetComponent<GameScreen>().Frame;
            FilterClicks(frame);
            var layers = new VisualElement[Enum.GetValues(typeof(UiLayer)).Length];
            for (int i = 0; i < layers.Length; i++)
            {
                layers[i] = new VisualElement { name = $"layer-{((UiLayer)i).ToString().ToLowerInvariant()}" };
                Stretch(layers[i]);
                frame.Add(layers[i]);
            }

            return layers;
        }
    }
}
