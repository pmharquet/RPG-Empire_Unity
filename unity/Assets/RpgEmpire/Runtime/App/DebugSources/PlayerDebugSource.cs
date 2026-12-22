using System;
using RpgEmpire.Domain.Combat;
using RpgEmpire.Domain.World;
using RpgEmpire.Runtime.Diagnostics;
using RpgEmpire.Runtime.Player;

namespace RpgEmpire.Runtime.App.DebugSources
{
    /// <summary>Joueur à sa position affichée, et zone de l'attaque en cours.</summary>
    public sealed class PlayerDebugSource : IDebugSource
    {
        private readonly PlayerSimulation _player;
        private readonly string _name;
        private readonly Health _health;
        private readonly Func<float> _alpha;

        /// <param name="alpha">Avancée entre les deux derniers pas, de 0 à 1.</param>
        public PlayerDebugSource(PlayerSimulation player, string name, Health health, Func<float> alpha)
        {
            _player = player;
            _name = name;
            _health = health;
            _alpha = alpha;
        }

        public void Draw(DebugCanvas canvas)
        {
            TileVector feet = _player.PositionAt(_alpha());
            TileVector forward = _player.Facing.ToVector();
            canvas.Actor(new DebugActor(
                "player",
                _name,
                feet.ToMap(),
                PlayerBody.At(feet).ToArea(),
                forward.X,
                forward.Y,
                _health.Current,
                _health.Max));

            if (_player.CurrentAttack is ActiveAttack attack)
            {
                canvas.Attack(attack.Definition.Id, attack.Damage, attack.Hitbox.ToArea());
            }
        }
    }
}
