using System.Diagnostics;
using NUnit.Framework;

namespace RpgEmpire.Tests.PlayMode
{
    /// <summary>
    /// Boucle exprès, pour prouver que unity-session.ps1 ferme l'éditeur et nomme le test.
    /// Se lance par <c>pwsh -File unity/tools/test_session.ps1 -Unity</c>.
    /// </summary>
    public sealed class EndlessTest
    {
        // Rend la main si la garde ne marche pas, pour ne pas occuper la machine sans fin.
        private const double SafetyMinutes = 10;

        [Test]
        [Category("Boucle")]
        [Explicit("Boucle exprès : à lancer par test_session.ps1 -Unity.")]
        public void NeverEnds()
        {
            var clock = Stopwatch.StartNew();
            while (clock.Elapsed.TotalMinutes < SafetyMinutes)
            {
            }

            Assert.Fail("La garde n'a pas fermé l'éditeur.");
        }
    }
}
