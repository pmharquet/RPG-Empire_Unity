using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using NUnit.Framework;
using RpgEmpire.Domain.Save;
using RpgEmpire.Runtime.Save;

namespace RpgEmpire.Tests.EditMode.Save
{
    public sealed class SaveRepositoryTests
    {
        private string directory = null!;
        private SaveRepository repository = null!;

        private string MainPath => Path.Combine(directory, SaveRepository.FileName);
        private string BackupPath => Path.Combine(directory, SaveRepository.BackupFileName);
        private string TemporaryPath => Path.Combine(directory, SaveRepository.TemporaryFileName);

        [SetUp]
        public void SetUp()
        {
            directory = Path.Combine(Path.GetTempPath(), "rpg-empire-save-" + Guid.NewGuid().ToString("N"));
            repository = SaveRepositoryTestData.Repository(directory);
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(directory)) Directory.Delete(directory, true);
        }

        /// <summary>
        /// Un joueur collé à un mur en est à moins de 0,001 px : le moindre arrondi le mettrait dedans.
        /// </summary>
        [Test]
        public void Position_EstRelueAuBitPres()
        {
            var memory = SaveRepositoryTestData.Repository(directory, new MemoryFileSystem());
            var random = new Random(1);
            var data = Game("Aria");
            for (var i = 0; i < 500; i++)
            {
                var x = (float)(random.NextDouble() * 200d);
                var line = BitConverter.Int32BitsToSingle(BitConverter.SingleToInt32Bits(random.Next(1, 200)) + random.Next(-40, 40));
                data.Position = new SavePosition { X = x, Line = line };

                Assert.That(memory.Save(data).Success, Is.True);
                var read = memory.Load().Data!.Position;

                if (BitConverter.SingleToInt32Bits(read.X) != BitConverter.SingleToInt32Bits(x)
                    || BitConverter.SingleToInt32Bits(read.Line) != BitConverter.SingleToInt32Bits(line))
                {
                    Assert.Fail($"({x:R}, {line:R}) relu ({read.X:R}, {read.Line:R})");
                }
            }
        }

        [Test]
        public void AllerRetour_RestitueToutLEtat()
        {
            var data = Game("Éloïse \"la Brave\"");
            data.Position = new SavePosition { X = 12.34567f, Line = 199.9f };
            data.Facing = SaveFacing.Left;
            data.Health = 37;
            data.WeaponSet = 3;
            data.Inventory.Add(new SaveItem { ItemId = "epee-carbone", Quantity = 2, Equipped = true });
            data.Quests[2].State = SaveQuestState.Accepted;
            data.Quests[2].Progress = 4;
            data.Quests[2].TimesTurnedIn = 6;
            data.Herbs.Add(new SaveHerb { HerbId = "herbe-1", RemainingSeconds = 73.25 });
            data.TimeOfDay = 0.8125f;
            data.PlayTimeSeconds = 12345.678;

            Assert.That(repository.HasSave(), Is.False);
            Assert.That(repository.Save(data).Success, Is.True);
            Assert.That(repository.HasSave(), Is.True);
            var result = repository.Load();

            Assert.That(result.Success, Is.True);
            Assert.That(result.Error, Is.Null);
            Assert.That(result.FromBackup, Is.False);
            Assert.That(result.Warnings, Is.Empty);
            Assert.That(Describe(result.Data!), Is.EqualTo(Describe(data)));
            Assert.That(File.Exists(TemporaryPath), Is.False);
        }

        [Test]
        public void AllerRetour_NeDependPasDeLaCulture()
        {
            var culture = Thread.CurrentThread.CurrentCulture;
            try
            {
                Thread.CurrentThread.CurrentCulture = new CultureInfo("fr-FR");
                var data = Game("Aria");
                data.PlayTimeSeconds = 1.5;
                repository.Save(data);

                Assert.That(File.ReadAllText(MainPath), Does.Contain("\"playTimeSeconds\": 1.5"));
                Assert.That(repository.Load().Data!.PlayTimeSeconds, Is.EqualTo(1.5));
            }
            finally
            {
                Thread.CurrentThread.CurrentCulture = culture;
            }
        }

