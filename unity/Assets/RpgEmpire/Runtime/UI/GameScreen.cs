using UnityEngine;
using UnityEngine.UIElements;

namespace RpgEmpire.Runtime.UI
{
    /// <summary>
    /// Seul panneau du jeu : l'image du monde agrandie jusqu'aux bords de l'écran, bandes noires s'il n'est pas en
    /// 16:9, et l'interface par-dessus. L'interface couvre exactement l'image, dans un repère fixe de
    /// <see cref="ReferenceWidth"/> × <see cref="ReferenceHeight"/> quelle que soit la taille de l'écran.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class GameScreen : MonoBehaviour
    {
        public const int ReferenceWidth = 1280;
        public const int ReferenceHeight = 720;

        private PanelSettings _panel = null!;
        private VisualElement? _frame;
        private WorldImageScaler? _scaler;
        private Vector2Int _image;
        private Vector2Int _screen;

        /// <summary>
        /// Repère de l'interface, posé sur l'image du monde. Utilisable dès <c>Awake</c>, affiché par
        /// <see cref="Show"/>. Les écrans passent par <see cref="Common.UiHost"/>.
        /// </summary>
        public VisualElement Frame => _frame ??= CreateFrame();

        /// <summary>Affiche cette image du monde, et l'interface par-dessus.</summary>
        public void Show(RenderTexture image)
        {
            _image = new Vector2Int(image.width, image.height);
            _scaler?.Dispose();
            _scaler = new WorldImageScaler(image);
            Attach();
        }

        // UIDocument recrée sa racine à chaque activation : le cadre y est rattaché.
        private void OnEnable()
        {
            if (_image != Vector2Int.zero)
            {
                Attach();
            }
        }

        private void Update()
        {
            if (_image != Vector2Int.zero && _screen != ScreenSize())
            {
                Fit();
            }
        }

        private void OnDestroy() => _scaler?.Dispose();

        private static VisualElement CreateFrame()
        {
            var frame = new VisualElement { name = "frame", pickingMode = PickingMode.Ignore };
            frame.style.position = Position.Absolute;
            frame.style.width = ReferenceWidth;
            frame.style.height = ReferenceHeight;
            frame.style.overflow = Overflow.Hidden;
            return frame;
        }

        private void Attach()
        {
            var document = GetComponent<UIDocument>();
            _panel = document.panelSettings;
            _panel.scaleMode = PanelScaleMode.ConstantPixelSize;

            VisualElement root = document.rootVisualElement;
            root.style.backgroundColor = Color.black;
            root.style.overflow = Overflow.Hidden;
            root.Add(Frame);
            Fit();
        }

        // Seul calcul de la place de l'image, donc de l'interface.
        private void Fit()
        {
            _screen = ScreenSize();
            PixelScale scale = PixelScale.Fill(_screen, _image);
            float pixelsPerUnit = (float)scale.Size.y / ReferenceHeight;
            _panel.scale = pixelsPerUnit;
            Frame.style.left = scale.Offset.x / pixelsPerUnit;
            Frame.style.top = scale.Offset.y / pixelsPerUnit;

            // 1280, à un pixel d'écran près quand l'écran n'est pas exactement en 16:9 (1366×768).
            Frame.style.width = scale.Size.x / pixelsPerUnit;
            Frame.style.backgroundImage = Background.FromRenderTexture(_scaler!.Fit(scale));
        }

        private Vector2Int ScreenSize()
        {
            RenderTexture target = _panel.targetTexture;
            return target != null
                ? new Vector2Int(target.width, target.height)
                : new Vector2Int(Screen.width, Screen.height);
        }
    }
}
