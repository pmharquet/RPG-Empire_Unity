using System;
using NUnit.Framework;
using RpgEmpire.Runtime.Input;

namespace RpgEmpire.Tests.EditMode.Input
{
    public class InputRouterTests
    {
        private InputRouter _router = null!;
        private int _frame;

        [SetUp]
        public void SetUp()
        {
            _router = new InputRouter();
            _frame = 0;
        }

        [Test]
        public void SansModeRienNePasseSaufLaBasculeDeDebug()
        {
            Tick((InputButtons)~0, moveX: 1f, navigateY: 1f);

            Assert.That(_router.WasPressed((InputButtons)~0 & ~InputButtons.DebugToggle), Is.False);
            Assert.That(_router.WasPressed(InputButtons.DebugToggle), Is.True);
            Assert.That(_router.MoveX, Is.Zero);
            Assert.That(_router.Navigation, Is.EqualTo(NavigationDirection.None));
        }

        [Test]
        public void LeJeuNeRecoitPasLesBoutonsDInterface()
        {
            Enter(InputMode.Game);
            Tick(InputButtons.Attack | InputButtons.Accept, moveX: 1f, sprint: true, navigateX: 1f);

            Assert.That(_router.WasPressed(InputButtons.Attack), Is.True);
            Assert.That(_router.WasPressed(InputButtons.Accept), Is.False);
            Assert.That(_router.MoveX, Is.EqualTo(1f));
            Assert.That(_router.Sprint, Is.True);
            Assert.That(_router.Navigation, Is.EqualTo(NavigationDirection.None));
        }

        [Test]
        public void LInterfaceCoupeDeplacementEtAttaque()
        {
            Enter(InputMode.Interface);
            Tick(InputButtons.Attack | InputButtons.Confirm, moveY: 1f, sprint: true, navigateY: 1f);

            Assert.That(_router.WasPressed(InputButtons.Attack), Is.False);
            Assert.That(_router.WasPressed(InputButtons.Confirm), Is.True);
            Assert.That(_router.MoveY, Is.Zero);
            Assert.That(_router.Sprint, Is.False);
            Assert.That(_router.Navigation, Is.EqualTo(NavigationDirection.Up));
        }

        [Test]
        public void FermerUnEcranNeDeclencheRienEnJeuDansLaMemeFrame()
        {
            Enter(InputMode.Interface, ScreenToggle.Inventory);
            Tick(InputButtons.CloseInventory | InputButtons.NextTab | InputButtons.Inventory | InputButtons.Attack, moveX: 1f);
            Assert.That(_router.CancelPressed, Is.True);

            _router.SwitchTo(InputMode.Game, ScreenToggle.None, _frame);

            Assert.That(_router.WasPressed((InputButtons)~0), Is.False);
            Assert.That(_router.CancelPressed, Is.False);
            Assert.That(_router.MoveX, Is.Zero);
        }

        [Test]
        public void ChangerDeModeAvantLaLectureDeLaFrameLaVideAussi()
        {
            Enter(InputMode.Interface);
            _frame++;
            _router.SwitchTo(InputMode.Game, ScreenToggle.None, _frame);
            _router.Tick(_frame, new InputSample(InputButtons.Pause, moveX: 1f));

            Assert.That(_router.WasPressed(InputButtons.Pause), Is.False);
            Assert.That(_router.MoveX, Is.Zero);
        }

        [Test]
        public void LaFrameSuivanteFonctionneNormalement()
        {
            Enter(InputMode.Interface);
            Tick(InputButtons.Back);
            _router.SwitchTo(InputMode.Game, ScreenToggle.None, _frame);
            Tick(InputButtons.Attack, moveX: 1f);

            Assert.That(_router.WasPressed(InputButtons.Attack), Is.True);
            Assert.That(_router.MoveX, Is.EqualTo(1f));
        }

        [Test]
        public void UneFrameMuetteIgnoreToutEtUneDirectionTenueNEstPasRelueEnsuite()
        {
            Enter(InputMode.Interface);
            _router.Mute(_frame + 1);
            Tick(InputButtons.Confirm, navigateY: -1f);
            Assert.That(_router.WasPressed(InputButtons.Confirm), Is.False);
            Assert.That(_router.Navigation, Is.EqualTo(NavigationDirection.None));

            Tick(InputButtons.None, navigateY: -1f);
            Assert.That(_router.Navigation, Is.EqualTo(NavigationDirection.None));
        }

        [Test]
        public void UnSecondTickDansLaFrameEstIgnore()
        {
            Enter(InputMode.Game);
            Tick(InputButtons.Attack);
            _router.Tick(_frame, new InputSample(InputButtons.Block));

            Assert.That(_router.WasPressed(InputButtons.Attack), Is.True);
            Assert.That(_router.WasPressed(InputButtons.Block), Is.False);
        }

