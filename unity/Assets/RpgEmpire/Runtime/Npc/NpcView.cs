#nullable enable

using RpgEmpire.Domain.Common;
using RpgEmpire.Domain.Dialogue;
using RpgEmpire.Runtime.Animation;
using RpgEmpire.Runtime.Player;
using RpgEmpire.Runtime.World;
using UnityEngine;

namespace RpgEmpire.Runtime.Npc
{
    /// <summary>PNJ immobile, posé aux pieds sur son ombre ronde, sans collision (JOU-07, CHOIX-03).</summary>
    [RequireComponent(typeof(CharacterSpriteRenderer))]
    public sealed class NpcView : MonoBehaviour
    {
        private CharacterVisual? _visual;

        /// <param name="shadow">Matériau RpgEmpire/GroundShadow, partagé.</param>
        /// <param name="groundHeight">Hauteur du sol sous ses pieds, en tuiles.</param>
        public void Initialize(NpcDefinition npc, CharacterSpriteAsset sprite, Material shadow, float groundHeight)
        {
            name = npc.Id;
            transform.position = WorldProjection.ToWorld(new MapPosition(npc.X, npc.Y).SnappedToPixel(), groundHeight);
            var spriteRenderer = GetComponent<CharacterSpriteRenderer>();
            spriteRenderer.Initialize(sprite);
            _visual = new CharacterVisual(spriteRenderer, shadow);
        }

        private void Update() => _visual?.Animate(Time.deltaTime);

        private void OnDestroy() => _visual?.Dispose();
    }
}
