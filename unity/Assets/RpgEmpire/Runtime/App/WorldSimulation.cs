using System;
using RpgEmpire.Domain.Combat;
using RpgEmpire.Domain.Common;
using RpgEmpire.Domain.Session;
using RpgEmpire.Domain.World;
using RpgEmpire.Runtime.Monsters;
using RpgEmpire.Runtime.Player;

namespace RpgEmpire.Runtime.App
{
    /// <summary>
    /// Fait avancer joueur, monstres et partie par pas fixes, sans rien afficher ni dépendre du moteur. Chaque pas
    /// les enchaîne : jouer d'abord tous les pas du joueur l'opposerait à des monstres figés, et l'issue d'un combat
    /// changerait avec le nombre d'images par seconde.
    /// </summary>
    public sealed class WorldSimulation
    {
        private readonly FixedStepClock _clock = new FixedStepClock();
        private readonly InputLatch _input = new InputLatch();
        private readonly GameSession _session;
        private readonly PlayerSimulation _player;
        private readonly MonsterSimulation _monsters;
        private readonly IPlayerCommands _commands;
        private readonly TileVector _viewSize;

        /// <param name="viewSize">Taille de l'image, en tuiles : les monstres dorment loin d'elle.</param>
        public WorldSimulation(
            GameSession session,
            PlayerSimulation player,
            MonsterSimulation monsters,
            IPlayerCommands commands,
            TileVector viewSize)
        {
            _session = session ?? throw new ArgumentNullException(nameof(session));
            _player = player ?? throw new ArgumentNullException(nameof(player));
            _monsters = monsters ?? throw new ArgumentNullException(nameof(monsters));
            _commands = commands ?? throw new ArgumentNullException(nameof(commands));
            _viewSize = viewSize;
        }

        /// <summary>Avancée entre l'avant-dernier pas (0) et le dernier (1), pour lisser l'affichage.</summary>
        public float Alpha => _clock.Alpha;

        /// <summary>Une image, après la lecture des entrées. À ne pas appeler quand le monde est arrêté.</summary>
        public void Tick(float deltaSeconds)
        {
            _input.Push(_commands.Read());
            int steps = _clock.Advance(deltaSeconds);
            for (int i = 0; i < steps; i++)
            {
                Step();
            }

            _session.Tick(deltaSeconds);
        }

        /// <summary>
        /// Oublie un appui qui attendait le pas suivant. À appeler quand le monde est arrêté : sinon le joueur
        /// frapperait tout seul à la reprise.
        /// </summary>
        public void DropInput() => _input.Push(new PlayerInput(interfaceOpen: true));

        private void Step()
        {
            _player.Step(FixedStepClock.StepSeconds, _input.Take());

            // Le blocage se juge depuis la position de la partie, que les monstres visent aussi.
            _session.MoveTo(_player.Position);
            _monsters.Step(ViewCenter(), _viewSize);
            if (_session.Health.IsDead)
            {
                // Réapparaît avant le pas suivant : une image longue ne prolonge pas la mort.
                _session.Tick(0f);
            }
        }

        /// <summary>Centre visé par la caméra, sans le lissage de l'affichage, qui dépend de la cadence.</summary>
        private TileVector ViewCenter()
        {
            MapPosition focus = PlayerPlacement.CameraFocus(new MapPosition(_player.Position.X, _player.Position.Y));
            return new TileVector(focus.X, focus.Row);
        }
    }
}
