using System;
using System.Collections;
using System.IO;
using RpgEmpire.Runtime.App;
using RpgEmpire.Runtime.Save;
using RpgEmpire.Runtime.UI.Common;
using RpgEmpire.Runtime.UI.Menus;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.Video;

namespace RpgEmpire.Smoke
{
    /// <summary>
    /// Vérifie dans le jeu construit que perdre le focus le suspend et que le retour ne provoque rien (CHOIX-60), lancé
    /// avec <c>-rpgSmokeFocus "D:\focus.txt"</c>. Sans cet argument, rien n'est créé. L'éditeur et un build de
    /// développement ne peuvent pas le montrer : ils tournent toujours en arrière-plan.
    /// <para>
    /// Le fichier est un journal que suit le script qui a lancé le jeu. À <c>signal focus</c>, il donne le focus à la
    /// fenêtre ; à chaque <c>signal absence</c>, il le retire au moins 8 s, puis le rend. Chaque attendu donne une ligne
    /// <c>OK</c> ou <c>ECART</c>. <c>fin</c> suit le dernier ; sans elle, l'essai n'est pas allé au bout. Le jeu reste
    /// alors ouvert.
    /// </para>
    /// </summary>
    internal sealed class FocusRun : MonoBehaviour
    {
        private const string Argument = "-rpgSmokeFocus";
        private const string IntroClip = "introScreen";
        private const float TimeoutSeconds = 60f;
        private const float MinAbsenceSeconds = 5f;

        // Windows prévient le jeu, qui peut finir l'image en cours avant de s'arrêter.
        private const int MaxFramesAway = 2;

        // Six pas de simulation : plus long, les monstres avancent sous les yeux du joueur sans qu'il puisse réagir.
        private const float MaxStepSeconds = 0.1f;
        private const float MaxSoundJump = 0.25f;
        private const float MaxDrift = 0.15f;

        private const float IntroSoundDelay = 0.1f;
        private const float PaceSeconds = 0.7f;
        private const int ClickFrames = 3;

        private string _journal = string.Empty;
        private GameBootstrap _game = null!;
        private Keyboard _keyboard = null!;
        private Mouse _mouse = null!;
        private Snapshot _before;
        private Snapshot _after;
        private DateTime _awayAt;
        private DateTime _backAt;
        private Key _held = Key.None;
        private int _lastMove;
        private int _framesAway;
        private double _largestStep;
        private bool _isAway;
        private bool _isBack;
        private bool _hasStopped;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void StartIfRequested()
        {
            string[] arguments = Environment.GetCommandLineArgs();
            if (Application.isEditor || !SmokeArguments.IsRequested(arguments, Argument))
            {
                return;
            }

            if (!(SmokeArguments.FindValue(arguments, Argument) is string journal))
            {
                Debug.LogError($"{Argument} demande un fichier, et {SaveDirectory.Argument}");
                Application.Quit(1);
                return;
            }

            var run = new GameObject(nameof(FocusRun)).AddComponent<FocusRun>();
            run._journal = journal;
            run.StartCoroutine(run.Run());
        }

        private void OnEnable()
        {
            Application.logMessageReceived += OnLog;
            Application.focusChanged += OnFocusChanged;
        }

        private void OnDisable()
        {
            Application.logMessageReceived -= OnLog;
            Application.focusChanged -= OnFocusChanged;
        }

        private IEnumerator Run()
        {
            AudioListener.volume = 0f;
            File.WriteAllText(_journal, string.Empty);
            Check(!Application.runInBackground, "le jeu ne tourne pas en arrière-plan");
            _keyboard = InputSystem.AddDevice<Keyboard>();
            _mouse = InputSystem.AddDevice<Mouse>();
            _game = FindAnyObjectByType<GameBootstrap>();

            // Demandé avant la fin du chargement : l'intro ne dure que cinq secondes.
            Write("signal focus");
            while (!_game.IsReady)
            {
                yield return null;
            }

            yield return WaitUntil("fenêtre au premier plan", () => Application.isFocused);
            if (!_hasStopped)
            {
                yield return LeaveDuringIntro();
            }

            if (!_hasStopped)
            {
                yield return LeaveWhileWalking();
            }

            if (!_hasStopped)
            {
                Write("fin");
            }
        }

