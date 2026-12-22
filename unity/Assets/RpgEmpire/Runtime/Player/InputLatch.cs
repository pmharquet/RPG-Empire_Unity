using RpgEmpire.Domain.Combat;

namespace RpgEmpire.Runtime.Player
{
    /// <summary>
    /// Passe les entrées des images affichées aux pas de simulation : un appui attend le pas suivant, et n'est
    /// servi qu'une fois même si l'image en compte plusieurs.
    /// </summary>
    public sealed class InputLatch
    {
        private PlayerInput _last;
        private bool _primary;
        private bool _secondary;
        private int? _selectedSet;

        public void Push(PlayerInput frame)
        {
            _last = frame;
            if (frame.InterfaceOpen)
            {
                ClearPresses();
                return;
            }

            _primary |= frame.PrimaryPressed;
            _secondary |= frame.SecondaryPressed;
            _selectedSet = frame.SelectedSet ?? _selectedSet;
        }

        public PlayerInput Take()
        {
            var input = new PlayerInput(_last.Move, _last.Run, _primary, _secondary, _selectedSet, _last.InterfaceOpen);
            ClearPresses();
            return input;
        }

        private void ClearPresses()
        {
            _primary = false;
            _secondary = false;
            _selectedSet = null;
        }
    }
}
