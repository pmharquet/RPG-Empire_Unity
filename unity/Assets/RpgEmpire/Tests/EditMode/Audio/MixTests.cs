using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using NUnit.Framework;
using RpgEmpire.Domain.Common;
using RpgEmpire.Runtime.Audio;

namespace RpgEmpire.Tests.EditMode.Audio
{
    /// <summary>
    /// Le cas le plus chargé du jeu, mixé hors d'Unity avec les vrais clips, la vraie table et les vraies règles de
    /// voix : combat contre trois monstres, collé à la forge et à son feu. Doc : docs/audio.md.
    /// </summary>
    public sealed class MixTests
    {
        private const int Rate = 48000;
        private const int Seconds = 12;
        private const int Images = 60;

        /// <summary>Attaques enchaînées, secondes entre deux, délai avant l'impact, distance du monstre en tuiles.</summary>
        private static readonly Dictionary<string, (string[] Attacks, float Every, float Flight, float Distance)> Weapons =
            new Dictionary<string, (string[], float, float, float)>
            {
                ["épée"] = (new[] { "ONE_SLASH1", "ONE_SLASH2" }, 1f, 0f, 1f),
                ["hallebarde"] = (new[] { "POL_SLASH1" }, 1f, 0f, 1f),
                ["arc"] = (new[] { "BOW_SHOOT1" }, 2.2f, 1.07f, 5f)
            };

        private readonly Dictionary<string, (int Rate, float[] Samples)> _clips =
            new Dictionary<string, (int, float[])>();

        private AudioTable _table = null!;

        [OneTimeSetUp]
        public void Load() =>
            _table = AudioTableReader.Read(File.ReadAllText(Path.Combine(Root(), "Data/audio.json")));

        [Test]
        public void LeMixageNeSatureJamaisEtGardeSonNiveau([Values("épée", "hallebarde", "arc")] string weapon)
        {
            float loudestRaw = 0f;
            for (int seed = 0; seed < 5; seed++)
            {
                (float[] rest, float[] received, _) = Fight(seed, weapon);
                float[] raw = rest.Zip(received, (a, b) => a + b).ToArray();
                float[] limited = (float[])raw.Clone();
                new PeakLimiter(Rate).Process(limited, 2);

                loudestRaw = Math.Max(loudestRaw, raw.Max(Math.Abs));
                Assert.That(limited.Max(Math.Abs), Is.LessThan(1f), $"combat {seed}");
                Assert.That(Decibels(limited, 0, limited.Length) - Decibels(raw, 0, raw.Length), Is.GreaterThan(-1.5f));
            }

            Assert.That(loudestRaw, Is.GreaterThan(1f), "sans limiteur, ce combat sature : le test a un objet");
        }

        [Test]
        public void UnCoupRecuResteAudible([Values("épée", "hallebarde", "arc")] string weapon)
        {
            for (int seed = 0; seed < 5; seed++)
            {
                (float[] rest, float[] received, List<int> hits) = Fight(seed, weapon);

                Assert.That(hits, Is.Not.Empty);
                foreach (int start in hits)
                {
                    // À 6 dB sous le reste, un son de même timbre commence à se fondre dedans.
                    const int window = 2 * Rate / 5;
                    float margin = Decibels(received, start, window) - Decibels(rest, start, window);
                    Assert.That(margin, Is.GreaterThan(-6f), $"combat {seed}, à {start / 2f / Rate:F2} s");
                }
            }
        }

        [TestCase(AudioEvents.Hit, AudioEvents.Hurt)]
        [TestCase(AudioEvents.Hit, AudioEvents.Parry)]
        [TestCase(AudioEvents.Death, AudioEvents.PlayerDeath)]
        public void UnSonDeMonstreNEmpechePasCeluiDuJoueur(string monster, string player)
        {
            var pool = new VoicePool(12, _table.Events.Count);
            for (int i = 0; i < Event(monster).MaxVoices; i++)
            {
                pool.Acquire(IndexOf(monster), Event(monster).MaxVoices, 1f);
            }

            Assert.That(pool.CanTrigger(IndexOf(player), Event(player).MinInterval), Is.True);
            int voice = pool.Acquire(IndexOf(player), Event(player).MaxVoices, 1f);
            pool.Acquire(IndexOf(monster), Event(monster).MaxVoices, 1f);
            Assert.That(pool.IsPlaying(voice, IndexOf(player)), Is.True);
        }

