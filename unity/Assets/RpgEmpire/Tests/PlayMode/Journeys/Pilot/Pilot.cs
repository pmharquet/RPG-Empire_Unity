using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using RpgEmpire.Domain.Common;

namespace RpgEmpire.Tests.PlayMode.Journeys
{
    /// <summary>
    /// Joueur automatique : attend, appuie, marche, vise. Chaque attente a un délai, compté en images de 1/60 s pour
    /// ne dépendre ni de la vitesse de la machine, ni d'une pause du temps de jeu.
    /// </summary>
    public sealed partial class Pilot
    {
        public const int FramesPerSecond = 60;

        /// <summary>Saut de position, en une image, qui ne peut être qu'une réapparition.</summary>
        private const float TeleportDistance = 3f;

        // Un appui tient plus d'une image, comme un vrai, et laisse le jeu changer d'écran avant le suivant.
        private const int PressFrames = 2;
        private const int ReleaseFrames = 3;
        private const int SettleFrames = 4;
        private const int LogLines = 40;

        private readonly IGameHands _hands;
        private readonly HashSet<PhysicalKey> _held = new HashSet<PhysicalKey>();
        private readonly List<string> _log = new List<string>();
        private float _frameSeconds = 1f / FramesPerSecond;
        private float _longestFrame;
        private MapPosition? _lastPosition;
        private int _lastHealth;
        private int _lastHurt = int.MinValue / 2;

        public Pilot(IGameView view, IGameHands hands)
        {
            View = view ?? throw new ArgumentNullException(nameof(view));
            _hands = hands ?? throw new ArgumentNullException(nameof(hands));
        }

        /// <summary>Levé après chaque image, pour surveiller une règle pendant tout un trajet.</summary>
        public event Action? FrameEnded;

        public IGameView View { get; }

        public PilotControls Controls { get; set; } = PilotControls.Keyboard;

        /// <summary>Images écoulées depuis le début du parcours.</summary>
        public int Frame { get; private set; }

        /// <summary>Durée de la dernière image, en secondes de jeu.</summary>
        public float FrameSeconds
        {
            get => _frameSeconds;
            set
            {
                _frameSeconds = value;
                _longestFrame = Math.Max(_longestFrame, value);
            }
        }

        /// <summary>Nombre de réapparitions constatées.</summary>
        public int Deaths { get; private set; }

        public static void Check(bool condition, string expectation)
        {
            if (!condition)
            {
                throw new JourneyFailure($"Attendu non tenu : {expectation}");
            }
        }

        public static void CheckEqual<T>(T expected, T actual, string subject)
        {
            if (!EqualityComparer<T>.Default.Equals(expected, actual))
            {
                throw new JourneyFailure($"{subject} : attendu « {expected} », obtenu « {actual} »");
            }
        }

        /// <summary>Note une étape au journal joint aux échecs.</summary>
        public void Note(string step)
        {
            _log.Add(string.Format(
                CultureInfo.InvariantCulture, "{0,7:0.0} s  {1}", Frame / (float)FramesPerSecond, step));
        }

        public IEnumerator Wait(float seconds)
        {
            int end = Frame + (int)Math.Ceiling(seconds * FramesPerSecond);
            while (Frame < end)
            {
                yield return null;
            }
        }

        public IEnumerator WaitUntil(string expectation, Func<bool> condition, float timeout = 5f)
        {
            int end = Frame + (int)Math.Ceiling(timeout * FramesPerSecond);
            while (!condition())
            {
                if (Frame >= end)
                {
                    throw new JourneyFailure(string.Format(
                        CultureInfo.InvariantCulture, "Rien après {0:0.#} s : {1}", timeout, expectation));
                }

                yield return null;
            }
        }

        /// <summary>Attend cet écran, puis le temps qu'il prenne le focus : le jeu ignore les touches juste après.</summary>
        public IEnumerator WaitForScreen(ScreenKind screen, float timeout = 5f)
        {
            yield return WaitUntil($"écran {screen}", () => View.Screen == screen, timeout);
            for (int i = 0; i < SettleFrames; i++)
            {
                yield return null;
            }
        }

        /// <summary>Appuie puis relâche.</summary>
        public IEnumerator Tap(PhysicalKey key)
        {
            Hold(key, true);
            for (int i = 0; i < PressFrames; i++)
            {
                yield return null;
            }

            Hold(key, false);
            for (int i = 0; i < ReleaseFrames; i++)
            {
                yield return null;
            }
        }

        /// <summary>Frappe ce texte dès qu'un champ a le clavier.</summary>
        public IEnumerator Type(string text)
        {
            if (text.Length > 0)
            {
                yield return WaitUntil("un champ de texte a le clavier", () => _hands.CanType, 1f);
            }

            foreach (char character in text)
            {
                _hands.Type(character);
                yield return null;
            }
        }

        /// <summary>Maintient ou relâche une touche ; sans effet si elle est déjà dans cet état.</summary>
        public void Hold(PhysicalKey key, bool pressed)
        {
            if (pressed && _held.Add(key))
            {
                _hands.Press(key);
            }
            else if (!pressed && _held.Remove(key))
            {
                _hands.Release(key);
            }
        }

        public void ReleaseAll()
        {
            foreach (PhysicalKey key in _held.ToArray())
            {
                Hold(key, false);
            }
        }

        /// <summary>À appeler quand une autre partie va remplacer la partie en cours : ce saut n'est pas une mort.</summary>
        public void ForgetPosition()
        {
            _lastPosition = null;
        }

        internal void EndFrame()
        {
            Frame++;
            if (!View.HasGame || View.Screen == ScreenKind.MainMenu)
            {
                _lastPosition = null;
            }
            else
            {
                MapPosition position = View.Player.Position;
                if (_lastPosition is MapPosition last && last.DistanceTo(position) > TeleportDistance)
                {
                    Deaths++;
                    Note($"réapparition en {position}, mort en {last}");
                }

                _lastPosition = position;
                if (View.Player.Health < _lastHealth)
                {
                    _lastHurt = Frame;
                }

                _lastHealth = View.Player.Health;
            }

            FrameEnded?.Invoke();
        }

        internal JourneyFailure Describe(Exception exception)
        {
            var text = new StringBuilder();
            text.AppendLine(exception is JourneyFailure ? exception.Message : exception.ToString());

            // En temps réel, une machine trop lente peut faire échouer un parcours sans que le jeu soit en cause.
            text.AppendLine(string.Format(
                CultureInfo.InvariantCulture, "Image la plus longue : {0:0.000} s", _longestFrame));
            text.AppendLine().AppendLine("Dernières étapes :");
            foreach (string line in _log.Skip(Math.Max(0, _log.Count - LogLines)))
            {
                text.AppendLine(line);
            }

            text.AppendLine().AppendLine("État du jeu :");
            text.Append(GameReport.Describe(View));
            return new JourneyFailure(text.ToString(), exception);
        }
    }
}
