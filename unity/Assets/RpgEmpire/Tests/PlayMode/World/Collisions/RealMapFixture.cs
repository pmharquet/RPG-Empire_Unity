using System;
using System.Diagnostics;
using NUnit.Framework;
using RpgEmpire.Domain.World;
using UnityEngine;
using Debug = UnityEngine.Debug;
using Object = UnityEngine.Object;

namespace RpgEmpire.Tests.PlayMode.World.Collisions
{
    /// <summary>Volumes de la vraie carte, trace au journal et limite de temps, communs aux tests de collision.</summary>
    public abstract class RealMapFixture
    {
        private const double MaxSeconds = 60;

        private static CollisionMap? _map;

        private readonly Stopwatch _watch = new Stopwatch();

        protected static CollisionMap Map => _map ??= TmxCollisions.Load();

        protected ObstacleVolumes Volumes { get; private set; } = null!;

        [OneTimeSetUp]
        public void CreateVolumes()
        {
            Debug.Log($"DEBUT {GetType().Name} : création des volumes");
            Volumes = ObstacleVolumes.Create(Map);
        }

        [OneTimeTearDown]
        public void DestroyVolumes()
        {
            if (Volumes != null)
            {
                Object.DestroyImmediate(Volumes.gameObject);
            }
        }

        [SetUp]
        public void StartTest()
        {
            _watch.Restart();
            Debug.Log($"DEBUT {TestContext.CurrentContext.Test.FullName}");
        }

        [TearDown]
        public void EndTest() => Debug.Log(FormattableString.Invariant(
            $"FIN {TestContext.CurrentContext.Test.FullName} en {_watch.Elapsed.TotalSeconds:0.0} s"));

        /// <summary>À appeler dans chaque boucle : Unity n'interrompt pas un test synchrone.</summary>
        protected void CheckTime()
        {
            if (_watch.Elapsed.TotalSeconds > MaxSeconds)
            {
                Assert.Fail($"arrêté après {MaxSeconds} s");
            }
        }

        /// <summary>
        /// Remplace la vraie carte par une carte de 30×30 tuiles sans obstacle, où seuls les bords arrêtent. Ceux de la
        /// vraie carte sont hors d'atteinte, derrière dix tuiles de murs.
        /// </summary>
        protected void OnEmptyMap(Action<CollisionMap, ObstacleVolumes> test)
        {
            var map = new CollisionMap(TileRect.FromBounds(0, 0, 30, 30), Array.Empty<CollisionShape>());
            OnMap(map, volumes => test(map, volumes));
        }

        /// <summary>Remplace les volumes de la vraie carte par ceux d'une autre, le temps d'un test.</summary>
        protected void OnMap(CollisionMap map, Action<ObstacleVolumes> test)
        {
            Volumes.gameObject.SetActive(false);
            ObstacleVolumes volumes = ObstacleVolumes.Create(map);
            try
            {
                test(volumes);
            }
            finally
            {
                Object.DestroyImmediate(volumes.gameObject);
                Volumes.gameObject.SetActive(true);
            }
        }

        protected static string FamilyOf(CollisionShape shape) => shape switch
        {
            RectangleShape _ => "rectangles",
            CircleShape _ => "cercles",
            EllipseShape _ => "ellipses",
            _ => "polygones",
        };

        protected static double Between(System.Random random, double min, double max) =>
            min + ((max - min) * random.NextDouble());
    }
}