        /// <summary>Rend le mixage sans les coups reçus, les coups reçus seuls, et le départ de chacun d'eux.</summary>
        private (float[] Others, float[] Received, List<int> Hits) Fight(int seed, string weapon)
        {
            (string[] attacks, float every, float flight, float distance) = Weapons[weapon];
            var random = new SeededRandom(seed);
            var sounds = new List<(int Image, string Id, float Distance)>();
            for (int monster = 0; monster < 3; monster++)
            {
                for (float t = AudioRules.Range(0f, 2f, random); t < Seconds - 1; t += 2f)
                {
                    sounds.Add(((int)(t * Images), AudioEvents.Hurt, 0f));
                }
            }

            int count = 0;
            for (float t = AudioRules.Range(0f, 1f, random); t < Seconds - 1; t += every)
            {
                string impact = ++count % 5 == 0 ? AudioEvents.Death : AudioEvents.Hit;
                sounds.Add(((int)(t * Images), attacks[count % attacks.Length], 0f));
                sounds.Add(((int)((t + flight) * Images), impact, distance));
            }

            var rest = new float[Seconds * Rate * 2];
            var received = new float[rest.Length];
            var hits = new List<int>();
            var pool = new VoicePool(AudioService.EffectVoices, _table.Events.Count);
            int image = 0;
            foreach ((int at, string id, float away) in sounds.OrderBy(s => s.Image))
            {
                pool.Tick((at - image) / (float)Images);
                image = at;
                AudioEventDefinition e = Event(id);
                if (!pool.CanTrigger(IndexOf(id), e.MinInterval))
                {
                    continue;
                }

                int start = at * Rate / Images * 2;
                float gain = e.Volume * AudioRules.Attenuation(away, 0f, e.Near, e.Far);
                float pitch = AudioRules.Range(e.PitchMin, e.PitchMax, random);
                float seconds = Add(id == AudioEvents.Hurt ? received : rest, start, e, gain, pitch, 0f);
                pool.Acquire(IndexOf(id), e.MaxVoices, seconds);
                if (id == AudioEvents.Hurt)
                {
                    hits.Add(start);
                }
            }

            AddAmbience(rest, random);
            return (rest, received, hits);
        }

        private void AddAmbience(float[] mix, IRandom random)
        {
            AudioEventDefinition fire = Event("fire");
            float offset = AudioRules.Range(0f, 10f, random);
            for (float t = 0f; t < Seconds; offset = 0f)
            {
                t += Add(mix, (int)(t * Rate) * 2, fire, fire.Volume, 1f, offset);
            }

            AudioEventDefinition forge = Event("forge");
            for (float t = 0f; t < Seconds; t += AudioRules.Range(forge.PauseMin, forge.PauseMax, random))
            {
                float pitch = AudioRules.Range(forge.PitchMin, forge.PitchMax, random);
                t += Add(mix, (int)(t * Rate) * 2, forge, forge.Volume, pitch, 0f);
            }
        }

        /// <summary>Ajoute un son au mixage, comme une AudioSource au centre. Rend sa durée en secondes.</summary>
        private float Add(float[] mix, int start, AudioEventDefinition e, float gain, float pitch, float offset)
        {
            (int rate, float[] samples) = Clip(e.Clips[0]);
            double step = pitch * rate / (double)Rate;
            double position = (e.StartOffset + offset) * rate;
            int last = (samples.Length / 2) - 2;
            int frames = Math.Max(0, (int)((last - position) / step));
            for (int i = 0; i < frames && start + (2 * i) + 1 < mix.Length; i++, position += step)
            {
                int from = (int)position;
                float blend = (float)(position - from);
                for (int c = 0; c < 2; c++)
                {
                    float a = samples[(2 * from) + c];
                    float b = samples[(2 * from) + 2 + c];
                    mix[start + (2 * i) + c] += gain * (a + ((b - a) * blend));
                }
            }

            return frames / (float)Rate;
        }

        private static float Decibels(float[] mix, int start, int length)
        {
            double sum = 0.0;
            int end = Math.Min(mix.Length, start + length);
            for (int i = start; i < end; i++)
            {
                sum += mix[i] * (double)mix[i];
            }

            return (float)(10.0 * Math.Log10(Math.Max(sum / (end - start), 1e-12)));
        }

        private AudioEventDefinition Event(string id) => _table.Events[IndexOf(id)];

        private int IndexOf(string id) => _table.Events.FindIndex(e => e.Id == id);

        /// <summary>WAV PCM 16 bits stéréo à en-tête de 44 octets.</summary>
        private (int Rate, float[] Samples) Clip(string name)
        {
            if (!_clips.TryGetValue(name, out (int, float[]) clip))
            {
                byte[] bytes = File.ReadAllBytes(Path.Combine(Root(), "Content/Audio/Clips", name + ".wav"));
                var samples = new float[(bytes.Length - 44) / 2];
                for (int i = 0; i < samples.Length; i++)
                {
                    samples[i] = BitConverter.ToInt16(bytes, 44 + (2 * i)) / 32768f;
                }

                clip = (BitConverter.ToInt32(bytes, 24), samples);
                _clips.Add(name, clip);
            }

            return clip;
        }

        private static string Root([CallerFilePath] string file = "") =>
            Path.GetFullPath(Path.Combine(Path.GetDirectoryName(Path.GetFullPath(file))!, "../../.."));
    }
}