        [Test]
        public void Load_SansFichier_RendNotFound()
        {
            var result = repository.Load();

            Assert.That(result.Success, Is.False);
            Assert.That(result.Error!.Code, Is.EqualTo(SaveErrorCode.NotFound));
        }

        [Test]
        public void Load_FichierTronque_PrendLaCopieDeSecours()
        {
            repository.Save(Game("Ancienne"));
            repository.Save(Game("Recente"));
            var content = File.ReadAllBytes(MainPath);
            File.WriteAllBytes(MainPath, content.Take(content.Length / 2).ToArray());

            var result = repository.Load();

            Assert.That(result.Success, Is.True);
            Assert.That(result.FromBackup, Is.True);
            Assert.That(result.Error!.Code, Is.EqualTo(SaveErrorCode.Corrupted));
            Assert.That(result.Data!.PlayerName, Is.EqualTo("Ancienne"));
        }

        [Test]
        public void Load_ToutesLesTroncatures_RendentCorrupted()
        {
            repository.Save(Game("Aria"));
            var content = File.ReadAllBytes(MainPath);

            for (var length = 0; length < content.Length; length += 7)
            {
                File.WriteAllBytes(MainPath, content.Take(length).ToArray());
                Assert.That(repository.Load().Error?.Code, Is.EqualTo(SaveErrorCode.Corrupted), "longueur " + length);
            }
        }

        [TestCase("n'importe quoi")]
        [TestCase("null")]
        [TestCase("[]")]
        [TestCase("{}")]
        [TestCase("{\"version\":\"un\"}")]
        [TestCase("{\"version\":99999999999999999999999}")]
        [TestCase("{\"version\":1,\"health\":\"beaucoup\"}")]
        [TestCase("{\"version\":1,\"health\":1e400}")]
        [TestCase("{\"version\":1,\"inventory\":3}")]
        [TestCase("{\"version\":1} {\"version\":1}")]
        public void Load_FichierCorrompu_RendCorrupted(string content)
        {
            Write(MainPath, content);

            var result = repository.Load();

            Assert.That(result.Success, Is.False);
            Assert.That(result.Error!.Code, Is.EqualTo(SaveErrorCode.Corrupted));
        }

        [Test]
        public void Load_OctetsInvalides_RendCorrupted()
        {
            Directory.CreateDirectory(directory);
            File.WriteAllBytes(MainPath, new byte[] { 0x7B, 0x22, 0xFF, 0xFE, 0x00, 0x22, 0x7D });

            Assert.That(repository.Load().Error!.Code, Is.EqualTo(SaveErrorCode.Corrupted));
        }

        [Test]
        public void Load_ValeursAberrantes_RepareAvecAvertissements()
        {
            Write(MainPath, "{\"version\":1,\"playerName\":\"Aria\",\"health\":-3,\"maxHealth\":100," +
                "\"inventory\":[{\"itemId\":\"inconnu\",\"quantity\":1},{\"itemId\":\"potion\",\"quantity\":2}]}");

            var result = repository.Load();

            Assert.That(result.Success, Is.True);
            Assert.That(result.Data!.PlayerName, Is.EqualTo("Aria"));
            Assert.That(result.Data!.Health, Is.EqualTo(100));
            Assert.That(result.Data!.Inventory.Single().ItemId, Is.EqualTo("potion"));
            Assert.That(result.Warnings.Any(warning => warning.Code == SaveWarningCode.UnknownIdIgnored), Is.True);
        }

        [Test]
        public void Load_VersionFuture_NePrendPasLaCopieDeSecours()
        {
            repository.Save(Game("Ancienne"));
            repository.Save(Game("Ancienne"));
            Write(MainPath, "{\"version\":99}");

            var result = repository.Load();

            Assert.That(result.Success, Is.False);
            Assert.That(result.Error!.Code, Is.EqualTo(SaveErrorCode.FutureVersion));
        }

