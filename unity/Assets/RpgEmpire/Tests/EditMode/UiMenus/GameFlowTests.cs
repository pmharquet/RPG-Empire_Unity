using System.Collections.Generic;
using NUnit.Framework;
using RpgEmpire.Runtime.Flow;
using RpgEmpire.Runtime.UI.Common;

namespace RpgEmpire.Tests.EditMode.UiMenus
{
    public sealed class GameFlowTests
    {
        [Test]
        public void WorldAndInput_AreOff_BeforeTheGameStarts()
        {
            GameFlow flow = Flows.AtIntro();
            Assert.That(flow.Phase, Is.EqualTo(GamePhase.Intro));
            AssertFrozen(flow);

            flow.FinishIntro();
            Assert.That(flow.Phase, Is.EqualTo(GamePhase.MainMenu));
            AssertFrozen(flow);
        }

        [Test]
        public void WorldAndInput_AreOn_WhilePlaying()
        {
            GameFlow flow = Flows.Playing();
            Assert.That(flow.WorldAdvances, Is.True);
            Assert.That(flow.GameplayInputEnabled, Is.True);
        }

        [Test]
        public void WorldAndInput_AreOff_WhilePausedOrBlocked()
        {
            AssertFrozen(Flows.Paused());

            GameFlow flow = Flows.Playing();
            flow.Screens.Open(new FakeScreen());
            AssertFrozen(flow);
        }

        [Test]
        public void Escape_TogglesPause()
        {
            GameFlow flow = Flows.Playing();
            Assert.That(flow.HandleEscape(), Is.True);
            Assert.That(flow.Phase, Is.EqualTo(GamePhase.Paused));

            flow.HandleEscape();
            Assert.That(flow.Phase, Is.EqualTo(GamePhase.Paused), "un même appui ne sert qu'une fois");

            flow.Screens.EndFrame();
            Assert.That(flow.HandleEscape(), Is.True);
            Assert.That(flow.Phase, Is.EqualTo(GamePhase.Playing));
        }

        [Test]
        public void Escape_ClosesOpenScreenFirst_ThenPauses()
        {
            GameFlow flow = Flows.Playing();
            var screen = new FakeScreen();
            flow.Screens.Open(screen);
            flow.Screens.EndFrame();

            flow.HandleEscape();
            Assert.That(flow.Phase, Is.EqualTo(GamePhase.Playing));
            Assert.That(flow.Screens.Current, Is.Null);
            Assert.That(screen.ClosedCount, Is.EqualTo(1));

            flow.Screens.EndFrame();
            flow.HandleEscape();
            Assert.That(flow.Phase, Is.EqualTo(GamePhase.Paused));
        }

        [Test]
        public void Escape_DoesNothing_InIntroAndMenu()
        {
            GameFlow flow = Flows.AtIntro();
            Assert.That(flow.HandleEscape(), Is.False);
            flow.FinishIntro();
            flow.Screens.EndFrame();
            Assert.That(flow.HandleEscape(), Is.False);
            Assert.That(flow.Phase, Is.EqualTo(GamePhase.MainMenu));
        }

        [Test]
        public void GameplayInput_WaitsForTheNextFrame_AfterAScreenCloses()
        {
            GameFlow flow = Flows.Playing();
            var screen = new FakeScreen();
            flow.Screens.Open(screen);
            flow.Screens.EndFrame();

            flow.Screens.Close(screen);
            Assert.That(flow.WorldAdvances, Is.True);
            Assert.That(flow.GameplayInputEnabled, Is.False);

            flow.Screens.EndFrame();
            Assert.That(flow.GameplayInputEnabled, Is.True);
        }

        [Test]
        public void GameplayInput_WaitsForTheNextFrame_AfterThePause()
        {
            GameFlow flow = Flows.Paused();
            flow.Screens.EndFrame();

            flow.Resume();
            Assert.That(flow.WorldAdvances, Is.True);
            Assert.That(flow.GameplayInputEnabled, Is.False);

            flow.Screens.EndFrame();
            Assert.That(flow.GameplayInputEnabled, Is.True);
        }

        [Test]
        public void IllegalTransitions_AreRefused_WithoutEvent()
        {
            GameFlow flow = Flows.AtIntro();
            var phases = new List<GamePhase>();
            flow.PhaseChanged += phases.Add;

            Assert.That(flow.StartPlaying(), Is.False);
            Assert.That(flow.Pause(), Is.False);
            Assert.That(flow.Resume(), Is.False);
            Assert.That(flow.ReturnToMenu(), Is.False);
            Assert.That(phases, Is.Empty);
        }

        [Test]
        public void PhaseChanged_ReportsEachTransition()
        {
            GameFlow flow = Flows.AtIntro();
            var phases = new List<GamePhase>();
            flow.PhaseChanged += phases.Add;

            flow.FinishIntro();
            flow.StartPlaying();
            flow.Pause();
            flow.ReturnToMenu();

            Assert.That(phases, Is.EqualTo(new[]
            {
                GamePhase.MainMenu, GamePhase.Playing, GamePhase.Paused, GamePhase.MainMenu
            }));
        }

        private static void AssertFrozen(GameFlow flow)
        {
            flow.Screens.EndFrame();
            Assert.That(flow.WorldAdvances, Is.False);
            Assert.That(flow.GameplayInputEnabled, Is.False);
        }

        private sealed class FakeScreen : IUiScreen
        {
            public int ClosedCount { get; private set; }

            public bool BlocksGameplay => true;

            public void OnOpened()
            {
            }

            public void OnClosed() => ClosedCount++;

            public bool Handle(UiAction action) => false;
        }
    }
}
