using System;
using RpgEmpire.Domain.Combat;
using RpgEmpire.Domain.World;
using RpgEmpire.Runtime.Input;

namespace RpgEmpire.Runtime.Player
{
    /// <summary>Entrées du joueur tirées du clavier ou de la manette.</summary>
    public sealed class InputCommands : IPlayerCommands
    {
        private readonly IPlayerInput _input;
        private readonly PlayerSimulation _player;
        private readonly int _setCount;

        /// <param name="player">Donne le set tenu, dont part le changement de set à la manette.</param>
        /// <param name="setCount">Nombre de sets du catalogue de combat.</param>
        public InputCommands(IPlayerInput input, PlayerSimulation player, int setCount)
        {
            _input = input ?? throw new ArgumentNullException(nameof(input));
            _player = player ?? throw new ArgumentNullException(nameof(player));
            _setCount = setCount > 0 ? setCount : throw new ArgumentOutOfRangeException(nameof(setCount));
        }

        public PlayerInput Read()
        {
            if (_input.Mode != InputMode.Game)
            {
                return new PlayerInput(interfaceOpen: true);
            }

            return new PlayerInput(
                new TileVector(_input.Move.x, _input.Move.y),
                _input.Sprint,
                _input.AttackPressed,
                _input.BlockPressed,
                ReadSet());
        }

        private int? ReadSet()
        {
            if (_input.WeaponSetPressed > 0)
            {
                return _input.WeaponSetPressed - 1;
            }

            return _input.WeaponSetStep == 0
                ? (int?)null
                : (_player.SetIndex + _input.WeaponSetStep + _setCount) % _setCount;
        }
    }
}
