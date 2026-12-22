using System.Collections.Generic;
using RpgEmpire.Domain.Common;
using RpgEmpire.Domain.World;

namespace RpgEmpire.Tests.PlayMode.Journeys
{
    public enum ScreenKind
    {
        Intro,
        MainMenu,
        Playing,
        Paused,
        Dialogue,
        Inventory,
        Shop,
        QuestBoard,
        QuestJournal,
        Slideshow,
        Options,

        /// <summary>Demande quoi faire de la progression non sauvegardée.</summary>
        LeaveConfirmation
    }

    public enum LookDirection
    {
        Down,
        Up,
        Left,
        Right
    }

    public enum QuestStage
    {
        Available,
        Accepted,
        Ready,
        TurnedIn
    }

    /// <summary>
    /// Ce que le pilote sait du jeu, en lecture seule. C'est le seul point de contact avec le code du jeu :
    /// une API qui bouge ne touche que l'adaptateur.
    /// </summary>
    public interface IGameView
    {
        ScreenKind Screen { get; }

        /// <summary>
        /// Texte de l'option ou de la ligne en surbrillance ; vide s'il n'y en a pas. Pour le diaporama, son compteur
        /// « 1 / 6 ».
        /// </summary>
        string SelectedText { get; }

        /// <summary>Message affiché par l'écran ouvert ; vide sinon.</summary>
        string Message { get; }

        /// <summary>Vrai quand le menu principal attend le nom du joueur.</summary>
        bool IsEnteringName { get; }

        /// <summary>Nom affiché en tête du dialogue ouvert.</summary>
        string Speaker { get; }

        /// <summary>Partie déjà révélée de la réplique ouverte ; vide sans dialogue.</summary>
        string DialogueText { get; }

        /// <summary>Vrai si la réplique ouverte est révélée en entier.</summary>
        bool IsDialogueTextWhole { get; }

        /// <summary>Vrai si le dialogue attend une réponse par O ou N.</summary>
        bool CanAnswer { get; }

        /// <summary>Texte de la bannière de zone ; vide quand elle est invisible.</summary>
        string Banner { get; }

        /// <summary>Faux tant qu'aucune partie n'existe. Le reste de la vue n'a alors pas de sens.</summary>
        bool HasGame { get; }

        PlayerView Player { get; }

        /// <summary>Tous les monstres de la carte, morts compris, toujours dans le même ordre.</summary>
        IReadOnlyList<MonsterView> Monsters { get; }

        IReadOnlyList<PlaceView> Npcs { get; }

        MapPosition QuestBoard { get; }

        /// <summary>Centre de la zone qui ouvre le diaporama.</summary>
        MapPosition Slideshow { get; }

        /// <summary>Quantités possédées, par identifiant d'objet.</summary>
        IReadOnlyDictionary<string, int> Items { get; }

        bool IsEquipped(string itemId);

        string ItemName(string itemId);

        QuestStage Quest(int questId);

        /// <summary>Nom de la zone du jeu quand le joueur a les pieds à cette position, ou null.</summary>
        string? ZoneAt(MapPosition position);

        /// <summary>Obstacles de la carte.</summary>
        CollisionMap Collisions { get; }
    }

    public readonly struct PlayerView
    {
        public PlayerView(
            string name, MapPosition position, TileRect box, LookDirection facing, int health, int maxHealth,
            int weaponSet, string attackId)
        {
            Name = name;
            Position = position;
            Box = box;
            Facing = facing;
            Health = health;
            MaxHealth = maxHealth;
            WeaponSet = weaponSet;
            AttackId = attackId;
        }

        public string Name { get; }

        public MapPosition Position { get; }

        /// <summary>Hitbox au sol.</summary>
        public TileRect Box { get; }

        public LookDirection Facing { get; }

        public int Health { get; }

        public int MaxHealth { get; }

        /// <summary>1, 2 ou 3, comme la touche.</summary>
        public int WeaponSet { get; }

        /// <summary>Identifiant de l'attaque en cours ; vide sinon.</summary>
        public string AttackId { get; }
    }

    public readonly struct MonsterView
    {
        public MonsterView(string type, TileRect box, MapPosition spawn, int health, int maxHealth, bool isHostile)
        {
            Type = type;
            Box = box;
            Spawn = spawn;
            Health = health;
            MaxHealth = maxHealth;
            IsHostile = isHostile;
        }

        public string Type { get; }

        public TileRect Box { get; }

        public MapPosition Spawn { get; }

        public int Health { get; }

        public int MaxHealth { get; }

        /// <summary>Vrai si ce type attaque le joueur.</summary>
        public bool IsHostile { get; }

        public bool IsAlive => Health > 0;

        public MapPosition Center => new MapPosition((float)Box.Center.X, (float)Box.Center.L);
    }

    public readonly struct PlaceView
    {
        public PlaceView(string id, string displayName, MapPosition position, bool isMerchant)
        {
            Id = id;
            DisplayName = displayName;
            Position = position;
            IsMerchant = isMerchant;
        }

        public string Id { get; }

        public string DisplayName { get; }

        public MapPosition Position { get; }

        public bool IsMerchant { get; }
    }
}
