using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using Newtonsoft.Json;
using NUnit.Framework;
using RpgEmpire.Domain.Common;
using RpgEmpire.Domain.Monsters;
using RpgEmpire.Domain.World;
using RpgEmpire.Runtime.Animation;
using RpgEmpire.Runtime.Monsters;
using RpgEmpire.Runtime.Player;
using RpgEmpire.Runtime.World;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace RpgEmpire.Tests.PlayMode.Monsters
{
    /// <summary>Monstres dans la scène, avec un personnage fabriqué pour le test.</summary>
    [Timeout(60_000)]
    public sealed class MonsterSpriteTests
    {
        private const float Frame = 1f / 60f;
        private const float GroundHeight = 1.5f;

        private static readonly TileVector CameraSize = new TileVector(20f, 11.25f);

        private readonly List<Object> _created = new List<Object>();
        private GameObject _parent = null!;
        private CharacterMonsterSprites _sprites = null!;
        private MonsterCatalog _catalog = null!;

        [SetUp]
        public void SetUp()
        {
            Material material = Track(new Material(Shader.Find("Universal Render Pipeline/Simple Lit")));
            Material shadow = Track(new Material(Shader.Find("RpgEmpire/GroundShadow")));
            CharacterSpriteAsset asset = Track(ScriptableObject.CreateInstance<CharacterSpriteAsset>());
            asset.SetData(
                "goblin", material, new Vector2Int(64, 64), new Vector2(0.125f, 0.125f), 2f / 48f,
                new Vector2(32f, 20f), new Vector2(0.6875f, 0.291667f), 1.25f, false, false, true,
                new[]
                {
                    Clip(ClipIds.Idle, 0.1f),
                    Clip(ClipIds.Run, 0.05f),
                    Clip(ClipIds.Attack, 0.1f),
                    Clip(ClipIds.Hurt, 0.2f),
                });
            CharacterSpriteLibrary library = Track(ScriptableObject.CreateInstance<CharacterSpriteLibrary>());
            library.SetData(new[] { asset });

            _parent = Track(new GameObject("Monsters"));
            _sprites = new CharacterMonsterSprites(
                library, new MonsterMaterials(shadow, material, material), new FlatGround(), _parent.transform);
            _catalog = new MonsterCatalog(CatalogData());
        }

        [TearDown]
        public void TearDown()
        {
            _sprites.Dispose();
            foreach (Object created in _created)
            {
                Object.Destroy(created);
            }

            _created.Clear();
        }

        [UnityTest]
        public IEnumerator Sprite_IsOffThenPlacedOnThePixelGridAtGroundHeight()
        {
            IMonsterSprite sprite = _sprites.Create(_catalog.Get("goblin"));
            Transform body = _parent.transform.GetChild(0);
            Assert.That(body.gameObject.activeSelf, Is.False);
            var feet = new MapPosition(10.013f, 20.009f);

            sprite.PlaceAt(feet, 0);
            sprite.SetHealth(0.5f);
            sprite.SetActive(true);
            yield return null;

            Vector3 expected = WorldProjection.ToWorld(feet.SnappedToPixel(), GroundHeight);
            Assert.That(Vector3.Distance(body.position, expected), Is.LessThan(1e-4f));
            Assert.That(body.Find("Health gauge").localScale.x, Is.EqualTo(0.5f));

            sprite.SetVisible(false);
            Assert.That(body.GetComponent<MeshRenderer>().enabled, Is.False);
            Assert.That(body.Find("Shadow").GetComponent<MeshRenderer>().enabled, Is.False);
            Assert.That(body.Find("Health frame").GetComponent<MeshRenderer>().enabled, Is.True);

            sprite.SetHealth(0f);
            Assert.That(body.Find("Health frame").gameObject.activeSelf, Is.False);
            Assert.That(body.Find("Health gauge").gameObject.activeSelf, Is.False);
        }

        // BUG-18 : l'image du coup se tourne dans la direction demandée.
        [TestCase(MonsterFacing.Down, SpriteDirection.Down)]
        [TestCase(MonsterFacing.Up, SpriteDirection.Up)]
        [TestCase(MonsterFacing.Left, SpriteDirection.Left)]
        [TestCase(MonsterFacing.Right, SpriteDirection.Right)]
        public void Attack_TurnsTheImageAsAsked(MonsterFacing facing, SpriteDirection expected)
        {
            IMonsterSprite sprite = _sprites.Create(_catalog.Get("goblin"));

            sprite.Show(MonsterClip.Attack, facing, restart: true);

            SpriteAnimator shown = _parent.GetComponentInChildren<CharacterSpriteRenderer>(true).Animator;
            Assert.That(shown.Clip.Id, Is.EqualTo(ClipIds.Attack));
            Assert.That(shown.Direction, Is.EqualTo(expected));
        }

        /// <summary>
        /// MOB-07 : chaque état montre ses propres images. Ce sont celles du Java d'après JavaAnimationsTests, et
        /// l'état suit ce que fait le monstre d'après MonsterVisualTests.
        /// </summary>
        [TestCase(MonsterClip.Idle, "idle")]
        [TestCase(MonsterClip.Run, "run")]
        [TestCase(MonsterClip.Attack, "attack")]
        [TestCase(MonsterClip.Hurt, "hurt")]
        public void Clip_ShowsItsOwnImages(MonsterClip clip, string expected)
        {
            IMonsterSprite sprite = _sprites.Create(_catalog.Get("goblin"));

            sprite.Show(clip, MonsterFacing.Down, restart: true);

            SpriteAnimator shown = _parent.GetComponentInChildren<CharacterSpriteRenderer>(true).Animator;
            Assert.That(shown.Clip.Id, Is.EqualTo(expected));
        }

        [Test]
        public void Durations_AreZeroForMissingClips()
        {
            IMonsterSprite sprite = _sprites.Create(_catalog.Get("goblin"));

            Assert.That(sprite.DurationOf(MonsterClip.Hurt), Is.EqualTo(0.4f).Within(1e-4f));
            Assert.That(sprite.DurationOf(MonsterClip.Death), Is.Zero);
        }

        [UnityTest]
        public IEnumerator Dispose_RemovesTheObject()
        {
            IMonsterSprite sprite = _sprites.Create(_catalog.Get("goblin"));

            sprite.Dispose();
            yield return null;

            Assert.That(_parent.transform.childCount, Is.Zero);
        }

        [Test]
        public void Frame_DoesNotAllocateOnceWarm()
        {
            var map = new CollisionMap(TileRect.FromBounds(0, 0, 40, 40), new CollisionShape[0]);
            var spawns = new MonsterSpawn[8];
            for (int i = 0; i < spawns.Length; i++)
            {
                spawns[i] = new MonsterSpawn("goblin", new TileVector(16f + i, 20f));
            }

            var system = new MonsterSystem(
                _catalog,
                spawns,
                map,
                new StillTarget(),
                (monster, damage) => monster.ApplyDamage(damage, new List<LootDrop>()),
                new SeededRandom(1),
                _sprites,
                CameraSize);
            var focus = new MapPosition(20f, 20f);
            void PlayFrame()
            {
                system.Simulation.Step(new TileVector(focus.X, focus.Row), CameraSize);
                system.Render(Frame, 1f, focus);
            }

            for (int i = 0; i < 600; i++)
            {
                PlayFrame();
            }

            Assert.That(
                () =>
                {
                    for (int i = 0; i < 300; i++)
                    {
                        PlayFrame();
                    }
                },
                Is.Not.AllocatingGCMemory());
            system.Dispose();
        }

        private static MonsterCatalogData CatalogData([CallerFilePath] string source = "")
        {
            string path = Path.Combine(Path.GetDirectoryName(source)!, "..", "..", "..", "Data", "monsters.json");
            return JsonConvert.DeserializeObject<MonsterCatalogData>(File.ReadAllText(path))!;
        }

        private static CharacterSpriteAsset.ClipData Clip(string id, float frameSeconds)
        {
            var cells = new[] { new Vector2Int(0, 0), new Vector2Int(1, 0) };
            return new CharacterSpriteAsset.ClipData
            {
                id = id,
                loop = true,
                durations = new[] { frameSeconds, frameSeconds },
                layerRows = new[] { 0 },
                down = cells,
                up = cells,
                left = cells,
                right = cells,
            };
        }

        private T Track<T>(T created)
            where T : Object
        {
            _created.Add(created);
            return created;
        }

        private sealed class FlatGround : IGroundHeight
        {
            public float HeightAt(MapPosition ground) => GroundHeight;
        }

        /// <summary>Joueur immobile et immortel au milieu des gobelins.</summary>
        private sealed class StillTarget : IMonsterTarget
        {
            public TileVector BoxCenter => new TileVector(20f, 18f);

            public TileVector BoxSize => new TileVector(0.625f, 0.4167f);

            public bool IsAlive => true;

            public void TakeHit(int rawDamage, TileVector attackerCenter)
            {
            }
        }
    }
}
