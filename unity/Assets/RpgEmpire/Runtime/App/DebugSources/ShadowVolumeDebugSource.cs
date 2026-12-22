using System.Collections.Generic;
using System.Linq;
using RpgEmpire.Runtime.Diagnostics;
using UnityEngine;
using UnityEngine.Rendering;

namespace RpgEmpire.Runtime.App.DebugSources
{
    /// <summary>
    /// Arêtes des volumes invisibles qui projettent les ombres. Chaque bloc est lu une fois, quand il entre dans
    /// l'image : cette image-là est plus longue.
    /// </summary>
    public sealed class ShadowVolumeDebugSource : IDebugSource
    {
        private readonly MeshRenderer[] _volumes;
        private readonly Dictionary<MeshRenderer, Vector3[]> _edges = new Dictionary<MeshRenderer, Vector3[]>();

        /// <param name="decor">Parent des blocs de la carte. Leurs sommets sont en coordonnées du monde.</param>
        public ShadowVolumeDebugSource(Transform decor)
        {
            _volumes = decor.GetComponentsInChildren<MeshRenderer>()
                .Where(part => part.shadowCastingMode == ShadowCastingMode.ShadowsOnly)
                .ToArray();
        }

        public void Draw(DebugCanvas canvas)
        {
            foreach (MeshRenderer volume in _volumes)
            {
                if (canvas.Shows(volume.bounds))
                {
                    Vector3[] edges = EdgesOf(volume);
                    for (int i = 0; i < edges.Length; i += 2)
                    {
                        canvas.Line(edges[i], edges[i + 1], DebugPalette.ShadowVolume);
                    }
                }
            }
        }

        private Vector3[] EdgesOf(MeshRenderer volume)
        {
            if (!_edges.TryGetValue(volume, out Vector3[] edges))
            {
                Mesh mesh = volume.GetComponent<MeshFilter>().sharedMesh;
                edges = SharpEdges.Find(GpuMesh.ReadPositions(mesh), GpuMesh.ReadTriangles(mesh));
                _edges.Add(volume, edges);
            }

            return edges;
        }
    }
}
