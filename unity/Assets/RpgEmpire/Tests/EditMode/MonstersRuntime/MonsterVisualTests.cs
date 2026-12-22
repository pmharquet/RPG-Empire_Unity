using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using RpgEmpire.Domain.Common;
using RpgEmpire.Domain.Monsters;
using RpgEmpire.Domain.World;
using RpgEmpire.Runtime.Animation;
using RpgEmpire.Runtime.Monsters;

namespace RpgEmpire.Tests.EditMode.MonstersRuntime
{
    public sealed class MonsterVisualTests
    {
        private const float Frame = 1f / 60f;

        // Durée du clignotement d'un mort dans le jeu d'origine.
        private const float VanishSeconds = 0.3f;

        private static readonly TileVector CameraSize = new TileVector(20f, 11.25f);

        private FakeSprites _sprites = null!;

        [SetUp]
        public void SetUp() => _sprites = new FakeSprites();

        [Test]
        public void OnlyMonstersNearTheScreenHaveASprite()
        {
            var stage = new Stage(Maps.Open(60), Stage.At("goblin", 10f, 10f), Stage.At("goblin", 40f, 40f));
            using var views = new MonsterViews(stage.Simulation, _sprites);

            Render(stage, views, new TileVector(10f, 10f));
            Assert.That(Active().Single().Feet, Is.EqualTo(new MapPosition(10f, 10f)));
            FakeSprite first = Active().Single();

            Render(stage, views, new TileVector(40f, 40f));
            Assert.That(Active().Single(), Is.SameAs(first), "l'image du premier monstre resert au second");
            Assert.That(first.Feet, Is.EqualTo(new MapPosition(40f, 40f)));

            Render(stage, views, new TileVector(25f, 25f));
            Assert.That(Active(), Is.Empty);
        }

        [Test]
        public void Ranks_KeepTheOrderOfTheMapWhoeverIsOnScreen()
        {
            var stage = new Stage(
                Maps.Open(60), Stage.At("goblin", 30f, 10f), Stage.At("ogre", 12f, 10f), Stage.At("goblin", 11f, 10f));
            using var views = new MonsterViews(stage.Simulation, _sprites);

            Render(stage, views);
            Assert.That(RanksByColumn(), Is.EqualTo(new[] { 1, 0 }), "le gobelin suit l'ogre dans le calque");

            Render(stage, views, new TileVector(20f, 10f));
            Assert.That(RanksByColumn(), Is.EqualTo(new[] { 2, 1, 0 }), "un de plus, même ordre entre les deux");
        }

        [Test]
        public void Images_AreAllCreatedUpFront()
        {
            MonsterSpawn[] pack = Enumerable.Range(0, 9).Select(i => Stage.At("goblin", 6f + i, 10f)).ToArray();
            var stage = new Stage(Maps.Open(60), pack);
            using var views = new MonsterViews(stage.Simulation, _sprites);
            int upFront = _sprites.Created.Count;

            Render(stage, views);
            Assert.That(Active().Count, Is.EqualTo(9));
            Render(stage, views, new TileVector(50f, 50f));
            Render(stage, views);

            Assert.That(upFront, Is.EqualTo(6));
            Assert.That(_sprites.Created.Count, Is.EqualTo(9), "au-delà de la réserve, une seule création par image");
        }

        [Test]
        public void HealthBar_IsAlwaysFullAtFirstThenFollowsTheHealth()
        {
            (Stage stage, MonsterViews views) = Single("goblin");
            Assert.That(Shown.Health, Is.EqualTo(1f));

            int half = stage[0].Health / 2;
            stage.Simulation.Damage(0, half);
            Render(stage, views);
            Assert.That(Shown.Health, Is.EqualTo(0.5f).Within(0.02f));

            stage.Simulation.Damage(0, 999);
            Render(stage, views);
            Assert.That(Shown.Health, Is.Zero, "pas de barre de vie sur un mort");
        }

        [Test]
        public void Hit_FlashesAndRecoils()
        {
            (Stage stage, MonsterViews views) = Single("goblin");
            stage.Simulation.Damage(0, 10);

            Render(stage, views);
            Assert.That(_sprites.Created[0].IsFlashing, Is.True);
            Assert.That(_sprites.Created[0].Clip, Is.EqualTo(MonsterClip.Hurt));

            Play(stage, views, MonsterViews.FlashSeconds + Frame);
            Assert.That(_sprites.Created[0].IsFlashing, Is.False);
            Assert.That(_sprites.Created[0].Clip, Is.EqualTo(MonsterClip.Hurt));

            Play(stage, views, FakeSprite.HurtSeconds);
            Assert.That(_sprites.Created[0].Clip, Is.EqualTo(MonsterClip.Idle));
        }

