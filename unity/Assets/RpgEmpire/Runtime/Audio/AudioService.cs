using System;
using System.Collections.Generic;
using System.Linq;
using RpgEmpire.Domain.Common;
using UnityEngine;

namespace RpgEmpire.Runtime.Audio
{
    /// <summary>
    /// Joue la table audio avec une réserve fixe d'AudioSource. Tout est alloué dans <see cref="Initialize"/>.
    /// Les sources sont en 2D : distance et stéréo se calculent en position logique, la caméra inclinée
    /// n'étant pas à la place du joueur.
    /// </summary>
    public sealed class AudioService : MonoBehaviour, IAudioService
    {
        public const int EffectVoices = 12;

        /// <summary>Fondu d'arrêt : assez court pour paraître immédiat, assez long pour ne pas claquer.</summary>
        public const float StopFadeSeconds = 0.05f;

        private readonly Dictionary<string, int> _eventIndex = new Dictionary<string, int>(StringComparer.Ordinal);
        private AudioEvent[] _events = Array.Empty<AudioEvent>();
        private AudioSource[] _effects = Array.Empty<AudioSource>();
        private float[] _effectGains = Array.Empty<float>();
        private bool[] _stopping = Array.Empty<bool>();
        private Ambience[] _ambiences = Array.Empty<Ambience>();
        private VoicePool? _pool;
        private IRandom _random = null!;
        private float _master = 1f;
        private float _effectsVolume = 1f;
        private float _ambienceVolume = 1f;
        private float _listenerX;
        private float _listenerL;
        private bool _ambienceActive;
        private bool _effectsPaused;

        public float MasterVolume
        {
            get => _master;
            set
            {
                _master = Mathf.Clamp01(value);
                RefreshEffects();
            }
        }

        public float EffectsVolume
        {
            get => _effectsVolume;
            set
            {
                _effectsVolume = Mathf.Clamp01(value);
                RefreshEffects();
            }
        }

        public float AmbienceVolume
        {
            get => _ambienceVolume;
            set => _ambienceVolume = Mathf.Clamp01(value);
        }

        public bool AmbienceActive
        {
            get => _ambienceActive;
            set
            {
                if (_ambienceActive == value)
                {
                    return;
                }

                _ambienceActive = value;
                foreach (Ambience ambience in _ambiences)
                {
                    foreach (AudioSource source in ambience.Sources)
                    {
                        if (value)
                        {
                            source.UnPause();
                        }
                        else
                        {
                            source.Pause();
                        }
                    }
                }
            }
        }

        public bool EffectsPaused
        {
            get => _effectsPaused;
            set
            {
                if (_effectsPaused == value)
                {
                    return;
                }

                _effectsPaused = value;
                foreach (AudioSource source in _effects)
                {
                    if (value)
                    {
                        source.Pause();
                    }
                    else
                    {
                        source.UnPause();
                    }
                }
            }
        }

        /// <param name="table">Table lue par <see cref="AudioTableReader"/>.</param>
        /// <param name="random">Hasard des variantes et des hauteurs.</param>
        /// <param name="findClip">
        /// <see cref="AudioClipCatalog.Find"/>. Les clips introuvables sont tous signalés ici, en une seule erreur.
        /// </param>
        public void Initialize(AudioTable table, IRandom random, Func<string, AudioClip?> findClip)
        {
            if (_pool != null)
            {
                throw new InvalidOperationException("Service audio déjà initialisé.");
            }

            Dictionary<string, AudioClip> clips = FindClips(table, findClip);
            List<string> missing = table.MissingClips(clips.Keys);
            if (missing.Count > 0)
            {
                Debug.LogError($"Sons muets, clips absents : {string.Join(" ; ", missing)}", this);
            }

            _random = random;
            _events = new AudioEvent[table.Events.Count];
            for (int i = 0; i < _events.Length; i++)
            {
                _events[i] = new AudioEvent(table.Events[i], ClipsOf(table.Events[i], clips));
                _eventIndex.Add(table.Events[i].Id, i);
            }

            _pool = new VoicePool(EffectVoices, _events.Length);
            _effects = new AudioSource[EffectVoices];
            _effectGains = new float[EffectVoices];
            _stopping = new bool[EffectVoices];
            for (int i = 0; i < EffectVoices; i++)
            {
                _effects[i] = CreateSource();
            }

            _ambiences = new Ambience[table.Ambiences.Count];
            for (int i = 0; i < _ambiences.Length; i++)
            {
                _ambiences[i] = CreateAmbience(table.Ambiences[i]);
            }
        }

        public void SetListener(float x, float l)
        {
            _listenerX = x;
            _listenerL = l;
        }

        public bool Play(string eventId) => Trigger(eventId, 0f, 0f, localized: false);

