using System;
using RpgEmpire.Domain.Session;
using RpgEmpire.Runtime.Animation;
using RpgEmpire.Runtime.App;
using RpgEmpire.Runtime.Flow;
using RpgEmpire.Runtime.Lighting;
using RpgEmpire.Runtime.Save;
using RpgEmpire.Runtime.UI.Common;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace RpgEmpire.Editor.Capture
{
    /// <summary>
    /// Amène le jeu lancé en mode Play à un écran à photographier, puis le fige toujours au même instant : deux prises
    /// du même écran donnent la même image.
    /// </summary>
    public static class GameScreenArranger
    {
        /// <summary>Temps du jeu par image, quel que soit celui du calcul.</summary>
        public const float StepSeconds = 1f / 20f;

        /// <summary>Durée après laquelle toutes les tuiles animées de la carte sont revenues à leur première image.</summary>
        public const double TileCycleSeconds = 4.8;

        /// <summary>
        /// Instant du cycle où le jeu se fige : au milieu de la première image des tuiles les plus rapides, qui dure
        /// 0,1 s, loin d'un changement qu'un arrondi ferait basculer.
        /// </summary>
        public const double FrozenAtSeconds = 0.05;

        private const double InstantTolerance = 0.005;

        // Bannière de la zone (3 s), notifications (3,5 s) et fondus sont alors finis.
        private const int SettleFrames = 80;

        private static CaptureScreen? _placed;
        private static GameSession? _session;
        private static PointLightPool? _lamps;
        private static int _framesLeft;
        private static bool _isFrozen;

        /// <summary>À appeler à chaque image, jusqu'à ce qu'elle renvoie vrai.</summary>
        /// <exception cref="InvalidOperationException">Le jeu écrirait dans les sauvegardes du joueur.</exception>
        public static bool Arrange(CaptureScreen screen)
        {
            GameBootstrap game = Object.FindAnyObjectByType<GameBootstrap>();
            if (game == null || !game.IsReady)
            {
                return false;
            }

            if (game.World == null || game.Session == null)
            {
                AdvanceToGame(game);
                return false;
            }

            if (_placed != screen || _session != game.Session)
            {
                Place(game.World, game.Session, screen);

                // Fermer la pause ne suffit pas : le monde resterait arrêté.
                game.Flow.Resume();
                game.Screens.CloseAll();
                _placed = screen;
                _session = game.Session;
                return false;
            }

            if (!_isFrozen)
            {
                Settle(game.World, game.Session, screen);
                return false;
            }

            return IsOpen(game, screen.Open);
        }

        /// <summary>Durée de la prochaine image pour atteindre l'instant où le jeu se fige ; 0 s'il est atteint.</summary>
        /// <param name="time">Temps du jeu, celui que lisent les tuiles animées.</param>
        public static float NextStep(double time)
        {
            double left = FrozenAtSeconds - (time % TileCycleSeconds);
            if (Math.Abs(left) < InstantTolerance)
            {
                return 0f;
            }

            return (float)Math.Min(left < 0 ? left + TileCycleSeconds : left, StepSeconds);
        }

        [InitializeOnLoadMethod]
        private static void Register() => GameScreenCapture.Arrange = Arrange;

        /// <summary>Intro, puis « Nouvelle partie », puis le nom proposé : un écran par image.</summary>
        private static void AdvanceToGame(GameBootstrap game)
        {
            string player = Application.persistentDataPath;
            if (SaveDirectory.Resolve(Environment.GetCommandLineArgs(), player) == player)
            {
                throw new InvalidOperationException(
                    $"Lancer Unity avec {SaveDirectory.Argument} : commencer une partie écrirait dans celles du joueur.");
            }

            if (game.Flow.Phase == GamePhase.Intro)
            {
                game.Flow.FinishIntro();
            }
            else
            {
                game.Screens.Handle(UiAction.Submit);
            }
        }

        private static void Place(GameWorld world, GameSession session, CaptureScreen screen)
        {
            Time.timeScale = 1f;
            Time.captureDeltaTime = StepSeconds;
            if (_lamps != null)
            {
                _lamps.enabled = true;
            }

            world.Player.Simulation.Place(new(screen.X, screen.Row));
            session.Clock.Restore(DayTimeOf(screen));
            _framesLeft = SettleFrames;
            _isFrozen = false;
        }

        private static float DayTimeOf(CaptureScreen screen) =>
            CaptureCatalog.TryGetHour(screen.Lighting, out float hour)
                ? hour / 24f
                : throw new InvalidOperationException($"{screen.Id} : « {screen.Lighting} » n'est pas une heure.");

        private static void Settle(GameWorld world, GameSession session, CaptureScreen screen)
        {
            // Ramenés à leur départ à chaque image, les monstres n'errent pas au hasard et n'attaquent pas le joueur.
            world.Monsters.Simulation.ResetAll();
            if (_framesLeft > 0)
            {
                _framesLeft--;
                return;
            }

            float step = NextStep(Time.timeAsDouble);
            if (step > 0f)
            {
                Time.captureDeltaTime = step;
                return;
            }

            Freeze(session, screen);
        }

        /// <summary>
        /// Arrête le temps du jeu, à l'heure exacte : personnages à la première image de leur animation, lampes sans
        /// scintillement. L'interface, elle, répond encore.
        /// </summary>
        private static void Freeze(GameSession session, CaptureScreen screen)
        {
            Time.timeScale = 0f;
            session.Clock.Restore(DayTimeOf(screen));
            foreach (CharacterSpriteRenderer sprite in
                Object.FindObjectsByType<CharacterSpriteRenderer>(FindObjectsSortMode.None))
            {
                if (sprite.Asset != null)
                {
                    SpriteAnimator animator = sprite.Animator;
                    sprite.Play(animator.Clip.Id, animator.Direction, restart: true);
                }
            }

            // Active, la réserve referait scintiller les lampes à l'image suivante.
            _lamps = Object.FindAnyObjectByType<PointLightPool>();
            _lamps.enabled = false;
            _lamps.Snap();
            _isFrozen = true;
        }

        private static bool IsOpen(GameBootstrap game, string screen)
        {
            if (string.IsNullOrEmpty(screen) || game.Screens.Current != null)
            {
                return true;
            }

            _ = screen switch
            {
                "inventory" => game.Handle(UiAction.Inventory),
                "pause" => game.Flow.HandleEscape(),
                _ => throw new InvalidOperationException($"Écran inconnu : {screen}."),
            };
            return false;
        }
    }
}
