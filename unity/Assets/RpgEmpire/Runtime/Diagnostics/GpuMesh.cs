using System;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Rendering;

namespace RpgEmpire.Runtime.Diagnostics
{
    /// <summary>
    /// Lit un maillage importé sans « Read/Write », dont il ne reste que la copie de la carte graphique. Attend cette
    /// dernière : à réserver au debug.
    /// </summary>
    public static class GpuMesh
    {
        /// <summary>Positions des sommets, supposées en Float32 : le projet ne les compresse pas.</summary>
        public static Vector3[] ReadPositions(Mesh mesh)
        {
            int offset = mesh.GetVertexAttributeOffset(VertexAttribute.Position);
            using GraphicsBuffer buffer = mesh.GetVertexBuffer(mesh.GetVertexAttributeStream(VertexAttribute.Position));
            byte[] bytes = Read(buffer);
            var positions = new Vector3[mesh.vertexCount];
            for (int i = 0; i < positions.Length; i++)
            {
                positions[i] = MemoryMarshal.Read<Vector3>(bytes.AsSpan((i * buffer.stride) + offset));
            }

            return positions;
        }

        /// <summary>Triangles du premier sous-maillage.</summary>
        public static int[] ReadTriangles(Mesh mesh)
        {
            SubMeshDescriptor part = mesh.GetSubMesh(0);
            using GraphicsBuffer buffer = mesh.GetIndexBuffer();
            byte[] bytes = Read(buffer);
            var triangles = new int[part.indexCount];
            for (int i = 0; i < triangles.Length; i++)
            {
                ReadOnlySpan<byte> index = bytes.AsSpan((part.indexStart + i) * buffer.stride);
                triangles[i] = part.baseVertex + (mesh.indexFormat == IndexFormat.UInt16
                    ? MemoryMarshal.Read<ushort>(index)
                    : MemoryMarshal.Read<int>(index));
            }

            return triangles;
        }

        private static byte[] Read(GraphicsBuffer buffer)
        {
            var bytes = new byte[buffer.count * buffer.stride];
            buffer.GetData(bytes);
            return bytes;
        }
    }
}
