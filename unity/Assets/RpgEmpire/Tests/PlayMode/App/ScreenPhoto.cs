using System;
using RpgEmpire.Runtime.UI;
using RpgEmpire.Runtime.World;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace RpgEmpire.Tests.PlayMode.App
{
    /// <summary>
    /// L'écran du jeu ouvert, interface comprise, dessiné dans une image de 1920×1080 tant que cet objet vit : en
    /// batchmode, rien n'est dessiné à l'écran.
    /// </summary>
    internal sealed class ScreenPhoto : IDisposable
    {
        private readonly RenderTexture _image = new RenderTexture(
            1920, 1080, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);

        private readonly PanelSettings _panel;

        public ScreenPhoto()
        {
            _panel = Object.FindAnyObjectByType<GameScreen>().GetComponent<UIDocument>().panelSettings;
            _panel.targetTexture = _image;
        }

        /// <summary>Redessine le monde. L'écran le montre à l'image suivante.</summary>
        public static void RenderWorld()
        {
            var world = Object.FindAnyObjectByType<WorldCamera>();
            var request = new UniversalRenderPipeline.SingleCameraRequest { destination = world.Image };
            RenderPipeline.SubmitRenderRequest(world.GetComponent<Camera>(), request);
        }

        /// <summary>Garde la dernière image dessinée. Utilisable dans TearDown, où plus aucune image ne passe.</summary>
        /// <returns>Faux si l'image n'a qu'une couleur : rien n'a été dessiné.</returns>
        public bool Save(string name)
        {
            Color32[] pixels = CaptureFile.Save(_image, name);
            return Array.Exists(pixels, pixel => !pixel.Equals(pixels[0]));
        }

        // Le panneau est un fichier du projet : lui laisser une image détruite toucherait les tests suivants.
        public void Dispose()
        {
            _panel.targetTexture = null;
            Object.Destroy(_image);
        }
    }
}