        [Test]
        public void Save_SurVersionFuture_LaMetDeCote()
        {
            Write(MainPath, "{\"version\":99}");

            Assert.That(repository.Save(Game("Aria")).Success, Is.True);

            Assert.That(repository.Load().Data!.PlayerName, Is.EqualTo("Aria"));
            Assert.That(File.ReadAllText(Path.Combine(directory, "savegame.v99.json")), Is.EqualTo("{\"version\":99}"));
        }

        [Test]
        public void Load_VersionTropAncienne_RendUnsupportedVersion()
        {
            Write(MainPath, "{\"version\":0}");

            Assert.That(repository.Load().Error!.Code, Is.EqualTo(SaveErrorCode.UnsupportedVersion));
        }

        [Test]
        public void Load_AncienneVersion_AppliqueLesMigrations()
        {
            Write(MainPath, "{\"version\":-1,\"nom\":\"Aria\",\"inventory\":[{\"itemId\":\"soin\",\"quantity\":2}]}");
            var chain = new SaveMigrationChain(1, new ISaveMigration[]
            {
                new DelegateMigration(-1, document =>
                {
                    document["playerName"] = document["nom"];
                    document.Remove("nom");
                }),
                new DelegateMigration(0, document =>
                {
                    var item = (IDictionary<string, object?>)((List<object?>)document["inventory"]!)[0]!;
                    item["itemId"] = "potion";
                    item["quantity"] = (long)item["quantity"]! + 1L;
                }),
            });

            var result = SaveRepositoryTestData.Repository(directory, null, chain).Load();

            Assert.That(result.Success, Is.True);
            Assert.That(result.Data!.PlayerName, Is.EqualTo("Aria"));
            Assert.That(result.Data!.Inventory.Single().ItemId, Is.EqualTo("potion"));
            Assert.That(result.Data!.Inventory.Single().Quantity, Is.EqualTo(3));
        }

        [Test]
        public void Load_MigrationEnEchec_RendMigrationFailed()
        {
            Write(MainPath, "{\"version\":0}");
            var chain = new SaveMigrationChain(1, new[]
            {
                new DelegateMigration(0, document => throw new InvalidOperationException()),
            });

            var result = SaveRepositoryTestData.Repository(directory, null, chain).Load();

            Assert.That(result.Error!.Code, Is.EqualTo(SaveErrorCode.MigrationFailed));
        }

        [Test]
        public void Load_FichierPrincipalDisparu_PrendLaCopieDeSecours()
        {
            repository.Save(Game("Ancienne"));
            repository.Save(Game("Recente"));
            File.Delete(MainPath);

            Assert.That(repository.HasSave(), Is.True);
            var result = repository.Load();

            Assert.That(result.FromBackup, Is.True);
            Assert.That(result.Data!.PlayerName, Is.EqualTo("Ancienne"));
        }

        [Test]
        public void Save_SurFichierCorrompu_PreserveLaCopieDeSecours()
        {
            repository.Save(Game("Ancienne"));
            repository.Save(Game("Recente"));
            Write(MainPath, "{");

            Assert.That(repository.Save(Game("Nouvelle")).Success, Is.True);

            Assert.That(repository.Load().Data!.PlayerName, Is.EqualTo("Nouvelle"));
            Assert.That(File.ReadAllText(BackupPath), Does.Contain("Ancienne"));
        }

        [TestCase("{\"version\":1}")]
        [TestCase("{\"version\":1,\"inventory\":[]}")]
        [TestCase("{\"version\":1,\"quests\":[]}")]
        [TestCase("{\"version\":1,\"inventory\":null,\"quests\":[]}")]
        public void SectionAbsente_PrendLaCopieComplete_PuisLaPreserve(string content)
        {
            repository.Save(Game("Ancienne"));
            repository.Save(Game("Recente"));
            Write(MainPath, content);

            var result = repository.Load();

            Assert.That(result.FromBackup, Is.True);
            Assert.That(result.Error!.Code, Is.EqualTo(SaveErrorCode.Corrupted));
            Assert.That(result.Data!.PlayerName, Is.EqualTo("Ancienne"));

            Assert.That(repository.Save(Game("Nouvelle")).Success, Is.True);

            Assert.That(repository.Load().Data!.PlayerName, Is.EqualTo("Nouvelle"));
            Assert.That(repository.LoadBackup().Data!.PlayerName, Is.EqualTo("Ancienne"));
        }