        private IEnumerator LeaveDuringIntro()
        {
            yield return WaitUntil("son de l'intro", () => FindIntro() is AudioSource intro && PositionOf(intro) > 0.5f);
            if (_hasStopped)
            {
                yield break;
            }

            yield return Leave("intro", () => { });
            if (_hasStopped)
            {
                yield break;
            }

            float jump = _after.Sound - _before.Sound;
            Check(_before.Sound >= 0f, "l'intro jouait encore au départ");
            Check(
                _after.Sound >= 0f && jump > -0.05f && jump < MaxSoundJump,
                FormattableString.Invariant($"son de l'intro repris où il était, à {jump:F3} s près"));

            float resumedAt = Time.unscaledTime;
            float resumedSound = _after.Sound;
            yield return new WaitForSecondsRealtime(1f);
            Snapshot later = Take();
            Check(_game.Screens.Current is IntroPresenter, "le clic de retour ne passe pas l'intro");
            float elapsed = Time.unscaledTime - resumedAt;
            Check(
                Mathf.Abs(later.Sound - resumedSound - elapsed) < 0.15f,
                FormattableString.Invariant($"le son avance de {later.Sound - resumedSound:F2} s en {elapsed:F2} s"));
            Check(
                Mathf.Abs(later.Video - later.Sound - IntroSoundDelay) < MaxSoundJump,
                FormattableString.Invariant($"vidéo à {later.Video:F2} s, son à {later.Sound:F2} s"));

            // Sans cette contre-épreuve, un clic que rien ne reçoit passerait pour un clic ignoré.
            yield return Click();
            yield return new WaitForSecondsRealtime(0.5f);
            Check(!(_game.Screens.Current is IntroPresenter), "un clic ordinaire passe l'intro");
        }

        private IEnumerator LeaveWhileWalking()
        {
            yield return WaitUntil("menu principal", () => _game.Screens.Current is MainMenuPresenter);
            if (_hasStopped)
            {
                yield break;
            }

            // « Nouvelle Partie », puis le nom proposé.
            _game.Handle(UiAction.Submit);
            yield return null;
            _game.Handle(UiAction.Submit);
            yield return WaitUntil("partie commencée", () => _game.World != null);
            yield return new WaitForSecondsRealtime(1f);
            if (_hasStopped)
            {
                yield break;
            }

            yield return Leave("marche", Pace);
            if (_hasStopped)
            {
                yield break;
            }

            // La touche n'est jamais relâchée ici : comme une vraie, lâchée hors du jeu, elle ne le dit à personne.
            Check(_before.Frame - _lastMove <= 10, "le joueur marchait au départ");
            Check(
                _largestStep <= MaxStepSeconds,
                FormattableString.Invariant($"le monde avance de {_largestStep:F3} s au plus en une image au retour"));

            bool hasAttacked = false;
            float end = Time.unscaledTime + 1f;
            while (Time.unscaledTime < end)
            {
                hasAttacked |= IsAttacking();
                yield return null;
            }

            float drift = Vector2.Distance(_before.Position, Take().Position);
            Check(drift <= MaxDrift, FormattableString.Invariant($"touche {_held} oubliée : {drift:F2} tuile parcourue"));
            Check(!hasAttacked, "le clic de retour n'attaque pas");

            // Contre-épreuve : les mêmes touche et clic agissent de nouveau.
            Hold(Key.None);
            yield return null;
            Vector2 start = Take().Position;
            Hold(Key.A);
            yield return new WaitForSecondsRealtime(0.3f);
            Hold(Key.D);
            yield return new WaitForSecondsRealtime(0.1f);
            Check(Vector2.Distance(start, Take().Position) > 0.1f, "le joueur marche de nouveau");
            Hold(Key.None);
            yield return Click();
            yield return new WaitForSecondsRealtime(0.1f);
            Check(IsAttacking(), "un clic ordinaire attaque");
        }

        /// <summary>Demande une absence, l'attend, clique au retour et mesure ce qui a changé entre-temps.</summary>
        /// <param name="when">Nom de l'absence au journal.</param>
        /// <param name="eachFrame">Ce que fait le joueur en attendant.</param>
        private IEnumerator Leave(string when, Action eachFrame)
        {
            _isAway = false;
            _isBack = false;
            _framesAway = 0;
            _before = Take();
            Write($"signal absence {when}");

            // Le délai se compte en images jouées : le temps suspendu n'en est pas.
            float waited = 0f;
            while (!_isBack)
            {
                if (_isAway)
                {
                    _framesAway++;
                }
                else
                {
                    eachFrame();
                }

                Snapshot now = Take();
                if (now.Position != _before.Position)
                {
                    _lastMove = now.Frame;
                }

                _before = now;
                waited += Mathf.Min(Time.unscaledDeltaTime, 1f);
                if (waited > TimeoutSeconds)
                {
                    Stop(_isAway ? "focus jamais rendu, ou jeu jamais suspendu" : "focus jamais retiré");
                    yield break;
                }

                yield return null;
            }

            _after = Take();
            float firstStep = Time.deltaTime;
            bool isClickSeen = false;
            _largestStep = _after.PlayTime - _before.PlayTime;
            double playTime = _after.PlayTime;
            for (int i = 0; i < ClickFrames; i++)
            {
                isClickSeen |= _mouse.leftButton.isPressed;
                yield return null;
                double next = Take().PlayTime;
                _largestStep = Math.Max(_largestStep, next - playTime);
                playTime = next;
            }

            SetButton(false);
            double absence = (_backAt - _awayAt).TotalSeconds;
            Write(FormattableString.Invariant(
                $"mesure {when} : absence {absence:F2} s, images pendant {_framesAway}, première image {firstStep:F3} s"));
            Check(absence >= MinAbsenceSeconds, $"absence d'au moins {MinAbsenceSeconds} s");
            Check(_framesAway <= MaxFramesAway, "jeu suspendu pendant l'absence");
            Check(isClickSeen, "le clic de retour est arrivé jusqu'au jeu");
        }

