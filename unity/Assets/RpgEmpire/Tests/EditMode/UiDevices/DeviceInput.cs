using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using Newtonsoft.Json.Linq;
using RpgEmpire.Runtime.Input;
using UnityEngine;

namespace RpgEmpire.Tests.EditMode.UiDevices
{
    /// <summary>
    /// Clavier et manette simulés sans Input System : les liaisons viennent du .inputactions du jeu et
    /// <see cref="InputRouter"/> choisit leur destinataire. Une touche se désigne par son chemin, « &lt;Keyboard&gt;/e ».
    /// </summary>
    internal sealed class DeviceInput : IPlayerInput
    {
        // Lu avant les tables ci-dessous, qui en dépendent.
        private static readonly JToken Maps = ReadMaps();

        private static readonly (InputButtons Button, string[] Paths)[] Buttons = ReadButtons();
        private static readonly (string Path, int X, int Y)[] Moves = ReadDirections("Jeu/Deplacement");
        private static readonly (string Path, int X, int Y)[] Navigations = ReadDirections("Interface/Naviguer");

        private readonly InputRouter _router = new InputRouter();
        private readonly HashSet<string> _held = new HashSet<string>();
        private InputButtons _heldButtons;
        private int _frame;

        public InputMode Mode => _router.Mode;

        public bool TextEntry
        {
            get => _router.TextEntry;
            set => _router.SetTextEntry(value, _frame);
        }

        // Mêmes lectures que PlayerInputReader.
        public Vector2 Move => new Vector2(_router.MoveX, _router.MoveY);

        public bool Sprint => _router.Sprint;

        public bool AttackPressed => _router.WasPressed(InputButtons.Attack);

        public bool BlockPressed => _router.WasPressed(InputButtons.Block);

        public int WeaponSetPressed => 0;

        public int WeaponSetStep => 0;

        public bool InteractPressed => _router.WasPressed(InputButtons.Interact);

        public bool InventoryPressed => _router.WasPressed(InputButtons.Inventory);

        public bool JournalPressed => _router.WasPressed(InputButtons.Journal);

        public bool PausePressed => _router.WasPressed(InputButtons.Pause);

        public NavigationDirection Navigation => _router.Navigation;

        public bool SubmitPressed => _router.WasPressed(InputButtons.Confirm | InputButtons.Use);

        public bool CancelPressed => _router.CancelPressed;

        public bool NextTabPressed => _router.NextTabPressed;

        public bool PreviousTabPressed => _router.WasPressed(InputButtons.PreviousTab);

        public bool AcceptPressed => _router.WasPressed(InputButtons.Accept);

        public bool RefusePressed => _router.WasPressed(InputButtons.Refuse);

        public bool PreviousImagePressed => _router.WasPressed(InputButtons.PreviousImage);

        public bool DebugTogglePressed => _router.WasPressed(InputButtons.DebugToggle);

        public bool DebugHealPressed => _router.WasPressed(InputButtons.DebugHeal);

        public bool DebugHurtPressed => _router.WasPressed(InputButtons.DebugHurt);

        /// <summary>Toutes les touches du périphérique qui servent à quelque chose, en jeu ou dans un écran.</summary>
        public static IEnumerable<string> ControlsOf(Device device) =>
            AllControls().Where(control => IsOn(device, control)).Distinct();

        public void Hold(string control)
        {
            if (!AllControls().Contains(control))
            {
                throw new ArgumentException($"Aucune liaison ne lit {control}.", nameof(control));
            }

            _held.Add(control);
        }

        public void Release(string control) => _held.Remove(control);

        /// <summary>Comme Input System : tout est relâché, sans qu'aucun appui ne parte.</summary>
        public void Unplug(Device device) => _held.RemoveWhere(control => IsOn(device, control));

