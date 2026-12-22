namespace RpgEmpire.Runtime.Input
{
    /// <summary>
    /// Un geste du stick ne vaut qu'un appui : faire tourner le stick ou trembler au bord du seuil
    /// ne choisit rien de plus tant qu'il n'est pas revenu au centre.
    /// </summary>
    public sealed class StickGesture
    {
        /// <summary>Sous le seuil de relâchement d'Input System (0,375) : au centre, plus aucune direction n'est tenue.</summary>
        public const float CentreThreshold = 0.35f;

        private bool _spent;

        /// <summary>À appeler à chaque frame avec l'inclinaison du stick, de 0 à 1, avant <see cref="TryBegin"/>.</summary>
        public void Follow(float tilt)
        {
            if (tilt <= CentreThreshold)
            {
                _spent = false;
            }
        }

        /// <summary>Vrai pour la première direction du geste seulement.</summary>
        public bool TryBegin()
        {
            if (_spent)
            {
                return false;
            }

            _spent = true;
            return true;
        }
    }
}
