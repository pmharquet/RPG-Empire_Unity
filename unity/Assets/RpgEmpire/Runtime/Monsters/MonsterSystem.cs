using System;
using System.Collections.Generic;
using RpgEmpire.Domain.Common;
using RpgEmpire.Domain.Monsters;
using RpgEmpire.Domain.World;

namespace RpgEmpire.Runtime.Monsters
{
    /// <summary>
    /// Point d'entrée des monstres pour la racine de composition. Celle-ci avance <see cref="Simulation"/>, puis
    /// appelle <see cref="Render"/> une fois par image, après le joueur, ou <see cref="StopEffects"/> en pause.
    /// </summary>
    public sealed class MonsterSystem : IDisposable
    {
        private readonly TileVector _cameraSize;

        /// <param name="catalog">Types de monstres.</param>
        /// <param name="mapPoints">
        /// Objets du calque « mob », aux positions du jeu Java ; le nom peut avoir des majuscules.
        /// </param>
        /// <param name="map">Obstacles de la carte.</param>
        /// <param name="target">Le joueur, voir <see cref="PlayerMonsterTarget"/>.</param>
        /// <param name="damageMonster">
        /// Blesse un monstre et rend vrai s'il en meurt : <c>GameSession.DamageMonster</c>, qui donne aussi le butin
        /// et avance les quêtes.
        /// </param>
        /// <param name="random">Hasard de l'errance et du butin.</param>
        /// <param name="sprites">Images des monstres. Reste à libérer par l'appelant, après ce système.</param>
        /// <param name="cameraSize">Taille du cadre caméra, en tuiles.</param>
        public MonsterSystem(
            MonsterCatalog catalog,
            IReadOnlyList<MonsterSpawn> mapPoints,
            CollisionMap map,
            IMonsterTarget target,
            Func<Monster, int, bool> damageMonster,
            IRandom random,
            IMonsterSpriteFactory sprites,
            TileVector cameraSize)
        {
            _cameraSize = cameraSize;
            Simulation = new MonsterSimulation(
                catalog, ToFeet(catalog, mapPoints, sprites), map, target, damageMonster, random);
            Targets = new MonsterTargets(Simulation);
            Views = new MonsterViews(Simulation, sprites);
        }

        public MonsterSimulation Simulation { get; }

        /// <summary>À donner à la simulation du joueur.</summary>
        public MonsterTargets Targets { get; }

        public MonsterViews Views { get; }

        /// <param name="deltaSeconds">Durée de l'image.</param>
        /// <param name="alpha">Avancée entre les deux derniers pas, de 0 à 1.</param>
        /// <param name="cameraFocus">Position au centre de l'image.</param>
        public void Render(float deltaSeconds, float alpha, MapPosition cameraFocus) =>
            Views.Render(deltaSeconds, alpha, new TileVector(cameraFocus.X, cameraFocus.Row), _cameraSize);

        /// <inheritdoc cref="MonsterViews.StopEffects"/>
        public void StopEffects() => Views.StopEffects();

        public void Dispose() => Views.Dispose();

        private static MonsterSpawn[] ToFeet(
            MonsterCatalog catalog, IReadOnlyList<MonsterSpawn> mapPoints, IMonsterSpriteFactory sprites)
        {
            var spawns = new MonsterSpawn[mapPoints.Count];
            for (int i = 0; i < spawns.Length; i++)
            {
                string typeId = catalog.Get(mapPoints[i].TypeId).Id;
                spawns[i] = new MonsterSpawn(typeId, mapPoints[i].Position + sprites.FeetOffsetOf(typeId));
            }

            return spawns;
        }
    }
}
