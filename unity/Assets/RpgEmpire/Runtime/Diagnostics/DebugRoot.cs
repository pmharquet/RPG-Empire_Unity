using System.Diagnostics;
using RpgEmpire.Domain.Common;
using RpgEmpire.Runtime.World;
using UnityEngine;

namespace RpgEmpire.Runtime.Diagnostics
{
    /// <summary>
    /// Mode debug du jeu, posé dans la scène de démarrage. Coupé, il ne fait que lire la touche F1. Dans une version
    /// finale, le compilateur retire les appels à ses méthodes, évaluation des arguments comprise.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class DebugRoot : MonoBehaviour
    {
        // Sérialisé partout, car la scène a le même format dans toutes les versions, mais lu hors version finale.
#pragma warning disable CS0414
        [Tooltip("Shader Hidden/RpgEmpire/DebugLines.")]
        [SerializeField] private Shader _lineShader = null!;
#pragma warning restore CS0414

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        private readonly DebugCanvas _canvas = new DebugCanvas();
        private DebugContext? _context;
        private DebugControls? _controls;
        private DebugLinesRenderer? _lines;
        private DebugLabelsElement? _labels;
#endif

        /// <summary>À appeler pour chaque monde créé : le mode reste actif s'il l'était.</summary>
        [Conditional("UNITY_EDITOR")]
        [Conditional("DEVELOPMENT_BUILD")]
        public void Initialize(DebugContext context)
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            _context = context;
            _controls ??= new DebugControls(context.Input, () => _context?.PlayerHealth);
#endif
        }

        /// <summary>À appeler avant de libérer ce monde : plus rien ne le lit jusqu'au prochain <see cref="Initialize"/>.</summary>
        [Conditional("UNITY_EDITOR")]
        [Conditional("DEVELOPMENT_BUILD")]
        public void Clear()
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            _context = null;
            _labels?.RemoveFromHierarchy();
#endif
        }

        /// <summary>
        /// À appeler une fois par image, pause comprise, après la lecture des entrées et le cadrage de la caméra. Sans
        /// effet sans monde.
        /// </summary>
        [Conditional("UNITY_EDITOR")]
        [Conditional("DEVELOPMENT_BUILD")]
        public void Tick()
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (_context == null || _controls == null)
            {
                return;
            }

            _controls.Read();
            if (_controls.IsActive)
            {
                Draw(_context);
            }
            else
            {
                _labels?.RemoveFromHierarchy();
            }
#endif
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        private void OnDestroy()
        {
            _labels?.RemoveFromHierarchy();
            _lines?.Dispose();
        }

        private void Draw(DebugContext context)
        {
            _lines ??= new DebugLinesRenderer(_lineShader, context.Camera.GetComponent<Camera>());
            _labels ??= new DebugLabelsElement(_canvas.Labels);
            if (_labels.parent != context.Labels)
            {
                context.Labels.Add(_labels);
            }

            _canvas.Begin(VisibleArea(context.Camera.transform));
            if (context.Ground != null)
            {
                _canvas.GroundHeights(context.Ground);
            }

            for (int i = 0; i < context.Sources.Count; i++)
            {
                context.Sources[i].Draw(_canvas);
            }

            _lines.Render(_canvas.Lines);
            _labels.MarkDirtyRepaint();
        }

        private static MapArea VisibleArea(Transform camera)
        {
            const float Width = (float)WorldCamera.ImageWidth / MapPosition.PixelsPerTile;
            const float Height = (float)WorldCamera.ImageHeight / MapPosition.PixelsPerTile;
            MapPosition center = WorldProjection.ToMap(camera.position + (camera.forward * WorldProjection.CameraDistance));
            return new MapArea(center.X - (Width / 2f), center.Row - (Height / 2f), Width, Height);
        }
#endif
    }
}
