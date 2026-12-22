#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using RpgEmpire.Runtime.UI.Common;
using RpgEmpire.Runtime.UI.Menus;
using RpgEmpire.Tests.PlayMode.UiCaptures;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using UnityEngine.Video;

namespace RpgEmpire.Tests.PlayMode.UiMenus
{
    /// <summary>
    /// La vidéo d'intro, carrée, reste entière et centrée sur fond noir (INT-01). Elle est peinte en blanc, devant un
    /// monde de couleur vive : tout ce qui n'est ni blanc à sa place ni noir autour est un défaut.
    /// </summary>
    public sealed class IntroScreenTests
    {
        /// <summary>Pixels ignorés de part et d'autre du bord de la vidéo, où le blanc et le noir se mêlent.</summary>
        private const int Margin = 2;

        private readonly List<Object> _created = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (Object created in _created)
            {
                Object.Destroy(created);
            }

            _created.Clear();
        }

        /// <summary>
        /// En 1920×1080, l'image du jeu remplit l'écran. En 1080×1920, elle n'a que 608 px de haut, entre deux bandes.
        /// </summary>
        [UnityTest, Timeout(60000)]
        public IEnumerator AroundTheVideo_EverythingIsBlack([Values] bool isScreenTaller)
        {
            Vector2Int size = isScreenTaller ? new Vector2Int(1080, 1920) : new Vector2Int(1920, 1080);
            int side = isScreenTaller ? 608 : 1080;
            var target = Track(new RenderTexture(
                size.x, size.y, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB));
            using var stage = new UiStage(new FixedGame());
            PanelSettings panel = stage.Screen.GetComponent<UIDocument>().panelSettings;
            panel.colorClearValue = UiStage.WorldColor;
            panel.targetTexture = target;

            VisualElement intro = stage.Screen.Frame.Require<VisualElement>("intro");
            intro.Q(className: "rpg-intro__hint").SetHidden(true);
            intro.SetHidden(false);
            var host = Track(new GameObject("Intro"));
            using var playback = new IntroPlayback(
                intro.Require<VisualElement>("intro-video"),
                AssetDatabase.LoadAssetAtPath<VideoClip>("Assets/RpgEmpire/Content/UI/Menus/intro.mp4"),
                host,
                null!);
            playback.Prepare();
            playback.PlayVideo();
            PaintWhite(host.GetComponent<VideoPlayer>());
            for (int frame = 0; frame < 4; frame++)
            {
                yield return null;
            }

            var video = new RectInt((size.x - side) / 2, (size.y - side) / 2, side, side);
            Assert.That(FindFault(Read(target), size.x, video), Is.Null);
        }

        /// <summary>Remplace les images de la vidéo, sans toucher à la texture que l'écran affiche.</summary>
        private static void PaintWhite(VideoPlayer player)
        {
            RenderTexture picture = player.targetTexture;
            player.Stop();
            player.targetTexture = null;

            RenderTexture previous = RenderTexture.active;
            RenderTexture.active = picture;
            GL.Clear(false, true, Color.white);
            RenderTexture.active = previous;
        }

        /// <returns>Premier pixel qui n'a pas la couleur attendue, ou null.</returns>
        private static string? FindFault(Color32[] pixels, int width, RectInt video)
        {
            RectInt inside = Grow(video, -Margin);
            RectInt around = Grow(video, Margin);
            for (int i = 0; i < pixels.Length; i++)
            {
                var place = new Vector2Int(i % width, i / width);
                bool isVideo = inside.Contains(place);
                if (!isVideo && around.Contains(place))
                {
                    continue;
                }

                int expected = isVideo ? 255 : 0;
                Color32 color = pixels[i];
                if (IsFar(color.r, expected) || IsFar(color.g, expected) || IsFar(color.b, expected))
                {
                    return $"{(isVideo ? "vidéo" : "fond")}, pixel {place} depuis le bas : {color}";
                }
            }

            return null;
        }

        private static bool IsFar(int level, int expected) => Mathf.Abs(level - expected) > 2;

        private static RectInt Grow(RectInt rect, int pixels) =>
            new RectInt(rect.x - pixels, rect.y - pixels, rect.width + (2 * pixels), rect.height + (2 * pixels));

        private Color32[] Read(RenderTexture target)
        {
            var copy = Track(new Texture2D(target.width, target.height, TextureFormat.RGB24, false));
            RenderTexture previous = RenderTexture.active;
            RenderTexture.active = target;
            copy.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
            RenderTexture.active = previous;
            return copy.GetPixels32();
        }

        private T Track<T>(T created)
            where T : Object
        {
            _created.Add(created);
            return created;
        }
    }
}
#endif
