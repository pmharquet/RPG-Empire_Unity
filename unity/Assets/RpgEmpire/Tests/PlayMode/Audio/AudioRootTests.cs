using System;
using System.Collections;
using System.Linq;
using Newtonsoft.Json;
using NUnit.Framework;
using RpgEmpire.Domain.Combat;
using RpgEmpire.Runtime.Audio;
using RpgEmpire.Runtime.Flow;
using RpgEmpire.Runtime.UI.Common;
using RpgEmpire.Tests.PlayMode.Rendering;
using UnityEngine;
using UnityEngine.TestTools;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace RpgEmpire.Tests.PlayMode.Audio
{
    /// <summary>Les appels que fait la composition, avec les vraies données. Les sons eux-mêmes : GameSoundsTests.</summary>
    [Timeout(60_000)]
    public sealed class AudioRootTests
    {
        private TextAsset _table = null!;
        private AudioClipCatalog _clips = null!;
        private CombatCatalog _combat = null!;
        private GameFlow _flow = null!;
        private GameObject _screenCamera = null!;
        private AudioRoot _root = null!;
        private AudioListener _listener = null!;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            // L'AudioListener d'une scène déjà ouverte recevrait le limiteur à la place de celui du test.
            IEnumerator opening = EmptyScene.Open();
            while (opening.MoveNext())
            {
                yield return opening.Current;
            }

#if UNITY_EDITOR
            _table = AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/RpgEmpire/Data/audio.json");
            _clips = AssetDatabase.LoadAssetAtPath<AudioClipCatalog>("Assets/RpgEmpire/Content/Audio/AudioClips.asset");
            string weapons = AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/RpgEmpire/Data/weapons.json").text;
            _combat = new CombatCatalog(JsonConvert.DeserializeObject<WeaponsData>(weapons)!);
#else
            Assert.Ignore("Les données se chargent ici par l'éditeur.");
#endif
            _flow = new GameFlow(new UiScreenStack());

            // Comme dans Bootstrap.unity (ListenerSceneTests) : l'AudioListener et les sources sur deux objets.
            _screenCamera = new GameObject("Screen Camera", typeof(AudioListener));
            _root = new GameObject("Bootstrap").AddComponent<AudioRoot>();
            _listener = _screenCamera.GetComponent<AudioListener>();
        }

        [TearDown]
        public void TearDown()
        {
            UnityEngine.Object.DestroyImmediate(_root.gameObject);
            UnityEngine.Object.DestroyImmediate(_screenCamera);
        }

        [Test]
        public void LeServiceEstPretDesLInitialisation()
        {
            _root.Initialize(_table, _clips, _combat, _flow, _listener);

            Assert.That(_root.Service.Play(AudioEvents.Intro), Is.True);
            Assert.That(_screenCamera.GetComponent<MixLimiter>(), Is.Not.Null);
        }

        /// <summary>
        /// Toutes les sources du jeu tiennent le même niveau, à la fois : leur somme sature, sauf si le limiteur reçoit
        /// le mélange entier et non une seule d'entre elles.
        /// </summary>
        [UnityTest]
        public IEnumerator ToutLeMelangePasseParLeLimiteur()
        {
            const float Level = 0.5f;
            _root.Initialize(_table, _clips, _combat, _flow, _listener);
            AudioSource[] sources = _root.GetComponents<AudioSource>();
            Assert.That(sources.Length * Level, Is.GreaterThan(1f), "de quoi saturer");

            // Ajoutée après le limiteur, la sonde entend ce qui en sort.
            var probe = _screenCamera.AddComponent<MixProbe>();
            AudioClip clip = Constant(Level);
            foreach (AudioSource source in sources)
            {
                source.clip = clip;
                source.loop = true;
                source.Play();
            }

            yield return Listen(probe);
            Assert.That(probe.Peak, Is.InRange(PeakLimiter.Ceiling * 0.95f, PeakLimiter.Ceiling + 0.0001f), "limité");

            UnityEngine.Object.DestroyImmediate(_screenCamera.GetComponent<MixLimiter>());
            yield return Listen(probe);
            float whole = probe.Peak;

            foreach (AudioSource source in sources.Skip(1))
            {
                source.Stop();
            }

            yield return Listen(probe);
            Assert.That(probe.Peak, Is.GreaterThan(0f), "une seule source");
            Assert.That(whole, Is.EqualTo(probe.Peak * sources.Length).Within(1).Percent, "toutes les sources");
            Assert.That(whole, Is.GreaterThan(1f), "sans limiteur, le même mélange sature");
        }

        [Test]
        public void LAmbianceSuitLaPhaseDuJeu()
        {
            _root.Initialize(_table, _clips, _combat, _flow, _listener);
            _root.Tick(null, null, null);
            Assert.That(_root.Service.AmbienceActive, Is.False, "intro");

            _flow.FinishIntro();
            _flow.StartPlaying();
            _root.Tick(null, null, null);
            Assert.That(_root.Service.AmbienceActive, Is.True, "en jeu");

            _flow.Pause();
            _root.Tick(null, null, null);
            Assert.That(_root.Service.AmbienceActive, Is.False, "pause");
            Assert.That(_root.Service.EffectsPaused, Is.True, "pause");
        }

        [Test]
        public void UnMauvaisBranchementEchoueAuDemarrage()
        {
            Assert.Throws<InvalidOperationException>(() => _root.Tick(null, null, null));
            Assert.Throws<ArgumentException>(() => _root.Initialize(_table, null!, _combat, _flow, _listener));
            Assert.Throws<ArgumentException>(() => _root.Initialize(_table, _clips, _combat, _flow, null!));

            _root.Initialize(_table, _clips, _combat, _flow, _listener);
            Assert.Throws<InvalidOperationException>(() => _root.Initialize(_table, _clips, _combat, _flow, _listener));
        }

        /// <summary>Un niveau constant s'additionne exactement, quel que soit le départ de chaque source.</summary>
        private static AudioClip Constant(float level)
        {
            int rate = AudioSettings.outputSampleRate;
            AudioClip clip = AudioClip.Create("constant", rate, 1, rate, false);
            clip.SetData(Enumerable.Repeat(level, rate).ToArray(), 0);
            return clip;
        }

        private static IEnumerator Listen(MixProbe probe)
        {
            // Le changement qui précède traverse d'abord les blocs déjà en route vers la sortie.
            yield return new WaitForSecondsRealtime(0.3f);
            probe.Restart();
            yield return new WaitForSecondsRealtime(0.3f);
        }
    }
}
