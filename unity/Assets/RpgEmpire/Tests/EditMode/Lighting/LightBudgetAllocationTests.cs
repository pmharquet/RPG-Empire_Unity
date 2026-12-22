using System;
using System.Linq;
using NUnit.Framework;
using RpgEmpire.Domain.Lighting;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace RpgEmpire.Tests.EditMode.Lighting
{
    /// <summary>
    /// Dans l'éditeur, le compteur de .NET que lit LightBudgetTests renvoie toujours 0 : ce test lit celui d'Unity.
    /// Fichier à part, car il ne compile pas hors de l'éditeur.
    /// </summary>
    public sealed class LightBudgetAllocationTests
    {
        private byte[] _allocated = Array.Empty<byte>();

        [Test]
        public void NAllouePasEnRegime()
        {
            var kind = new LightKind("test", "#FFFFFF", 5f, 1f, 0f, 0f, true, LightActivation.Always, 0f, 0f);
            var lights = Enumerable.Range(0, 200)
                .Select(i => new PointLightDefinition("l" + i, kind, i, 0f, 0f))
                .ToArray();
            var budget = new LightBudget(lights, 24, 2);
            budget.Snap(0f, 0f, 1f);

            // Témoin : la même boucle, avec une seule allocation voulue. Un compteur muet échoue ici.
            Assert.That(
                () =>
                {
                    Run(budget);
                    _allocated = new byte[64];
                },
                Is.AllocatingGCMemory(),
                "le compteur ne voit pas une allocation voulue");
            Assert.That(_allocated, Has.Length.EqualTo(64));

            Assert.That(() => Run(budget), Is.Not.AllocatingGCMemory());
        }

        private static void Run(LightBudget budget)
        {
            for (var i = 0; i < 1000; i++)
            {
                budget.Tick(i * 0.1f, 0f, 1f, 0.016f);
            }
        }
    }
}
