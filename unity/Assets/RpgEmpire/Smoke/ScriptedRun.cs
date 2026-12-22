using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using RpgEmpire.Runtime.App;
using RpgEmpire.Runtime.Save;
using RpgEmpire.Runtime.UI.Common;
using RpgEmpire.Runtime.UI.Dialogue;
using RpgEmpire.Runtime.UI.Menus;
using RpgEmpire.Runtime.UI.Options;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace RpgEmpire.Smoke
{
    /// <summary>
    /// Joue dans le jeu construit les étapes d'un fichier, lancé avec <c>-rpgSmokeScript "D:\etapes.txt"</c>, pour les
    /// essais qui demandent une vraie fenêtre ou un vrai redémarrage. Sans cet argument, rien n'est créé.
    /// <para>
    /// Une étape par ligne, un verbe puis sa valeur ; <c>#</c> commence un commentaire. Tout est écrit au fur et à mesure
    /// dans <c>etapes.txt.journal</c> : <c>signal</c> rend la main au script qui a lancé le jeu, <c>ECART</c> arrête tout,
    /// <c>fin</c> suit la dernière étape. Le jeu reste alors ouvert.
    /// </para>
    /// </summary>
    internal sealed class ScriptedRun : MonoBehaviour
    {
        private const string Argument = "-rpgSmokeScript";
        private const float TimeoutSeconds = 30f;
        private const int MaxRows = 12;
        private const int MaxDialogueClicks = 60;

        /// <summary>Au-delà, une image est aussi écrite seule au journal, avec son instant.</summary>
        private const double SlowFrameMilliseconds = 50;

        private readonly Dictionary<string, Func<string, IEnumerator>> _verbs;
        private string _file = null!;
        private GameBootstrap _game = null!;
        private Keyboard? _keyboard;
        private Mouse? _mouse;
        private bool _hasFailed;
        private string? _measure;
        private int _frames;
        private double _worstMilliseconds;
        private double _lastFrame;
        private double _measureStart;

        public ScriptedRun()
        {
            _verbs = new Dictionary<string, Func<string, IEnumerator>>
            {
                ["action"] = Act,
                ["attendre"] = WaitFor,
                ["choisir"] = Choose,
                ["cliquer"] = Click,
                ["echap"] = Escape,
                ["ecouter"] = ReadDialogue,
                ["lire"] = ReadRow,
                ["marcher"] = Walk,
                ["mesurer"] = Measure,
                ["patienter"] = Pause,
                ["regler"] = Adjust,
                ["signaler"] = Signal,
                ["viser"] = Aim
            };
        }

        private string ScreenName =>
            _game.Screens.Current?.GetType().Name.Replace("Presenter", string.Empty) ?? "aucun";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void StartIfRequested()
        {
            string[] arguments = Environment.GetCommandLineArgs();
            if (Application.isEditor || !SmokeArguments.IsRequested(arguments, Argument))
            {
                return;
            }

            if (!(SmokeArguments.FindValue(arguments, Argument) is string file))
            {
                Debug.LogError($"{Argument} demande un fichier d'étapes, et {SaveDirectory.Argument}");
                Application.Quit(1);
                return;
            }

            var run = new GameObject(nameof(ScriptedRun)).AddComponent<ScriptedRun>();
            run._file = file;
            run.StartCoroutine(run.Run());
        }

        private void Awake() => _lastFrame = Time.realtimeSinceStartupAsDouble;

        private void OnEnable() => Application.logMessageReceived += OnLog;

        private void OnDisable() => Application.logMessageReceived -= OnLog;

        // Une image lente se voit au début de la suivante, avant que les étapes n'avancent.
        private void Update()
        {
            double now = Time.realtimeSinceStartupAsDouble;
            double milliseconds = (now - _lastFrame) * 1000;
            _lastFrame = now;
            if (_measure == null)
            {
                return;
            }

            _frames++;
            _worstMilliseconds = Math.Max(_worstMilliseconds, milliseconds);
            if (milliseconds > SlowFrameMilliseconds)
            {
                Write(FormattableString.Invariant($"image lente {_measure} {milliseconds:F0} ms, instant {now:F2} s"));
            }
        }

        private IEnumerator Run()
        {
            AudioListener.volume = 0f;
            _game = FindAnyObjectByType<GameBootstrap>();
            yield return Measure("chargement");
            while (!_game.IsReady)
            {
                yield return null;
            }

            // Le décor créé n'est à l'écran qu'aux images suivantes.
            yield return null;
            yield return null;
            EndMeasure();
            _game.Flow.FinishIntro();
            yield return null;
            foreach (string step in File.ReadAllLines(_file).Select(line => line.Trim()))
            {
                if (step.Length == 0 || step[0] == '#')
                {
                    continue;
                }

                Write(step);
                string[] parts = step.Split(new[] { ' ' }, 2);
                if (!_verbs.TryGetValue(parts[0], out Func<string, IEnumerator> play))
                {
                    Fail($"étape inconnue : {step}");
                    yield break;
                }

                yield return play(parts.Length > 1 ? parts[1].Trim() : string.Empty);
                if (_hasFailed)
                {
                    yield break;
                }
            }

            EndMeasure();
            Write("fin");
        }

        /// <summary>Une action d'interface, par son nom dans <see cref="UiAction"/>.</summary>
        private IEnumerator Act(string name)
        {
            if (Enum.TryParse(name, out UiAction action))
            {
                _game.Handle(action);
            }
            else
            {
                Fail($"action inconnue : {name}");
            }

            yield return null;
        }

        private IEnumerator Escape(string _)
        {
            _game.Flow.HandleEscape();
            yield return null;
        }

        private IEnumerator Choose(string label)
        {
            yield return Select(label);
            if (!_hasFailed)
            {
                _game.Handle(UiAction.Submit);
                yield return null;
            }
        }

        /// <param name="value">Libellé de la ligne, puis nombre de pas : <c>Volume général -3</c>.</param>
        private IEnumerator Adjust(string value)
        {
            int space = value.LastIndexOf(' ');
            if (space < 0 || !int.TryParse(
                    value.Substring(space + 1), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int steps))
            {
                Fail($"nombre de pas manquant : {value}");
                yield break;
            }

            string label = value.Substring(0, space);
            yield return Select(label);
            for (int i = 0; i < Math.Abs(steps) && !_hasFailed; i++)
            {
                _game.Handle(steps < 0 ? UiAction.Left : UiAction.Right);
                yield return null;
            }
        }

        /// <summary>Écrit au journal la valeur affichée par une ligne.</summary>
        private IEnumerator ReadRow(string label)
        {
            yield return Select(label);
            if (!_hasFailed)
            {
                Write($"valeur {label} = {SelectedRow()?.Detail}");
            }
        }

        /// <param name="value">Touche, puis durée en secondes : <c>D 1.5</c>.</param>
        private IEnumerator Walk(string value)
        {
            string[] parts = value.Split(' ');
            if (parts.Length != 2
                || !Enum.TryParse(parts[0], out Key key)
                || !float.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out float seconds)
                || _game.World == null)
            {
                Fail($"marche impossible : {value}");
                yield break;
            }

            // Le clavier de Windows n'atteint pas une fenêtre sans focus : celui-ci est lu par les mêmes liaisons.
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            _keyboard ??= InputSystem.AddDevice<Keyboard>();
            Vector2 start = PlayerPosition();
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState(key));
            yield return new WaitForSeconds(seconds);
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState());
            yield return null;
            yield return null;
            Write(FormattableString.Invariant($"distance {Vector2.Distance(start, PlayerPosition()):F2}"));
        }

        /// <summary>Relève la pire image à partir de maintenant, jusqu'à la mesure suivante ou la fin.</summary>
        private IEnumerator Measure(string name)
        {
            EndMeasure();
            _measure = name;
            _frames = 0;
            _worstMilliseconds = 0;
            _measureStart = Time.realtimeSinceStartupAsDouble;
            yield break;
        }

        private void EndMeasure()
        {
            if (_measure != null)
            {
                double milliseconds = (Time.realtimeSinceStartupAsDouble - _measureStart) * 1000;
                Write(FormattableString.Invariant(
                    $"mesure {_measure} : pire image {_worstMilliseconds:F0} ms sur {_frames}, durée {milliseconds:F0} ms"));
                _measure = null;
            }
        }

        private IEnumerator Pause(string value)
        {
            if (float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float seconds))
            {
                yield return new WaitForSecondsRealtime(seconds);
            }
            else
            {
                Fail($"durée illisible : {value}");
            }
        }

        /// <summary>Clique sur un texte affiché, avec une souris lue par les mêmes liaisons que celle du joueur.</summary>
        private IEnumerator Click(string words)
        {
            if (!(ScreenText.Locate(words) is Vector2 place))
            {
                Fail($"texte absent de l'écran {ScreenName} : {words}");
                yield break;
            }

            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            _mouse ??= InputSystem.AddDevice<Mouse>();
            var aim = new MouseState { position = new Vector2(place.x, Screen.height - place.y) };
            MouseState press = aim.WithButton(MouseButton.Left);
            foreach (MouseState state in new[] { aim, press, aim })
            {
                InputSystem.QueueStateEvent(_mouse, state);
                yield return null;
                yield return null;
            }
        }

        /// <summary>Écrit au journal où se trouve un texte, pour un clic envoyé à la fenêtre par le script.</summary>
        private IEnumerator Aim(string words)
        {
            if (ScreenText.Locate(words) is Vector2 place)
            {
                Write(FormattableString.Invariant($"cible {place.x:F0} {place.y:F0}"));
            }
            else
            {
                Fail($"texte absent de l'écran {ScreenName} : {words}");
            }

            yield break;
        }

        /// <summary>Avance le dialogue au clic, sur le nom de celui qui parle, jusqu'à la réponse attendue du joueur.</summary>
        private IEnumerator ReadDialogue(string speaker)
        {
            for (int i = 0; i < MaxDialogueClicks && ReadState("reponse") == "non" && !_hasFailed; i++)
            {
                yield return Click(speaker);
            }

            if (ReadState("reponse") != "oui")
            {
                Fail($"aucune réponse demandée, écran {ScreenName}");
            }
        }

        private IEnumerator Signal(string name)
        {
            Write($"signal {name}");
            yield return null;
        }

        /// <param name="value">Ce qui est attendu, puis sa valeur : <c>ecran LeaveConfirmation</c>.</param>
        private IEnumerator WaitFor(string value)
        {
            string[] parts = value.Split(new[] { ' ' }, 2);
            string expected = parts.Length > 1 ? parts[1] : string.Empty;
            float limit = Time.realtimeSinceStartup + TimeoutSeconds;
            while (ReadState(parts[0]) != expected)
            {
                if (Time.realtimeSinceStartup >= limit)
                {
                    Fail($"{parts[0]} : « {expected} » attendu, « {ReadState(parts[0])} » obtenu");
                    yield break;
                }

                yield return null;
            }
        }

        private IEnumerator Select(string label)
        {
            // La liste peut boucler ou s'arrêter au bout : on la parcourt dans les deux sens.
            for (int i = 0; i < 2 * MaxRows && SelectedRow()?.Label != label; i++)
            {
                _game.Handle(i < MaxRows ? UiAction.Down : UiAction.Up);
                yield return null;
            }

            if (SelectedRow()?.Label != label)
            {
                Fail($"« {label} » absent de l'écran {ScreenName}");
            }
        }

        private string? ReadState(string what)
        {
            switch (what)
            {
                case "ecran": return ScreenName;
                case "phase": return _game.Flow.Phase.ToString();
                case "question": return (_game.Screens.Current as LeaveConfirmationPresenter)?.Question;
                case "message": return ReadMessage();
                case "blesse": return _game.Session?.Health is { } health && health.Current < health.Max ? "oui" : "non";
                case "nom": return (_game.Screens.Current as MainMenuPresenter)?.PlayerName;
                case "quete": return _game.Session?.Quests.GetStatus(1).State.ToString();
                case "reponse": return ReadAnswerState();
                case "saisie": return _game.Screens.Current is MainMenuPresenter { IsEnteringName: true } ? "oui" : "non";
                case "vsync": return QualitySettings.vSyncCount.ToString(CultureInfo.InvariantCulture);
                default: return $"état inconnu : {what}";
            }
        }

        private string? ReadAnswerState() =>
            _game.Screens.Current is DialoguePresenter dialogue ? dialogue.CanAnswer ? "oui" : "non" : null;

        private string? ReadMessage()
        {
            switch (_game.Screens.Current)
            {
                case MainMenuPresenter menu: return menu.Message;
                case PausePresenter pause: return pause.Message;
                case OptionsPresenter options: return options.Message;
                case LeaveConfirmationPresenter leave: return leave.Message;
                case LoadFailurePresenter failure: return failure.Explanation;
                default: return null;
            }
        }

        private ListRowData? SelectedRow()
        {
            switch (_game.Screens.Current)
            {
                case MainMenuPresenter menu: return RowAt(menu.Rows, menu.SelectedIndex);
                case PausePresenter pause: return RowAt(pause.Rows, pause.SelectedIndex);
                case OptionsPresenter options: return RowAt(options.Rows, options.SelectedIndex);
                case LeaveConfirmationPresenter leave: return RowAt(leave.Rows, leave.SelectedIndex);
                case LoadFailurePresenter failure: return RowAt(failure.Rows, failure.SelectedIndex);
                default: return null;
            }
        }

        private static ListRowData? RowAt(IReadOnlyList<ListRowData> rows, int index) =>
            index >= 0 && index < rows.Count ? (ListRowData?)rows[index] : null;

        private Vector2 PlayerPosition()
        {
            var position = _game.World!.Player.Simulation.Position;
            return new Vector2(position.X, position.Y);
        }

        private void OnLog(string message, string stackTrace, LogType type)
        {
            if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
            {
                Fail($"erreur au journal : {message}");
            }
        }

        private void Fail(string problem)
        {
            _hasFailed = true;
            Write($"ECART {problem}");
        }

        private void Write(string line) => File.AppendAllText($"{_file}.journal", line + "\n");
    }
}