        [Test]
        public void OuvrirUnEcranEnMarchantNeDeplacePasLaSelection()
        {
            Enter(InputMode.Game);
            Tick(InputButtons.Inventory, moveY: 1f, navigateY: 1f);
            _router.SwitchTo(InputMode.Interface, ScreenToggle.Inventory, _frame);

            Tick(InputButtons.None, navigateY: 1f);
            Assert.That(_router.Navigation, Is.EqualTo(NavigationDirection.None));

            Tick(InputButtons.None);
            Tick(InputButtons.None, navigateY: 1f);
            Assert.That(_router.Navigation, Is.EqualTo(NavigationDirection.Up));
        }

        [Test]
        public void UneDirectionTenueNAgitQuUneFois()
        {
            Enter(InputMode.Interface);
            Tick(InputButtons.None, navigateY: -1f);
            Assert.That(_router.Navigation, Is.EqualTo(NavigationDirection.Down));

            Tick(InputButtons.None, navigateY: -0.45f);
            Assert.That(_router.Navigation, Is.EqualTo(NavigationDirection.None));

            Tick(InputButtons.None, navigateY: -0.6f);
            Assert.That(_router.Navigation, Is.EqualTo(NavigationDirection.None), "tremblement du stick");
        }

        [Test]
        public void InverserLaDirectionCompteCommeUnNouvelAppui()
        {
            Enter(InputMode.Interface);
            Tick(InputButtons.None, navigateX: 1f);
            Tick(InputButtons.None, navigateX: -1f);

            Assert.That(_router.Navigation, Is.EqualTo(NavigationDirection.Left));
        }

        [TestCase(ScreenToggle.Interact, InputButtons.CloseInteract)]
        [TestCase(ScreenToggle.Inventory, InputButtons.CloseInventory)]
        [TestCase(ScreenToggle.Journal, InputButtons.CloseJournal)]
        public void SeuleLaToucheDOuvertureRefermeLEcran(ScreenToggle toggle, InputButtons key)
        {
            const InputButtons all = InputButtons.CloseInteract | InputButtons.CloseInventory | InputButtons.CloseJournal;
            Enter(InputMode.Interface, toggle);

            Tick(key);
            Assert.That(_router.CancelPressed, Is.True);
            Tick(all & ~key);
            Assert.That(_router.CancelPressed, Is.False);
            Tick(InputButtons.Back);
            Assert.That(_router.CancelPressed, Is.True);
        }

        [Test]
        public void EChangeDOngletEnBoutiqueEtFermeLInventaire()
        {
            const InputButtons e = InputButtons.NextTab | InputButtons.CloseInventory;

            Enter(InputMode.Interface, ScreenToggle.Interact);
            Tick(e);
            Assert.That(_router.NextTabPressed, Is.True);
            Assert.That(_router.CancelPressed, Is.False);

            Enter(InputMode.Interface, ScreenToggle.Inventory);
            Tick(e);
            Assert.That(_router.NextTabPressed, Is.False);
            Assert.That(_router.CancelPressed, Is.True);
        }

        [Test]
        public void OAccepteEnDialogueEtRetireDeLaVieEnJeuJamaisLesDeux()
        {
            const InputButtons o = InputButtons.Accept | InputButtons.DebugHurt;

            Enter(InputMode.Interface);
            Tick(o);
            Assert.That(_router.WasPressed(InputButtons.Accept), Is.True);
            Assert.That(_router.WasPressed(InputButtons.DebugHurt), Is.False);

            Enter(InputMode.Game);
            Tick(o);
            Assert.That(_router.WasPressed(InputButtons.Accept), Is.False);
            Assert.That(_router.WasPressed(InputButtons.DebugHurt), Is.True);
        }

        [Test]
        public void LaSaisieDeTexteNeGardeQueValiderEtRetour()
        {
            Enter(InputMode.Interface);
            _router.SetTextEntry(true, _frame);
            // PreviousImage est sur Retour arrière, qui efface aussi une lettre.
            const InputButtons ignored =
                InputButtons.Use | InputButtons.NextTab | InputButtons.Accept | InputButtons.PreviousImage;
            Tick(ignored | InputButtons.Confirm, navigateX: 1f);

            Assert.That(_router.WasPressed(ignored), Is.False);
            Assert.That(_router.WasPressed(InputButtons.Confirm), Is.True);
            Assert.That(_router.Navigation, Is.EqualTo(NavigationDirection.None));

            _router.SwitchTo(InputMode.Game, ScreenToggle.None, _frame);
            Assert.That(_router.TextEntry, Is.False);
        }

        [Test]
        public void LaSaisieDeTexteExigeLInterface()
        {
            Enter(InputMode.Game);
            Assert.Throws<InvalidOperationException>(() => _router.SetTextEntry(true, _frame));
        }

        private void Enter(InputMode mode, ScreenToggle toggle = ScreenToggle.None)
        {
            _router.SwitchTo(mode, toggle, _frame);
        }

        private void Tick(
            InputButtons pressed,
            float moveX = 0f,
            float moveY = 0f,
            bool sprint = false,
            float navigateX = 0f,
            float navigateY = 0f)
        {
            _frame++;
            _router.Tick(_frame, new InputSample(pressed, moveX, moveY, sprint, navigateX, navigateY));
        }
    }
}
