using NUnit.Framework;
using RpgEmpire.Runtime.Input;
using RpgEmpire.Runtime.UI.Common;

namespace RpgEmpire.Tests.EditMode.UiCommon
{
    public sealed class KeyLabelsTests
    {
        [TestCase("Fermer ({CloseInventory})", "Fermer (E)")]
        [TestCase("Refuser ({Refuse})", "Refuser")]
        [TestCase("Suivant ({Use|Confirm})", "Suivant (A)")]
        [TestCase("SUR \"{CloseInventory}\" OU {Refuse|Back}", "SUR \"E\" OU ÉCHAP")]
        [TestCase("Quête (Prête à rendre)", "Quête (Prête à rendre)")]
        public void CitedActions_BecomeKeyNames(string text, string expected) =>
            Assert.That(KeyLabels.Fill(text, GetLabel), Is.EqualTo(expected));

        private static string GetLabel(InputButtons button) =>
            button switch
            {
                InputButtons.CloseInventory => "E",
                InputButtons.Confirm => "A",
                InputButtons.Back => "Échap",
                _ => string.Empty
            };
    }
}
