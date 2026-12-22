#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace RpgEmpire.Runtime.Diagnostics
{
    /// <summary>Dessine tous les segments en un seul appel, par-dessus le monde.</summary>
    internal sealed class DebugLinesRenderer : IDisposable
    {
        private const MeshUpdateFlags NoChecks = MeshUpdateFlags.DontValidateIndices
            | MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontResetBoneBounds | MeshUpdateFlags.DontNotifyMeshUsers;

        private readonly Material _material;
        private readonly Mesh _mesh;
        private readonly RenderParams _parameters;
        private int _capacity;

        public DebugLinesRenderer(Shader shader, Camera camera)
        {
            _material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            _mesh = new Mesh { name = "Debug Lines", hideFlags = HideFlags.HideAndDontSave };
            _mesh.MarkDynamic();
            _parameters = new RenderParams(_material)
            {
                camera = camera,
                shadowCastingMode = ShadowCastingMode.Off,
                receiveShadows = false,
                lightProbeUsage = LightProbeUsage.Off,
                // Le canevas a déjà écarté ce qui est hors champ.
                worldBounds = new Bounds(Vector3.zero, Vector3.one * 10000f),
            };
        }

        public void Render(DebugLines lines)
        {
            if (lines.Count == 0)
            {
                return;
            }

            if (lines.Vertices.Length > _capacity)
            {
                Grow(lines.Vertices.Length);
            }

            _mesh.SetVertexBufferData(lines.Vertices, 0, 0, lines.Count, 0, NoChecks);
            _mesh.SetSubMesh(0, new SubMeshDescriptor(0, lines.Count, MeshTopology.Lines), NoChecks);
            Graphics.RenderMesh(_parameters, _mesh, 0, Matrix4x4.identity);
        }

        public void Dispose()
        {
            Object.Destroy(_mesh);
            Object.Destroy(_material);
        }

        private void Grow(int capacity)
        {
            _capacity = capacity;
            _mesh.SetVertexBufferParams(
                capacity,
                new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3),
                new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.UNorm8, 4));

            var indices = new int[capacity];
            for (int i = 0; i < capacity; i++)
            {
                indices[i] = i;
            }

            _mesh.SetIndexBufferParams(capacity, IndexFormat.UInt32);
            _mesh.SetIndexBufferData(indices, 0, 0, capacity, NoChecks);
            _mesh.subMeshCount = 1;
        }
    }
}
#endif
