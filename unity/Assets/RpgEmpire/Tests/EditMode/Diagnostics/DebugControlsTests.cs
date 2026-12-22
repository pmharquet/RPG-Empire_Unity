using NUnit.Framework;
using RpgEmpire.Domain.Combat;
using RpgEmpire.Runtime.Diagnostics;
using RpgEmpire.Runtime.Input;
using UnityEngine;

namespace RpgEmpire.Tests.EditMode.Diagnostics
{
    public sealed class DebugControlsTests
    {
        private FakeInput _input = null!;

        [SetUp]
        public void SetUp() => _input = new FakeInput();

        [Test]
        public void Toggle_SwitchesOnThenOff()
        {
            var controls = new DebugControls(_input, () => null);
            Assert.That(controls.IsActive, Is.False);

            Press(controls, toggle: true);
            Assert.That(controls.IsActive, Is.True);
            Press(controls);
            Assert.That(controls.IsActive, Is.True);
            Press(controls, toggle: true);
            Assert.That(controls.IsActive, Is.False);
        }

        [TestCase(50, 55, 45)]
        [TestCase(98, 100, 93)]
        [TestCase(3, 8, 1)]
        [TestCase(1, 6, 1)]
        [TestCase(0, 0, 0)]
        public void HealthKeys_NeitherKillNorRevive(int current, int afterHeal, int afterHurt)
        {
            Assert.That(HealthAfter(current, heal: true, hurt: false), Is.EqualTo(afterHeal));
            Assert.That(HealthAfter(current, heal: false, hurt: true), Is.EqualTo(afterHurt));
        }

        [Test]
        public void HealthKeys_AreIgnored_WhileInactive()
        {
            var health = new Health(100, 50);
            var controls = new DebugControls(_input, () => health);

            Press(controls, hurt: true);
            Assert.That(health.Current, Is.EqualTo(50));

            Press(controls, toggle: true);
            Press(controls, toggle: true);
            Press(controls, heal: true);
            Assert.That(health.Current, Is.EqualTo(50));
        }

        [Test]
        public void HealthKeys_AreIgnored_WithoutAPlayer()
        {
            var controls = new DebugControls(_input, () => null);
            Press(controls, toggle: true);

            Assert.DoesNotThrow(() => Press(controls, heal: true, hurt: true));
        }

        private int HealthAfter(int current, bool heal, bool hurt)
        {
            var health = new Health(100, current);
            bool died = false;
            health.Died += () => died = true;
            var controls = new DebugControls(_input, () => health);
            Press(controls, toggle: true);
            Press(controls, heal: heal, hurt: hurt);
            Assert.That(died, Is.False);
            return health.Current;
        }

        private void Press(DebugControls controls, bool toggle = false, bool heal = false, bool hurt = false)
        {
            _input.DebugTogglePressed = toggle;
            _input.DebugHealPressed = heal;
            _input.DebugHurtPressed = hurt;
            controls.Read();
        }

        private sealed class FakeInput : IPlayerInput
        {
            public bool DebugTogglePressed { get; set; }

            public bool DebugHealPressed { get; set; }

            public bool DebugHurtPressed { get; set; }

            public InputMode Mode => InputMode.Game;

            public bool TextEntry { get; set; }

            public Vector2 Move => default;

            public bool Sprint => false;

            public bool AttackPressed => false;

            public bool BlockPressed => false;

            public int WeaponSetPressed => 0;

            public int WeaponSetStep => 0;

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

            public void SwitchTo(InputMode mode, ScreenToggle toggle = ScreenToggle.None)
            {
            }

            public string GetLabel(InputButtons button, bool gamepad = false) => string.Empty;
        }
    }
}
