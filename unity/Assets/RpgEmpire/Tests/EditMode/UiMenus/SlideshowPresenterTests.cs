using NUnit.Framework;
using RpgEmpire.Runtime.Flow;
using RpgEmpire.Runtime.UI.Menus;

namespace RpgEmpire.Tests.EditMode.UiMenus
{
    public sealed class SlideshowPresenterTests
    {
        private GameFlow _flow = null!;
        private SlideshowPresenter _slideshow = null!;

        [SetUp]
        public void SetUp()
        {
            _flow = Flows.Playing();
            _slideshow = new SlideshowPresenter(_flow);
        }

        [Test]
        public void Open_FreezesTheGame_OnTheFirstSlide()
        {
            Assert.That(_slideshow.TryOpen(), Is.True);
            Assert.That(_slideshow.Index, Is.Zero);
            Assert.That(_flow.Screens.Current, Is.SameAs(_slideshow));
            Assert.That(_flow.WorldAdvances, Is.False);
        }

        [Test]
        public void Open_IsRefused_InTheMenu()
        {
            var slideshow = new SlideshowPresenter(Flows.InMenu());
            Assert.That(slideshow.TryOpen(), Is.False);
            Assert.That(slideshow.IsOpen, Is.False);
        }

        [Test]
        public void Next_ClosesAfterTheSixthSlide()
        {
            _slideshow.TryOpen();
            for (var i = 0; i < 5; i++)
            {
                _slideshow.Next();
            }

            Assert.That(_slideshow.Index, Is.EqualTo(5));
            Assert.That(_slideshow.IsOpen, Is.True);

            _slideshow.Next();
            Assert.That(_slideshow.IsOpen, Is.False);
            Assert.That(_flow.Phase, Is.EqualTo(GamePhase.Playing));
        }

        [Test]
        public void Previous_StopsAtTheFirstSlide()
        {
            _slideshow.TryOpen();
            _slideshow.Next();
            _slideshow.Previous();
            _slideshow.Previous();
            Assert.That(_slideshow.Index, Is.Zero);
            Assert.That(_slideshow.IsOpen, Is.True);
        }

        [Test]
        public void Escape_ClosesIt_AndReopeningStartsOver()
        {
            _slideshow.TryOpen();
            _slideshow.Next();
            _flow.Screens.EndFrame();
            _flow.HandleEscape();
            Assert.That(_slideshow.IsOpen, Is.False);

            _slideshow.TryOpen();
            Assert.That(_slideshow.Index, Is.Zero);
        }
    }
}
