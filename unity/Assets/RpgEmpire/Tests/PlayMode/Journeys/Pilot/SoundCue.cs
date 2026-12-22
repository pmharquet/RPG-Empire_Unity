using System;
using System.Collections.Generic;
using System.Linq;

namespace RpgEmpire.Tests.PlayMode.Journeys
{
    /// <summary>
    /// Un son attendu, tel que l'inventaire le décrit (<c>docs/audio.md</c>). Les valeurs sont recopiées exprès : lues
    /// dans <c>audio.json</c>, elles suivraient ses erreurs.
    /// </summary>
    public sealed class SoundCue
    {
        public static readonly SoundCue Intro = new SoundCue("intro", "introScreen", 0.97f, 1f, 1f);
        public static readonly SoundCue FirstSlash = new SoundCue("ONE_SLASH1", "ONE_SLASH1", 1f, 0.96f, 1.04f);
        public static readonly SoundCue SecondSlash = new SoundCue("ONE_SLASH2", "ONE_SLASH2", 1f, 0.96f, 1.04f);
        public static readonly SoundCue Block = new SoundCue("ONE_DODGE", "ONE_DODGE", 1f, 1f, 1f);
        public static readonly SoundCue Polearm = new SoundCue("POL_SLASH1", "POL_SLASH1", 0.4f, 0.96f, 1.04f);
        public static readonly SoundCue Bow = new SoundCue("BOW_SHOOT1", "BOW_SHOOT1", 1f, 1f, 1f);
        public static readonly SoundCue Hurt = new SoundCue("coup reçu", "HIT", 0.95f, 0.92f, 1.08f, 0.04f);
        public static readonly SoundCue PlayerDeath = new SoundCue("mort du joueur", "HIT", 0.95f, 0.62f, 0.7f, 0.04f);
        public static readonly SoundCue Parry = new SoundCue("parade", "ONE_PARRY", 0.47f, 0.92f, 1.08f, 0.04f);
        public static readonly SoundCue Hit = new SoundCue("monstre touché", "HIT", 0.95f, 0.92f, 1.08f, 0.04f, 3f, 14f);
        public static readonly SoundCue Death = new SoundCue("monstre tué", "HIT", 0.95f, 0.62f, 0.7f, 0.04f, 3f, 14f);
        public static readonly SoundCue Fire = new SoundCue("feu", "feu", 0.43f, 1f, 1f, 0f, 1.5f, 8f);
        public static readonly SoundCue Forge = new SoundCue("forge", "forgeron", 0.33f, 0.97f, 1.03f, 0f, 2f, 12f);

        /// <summary>Sons qu'aucun événement du combat ne déclenche.</summary>
        public static readonly IReadOnlyList<SoundCue> Surroundings = new[] { Intro, Fire, Forge };

        public static readonly IReadOnlyList<SoundCue> All = new[]
        {
            Intro, FirstSlash, SecondSlash, Block, Polearm, Bow, Hurt, PlayerDeath, Parry, Hit, Death, Fire, Forge
        };

        private const float PitchTolerance = 0.001f;

        private readonly string _name;
        private readonly float _volume;
        private readonly float _pitchMin;
        private readonly float _pitchMax;
        private readonly float _near;
        private readonly float _far;

        private SoundCue(
            string name, string clip, float volume, float pitchMin, float pitchMax, float minInterval = 0f,
            float near = 0f, float far = 0f)
        {
            _name = name;
            Clip = clip;
            _volume = volume;
            _pitchMin = pitchMin;
            _pitchMax = pitchMax;
            MinInterval = minInterval;
            _near = near;
            _far = far;
        }

        public string Clip { get; }

        /// <summary>Un monstre touché bouge encore entre la mesure de sa distance et le départ du son.</summary>
        public float VolumeTolerance => _far > 0f ? 0.06f : 0.01f;

        /// <summary>En deçà de ce délai, en secondes, le même événement ne s'entend pas deux fois.</summary>
        public float MinInterval { get; }

        /// <summary>Son d'une attaque, d'après son identifiant.</summary>
        public static SoundCue OfAttack(string attackId)
        {
            return new[] { FirstSlash, SecondSlash, Block, Polearm, Bow }.FirstOrDefault(cue => cue._name == attackId)
                ?? throw new JourneyFailure($"Attaque sans son attendu : {attackId}");
        }

        /// <summary>Volume à cette distance de l'auditeur, en tuiles ; sans effet sur les sons du joueur.</summary>
        public float VolumeAt(float distance)
        {
            if (_far <= 0f)
            {
                return _volume;
            }

            float remaining = Math.Clamp((_far - distance) / (_far - _near), 0f, 1f);
            return _volume * remaining * remaining;
        }

        public bool HasPitch(float pitch) =>
            pitch >= _pitchMin - PitchTolerance && pitch <= _pitchMax + PitchTolerance;

        public override string ToString() => _name;
    }
}
