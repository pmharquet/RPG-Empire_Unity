#nullable enable

using RpgEmpire.Domain.Common;
using RpgEmpire.Runtime.Animation;
using RpgEmpire.Runtime.World;
using UnityEngine;

namespace RpgEmpire.Runtime.Interaction
{
    /// <summary>Repère flottant au-dessus du décor : invite F, point d'exclamation. Origine en bas au milieu.</summary>
    [RequireComponent(typeof(CharacterSpriteRenderer))]
    public sealed class OverheadSprite : MonoBehaviour
    {
        // Devant tous les calques du haut : la hauteur rapproche de la caméra sans déplacer l'image.
        private const float Height = 20f;

        private Renderer _renderer = null!;

        /// <summary>Reste caché jusqu'au premier <see cref="ShowAt"/>.</summary>
        public void Initialize(CharacterSpriteAsset sprite)
        {
            GetComponent<CharacterSpriteRenderer>().Initialize(sprite);
            _renderer = GetComponent<Renderer>();
            _renderer.enabled = false;
        }

        /// <summary>Affiche l'image, bas centré sur ce point de la carte.</summary>
        public void ShowAt(MapPosition position)
        {
            transform.position = WorldProjection.ToWorld(position.SnappedToPixel(), Height);
            _renderer.enabled = true;
        }

        public void Hide() => _renderer.enabled = false;
    }
}
