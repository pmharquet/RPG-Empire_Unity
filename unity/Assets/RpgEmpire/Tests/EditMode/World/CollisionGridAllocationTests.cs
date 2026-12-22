using System;
using NUnit.Framework;
using RpgEmpire.Domain.Monsters;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace RpgEmpire.Tests.EditMode.World
{
    /// <summary>
    /// Dans l'éditeur, le compteur de .NET renvoie toujours 0 : ce test lit celui d'Unity. Fichier à part, car il ne
    /// compile pas hors de l'éditeur.
    /// </summary>
    public sealed class CollisionGridAllocationTests
    {
        private byte[] _allocated = Array.Empty<byte>();
        private int _walkable;

        [Test]
        public void Requetes_NAllouentRien()
        {
            var grid = new CollisionGrid(TmxTestMap.Instance.Collisions);
            CountWalkable(grid);
            Assert.That(_walkable, Is.InRange(1, 39999));

            // Témoin : la même boucle, avec une seule allocation voulue. Un compteur muet échoue ici.
            Assert.That(
                () =>
                {
                    CountWalkable(grid);
                    _allocated = new byte[64];
                },
                Is.AllocatingGCMemory(),
                "le compteur ne voit pas une allocation voulue");
            Assert.That(_allocated, Has.Length.EqualTo(64));

            Assert.That(() => CountWalkable(grid), Is.Not.AllocatingGCMemory());
        }

        private void CountWalkable(CollisionGrid grid)
        {
            _walkable = 0;
            for (int y = 0; y < 200; y++)
            {
                for (int x = 0; x < 200; x++)
                {
                    _walkable += grid.IsWalkable(x, y) ? 1 : 0;
                }
            }
        }
    }
}
