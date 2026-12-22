using System;
using System.Collections.Generic;
using RpgEmpire.Domain.Combat;
using RpgEmpire.Domain.Common;
using RpgEmpire.Runtime.Animation;
using RpgEmpire.Runtime.World;
using UnityEngine;
using Object = UnityEngine.Object;

namespace RpgEmpire.Runtime.Player
{
    /// <summary>Flèches visibles, créées d'avance puis réutilisées.</summary>
    public sealed class ArrowPool : IDisposable
    {
        private readonly List<CharacterSpriteRenderer> _views;
        private readonly CharacterSpriteAsset _arrow;
        private readonly Transform _parent;

        /// <param name="arrow">Sprite <see cref="WorldSpriteIds.Arrow"/> de la bibliothèque.</param>
        public ArrowPool(CharacterSpriteAsset arrow, Transform parent, int capacity = 4)
        {
            _arrow = arrow;
            _parent = parent;
            _views = new List<CharacterSpriteRenderer>(capacity);
            for (int i = 0; i < capacity; i++)
            {
                _views.Add(CreateView());
            }
        }

        /// <summary>Affiche ces flèches et cache les autres.</summary>
        public void Show(IReadOnlyList<FlyingArrow> arrows, float alpha, IGroundHeight ground)
        {
            while (_views.Count < arrows.Count)
            {
                _views.Add(CreateView());
            }

            for (int i = 0; i < _views.Count; i++)
            {
                CharacterSpriteRenderer view = _views[i];
                bool visible = i < arrows.Count;
                if (visible)
                {
                    MapPosition below = PlayerPlacement.OnPixelGrid(arrows[i].PositionAt(alpha));
                    view.transform.position = WorldProjection.ToWorld(below, ground.HeightAt(below));
                    view.Play(ClipIds.Idle, arrows[i].Flight.Facing.ToSprite());
                }

                if (view.gameObject.activeSelf != visible)
                {
                    view.gameObject.SetActive(visible);
                }
            }
        }

        public void Dispose()
        {
            foreach (CharacterSpriteRenderer view in _views)
            {
                Object.Destroy(view.gameObject);
            }

            _views.Clear();
        }

        private CharacterSpriteRenderer CreateView()
        {
            var arrow = new GameObject("Arrow");
            arrow.transform.SetParent(_parent, false);
            CharacterSpriteRenderer view = arrow.AddComponent<CharacterSpriteRenderer>();
            view.AutoTick = false;
            view.Initialize(_arrow);
            Raise(arrow.GetComponent<MeshFilter>().sharedMesh);
            arrow.SetActive(false);
            return view;
        }

        /// <summary>
        /// Met la hauteur de vol dans le maillage, propre à chaque vue : l'origine reste au sol, d'où le shader tire
        /// l'ordre d'affichage. L'animation ne réécrit ensuite que les UV.
        /// </summary>
        private static void Raise(Mesh mesh)
        {
            Vector3[] vertices = mesh.vertices;
            for (int i = 0; i < vertices.Length; i++)
            {
                vertices[i].y += PlayerPlacement.ArrowHeight;
            }

            mesh.vertices = vertices;
            mesh.RecalculateBounds();
        }
    }
}