        public bool PlayAt(string eventId, float x, float l) => Trigger(eventId, x, l, localized: true);

        public void Stop(string eventId)
        {
            if (_pool == null || !TryFind(eventId, out int index))
            {
                return;
            }

            for (int voice = 0; voice < _effects.Length; voice++)
            {
                if (_pool.IsPlaying(voice, index))
                {
                    _pool.EndWithin(voice, StopFadeSeconds);
                    _stopping[voice] = true;
                }
            }
        }

        public void StopEffects()
        {
            _pool?.Clear();
            for (int voice = 0; voice < _effects.Length; voice++)
            {
                _effects[voice].Stop();
                _stopping[voice] = false;
            }
        }

        private void Update()
        {
            if (_pool == null)
            {
                return;
            }

            // Temps réel : seul EffectsPaused suspend les effets, pas l'échelle de temps du jeu. Borné, car au retour
            // dans la fenêtre l'image peut compter toute l'absence, pendant laquelle les sons étaient suspendus.
            float deltaSeconds = Mathf.Min(Time.unscaledDeltaTime, Time.maximumDeltaTime);
            if (!_effectsPaused)
            {
                _pool.Tick(deltaSeconds);
                FadeStoppingEffects(_pool);
            }

            if (_ambienceActive)
            {
                float busGain = AudioRules.SliderGain(_master) * AudioRules.SliderGain(_ambienceVolume);
                for (int i = 0; i < _ambiences.Length; i++)
                {
                    UpdateAmbience(_ambiences[i], busGain, deltaSeconds);
                }
            }
        }

        private bool Trigger(string eventId, float x, float l, bool localized)
        {
            if (!TryFind(eventId, out int index))
            {
                return false;
            }

            AudioEvent audioEvent = _events[index];
            AudioEventDefinition definition = audioEvent.Definition;
            if (_pool == null || audioEvent.Clips.Length == 0 || !_pool.CanTrigger(index, definition.MinInterval))
            {
                return false;
            }

            float gain = definition.Volume;
            float pan = 0f;
            if (localized)
            {
                gain *= AudioRules.Attenuation(x - _listenerX, l - _listenerL, definition.Near, definition.Far);
                pan = AudioRules.Pan(x - _listenerX);
                if (gain <= 0f)
                {
                    return false;
                }
            }

            AudioClip clip = NextClip(audioEvent);
            float pitch = AudioRules.Range(definition.PitchMin, definition.PitchMax, _random);
            float offset = Mathf.Min(definition.StartOffset, clip.length);
            int voice = _pool.Acquire(index, definition.MaxVoices, (clip.length - offset) / pitch);

            _effectGains[voice] = gain;
            _stopping[voice] = false;
            AudioSource source = _effects[voice];
            source.volume = gain * EffectsGain();
            source.panStereo = pan;
            StartSource(source, clip, pitch, offset);
            return true;
        }

        private bool TryFind(string eventId, out int index)
        {
            if (_eventIndex.TryGetValue(eventId, out index))
            {
                return true;
            }

            Debug.LogWarning($"Événement audio inconnu : {eventId}", this);
            return false;
        }

        private void FadeStoppingEffects(VoicePool pool)
        {
            float busGain = EffectsGain();
            for (int voice = 0; voice < _effects.Length; voice++)
            {
                if (!_stopping[voice])
                {
                    continue;
                }

                if (pool.IsActive(voice))
                {
                    _effects[voice].volume = _effectGains[voice] * busGain * pool.Remaining(voice) / StopFadeSeconds;
                }
                else
                {
                    _effects[voice].Stop();
                    _stopping[voice] = false;
                }
            }
        }

        private void UpdateAmbience(Ambience ambience, float busGain, float deltaSeconds)
        {
            AudioEventDefinition definition = ambience.Event.Definition;
            bool loops = definition.PauseMax <= 0f;
            ambience.Voices.Update(_listenerX, _listenerL);

            for (int v = 0; v < ambience.Sources.Length; v++)
            {
                AudioSource source = ambience.Sources[v];
                int emitter = ambience.Voices.EmitterOf(v);
                if (emitter != ambience.Playing[v])
                {
                    source.Stop();
                    ambience.Playing[v] = emitter;
                    ambience.NextStart[v] = 0f;
                }

                if (emitter == AmbienceVoices.None)
                {
                    continue;
                }

                source.volume = definition.Volume * busGain * ambience.Voices.Gain(v);
                source.panStereo = ambience.Voices.Pan(v);

                if (loops)
                {
                    if (!source.isPlaying)
                    {
                        // Départ à un endroit quelconque : deux feux voisins ne crépitent pas à l'unisson.
                        AudioClip clip = NextClip(ambience.Event);
                        float offset = clip.length * (float)_random.NextDouble();
                        StartSource(source, clip, AudioRules.Range(definition.PitchMin, definition.PitchMax, _random), offset);
                    }

                    continue;
                }

                ambience.NextStart[v] -= deltaSeconds;
                if (ambience.NextStart[v] <= 0f)
                {
                    AudioClip clip = NextClip(ambience.Event);
                    float pitch = AudioRules.Range(definition.PitchMin, definition.PitchMax, _random);
                    float pause = AudioRules.Range(definition.PauseMin, definition.PauseMax, _random);
                    float offset = Mathf.Min(definition.StartOffset, clip.length);
                    ambience.NextStart[v] = ((clip.length - offset) / pitch) + pause;
                    StartSource(source, clip, pitch, offset);
                }
            }
        }

