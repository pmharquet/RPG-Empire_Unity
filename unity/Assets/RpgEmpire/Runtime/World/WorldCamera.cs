using RpgEmpire.Domain.Common;
using UnityEngine;

namespace RpgEmpire.Runtime.World
{
    /// <summary>Caméra du monde : rend dans <see cref="Image"/>, à raison d'un pixel par pixel d'art.</summary>
    [RequireComponent(typeof(Camera))]
    public sealed class WorldCamera : MonoBehaviour
    {
        public const int ImageWidth = 960;
        public const int ImageHeight = 540;

        private Camera _camera = null!;
        private RenderTexture _image = null!;

        /// <summary>Image du monde, disponible dès la fin de Awake. À afficher par agrandissement entier.</summary>
        public RenderTexture Image => _image;

        /// <summary>Centre l'image sur cette position, calée sur la grille de pixels.</summary>
        public void Follow(MapPosition focus) =>
            transform.position = WorldProjection.CameraPosition(focus.SnappedToPixel());

        private void Awake()
        {
            _image = new RenderTexture(ImageWidth, ImageHeight, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB)
            {
                name = "World Image",
                filterMode = FilterMode.Point,
                antiAliasing = 1,
            };
            _camera = GetComponent<Camera>();
            _camera.targetTexture = _image;
            WorldProjection.Configure(_camera, ImageWidth, ImageHeight);
        }

        private void OnDestroy()
        {
            _camera.targetTexture = null;
            _image.Release();
            Destroy(_image);
        }
    }
}