        [Test]
        public void Death_PlaysItsClipThenBlinksAway()
        {
            (Stage stage, MonsterViews views) = Single("goblin");
            stage.Simulation.Damage(0, 999);

            Render(stage, views);
            Assert.That(_sprites.Created[0].Clip, Is.EqualTo(MonsterClip.Death));
            Assert.That(_sprites.Created[0].IsVisible, Is.True);

            Play(stage, views, FakeSprite.DeathSeconds - Frame);
            Assert.That(_sprites.Created[0].IsVisible, Is.True);

            var visibility = new List<bool>();
            for (float time = 0f; time < VanishSeconds; time += Frame)
            {
                Render(stage, views);
                visibility.Add(_sprites.Created[0].IsVisible);
            }

            Assert.That(visibility, Has.Member(true).And.Member(false));
            Assert.That(visibility.Skip(visibility.Count / 2), Has.Member(true), "clignote encore après 0,15 s");
            AssertStaysHidden(stage, views);
        }

        [Test]
        public void Death_WithoutClip_OnlyBlinks()
        {
            (Stage stage, MonsterViews views) = Single("rabbit");
            stage.Simulation.Damage(0, 999);

            Render(stage, views);
            Assert.That(_sprites.Created[0].Clip, Is.EqualTo(MonsterClip.Idle));
            Play(stage, views, VanishSeconds);
            AssertStaysHidden(stage, views);
        }

        [TestCase("rabbit", 0f)]
        [TestCase("goblin", FakeSprite.DeathSeconds)]
        public void Death_DisappearsTwice_ThenForGoodAfterTheSameTime(string typeId, float clipSeconds)
        {
            (Stage stage, MonsterViews views) = Single(typeId);
            stage.Simulation.Damage(0, 999);

            int disappearances = 0;
            int lastVisibleFrame = 0;
            bool wasVisible = true;
            for (int frame = 0; frame < 60; frame++)
            {
                Render(stage, views);
                bool isVisible = _sprites.Created[0].IsActive && _sprites.Created[0].IsVisible;
                disappearances += wasVisible && !isVisible ? 1 : 0;
                lastVisibleFrame = isVisible ? frame : lastVisibleFrame;
                wasVisible = isVisible;
            }

            Assert.That(disappearances, Is.EqualTo(2));
            Assert.That(lastVisibleFrame * Frame, Is.EqualTo(clipSeconds + 0.3f).Within(1.5f * Frame));
        }

        [Test]
        public void StopEffects_EndsTheFlashForGood_AndKeepsTheClip()
        {
            (Stage stage, MonsterViews views) = Single("goblin");
            stage.Simulation.Damage(0, 10);
            Render(stage, views);

            views.StopEffects();
            Assert.That(_sprites.Created[0].IsFlashing, Is.False);
            Assert.That(_sprites.Created[0].IsVisible, Is.True);

            Render(stage, views);
            Assert.That(_sprites.Created[0].IsFlashing, Is.False, "le flash ne reprend pas");
            Assert.That(_sprites.Created[0].Clip, Is.EqualTo(MonsterClip.Hurt), "le recul reprend où il était");
        }

        [Test]
        public void StopEffects_RemovesABlinkingMonsterForGood([Range(0, 16)] int frames)
        {
            (Stage stage, MonsterViews views) = Single("rabbit");
            stage.Simulation.Damage(0, 999);
            Render(stage, views);
            Play(stage, views, frames * Frame);

            views.StopEffects();
            Assert.That(_sprites.Created[0].IsVisible, Is.False);

            Render(stage, views);
            Assert.That(Active(), Is.Empty, "il ne revient pas à la reprise");
        }

        [Test]
        public void StopEffects_LeavesADeathClipInPlace()
        {
            (Stage stage, MonsterViews views) = Single("goblin");
            stage.Simulation.Damage(0, 999);
            Render(stage, views);
            Play(stage, views, FakeSprite.DeathSeconds / 2f);

            views.StopEffects();
            Assert.That(_sprites.Created[0].IsVisible, Is.True);
            Assert.That(_sprites.Created[0].IsFlashing, Is.False);

            Render(stage, views);
            Assert.That(_sprites.Created[0].Clip, Is.EqualTo(MonsterClip.Death));
            Assert.That(_sprites.Created[0].IsVisible, Is.True);
        }

        [Test]
        public void DeathOffScreen_IsNotReplayedLater()
        {
            (Stage stage, MonsterViews views) = Single("goblin");
            Render(stage, views, new TileVector(50f, 50f));
            stage.Simulation.Damage(0, 999);
            Render(stage, views, new TileVector(50f, 50f));

            Render(stage, views);

            Assert.That(Active(), Is.Empty);
        }

