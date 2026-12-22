using System;
using System.IO;
using NUnit.Framework;

namespace RpgEmpire.Tests.PlayMode.Journeys
{
    public sealed class SaveSandboxTests
    {
        private string _root = null!;
        private string _player = null!;

        [SetUp]
        public void SetUp()
        {
            _root = Path.Combine(Path.GetTempPath(), "rpg-empire-" + Guid.NewGuid().ToString("N"));
            _player = Path.Combine(_root, "Joueur");
            Directory.CreateDirectory(_player);
        }

        [TearDown]
        public void TearDown()
        {
            Directory.Delete(_root, true);
        }

        [Test]
        public void WithoutArgument_IsRefused()
        {
            Assert.That(SaveSandbox.IsSafe(new[] { "Unity.exe", "-batchmode" }, _player), Is.False);
        }

        [Test]
        public void PlayerDirectory_IsRefusedHoweverItIsWritten()
        {
            foreach (string path in new[]
            {
                _player, _player + "/", _player.ToUpperInvariant(), _player.Replace('\\', '/'),
                Path.Combine(_player, "essai"), Path.Combine(_root, "Autre", "..", "Joueur")
            })
            {
                Assert.That(SaveSandbox.IsSafe(new[] { "-rpgSaveDir", path }, _player), Is.False, path);
            }
        }

        [TestCase("Essai")]
        [TestCase("Joueur2")]
        public void OtherDirectory_IsAccepted(string name)
        {
            Assert.That(SaveSandbox.IsSafe(new[] { "-rpgSaveDir", Path.Combine(_root, name) }, _player), Is.True);
        }

        [Test]
        public void MisspelledArgument_IsRefusedLikeInTheGame()
        {
            Assert.That(
                () => SaveSandbox.IsSafe(new[] { "-rpgSaveDir=" + _root }, _player), Throws.InstanceOf<ArgumentException>());
        }
    }
}
