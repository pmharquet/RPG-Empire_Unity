using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using NUnit.Framework;
using RpgEmpire.Runtime.Save;
using RpgEmpire.Runtime.Settings;

namespace RpgEmpire.Tests.EditMode.Settings
{
    public sealed class SettingsRepositoryTests
    {
        private string _directory;
        private FaultyFiles _files;
        private SettingsRepository _repository;

        private string MainPath => Path.Combine(_directory, SettingsRepository.FileName);

        private string BackupPath => Path.Combine(_directory, SettingsRepository.BackupFileName);

        private string TemporaryPath => Path.Combine(_directory, SettingsRepository.TemporaryFileName);

        private static GameSettings Custom => new GameSettings
        {
            MasterVolume = 70,
            EffectsVolume = 0,
            AmbienceVolume = 100,
            PermanentDay = true,
            ProgressiveText = true,
            Fullscreen = false
        };

        [SetUp]
        public void SetUp()
        {
            _directory = Path.Combine(Path.GetTempPath(), "rpg-empire-settings-" + Guid.NewGuid().ToString("N"));
            _files = new FaultyFiles();
            _repository = new SettingsRepository(_directory, _files);
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(_directory))
            {
                Directory.Delete(_directory, true);
            }
        }

        [Test]
        public void WithoutFile_LoadsDefaults()
        {
            Assert.That(_repository.Load(), Is.EqualTo(GameSettings.Default));
            Assert.That(Directory.Exists(_directory), Is.False);
        }

        [Test]
        public void RoundTrip_KeepsEverySetting()
        {
            Assert.That(_repository.TrySave(Custom), Is.True);
            Assert.That(_repository.Load(), Is.EqualTo(Custom));
            Assert.That(File.Exists(TemporaryPath), Is.False);
        }

        [Test]
        public void SettingsNeverTouchTheSaveFiles()
        {
            Directory.CreateDirectory(_directory);
            var save = Path.Combine(_directory, SaveRepository.FileName);
            File.WriteAllText(save, "partie");

            _repository.TrySave(Custom);
            _repository.TrySave(GameSettings.Default);

            Assert.That(File.ReadAllText(save), Is.EqualTo("partie"));
            Assert.That(
                Directory.GetFiles(_directory).Select(Path.GetFileName),
                Is.EquivalentTo(new[]
                {
                    SaveRepository.FileName, SettingsRepository.FileName, SettingsRepository.BackupFileName
                }));
        }

        [Test]
        public void MissingValues_TakeTheirDefault_WithoutLosingTheOthers()
        {
            WriteMain("{ \"masterVolume\": 30, \"permanentDay\": true }");

            var expected = GameSettings.Default;
            expected.MasterVolume = 30;
            expected.PermanentDay = true;
            Assert.That(_repository.Load(), Is.EqualTo(expected));
        }

        [TestCase("\"fort\"")]
        [TestCase("null")]
        [TestCase("true")]
        [TestCase("[50]")]
        [TestCase("{}")]
        [TestCase("50.5")]
        [TestCase("NaN")]
        [TestCase("-1")]
        [TestCase("101")]
        [TestCase("4294967346")]
        [TestCase("99999999999999999999999999")]
        public void WrongVolume_TakesItsDefault(string value)
        {
            WriteMain($"{{ \"masterVolume\": {value}, \"effectsVolume\": 40 }}");
            var settings = _repository.Load();
            Assert.That(settings.MasterVolume, Is.EqualTo(GameSettings.Default.MasterVolume));
            Assert.That(settings.EffectsVolume, Is.EqualTo(40));
        }

        [TestCase("1")]
        [TestCase("\"true\"")]
        [TestCase("null")]
        public void WrongFlag_TakesItsDefault(string value)
        {
            WriteMain($"{{ \"progressiveText\": {value}, \"fullscreen\": false }}");
            var settings = _repository.Load();
            Assert.That(settings.ProgressiveText, Is.False);
            Assert.That(settings.Fullscreen, Is.False);
        }

        [TestCase("")]
        [TestCase("[]")]
        [TestCase("null")]
        [TestCase("n'importe quoi")]
        public void UnreadableFile_WithoutBackup_LoadsDefaults(string content)
        {
            WriteMain(content);
            Assert.That(_repository.Load(), Is.EqualTo(GameSettings.Default));
        }

