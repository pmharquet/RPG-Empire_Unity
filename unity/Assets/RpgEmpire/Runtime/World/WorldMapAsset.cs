using System;
using System.Collections.Generic;
using UnityEngine;

namespace RpgEmpire.Runtime.World
{
    /// <summary>
    /// Carte préparée par WorldMapImporter à partir du fichier .worldmap : le jeu la lit, sans rien calculer.
    /// </summary>
    public sealed class WorldMapAsset : ScriptableObject
    {
        [SerializeField] private TextAsset _objects = null!;
        [SerializeField] private TextAsset _ground = null!;
        [SerializeField] private WorldMesh[] _meshes = Array.Empty<WorldMesh>();

        /// <summary>Obstacles, monstres et zones, en tuiles.</summary>
        public TextAsset Objects => _objects;

        /// <summary>Hauteur du sol, au format binaire de GroundReliefFile.</summary>
        public TextAsset Ground => _ground;

        public IReadOnlyList<WorldMesh> Meshes => _meshes;

        /// <summary>Réservé à l'import.</summary>
        public void Fill(TextAsset objects, TextAsset ground, WorldMesh[] meshes)
        {
            _objects = objects;
            _ground = ground;
            _meshes = meshes;
        }
    }

    /// <summary>Maillage d'un bloc de la carte pour un matériau.</summary>
    [Serializable]
    public struct WorldMesh
    {
        [SerializeField] private int _x;
        [SerializeField] private int _line;
        [SerializeField] private Mesh _mesh;
        [SerializeField] private Material _material;
        [SerializeField] private bool _isShadowCaster;

        public WorldMesh(int x, int line, Mesh mesh, Material material, bool isShadowCaster)
        {
            _x = x;
            _line = line;
            _mesh = mesh;
            _material = material;
            _isShadowCaster = isShadowCaster;
        }

        /// <summary>Colonne du coin bas gauche du bloc, en tuiles.</summary>
        public readonly int X => _x;

        /// <summary>Ligne du coin bas gauche du bloc, en tuiles depuis le bas de la carte.</summary>
        public readonly int Line => _line;

        public readonly Mesh Mesh => _mesh;

        public readonly Material Material => _material;

        /// <summary>Invisible, projette les ombres. Les autres maillages n'en projettent aucune.</summary>
        public readonly bool IsShadowCaster => _isShadowCaster;
    }
}
