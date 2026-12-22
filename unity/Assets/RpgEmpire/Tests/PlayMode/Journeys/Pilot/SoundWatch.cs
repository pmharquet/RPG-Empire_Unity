using System;
using System.Collections.Generic;
using System.Linq;

namespace RpgEmpire.Tests.PlayMode.Journeys
{
    /// <summary>
    /// Écoute tout le parcours et rapproche, image par image, chaque son qui part de ce qui l'a causé. Échoue au premier
    /// son manquant, en trop, en retard, ou joué au mauvais volume ou à la mauvaise hauteur.
    /// </summary>
    public sealed class SoundWatch
    {
        // Une image d'écart : le jeu et ses sons n'ont pas à se mettre à jour dans un ordre précis.
        private const int SlackFrames = 1;

        // Un son repris repart d'où il était ; un son relancé en est loin.
        private const float JumpSeconds = 0.1f;

        // Coup le plus faible du jeu, celui du gobelin. Sans armure, perdre moins, c'est avoir paré.
        private const int WeakestHit = 10;

        private readonly Pilot _pilot;
        private readonly ISoundView _view;
        private readonly Dictionary<int, Track> _tracks = new Dictionary<int, Track>();
        private readonly Dictionary<SoundCue, int> _heard = new Dictionary<SoundCue, int>();
        private readonly Dictionary<SoundCue, float> _lastCause = new Dictionary<SoundCue, float>();
        private readonly List<Cause> _causes = new List<Cause>();
        private readonly List<Start> _starts = new List<Start>();
        private int[] _monsterHealth = Array.Empty<int>();
        private int _playerHealth;
        private int _deaths;
        private string _attack = string.Empty;

        public SoundWatch(Pilot pilot, ISoundView view)
        {
            _pilot = pilot ?? throw new ArgumentNullException(nameof(pilot));
            _view = view ?? throw new ArgumentNullException(nameof(view));
            pilot.FrameEnded += OnFrameEnded;
        }

        /// <summary>Heure du dernier coup reçu, paré ou non ; négative s'il n'y en a pas eu.</summary>
        public float LastStrike { get; private set; } = -1f;

        /// <summary>Distance du plus lointain monstre entendu, en tuiles.</summary>
        public float FarthestMonster { get; private set; }

        /// <summary>Nombre de fois où ce son est parti.</summary>
        public int Heard(SoundCue cue) => _heard.TryGetValue(cue, out int count) ? count : 0;

        /// <summary>Sources qui jouent ce son en ce moment.</summary>
        public IReadOnlyList<SoundSource> Playing(SoundCue cue) =>
            _view.Sources.Where(source => source.IsPlaying && source.Clip == cue.Clip).ToArray();

        /// <summary>Dernier point de lecture de ce son pendant qu'il jouait, en secondes.</summary>
        public float LastPosition(SoundCue cue) => _tracks.Values
            .Where(track => track.Source.Clip == cue.Clip)
            .OrderBy(track => track.Frame)
            .Last().Source.Position;

        public void CheckSilence(string when)
        {
            SoundSource[] playing = _view.Sources.Where(source => source.IsPlaying).ToArray();
            Pilot.Check(playing.Length == 0, $"aucun son {when}, pas {string.Join(", ", playing)}");
        }

        private void OnFrameEnded()
        {
            NoteCauses();
            NoteStarts();
            Match();
        }

        private void NoteCauses()
        {
            if (!_pilot.View.HasGame)
            {
                _monsterHealth = Array.Empty<int>();
                _playerHealth = 0;
                _deaths = _pilot.Deaths;
                _attack = string.Empty;
                return;
            }

            PlayerView player = _pilot.View.Player;
            if (player.AttackId != _attack && player.AttackId.Length > 0)
            {
                Expect(SoundCue.OfAttack(player.AttackId), 0f);
            }

            IReadOnlyList<MonsterView> monsters = _pilot.View.Monsters;
            for (int i = 0; i < _monsterHealth.Length; i++)
            {
                if (monsters[i].Health < _monsterHealth[i])
                {
                    Expect(
                        monsters[i].IsAlive ? SoundCue.Hit : SoundCue.Death,
                        monsters[i].Center.DistanceTo(player.Position));
                }
            }

            if (_pilot.Deaths > _deaths)
            {
                Expect(SoundCue.PlayerDeath, 0f);
            }
            else if (player.Health < _playerHealth)
            {
                Expect(_playerHealth - player.Health < WeakestHit ? SoundCue.Parry : SoundCue.Hurt, 0f);
                LastStrike = _view.Now;
            }

            _attack = player.AttackId;
            _monsterHealth = monsters.Select(monster => monster.Health).ToArray();
            _playerHealth = player.Health;
            _deaths = _pilot.Deaths;
        }

