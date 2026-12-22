namespace RpgEmpire.Domain.Monsters
{
    /// <summary>Seuils communs à tous les monstres. Distances en tuiles, durées en secondes.</summary>
    public sealed class MonsterAiSettings
    {
        private const string Owner = "ai";

        internal MonsterAiSettings(MonsterAiData data)
        {
            AggroRadius = data.AggroRadius;
            LoseAggroRadius = data.LoseAggroRadius;
            LeashRadius = data.LeashRadius;
            ReturnStopRadius = data.ReturnStopRadius;
            StopDistance = data.StopDistance;
            RepathSeconds = data.RepathSeconds;
            WanderPauseSeconds = data.WanderPauseSeconds;
            WanderRadius = data.WanderRadius;
            FleeDistance = data.FleeDistance;
            ActiveMargin = data.ActiveMargin;
            DeathSeconds = data.DeathSeconds;
            RespawnSeconds = data.RespawnSeconds;

            DataCheck.Positive(AggroRadius, Owner, "aggroRadius");
            DataCheck.That(LoseAggroRadius > AggroRadius, Owner, "loseAggroRadius doit dépasser aggroRadius");
            DataCheck.Positive(ReturnStopRadius, Owner, "returnStopRadius");
            DataCheck.That(LeashRadius > ReturnStopRadius, Owner, "leashRadius doit dépasser returnStopRadius");
            DataCheck.Positive(StopDistance, Owner, "stopDistance");
            DataCheck.Positive(RepathSeconds, Owner, "repathSeconds");
            DataCheck.Positive(WanderPauseSeconds, Owner, "wanderPauseSeconds");
            DataCheck.That(WanderRadius >= 1f, Owner, "wanderRadius doit valoir au moins 1");
            DataCheck.That(FleeDistance >= 1f, Owner, "fleeDistance doit valoir au moins 1");
            DataCheck.That(ActiveMargin >= 0f, Owner, "activeMargin doit être positif ou nul");
            DataCheck.That(DeathSeconds >= 0f, Owner, "deathSeconds doit être positif ou nul");
            DataCheck.Positive(RespawnSeconds, Owner, "respawnSeconds");
        }

        public float AggroRadius { get; }

        /// <summary>Distance au-delà de laquelle un monstre alerté oublie le joueur (hystérésis de l'aggro).</summary>
        public float LoseAggroRadius { get; }

        /// <summary>Éloignement maximal de l'apparition avant le retour.</summary>
        public float LeashRadius { get; }

        /// <summary>Distance à l'apparition sous laquelle le retour s'achève (hystérésis du retour).</summary>
        public float ReturnStopRadius { get; }

        /// <summary>Écart entre boîtes auquel la poursuite s'arrête pour attaquer.</summary>
        public float StopDistance { get; }

        public float RepathSeconds { get; }

        public float WanderPauseSeconds { get; }

        public float WanderRadius { get; }

        public float FleeDistance { get; }

        /// <summary>Marge autour du cadre caméra dans laquelle l'IA reste active.</summary>
        public float ActiveMargin { get; }

        public float DeathSeconds { get; }

        /// <summary>Délai entre la mort et la réapparition, qui attend ensuite que le lieu soit hors écran.</summary>
        public float RespawnSeconds { get; }
    }
}