        [Test]
        public void EveryTruncation_FallsBackToTheBackup()
        {
            var older = Custom;
            older.MasterVolume = 10;
            _repository.TrySave(older);
            _repository.TrySave(Custom);
            var content = File.ReadAllBytes(MainPath);

            for (var length = 0; length < content.Length; length++)
            {
                File.WriteAllBytes(MainPath, content.Take(length).ToArray());
                Assert.That(_repository.Load(), Is.EqualTo(older), $"longueur {length}");
            }
        }

        [Test]
        public void DamagedMain_DoesNotReplaceAGoodBackup()
        {
            var older = Custom;
            older.MasterVolume = 10;
            _repository.TrySave(older);
            _repository.TrySave(Custom);
            WriteMain("{ \"masterVol");

            Assert.That(_repository.TrySave(GameSettings.Default), Is.True);

            Assert.That(_repository.Load(), Is.EqualTo(GameSettings.Default));
            File.Delete(MainPath);
            Assert.That(_repository.Load(), Is.EqualTo(older));
        }

        [TestCase(nameof(ISaveFileSystem.CreateDirectory))]
        [TestCase(nameof(ISaveFileSystem.Write))]
        [TestCase(nameof(ISaveFileSystem.Replace))]
        public void FailedSave_ReturnsFalse_AndKeepsThePreviousSettings(string operation)
        {
            _repository.TrySave(Custom);
            _files.FailingOperation = operation;

            Assert.That(_repository.TrySave(GameSettings.Default), Is.False);

            _files.FailingOperation = null;
            Assert.That(_repository.Load(), Is.EqualTo(Custom));
            Assert.That(File.Exists(TemporaryPath), Is.False);
        }

        [Test]
        public void FailedFirstSave_LeavesNothingBehind()
        {
            _files.FailingOperation = nameof(ISaveFileSystem.Move);
            Assert.That(_repository.TrySave(Custom), Is.False);
            Assert.That(Directory.GetFiles(_directory), Is.Empty);
        }

        [Test]
        public void UnreadableDisk_LoadsDefaults()
        {
            _repository.TrySave(Custom);
            _files.FailingOperation = nameof(ISaveFileSystem.Read);
            Assert.That(_repository.Load(), Is.EqualTo(GameSettings.Default));
        }

        [Test]
        public void Format_DoesNotDependOnTheCulture()
        {
            var culture = Thread.CurrentThread.CurrentCulture;
            try
            {
                Thread.CurrentThread.CurrentCulture = new CultureInfo("ar-SA");
                _repository.TrySave(Custom);
                Assert.That(File.ReadAllText(MainPath), Does.Contain("\"masterVolume\": 70"));
                Assert.That(_repository.Load(), Is.EqualTo(Custom));
            }
            finally
            {
                Thread.CurrentThread.CurrentCulture = culture;
            }
        }

        private void WriteMain(string content)
        {
            Directory.CreateDirectory(_directory);
            File.WriteAllText(MainPath, content, new UTF8Encoding(false));
        }

        private sealed class FaultyFiles : ISaveFileSystem
        {
            private readonly DiskSaveFileSystem _disk = new DiskSaveFileSystem();

            public string FailingOperation { get; set; }

            public bool Exists(string path) => _disk.Exists(path);

            public byte[] Read(string path)
            {
                FailIf(nameof(Read));
                return _disk.Read(path);
            }

            public void Write(string path, byte[] content)
            {
                if (FailingOperation == nameof(Write))
                {
                    // Disque plein : une partie du fichier est déjà écrite.
                    _disk.Write(path, content.Take(content.Length / 2).ToArray());
                }

                FailIf(nameof(Write));
                _disk.Write(path, content);
            }

            public void Move(string source, string destination)
            {
                FailIf(nameof(Move));
                _disk.Move(source, destination);
            }

            public void Replace(string source, string destination, string backup)
            {
                FailIf(nameof(Replace));
                _disk.Replace(source, destination, backup);
            }

            public void Delete(string path) => _disk.Delete(path);

            public void CreateDirectory(string path)
            {
                FailIf(nameof(CreateDirectory));
                _disk.CreateDirectory(path);
            }

            private void FailIf(string operation)
            {
                if (FailingOperation == operation)
                {
                    throw new IOException(operation);
                }
            }
        }
    }
}