        [TestCase(null)]
        [TestCase("{")]
        [TestCase("{\"version\":1,\"playerName\":\"Copie\",\"inventory\":[]}")]
        public void SectionAbsente_SansCopieComplete_EstRepareePuisGardeeEnCopie(string? backup)
        {
            const string content = "{\"version\":1,\"playerName\":\"Aria\",\"quests\":[]}";
            Write(MainPath, content);
            if (backup != null) Write(BackupPath, backup);

            var result = repository.Load();

            Assert.That(result.FromBackup, Is.False);
            Assert.That(result.Error, Is.Null);
            Assert.That(result.Data!.PlayerName, Is.EqualTo("Aria"));
            Assert.That(result.Warnings, Is.Not.Empty);

            Assert.That(repository.Save(result.Data!).Success, Is.True);

            Assert.That(File.ReadAllText(BackupPath), Is.EqualTo(content));
        }

        [Test]
        public void SectionAbsente_CopieDUneVersionFuture_EstRepareeSansToucherLaCopie()
        {
            const string future = "{\"version\":99}";
            Write(MainPath, "{\"version\":1,\"playerName\":\"Aria\"}");
            Write(BackupPath, future);

            Assert.That(repository.Load().Data!.PlayerName, Is.EqualTo("Aria"));
            Assert.That(repository.Save(Game("Nouvelle")).Success, Is.True);

            Assert.That(File.ReadAllText(BackupPath), Is.EqualTo(future));
        }

        [Test]
        public void Save_SansEtat_RendInvalidState()
        {
            Assert.That(repository.Save(null!).Error!.Code, Is.EqualTo(SaveErrorCode.InvalidState));
            Assert.That(Directory.Exists(directory), Is.False);
        }

        [TestCase("CreateDirectory")]
        [TestCase("Write")]
        [TestCase("Replace")]
        public void Save_DisqueEnErreur_GardeLaSauvegardePrecedente(string operation)
        {
            repository.Save(Game("Ancienne"));
            var faulty = SaveRepositoryTestData.Repository(directory, new FaultyFileSystem(operation, new IOException("disque plein")));

            var result = faulty.Save(Game("Recente"));

            Assert.That(result.Success, Is.False);
            Assert.That(result.Error!.Code, Is.EqualTo(SaveErrorCode.DiskFailure));
            Assert.That(result.Error!.Cause, Is.TypeOf<IOException>());
            Assert.That(repository.Load().Data!.PlayerName, Is.EqualTo("Ancienne"));
            Assert.That(File.Exists(TemporaryPath), Is.False);
        }

        [Test]
        public void Save_PremierDeplacementEnErreur_RendDiskFailure()
        {
            var faulty = SaveRepositoryTestData.Repository(directory, new FaultyFileSystem("Move", new IOException()));

            Assert.That(faulty.Save(Game("Aria")).Error!.Code, Is.EqualTo(SaveErrorCode.DiskFailure));
            Assert.That(repository.HasSave(), Is.False);
        }

        [Test]
        public void AccesRefuse_RendAccessDenied()
        {
            repository.Save(Game("Aria"));
            var denied = new UnauthorizedAccessException();

            Assert.That(
                SaveRepositoryTestData.Repository(directory, new FaultyFileSystem("Write", denied)).Save(Game("Bran")).Error!.Code,
                Is.EqualTo(SaveErrorCode.AccessDenied));
            Assert.That(
                SaveRepositoryTestData.Repository(directory, new FaultyFileSystem("Read", denied)).Load().Error!.Code,
                Is.EqualTo(SaveErrorCode.AccessDenied));
        }

