using NUnit.Framework;
using RpgEmpire.Runtime.Input;

namespace RpgEmpire.Tests.EditMode.Input
{
    public class LastDeviceTests
    {
        private LastDevice _device = null!;

        [SetUp]
        public void SetUp() => _device = new LastDevice();

        [Test]
        public void LeClavierEstSupposeAuDepart()
        {
            Assert.That(_device.UsesGamepad, Is.False);
        }

        [Test]
        public void UnBoutonPasseALaManetteEtUneToucheRevientAuClavier()
        {
            _device.Follow(keyOrClick: false, gamepadButton: true, stickTilt: 0f);
            Assert.That(_device.UsesGamepad, Is.True);

            _device.Follow(false, false, 0f);
            Assert.That(_device.UsesGamepad, Is.True, "sans appui, rien ne change");

            _device.Follow(keyOrClick: true, gamepadButton: false, stickTilt: 0f);
            Assert.That(_device.UsesGamepad, Is.False);
        }

        [Test]
        public void LeTremblementDUnStickAuReposNeChangeRien()
        {
            foreach (float tilt in new[] { 0f, 0.12f, 0.05f, 0.3f, 0.02f, 0.49f })
            {
                _device.Follow(false, false, tilt);
                Assert.That(_device.UsesGamepad, Is.False, tilt.ToString());
            }
        }

        [Test]
        public void UnStickPousseFranchementPasseALaManette()
        {
            _device.Follow(false, false, 0.8f);
            Assert.That(_device.UsesGamepad, Is.True);
        }

        [Test]
        public void UnStickRestePousseNeReprendPasLaMainSurLeClavier()
        {
            _device.Follow(false, false, 0.52f);
            _device.Follow(keyOrClick: true, gamepadButton: false, stickTilt: 0.52f);

            foreach (float tilt in new[] { 0.49f, 0.52f, 0.4f, 0.9f })
            {
                _device.Follow(false, false, tilt);
                Assert.That(_device.UsesGamepad, Is.False, tilt.ToString());
            }

            _device.Follow(false, false, 0.1f);
            _device.Follow(false, false, 0.9f);
            Assert.That(_device.UsesGamepad, Is.True, "nouveau geste depuis le centre");
        }

        [Test]
        public void EnCasDAppuisSimultanesLeClavierLEmporte()
        {
            _device.Follow(keyOrClick: true, gamepadButton: true, stickTilt: 1f);
            Assert.That(_device.UsesGamepad, Is.False);
        }
    }
}
