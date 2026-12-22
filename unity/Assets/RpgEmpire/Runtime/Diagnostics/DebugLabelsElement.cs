#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System.Collections.Generic;
using RpgEmpire.Runtime.World;
using UnityEngine.UIElements;

namespace RpgEmpire.Runtime.Diagnostics
{
    /// <summary>Tous les textes du mode debug dans un seul élément.</summary>
    internal sealed class DebugLabelsElement : VisualElement
    {
        private readonly IReadOnlyList<DebugLabel> _labels;

        public DebugLabelsElement(IReadOnlyList<DebugLabel> labels)
        {
            _labels = labels;
            name = "debug-labels";
            pickingMode = PickingMode.Ignore;
            this.StretchToParentSize();
            generateVisualContent += Draw;
        }

        private void Draw(MeshGenerationContext context)
        {
            // Les textes sont placés en pixels de l'image du monde, l'interface a son propre repère.
            float scale = contentRect.width / WorldCamera.ImageWidth;
            for (int i = 0; i < _labels.Count; i++)
            {
                DebugLabel label = _labels[i];
                context.DrawText(label.Text, label.Pixel * scale, DebugCanvas.FontSize * scale, label.Color);
            }
        }
    }
}
#endif
