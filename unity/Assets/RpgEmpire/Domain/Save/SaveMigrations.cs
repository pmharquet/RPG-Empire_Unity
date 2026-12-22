using System;
using System.Collections.Generic;

namespace RpgEmpire.Domain.Save
{
    /// <summary>
    /// Passage d'une version du format à la suivante. Le document est l'arbre JSON brut, clés en camelCase :
    /// objets en <c>Dictionary&lt;string, object?&gt;</c>, tableaux en <c>List&lt;object?&gt;</c>, entiers en
    /// <c>long</c>, décimaux en <c>double</c>, chaînes, booléens et null.
    /// </summary>
    public interface ISaveMigration
    {
        /// <summary>Version lue ; la migration produit la version suivante.</summary>
        int FromVersion { get; }

        void Apply(IDictionary<string, object?> document);
    }

    /// <summary>Suite continue de migrations jusqu'à la version visée.</summary>
    public sealed class SaveMigrationChain
    {
        public const string VersionKey = "version";

        private readonly SortedDictionary<int, ISaveMigration> steps = new SortedDictionary<int, ISaveMigration>();

        public SaveMigrationChain(int targetVersion, IEnumerable<ISaveMigration> migrations)
        {
            if (migrations == null) throw new ArgumentNullException(nameof(migrations));

            TargetVersion = targetVersion;
            foreach (var migration in migrations) steps.Add(migration.FromVersion, migration);

            var expected = targetVersion - steps.Count;
            foreach (var version in steps.Keys)
            {
                if (version != expected)
                {
                    throw new ArgumentException("Migration manquante ou superflue : " + version, nameof(migrations));
                }

                expected++;
            }

            OldestVersion = targetVersion - steps.Count;
        }

        /// <summary>Chaîne du jeu. La version 1 est la première : aucune migration pour l'instant.</summary>
        public static SaveMigrationChain Default { get; } =
            new SaveMigrationChain(SaveData.CurrentVersion, Array.Empty<ISaveMigration>());

        public int TargetVersion { get; }

        public int OldestVersion { get; }

        /// <summary>Applique dans l'ordre les migrations nécessaires et met à jour le numéro de version.</summary>
        public void Migrate(IDictionary<string, object?> document, int fromVersion)
        {
            if (document == null) throw new ArgumentNullException(nameof(document));
            if (fromVersion < OldestVersion || fromVersion > TargetVersion)
            {
                throw new ArgumentOutOfRangeException(nameof(fromVersion));
            }

            for (var version = fromVersion; version < TargetVersion; version++)
            {
                steps[version].Apply(document);
                document[VersionKey] = (long)(version + 1);
            }
        }
    }
}
