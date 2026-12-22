#nullable enable

using RpgEmpire.Domain.Common;
using RpgEmpire.Runtime.Animation;
using UnityEngine;
using UnityEngine.Rendering;

namespace RpgEmpire.Runtime.Interaction
{
    /// <summary>
    /// Invite au-dessus d'une cible. L'image du jeu Java, une touche marquée F, sert telle quelle quand c'est le bon
    /// nom. Sinon la même touche, sans sa lettre et élargie au besoin, la recouvre et porte le nom voulu.
    /// </summary>
    [RequireComponent(typeof(OverheadSprite))]
    public sealed class InteractionPrompt : MonoBehaviour
    {
        /// <summary>Lettre dessinée dans l'image.</summary>
        public const string DrawnLabel = "F";

        // Découpe de key-f.png, en colonnes : deux bords, et une colonne sans trace de la lettre, étirée entre eux.
        private const int ImageColumns = 15;
        private const int EdgeColumns = 5;
        private const int BlankColumn = 9;
        private const int LabelMarginColumns = 4;

        // La lettre dessinée occupe 5 lignes de 2 pixels, centrées 7,5 lignes au-dessus de l'origine.
        private const int FontSize = 14;
        private const float LabelCenterRows = 7.5f;

        // Vers la caméra, sans déplacer l'image : y et z se compensent.
        private static readonly Vector3 InFront = new Vector3(0f, 0.1f, -0.1f);

        private OverheadSprite _image = null!;
        private CharacterSpriteAsset _sprite = null!;
        private GameObject _key = null!;
        private Mesh _keyMesh = null!;
        private TextMesh _text = null!;
        private float _columnSize;

        public bool IsShown { get; private set; }

        /// <summary>Nom affiché, lettre dessinée comprise.</summary>
        public string Label { get; private set; } = DrawnLabel;

        /// <summary>Reste cachée jusqu'au premier <see cref="ShowAt"/>.</summary>
        /// <param name="sprite">Touche marquée F.</param>
        /// <param name="font">Police des autres noms.</param>
        public void Initialize(CharacterSpriteAsset sprite, Font font)
        {
            _sprite = sprite;
            _columnSize = (sprite.Layout.Right - sprite.Layout.Left) / ImageColumns;
            _image = GetComponent<OverheadSprite>();
            _image.Initialize(sprite);

            _key = new GameObject("Key", typeof(MeshFilter), typeof(MeshRenderer));
            _key.transform.SetParent(transform, false);
            _key.transform.localPosition = InFront;
            _keyMesh = new Mesh { name = "Key", hideFlags = HideFlags.DontSave };
            _key.GetComponent<MeshFilter>().sharedMesh = _keyMesh;
            SetMaterial(_key, sprite.Material);

            _text = new GameObject("Label").AddComponent<TextMesh>();
            _text.transform.SetParent(_key.transform, false);
            _text.transform.localPosition = InFront + (LabelCenterRows * _columnSize * Vector3.up);
            _text.font = font;
            _text.fontSize = FontSize;
            _text.anchor = TextAnchor.MiddleCenter;
            _text.color = Color.white;

            // Un pixel de la police pour un pixel de l'image : TextMesh compte dix pixels par unité.
            _text.characterSize = 10f / MapPosition.PixelsPerTile;
            SetMaterial(_text.gameObject, font.material);
            _key.SetActive(false);
        }

        public void SetLabel(string label)
        {
            Label = label;
            if (label != DrawnLabel)
            {
                _text.text = label;
                BuildKey(label);
            }
        }

        /// <summary>Affiche l'invite, bas centré sur ce point de la carte.</summary>
        public void ShowAt(MapPosition position)
        {
            IsShown = true;
            _image.ShowAt(position);
            _key.SetActive(Label != DrawnLabel);
        }

        public void Hide()
        {
            IsShown = false;
            _image.Hide();
            _key.SetActive(false);
        }

        private void OnDestroy()
        {
            if (_keyMesh != null)
            {
                Destroy(_keyMesh);
            }
        }

        private static void SetMaterial(GameObject view, Material material)
        {
            var meshRenderer = view.GetComponent<MeshRenderer>();
            meshRenderer.sharedMaterial = material;
            meshRenderer.shadowCastingMode = ShadowCastingMode.Off;
            meshRenderer.receiveShadows = false;
        }

        private void BuildKey(string label)
        {
            float labelColumns = MeasureWidth(label) / (_columnSize * MapPosition.PixelsPerTile);
            int columns = Mathf.Max(ImageColumns, Mathf.CeilToInt(labelColumns) + (2 * LabelMarginColumns));
            float right = columns * _columnSize / 2f;
            float edge = EdgeColumns * _columnSize;
            const float blank = BlankColumn + 0.5f;

            var positions = new Vector3[12];
            var uvs = new Vector2[12];
            var triangles = new int[18];
            SetSlice(0, -right, edge - right, 0f, EdgeColumns);
            SetSlice(1, edge - right, right - edge, blank, blank);
            SetSlice(2, right - edge, right, ImageColumns - EdgeColumns, ImageColumns);

            _keyMesh.Clear();
            _keyMesh.vertices = positions;
            _keyMesh.uv = uvs;
            _keyMesh.triangles = triangles;

            void SetSlice(int slice, float left, float end, float firstColumn, float lastColumn)
            {
                for (int corner = 0; corner < 4; corner++)
                {
                    bool atEnd = (corner & 1) == 1;
                    bool atTop = corner >= 2;
                    int vertex = (slice * 4) + corner;
                    positions[vertex] = new Vector3(
                        atEnd ? end : left, atTop ? _sprite.Layout.Top : -_sprite.Layout.Fold, 0f);
                    uvs[vertex] = new Vector2(
                        (atEnd ? lastColumn : firstColumn) / ImageColumns * _sprite.CellUv.x,
                        atTop ? 1f : 1f - _sprite.CellUv.y);
                }

                int first = slice * 4;
                int index = slice * 6;
                triangles[index] = first;
                triangles[index + 1] = first + 2;
                triangles[index + 2] = first + 1;
                triangles[index + 3] = first + 1;
                triangles[index + 4] = first + 2;
                triangles[index + 5] = first + 3;
            }
        }

        /// <summary>Largeur du nom, en pixels de l'image du monde.</summary>
        private int MeasureWidth(string label)
        {
            _text.font.RequestCharactersInTexture(label, FontSize);
            int width = 0;
            foreach (char character in label)
            {
                if (_text.font.GetCharacterInfo(character, out CharacterInfo info, FontSize))
                {
                    width += info.advance;
                }
            }

            return width;
        }
    }
}
