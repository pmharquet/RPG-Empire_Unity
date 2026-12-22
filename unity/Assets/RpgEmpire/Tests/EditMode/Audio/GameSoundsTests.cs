using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using NUnit.Framework;
using RpgEmpire.Domain.Combat;
using RpgEmpire.Domain.Session;
using RpgEmpire.Domain.World;
using RpgEmpire.Runtime.Audio;
using RpgEmpire.Runtime.Flow;
using RpgEmpire.Runtime.Monsters;
using RpgEmpire.Runtime.Player;
using RpgEmpire.Runtime.UI.Common;
using RpgEmpire.Tests.EditMode.Combat;
using RpgEmpire.Tests.EditMode.MonstersRuntime;
using RpgEmpire.Tests.EditMode.Player;
using RpgEmpire.Tests.EditMode.Session;

namespace RpgEmpire.Tests.EditMode.Audio
{
    public sealed class GameSoundsTests
    {
        private const float Step = FixedStepClock.StepSeconds;
        private const string Bow = "BOW_SHOOT1";

        private static readonly PlayerInput Primary = new PlayerInput(primaryPressed: true);
        private static readonly PlayerInput Block = new PlayerInput(secondaryPressed: true);

        private RecordingAudio _audio = null!;
        private Stage _stage = null!;
        private GameSession _session = null!;
        private GameSounds _sounds = null!;
        private PlayerSimulation _player = null!;

        [SetUp]
        public void SetUp() => Begin(new TileVector(0f, 5f));

        /// <param name="goblin">Place du gobelin par rapport au joueur, qui regarde vers le bas.</param>
        private void Begin(TileVector goblin)
        {
            _audio = new RecordingAudio();
            _session = NewSession();
            _sounds = new GameSounds(_audio, CombatTestData.LoadCatalog().BlockHalfAngleDegrees);
            TileVector place = _session.Position + goblin;
            _stage = new Stage(Maps.Open(200), Stage.At("goblin", place.X, place.Y));
            _player = NewPlayer(_session);
            _sounds.Follow(_player, _session, _stage.Simulation);
        }

        [Test]
        public void ChaqueAttaqueDuJeuASonEvenement()
        {
            string table = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(ThisFile()))!, "../../../Data/audio.json");
            IEnumerable<string> events = AudioTableReader.Read(File.ReadAllText(table)).Events.Select(e => e.Id);