        [Test]
        public void ResetWhileDying_ShowsTheMonsterAgain()
        {
            (Stage stage, MonsterViews views) = Single("goblin");
            stage.Simulation.Damage(0, 999);
            Play(stage, views, 0.1f);

            stage.Simulation.ResetAll();
            Render(stage, views);

            Assert.That(_sprites.Created[0].IsVisible, Is.True);
            Assert.That(_sprites.Created[0].IsFlashing, Is.False);
            Assert.That(_sprites.Created[0].Clip, Is.EqualTo(MonsterClip.Idle));
        }

        // MOB-07 : un gobelin frappe toutes les 2 s, d'un geste de 0,5 s.
        [Test]
        public void Clip_FollowsWhatTheMonsterDoes()
        {
            (Stage stage, MonsterViews views) = Single("goblin");
            Assert.That(Shown.Clip, Is.EqualTo(MonsterClip.Idle), "avant de voir le joueur");

            stage.Target.BoxCenter = new TileVector(15f, 10f);
            for (int i = 0; i < 600 && stage[0].AttackCount == 0; i++)
            {
                stage.Step();
                Render(stage, views);
                MonsterClip expected = stage[0].AttackCount == 0 ? MonsterClip.Run : MonsterClip.Attack;
                Assert.That(Shown.Clip, Is.EqualTo(expected), $"en {stage[0].Position}");
            }

            Assert.That(stage[0].AttackCount, Is.EqualTo(1));
            Assert.That(ClipAfter(stage, views, 0.3f), Is.EqualTo(MonsterClip.Attack), "pendant le geste");
            Assert.That(ClipAfter(stage, views, 0.3f), Is.EqualTo(MonsterClip.Idle), "entre deux coups");
            Assert.That(ClipAfter(stage, views, 1.2f), Is.EqualTo(MonsterClip.Idle), "juste avant le second coup");
            Assert.That(ClipAfter(stage, views, 0.3f), Is.EqualTo(MonsterClip.Attack), "au second coup");
        }

        // Les lapins n'attaquent pas.
        [TestCase("goblin", "idle", "run", "attack")]
        [TestCase("ogre", "idle", "run", "attack")]
        [TestCase("orc", "idle", "run", "attack")]
        [TestCase("lucas", "idle", "run", "attack")]
        [TestCase("rabbit", "idle", "run")]
        [TestCase("rabbit-horned", "idle", "run")]
        public void Clips_Loop(string typeId, params string[] expected)
        {
            JToken monster = JObject.Parse(File.ReadAllText(DataPath("animations.json")))["characters"]!
                .Single(character => (string?)character["id"] == typeId);

            string[] looping = monster["clips"]!
                .Where(clip => (bool)clip["loop"]!)
                .Select(clip => (string)clip["id"]!)
                .ToArray();

            Assert.That(looping, Is.EquivalentTo(expected));
        }

        [Test]
        public void EachAttack_RestartsItsClip()
        {
            (Stage stage, MonsterViews views) = Single("lucas");
            stage.Target.BoxCenter = new TileVector(10.9f, 10f);

            for (float time = 0f; time < 2.4f; time += Frame)
            {
                stage.Step();
                Render(stage, views);
            }

            Assert.That(stage[0].AttackCount, Is.EqualTo(3));
            Assert.That(_sprites.Created[0].AttackRestarts, Is.EqualTo(3));
        }

        /// <summary>BUG-18 : le Java dessine le coup dans la direction du dernier pas.</summary>
        [Test]
        public void EachAttack_IsDrawnFacingThePlayer()
        {
            (Stage stage, MonsterViews views) = Single("goblin");
            var sides = new (TileVector Offset, MonsterFacing Facing)[]
            {
                (new TileVector(0f, 1f), MonsterFacing.Up),
                (new TileVector(-1f, 0f), MonsterFacing.Left),
                (new TileVector(0f, -1f), MonsterFacing.Down),
                (new TileVector(1f, 0f), MonsterFacing.Right),
            };

            foreach ((TileVector offset, MonsterFacing facing) in sides)
            {
                int attacks = stage[0].AttackCount;
                stage.Target.BoxCenter = stage[0].Position + offset;
                Assert.That(stage.RunUntil(() => stage[0].AttackCount > attacks, 4f), Is.True, $"coup vers {facing}");
                Render(stage, views);

                Assert.That(Shown.Clip, Is.EqualTo(MonsterClip.Attack), $"coup vers {facing}");
                Assert.That(Shown.Facing, Is.EqualTo(facing));
            }
        }

