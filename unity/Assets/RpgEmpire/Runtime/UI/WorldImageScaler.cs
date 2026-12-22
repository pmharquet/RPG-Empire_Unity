using System;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace RpgEmpire.Runtime.UI
{
    /// <summary>
    /// Garde des pixels nets et réguliers quand l'image du monde n'est pas agrandie d'un facteur entier. L'image est
    /// d'abord agrandie en Point au facteur entier supérieur ; l'affichage de <see cref="Output"/> la réduit ensuite
    /// en bilinéaire à <see cref="PixelScale.Size"/>. Le bord d'un pixel d'art est ainsi flou sur un pixel d'écran au
    /// plus. Si le facteur est entier, <see cref="Output"/> est l'image elle-même et rien n'est calculé.
    /// </summary>
    public sealed class WorldImageScaler : IDisposable
    {
        private readonly RenderTexture _image;
        private RenderTexture? _enlarged;

        /// <param name="image">Image du monde, en filtre Point, cible de la caméra du monde.</param>
        public WorldImageScaler(RenderTexture image)
        {
            if (image.filterMode != FilterMode.Point)
            {
                throw new ArgumentException("L'image du monde doit être en filtre Point.", nameof(image));
            }

            _image = image;
            RenderPipelineManager.endCameraRendering += OnCameraRendered;
        }

        /// <summary>Texture à afficher dans le rectangle de <see cref="PixelScale"/>.</summary>
        public RenderTexture Output => _enlarged != null ? _enlarged : _image;

        /// <summary>
        /// Adapte <see cref="Output"/> à cet agrandissement et la renvoie. À appeler quand l'écran change de taille :
        /// la texture précédente est détruite si le facteur change.
        /// </summary>
        public RenderTexture Fit(PixelScale scale)
        {
            if (scale.IsWhole)
            {
                ReleaseEnlarged();
                return Output;
            }

            int width = _image.width * scale.Factor;
            if (_enlarged == null || _enlarged.width != width)
            {
                ReleaseEnlarged();
                RenderTextureDescriptor descriptor = _image.descriptor;
                descriptor.width = width;
                descriptor.height = _image.height * scale.Factor;
                descriptor.depthBufferBits = 0;
                _enlarged = new RenderTexture(descriptor)
                {
                    name = "World Image Enlarged",
                    filterMode = FilterMode.Bilinear,
                    wrapMode = TextureWrapMode.Clamp,
                };

                // La caméra peut être à l'arrêt : ne pas attendre son prochain rendu.
                Refresh();
            }

            return Output;
        }

        /// <summary>Recopie l'image du monde. Appelée d'elle-même après chaque rendu de sa caméra.</summary>
        public void Refresh()
        {
            if (_enlarged == null)
            {
                return;
            }

            RenderTexture previous = RenderTexture.active;
            Graphics.Blit(_image, _enlarged);
            RenderTexture.active = previous;
        }

        public void Dispose()
        {
            RenderPipelineManager.endCameraRendering -= OnCameraRendered;
            ReleaseEnlarged();
        }

        private void OnCameraRendered(ScriptableRenderContext context, Camera camera)
        {
            if (camera.targetTexture == _image)
            {
                Refresh();
            }
        }

        private void ReleaseEnlarged()
        {
            if (_enlarged != null)
            {
                _enlarged.Release();
                Object.Destroy(_enlarged);
                _enlarged = null;
            }
        }
    }
}
