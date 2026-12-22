// Les symboles de la version finale. [Conditional] se décide là où la méthode est appelée : ce fichier appelle donc
// DebugRoot comme le ferait GameBootstrap dans la version finale.
#undef UNITY_EDITOR
#undef DEVELOPMENT_BUILD
using NUnit.Framework;
using RpgEmpire.Runtime.Diagnostics;

namespace RpgEmpire.Tests.EditMode.Diagnostics
{
    public sealed class DebugRootFinalTests
    {
        /// <summary>
        /// F1 n'est lue que par <see cref="DebugRoot.Tick"/> : sans appel, elle ne fait rien (DBG-01, CHOIX-44). Un
        /// appel resté dans le code lèverait une exception, faute d'objet.
        /// </summary>
        [Test]
        public void FinalVersion_MakesNoCall_SoF1DoesNothing()
        {
            DebugRoot absent = null!;

            Assert.DoesNotThrow(() => absent.Initialize(null!));
            Assert.DoesNotThrow(() => absent.Tick());
            Assert.DoesNotThrow(() => absent.Clear());
        }
    }
}
