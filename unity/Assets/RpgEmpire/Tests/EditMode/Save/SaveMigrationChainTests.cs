using System;
using System.Collections.Generic;
using NUnit.Framework;
using RpgEmpire.Domain.Save;

namespace RpgEmpire.Tests.EditMode.Save
{
    public sealed class SaveMigrationChainTests
    {
        [Test]
        public void Migrate_AppliqueLesEtapesDansLOrdre()
        {
            var chain = new SaveMigrationChain(4, new[] { Step(3), Step(1), Step(2) });
            var document = new Dictionary<string, object?> { { "version", 2L }, { "trace", "" } };

            chain.Migrate(document, 2);

            Assert.That(chain.OldestVersion, Is.EqualTo(1));
            Assert.That(document["trace"], Is.EqualTo("23"));
            Assert.That(document["version"], Is.EqualTo(4L));
        }

        [Test]
        public void Constructeur_RefuseUneChaineTrouee()
        {
            Assert.Throws<ArgumentException>(() => new SaveMigrationChain(4, new[] { Step(1), Step(3) }));
        }

        [Test]
        public void Default_ViseLaVersionCourante()
        {
            Assert.That(SaveMigrationChain.Default.TargetVersion, Is.EqualTo(SaveData.CurrentVersion));
            Assert.That(SaveMigrationChain.Default.OldestVersion, Is.EqualTo(1));
        }

        private static ISaveMigration Step(int from) =>
            new DelegateMigration(from, document => document["trace"] = (string?)document["trace"] + from);
    }

    internal sealed class DelegateMigration : ISaveMigration
    {
        private readonly Action<IDictionary<string, object?>> apply;

        public DelegateMigration(int fromVersion, Action<IDictionary<string, object?>> apply)
        {
            FromVersion = fromVersion;
            this.apply = apply;
        }

        public int FromVersion { get; }

        public void Apply(IDictionary<string, object?> document) => apply(document);
    }
}
