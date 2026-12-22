using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace RpgEmpire.Runtime.Animation
{
    /// <summary>
    /// Affiche un personnage ou un petit objet à calques avec un seul GameObject et un seul appel de dessin.
    /// L'origine de l'objet est aux pieds, au sol : le shader RpgEmpire/Character en déduit l'ordre de profondeur.
    /// La troisième coordonnée d'UV donne le niveau de tri constant d'un calque de sol ; 0 : trié depuis les pieds.
    /// La frame passe par les UV du maillage et non par un MaterialPropertyBlock, qui sortirait le rendu du
    /// SRP Batcher. Le matériau est partagé et le maillage n'est réécrit qu'au changement de frame.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class CharacterSpriteRenderer : MonoBehaviour
    {
        [SerializeField] private CharacterSpriteAsset _asset = null!;

        [Tooltip("Avance seul avec Time.deltaTime. À couper si un système appelle Tick.")]
        [SerializeField] private bool _autoTick = true;

        private MeshRenderer _meshRenderer = null!;
        private Mesh _mesh = null!;
        private Vector3[] _uvs = null!;
        private SpriteAnimator? _animator;
        private SpriteQuadLayout _layout;
        private int _shownClip = -1;

        public CharacterSpriteAsset Asset => _asset;

        /// <summary>État de lecture, disponible après <see cref="Initialize"/>.</summary>
        public SpriteAnimator Animator =>
            _animator ?? throw new InvalidOperationException($"{name} : aucun personnage affecté.");

        public bool AutoTick
        {
            get => _autoTick;
            set => _autoTick = value;
        }

        /// <summary>Affecte ou remplace le personnage affiché.</summary>
        public void Initialize(CharacterSpriteAsset character, SpriteDirection direction = SpriteDirection.Down)
        {
            _asset = character;
            _layout = character.Layout;
            _animator = new SpriteAnimator(character.Clips, ClipIds.Idle, direction);
            _shownClip = -1;
            BuildMesh(character.MaxLayerCount);
            _meshRenderer.sharedMaterial = character.Material;
            _meshRenderer.shadowCastingMode = character.Lit ? ShadowCastingMode.On : ShadowCastingMode.Off;
            _meshRenderer.receiveShadows = character.Lit;
            Refresh();
        }

        /// <inheritdoc cref="SpriteAnimator.Play"/>
        public void Play(string clipId, SpriteDirection direction, bool restart = false)
        {
            if (Animator.Play(clipId, direction, restart))
            {
                Refresh();
            }
        }

        public void Tick(float deltaSeconds)
        {
            if (Animator.Tick(deltaSeconds))
            {
                Refresh();
            }
        }

        private void Awake()
        {
            if (_asset != null && _animator == null)
            {
                Initialize(_asset);
            }
        }

        private void Update()
        {
            if (_autoTick && _animator != null)
            {
                Tick(Time.deltaTime);
            }
        }

        private void OnDestroy()
        {
            if (_mesh != null)
            {
                Destroy(_mesh);
            }
        }

        private void BuildMesh(int layerCount)
        {
            if (_mesh == null)
            {
                _mesh = new Mesh { name = "Character sprite", hideFlags = HideFlags.DontSave };
                _mesh.MarkDynamic();
                _meshRenderer = GetComponent<MeshRenderer>();
                GetComponent<MeshFilter>().sharedMesh = _mesh;
            }

            int vertexCount = layerCount * SpriteQuadLayout.VerticesPerLayer;
            var positions = new Vector3[vertexCount];
            var normals = new Vector3[vertexCount];
            _uvs = new Vector3[vertexCount];
            for (int i = 0; i < vertexCount; i++)
            {
                _layout.GetPosition(i / SpriteQuadLayout.VerticesPerLayer, i % SpriteQuadLayout.VerticesPerLayer,
                    out float x, out float y, out float z);
                positions[i] = new Vector3(x, y, z);
                // Même normale partout, rabat compris : l'éclairage reste uniforme sur le personnage.
                normals[i] = Vector3.back;
            }

            _mesh.Clear();
            _mesh.indexFormat = IndexFormat.UInt16;
            _mesh.SetVertices(positions);
            _mesh.SetNormals(normals);
            _mesh.SetUVs(0, _uvs);

            var indices = new ushort[layerCount * SpriteQuadLayout.IndicesPerLayer];
            for (int layer = 0; layer < layerCount; layer++)
            {
                SpriteQuadLayout.WriteIndices(layer, indices);
            }

            _mesh.SetTriangles(indices, 0);
        }

        private void Refresh()
        {
            int clipIndex = Animator.ClipIndex;
            int[] layerRows = _asset.GetLayerRows(clipIndex);
            if (clipIndex != _shownClip)
            {
                // Les calques absents du clip (outils hors attaque) sont les derniers : on dessine moins d'indices.
                _mesh.SetSubMesh(0, new SubMeshDescriptor(0, layerRows.Length * SpriteQuadLayout.IndicesPerLayer)
                {
                    vertexCount = layerRows.Length * SpriteQuadLayout.VerticesPerLayer,
                    bounds = _mesh.bounds,
                }, MeshUpdateFlags.DontRecalculateBounds);
                _shownClip = clipIndex;
            }

            SpriteCell cell = Animator.Cell;
            Vector2 cellUv = _asset.CellUv;
            float level = _asset.FirstLayerLevel;
            int uvIndex = 0;
            foreach (int firstRow in layerRows)
            {
                var layerCell = new SpriteCell(firstRow + cell.Row, cell.Column);
                for (int vertex = 0; vertex < SpriteQuadLayout.VerticesPerLayer; vertex++)
                {
                    _layout.GetUv(layerCell, cellUv.x, cellUv.y, vertex, out float u, out float v);
                    _uvs[uvIndex++] = new Vector3(u, v, level);
                }

                level = 0f;
            }

            _mesh.SetUVs(0, _uvs);
        }
    }
}
