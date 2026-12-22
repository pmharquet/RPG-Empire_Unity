using NUnit.Framework;
using RpgEmpire.Runtime.Input;

namespace RpgEmpire.Tests.EditMode.Input
{
    public class BindingLabelsTests
    {
        [TestCase("leftButton", "LMB", "Clic G")]
        [TestCase("rightButton", "RMB", "Clic D")]
        [TestCase("escape", "Echap", "Échap")]
        [TestCase("space", "Space", "Espace")]
        [TestCase("enter", "Enter", "Entrée")]
        [TestCase("backspace", "Backspace", "Ret. arr.")]
        [TestCase("pageUp", "Page Up", "Page préc.")]
        [TestCase("pageDown", "Page Down", "Page suiv.")]
        [TestCase("rightStick/left", "RS Left", "SD gauche")]
        [TestCase("rightStick/up", "RS Up", "SD haut")]
        [TestCase("rightStick/right", "RS Right", "SD droite")]
        [TestCase("buttonWest", "Square", "Carré")]
        [TestCase("buttonSouth", "Cross", "Croix")]
        [TestCase("buttonEast", "Circle", "Rond")]
        [TestCase("select", "View", "Affichage")]
        [TestCase("start", "Plus", "+")]
        [TestCase("select", "Minus", "-")]
        public void LesNomsAnglaisOuLongsSontRemplaces(string path, string name, string expected)
        {
            Assert.That(BindingLabels.ToFrench(path, name), Is.EqualTo(expected).And.Length.LessThanOrEqualTo(10));
        }

        [TestCase("w", "Z")]
        [TestCase("f", "F")]
        [TestCase("buttonWest", "X")]
        [TestCase("rightTrigger", "RT")]
        [TestCase("rightTrigger", "R2")]
        [TestCase("buttonNorth", "Triangle")]
        [TestCase(null, "RB")]
        public void LesLettresEtLesNomsGravesRestentTelsQuels(string? path, string name)
        {
            Assert.That(BindingLabels.ToFrench(path, name), Is.EqualTo(name));
        }
    }
}