        [Test]
        public void System_ConvertsJavaPointsToFeetOnce()
        {
            var sprites = new FakeSprites { Offset = new TileVector(0.7f, 0.3f) };
            using var system = new MonsterSystem(
                Stage.Catalog,
                new[] { new MonsterSpawn("Goblin", new TileVector(10f, 10f)) },
                Maps.Open(20),
                new FakeTarget(),
                (monster, damage) => monster.ApplyDamage(damage, new List<LootDrop>()),
                new FixedRandom(),
                sprites,
                CameraSize);

            system.Render(Frame, 1f, new MapPosition(10f, 10f));

            Assert.That(sprites.Created.Single().TypeId, Is.EqualTo("goblin"));
            Assert.That(sprites.Created.Single().Feet.X, Is.EqualTo(10.7f).Within(1e-3f));
            Assert.That(sprites.Created.Single().Feet.Row, Is.EqualTo(10.3f).Within(1e-3f));
        }

        [Test]
        public void MonsterFacing_MatchesSpriteDirection()
        {
            Assert.That(Enum.GetNames(typeof(SpriteDirection)), Is.EqualTo(Enum.GetNames(typeof(MonsterFacing))));
        }

        private FakeSprite Shown => Active().Single();

        private List<FakeSprite> Active() => _sprites.Created.Where(sprite => sprite.IsActive).ToList();

        private int[] RanksByColumn() =>
            Active().OrderBy(sprite => sprite.Feet.X).Select(sprite => sprite.Rank).ToArray();

        private static void Render(Stage stage, MonsterViews views, TileVector? camera = null) =>
            views.Render(Frame, 1f, camera ?? new TileVector(10f, 10f), CameraSize);

        private static void Play(Stage stage, MonsterViews views, float seconds)
        {
            for (float time = 0f; time < seconds; time += Frame)
            {
                Render(stage, views);
            }
        }

        private MonsterClip ClipAfter(Stage stage, MonsterViews views, float seconds)
        {
            stage.Run(seconds, () => Render(stage, views));
            return Shown.Clip;
        }

        private void AssertStaysHidden(Stage stage, MonsterViews views)
        {
            // La dernière image du clignotement peut tomber juste sur la limite.
            Play(stage, views, 0.05f);
            for (float time = 0f; time < 5f; time += Frame)
            {
                Render(stage, views);
                bool isShown = _sprites.Created[0].IsActive && _sprites.Created[0].IsVisible;
                Assert.That(isShown, Is.False, $"{time} s après sa disparition");
            }
        }

        private static string DataPath(string file, [CallerFilePath] string thisFile = "") =>
            Path.Combine(Path.GetDirectoryName(thisFile)!, "..", "..", "..", "Data", file);

        private (Stage Stage, MonsterViews Views) Single(string typeId)
        {
            var stage = new Stage(Maps.Open(60), Stage.At(typeId, 10f, 10f));
            var views = new MonsterViews(stage.Simulation, _sprites);
            Render(stage, views);
            return (stage, views);
        }

        private sealed class FakeSprites : IMonsterSpriteFactory
        {
            public List<FakeSprite> Created { get; } = new List<FakeSprite>();

            public TileVector Offset { get; set; }

            public TileVector FeetOffsetOf(string typeId) => Offset;

            public IMonsterSprite Create(MonsterDefinition definition)
            {
                var sprite = new FakeSprite(definition.Id);
                Created.Add(sprite);
                return sprite;
            }
        }

        private sealed class FakeSprite : IMonsterSprite
        {
            public const float HurtSeconds = 0.3f;
            public const float DeathSeconds = 0.4f;

            public FakeSprite(string typeId)
            {
                TypeId = typeId;
            }

            public string TypeId { get; }

            public bool IsActive { get; private set; }

            public float Health { get; private set; }

            public MonsterClip Clip { get; private set; }

            public MonsterFacing Facing { get; private set; }

            public bool IsFlashing { get; private set; }

            public bool IsVisible { get; private set; }

            public int AttackRestarts { get; private set; }

            public MapPosition Feet { get; private set; }

            public int Rank { get; private set; }

            public float DurationOf(MonsterClip clip) => clip switch
            {
                MonsterClip.Hurt => TypeId == "goblin" ? HurtSeconds : 0f,
                MonsterClip.Death => TypeId == "goblin" ? DeathSeconds : 0f,
                _ => 0.4f,
            };

            public void Show(MonsterClip clip, MonsterFacing facing, bool restart)
            {
                Clip = clip;
                Facing = facing;
                AttackRestarts += restart && clip == MonsterClip.Attack ? 1 : 0;
            }

            public void Animate(float deltaSeconds)
            {
            }

            public void SetActive(bool isActive) => IsActive = isActive;

            public void SetHealth(float ratio) => Health = ratio;

            public void SetFlash(bool isFlashing) => IsFlashing = isFlashing;

            public void SetVisible(bool isVisible) => IsVisible = isVisible;

            public void PlaceAt(MapPosition feet, int rank)
            {
                Feet = feet;
                Rank = rank;
            }

            public void Dispose()
            {
            }
        }
    }
}
