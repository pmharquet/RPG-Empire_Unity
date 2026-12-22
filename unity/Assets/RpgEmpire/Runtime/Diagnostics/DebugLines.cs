using System;
using System.Runtime.InteropServices;
using UnityEngine;

namespace RpgEmpire.Runtime.Diagnostics
{
    [StructLayout(LayoutKind.Sequential)]
    public readonly struct DebugVertex
    {
        public DebugVertex(Vector3 position, Color32 color)
        {
            Position = position;
            Color = color;
        }

        public readonly Vector3 Position;
        public readonly Color32 Color;
    }

    /// <summary>Segments d'une image, deux sommets chacun. Le tableau grandit au besoin et ressert ensuite.</summary>
    public sealed class DebugLines
    {
        private DebugVertex[] _vertices = new DebugVertex[4096];

        public DebugVertex[] Vertices => _vertices;

        public int Count { get; private set; }

        public void Clear() => Count = 0;

        public void Add(Vector3 from, Vector3 to, Color32 color)
        {
            if (Count + 2 > _vertices.Length)
            {
                Array.Resize(ref _vertices, _vertices.Length * 2);
            }

            _vertices[Count++] = new DebugVertex(from, color);
            _vertices[Count++] = new DebugVertex(to, color);
        }
    }
}
