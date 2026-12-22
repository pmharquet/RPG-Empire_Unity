#nullable enable

using RpgEmpire.Runtime.Animation;
using RpgEmpire.Runtime.World;
using UnityEngine;

namespace RpgEmpire.Runtime.Interaction
{
    /// <summary>Herbe de soin, montrée cueillie tant qu'elle n'a pas repoussé.</summary>
    [RequireComponent(typeof(CharacterSpriteRenderer))]
    public sealed class HerbView : MonoBehaviour
    {
        private CharacterSpriteRenderer _sprite = null!;
        private HerbPatches _herbs = null!;
        private string _spotId = "";

        /// <param name="groundHeight">Hauteur du sol sous l'herbe, en tuiles.</param>
        public void Initialize(HerbPatches herbs, HerbSpot spot, CharacterSpriteAsset sprite, float groundHeight)
        {
            _herbs = herbs;
            _spotId = spot.Id;
            name = spot.Id;
            transform.position = WorldProjection.ToWorld(spot.Position.SnappedToPixel(), groundHeight);
            _sprite = GetComponent<CharacterSpriteRenderer>();
            _sprite.Initialize(sprite);
        }

        // Après l'Update de la racine de composition, donc dans l'image même de la récolte.
        private void LateUpdate()
        {
            if (_herbs != null)
            {
                _sprite.Play(_herbs.IsGrown(_spotId) ? ClipIds.Idle : ClipIds.Picked, SpriteDirection.Down);
            }
        }
    }
}
