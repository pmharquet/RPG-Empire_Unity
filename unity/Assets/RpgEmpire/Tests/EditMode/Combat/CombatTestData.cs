using System.IO;
using System.Runtime.CompilerServices;
using Newtonsoft.Json;
using RpgEmpire.Domain.Combat;

namespace RpgEmpire.Tests.EditMode.Combat
{
    internal static class CombatTestData
    {
        public const float Tolerance = 1e-4f;

        public static WeaponsData LoadData([CallerFilePath] string source = "")
        {
            var path = Path.Combine(Path.GetDirectoryName(source)!, "..", "..", "..", "Data", "weapons.json");
            return JsonConvert.DeserializeObject<WeaponsData>(File.ReadAllText(path))!;
        }

        public static CombatCatalog LoadCatalog() => new CombatCatalog(LoadData());
    }
}