        private AudioClip NextClip(AudioEvent audioEvent)
        {
            audioEvent.LastClip = AudioRules.PickVariation(audioEvent.Clips.Length, audioEvent.LastClip, _random);
            return audioEvent.Clips[audioEvent.LastClip];
        }

        private static void StartSource(AudioSource source, AudioClip clip, float pitch, float offset)
        {
            source.clip = clip;
            source.pitch = pitch;
            source.Play();
            source.timeSamples = Mathf.Clamp((int)(offset * clip.frequency), 0, clip.samples - 1);
        }

        private float EffectsGain() => AudioRules.SliderGain(_master) * AudioRules.SliderGain(_effectsVolume);

        private void RefreshEffects()
        {
            float busGain = EffectsGain();
            for (int i = 0; i < _effects.Length; i++)
            {
                if (!_stopping[i])
                {
                    _effects[i].volume = _effectGains[i] * busGain;
                }
            }
        }

        private static Dictionary<string, AudioClip> FindClips(AudioTable table, Func<string, AudioClip?> findClip)
        {
            var clips = new Dictionary<string, AudioClip>(StringComparer.Ordinal);
            foreach (string name in table.Events.SelectMany(e => e.Clips).Distinct())
            {
                AudioClip? clip = findClip(name);
                if (clip != null)
                {
                    clips.Add(name, clip);
                }
            }

            return clips;
        }

        private static AudioClip[] ClipsOf(AudioEventDefinition definition, Dictionary<string, AudioClip> available)
        {
            var clips = new List<AudioClip>(definition.Clips.Count);
            foreach (string name in definition.Clips)
            {
                if (available.TryGetValue(name, out AudioClip? clip))
                {
                    clips.Add(clip);
                }
            }

            return clips.ToArray();
        }

        private Ambience CreateAmbience(AmbienceDefinition definition)
        {
            AudioEvent audioEvent = _events[_eventIndex[definition.Event]];
            // Sans clip, aucun émetteur : l'ambiance reste muette.
            int count = audioEvent.Clips.Length > 0 ? definition.Emitters.Count : 0;
            var x = new float[count];
            var l = new float[count];
            for (int i = 0; i < count; i++)
            {
                x[i] = definition.Emitters[i].X;
                l[i] = definition.Emitters[i].L;
            }

            AudioEventDefinition e = audioEvent.Definition;
            var ambience = new Ambience(audioEvent, new AmbienceVoices(x, l, e.Near, e.Far, e.MaxVoices));
            for (int v = 0; v < ambience.Sources.Length; v++)
            {
                ambience.Sources[v] = CreateSource();
                ambience.Sources[v].loop = e.PauseMax <= 0f;
                ambience.Playing[v] = AmbienceVoices.None;
            }

            return ambience;
        }

        private AudioSource CreateSource()
        {
            AudioSource source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            source.dopplerLevel = 0f;
            return source;
        }

        private sealed class AudioEvent
        {
            public AudioEvent(AudioEventDefinition definition, AudioClip[] clips)
            {
                Definition = definition;
                Clips = clips;
            }

            public AudioEventDefinition Definition { get; }

            public AudioClip[] Clips { get; }

            public int LastClip { get; set; } = -1;
        }

        private sealed class Ambience
        {
            public Ambience(AudioEvent audioEvent, AmbienceVoices voices)
            {
                Event = audioEvent;
                Voices = voices;
                Sources = new AudioSource[voices.VoiceCount];
                Playing = new int[voices.VoiceCount];
                NextStart = new float[voices.VoiceCount];
            }

            public AudioEvent Event { get; }

            public AmbienceVoices Voices { get; }

            public AudioSource[] Sources { get; }

            /// <summary>Émetteur en cours de lecture sur chaque voix.</summary>
            public int[] Playing { get; }

            /// <summary>Temps restant avant la prochaine lecture, pour les ambiances à pauses.</summary>
            public float[] NextStart { get; }
        }
    }
}
