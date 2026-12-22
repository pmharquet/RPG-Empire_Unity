using System;
using System.Collections.Generic;
using RpgEmpire.Domain.Common;
using RpgEmpire.Domain.Monsters;
using RpgEmpire.Domain.World;

namespace RpgEmpire.Runtime.Monsters
{
    /// <summary>
    /// Affiche les seuls monstres proches de l'écran, avec des images prises dans une réserve par type. Elles sont
    /// gardées : une fois la réserve constituée, l'affichage n'alloue plus rien.
    /// </summary>
    public sealed class MonsterViews : IDisposable
    {
        /// <summary>Durée du flash au coup.</summary>
        public const float FlashSeconds = 0.1f;

        /// <summary>Clignotement qui suit la mort. Les sprites sont opaques : pas de fondu.</summary>
        public const float VanishSeconds = 0.3f;

        // Plus que la demi-largeur du plus grand sprite et que la hauteur du haut de la barre de vie.
        private const float ScreenMargin = 2f;

        // Images créées d'avance par type : au-delà, un groupe plus dense en crée à son entrée à l'écran.
        private const int PrewarmedPerType = 6;

        private readonly IMonsterSpriteFactory _factory;
        private readonly Dictionary<string, Stack<IMonsterSprite>> _pools =
            new Dictionary<string, Stack<IMonsterSprite>>();

        private readonly View[] _views;

        public MonsterViews(MonsterSimulation simulation, IMonsterSpriteFactory factory)
        {
            _factory = factory;
            _views = new View[simulation.Actors.Count];
            for (int i = 0; i < _views.Length; i++)
            {
                MonsterActor actor = simulation.Actors[i];
                if (!_pools.TryGetValue(actor.Definition.Id, out Stack<IMonsterSprite> pool))
                {
                    pool = new Stack<IMonsterSprite>();
                    _pools.Add(actor.Definition.Id, pool);
                }

                if (pool.Count < PrewarmedPerType)
                {
                    pool.Push(factory.Create(actor.Definition));
                }

                _views[i] = new View(actor, pool);
            }
        }

        /// <summary>Met les images à jour, une fois la simulation avancée.</summary>
        /// <param name="alpha">Avancée entre les deux derniers pas, de 0 à 1.</param>
        public void Render(float deltaSeconds, float alpha, TileVector cameraCenter, TileVector cameraSize)
        {
            float reachX = (cameraSize.X * 0.5f) + ScreenMargin;
            float reachY = (cameraSize.Y * 0.5f) + ScreenMargin;

            // Dans l'ordre de la simulation, celui du calque de la carte : deux monstres gardent toujours le même
            // ordre entre eux, quels que soient les autres à l'écran.
            int rank = 0;
            foreach (View view in _views)
            {
                TileVector position = view.Actor.PositionAt(alpha);
                bool isOnScreen = MathF.Abs(position.X - cameraCenter.X) <= reachX
                    && MathF.Abs(position.Y - cameraCenter.Y) <= reachY;
                if (!isOnScreen)
                {
                    view.Visual.Synchronize();
                    Release(view);
                    continue;
                }

                if (!view.Actor.IsAlive && !view.Visual.IsPresent)
                {
                    Release(view);
                    continue;
                }

                Show(view, position, rank++, deltaSeconds);
            }
        }

        /// <summary>
        /// À appeler tant que le monde est arrêté, à la place de <see cref="Render"/> : sans cela, un monstre touché
        /// resterait éclairci, et un mort qui clignote resterait affiché ou reviendrait à la reprise.
        /// </summary>
        public void StopEffects()
        {
            foreach (View view in _views)
            {
                if (view.Sprite != null)
                {
                    view.Visual.StopEffects();
                    view.Sprite.SetFlash(view.Visual.IsFlashing);
                    view.Sprite.SetVisible(view.Visual.IsVisible);
                }
            }
        }

        public void Dispose()
        {
            foreach (View view in _views)
            {
                Release(view);
            }

            foreach (Stack<IMonsterSprite> pool in _pools.Values)
            {
                while (pool.Count > 0)
                {
                    pool.Pop().Dispose();
                }
            }
        }

        private void Show(View view, TileVector position, int rank, float deltaSeconds)
        {
            bool isNew = view.Sprite == null;
            IMonsterSprite sprite = view.Sprite ??=
                view.Pool.Count > 0 ? view.Pool.Pop() : _factory.Create(view.Actor.Definition);
            MonsterVisual visual = view.Visual;
            visual.Update(deltaSeconds, sprite);
            sprite.PlaceAt(new MapPosition(position.X, position.Y), rank);
            sprite.Animate(deltaSeconds);
            sprite.Show(visual.Clip, view.Actor.Facing, visual.Restarts || isNew);
            sprite.SetFlash(visual.IsFlashing);
            sprite.SetVisible(visual.IsVisible);
            sprite.SetHealth((float)view.Actor.Health / view.Actor.Definition.MaxHealth);
            if (isNew)
            {
                sprite.SetActive(true);
            }
        }

        private static void Release(View view)
        {
            if (view.Sprite == null)
            {
                return;
            }

            view.Sprite.SetFlash(false);
            view.Sprite.SetActive(false);
            view.Pool.Push(view.Sprite);
            view.Sprite = null;
        }

        private sealed class View
        {
            public View(MonsterActor actor, Stack<IMonsterSprite> pool)
            {
                Actor = actor;
                Pool = pool;
                Visual = new MonsterVisual(actor);
            }

            public MonsterActor Actor { get; }

            public Stack<IMonsterSprite> Pool { get; }

            public MonsterVisual Visual { get; }

            public IMonsterSprite? Sprite { get; set; }
        }
    }
}
