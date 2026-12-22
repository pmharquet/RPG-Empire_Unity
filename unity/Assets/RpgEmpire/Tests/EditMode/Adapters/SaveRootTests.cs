using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using RpgEmpire.Domain.Session;
using RpgEmpire.Runtime.App;
using RpgEmpire.Runtime.Interaction;
using UnityEngine;
using Object = UnityEngine.Object;

namespace RpgEmpire.Tests.EditMode.Adapters
{
    public sealed class SaveRootTests
    {
        [Test]
        public void Initialize_ConnectsTheSaveToTheGame()
        {
            var started = new List<GameSession>();
            var root = new GameObject().AddComponent<SaveRoot>();
            try
            {
                root.Initialize(TestDefinitions.Create(), new HerbPatches(Array.Empty<HerbSpot>()), TestDefinitions.Map(), started.Add);
                root.Game.StartNewGame("Pol");

                string player = Path.GetFullPath(Application.persistentDataPath);
                Assert.That(Path.GetFullPath(root.Directory), Is.Not.EqualTo(player).IgnoreCase);
                Assert.That(started, Is.EqualTo(new[] { root.Game.Session }));
            }
            finally
            {
                Object.DestroyImmediate(root.gameObject);
            }
        }
    }
}
