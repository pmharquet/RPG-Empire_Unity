#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using RpgEmpire.Runtime.Flow;
using RpgEmpire.Runtime.Input;
using RpgEmpire.Runtime.UI;
using RpgEmpire.Runtime.UI.Common;
using RpgEmpire.Runtime.UI.Dialogue;
using RpgEmpire.Runtime.UI.Hud;
using RpgEmpire.Runtime.UI.Inventory;
using RpgEmpire.Runtime.UI.Menus;
using RpgEmpire.Runtime.UI.Quests;
using RpgEmpire.Runtime.UI.Shop;
using RpgEmpire.Runtime.World;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace RpgEmpire.Tests.PlayMode.UiCaptures
{
    /// <summary>
    /// Toute l'interface du jeu sur le vrai panneau, devant un monde d'une seule couleur vive, rendue dans une image de
    /// 1280×720 : une unité d'interface y vaut un pixel. Rien n'avance avec le temps.
    /// </summary>
    internal sealed class UiStage : IDisposable
    {
        /// <summary>
        /// Couleur du monde. Vive, elle se voit à travers un fond qui n'est plus opaque ; chaque composante vaut 0 ou 1,
        /// que l'espace de couleur ne change pas.
        /// </summary>
        public static readonly Color WorldColor = Color.magenta;

        private const string Templates = "Assets/RpgEmpire/Content/UI/";

        private readonly List<Object> _created = new List<Object>();
        private readonly List<IDisposable> _parts = new List<IDisposable>();
        private readonly RenderTexture _image;
        private readonly UiHost _host;

        /// <param name="zoom">1 pour un écran de 720 lignes, 1,5 pour 1080, 2 pour 1440.</param>
        public UiStage(FixedGame game, float zoom = 1f)
        {
            _image = Track(new RenderTexture(
                Mathf.RoundToInt(GameScreen.ReferenceWidth * zoom),
                Mathf.RoundToInt(GameScreen.ReferenceHeight * zoom), 24, RenderTextureFormat.ARGB32,
                RenderTextureReadWrite.sRGB));
            PanelSettings panel = Track(Object.Instantiate(Load<PanelSettings>("Assets/Settings/GamePanel.asset")));
            panel.targetTexture = _image;
            panel.clearColor = true;

            GameObject owner = Track(new GameObject("UI Stage"));
            owner.SetActive(false);
            owner.AddComponent<UIDocument>().panelSettings = panel;
            Screen = owner.AddComponent<GameScreen>();
            _host = owner.AddComponent<UiHost>();
            owner.SetActive(true);
            Screen.Show(CreateWorld());

            var hudView = new HudView(Add("Hud/Hud.uxml", UiLayer.Hud));
            PlayerStatus = new PlayerStatusPresenter(hudView);
            ZoneBanner = new ZoneBannerPresenter(hudView);

            Inventory = Own(new InventoryPresenter(_host.Screens, game, game));
            Shop = Own(new ShopPresenter(_host.Screens, game, game, game));
            QuestBoard = Own(new QuestBoardPresenter(_host.Screens, game, game));
            QuestJournal = Own(new QuestJournalPresenter(_host.Screens, game));
            Dialogue = new DialoguePresenter(_host.Screens, new DialogueSettings { ProgressiveText = false });
            Own(new CatalogScreenView(Add("Inventory/InventoryScreen.uxml", UiLayer.Screen), Inventory));
            Own(new ShopScreenView(Add("Shop/ShopScreen.uxml", UiLayer.Screen), Shop));
            Own(new QuestBoardView(Add("Quests/QuestBoard.uxml", UiLayer.Screen), QuestBoard, _host.Hints));
            Own(new QuestJournalView(Add("Quests/QuestJournal.uxml", UiLayer.Screen), QuestJournal));
            Own(new DialogueView(Add("Dialogue/Dialogue.uxml", UiLayer.Screen), Dialogue, _host.Hints));

            Flow = new GameFlow(_host.Screens);
            Flow.FinishIntro();
            VisualElement menus = Add("Menus/Menus.uxml", UiLayer.Menu);
            MainMenu = new MainMenuPresenter(Flow, game, game, game);
            Pause = new PausePresenter(Flow, game, game, game);
            Slideshow = new SlideshowPresenter(Flow);

            // Comme MenusRoot : c'est sa vue qui cache un écran fermé, donc chacun a la sienne, même jamais ouvert ici.
            Own(new IntroView(menus.Require<VisualElement>("intro"), new IntroPresenter(Flow, game)));
            Own(new MainMenuView(menus.Require<VisualElement>("main-menu"), MainMenu));
            Own(new LoadFailureView(
                menus.Require<VisualElement>("load-failure"), new LoadFailurePresenter(Flow, game)));
            Own(new PauseView(menus.Require<VisualElement>("pause"), Pause));
            Own(new SlideshowView(menus.Require<VisualElement>("slideshow"), Slideshow));

            _host.Hints.Use(KeyboardLabel);
        }

        public GameScreen Screen { get; }

        public GameFlow Flow { get; }

        public PlayerStatusPresenter PlayerStatus { get; }

        public ZoneBannerPresenter ZoneBanner { get; }

        public InventoryPresenter Inventory { get; }

        public ShopPresenter Shop { get; }

        public QuestBoardPresenter QuestBoard { get; }

        public QuestJournalPresenter QuestJournal { get; }

        public DialoguePresenter Dialogue { get; }

        public MainMenuPresenter MainMenu { get; }

        public PausePresenter Pause { get; }

        public SlideshowPresenter Slideshow { get; }

        /// <summary>Dans le jeu, <see cref="PhaseScreens"/> ouvre ces écrans selon la phase.</summary>
        public void Open(UiScreen screen) => _host.Screens.Open(screen);

        /// <summary>À lire après au moins deux images de jeu. À détruire par l'appelant.</summary>
        public Texture2D Photograph()
        {
            RenderTexture previous = RenderTexture.active;
            RenderTexture.active = _image;
            var copy = new Texture2D(_image.width, _image.height, TextureFormat.RGB24, false);
            copy.ReadPixels(new Rect(0, 0, _image.width, _image.height), 0, 0);
            copy.Apply();
            RenderTexture.active = previous;
            return copy;
        }

        public void Dispose()
        {
            foreach (IDisposable part in _parts)
            {
                part.Dispose();
            }

            foreach (Object created in _created)
            {
                Object.Destroy(created);
            }
        }

        private static T Load<T>(string path)
            where T : Object
        {
            T asset = AssetDatabase.LoadAssetAtPath<T>(path);
            return asset != null ? asset : throw new InvalidOperationException($"{path} introuvable.");
        }

        // Touches du jeu Java, sur un clavier américain : l'image ne doit pas dépendre du clavier de la machine.
        private static string KeyboardLabel(InputButtons button) => button switch
        {
            InputButtons.Confirm => "Entrée",
            InputButtons.Use => "Espace",
            InputButtons.Back => "Échap",
            InputButtons.NextTab => "E",
            InputButtons.PreviousTab => "Q",
            InputButtons.CloseInteract => "F",
            InputButtons.CloseInventory => "E",
            InputButtons.CloseJournal => "G",
            InputButtons.Accept => "O",
            InputButtons.Refuse => "N",
            InputButtons.PreviousImage => "Alt",
            _ => throw new ArgumentOutOfRangeException(nameof(button), button, "Touche absente des captures.")
        };

        private RenderTexture CreateWorld()
        {
            RenderTexture world = Track(new RenderTexture(WorldCamera.ImageWidth, WorldCamera.ImageHeight, 0)
            {
                filterMode = FilterMode.Point
            });
            RenderTexture previous = RenderTexture.active;
            RenderTexture.active = world;
            GL.Clear(false, true, WorldColor);
            RenderTexture.active = previous;
            return world;
        }

        private TemplateContainer Add(string template, UiLayer layer) =>
            _host.Add(Load<VisualTreeAsset>(Templates + template), layer);

        private T Own<T>(T part)
            where T : IDisposable
        {
            _parts.Add(part);
            return part;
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
