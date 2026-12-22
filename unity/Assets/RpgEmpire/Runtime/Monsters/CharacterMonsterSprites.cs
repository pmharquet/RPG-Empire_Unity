using System;
using System.Collections.Generic;
using RpgEmpire.Domain.Combat;
using RpgEmpire.Domain.Common;
using RpgEmpire.Domain.Monsters;
using RpgEmpire.Domain.World;
using RpgEmpire.Runtime.Animation;
using RpgEmpire.Runtime.Player;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace RpgEmpire.Runtime.Monsters
{
    /// <summary>Monstres affichés avec les personnages importés par Runtime/Animation.</summary>
    public sealed class CharacterMonsterSprites : IMonsterSpriteFactory, IDisposable
    {
        private readonly CharacterSpriteLibrary _library;
        private readonly MonsterMaterials _materials;
        private readonly IGroundHeight _ground;
        private readonly Transform _parent;
        private readonly Mesh _frame;
        private readonly Mesh _gauge;

        /// <param name="library">Contient un personnage par type de monstre, au même identifiant.</param>
        /// <param name="parent">Objet de la scène qui porte les monstres.</param>
        public CharacterMonsterSprites(
            CharacterSpriteLibrary library, MonsterMaterials materials, IGroundHeight ground, Transform parent)
        {
            _library = library;
            _materials = materials;
            _ground = ground;
            _parent = parent;
            _frame = FlatQuad("Monster health frame", MonsterPlacement.FrameSize);
            _gauge = FlatQuad("Monster health gauge", MonsterPlacement.GaugeSize);
        }

        public TileVector FeetOffsetOf(string typeId)
        {
            Vector2 offset = _library.Get(typeId).FeetOffset;
            return new TileVector(offset.x, offset.y);
        }

        public IMonsterSprite Create(MonsterDefinition definition) => new Sprite(this, definition);

        /// <summary>Libère les maillages partagés, après les monstres.</summary>
        public void Dispose()
        {
            Object.Destroy(_frame);
            Object.Destroy(_gauge);
        }

        private static Mesh FlatQuad(string name, Vector2 size) => new Mesh
        {
            name = name,
            vertices = new[]
            {
                new Vector3(0f, 0f, 0f), new Vector3(size.x, 0f, 0f),
                new Vector3(0f, 0f, size.y), new Vector3(size.x, 0f, size.y),
            },
            uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f) },
            normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up },
            triangles = new[] { 0, 2, 1, 1, 2, 3 },
        };

        private sealed class Sprite : IMonsterSprite
        {
            private static readonly string[] ClipNames =
                { ClipIds.Idle, ClipIds.Run, ClipIds.Attack, ClipIds.Hurt, ClipIds.Death };

            private readonly IGroundHeight _ground;
            private readonly GameObject _object;
            private readonly CharacterVisual _visual;
            private readonly MeshRenderer[] _bodyAndShadow;
            private readonly GameObject _frame;
            private readonly GameObject _gauge;
            private readonly Vector2 _feetOffset;
            private readonly float[] _durations = new float[ClipNames.Length];
            private float _health = -1f;

            public Sprite(CharacterMonsterSprites owner, MonsterDefinition definition)
            {
                _ground = owner._ground;
                _object = new GameObject("Monster " + definition.Id);
                _object.transform.SetParent(owner._parent, false);

                CharacterSpriteAsset asset = owner._library.Get(definition.Id);
                _feetOffset = asset.FeetOffset;
                CharacterSpriteRenderer sprite = _object.AddComponent<CharacterSpriteRenderer>();
                sprite.Initialize(asset);
                _visual = new CharacterVisual(sprite, owner._materials.Shadow);

                // Avant la barre de vie, que le clignotement de la mort ne concerne pas.
                _bodyAndShadow = _object.GetComponentsInChildren<MeshRenderer>(true);
                SpriteClipSet clips = asset.Clips;
                for (int i = 0; i < ClipNames.Length; i++)
                {
                    string name = ClipNames[i];
                    _durations[i] = clips.Contains(name) ? (float)clips[clips.IndexOf(name)].Duration : 0f;
                }

                _frame = AddFlat("Health frame", owner._frame, owner._materials.HealthFrame);
                _gauge = AddFlat("Health gauge", owner._gauge, owner._materials.HealthGauge);

                // Éteint seulement ici : Unity n'appelle OnDestroy, qui libère le maillage, que sur un objet qui a
                // déjà été actif.
                _object.SetActive(false);
            }

            public float DurationOf(MonsterClip clip) => _durations[(int)clip];

            public void SetActive(bool isActive) => _object.SetActive(isActive);

            public void Show(MonsterClip clip, MonsterFacing facing, bool restart) =>
                _visual.Show(PlayerState.Standing, ClipNames[(int)clip], FacingOf(facing), restart);

            public void Animate(float deltaSeconds) => _visual.Animate(deltaSeconds);

            public void SetFlash(bool isFlashing) => _visual.SetFlash(isFlashing);

            public void SetVisible(bool isVisible)
            {
                foreach (MeshRenderer part in _bodyAndShadow)
                {
                    part.enabled = isVisible;
                }
            }

            public void SetHealth(float ratio)
            {
                if (ratio == _health)
                {
                    return;
                }

                _health = ratio;
                _frame.SetActive(ratio > 0f);
                _gauge.SetActive(ratio > 0f);
                _gauge.transform.localScale = new Vector3(ratio, 1f, 1f);
            }

            public void PlaceAt(MapPosition feet, int rank)
            {
                MapPosition snapped = feet.SnappedToPixel();
                float ground = _ground.HeightAt(snapped);
                _object.transform.position = MonsterPlacement.Body(snapped, ground, rank);
                _frame.transform.localPosition = MonsterPlacement.Frame(_feetOffset, ground, rank);
                _gauge.transform.localPosition = MonsterPlacement.Gauge(_feetOffset, ground, rank);
            }

            public void Dispose()
            {
                _visual.Dispose();
                Object.Destroy(_object);
            }

            private static Facing FacingOf(MonsterFacing facing) => facing switch
            {
                MonsterFacing.Down => Facing.Down,
                MonsterFacing.Up => Facing.Up,
                MonsterFacing.Left => Facing.Left,
                MonsterFacing.Right => Facing.Right,
                _ => throw new ArgumentOutOfRangeException(nameof(facing)),
            };

            private GameObject AddFlat(string name, Mesh mesh, Material material)
            {
                var part = new GameObject(name);
                part.transform.SetParent(_object.transform, false);
                part.AddComponent<MeshFilter>().sharedMesh = mesh;
                MeshRenderer renderer = part.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                return part;
            }
        }
    }
}
