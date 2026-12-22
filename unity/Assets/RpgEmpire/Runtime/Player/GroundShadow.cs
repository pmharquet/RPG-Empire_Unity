using System;
using RpgEmpire.Domain.Common;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace RpgEmpire.Runtime.Player
{
    /// <summary>
    /// Ombre ronde à plat aux pieds d'un personnage. Son origine reste celle des pieds, d'où le shader tire l'ordre
    /// d'affichage : au-dessus de tous les sols, sous tous les personnages.
    /// </summary>
    public sealed class GroundShadow : IDisposable
    {
        private static readonly int PixelSize = Shader.PropertyToID("_PixelSize");

        private readonly GameObject _quad;
        private readonly Mesh _mesh;

        /// <param name="shadow">Matériau RpgEmpire/GroundShadow, partagé. Il donne la taille de l'ombre.</param>
        /// <param name="feet">Objet dont l'origine est aux pieds.</param>
        public GroundShadow(Material shadow, Transform feet)
        {
            _mesh = BuildQuad(shadow.GetVector(PixelSize) / MapPosition.PixelsPerTile);
            _quad = new GameObject("Shadow");
            _quad.transform.SetParent(feet, false);
            _quad.AddComponent<MeshFilter>().sharedMesh = _mesh;
            MeshRenderer renderer = _quad.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = shadow;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        public void Dispose()
        {
            Object.Destroy(_quad);
            Object.Destroy(_mesh);
        }

        private static Mesh BuildQuad(Vector2 size)
        {
            float right = size.x / 2f;
            float far = size.y / 2f;
            var mesh = new Mesh
            {
                name = "Ground shadow",
                vertices = new[]
                {
                    new Vector3(-right, 0f, -far), new Vector3(right, 0f, -far),
                    new Vector3(-right, 0f, far), new Vector3(right, 0f, far),
                },
                uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f) },
                triangles = new[] { 0, 2, 1, 1, 2, 3 },
            };
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
