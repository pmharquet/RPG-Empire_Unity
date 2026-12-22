using NUnit.Framework;
using RpgEmpire.Runtime.Input;

namespace RpgEmpire.Tests.EditMode.Input
{
    public class FocusGuardTests
    {
        private const double Frame = 1.0 / 60.0;

        private FocusGuard _guard = null!;

        [SetUp]
        public void SetUp() => _guard = new FocusGuard();

        [Test]
        public void SansRetourDansLaFenetreRienNEstIgnore()
        {
            Assert.That(_guard.Mutes(0.0), Is.False);

            _guard.OnFocusChanged(false);
            Assert.That(_guard.Mutes(Frame), Is.False, "un jeu qui continue en arrière-plan n'est pas concerné");
        }

        [Test]
        public void AuRetourLesAppuisSontIgnoresUnCourtInstant()
        {
            _guard.OnFocusChanged(false);
            _guard.OnFocusChanged(true);

            // Une heure d'absence : le délai part du retour, pas du départ.
            const double back = 3600.0;
            Assert.That(_guard.Mutes(back), Is.True);
            Assert.That(_guard.Mutes(back + Frame), Is.True);
            Assert.That(_guard.Mutes(back + FocusGuard.MutedSeconds - 0.001), Is.True);
            Assert.That(_guard.Mutes(back + FocusGuard.MutedSeconds), Is.False);
        }

        [Test]
        public void ApresUneImageTresLongueLaSuivanteEstEncoreIgnoree()
        {
            _guard.OnFocusChanged(true);

            Assert.That(_guard.Mutes(10.0), Is.True);
            Assert.That(_guard.Mutes(11.0), Is.True, "le clic de retour peut n'arriver qu'ici");
            Assert.That(_guard.Mutes(11.0 + Frame), Is.False);
        }

        [Test]
        public void ChaqueRetourCompte()
        {
            _guard.OnFocusChanged(true);
            _guard.Mutes(0.0);
            _guard.Mutes(Frame);
            Assume.That(_guard.Mutes(1.0), Is.False);

            _guard.OnFocusChanged(false);
            _guard.OnFocusChanged(true);
            Assert.That(_guard.Mutes(2.0), Is.True);
        }
    }
}
