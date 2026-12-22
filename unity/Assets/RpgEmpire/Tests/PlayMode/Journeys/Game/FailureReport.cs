using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using RpgEmpire.Runtime.UI;
using RpgEmpire.Runtime.World;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UIElements;

namespace RpgEmpire.Tests.PlayMode.Journeys
{
    /// <summary>
    /// Garde l'image et l'état du jeu au moment d'un échec, dans <c>unity/TestResults/parcours</c>. L'image est rendue
    /// exprès : sans fenêtre, Unity n'a pas d'écran à capturer et n'appelle jamais WaitForEndOfFrame.
    /// </summary>
    internal static class FailureReport
    {
        public static IEnumerator Save(string journey, JourneyFailure failure)
        {
            string folder = Path.GetFullPath(Path.Combine(Application.dataPath, "../TestResults/parcours"));
            string report = Path.Combine(folder, $"{journey}.txt");
            string picture = Path.Combine(folder, $"{journey}.png");
            Directory.CreateDirectory(folder);
            File.Delete(picture);
            File.WriteAllText(report, failure.Message);

            var target = new RenderTexture(
                GameScreen.ReferenceWidth, GameScreen.ReferenceHeight, 24, RenderTextureFormat.ARGB32,
                RenderTextureReadWrite.sRGB);
            using (new PanelCapture(target))
            {
                // Le monde d'abord : l'interface l'affiche en fond à l'image suivante.
                RenderWorld();
                yield return null;
                yield return null;
                Texture2D image = Read(target);
                if (IsUniform(image))
                {
                    File.AppendAllText(report, "\nPas d'image : le rendu obtenu est uniforme.\n");
                }
                else
                {
                    File.WriteAllBytes(picture, image.EncodeToPNG());
                }

                Object.Destroy(image);
            }

            target.Release();
            Object.Destroy(target);
            Debug.Log($"Parcours {journey} en échec, constat dans {folder}");
        }

        private static void RenderWorld()
        {
            WorldCamera world = Object.FindAnyObjectByType<WorldCamera>();
            if (world == null)
            {
                return;
            }

            var camera = world.GetComponent<Camera>();
            var request = new UniversalRenderPipeline.SingleCameraRequest { destination = world.Image };
            if (RenderPipeline.SupportsRenderRequest(camera, request))
            {
                RenderPipeline.SubmitRenderRequest(camera, request);
            }
        }

        private static Texture2D Read(RenderTexture source)
        {
            RenderTexture previous = RenderTexture.active;
            RenderTexture.active = source;
            var image = new Texture2D(source.width, source.height, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, source.width, source.height), 0, 0);
            image.Apply();
            RenderTexture.active = previous;
            return image;
        }

        private static bool IsUniform(Texture2D image)
        {
            Color32[] pixels = image.GetPixels32();
            return pixels.All(pixel => pixel.r == pixels[0].r && pixel.g == pixels[0].g && pixel.b == pixels[0].b);
        }

        /// <summary>Détourne tous les panneaux vers une même image, du fond vers l'avant, puis les rend à l'écran.</summary>
        private sealed class PanelCapture : System.IDisposable
        {
            private readonly List<(PanelSettings Panel, RenderTexture Target, bool Clears)> _panels;

            public PanelCapture(RenderTexture target)
            {
                _panels = Object.FindObjectsByType<UIDocument>(FindObjectsSortMode.None)
                    .Select(document => document.panelSettings)
                    .Where(panel => panel != null)
                    .Distinct()
                    .OrderBy(panel => panel.sortingOrder)
                    .Select(panel => (panel, panel.targetTexture, panel.clearColor))
                    .ToList();
                for (int i = 0; i < _panels.Count; i++)
                {
                    _panels[i].Panel.targetTexture = target;
                    _panels[i].Panel.clearColor = i == 0;
                }
            }

            public void Dispose()
            {
                foreach ((PanelSettings panel, RenderTexture target, bool clears) in _panels)
                {
                    panel.targetTexture = target;
                    panel.clearColor = clears;
                }
            }
        }
    }
}