        /// <summary>Début d'une frame. Une action part quand sa première touche s'enfonce, pas tant qu'elle est tenue.</summary>
        public void Tick()
        {
            InputButtons held = InputButtons.None;
            foreach ((InputButtons button, string[] paths) in Buttons)
            {
                if (paths.Any(_held.Contains))
                {
                    held |= button;
                }
            }

            InputButtons pressed = held & ~_heldButtons;
            _heldButtons = held;
            (float moveX, float moveY) = Read(Moves);
            (float navigateX, float navigateY) = Read(Navigations);
            _router.Tick(++_frame, new InputSample(pressed, moveX, moveY, false, navigateX, navigateY));
        }

        public void SwitchTo(InputMode mode, ScreenToggle toggle = ScreenToggle.None) =>
            _router.SwitchTo(mode, toggle, _frame);

        public string GetLabel(InputButtons button, bool gamepad = false) => button.ToString();

        private static bool IsOn(Device device, string control) =>
            control.StartsWith($"<{device}>/", StringComparison.Ordinal);

        private static IEnumerable<string> AllControls() =>
            Buttons.SelectMany(button => button.Paths)
                .Concat(Moves.Select(direction => direction.Path))
                .Concat(Navigations.Select(direction => direction.Path));

        private (float X, float Y) Read((string Path, int X, int Y)[] directions)
        {
            float x = 0f;
            float y = 0f;
            foreach ((string path, int stepX, int stepY) in directions)
            {
                if (_held.Contains(path))
                {
                    x += stepX;
                    y += stepY;
                }
            }

            return (Math.Clamp(x, -1f, 1f), Math.Clamp(y, -1f, 1f));
        }

        private static JToken ReadMaps()
        {
            string path = Path.Combine(TestFolder(), "../../../Runtime/Input/RpgEmpire.inputactions");
            return JObject.Parse(File.ReadAllText(path))["maps"]!;
        }

        // La table du lecteur est privée. La recopier ici cacherait une action branchée sur le mauvais bouton.
        private static (InputButtons Button, string[] Paths)[] ReadButtons()
        {
            FieldInfo field = typeof(PlayerInputReader).GetField("ButtonPaths", BindingFlags.NonPublic | BindingFlags.Static)
                ?? throw new MissingFieldException(nameof(PlayerInputReader), "ButtonPaths");
            var table = ((InputButtons Button, string Path)[])field.GetValue(null)!;
            return table
                .Select(entry => (entry.Button, Bindings(entry.Path).Select(ControlOf).ToArray()))
                .ToArray();
        }

        private static (string Path, int X, int Y)[] ReadDirections(string action)
        {
            var directions = new List<(string Path, int X, int Y)>();
            foreach (JToken binding in Bindings(action))
            {
                string control = ControlOf(binding);
                if ((bool)binding["isPartOfComposite"]!)
                {
                    directions.Add(Direction(control, (string)binding["name"]!));
                }
                else if (!(bool)binding["isComposite"]!)
                {
                    // Un stick ou une croix entière.
                    foreach (string side in new[] { "up", "down", "left", "right" })
                    {
                        directions.Add(Direction($"{control}/{side}", side));
                    }
                }
            }

            return directions.ToArray();
        }

        private static (string Path, int X, int Y) Direction(string control, string side)
        {
            switch (side)
            {
                case "up": return (control, 0, 1);
                case "down": return (control, 0, -1);
                case "left": return (control, -1, 0);
                case "right": return (control, 1, 0);
                default: throw new ArgumentOutOfRangeException(nameof(side), side, null);
            }
        }

        /// <param name="action">Carte et action, « Jeu/Attaque ».</param>
        private static IEnumerable<JToken> Bindings(string action)
        {
            string[] names = action.Split('/');
            JToken map = Maps.Single(candidate => (string)candidate["name"]! == names[0]);
            return map["bindings"]!.Where(binding => (string)binding["action"]! == names[1]);
        }

        private static string ControlOf(JToken binding) => (string)binding["path"]!;

        private static string TestFolder([CallerFilePath] string file = "") => Path.GetDirectoryName(Path.GetFullPath(file))!;
    }
}