        private void Expect(SoundCue cue, float distance)
        {
            float volume = cue.VolumeAt(distance);
            bool isRepeated = _lastCause.TryGetValue(cue, out float last) && _view.Now - last < cue.MinInterval;
            if (volume > 0f && !isRepeated)
            {
                _lastCause[cue] = _view.Now;
                _causes.Add(new Cause(cue, volume, distance, _pilot.Frame));
            }
        }

        private void NoteStarts()
        {
            foreach (SoundSource source in _view.Sources)
            {
                bool isKnown = _tracks.TryGetValue(source.Id, out Track track);
                if (!source.IsPlaying)
                {
                    if (isKnown)
                    {
                        _tracks[source.Id] = new Track(track.Source, track.Frame, false);
                    }

                    continue;
                }

                if (!isKnown || IsStart(source, track))
                {
                    NoteStart(source);
                }

                _tracks[source.Id] = new Track(source, _pilot.Frame, true);
            }
        }

        private static bool IsStart(SoundSource source, Track track)
        {
            if (source.Clip != track.Source.Clip)
            {
                return true;
            }

            float jump = source.Position - track.Source.Position;
            return track.IsPlaying ? !source.Loops && jump < -JumpSeconds : Math.Abs(jump) > JumpSeconds;
        }

        private void NoteStart(SoundSource source)
        {
            SoundCue? surrounding = SoundCue.Surroundings.FirstOrDefault(cue => cue.Clip == source.Clip);
            if (surrounding == null)
            {
                _starts.Add(new Start(source, _pilot.Frame));
                return;
            }

            Pilot.Check(surrounding.HasPitch(source.Pitch), $"hauteur de {surrounding}, pas {source}");
            if (surrounding == SoundCue.Intro)
            {
                Pilot.CheckEqual(ScreenKind.Intro, _pilot.View.Screen, "écran au départ du son de l'intro");
                Pilot.Check(
                    Math.Abs(source.Volume - surrounding.VolumeAt(0f)) <= surrounding.VolumeTolerance,
                    $"volume de l'intro, pas {source}");
            }

            _heard[surrounding] = Heard(surrounding) + 1;
        }

        private void Match()
        {
            for (int i = _starts.Count - 1; i >= 0; i--)
            {
                SoundSource source = _starts[i].Source;
                int index = _causes.FindIndex(cause => cause.Explains(source));
                if (index >= 0)
                {
                    Cause cause = _causes[index];
                    _heard[cause.Cue] = Heard(cause.Cue) + 1;
                    FarthestMonster = Math.Max(FarthestMonster, cause.Distance);
                    _causes.RemoveAt(index);
                    _starts.RemoveAt(i);
                }
            }

            int oldest = _pilot.Frame - SlackFrames;
            if (_starts.Any(start => start.Frame <= oldest) || _causes.Any(cause => cause.Frame <= oldest))
            {
                throw new JourneyFailure(
                    $"Sons attendus : {Describe(_causes)} ; "
                    + $"sons partis : {Describe(_starts.Select(start => start.Source))}");
            }
        }

        private static string Describe<T>(IEnumerable<T> sounds)
        {
            string text = string.Join(", ", sounds);
            return text.Length > 0 ? text : "aucun";
        }

        private readonly struct Track
        {
            public Track(SoundSource source, int frame, bool isPlaying)
            {
                Source = source;
                Frame = frame;
                IsPlaying = isPlaying;
            }

            /// <summary>Dernier état de la source pendant qu'elle jouait.</summary>
            public SoundSource Source { get; }

            public int Frame { get; }

            /// <summary>Vrai si elle jouait encore à l'image précédente.</summary>
            public bool IsPlaying { get; }
        }

        private readonly struct Start
        {
            public Start(SoundSource source, int frame)
            {
                Source = source;
                Frame = frame;
            }

            public SoundSource Source { get; }

            public int Frame { get; }
        }

        private readonly struct Cause
        {
            private readonly float _volume;

            public Cause(SoundCue cue, float volume, float distance, int frame)
            {
                Cue = cue;
                _volume = volume;
                Distance = distance;
                Frame = frame;
            }

            public SoundCue Cue { get; }

            public float Distance { get; }

            public int Frame { get; }

            public bool Explains(SoundSource source) =>
                source.Clip == Cue.Clip
                && Cue.HasPitch(source.Pitch)
                && Math.Abs(source.Volume - _volume) <= Cue.VolumeTolerance;

            public override string ToString() => $"{Cue} (volume {_volume:0.00})";
        }
    }
}