            Assert.That(CombatTestData.LoadCatalog().Attacks.Select(a => a.Id), Is.SubsetOf(events));
        }

        [TestCase(0, "ONE_SLASH1")]
        [TestCase(1, "POL_SLASH1")]
        [TestCase(2, Bow)]
        public void LeSonPartAuLancementDeLAttaqueUneSeuleFois(int set, string id)
        {
            Advance(new PlayerInput(selectedSet: set));
            Advance(Primary);
            Assert.That(_audio.Played, Is.EqualTo(new[] { id }));

            Advance(default, 10);
            Assert.That(_audio.Played, Is.EqualTo(new[] { id }));
        }

        [Test]
        public void UnCoupPorteSEntendSurLeMonstre()
        {
            _stage.Simulation.Damage(0, 1);

            Assert.That(_audio.Played, Is.EqualTo(new[] { AudioEvents.Hit }));
            Assert.That(_audio.LastPosition, Is.EqualTo((_stage[0].Position.X, _stage[0].Position.Y)));
        }

        [Test]
        public void LeCoupFatalSEntendCommeUneMortEtNonCommeUnImpact()
        {
            _stage.Simulation.Damage(0, 999);
            _stage.Simulation.Damage(0, 999);

            Assert.That(_audio.Played, Is.EqualTo(new[] { AudioEvents.Death }));
        }

        [Test]
        public void LAttaqueDuJoueurSEntendPuisSonImpact()
        {
            Begin(new TileVector(0f, -0.6f));
            Advance(Primary);

            Assert.That(_audio.Played, Is.EqualTo(new[] { "ONE_SLASH1", AudioEvents.Hit }));
        }

        [Test]
        public void UnCoupRecuDeFaceEnBloquantEstPare_DeDosIlBlesse()
        {
            Advance(Block);
            _audio.Played.Clear();

            _sounds.DamagePlayer(_session, 10, _player.Body.Center + new TileVector(0f, -1f));
            _sounds.Tick();
            Assert.That(_audio.Played, Is.EqualTo(new[] { AudioEvents.Parry }));

            _audio.Played.Clear();
            _sounds.DamagePlayer(_session, 10, _player.Body.Center + new TileVector(0f, 1f));
            _sounds.Tick();
            Assert.That(_audio.Played, Is.EqualTo(new[] { AudioEvents.Hurt }));
        }

        [Test]
        public void SansBlocageUnCoupRecuBlesse_UneSeuleFoisParImage()
        {
            _sounds.DamagePlayer(_session, 10, AboveCenter());
            _sounds.DamagePlayer(_session, 10, AboveCenter());
            _sounds.Tick();
            _sounds.Tick();

            Assert.That(_audio.Played, Is.EqualTo(new[] { AudioEvents.Hurt }));
        }

        [Test]
        public void UnCoupRecuEtUnCoupPorteDansLaMemeImageSEntendentTousLesDeux()
        {
            _stage.Simulation.Damage(0, 1);
            _sounds.DamagePlayer(_session, 10, AboveCenter());
            _sounds.Tick();

            Assert.That(_audio.Played, Is.EqualTo(new[] { AudioEvents.Hit, AudioEvents.Hurt }));
        }

        [Test]
        public void UnCoupDonneDirectementALaPartieSEntendAussi()
        {
            _session.DamagePlayer(10, AboveCenter());
            _sounds.Tick();

            Assert.That(_audio.Played, Is.EqualTo(new[] { AudioEvents.Hurt }));
        }

        [Test]
        public void LaMortDuJoueurRemplaceLeSonDuCoup()
        {
            _sounds.DamagePlayer(_session, 1000, AboveCenter());
            _session.Tick(Step);
            _sounds.Tick();

            Assert.That(_audio.Played, Is.EqualTo(new[] { AudioEvents.PlayerDeath }));
        }

        [Test]
        public void ChangerDArmePendantLeTirArreteSonSon()
        {
            Shoot(0.3f);
            Advance(new PlayerInput(selectedSet: 0));

            Assert.That(_audio.Stopped, Is.EqualTo(new[] { Bow }));
        }

        [Test]
        public void EnchainerUneAutreAttaqueDansLeMemePasArreteAussiLeTir()
        {
            Shoot(0.3f);
            Advance(new PlayerInput(selectedSet: 0, primaryPressed: true));

            Assert.That(_audio.Stopped, Is.EqualTo(new[] { Bow }));
            Assert.That(_audio.Played.Last(), Is.EqualTo("ONE_SLASH1"));
        }

        [TestCase(0.95f, true)]
        [TestCase(1.5f, false)]
        public void UneFoisLaFlechePartieLeSonVaAuBout(float seconds, bool changeSet)
        {
            Shoot(seconds);
            Advance(changeSet ? new PlayerInput(selectedSet: 0) : default);

            Assert.That(_audio.Stopped, Is.Empty);
        }

        [Test]
        public void ChangerDArmePendantUnCoupDEpeeNArreteRien()
        {
            Advance(Primary);
            Advance(new PlayerInput(selectedSet: 1));

            Assert.That(_audio.Stopped, Is.Empty);
        }

        [TestCase(WorldAudio.Playing, true, false)]
        [TestCase(WorldAudio.Frozen, true, true)]
        [TestCase(WorldAudio.Paused, false, true)]
        public void LAmbianceNeSEntendQuEnJeu(WorldAudio world, bool ambience, bool paused)
        {
            Assert.That(_audio.AmbienceActive, Is.False, "au départ");
            _sounds.World = world;

            Assert.That(_audio.AmbienceActive, Is.EqualTo(ambience));
            Assert.That(_audio.EffectsPaused, Is.EqualTo(paused));

            _sounds.World = WorldAudio.Silent;
            Assert.That(_audio.AmbienceActive, Is.False);
            Assert.That(_audio.EffectsPaused, Is.False);
            Assert.That(_audio.StopEffectsCalls, Is.EqualTo(1));
        }

        [Test]
        public void LaPhaseDuJeuDecideDeCeQuiSEntend()
        {
            var flow = new GameFlow(new UiScreenStack());
            Assert.That(GameSounds.WorldOf(flow), Is.EqualTo(WorldAudio.Silent), "intro");
            flow.FinishIntro();
            Assert.That(GameSounds.WorldOf(flow), Is.EqualTo(WorldAudio.Silent), "menu");
            flow.StartPlaying();
            Assert.That(GameSounds.WorldOf(flow), Is.EqualTo(WorldAudio.Playing));

            var window = new BlockingScreen();
            flow.Screens.Open(window);
            Assert.That(GameSounds.WorldOf(flow), Is.EqualTo(WorldAudio.Frozen), "écran ouvert");
            flow.Screens.Close(window);
            flow.Pause();
            Assert.That(GameSounds.WorldOf(flow), Is.EqualTo(WorldAudio.Paused));
        }

        [Test]
        public void PasserDeLIntroAuMenuNeCoupePasSonSon()
        {
            _sounds.World = WorldAudio.Silent;

            Assert.That(_audio.StopEffectsCalls, Is.Zero);
        }

        [Test]
        public void LAuditeurSuitLeJoueur()
        {
            float start = _player.Position.X;
            Advance(new PlayerInput(new TileVector(1f, 0f)), 30);

            Assert.That(_audio.Listener, Is.EqualTo((_player.Position.X, _player.Position.Y)));
            Assert.That(_player.Position.X, Is.GreaterThan(start));
        }

        [Test]
        public void SuivreUneNouvellePartieOublieLAncienne()
        {
            PlayerSimulation old = _player;
            GameSession session = NewSession();
            _player = NewPlayer(session);
            _sounds.Follow(_player, session, null);

            old.Step(Step, Primary);
            Assert.That(_audio.Played, Is.Empty);

            _sounds.Follow(null, null, null);
            _player.Step(Step, Primary);
            Assert.That(_audio.Played, Is.Empty);
        }

        /// <summary>Données de test de la partie, mais avec les vraies armes.</summary>
        private static GameSession NewSession()
        {
            GameDefinitions data = SessionFixtures.Definitions();
            var definitions = new GameDefinitions(
                data.Items, data.Quests, CombatTestData.LoadCatalog(), data.Dialogues, data.Zones, data.ShopItemIds,
                data.NewGame);
            return GameSession.StartNew(definitions, "Pol", SessionFixtures.PlayerId);
        }

        private PlayerSimulation NewPlayer(GameSession session)
        {
            var walls = new FakeWalls();
            return SessionPlayer.Create(session, walls, walls, new MonsterTargets(_stage.Simulation));
        }

        /// <summary>Dans le dos du joueur, qui regarde vers le bas au départ.</summary>
        private TileVector AboveCenter() => _player.Body.Center + new TileVector(0f, 1f);

        private void Shoot(float seconds)
        {
            Advance(new PlayerInput(selectedSet: 2));
            Advance(Primary);
            Advance(default, (int)Math.Round(seconds / Step) - 1);
        }

        private void Advance(PlayerInput input, int steps = 1)
        {
            for (int i = 0; i < steps; i++)
            {
                _player.Step(Step, input);
                _session.MoveTo(_player.Position);
                _session.Tick(Step);
                _sounds.Tick();
            }
        }

        private static string ThisFile([CallerFilePath] string file = "") => file;

        private sealed class BlockingScreen : IUiScreen
        {
            public bool BlocksGameplay => true;

            public void OnOpened()
            {
            }

            public void OnClosed()
            {
            }

            public bool Handle(UiAction action) => false;
        }

        private sealed class RecordingAudio : IAudioService
        {
            public List<string> Played { get; } = new List<string>();

            public List<string> Stopped { get; } = new List<string>();

            public int StopEffectsCalls { get; private set; }

            public (float X, float L) LastPosition { get; private set; }

            public (float X, float L) Listener { get; private set; }

            public float MasterVolume { get; set; } = 1f;

            public float EffectsVolume { get; set; } = 1f;

            public float AmbienceVolume { get; set; } = 1f;

            public bool AmbienceActive { get; set; }

            public bool EffectsPaused { get; set; }

            public void SetListener(float x, float l) => Listener = (x, l);

            public bool Play(string eventId)
            {
                Played.Add(eventId);
                return true;
            }

            public bool PlayAt(string eventId, float x, float l)
            {
                LastPosition = (x, l);
                return Play(eventId);
            }

            public void Stop(string eventId) => Stopped.Add(eventId);

            public void StopEffects() => StopEffectsCalls++;
        }
    }
}
