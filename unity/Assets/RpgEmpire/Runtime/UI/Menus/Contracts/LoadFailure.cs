namespace RpgEmpire.Runtime.UI.Menus
{
    /// <summary>Pourquoi une partie n'a pas été chargée.</summary>
    public enum LoadFailure
    {
        None,

        /// <summary>Ni sauvegarde ni copie de secours.</summary>
        Missing,

        /// <summary>Fichier tenu par un autre programme, interdit d'accès, ou disque en erreur : réessayer peut suffire.</summary>
        Unavailable,

        /// <summary>Contenu illisible. La copie de secours, essayée d'office, ne se lit pas non plus.</summary>
        Damaged,

        /// <summary>Partie écrite par une version plus récente du jeu.</summary>
        NewerVersion
    }
}
