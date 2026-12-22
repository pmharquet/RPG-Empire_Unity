using System;

namespace RpgEmpire.Tests.PlayMode.Journeys
{
    /// <summary>Un parcours s'est arrêté : attente dépassée, blocage ou attendu non tenu.</summary>
    public sealed class JourneyFailure : Exception
    {
        public JourneyFailure(string message, Exception? innerException = null)
            : base(message, innerException)
        {
        }
    }
}
