using System;
using System.Collections.Generic;
using NUnit.Framework;
using RpgEmpire.Domain.Common;
using RpgEmpire.Runtime.Animation;
using RpgEmpire.Runtime.App;
using RpgEmpire.Runtime.Audio;
using RpgEmpire.Runtime.Player;
using RpgEmpire.Tests.PlayMode.App;
using UnityEngine;
using Object = UnityEngine.Object;

namespace RpgEmpire.Tests.PlayMode.Journeys
{
    /// <summary>Lit l'image du joueur et les sources sonores de la scène, sans rien y changer.</summary>
    internal sealed class PlayerWitness : IPlayerWitness
    {
        private readonly List<string> _started = new List<string>();
        private AudioSource[] _sources = Array.Empty<AudioSource>();
        private Voice[] _voices = Array.Empty<Voice>();
        private CharacterSpriteRenderer? _sprite;

        public float Seconds => Time.time;

        public string Clip => Sprite.Animator.Clip.Id;

        public LookDirection Direction
        {
            get
            {
                switch (Sprite.Animator.Direction)
                {
                    case SpriteDirection.Up: return LookDirection.Up;
                    case SpriteDirection.Left: return LookDirection.Left;
                    case SpriteDirection.Right: return LookDirection.Right;
                    default: return LookDirection.Down;
                }
            }
        }

        /// <summary>Compté sur les triangles réellement envoyés au rendu.</summary>
        public int DrawnLayers =>
            (int)(Sprite.GetComponent<MeshFilter>().sharedMesh.GetIndexCount(0) / SpriteQuadLayout.IndicesPerLayer);

        // Le joueur n'existe qu'une fois la partie commencée.
        private CharacterSpriteRenderer Sprite
        {
            get
            {
                if (_sprite == null)
                {
                    PlayerActor player = Object.FindAnyObjectByType<PlayerActor>();
                    Pilot.Check(player != null, "le joueur est dans la scène");
                    _sprite = player!.GetComponent<CharacterSpriteRenderer>();
                }

                return _sprite!;
            }
        }

        public IReadOnlyList<string> TakeStartedSounds()
        {
            if (_sources.Length == 0)
            {
                AudioService service = Object.FindAnyObjectByType<AudioService>();
                Pilot.Check(service != null, "le service audio est dans la scène");
                _sources = service!.GetComponents<AudioSource>();
                _voices = new Voice[_sources.Length];
            }

            _started.Clear();
            for (int i = 0; i < _sources.Length; i++)
            {
                AudioSource source = _sources[i];
                Voice before = _voices[i];
                var now = new Voice(source.isPlaying ? source.clip : null, source.timeSamples);
                _voices[i] = now;

                // Une source réutilisée repart en arrière dans le même clip.
                bool hasStarted = now.Clip != null && (now.Clip != before.Clip || now.Sample < before.Sample);
                if (hasStarted && source.volume > 0f)
                {
                    _started.Add(now.Clip!.name);
                }
            }

            return _started;
        }

        public void Photograph(string name, MapPosition around)
        {
            // Une tuile de chaque côté des pieds et la hauteur du personnage.
            var area = new TileArea((int)Math.Floor(around.X) - 1, (int)Math.Floor(around.Row) - 1, 3, 4);
            Pilot.Check(!ZonePhoto.Take(area, name).IsUniform, $"l'image {name} montre quelque chose");
        }

        public void Record(string measure) => TestContext.WriteLine(measure);

        private readonly struct Voice
        {
            public Voice(AudioClip? clip, int sample)
            {
                Clip = clip;
                Sample = sample;
            }

            public AudioClip? Clip { get; }

            public int Sample { get; }
        }
    }
}
