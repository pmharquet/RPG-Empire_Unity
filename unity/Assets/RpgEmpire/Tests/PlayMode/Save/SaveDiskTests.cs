using System;
using System.IO;
using System.Linq;
using System.Text;
using Newtonsoft.Json;
using NUnit.Framework;
using RpgEmpire.Domain.Items;
using RpgEmpire.Domain.Quests;
using RpgEmpire.Domain.Save;
using RpgEmpire.Runtime.Save;

namespace RpgEmpire.Tests.PlayMode.Save
{
    /// <summary>
    /// Sauvegarde sur de vrais fichiers, avec le runtime du jeu : quoi qu'il arrive pendant un enregistrement, la
    /// dernière partie valide se recharge à l'identique.
    /// </summary>
    [Timeout(60000)]
    public sealed class SaveDiskTests
    {
        private const int DiskFull = unchecked((int)0x80070070);

        private static readonly SaveCatalog Catalog = new SaveCatalog(
            new ItemCatalog(new[] { new ItemDefinition("epee-carbone", "Épée", ItemCategory.Weapon, ItemStyle.Sword, 3, 120) }),
            new QuestCatalog(Enumerable.Range(1, 3).Select(id => new QuestDefinition(
                id, "Quête " + id, "", "", false, QuestPlace.Board, QuestPlace.Board,
                QuestObjective.OwnItems("epee-carbone", 5), new QuestReward("epee-carbone", 1)))));

        private string directory = null!;
        private SaveRepository repository = null!;

        private string MainPath => Path.Combine(directory, SaveRepository.FileName);
        private string BackupPath => Path.Combine(directory, SaveRepository.BackupFileName);
        private string TemporaryPath => Path.Combine(directory, SaveRepository.TemporaryFileName);

        [SetUp]
        public void SetUp()
        {
            directory = Path.Combine(Path.GetTempPath(), "rpg-empire-disk-" + Guid.NewGuid().ToString("N"));
            repository = Repository();
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(directory)) Directory.Delete(directory, true);
        }

        [Test]
        public void EnregistrementsSuccessifs_RestituentLaDernierePartieEtGardentLaPrecedente()
        {
            var games = Enumerable.Range(0, 4).Select(index => Game("Partie " + index)).ToArray();
            foreach (var game in games)
            {
                AssertSaved(repository.Save(game));
                AssertLoads(game);
            }

            Assert.That(File.Exists(TemporaryPath), Is.False);
            File.Delete(MainPath);
            AssertLoads(games[2]);
        }

        [Test]
        public void Coupure_PendantLePremierEnregistrement_NEmpechePasDeRecommencer(
            [Values(Cut.BeforeWrite, Cut.EmptyFile, Cut.HalfWritten, Cut.LastByteMissing, Cut.BeforeSwap)] Cut cut)
        {
            CutDuring(cut, Game("Interrompue"));

            Assert.That(repository.Load().Error!.Code, Is.EqualTo(SaveErrorCode.NotFound));
            AssertRecovers();
        }

        [Test]
        public void Coupure_GardeLaDernierePartieValide([Values] Cut cut)
        {
            var valid = Game("Valide");
            var interrupted = Game("Interrompue");
            AssertSaved(repository.Save(Game("Ancienne")));
            AssertSaved(repository.Save(valid));

            CutDuring(cut, interrupted);

            AssertLoads(cut == Cut.AfterSwap ? interrupted : valid);
            AssertRecovers();
        }

        [Test]
        public void DeuxCoupuresDeSuite_GardentLaDernierePartieValide([Values] Cut first, [Values] Cut second)
        {
            var valid = Game("Valide");
            var games = new[] { Game("Interrompue 1"), Game("Interrompue 2") };
            AssertSaved(repository.Save(valid));

            CutDuring(first, games[0]);
            CutDuring(second, games[1]);

            // Un échange coupé en plein milieu rend la partie qu'il remplaçait.
            AssertLoads(second == Cut.AfterSwap ? games[1] : first == Cut.AfterSwap ? games[0] : valid);
            AssertRecovers();
        }

