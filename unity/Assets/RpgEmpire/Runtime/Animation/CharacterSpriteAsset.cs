using System;
using System.Collections.Generic;
using UnityEngine;

namespace RpgEmpire.Runtime.Animation
{
    /// <summary>
    /// Clips, atlas et pivot d'un personnage ou d'un petit objet du monde. Généré depuis Data/animations.json par
    /// CharacterSpriteImporter : ne pas modifier à la main.
    /// </summary>
    public sealed class CharacterSpriteAsset : ScriptableObject
    {
        [Serializable]
        public sealed class ClipData
        {
            public string id = null!;
            public bool loop;
            public float[] durations = null!;

            /// <summary>Première ligne d'atlas de chaque calque dessiné, du fond vers l'avant.</summary>
            public int[] layerRows = null!;

            /// <summary>Cases du calque (x = colonne, y = ligne) ; vide si l'orientation n'existe pas.</summary>
            public Vector2Int[] down = null!;
            public Vector2Int[] up = null!;
            public Vector2Int[] left = null!;
            public Vector2Int[] right = null!;
        }

        [SerializeField] private string _characterId = null!;
        [SerializeField] private Material _material = null!;
        [SerializeField] private Vector2Int _cellSize;
        [SerializeField] private Vector2 _cellUv;
        [SerializeField] private bool _hasFlatLayer;
        [SerializeField] private bool _isFlatLayerGround;
        [SerializeField] private bool _lit;
        [SerializeField] private float _unitsPerPixel;
        [SerializeField] private Vector2 _pivot;
        [SerializeField] private Vector2 _feetOffset;
        [SerializeField] private float _height;
        [SerializeField] private bool _restartOnTurn;
        [SerializeField] private ClipData[] _clips = null!;

        private SpriteClipSet? _clipSet;

        public string CharacterId => _characterId;

        /// <summary>Des pieds par rapport à la position du jeu Java, en tuiles, axe y vers le haut.</summary>
        public Vector2 FeetOffset => _feetOffset;

        /// <summary>Hauteur du personnage au repos, en unités : pour la barre de vie ou l'invite F.</summary>
        public float Height => _height;

        public SpriteQuadLayout Layout =>
            new SpriteQuadLayout(_cellSize.x, _cellSize.y, _pivot.x, _pivot.y, _unitsPerPixel, _hasFlatLayer);

        /// <summary>Matériau de l'atlas, partagé par toutes les instances.</summary>
        public Material Material => _material;

        /// <summary>Niveau de tri constant du premier calque ; 0 s'il est trié avec le reste du personnage.</summary>
        public float FirstLayerLevel => _isFlatLayerGround ? SpriteQuadLayout.GroundLevel : 0f;

        /// <summary>Taille d'une case dans l'espace UV.</summary>
        public Vector2 CellUv => _cellUv;

        /// <summary>Faux pour les repères (invite F, exclamation, barre de vie) : ni lumière ni ombre.</summary>
        public bool Lit => _lit;

        public SpriteClipSet Clips => _clipSet ??= BuildClips();

        public int MaxLayerCount
        {
            get
            {
                int max = 0;
                foreach (ClipData clip in _clips)
                {
                    max = Mathf.Max(max, clip.layerRows.Length);
                }

                return max;
            }
        }

        public int[] GetLayerRows(int clipIndex) => _clips[clipIndex].layerRows;

        /// <summary>Remplit l'asset ; réservé à l'import.</summary>
        public void SetData(string id, Material atlas, Vector2Int cell, Vector2 uvSize, float unitsPerArtPixel,
            Vector2 feetPivot, Vector2 offset, float idleHeight, bool restartsOnTurn, bool flatFirstLayer,
            bool isLit, ClipData[] clipData, bool isFlatLayerGround = false)
        {
            _characterId = id;
            _material = atlas;
            _cellSize = cell;
            _cellUv = uvSize;
            _hasFlatLayer = flatFirstLayer;
            _isFlatLayerGround = isFlatLayerGround;
            _lit = isLit;
            _unitsPerPixel = unitsPerArtPixel;
            _pivot = feetPivot;
            _feetOffset = offset;
            _height = idleHeight;
            _restartOnTurn = restartsOnTurn;
            _clips = clipData;
            _clipSet = null;
        }

        private void OnEnable() => _clipSet = null;

        private SpriteClipSet BuildClips()
        {
            var result = new List<SpriteClip>(_clips.Length);
            foreach (ClipData clip in _clips)
            {
                SpriteCell[]?[] cells = new SpriteCell[SpriteClip.DirectionCount][];
                cells[(int)SpriteDirection.Down] = ToCells(clip.down);
                cells[(int)SpriteDirection.Up] = ToCells(clip.up);
                cells[(int)SpriteDirection.Left] = ToCells(clip.left);
                cells[(int)SpriteDirection.Right] = ToCells(clip.right);
                result.Add(new SpriteClip(clip.id, clip.loop, clip.durations, cells));
            }

            return new SpriteClipSet(result, _restartOnTurn);
        }

        private static SpriteCell[]? ToCells(Vector2Int[] source)
        {
            if (source.Length == 0)
            {
                return null;
            }

            var cells = new SpriteCell[source.Length];
            for (int i = 0; i < source.Length; i++)
            {
                cells[i] = new SpriteCell(source[i].y, source[i].x);
            }

            return cells;
        }
    }
}
