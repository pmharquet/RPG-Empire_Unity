namespace RpgEmpire.Runtime.UI.Common
{
    /// <summary>
    /// Actions d'interface, indépendantes du périphérique. La touche d'origine (QWERTY) est entre
    /// parenthèses ; <c>UiInput</c> les traduit depuis les entrées du joueur.
    /// </summary>
    public enum UiAction
    {
        /// <summary>Élément précédent (W, haut).</summary>
        Up,

        /// <summary>Élément suivant (S, bas).</summary>
        Down,

        /// <summary>Colonne précédente (A, gauche).</summary>
        Left,

        /// <summary>Colonne suivante ou détail (D, droite).</summary>
        Right,

        /// <summary>Valider, équiper, acheter, réplique ou image suivante (Entrée ou Espace).</summary>
        Submit,

        /// <summary>Synonyme de <see cref="Submit"/>, que les entrées du joueur n'envoient pas.</summary>
        Use,

        /// <summary>Fermer l'écran du dessus ; ouvrir la pause si aucun n'est ouvert (Échap).</summary>
        Cancel,

        /// <summary>Inventaire (E).</summary>
        Inventory,

        /// <summary>Onglet suivant (E dans la boutique). Distinct d'Inventory : RB ne ferme pas l'inventaire.</summary>
        NextTab,

        /// <summary>Onglet précédent (Q).</summary>
        PreviousTab,

        /// <summary>Parler, ouvrir ou fermer la boutique et le tableau (F).</summary>
        Interact,

        /// <summary>Journal de quêtes (G).</summary>
        Journal,

        /// <summary>Accepter dans un dialogue (O).</summary>
        Accept,

        /// <summary>Refuser dans un dialogue (N).</summary>
        Refuse,

        /// <summary>Image précédente du diaporama (Retour arrière).</summary>
        PreviousImage
    }
}
