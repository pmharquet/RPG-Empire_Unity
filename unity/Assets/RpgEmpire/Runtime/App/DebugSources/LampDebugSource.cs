using RpgEmpire.Domain.Lighting;
using RpgEmpire.Runtime.Diagnostics;
using RpgEmpire.Runtime.Lighting;
using UnityEngine;

namespace RpgEmpire.Runtime.App.DebugSources
{
    /// <summary>Lampes choisies par la réserve, telles que réglées à l'image précédente.</summary>
    public sealed class LampDebugSource : IDebugSource
    {
        private readonly PointLightPool _lamps;

        public LampDebugSource(PointLightPool lamps)
        {
            _lamps = lamps;
        }

        public void Draw(DebugCanvas canvas)
        {
            for (int i = 0; i < PointLightPool.MaxLights; i++)
            {
                if (_lamps.TryGetLamp(i, out PointLightDefinition? definition, out LightSlot slot, out Light? lamp))
                {
                    canvas.Lamp(definition.Id, lamp.transform.position, lamp.range, lamp.intensity, slot.Shadow);
                }
            }
        }
    }
}
