using System.Collections;
using NUnit.Framework;
using RpgEmpire.Runtime.App;
using RpgEmpire.Runtime.World;
using RpgEmpire.Tests.PlayMode.Rendering;
using UnityEngine;
using UnityEngine.TestTools;

namespace RpgEmpire.Tests.PlayMode.App
{
    /// <summary>
    /// Photographie la zone de validation. L'image neutre se compare ensuite à la carte 2D :
    /// tools/reference/comparer.py port-neutre.png --rect 164 48 24 26 --sans ombres-portees --sans ombres-peintes.
    /// </summary>
    [Timeout(180_000)]
    public sealed class PortCaptureTests
    {
        private static readonly TileArea Port = new TileArea(164, 48, 24, 26);

        private GameObject _root = null!;
        private Light _sun = null!;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            // Le soleil de la scène du jeu, laissée ouverte par GameStartTests, changerait les deux images.
            IEnumerator opening = EmptyScene.Open();
            while (opening.MoveNext())
            {
                yield return opening.Current;
            }

            _root = new GameObject("Port");
            ProjectData.LoadMap().CreateDecor(_root.transform, Port);
            _sun = new GameObject("Sun").AddComponent<Light>();
            _sun.transform.SetParent(_root.transform);
        }

        [TearDown]
        public void TearDown() => Object.Destroy(_root);

        [UnityTest]
        public IEnumerator SansTrou_SeulLeSoleilPorteDesOmbres()
        {
            WorldLighting.Apply(_sun);
            _sun.enabled = false;
            RenderSettings.ambientLight = Color.white;
            yield return null;

            ZonePhoto neutral = ZonePhoto.Take(Port, "port-neutre");
            WorldLighting.Apply(_sun);
            _sun.enabled = true;
            yield return null;

            ZonePhoto sunny = ZonePhoto.Take(Port, "port-soleil");
            neutral.AssertComplete();
            sunny.AssertComplete();
            sunny.AssertShadedUnlike(neutral);
        }
    }
}