        [Test]
        public void DisqueAbsent_NeLeveJamaisDException()
        {
            var faulty = SaveRepositoryTestData.Repository(directory, new FaultyFileSystem("*", new IOException()));

            Assert.That(faulty.HasSave(), Is.False);
            Assert.That(faulty.Load().Error!.Code, Is.EqualTo(SaveErrorCode.DiskFailure));
            Assert.That(faulty.Save(Game("Aria")).Error!.Code, Is.EqualTo(SaveErrorCode.DiskFailure));
        }

        [Test]
        public void DossierImpossible_RendUneErreur()
        {
            Directory.CreateDirectory(directory);
            var file = Path.Combine(directory, "fichier");
            File.WriteAllText(file, "x");
            var blocked = SaveRepositoryTestData.Repository(Path.Combine(file, "sous-dossier"));

            Assert.That(blocked.Save(Game("Aria")).Error!.Code, Is.EqualTo(SaveErrorCode.DiskFailure));
            Assert.That(blocked.Load().Error!.Code, Is.EqualTo(SaveErrorCode.NotFound));
        }

        private static SaveData Game(string name) =>
            NewGame.Create(name, Guid.NewGuid(), NewGameTestData.Create(), NewGameTestData.Catalog);

        private void Write(string path, string content)
        {
            Directory.CreateDirectory(directory);
            File.WriteAllText(path, content, new UTF8Encoding(false));
        }

        private static string Describe(SaveData data) => string.Join("|", new object[]
        {
            data.Version, data.PlayerId, data.PlayerName, data.Position.X, data.Position.Line, data.Facing,
            data.Health, data.MaxHealth, data.WeaponSet, data.TimeOfDay, data.PlayTimeSeconds,
            string.Join(",", data.Inventory.Select(item => item.ItemId + ":" + item.Quantity + ":" + item.Equipped)),
            string.Join(",", data.Quests.Select(quest => quest.QuestId + ":" + quest.State + ":" + quest.Progress + ":" + quest.TimesTurnedIn)),
            string.Join(",", data.Herbs.Select(herb => herb.HerbId + ":" + herb.RemainingSeconds)),
        });

        private sealed class MemoryFileSystem : ISaveFileSystem
        {
            private readonly Dictionary<string, byte[]> files = new Dictionary<string, byte[]>();

            public bool Exists(string path) => files.ContainsKey(path);

            public byte[] Read(string path) => files.TryGetValue(path, out var content) ? content : throw new FileNotFoundException(path);

            public void Write(string path, byte[] content) => files[path] = content;

            public void Move(string source, string destination)
            {
                files.Add(destination, files[source]);
                files.Remove(source);
            }

            public void Replace(string source, string destination, string? backup)
            {
                if (backup != null) files[backup] = files[destination];
                files[destination] = files[source];
                files.Remove(source);
            }

            public void Delete(string path) => files.Remove(path);

            public void CreateDirectory(string path)
            {
            }
        }

        private sealed class FaultyFileSystem : ISaveFileSystem
        {
            private readonly DiskSaveFileSystem disk = new DiskSaveFileSystem();
            private readonly string failing;
            private readonly Exception exception;

            public FaultyFileSystem(string failing, Exception exception)
            {
                this.failing = failing;
                this.exception = exception;
            }

            public bool Exists(string path)
            {
                Check(nameof(Exists));
                return disk.Exists(path);
            }

            public byte[] Read(string path)
            {
                Check(nameof(Read));
                return disk.Read(path);
            }

            public void Write(string path, byte[] content)
            {
                if (failing == nameof(Write)) disk.Write(path, content.Take(content.Length / 2).ToArray());
                Check(nameof(Write));
                disk.Write(path, content);
            }

            public void Move(string source, string destination)
            {
                Check(nameof(Move));
                disk.Move(source, destination);
            }

            public void Replace(string source, string destination, string? backup)
            {
                Check(nameof(Replace));
                disk.Replace(source, destination, backup);
            }

            public void Delete(string path)
            {
                Check(nameof(Delete));
                disk.Delete(path);
            }

            public void CreateDirectory(string path)
            {
                Check(nameof(CreateDirectory));
                disk.CreateDirectory(path);
            }

            private void Check(string operation)
            {
                if (failing == "*" || failing == operation) throw exception;
            }
        }
    }
}