        [Test]
        public void Coupure_SurUnFichierPrincipalTronque_GardeLaCopieDeSecours([Values] Cut cut)
        {
            var backup = Game("Copie de secours");
            var interrupted = Game("Interrompue");
            AssertSaved(repository.Save(backup));
            AssertSaved(repository.Save(Game("Bientôt tronquée")));
            Truncate(MainPath);

            CutDuring(cut, interrupted);

            AssertLoads(cut == Cut.AfterSwap ? interrupted : backup);
            AssertRecovers();
        }

        [Test]
        public void DisquePlein_GardeLaDernierePartieValide()
        {
            var valid = Game("Valide");
            AssertSaved(repository.Save(valid));
            var full = Repository(new FullDisk());

            var result = full.Save(Game("Trop grande"));

            Assert.That(result.Error?.Code, Is.EqualTo(SaveErrorCode.DiskFailure));
            Assert.That(File.Exists(TemporaryPath), Is.False, "le fichier partiel occupe encore le disque");
            AssertLoads(valid);
            AssertRecovers();
        }

        [Test]
        public void FichierPrincipalVerrouille_NEstNiPerduNiRemplaceParUnePartiePlusAncienne(
            [Values(FileShare.None, FileShare.Delete, FileShare.Read, FileShare.ReadWrite)] FileShare share)
        {
            var older = Game("Ancienne");
            var valid = Game("Valide");
            AssertSaved(repository.Save(older));
            AssertSaved(repository.Save(valid));

            using (Lock(MainPath, share))
            {
                AssertBlocked(repository.Save(Game("Refusée")));
                var loaded = repository.Load();
                if ((share & FileShare.Read) != 0)
                {
                    AssertSame(loaded.Data, valid);
                }
                else
                {
                    Assert.That(loaded.Data, Is.Null, "charger la copie ferait écraser la partie la plus récente");
                    AssertUnavailable(loaded.Error);
                }

                Assert.That(repository.HasSave(), Is.True);
                Assert.That(repository.HasBackup(), Is.True);
                AssertSame(repository.LoadBackup().Data, older);
            }

            AssertLoads(valid);
            AssertRecovers();
        }

        [Test]
        public void CopieDeSecoursDemandee_PuisEnregistree_GardeLaPartieLaPlusRecenteEnCopie()
        {
            var older = Game("Ancienne");
            var recent = Game("Récente");
            AssertSaved(repository.Save(older));
            AssertSaved(repository.Save(recent));

            var loaded = repository.LoadBackup();
            Assert.That(loaded.FromBackup, Is.True);
            AssertSaved(repository.Save(loaded.Data!));

            AssertLoads(older);
            AssertSame(repository.LoadBackup().Data, recent);
        }

        [Test]
        public void CopieDeSecoursVerrouillee_NePerdPasLaPartie([Values(FileShare.None, FileShare.Read)] FileShare share)
        {
            var valid = Game("Valide");
            var next = Game("Suivante");
            AssertSaved(repository.Save(Game("Ancienne")));
            AssertSaved(repository.Save(valid));

            bool saved;
            using (Lock(BackupPath, share)) saved = repository.Save(next).Success;

            AssertLoads(saved ? next : valid);
            AssertRecovers();
        }

        [Test]
        public void CopieDeSecoursVerrouillee_AvecFichierPrincipalTronque_SignaleUnRefusTemporaire()
        {
            var backup = Game("Copie de secours");
            AssertSaved(repository.Save(backup));
            AssertSaved(repository.Save(Game("Bientôt tronquée")));
            Truncate(MainPath);

            using (Lock(BackupPath, FileShare.None)) AssertUnavailable(repository.Load().Error);

            AssertLoads(backup);
        }

        [Test]
        public void CopieDeSecoursVerrouillee_AvecSectionAbsente_SignaleUnRefusTemporairePuisResteIntacte()
        {
            var backup = Game("Copie de secours");
            AssertSaved(repository.Save(backup));
            AssertSaved(repository.Save(Game("Bientôt incomplète")));
            File.WriteAllText(MainPath, "{\"version\":1}");

            using (Lock(BackupPath, FileShare.None))
            {
                AssertUnavailable(repository.Load().Error);
                AssertSaved(repository.Save(Game("Nouvelle")));
            }

            AssertSame(repository.LoadBackup().Data, backup);
        }

