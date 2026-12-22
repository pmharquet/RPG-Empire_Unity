using System;
using System.Collections.Generic;
using System.Globalization;
using RpgEmpire.Domain.Common;
using RpgEmpire.Domain.Monsters;
using RpgEmpire.Domain.World;
using RpgEmpire.Runtime.Diagnostics;
using RpgEmpire.Runtime.Monsters;

namespace RpgEmpire.Runtime.App.DebugSources
{
    /// <summary>Monstres vivants à leur position affichée, chemin restant et portée du coup en cours.</summary>
    public sealed class MonsterDebugSource : IDebugSource
    {
        private readonly MonsterSimulation _monsters;
        private readonly Func<float> _alpha;
        private readonly List<MapPosition> _path = new List<MapPosition>();

        /// <param name="alpha">Avancée entre les deux derniers pas, de 0 à 1.</param>
        public MonsterDebugSource(MonsterSimulation monsters, Func<float> alpha)
        {
            _monsters = monsters;
            _alpha = alpha;
        }

        public void Draw(DebugCanvas canvas)
        {
            float alpha = _alpha();
            foreach (MonsterActor monster in _monsters.Actors)
            {
                if (monster.IsAlive)
                {
                    Draw(canvas, monster, monster.PositionAt(alpha));
                }
            }
        }

        private void Draw(DebugCanvas canvas, MonsterActor monster, TileVector position)
        {
            MonsterDefinition definition = monster.Definition;
            string id = monster.Id.ToString(CultureInfo.InvariantCulture);
            MapArea body = TileRect.FromCenter(position, definition.BoxSize.X, definition.BoxSize.Y).ToArea();
            (float x, float row) = DirectionOf(monster.Facing);
            canvas.Actor(new DebugActor(
                id, definition.Name, position.ToMap(), body, x, row, monster.Health, definition.MaxHealth));

            _path.Clear();
            _path.Add(position.ToMap());
            foreach (TileVector step in monster.RemainingPath)
            {
                _path.Add(step.ToMap());
            }

            canvas.Path(_path);

            // Le coup porte si la boîte du joueur touche cette zone ; aux coins, la vraie portée est arrondie.
            if (monster.Animation == MonsterAnimation.Attack && definition.Attack is MonsterAttackDefinition attack)
            {
                float range = attack.Range;
                canvas.Attack(
                    id,
                    attack.Damage,
                    new MapArea(body.X - range, body.Row - range, body.Width + (2f * range), body.Height + (2f * range)));
            }
        }

        private static (float X, float Row) DirectionOf(MonsterFacing facing) => facing switch
        {
            MonsterFacing.Up => (0f, 1f),
            MonsterFacing.Left => (-1f, 0f),
            MonsterFacing.Right => (1f, 0f),
            _ => (0f, -1f)
        };
    }
}
