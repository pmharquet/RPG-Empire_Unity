using System;
using NUnit.Framework;
using RpgEmpire.Runtime.Flow;
using RpgEmpire.Runtime.UI;
using RpgEmpire.Runtime.UI.Common;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace RpgEmpire.Tests.EditMode.UiHud
{
    /// <summary>Appelé à chaque image, écran ouvert ou non. Fichier à part : la contrainte n'existe que dans Unity.</summary>
    public sealed class UiInputAllocationTests
    {
        private const int Frames = 600;

        private byte[] _allocated = Array.Empty<byte>();

        [TestCase(false)]
        [TestCase(true)]
        public void Tick_WithoutAnyKey_DoesNotAllocate(bool hasOpenScreen)
        {
            var flow = new GameFlow(new UiScreenStack());
            flow.FinishIntro();
            flow.StartPlaying();
            using var input = new UiInput(new FakePlayerInput(), flow, _ => false, _ => { });
            if (hasOpenScreen)
            {
                new Panel(flow.Screens).Show();
            }

            // Témoin : la même boucle, avec une seule allocation voulue. Un compteur muet échoue ici.
            Assert.That(
                () =>
                {
                    Run(input);
                    _allocated = new byte[64];
                },
                Is.AllocatingGCMemory(),
                "le compteur ne voit pas une allocation voulue");
            Assert.That(_allocated, Has.Length.EqualTo(64));

            Assert.That(() => Run(input), Is.Not.AllocatingGCMemory());
        }

        private static void Run(UiInput input)
        {
            for (int i = 0; i < Frames; i++)
            {
                input.Tick();
            }
        }

        private sealed class Panel : UiScreen
        {
            public Panel(UiScreenStack screens)
                : base(screens)
            {
            }

            public void Show() => OpenOnStack();
        }
    }
}
