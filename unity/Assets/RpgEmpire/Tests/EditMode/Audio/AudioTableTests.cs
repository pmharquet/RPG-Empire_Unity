using System;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using NUnit.Framework;
using RpgEmpire.Runtime.Audio;

namespace RpgEmpire.Tests.EditMode.Audio
{
    public class AudioTableTests
    {
        private AudioTable _table = null!;

        [OneTimeSetUp]
        public void Load()
        {
            _table = AudioTableReader.Read(File.ReadAllText(Path.Combine(Root(), "Data/audio.json")));
        }

        [Test]
        public void CouvreLIntroLesCinqAttaquesEtLesSonsAjoutes()
        {
            Assert.That(_table.Events.Select(e => e.Id), Is.EquivalentTo(new[]
            {
                AudioEvents.Intro, "ONE_SLASH1", "ONE_SLASH2", "ONE_DODGE", "POL_SLASH1", "BOW_SHOOT1",
                AudioEvents.Hit, AudioEvents.Death, AudioEvents.Hurt, AudioEvents.Parry, AudioEvents.PlayerDeath,
                "fire", "forge"
            }));
        }

        [Test]
        public void ChaqueClipExiste()
        {
            foreach (string clip in _table.Events.SelectMany(e => e.Clips))
            {
                Assert.That(File.Exists(ClipPath(clip)), Is.True, clip);
            }
        }

        [Test]
        public void LeCatalogueReferenceChaqueClip()
        {
            string catalog = File.ReadAllText(Path.Combine(Root(), "Content/Audio/AudioClips.asset"));
            foreach (string clip in _table.Events.SelectMany(e => e.Clips))
            {
                string guid = File.ReadLines(ClipPath(clip) + ".meta").Single(line => line.StartsWith("guid: "));
                Assert.That(catalog, Does.Contain(guid + ","), clip);
            }
        }

        [Test]
        public void LesClipsManquantsSontNommesAvecLeursSons()
        {
            string[] all = _table.Events.SelectMany(e => e.Clips).Distinct().ToArray();

            Assert.That(_table.MissingClips(all), Is.Empty);
            Assert.That(_table.MissingClips(all.Except(new[] { "HIT", "feu" }).ToArray()),
                Is.EqualTo(new[] { "HIT (hit, death, hurt, playerDeath)", "feu (fire)" }));
        }

        [Test]
        public void AucunClipNEcrete()
        {
            foreach (string clip in _table.Events.SelectMany(e => e.Clips))
            {
                int peak = ReadSamples(clip).Max(s => Math.Abs((int)s));
                Assert.That(20.0 * Math.Log10(peak / 32767.0), Is.LessThanOrEqualTo(-1.0), clip);
            }
        }

        [Test]
        public void LeFeuBoucleSansTrouNiSaut()
        {
            short[] samples = ReadSamples("feu");
            const int edge = 2 * 240; // 10 ms en stéréo, à 24 kHz

            // Seuil à -50 dB, celui qui définit le silence dans convertir_clips.py.
            Assert.That(samples.Take(edge).Max(s => Math.Abs((int)s)), Is.GreaterThan(104));
            Assert.That(samples.Skip(samples.Length - edge).Max(s => Math.Abs((int)s)), Is.GreaterThan(104));

            int largestStep = Enumerable.Range(0, samples.Length - 2).Max(i => Math.Abs(samples[i + 2] - samples[i]));
            for (int channel = 0; channel < 2; channel++)
            {
                int step = Math.Abs(samples[channel] - samples[samples.Length - 2 + channel]);
                Assert.That(step, Is.LessThan(largestStep / 4));
            }
        }

        [Test]
        public void LesEffetsDeCombatTiennentDansCinqDecibels()
        {
            float[] levels = _table.Events
                .Where(e => e.Bus == AudioBus.Effects && e.Id != AudioEvents.Intro)
                .Select(PlayedLevel)
                .ToArray();

            Assert.That(levels.Max() - levels.Min(), Is.LessThanOrEqualTo(5f));
        }

        [Test]
        public void LesAmbiancesRestentSousLesEffets()
        {
            float quietestEffect = _table.Events.Where(e => e.Bus == AudioBus.Effects).Min(PlayedLevel);
            float loudestAmbience = _table.Events.Where(e => e.Bus == AudioBus.Ambience).Max(PlayedLevel);
            Assert.That(loudestAmbience, Is.LessThan(quietestEffect));
        }

        [Test]
        public void LesFeuxEtLaForgeSontSurLaCarte()
        {
            AmbienceDefinition fire = _table.Ambiences.Single(a => a.Event == "fire");
            AmbienceDefinition forge = _table.Ambiences.Single(a => a.Event == "forge");

            Assert.That(fire.Emitters.Count, Is.EqualTo(29));
            Assert.That(forge.Emitters.Count, Is.EqualTo(1));
            Assert.That(fire.Emitters.Concat(forge.Emitters), Has.All.Matches<EmitterPosition>(
                p => p.X > 0f && p.X < 200f && p.L > 0f && p.L < 200f));
        }

        [TestCase("{\"version\":2}")]
        [TestCase("{\"version\":1,\"events\":[{\"id\":\"a\",\"clips\":[]}]}")]
        [TestCase("{\"version\":1,\"events\":[{\"id\":\"a\",\"clips\":[\"x\"]},{\"id\":\"a\",\"clips\":[\"x\"]}]}")]
        [TestCase("{\"version\":1,\"events\":[{\"id\":\"a\",\"clips\":[\"x\"],\"volume\":1.5}]}")]
        [TestCase("{\"version\":1,\"ambiences\":[{\"event\":\"absent\"}]}")]
        [TestCase("{\"version\":1,\"events\":[{\"id\":\"a\",\"clips\":[\"x\"]}],\"ambiences\":[{\"event\":\"a\"}]}")]
        public void UneTableIncoherenteEstRefusee(string json)
        {
            Assert.Throws<InvalidDataException>(() => AudioTableReader.Read(json));
        }

        private static float PlayedLevel(AudioEventDefinition e) =>
            e.LoudnessLufs + (20f * (float)Math.Log10(e.Volume));

        private static string ClipPath(string clip) =>
            Path.Combine(Root(), "Content/Audio/Clips", clip + ".wav");

        /// <summary>Échantillons entrelacés d'un WAV PCM 16 bits à en-tête de 44 octets.</summary>
        private static short[] ReadSamples(string clip)
        {
            const int header = 44;
            byte[] bytes = File.ReadAllBytes(ClipPath(clip));
            var samples = new short[(bytes.Length - header) / 2];
            Buffer.BlockCopy(bytes, header, samples, 0, samples.Length * 2);
            return samples;
        }

        private static string Root([CallerFilePath] string file = "") =>
            Path.GetFullPath(Path.Combine(Path.GetDirectoryName(Path.GetFullPath(file))!, "../../.."));
    }
}
