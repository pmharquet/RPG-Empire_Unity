using System;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using NUnit.Framework;
using RpgEmpire.Domain.Save;
using RpgEmpire.Runtime.Save;
using RpgEmpire.Runtime.Settings;

namespace RpgEmpire.Tests.EditMode.Save
{
    public sealed class SaveDirectoryTests
    {
        private const string Player = "dossier du joueur";

        private string root = null!;

        [SetUp]
        public void SetUp() => root = Path.Combine(Path.GetTempPath(), "rpg-empire-dossier-" + Guid.NewGuid().ToString("N"));

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(root)) Directory.Delete(root, true);
        }

        [Test]
        public void SansArgument_PrendLeDossierDuJoueurSansLeCreer()
        {
            Assert.That(SaveDirectory.Resolve(new[] { "jeu.exe", "-batchmode", "-logFile", "C:\\journal.log" }, Player, false), Is.EqualTo(Player));
            Assert.That(Directory.Exists(Player), Is.False);
        }

        [TestCase("-rpgSaveDir")]
        [TestCase("-RPGSAVEDIR")]
        public void DossierDemande_EstCreeAvecSesParents(string argument)
        {
            var requested = Path.Combine(root, "parent", "été à la mer");

            Assert.That(SaveDirectory.Resolve(new[] { "jeu.exe", argument, requested, "-batchmode" }, Player, false), Is.EqualTo(requested));
            Assert.That(Directory.Exists(requested), Is.True);
        }

        [Test]
        public void DossierDejaPresent_EstGardeAvecSonContenu()
        {
            Directory.CreateDirectory(root);
            var file = Path.Combine(root, SaveRepository.FileName);
            File.WriteAllText(file, "partie");

            Assert.That(SaveDirectory.Resolve(new[] { SaveDirectory.Argument, root }, Player, false), Is.EqualTo(root));
            Assert.That(File.ReadAllText(file), Is.EqualTo("partie"));
        }

        [TestCase("-rpgSaveDir")]
        [TestCase("-rpgSaveDir", "-batchmode")]
        [TestCase("-rpgSaveDir", "")]
        [TestCase("-rpgSaveDir", "   ")]
        [TestCase("-rpgSaveDir", "essai")]
        [TestCase("-rpgSaveDir", ".\\essai")]
        [TestCase("-rpgSaveDir", "\\essai")]
        [TestCase("-rpgSaveDir", "C:essai")]
        [TestCase("-rpgSaveDir=C:\\essai")]
        [TestCase("--rpgSaveDir", "C:\\essai")]
        [TestCase("/rpgSaveDir", "C:\\essai")]
        [TestCase("-rpgSaveDirectory", "C:\\essai")]
        public void ArgumentInutilisable_EstRefuse(params string[] arguments) => AssertRefused(arguments);

        [Test]
        public void CheminImpossibleACreer_EstRefuse([Values("a|b", "a<b", "a?b", "essai\" -logFile C:\\journal.log")] string name) =>
            AssertRefused(SaveDirectory.Argument, root + "\\" + name);

        [Test]
        public void CheminDUnFichier_EstRefuseSansToucherAuFichier()
        {
            Directory.CreateDirectory(root);
            var file = Path.Combine(root, "fichier");
            File.WriteAllText(file, "contenu");

            AssertRefused(SaveDirectory.Argument, file);
            AssertRefused(SaveDirectory.Argument, Path.Combine(file, "sous-dossier"));
            Assert.That(File.ReadAllText(file), Is.EqualTo("contenu"));
        }

        [Test]
        public void ArgumentRepete_EstRefuse() =>
            AssertRefused(SaveDirectory.Argument, root, SaveDirectory.Argument, root);

        [Test]
        public void Editeur_NEcritNiPartieNiReglagesDansLeDossierDuJoueur()
        {
            Directory.CreateDirectory(root);
            foreach (var name in new[] { SaveRepository.FileName, SettingsRepository.FileName })
            {
                File.WriteAllText(Path.Combine(root, name), "joueur");
            }

            var editor = SaveDirectory.Resolve(new[] { "Unity.exe", "-projectPath", "C:\\projet" }, root, true);
            var data = NewGame.Create("Essai", Guid.NewGuid(), new NewGameData(), NewGameTestData.Catalog);
            for (var i = 0; i < 2; i++)
            {
                Assert.That(SaveRepositoryTestData.Repository(editor).Save(data).Success, Is.True);
                Assert.That(new SettingsRepository(editor).TrySave(GameSettings.Default), Is.True);
            }

            Assert.That(Directory.GetFiles(root), Has.Length.EqualTo(2), "aucun fichier de plus chez le joueur");
            Assert.That(Directory.GetFiles(root).Select(File.ReadAllText), Is.All.EqualTo("joueur"));
            Assert.That(Directory.GetDirectories(root), Is.EqualTo(new[] { Path.Combine(root, SaveDirectory.EditorFolder) }));
        }

        [Test]
        public void Editeur_PrendLeDossierDemande()
        {
            var requested = Path.Combine(root, "demandé");

            Assert.That(SaveDirectory.Resolve(new[] { SaveDirectory.Argument, requested }, root, true), Is.EqualTo(requested));
        }

        [TestCase("")]
        [TestCase("\\")]
        [TestCase("\\sous-dossier\\..")]
        public void Editeur_RefuseLeDossierDuJoueurMemeDemande(string suffix)
        {
            // Unity donne le dossier du joueur avec des barres obliques.
            var player = root.Replace('\\', '/');

            AssertRefused(true, player, SaveDirectory.Argument, root.ToUpperInvariant() + suffix);
        }

        /// <summary>Un autre accès au dossier du joueur échapperait à l'argument et au sous-dossier de l'éditeur.</summary>
        [Test]
        public void SeulSaveRoot_ConnaitLeDossierDuJoueur()
        {
            var users = Directory.GetFiles(RuntimeFolder(), "*.cs", SearchOption.AllDirectories)
                .Where(file => Regex.IsMatch(File.ReadAllText(file), "persistentDataPath|PlayerPrefs"))
                .Select(Path.GetFileName);

            Assert.That(users, Is.EqualTo(new[] { "SaveRoot.cs" }));
        }

        private static string RuntimeFolder([CallerFilePath] string file = "") =>
            Path.Combine(Path.GetDirectoryName(Path.GetFullPath(file))!, "../../../Runtime");

        private static void AssertRefused(params string[] arguments) => AssertRefused(false, Player, arguments);

        private static void AssertRefused(bool isEditor, string player, params string[] arguments)
        {
            var refusal = Assert.Throws<ArgumentException>(() => SaveDirectory.Resolve(arguments, player, isEditor));
            Assert.That(refusal!.Message, Does.StartWith("Dossier de sauvegarde refusé").And.Contain(SaveDirectory.Argument));
        }
    }
}
