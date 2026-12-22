#if UNITY_EDITOR
using System.Collections;
using NUnit.Framework;
using RpgEmpire.Runtime.Flow;
using RpgEmpire.Runtime.Input;
using RpgEmpire.Runtime.UI.Common;
using RpgEmpire.Runtime.UI.Menus;
using RpgEmpire.Tests.PlayMode.UiCaptures;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace RpgEmpire.Tests.PlayMode.UiMenus
{
    /// <summary>Le filtre de clics de <see cref="UiHost"/>, sur le vrai panneau du jeu.</summary>
    public sealed class MenuClickTests
    {
        private const int MaxMilliseconds = 60000;

        private UiStage _stage = null!;

        [SetUp]
        public void SetUp()
        {
            _stage = new UiStage(new FixedGame());
            _stage.Open(_stage.MainMenu);
        }

        [TearDown]
        public void TearDown() => _stage.Dispose();

        [UnityTest, Timeout(MaxMilliseconds)]
        public IEnumerator DoubleClickOnNewGame_StillAsksTheName()
        {
            yield return Settle();
            Vector2 newGame = _stage.Screen.Frame.Q("main-menu-options")
                .Q(className: "rpg-list__row").worldBound.center;

            Click(newGame);
            Click(newGame);
            Assert.That(_stage.MainMenu.IsEnteringName, Is.True);
            Assert.That(_stage.Flow.Phase, Is.EqualTo(GamePhase.MainMenu));

            yield return new WaitForSecondsRealtime(0.7f);
            Click(newGame);
            Assert.That(_stage.Flow.Phase, Is.EqualTo(GamePhase.Playing));
        }

        /// <summary>Le clic naît au relâchement, souvent après le délai où les appuis sont perdus.</summary>
        [UnityTest, Timeout(MaxMilliseconds)]
        public IEnumerator TheClickThatBringsTheFocusBack_IsLost_ButNotTheNext()
        {
            yield return Settle();
            Vector2 newGame = _stage.Screen.Frame.Q("main-menu-options")
                .Q(className: "rpg-list__row").worldBound.center;
            UiHost host = _stage.Screen.GetComponent<UiHost>();

            host.OnFocusChanged(false);
            yield return null;
            host.OnFocusChanged(true);
            Press(newGame);
            yield return new WaitForSecondsRealtime(FocusGuard.MutedSeconds + 0.05f);
            Release(newGame);
            Assert.That(_stage.MainMenu.IsEnteringName, Is.False);

            yield return null;
            Click(newGame);
            Assert.That(_stage.MainMenu.IsEnteringName, Is.True);
        }

        private static IEnumerator Settle()
        {
            for (int i = 0; i < 4; i++)
            {
                yield return null;
            }
        }

        private void Click(Vector2 position)
        {
            Press(position);
            Release(position);
        }

        private void Press(Vector2 position)
        {
            using PointerDownEvent down = PointerDownEvent.GetPooled(MouseEvent(EventType.MouseDown, position));
            _stage.Screen.Frame.panel.visualTree.SendEvent(down);
        }

        private void Release(Vector2 position)
        {
            using PointerUpEvent up = PointerUpEvent.GetPooled(MouseEvent(EventType.MouseUp, position));
            _stage.Screen.Frame.panel.visualTree.SendEvent(up);
        }

        private static Event MouseEvent(EventType type, Vector2 position) =>
            new Event { type = type, mousePosition = position, button = 0, clickCount = 1 };
    }
}
#endif
