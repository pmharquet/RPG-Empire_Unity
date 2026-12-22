using NUnit.Framework;
using RpgEmpire.Domain.Combat;
using RpgEmpire.Domain.World;
using RpgEmpire.Runtime.Input;
using RpgEmpire.Runtime.Player;
using RpgEmpire.Tests.EditMode.Combat;
using UnityEngine;

namespace RpgEmpire.Tests.EditMode.Player
{
    public sealed class InputCommandsTests
    {
        private FakeInput _input = null!;
        private PlayerCombat _combat = null!;
        private InputCommands _commands = null!;

        [SetUp]
        public void SetUp()
        {
            _input = new FakeInput();
            _combat = new PlayerCombat(CombatTestData.LoadCatalog());
            var walls = new FakeWalls();
            var player = new PlayerSimulation(_combat, new Health(100), walls, walls, new FakeMonsters(), default);
            _commands = new InputCommands(_input, player, 3);
        }

        [Test]
        public void GameInputs_AreForwarded()
        {
            _input.Move = new Vector2(0.6f, -0.8f);
            _input.Sprint = true;
            _input.AttackPressed = true;
            _input.BlockPressed = true;

            PlayerInput read = _commands.Read();

            Assert.That(read.Move, Is.EqualTo(new TileVector(0.6f, -0.8f)));
            Assert.That(read.Run, Is.True);
            Assert.That(read.PrimaryPressed, Is.True);
            Assert.That(read.SecondaryPressed, Is.True);
            Assert.That(read.SelectedSet, Is.Null);
            Assert.That(read.InterfaceOpen, Is.False);
        }

        [TestCase(InputMode.None)]
        [TestCase(InputMode.Interface)]
        public void OutsideTheGame_NothingReachesThePlayer(InputMode mode)
        {
            _input.Mode = mode;
            _input.Move = Vector2.right;
            _input.AttackPressed = true;

            PlayerInput read = _commands.Read();

            Assert.That(read.InterfaceOpen, Is.True);
            Assert.That(read.PrimaryPressed, Is.False);
            Assert.That(read.Move, Is.EqualTo(TileVector.Zero));
        }

        [TestCase(0, 2, 0, 1)]
        [TestCase(2, 0, 1, 0)]
        [TestCase(0, 0, -1, 2)]
        [TestCase(1, 0, 1, 2)]
        public void WeaponSet_ComesFromTheKeyOrTheGamepadStep(int held, int pressed, int step, int expected)
        {
            _combat.Tick(0f, new PlayerInput(selectedSet: held), default);
            _input.WeaponSetPressed = pressed;
            _input.WeaponSetStep = step;

            Assert.That(_commands.Read().SelectedSet, Is.EqualTo(expected));
        }

        private sealed class FakeInput : IPlayerInput
        {
            public InputMode Mode { get; set; } = InputMode.Game;

            public bool TextEntry { get; set; }

            public Vector2 Move { get; set; }

            public bool Sprint { get; set; }

            public bool AttackPressed { get; set; }

            public bool BlockPressed { get; set; }

            public int WeaponSetPressed { get; set; }

            public int WeaponSetStep { get; set; }

            public bool InteractPressed => false;

            public bool InventoryPressed => false;

            public bool JournalPressed => false;

            public bool PausePressed => false;

            public NavigationDirection Navigation => NavigationDirection.None;

            public bool SubmitPressed => false;

            public bool CancelPressed => false;

            public bool NextTabPressed => false;

            public bool PreviousTabPressed => false;

            public bool AcceptPressed => false;

            public bool RefusePressed => false;

            public bool PreviousImagePressed => false;

            public bool DebugTogglePressed => false;

            public bool DebugHealPressed => false;

            public bool DebugHurtPressed => false;

            public void SwitchTo(InputMode mode, ScreenToggle toggle = ScreenToggle.None) => Mode = mode;

            public string GetLabel(InputButtons button, bool gamepad = false) => string.Empty;
        }
    }
}
