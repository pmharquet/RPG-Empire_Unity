using System.Collections.Generic;

namespace RpgEmpire.Tests.EditMode.UiDevices
{
    /// <summary>Porte le nom du périphérique dans les chemins d'Input System.</summary>
    public enum Device
    {
        Keyboard,
        Gamepad
    }

    /// <summary>Touche nommée par son rôle. Une même touche peut en avoir plusieurs.</summary>
    public enum Key
    {
        Up,
        Down,
        Left,
        Right,
        Submit,
        Back,
        Pause,
        Interact,
        Inventory,
        Journal,
        PreviousTab,
        NextTab,
        Accept,
        Refuse,
        PreviousImage
    }

    /// <summary>Touches annoncées au joueur par docs/interface.md.</summary>
    internal static class Devices
    {
        private static readonly Dictionary<Key, string> Keyboard = new Dictionary<Key, string>
        {
            [Key.Up] = "<Keyboard>/upArrow",
            [Key.Down] = "<Keyboard>/downArrow",
            [Key.Left] = "<Keyboard>/leftArrow",
            [Key.Right] = "<Keyboard>/rightArrow",
            [Key.Submit] = "<Keyboard>/enter",
            [Key.Back] = "<Keyboard>/escape",
            [Key.Pause] = "<Keyboard>/escape",
            [Key.Interact] = "<Keyboard>/f",
            [Key.Inventory] = "<Keyboard>/e",
            [Key.Journal] = "<Keyboard>/g",
            [Key.PreviousTab] = "<Keyboard>/q",
            [Key.NextTab] = "<Keyboard>/e",
            [Key.Accept] = "<Keyboard>/o",
            [Key.Refuse] = "<Keyboard>/n",
            [Key.PreviousImage] = "<Keyboard>/backspace"
        };

        private static readonly Dictionary<Key, string> Gamepad = new Dictionary<Key, string>
        {
            [Key.Up] = "<Gamepad>/dpad/up",
            [Key.Down] = "<Gamepad>/dpad/down",
            [Key.Left] = "<Gamepad>/dpad/left",
            [Key.Right] = "<Gamepad>/dpad/right",
            [Key.Submit] = "<Gamepad>/buttonSouth",
            [Key.Back] = "<Gamepad>/buttonEast",
            [Key.Pause] = "<Gamepad>/start",
            [Key.Interact] = "<Gamepad>/buttonSouth",
            [Key.Inventory] = "<Gamepad>/buttonNorth",
            [Key.Journal] = "<Gamepad>/select",
            [Key.PreviousTab] = "<Gamepad>/leftShoulder",
            [Key.NextTab] = "<Gamepad>/rightShoulder",
            [Key.Accept] = "<Gamepad>/buttonWest",
            [Key.Refuse] = "<Gamepad>/rightTrigger",
            [Key.PreviousImage] = "<Gamepad>/leftTrigger"
        };

        public static string ControlFor(Device device, Key key) =>
            (device == Device.Gamepad ? Gamepad : Keyboard)[key];
    }
}
