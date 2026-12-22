using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using RpgEmpire.Runtime.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace RpgEmpire.Editor.Capture
{
    /// <summary>
    /// Photographie l'écran du jeu en marche, interface comprise. Chaque écran est pris deux fois, les autres entre les
    /// deux : une image qui change d'une prise à l'autre est une erreur. Entrer en mode Play recharge les scripts :
    /// l'état passe par <see cref="SessionState"/>.
    /// </summary>
    public static class GameScreenCapture
    {

        private const string ReportKey = "RpgEmpire.Capture.Report";
        private const string ScreensKey = "RpgEmpire.Capture.Screens";

        /// <summary>L'interface se met en page puis se dessine : deux images, et une de marge.</summary>
        private const int SettlingFrames = 3;

        private const double TimeoutSeconds = 60;

        private static readonly Queue<CaptureScreen> Waiting = new Queue<CaptureScreen>();
        private static readonly Dictionary<string, byte[]> FirstShots = new Dictionary<string, byte[]>();
        private static CaptureReport _report = null!;
        private static RenderTexture? _image;
        private static double _startedAt;
        private static int _lastFrame;
        private static int _settled;

        /// <summary>
        /// Amène le jeu à l'écran demandé et le fige : partie lancée, joueur à sa place, heure fixée, interface ouverte.
        /// Appelé en mode Play à chaque image jusqu'à renvoyer vrai. Renseigné par <see cref="GameScreenArranger"/>.
        /// </summary>
        public static Func<CaptureScreen, bool>? Arrange { get; set; }

        /// <summary>Passe en mode Play. La suite se fait dans <see cref="Advance"/>, qui ferme l'éditeur à la fin.</summary>
        internal static void Begin(CaptureCatalog catalog, IEnumerable<CaptureScreen> screens, CaptureReport report)
        {
            // Rouverte sans rien enregistrer : ce que les vues y ont ajouté ne doit pas entrer dans le jeu.
            EditorSceneManager.OpenScene(catalog.Scene, OpenSceneMode.Single);
            SessionState.SetString(ReportKey, report.ToJson());
            SessionState.SetString(ScreensKey, string.Join(",", screens.Select(screen => screen.Id)));
            EditorApplication.EnterPlaymode();
        }

        [InitializeOnLoadMethod]
        private static void Listen() => EditorApplication.playModeStateChanged += Resume;

        private static void Resume(PlayModeStateChange change)
        {
            string ids = SessionState.GetString(ScreensKey, "");
            if (change != PlayModeStateChange.EnteredPlayMode || ids.Length == 0)
            {
                return;
            }

            SessionState.EraseString(ScreensKey);

            // Sinon la première prise montrerait des shaders pas encore compilés, et la seconde différerait.
            ShaderUtil.allowAsyncCompilation = false;
            _report = CaptureReport.FromJson(SessionState.GetString(ReportKey, ""));
            for (int shot = 0; shot < 2; shot++)
            {
                // Relu à chaque fois : le même objet passerait pour un écran déjà en place.
                foreach (CaptureScreen screen in CaptureCommands.Select(CaptureCommands.LoadCatalog(), ids).Screens)
                {
                    Waiting.Enqueue(screen);
                }
            }

            Restart();
            EditorApplication.update += Advance;
        }

        /// <summary>Une étape par image de jeu : l'éditeur appelle parfois plusieurs fois entre deux images.</summary>
        private static void Advance()
        {
            if (Time.frameCount == _lastFrame)
            {
                return;
            }

            _lastFrame = Time.frameCount;
            if (Waiting.Count == 0)
            {
                EditorApplication.update -= Advance;
                _report.Finish();
                return;
            }

            CaptureScreen screen = Waiting.Peek();
            try
            {
                if (!IsReady(screen))
                {
                    return;
                }

                Save(screen);
                Debug.Log($"[capture] {screen.Id} : OK");
            }
            catch (Exception exception)
            {
                _report.Fail(screen.Id, exception);
            }

            _report.Seconds.TryGetValue(screen.Id, out double before);
            _report.Seconds[screen.Id] = Math.Round(before + EditorApplication.timeSinceStartup - _startedAt, 2);
            Waiting.Dequeue();
            Restart();
        }

        private static bool IsReady(CaptureScreen screen)
        {
            if (Arrange == null)
            {
                throw new InvalidOperationException("Jeu non relié : renseigner GameScreenCapture.Arrange.");
            }

            if (EditorApplication.timeSinceStartup - _startedAt > TimeoutSeconds)
            {
                throw new TimeoutException($"Écran pas prêt après {TimeoutSeconds} s.");
            }

            if (_settled == 0 && !Arrange(screen))
            {
                return false;
            }

            if (_settled == 0)
            {
                RenderWorld();
                RedirectPanels(screen);
            }

            return ++_settled > SettlingFrames;
        }

        /// <summary>En mode batch, les caméras ne se dessinent pas toutes seules, au contraire des panneaux.</summary>
        private static void RenderWorld()
        {
            var world = Object.FindAnyObjectByType<WorldCamera>();
            RenderPipeline.SubmitRenderRequest(
                world.GetComponent<Camera>(),
                new UniversalRenderPipeline.SingleCameraRequest { destination = world.Image });
        }

        /// <summary>
        /// En mode batch, il n'y a pas d'écran à lire : les panneaux d'interface, qui portent aussi l'image du monde, se
        /// dessinent dans une même image, du fond vers l'avant. Rien n'est enregistré, l'éditeur se ferme ensuite.
        /// </summary>
        private static void RedirectPanels(CaptureScreen screen)
        {
            PanelSettings[] panels = Object.FindObjectsByType<UIDocument>(FindObjectsSortMode.None)
                .Select(document => document.panelSettings)
                .Where(panel => panel != null)
                .Distinct()
                .OrderBy(panel => panel.sortingOrder)
                .ToArray();
            if (panels.Length == 0)
            {
                throw new InvalidOperationException("Aucun panneau d'interface dans la scène.");
            }

            if (_image == null || _image.width != screen.Width || _image.height != screen.Height)
            {
                // L'ancienne reste la cible des panneaux jusqu'à la boucle suivante.
                _image = new RenderTexture(
                    screen.Width, screen.Height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            }

            for (int i = 0; i < panels.Length; i++)
            {
                panels[i].targetTexture = _image;
                panels[i].clearColor = i == 0;
            }
        }

        /// <summary>Garde la première prise et lui compare la seconde, qui n'est écrite que si elle diffère.</summary>
        private static void Save(CaptureScreen screen)
        {
            byte[] shot = Shoot(screen);
            if (FirstShots.TryAdd(screen.Id, shot))
            {
                string file = $"{screen.Id}.png";
                File.WriteAllBytes(Path.Combine(_report.Folder, file), shot);
                _report.Files.Add(file);
            }
            else if (!shot.SequenceEqual(FirstShots[screen.Id]))
            {
                string file = $"{screen.Id}_again.png";
                File.WriteAllBytes(Path.Combine(_report.Folder, file), shot);
                throw new InvalidOperationException($"Deux prises de suite diffèrent, voir {file}.");
            }
        }

        private static byte[] Shoot(CaptureScreen screen)
        {
            RenderTexture previous = RenderTexture.active;
            var copy = new Texture2D(screen.Width, screen.Height, TextureFormat.RGB24, false);
            try
            {
                RenderTexture.active = _image;
                copy.ReadPixels(new Rect(0, 0, screen.Width, screen.Height), 0, 0);
                copy.Apply();
                return copy.EncodeToPNG();
            }
            finally
            {
                RenderTexture.active = previous;
                Object.DestroyImmediate(copy);
            }
        }

        private static void Restart()
        {
            _startedAt = EditorApplication.timeSinceStartup;
            _settled = 0;
        }
    }
}
