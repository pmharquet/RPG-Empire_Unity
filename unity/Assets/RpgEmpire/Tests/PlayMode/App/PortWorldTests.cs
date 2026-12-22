using System.Collections;
using System.Linq;
using NUnit.Framework;
using RpgEmpire.Domain.Combat;
using RpgEmpire.Domain.Common;
using RpgEmpire.Domain.Session;
using RpgEmpire.Domain.World;
using RpgEmpire.Runtime.Animation;
using RpgEmpire.Runtime.App;
using RpgEmpire.Runtime.Data;
using RpgEmpire.Runtime.Interaction;
using RpgEmpire.Runtime.Lighting;
using RpgEmpire.Runtime.Monsters;
using RpgEmpire.Runtime.Player;
using RpgEmpire.Runtime.World;
using RpgEmpire.Tests.PlayMode.Rendering;
using UnityEngine;
using UnityEngine.TestTools;

namespace RpgEmpire.Tests.PlayMode.App
{
    /// <summary>
    /// Fait vivre la zone de validation : carte réduite, joueur, PNJ, monstres, caméra et soleil. L'image se compare
    /// à la carte 2D : tools/reference/comparer.py port-personnages.png --rect 164 48 24 26 --sans ombres-portees
    /// --sans ombres-peintes --portage --exclure 164 48 1 1.
    /// </summary>
    [Timeout(180_000)]
    public sealed class PortWorldTests
    {
        private const float Frame = 1f / 60f;

        private static readonly TileArea Port = new TileArea(164, 48, 24, 26);

        private ImportedWorldMap _map = null!;
        private GameDatabase _database = null!;
        private CharacterSpriteLibrary _sprites = null!;
        private GameObject _camera = null!;
        private GameObject _sun = null!;
        private HeldInput _input = null!;
        private GameSession _session = null!;
        private GameWorld _world = null!;

        [OneTimeSetUp]
        public void Load()
        {
            _map = ProjectData.LoadMap();
            _database = ProjectData.LoadDatabase();
            _sprites =
                ProjectData.LoadContent<CharacterSpriteLibrary>("Sprites/Characters/CharacterSprites.spritelibrary");
        }

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            // Le soleil de la scène du jeu, laissée ouverte par GameStartTests, changerait les images.
            IEnumerator opening = EmptyScene.Open();
            while (opening.MoveNext())
            {
                yield return opening.Current;
            }

            _session = ProjectData.StartGame(_database, _map.Zones);
            _input = new HeldInput();
            _camera = new GameObject("World Camera", typeof(Camera), typeof(WorldCamera));
            _sun = new GameObject("Sun", typeof(Light), typeof(SunController));
            _world = CreateWorld(Port);

            // La photo couvre toute la zone, plus grande que l'écran.
            _world.Monsters.Views.Render(
                0f,
                1f,
                new TileVector(Port.Center.X, Port.Center.Row),
                new TileVector(Port.Width, Port.Height));
        }

        [TearDown]
        public void TearDown()
        {
            _world?.Dispose();
            Object.Destroy(_camera);
            Object.Destroy(_sun);
        }

        [UnityTest]
        public IEnumerator CentVingtImages_LeJoueurMarcheSansErreur()
        {
            TileVector start = _session.Position;
            _input.Move = Vector2.right;
            for (int i = 0; i < 120; i++)
            {
                _world.Tick(Frame, true);
                yield return null;
            }

            Assert.That(_session.Position.X, Is.GreaterThan(start.X + 1f));
            LogAssert.NoUnexpectedReceived();
        }

        /// <summary>En diagonale, un mur fait glisser : le joueur ne s'arrête que bloqué sur les deux axes.</summary>
        [UnityTest]
        public IEnumerator LesMursEtLesBordsArretentLeJoueur([Values(-1, 1)] int x, [Values(-1, 1)] int y)
        {
            const float pixel = 1f / MapPosition.PixelsPerTile;
            TileVector start = _session.Position;
            _input.Move = new Vector2(x, y);
            _input.Sprint = true;
            for (int i = 0; i < 60 * 20; i++)
            {
                _world.Tick(Frame, true);
            }

            TileVector stopped = _session.Position;
            for (int i = 0; i < 60; i++)
            {
                _world.Tick(Frame, true);
            }

            Assert.That(_session.Position, Is.EqualTo(stopped));
            Assert.That(stopped.DistanceTo(start), Is.AtLeast(1f), "Le joueur n'a pas avancé.");
            Assert.That(IsFree(stopped), Is.True, "Le joueur est entré dans un obstacle ou sorti de la zone.");
            Assert.That(IsFree(stopped + new TileVector(x * pixel, 0f)), Is.False, "Rien ne l'arrête en X.");
            Assert.That(IsFree(stopped + new TileVector(0f, y * pixel)), Is.False, "Rien ne l'arrête en Y.");
            yield return null;
        }

