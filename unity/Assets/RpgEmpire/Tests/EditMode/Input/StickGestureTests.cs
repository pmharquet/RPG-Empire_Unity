using System.Collections.Generic;
using NUnit.Framework;
using RpgEmpire.Runtime.Input;

namespace RpgEmpire.Tests.EditMode.Input
{
    public class StickGestureTests
    {
        [Test]
        public void UnGesteNeVautQuUnAppui()
        {
            // Gauche, puis haut, puis droite sans repasser par le centre, avec un creux à mi-course.
            Assert.That(Begins(0.6f, 1f, 0.9f, 0.4f, 1f), Is.EqualTo(new[] { true, false, false, false, false }));
        }

        [Test]
        public void TremblerAuBordDuSeuilNeRepetePas()
        {
            Assert.That(Begins(0.51f, 0.49f, 0.52f, 0.36f, 0.51f), Is.EqualTo(new[] { true, false, false, false, false }));
        }

        [Test]
        public void LeRetourAuCentreAutoriseUnNouveauGeste()
        {
            var gesture = new StickGesture();
            gesture.Follow(1f);
            Assert.That(gesture.TryBegin(), Is.True);

            gesture.Follow(StickGesture.CentreThreshold);
            gesture.Follow(1f);
            Assert.That(gesture.TryBegin(), Is.True);
        }

        /// <summary>Une direction est demandée à chaque frame : le pire cas.</summary>
        private static List<bool> Begins(params float[] tilts)
        {
            var gesture = new StickGesture();
            var result = new List<bool>();
            foreach (float tilt in tilts)
            {
                gesture.Follow(tilt);
                result.Add(gesture.TryBegin());
            }

            return result;
        }
    }
}
