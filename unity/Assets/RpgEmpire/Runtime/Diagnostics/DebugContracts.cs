using System.Collections.Generic;
using RpgEmpire.Domain.Combat;
using RpgEmpire.Domain.Common;
using RpgEmpire.Runtime.Input;
using RpgEmpire.Runtime.World;
using UnityEngine.UIElements;

namespace RpgEmpire.Runtime.Diagnostics
{
    /// <summary>
    /// Système qui se montre en mode debug : carte, joueur, monstres... Appelé à chaque image quand le mode est
    /// actif, jamais sinon.
    /// </summary>
    public interface IDebugSource
    {
        void Draw(DebugCanvas canvas);
    }

    /// <summary>Hauteur du sol en un point de la carte, en tuiles.</summary>
    public interface IDebugGround
    {
        float HeightAt(MapPosition position);
    }

    /// <summary>Joueur ou monstre, tel qu'affiché en mode debug.</summary>
    public readonly struct DebugActor
    {
        public DebugActor(
            string id, string name, MapPosition position, MapArea body, float directionX, float directionRow, int health, int maxHealth)
        {
            Id = id;
            Name = name;
            Position = position;
            Body = body;
            DirectionX = directionX;
            DirectionRow = directionRow;
            Health = health;
            MaxHealth = maxHealth;
        }

        public string Id { get; }

        public string Name { get; }

        public MapPosition Position { get; }

        public MapArea Body { get; }

        /// <summary>Direction sur X, de norme 1 au plus avec <see cref="DirectionRow"/>.</summary>
        public float DirectionX { get; }

        public float DirectionRow { get; }

        public int Health { get; }

        public int MaxHealth { get; }
    }

    /// <summary>Ce que la racine de composition fournit à <see cref="DebugRoot"/>.</summary>
    public sealed class DebugContext
    {
        /// <param name="labels">Calque de l'interface qui recouvre exactement l'image du monde, à toute échelle.</param>
        /// <param name="playerHealth">Vie que P et O modifient.</param>
        public DebugContext(IPlayerInput input, WorldCamera camera, VisualElement labels, Health playerHealth)
        {
            Input = input;
            Camera = camera;
            Labels = labels;
            PlayerHealth = playerHealth;
        }

        public IPlayerInput Input { get; }

        public WorldCamera Camera { get; }

        public VisualElement Labels { get; }

        public Health PlayerHealth { get; }

        public List<IDebugSource> Sources { get; } = new List<IDebugSource>();

        public IDebugGround? Ground { get; set; }
    }
}
