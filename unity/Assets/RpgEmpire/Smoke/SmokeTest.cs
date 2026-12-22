using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using RpgEmpire.Runtime.App;
using RpgEmpire.Runtime.Save;
using RpgEmpire.Runtime.UI;
using RpgEmpire.Runtime.UI.Common;
using RpgEmpire.Runtime.UI.Menus;
using RpgEmpire.Runtime.World;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UIElements;
using Debug = UnityEngine.Debug;

namespace RpgEmpire.Smoke
{
    /// <summary>
    /// Test de fumée du jeu construit, lancé par <c>unity/tools/build.ps1</c> avec <c>-rpgSmoke "D:\dossier"</c> :
    /// vérifie que le jeu s'ouvre sur son intro, photographie le menu, une partie neuve et le diaporama, vérifie les
    /// images, puis ferme le jeu avec le code 0, ou 1 au premier défaut. Sans cet argument, rien n'est créé.
    /// </summary>
    internal sealed class SmokeTest : MonoBehaviour
    {
        private const string Argument = "-rpgSmoke";
        private const int Width = 1920;
        private const int Height = 1080;

        private const float OpeningSeconds = 30f;

        // Le menu est un logo et quelques lignes sur fond noir.
        private const float MenuMaxShare = 0.98f;
        private const float GameMaxShare = 0.6f;
        private const float SlideMaxShare = 0.8f;

        // La bannière de zone est alors entièrement apparue.
        private const float GameSeconds = 1.5f;

        // L'interface se met en page puis se dessine : deux images, et une de marge.
        private const int SettlingFrames = 3;

        private readonly List<string> _problems = new List<string>();
        private string _folder = string.Empty;
        private RenderTexture _photo = null!;
        private bool _isFinished;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void StartIfRequested()
        {
            string[] arguments = Environment.GetCommandLineArgs();
            if (Application.isEditor || !SmokeArguments.IsRequested(arguments, Argument))
            {
                return;
            }

            // Lu par build.ps1 : sans cette ligne, l'exécutable ne contient pas le test.
            Debug.Log("[fumée] démarré");
            var test = new GameObject(nameof(SmokeTest)).AddComponent<SmokeTest>();
            test._folder = SmokeArguments.FindValue(arguments, Argument) ?? string.Empty;

            // Il se joue avant la première scène et peut la recouvrir. Avec -batchmode, Unity peut l'omettre : la
            // preuve demande une vraie fenêtre.
            if (!SplashScreen.isFinished)
            {
                test._problems.Add("ouverture : écran de démarrage d'Unity avant l'intro");
            }

            test.StartCoroutine(test.Run());
        }

        private void OnEnable() => Application.logMessageReceived += OnLog;

        private void OnDisable() => Application.logMessageReceived -= OnLog;

        private IEnumerator Run()
        {
            if (!Directory.Exists(_folder))
            {
                _problems.Add($"{Argument} demande un dossier existant, et {SaveDirectory.Argument}");
                Finish();
                yield break;
            }

            AudioListener.volume = 0f;
            var game = FindAnyObjectByType<GameBootstrap>();
            VisualElement frame = RedirectInterface();
            yield return WatchOpening(game);
            game.Flow.FinishIntro();
            yield return Photograph("menu", MenuMaxShare, frame, "rpg-main-menu__logo");

            // « Nouvelle Partie », puis le nom proposé.
            game.Handle(UiAction.Submit);
            yield return null;
            game.Handle(UiAction.Submit);
            while (game.World == null)
            {
                yield return null;
            }

            yield return new WaitForSeconds(GameSeconds);
            yield return Photograph(
                "partie",
                GameMaxShare,
                frame,
                "rpg-hud__status-frame",
                "rpg-hud__health-fill",
                "rpg-hud__weapon",
                "rpg-zone-banner");

            // Lisible dans une version finale. 0 Mo : le compteur manque.
            using (ProfilerRecorder memory = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "System Used Memory"))
            {
                yield return null;
                yield return null;
                Debug.Log($"[fumée] mémoire du processus en partie : {memory.LastValue / 1048576} Mo");
            }

            SlideshowPresenter slides = FindAnyObjectByType<MenusRoot>().Slideshow;
            if (!slides.TryOpen())
            {
                _problems.Add("diaporama : refuse de s'ouvrir");
            }