        private void OnFocusChanged(bool hasFocus)
        {
            if (!hasFocus)
            {
                _isAway = true;
                _awayAt = DateTime.UtcNow;
            }
            else if (_isAway && !_isBack)
            {
                // Le clic qui ramène la fenêtre arrive en même temps que le focus.
                _isBack = true;
                _backAt = DateTime.UtcNow;
                SetButton(true);
            }
        }

        private IEnumerator Click()
        {
            SetButton(true);
            for (int i = 0; i < ClickFrames; i++)
            {
                yield return null;
            }

            SetButton(false);
            yield return null;
        }

        /// <summary>Au milieu de la fenêtre, où le clic attaque en jeu et passe l'intro.</summary>
        private void SetButton(bool isPressed)
        {
            var state = new MouseState { position = new Vector2(Screen.width / 2f, Screen.height / 2f) };
            InputSystem.QueueStateEvent(_mouse, state.WithButton(MouseButton.Left, isPressed));
        }

        /// <summary>Va et vient : le joueur marche encore, sans rencontrer d'obstacle, quand l'absence arrive.</summary>
        private void Pace() => Hold((int)(Time.unscaledTime / PaceSeconds) % 2 == 0 ? Key.A : Key.D);

        private void Hold(Key key)
        {
            if (key != _held)
            {
                _held = key;
                InputSystem.QueueStateEvent(_keyboard, key == Key.None ? new KeyboardState() : new KeyboardState(key));
            }
        }

        private bool IsAttacking() => _game.World?.Player.Simulation.CurrentAttack != null;

        private Snapshot Take()
        {
            var video = FindAnyObjectByType<VideoPlayer>();
            AudioSource? intro = FindIntro();
            var snapshot = new Snapshot
            {
                Frame = Time.frameCount,
                Sound = intro != null ? PositionOf(intro) : -1f,
                Video = video != null ? (float)video.time : -1f
            };
            if (_game.World != null && _game.Session != null)
            {
                var position = _game.World.Player.Simulation.Position;
                snapshot.Position = new Vector2(position.X, position.Y);
                snapshot.PlayTime = _game.Session.PlayTimeSeconds;
            }

            return snapshot;
        }

        /// <returns>La source qui joue le son de l'intro, ou null.</returns>
        private static AudioSource? FindIntro()
        {
            foreach (AudioSource source in FindObjectsByType<AudioSource>(FindObjectsSortMode.None))
            {
                if (source.isPlaying && source.clip != null && source.clip.name == IntroClip)
                {
                    return source;
                }
            }

            return null;
        }

        private static float PositionOf(AudioSource source) => source.timeSamples / (float)source.clip.frequency;

        private IEnumerator WaitUntil(string expectation, Func<bool> condition)
        {
            float limit = Time.realtimeSinceStartup + TimeoutSeconds;
            while (!condition() && !_hasStopped)
            {
                if (Time.realtimeSinceStartup >= limit)
                {
                    Stop($"rien après {TimeoutSeconds} s : {expectation}");
                }

                yield return null;
            }
        }

        private void OnLog(string message, string stackTrace, LogType type)
        {
            if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
            {
                Stop($"erreur au journal : {message}");
            }
        }

        private void Stop(string problem)
        {
            _hasStopped = true;
            Check(false, problem);
        }

        private void Check(bool isMet, string expectation) => Write($"{(isMet ? "OK" : "ECART")} {expectation}");

        private void Write(string line) => File.AppendAllText(_journal, line + "\n");

        private struct Snapshot
        {
            public int Frame;
            public Vector2 Position;
            public double PlayTime;

            /// <summary>Point de lecture du son de l'intro, en secondes ; négatif s'il ne joue pas.</summary>
            public float Sound;

            public float Video;
        }
    }
}
