using System;
using System.Collections.Generic;
using System.Linq;
using RpgEmpire.Runtime.UI;
using RpgEmpire.Tests.PlayMode.App;
using UnityEngine;
using UnityEngine.UIElements;
using UnityEngine.Video;
using Object = UnityEngine.Object;

namespace RpgEmpire.Tests.PlayMode.Journeys
{
    /// <summary>
    /// Lit le lecteur vidéo, le son et l'écran. L'interface est dessinée dans une image de 1920×1080 tant que cet
    /// objet vit : les images de l'intro, 1080×1080, y gardent leur taille.
    /// </summary>
    internal sealed class IntroLink : IIntroWatch, IDisposable
    {
        private const string SoundName = "introScreen";
        private const int Width = 1920;
        private const int Height = 1080;
        private const int Cells = 6;
        private const int CellSize = Height / Cells;

        private readonly RenderTexture _screen = new RenderTexture(
            Width, Height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);

        private readonly PanelSettings _panel;

        public IntroLink()
        {
            _panel = Object.FindAnyObjectByType<GameScreen>().GetComponent<UIDocument>().panelSettings;
            _panel.targetTexture = _screen;
        }

        public float Now => Time.realtimeSinceStartup;

        public int Frame
        {
            get
            {
                VideoPlayer video = Object.FindAnyObjectByType<VideoPlayer>();
                return video != null && video.isPlaying ? Math.Max(0, (int)video.frame) : -1;
            }
        }

        public float SoundSeconds => Object.FindObjectsByType<AudioSource>(FindObjectsSortMode.None)
            .Where(source => source.isPlaying && source.clip != null && source.clip.name == SoundName)
            .Select(source => source.timeSamples / (float)source.clip.frequency)
            .DefaultIfEmpty(0f)
            .Max();

        public IReadOnlyList<float> Photograph(string name)
        {
            Color32[] pixels = CaptureFile.Save(_screen, name);
            var cells = new float[Cells * Cells];
            for (int y = 0; y < Height; y++)
            {
                // La première ligne lue est celle du bas de l'écran.
                int row = (Height - 1 - y) / CellSize;
                for (int x = 0; x < Height; x++)
                {
                    Color32 pixel = pixels[(y * Width) + ((Width - Height) / 2) + x];
                    cells[(row * Cells) + (x / CellSize)] += (pixel.r + pixel.g + pixel.b) / 3f;
                }
            }

            return cells.Select(sum => sum / (CellSize * CellSize)).ToArray();
        }

        // Le panneau est un fichier du projet : lui laisser une image détruite toucherait les tests suivants.
        public void Dispose()
        {
            _panel.targetTexture = null;
            Object.Destroy(_screen);
        }
    }
}
