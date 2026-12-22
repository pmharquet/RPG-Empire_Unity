using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Threading;
using NUnit.Framework;
using RpgEmpire.Domain.Common;
using RpgEmpire.Runtime.Audio;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace RpgEmpire.Tests.PlayMode.Audio
{
    /// <summary>Le service avec la vraie table et les vrais clips importés.</summary>
    public sealed class AudioServiceTests
    {
        private const int TimeLimitMs = 30000;

        private const string TablePath = "Assets/RpgEmpire/Data/audio.json";

        private const string CatalogPath = "Assets/RpgEmpire/Content/Audio/AudioClips.asset";

        private AudioTable _table = null!;
        private AudioClipCatalog _catalog = null!;
        private AudioService _service = null!;

        [SetUp]
        public void SetUp()
        {
#if UNITY_EDITOR
            _table = AudioTableReader.Read(AssetDatabase.LoadAssetAtPath<TextAsset>(TablePath).text);
            _catalog = AssetDatabase.LoadAssetAtPath<AudioClipCatalog>(CatalogPath);
#else
            Assert.Ignore("La table se charge ici par l'éditeur.");
#endif
            _service = new GameObject("Audio", typeof(AudioListener)).AddComponent<AudioService>();
            _service.Initialize(_table, new SeededRandom(1), _catalog.Find);
        }

        [TearDown]
        public void TearDown() => UnityEngine.Object.Destroy(_service.gameObject);

        [Test]
        [Timeout(TimeLimitMs)]
        public void LeCatalogueContientChaqueClip()
        {
            Assert.That(_table.Events.SelectMany(e => e.Clips).Where(name => _catalog.Find(name) == null), Is.Empty);
        }

        [Test]
        [Timeout(TimeLimitMs)]
        public void UnSonManquantEstSignaleAuDemarrage()
        {
            AudioService silent = _service.gameObject.AddComponent<AudioService>();

            LogAssert.Expect(LogType.Error, new Regex("Sons muets, clips absents : .*HIT \\(hit, death, hurt, playerDeath\\)"));
            silent.Initialize(_table, new SeededRandom(1), name => name == "HIT" ? null : _catalog.Find(name));

            Assert.That(silent.Play(AudioEvents.Hit), Is.False);
        }

        [UnityTest]
        [Timeout(TimeLimitMs)]
        public IEnumerator ArreterUnSonLeFaitTaireApresUnCourtFondu()
        {
            Assert.That(_service.Play(AudioEvents.Intro), Is.True);
            yield return null;
            Assume.That(Playing(), Is.EqualTo(1), "aucune sortie audio");

            _service.Stop(AudioEvents.Intro);
            Assert.That(Playing(), Is.EqualTo(1), "le fondu commence");
            yield return new WaitForSecondsRealtime(AudioService.StopFadeSeconds + 0.1f);
            yield return null;
            Assert.That(Playing(), Is.Zero);
        }

        [UnityTest]
        [Timeout(TimeLimitMs)]
        public IEnumerator ArreterUnAutreSonLaisseJouer()
        {
            _service.Play(AudioEvents.Intro);
            yield return null;
            Assume.That(Playing(), Is.EqualTo(1), "aucune sortie audio");

            _service.Stop(AudioEvents.Hit);
            yield return new WaitForSecondsRealtime(AudioService.StopFadeSeconds + 0.1f);
            yield return null;
            Assert.That(Playing(), Is.EqualTo(1));
        }

        [UnityTest]
        [Timeout(TimeLimitMs)]
        public IEnumerator UneLongueAbsenceNeCompteQueCommeUneImage()
        {
            float maximum = Time.maximumDeltaTime;
            Time.maximumDeltaTime = Time.fixedDeltaTime;
            try
            {
                Assume.That(Time.maximumDeltaTime, Is.LessThan(AudioService.StopFadeSeconds));
                _service.Play(AudioEvents.Intro);
                yield return null;
                Assume.That(Playing(), Is.EqualTo(1), "aucune sortie audio");

                // Le fondu est le seul décompte visible du dehors : l'absence, dix fois plus longue, ne le finit pas.
                _service.Stop(AudioEvents.Intro);
                Thread.Sleep((int)(AudioService.StopFadeSeconds * 10000f));
                yield return null;
                Assume.That(Time.unscaledDeltaTime, Is.GreaterThan(AudioService.StopFadeSeconds));
                Assert.That(Playing(), Is.EqualTo(1));
            }
            finally
            {
                Time.maximumDeltaTime = maximum;
            }
        }

        [UnityTest]
        [Timeout(TimeLimitMs)]
        public IEnumerator LaPauseSuspendLesEffetsEtLaRepriseLesContinue()
        {
            _service.Play(AudioEvents.Intro);
            yield return new WaitForSecondsRealtime(0.1f);
            Assume.That(Playing(), Is.EqualTo(1), "aucune sortie audio");

            _service.EffectsPaused = true;
            Assert.That(Playing(), Is.Zero);
            _service.EffectsPaused = false;
            Assert.That(Playing(), Is.EqualTo(1));
        }

        [Test]
        [Timeout(TimeLimitMs)]
        public void LesVolumesSontBornesDeZeroAUn()
        {
            _service.MasterVolume = 2f;
            _service.EffectsVolume = -1f;
            _service.AmbienceVolume = 0.4f;

            Assert.That(_service.MasterVolume, Is.EqualTo(1f));
            Assert.That(_service.EffectsVolume, Is.Zero);
            Assert.That(_service.AmbienceVolume, Is.EqualTo(0.4f));
        }

        [UnityTest]
        [Timeout(TimeLimitMs)]
        public IEnumerator UneImageDeJeuNAllouePas()
        {
            // Update est privé : un délégué l'isole du reste de l'image, éditeur et lanceur de tests compris.
            var update = (Action)typeof(AudioService)
                .GetMethod("Update", BindingFlags.Instance | BindingFlags.NonPublic)!
                .CreateDelegate(typeof(Action), _service);
            EmitterPosition fire = _table.Ambiences.First(a => a.Event == "fire").Emitters[0];
            EmitterPosition forge = _table.Ambiences.First(a => a.Event == "forge").Emitters[0];
            _service.AmbienceActive = true;

            for (int frame = 0; frame < 20; frame++)
            {
                yield return null;
                EmitterPosition near = frame % 10 < 5 ? fire : forge;
                TestDelegate image = () =>
                {
                    _service.SetListener(near.X, near.L);
                    _service.Play("ONE_SLASH1");
                    _service.PlayAt(AudioEvents.Hit, near.X + 1f, near.L);
                    _service.Stop("ONE_SLASH1");
                    _service.MasterVolume = 0.8f;
                    update();
                };

                // Un premier tour parcourt tous les chemins : compilation et chargement des clips.
                if (frame >= 10)
                {
                    Assert.That(image, Is.Not.AllocatingGCMemory(), $"image {frame}");
                }
                else
                {
                    image();
                }
            }
        }

        private int Playing() => _service.GetComponents<AudioSource>().Count(source => source.isPlaying);
    }
}