        [Test]
        public void FichierTemporaireVerrouille_GardeLaDernierePartieValide()
        {
            var valid = Game("Valide");
            AssertSaved(repository.Save(valid));

            using (Lock(TemporaryPath, FileShare.Read)) AssertBlocked(repository.Save(Game("Refusée")));

            AssertLoads(valid);
            AssertRecovers();
        }

        [Test]
        public void FichierTronque_PrendLaCopieDeSecoursPuisSeRepare()
        {
            var backup = Game("Copie de secours");
            AssertSaved(repository.Save(backup));
            AssertSaved(repository.Save(Game("Bientôt tronquée")));
            Truncate(MainPath);

            var loaded = repository.Load();
            Assert.That(loaded.FromBackup, Is.True);
            Assert.That(loaded.Error!.Code, Is.EqualTo(SaveErrorCode.Corrupted));
            AssertSame(loaded.Data, backup);

            var next = Game("Suivante");
            AssertSaved(repository.Save(next));
            AssertLoads(next);
            File.Delete(MainPath);
            AssertLoads(backup);
        }

        [Test]
        public void VersionFuture_EstMiseDeCoteSansRienPerdre()
        {
            var backup = Game("Copie de secours");
            AssertSaved(repository.Save(backup));
            AssertSaved(repository.Save(Game("Version actuelle")));
            var future = File.ReadAllText(MainPath).Replace("\"version\": 1,", "\"version\": 7,");
            File.WriteAllText(MainPath, future, new UTF8Encoding(false));

            var loaded = repository.Load();
            Assert.That(loaded.Data, Is.Null);
            Assert.That(loaded.Error!.Code, Is.EqualTo(SaveErrorCode.FutureVersion));

            var next = Game("Suivante");
            AssertSaved(repository.Save(next));
            AssertLoads(next);
            Assert.That(File.ReadAllText(Path.Combine(directory, "savegame.v7.json")), Is.EqualTo(future));
            File.Delete(MainPath);
            AssertLoads(backup);
        }

        private SaveRepository Repository(ISaveFileSystem? files = null) =>
            new SaveRepository(directory, new SaveValidator(Catalog), files);

        private static SaveData Game(string name)
        {
            var data = NewGame.Create(name, Guid.NewGuid(), new NewGameData(), Catalog);
            data.Position = new SavePosition { X = 101.25f, Line = 0.1f + name.Length };
            data.Health = 37;
            data.Inventory.Add(new SaveItem { ItemId = "epee-carbone", Quantity = 2, Equipped = true });
            data.Quests[2].State = SaveQuestState.Accepted;
            data.Quests[2].Progress = 4;
            data.Herbs.Add(new SaveHerb { HerbId = "herbe-12", RemainingSeconds = 41.7d });
            data.TimeOfDay = 0.73f;
            data.PlayTimeSeconds = 12345.678d;
            return data;
        }

        private void CutDuring(Cut cut, SaveData data)
        {
            var interrupted = Repository(new CutDisk(cut));
            interrupted.Save(data);
        }

        private static FileStream Lock(string path, FileShare share) =>
            new FileStream(path, FileMode.OpenOrCreate, FileAccess.Read, share);

        private static void Truncate(string path)
        {
            using (var stream = new FileStream(path, FileMode.Open)) stream.SetLength(stream.Length / 2);
        }

        private static void AssertSaved(SaveWriteResult result) => Assert.That(result.Error, Is.Null);

        private static void AssertBlocked(SaveWriteResult result) => AssertUnavailable(result.Error);

        // Windows répond « partagé » ou « refusé » selon l'opération.
        private static void AssertUnavailable(SaveError? error) =>
            Assert.That(error?.Code, Is.EqualTo(SaveErrorCode.DiskFailure).Or.EqualTo(SaveErrorCode.AccessDenied));

