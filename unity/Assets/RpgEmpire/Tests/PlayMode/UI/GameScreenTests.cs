using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using RpgEmpire.Runtime.UI;
using RpgEmpire.Runtime.UI.Common;
using RpgEmpire.Runtime.World;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
#if UNITY_EDITOR
using RpgEmpire.Tests.PlayMode.UiCaptures;
#endif

namespace RpgEmpire.Tests.PlayMode.UI
{
    public sealed class GameScreenTests
    {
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

        /// <summary>Les couches couvrent l'image du monde agrandie, au pixel près.</summary>
        [UnityTest]
        [Timeout(60000)]
        public IEnumerator Layers_CoverTheWorldImage([ValueSource(nameof(Screens))] ScreenCase screenCase)
        {
            var panel = Track(ScriptableObject.CreateInstance<PanelSettings>());
            panel.targetTexture = Track(new RenderTexture(screenCase.Width, screenCase.Height, 24));
            var owner = Track(new GameObject("Screen"));
            owner.SetActive(false);
            owner.AddComponent<UIDocument>().panelSettings = panel;
            var screen = owner.AddComponent<GameScreen>();
            VisualElement layer = owner.AddComponent<UiHost>().GetLayer(UiLayer.Hud);
            owner.SetActive(true);

            screen.Show(Track(new RenderTexture(WorldCamera.ImageWidth, WorldCamera.ImageHeight, 24)
            {
                filterMode = FilterMode.Point
            }));
            yield return null;
            yield return null;

            Rect bounds = layer.worldBound;
            float scale = layer.scaledPixelsPerPoint;
            Assert.That(layer.resolvedStyle.width, Is.EqualTo(GameScreen.ReferenceWidth).Within(1f / scale));
            Assert.That(bounds.xMin * scale, Is.EqualTo(screenCase.Image.xMin).Within(0.01f));
            Assert.That(bounds.yMin * scale, Is.EqualTo(screenCase.Image.yMin).Within(0.01f));
            Assert.That(bounds.xMax * scale, Is.EqualTo(screenCase.Image.xMax).Within(0.01f));
            Assert.That(bounds.yMax * scale, Is.EqualTo(screenCase.Image.yMax).Within(0.01f));
        }

#if UNITY_EDITOR
        /// <summary>
        /// Passer de la fenêtre au plein écran pendant le menu ou la pause (BUG-30) : 1920×1200 agrandit 1,5 fois
        /// l'interface de 1280×720, sous une bande noire de 60 px.
        /// </summary>
        [UnityTest]
        [Timeout(60000)]
        public IEnumerator Menu_FollowsAScreenThatChangesSize([ValueSource(nameof(Menus))] MenuCase menu)
        {
            using var stage = new UiStage(new FixedGame());
            stage.Open(menu.IsPause ? stage.Pause : (UiScreen)stage.MainMenu);
            yield return WaitForLayout();
            AssertPlaces(stage, menu, 1f, 0f);

            Enlarge(stage);
            yield return WaitForLayout();
            AssertPlaces(stage, menu, 1.5f, 60f);
        }

        /// <summary>
        /// Témoin du test précédent : privé de son Update, l'écran laisse le menu à son ancienne place, dans un coin.
        /// </summary>
        [UnityTest]
        [Timeout(60000)]
        public IEnumerator Menu_StaysInTheCorner_WithoutTheScreenUpdate([ValueSource(nameof(Menus))] MenuCase menu)
        {
            using var stage = new UiStage(new FixedGame());
            stage.Open(menu.IsPause ? stage.Pause : (UiScreen)stage.MainMenu);
            yield return WaitForLayout();

            stage.Screen.enabled = false;
            Enlarge(stage);
            yield return WaitForLayout();
            AssertPlaces(stage, menu, 1f, 0f);
        }

        /// <summary>Places du titre et de la liste dans le repère de 1280×720.</summary>
        private static IEnumerable<MenuCase> Menus() => new[]
        {
            new MenuCase("main-menu", new Vector2(384.67f, 263.6f), new Vector2(351.33f, 361.07f)),
            new MenuCase("pause", new Vector2(360f, 383.6f), new Vector2(360f, 454.4f))
        };

        private static IEnumerator WaitForLayout()
        {
            for (int frame = 0; frame < 4; frame++)
            {
                yield return null;
            }
        }

        private static void AssertPlaces(UiStage stage, MenuCase menu, float scale, float top)
        {
            VisualElement root = stage.Screen.Frame.Q(menu.Name);
            var origin = new Vector2(0f, top);
            AssertPlace(root.Q(className: "rpg-title"), origin + (menu.Title * scale), "titre");
            AssertPlace(root.Q($"{menu.Name}-options"), origin + (menu.Options * scale), "options");
        }

        // En pixels d'écran, à un pixel près : Unity y arrondit les bords.
        private static void AssertPlace(VisualElement element, Vector2 expected, string name)
        {
            Vector2 place = element.worldBound.position * element.scaledPixelsPerPoint;
            Assert.That(place.x, Is.EqualTo(expected.x).Within(1f), $"{name}, gauche");
            Assert.That(place.y, Is.EqualTo(expected.y).Within(1f), $"{name}, haut");
        }

        private void Enlarge(UiStage stage) =>
            stage.Screen.GetComponent<UIDocument>().panelSettings.targetTexture =
                Track(new RenderTexture(1920, 1200, 24));

        public readonly struct MenuCase
        {
            public MenuCase(string name, Vector2 title, Vector2 options)
            {
                Name = name;
                Title = title;
                Options = options;
            }

            public string Name { get; }

            public Vector2 Title { get; }

            public Vector2 Options { get; }

            public bool IsPause => Name == "pause";

            public override string ToString() => Name;
        }
#endif

        private static IEnumerable<ScreenCase> Screens() => new[]
        {
            new ScreenCase(1920, 1080, new Rect(0f, 0f, 1920f, 1080f)),
            new ScreenCase(2560, 1440, new Rect(0f, 0f, 2560f, 1440f)),
            new ScreenCase(3840, 2160, new Rect(0f, 0f, 3840f, 2160f)),
            new ScreenCase(1366, 768, new Rect(0f, 0f, 1366f, 768f)),
            new ScreenCase(1920, 1200, new Rect(0f, 60f, 1920f, 1080f))
        };

        private T Track<T>(T created)
            where T : Object
        {
            _created.Add(created);
            return created;
        }

        public readonly struct ScreenCase
        {
            public ScreenCase(int width, int height, Rect image)
            {
                Width = width;
                Height = height;
                Image = image;
            }

            public int Width { get; }

            public int Height { get; }

            /// <summary>Place attendue de l'image du monde, en pixels d'écran.</summary>
            public Rect Image { get; }

            public override string ToString() => $"{Width}x{Height}";
        }
    }
}
