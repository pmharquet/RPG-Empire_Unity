using RpgEmpire.Domain.Save;
using RpgEmpire.Runtime.Save;

namespace RpgEmpire.Tests.EditMode.Save
{
    /// <summary>À part de <see cref="NewGameTestData"/>, qui sert aussi aux tests sans <c>Runtime</c>.</summary>
    internal static class SaveRepositoryTestData
    {
        public static SaveRepository Repository(
            string directory, ISaveFileSystem? files = null, SaveMigrationChain? migrations = null) =>
            new SaveRepository(directory, new SaveValidator(NewGameTestData.Catalog), files, migrations);
    }
}
