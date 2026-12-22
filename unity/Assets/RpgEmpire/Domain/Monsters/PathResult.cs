namespace RpgEmpire.Domain.Monsters
{
    public enum PathResult
    {
        /// <summary>Aucun déplacement possible ou utile : le chemin est vide.</summary>
        None,

        /// <summary>But inaccessible ou budget épuisé : le chemin mène au plus près du but.</summary>
        Partial,
        Complete,
    }
}