        private void AssertLoads(SaveData expected)
        {
            var result = Repository().Load();
            Assert.That(result.Warnings, Is.Empty);
            AssertSame(result.Data, expected);
        }

        /// <summary>L'incident passé, le jeu enregistre de nouveau et ne laisse pas de fichier temporaire.</summary>
        private void AssertRecovers()
        {
            var next = Game("Après l'incident");
            AssertSaved(repository.Save(next));
            AssertLoads(next);
            Assert.That(File.Exists(TemporaryPath), Is.False);
        }

        private static void AssertSame(SaveData? actual, SaveData expected) =>
            Assert.That(JsonConvert.SerializeObject(actual), Is.EqualTo(JsonConvert.SerializeObject(expected)));

        /// <summary>Instant où le jeu est tué pendant un enregistrement.</summary>
        public enum Cut
        {
            BeforeWrite,
            EmptyFile,
            HalfWritten,
            LastByteMissing,
            BeforeSwap,

            /// <summary>
            /// État le plus défavorable de ReplaceFile : l'ancien fichier est parti, le nouveau n'a pas pris sa place.
            /// </summary>
            DuringSwap,
            AfterSwap,
        }

        /// <summary>Vrai disque jusqu'à la coupure ; ensuite plus aucune opération n'aboutit, nettoyage compris.</summary>
        private sealed class CutDisk : ISaveFileSystem
        {
            private readonly DiskSaveFileSystem disk = new DiskSaveFileSystem();
            private readonly Cut cut;
            private bool isDead;

            public CutDisk(Cut cut)
            {
                this.cut = cut;
            }

            public bool Exists(string path)
            {
                CheckAlive();
                return disk.Exists(path);
            }

            public byte[] Read(string path)
            {
                CheckAlive();
                return disk.Read(path);
            }

            public void Write(string path, byte[] content)
            {
                CheckAlive();
                if (cut == Cut.BeforeWrite) Die();

                var length = cut switch
                {
                    Cut.EmptyFile => 0,
                    Cut.HalfWritten => content.Length / 2,
                    Cut.LastByteMissing => content.Length - 1,
                    _ => content.Length,
                };
                disk.Write(path, content.Take(length).ToArray());
                if (length < content.Length) Die();
            }

            public void Move(string source, string destination)
            {
                CheckAlive();
                if (cut == Cut.AfterSwap) disk.Move(source, destination);
                Die();
            }

            public void Replace(string source, string destination, string? backup)
            {
                CheckAlive();
                if (cut == Cut.AfterSwap) disk.Replace(source, destination, backup);
                if (cut == Cut.DuringSwap)
                {
                    if (backup != null)
                    {
                        disk.Delete(backup);
                        disk.Move(destination, backup);
                    }
                    else
                    {
                        disk.Delete(destination);
                    }
                }

                Die();
            }

            public void Delete(string path)
            {
                CheckAlive();
                disk.Delete(path);
            }

            public void CreateDirectory(string path)
            {
                CheckAlive();
                disk.CreateDirectory(path);
            }

            private void Die()
            {
                isDead = true;
                CheckAlive();
            }

            private void CheckAlive()
            {
                if (isDead) throw new IOException("Le jeu a été coupé.");
            }
        }

        /// <summary>Le disque se remplit au milieu de l'écriture.</summary>
        private sealed class FullDisk : ISaveFileSystem
        {
            private readonly DiskSaveFileSystem disk = new DiskSaveFileSystem();

            public bool Exists(string path) => disk.Exists(path);

            public byte[] Read(string path) => disk.Read(path);

            public void Write(string path, byte[] content)
            {
                disk.Write(path, content.Take(content.Length / 2).ToArray());
                throw new IOException("Espace insuffisant sur le disque.", DiskFull);
            }

            public void Move(string source, string destination) => disk.Move(source, destination);

            public void Replace(string source, string destination, string? backup) =>
                disk.Replace(source, destination, backup);

            public void Delete(string path) => disk.Delete(path);

            public void CreateDirectory(string path) => disk.CreateDirectory(path);
        }
    }
}
