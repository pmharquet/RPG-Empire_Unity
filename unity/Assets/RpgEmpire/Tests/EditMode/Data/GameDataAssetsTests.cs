using System.Reflection;
using NUnit.Framework;
using RpgEmpire.Runtime.Data;
using UnityEngine;

namespace RpgEmpire.Tests.EditMode.Data
{
    public sealed class GameDataAssetsTests
    {
        [Test]
        public void Read_ChaqueFichierVaASaSource()
        {
            var assets = new GameDataAssets();
            PropertyInfo[] sources = typeof(GameDataSources).GetProperties();
            foreach (PropertyInfo source in sources)
            {
                FieldOf(source).SetValue(assets, new TextAsset(source.Name));
            }

            GameDataSources read = assets.Read();
            foreach (PropertyInfo source in sources)
            {
                Assert.That(source.GetValue(read), Is.EqualTo(source.Name));
            }
        }

        [Test]
        public void Read_FichiersAbsents_TousSignalesParLeChargement()
        {
            GameDataSources read = new GameDataAssets().Read();
            Assert.That(Assert.Throws<GameDataException>(() => GameDatabase.Load(read))!.Errors.Count, Is.EqualTo(9));
        }

        private static FieldInfo FieldOf(PropertyInfo source)
        {
            string name = "_" + char.ToLowerInvariant(source.Name[0]) + source.Name.Substring(1);
            FieldInfo? field = typeof(GameDataAssets).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null, name);
            return field!;
        }
    }
}
