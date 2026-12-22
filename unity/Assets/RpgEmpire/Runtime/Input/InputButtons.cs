using System;

namespace RpgEmpire.Runtime.Input
{
    /// <summary>Boutons des trois cartes, un bit par action du fichier .inputactions.</summary>
    [Flags]
    public enum InputButtons
    {
        None = 0,

        Attack = 1 << 0,
        Block = 1 << 1,
        Weapon1 = 1 << 2,
        Weapon2 = 1 << 3,
        Weapon3 = 1 << 4,
        NextWeapon = 1 << 5,
        PreviousWeapon = 1 << 6,
        Interact = 1 << 7,
        Inventory = 1 << 8,
        Journal = 1 << 9,
        Pause = 1 << 10,

        Confirm = 1 << 11,
        Use = 1 << 12,
        Back = 1 << 13,
        NextTab = 1 << 14,
        PreviousTab = 1 << 15,
        CloseInteract = 1 << 16,
        CloseInventory = 1 << 17,
        CloseJournal = 1 << 18,
        Accept = 1 << 19,
        Refuse = 1 << 20,
        PreviousImage = 1 << 21,

        DebugToggle = 1 << 22,
        DebugHeal = 1 << 23,
        DebugHurt = 1 << 24
    }
}