            for (int slide = 1; slides.IsOpen; slide++)
            {
                yield return Photograph($"diaporama-{slide}", SlideMaxShare, frame, $"rpg-slideshow__slide--{slide}");
                slides.Next();
            }

            Finish();
        }

        /// <summary>Du noir, puis l'intro : rien d'autre ne doit se voir avant elle, monde et menu compris.</summary>
        private IEnumerator WatchOpening(GameBootstrap game)
        {
            float limit = Time.realtimeSinceStartup + OpeningSeconds;
            bool isBlack = true;
            while (isBlack && Time.realtimeSinceStartup < limit)
            {
                RenderWorld();
                yield return null;
                Texture2D copy = Read(_photo);
                isBlack = PhotoCheck.IsBlack(copy.GetPixels32());
                if (!isBlack)
                {
                    File.WriteAllBytes(Path.Combine(_folder, "intro.png"), copy.EncodeToPNG());
                }

                Destroy(copy);
            }

            if (isBlack)
            {
                _problems.Add($"ouverture : rien de visible en {OpeningSeconds} s");
            }
            else if (!game.IsReady || !(game.Screens.Current is IntroPresenter))
            {
                _problems.Add("ouverture : la première image visible n'est pas l'intro, voir intro.png");
            }

            // Depuis le lancement du processus : c'est ce que le joueur attend.
            using Process process = Process.GetCurrentProcess();
            Debug.Log($"[fumée] première image visible en {(DateTime.Now - process.StartTime).TotalSeconds:F1} s");
        }

        /// <summary>Sans fenêtre, il n'y a pas d'écran à lire : l'interface et le monde se dessinent dans une image.</summary>
        private VisualElement RedirectInterface()
        {
            _photo = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var screen = FindAnyObjectByType<GameScreen>();
            PanelSettings panel = screen.GetComponent<UIDocument>().panelSettings;
            panel.targetTexture = _photo;
            panel.clearColor = true;
            return screen.Frame;
        }

        /// <param name="images">Classes des éléments dont l'image de fond doit être chargée.</param>
        private IEnumerator Photograph(string photo, float maxShare, VisualElement frame, params string[] images)
        {
            RenderWorld();
            for (int i = 0; i < SettlingFrames; i++)
            {
                yield return null;
            }

            Texture2D copy = Read(_photo);
            File.WriteAllBytes(Path.Combine(_folder, $"{photo}.png"), copy.EncodeToPNG());
            if (PhotoCheck.FindProblem(copy.GetPixels32(), maxShare) is string problem)
            {
                _problems.Add($"{photo} : {problem}");
            }

            // Une image refusée par l'interface ne laisse ni erreur ni magenta : l'élément est seulement vide.
            _problems.AddRange(images.Where(image => !IsShown(frame, image)).Select(image => $"{photo} : {image} sans image"));
            Destroy(copy);
        }

        private static bool IsShown(VisualElement frame, string className)
        {
            VisualElement? element = frame.Q(className: className);
            return element != null
                && element.worldBound.width > 0f
                && element.resolvedStyle.backgroundImage.texture != null;
        }

        private static void RenderWorld()
        {
            var world = FindAnyObjectByType<WorldCamera>();
            RenderPipeline.SubmitRenderRequest(
                world.GetComponent<Camera>(),
                new UniversalRenderPipeline.SingleCameraRequest { destination = world.Image });
        }

        private static Texture2D Read(RenderTexture source)
        {
            RenderTexture previous = RenderTexture.active;
            RenderTexture.active = source;
            var copy = new Texture2D(source.width, source.height, TextureFormat.RGB24, false);
            copy.ReadPixels(new Rect(0, 0, source.width, source.height), 0, 0);
            copy.Apply();
            RenderTexture.active = previous;
            return copy;
        }

        // Une exception arrête la suite sans rien dire : c'est donc ici que le jeu se ferme.
        private void OnLog(string message, string stackTrace, LogType type)
        {
            if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
            {
                _problems.Add($"erreur au journal : {message}");
                Finish();
            }
        }

        private void Finish()
        {
            if (_isFinished)
            {
                return;
            }

            _isFinished = true;
            foreach (string problem in _problems)
            {
                Debug.Log($"[fumée] {problem}");
            }

            Application.Quit(_problems.Count == 0 ? 0 : 1);
        }
    }
}