        /// <summary>
        /// Le centre du sprite reste au milieu de l'image, sans lissage ni marge. L'image ne sort jamais de la carte :
        /// des obstacles ferment dix tuiles le long des quatre bords, et elle montre dix tuiles de chaque côté du
        /// joueur, moins de sept en haut et en bas. Le second cas est au plus près du bord gauche.
        /// </summary>
        [UnityTest]
        public IEnumerator LaCameraSuitLeJoueur([Values(false, true)] bool atMapEdge)
        {
            var middle = new Vector2(480f, 270f);
            _input.Move = Vector2.right;
            if (atMapEdge)
            {
                _world.Dispose();
                _session.MoveTo(new TileVector(10.5f, 25.3f));
                _world = CreateWorld(new TileArea(0, 20, 24, 14));
                _input.Move = Vector2.up;
            }

            Camera camera = _camera.GetComponent<Camera>();
            Transform feet = _world.Player.transform;
            TileVector start = _session.Position;
            for (int i = 0; i < 144; i++)
            {
                _world.Tick(1f / 144f, true);
                Vector2 center = camera.WorldToScreenPoint(feet.position + (Vector3.up * PlayerMetrics.FeetToCenter));
                Assert.That(Vector2.Distance(center, middle), Is.LessThan(0.1f), $"Image {i} : {center}.");
            }

            Assert.That(_session.Position.DistanceTo(start), Is.AtLeast(1f), "Le joueur n'a pas avancé.");
            yield return null;
        }

        [UnityTest]
        public IEnumerator Personnages_SansTrou_SeulLeSoleilPorteDesOmbres()
        {
            yield return null;

            ZonePhoto sunny = ZonePhoto.Take(Port, "port-personnages-soleil");
            _sun.SetActive(false);
            RenderSettings.ambientLight = Color.white;
            yield return null;

            ZonePhoto neutral = ZonePhoto.Take(Port, "port-personnages");
            sunny.AssertComplete();
            neutral.AssertComplete();
            sunny.AssertShadedUnlike(neutral);
        }

        /// <summary>
        /// Zone d'une tuile, sous les pieds d'un monstre dont le point de carte tombe à côté. Un obstacle touche ses
        /// pieds : il naît au milieu de la tuile.
        /// </summary>
        [UnityTest]
        public IEnumerator UneZoneGardeLesMonstresQuiYOntLesPieds()
        {
            var tile = new TileArea(130, 123, 1, 1);
            MonsterSpawn spawn = _map.Monsters.Single(monster => Contains(tile, FeetOf(monster)));
            Assert.That(Contains(tile, spawn.Position), Is.False);
            _world.Dispose();
            _world = CreateWorld(tile);

            Assert.That(
                _world.Monsters.Simulation.Actors.Select(actor => actor.SpawnPosition),
                Is.EqualTo(new[] { new TileVector(tile.Center.X, tile.Center.Row) }));
            yield return null;
        }

        private static bool Contains(TileArea area, TileVector position) =>
            area.Contains(new MapPosition(position.X, position.Y));

        /// <summary>Le corps du joueur tient dans la zone, sans toucher un obstacle de la carte.</summary>
        private bool IsFree(TileVector feet)
        {
            TileRect body = PlayerBody.At(feet);
            return body.X >= Port.X && body.Right <= Port.X + Port.Width
                && body.Y >= Port.Line && body.Top <= Port.Line + Port.Height
                && !_map.Collisions.IsBlocked(body);
        }

        private TileVector FeetOf(MonsterSpawn spawn)
        {
            Vector2 offset = _sprites.Get(_database.Monsters.Get(spawn.TypeId).Id).FeetOffset;
            return spawn.Position + new TileVector(offset.x, offset.y);
        }

        private GameWorld CreateWorld(TileArea area)
        {
            var interfaceStub = new SilentInterface();
            return new GameWorld(
                _database,
                _session,
                _map,
                area,
                new WorldScene(
                    _camera.GetComponent<WorldCamera>(),
                    _sun.GetComponent<SunController>(),
                    _sprites,
                    ProjectData.LoadContent<Material>("World/ground-shadow.mat"),
                    ProjectData.LoadContent<Material>("World/monster-health-frame.mat"),
                    ProjectData.LoadContent<Material>("World/monster-health-gauge.mat"),
                    ProjectData.LoadContent<Font>("UI/Common/Fonts/RpgEmpireSans-Regular.ttf")),
                new WorldServices(
                    _input,
                    new SeededRandom(1),
                    new HerbPatches(_database.HerbSpots),
                    interfaceStub,
                    interfaceStub,
                    _session.DamagePlayer));
        }
    }
}
