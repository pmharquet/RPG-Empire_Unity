using NUnit.Framework;
using RpgEmpire.Runtime.UI.Common;

namespace RpgEmpire.Tests.EditMode.UiCommon
{
    public sealed class WindowTextTests
    {
        // Lignes affichées par le jeu Java : dialogue (430), tableau (280) et journal (410).
        [TestCase(430,
            "Ah, un aventurier ! Vous tombez à pic. La région subit une\n" +
            "véritable calamité... Ces derniers mois, des groupes de gobelins\n" +
            "se sont installés dans des repaires tout proches de la capitale.")]
        [TestCase(430,
            "Je ne vous demande pas de les anéantir tous, bien sûr, mais d'en\n" +
            "éliminer suffisamment pour faire passer le message.\n" +
            "Rapportez-moi dix de leurs peaux... Oui, leurs peaux ! Cela suffira\n" +
            "à prouver que vous avez fait le nécessaire.")]
        [TestCase(430,
            "J'espère que les choses s'amélioreront un jour, mais pour l'instant,\n" +
            "nous devons nous contenter de ce que nous avons.")]
        [TestCase(280,
            "Maître Théon, herboriste du village,\n" +
            "cherche désespérément des herbes\n" +
            "médicinales rares pour concocter un\n" +
            "remède. Rapportez lui 5 herbes de soin.")]
        [TestCase(410,
            "Dans la région proche de la capitale, se trouve des repaires de\n" +
            "groupe de gobelins qui ont commencé à attaquer les convois\n" +
            "commerciaux et les fermiers aux alentours. Le Duc Michel, a\n" +
            "mis une récompense pour quiconque parviendrait à éliminer\n" +
            "cette menace. Raportez lui 10 peau de gobelin.")]
        public void Text_IsCutWhereTheJavaGameCutsIt(int width, string lines) =>
            Assert.That(WindowText.Wrap(lines.Replace('\n', ' '), width), Is.EqualTo(lines));

        [TestCase("")]
        [TestCase("anticonstitutionnellement")]
        public void TextWithoutSpace_IsNotCut(string text) =>
            Assert.That(WindowText.Wrap(text, 10), Is.EqualTo(text));

        [Test]
        public void SelectedLine_StartsWithAnArrow()
        {
            Assert.That(WindowText.Mark("Armes", true), Is.EqualTo("-> Armes"));
            Assert.That(WindowText.Mark("Armes", false), Is.EqualTo("Armes"));
        }
    }
}
