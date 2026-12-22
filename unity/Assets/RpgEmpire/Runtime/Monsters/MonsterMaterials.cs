using System;
using UnityEngine;

namespace RpgEmpire.Runtime.Monsters
{
    /// <summary>Matériaux partagés par tous les monstres, en plus de ceux des sprites.</summary>
    public sealed class MonsterMaterials
    {
        /// <param name="shadow">Shader RpgEmpire/GroundShadow, partagé avec le joueur.</param>
        /// <param name="healthFrame">Non éclairé, avec découpe alpha : <c>UI/enemy_health.png</c>.</param>
        /// <param name="healthGauge">Non éclairé : <c>UI/enemy_health_bar.png</c>.</param>
        public MonsterMaterials(Material shadow, Material healthFrame, Material healthGauge)
        {
            Shadow = Require(shadow, nameof(shadow));
            HealthFrame = Require(healthFrame, nameof(healthFrame));
            HealthGauge = Require(healthGauge, nameof(healthGauge));
        }

        public Material Shadow { get; }

        public Material HealthFrame { get; }

        public Material HealthGauge { get; }

        private static Material Require(Material material, string name) =>
            material != null ? material : throw new ArgumentNullException(name);
    }
}
