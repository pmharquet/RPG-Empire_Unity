using System;

namespace RpgEmpire.Tests.PlayMode.World.Collisions
{
    /// <summary>Arrêt de la physique que le contact exact et la marge de la boîte n'expliquent pas.</summary>
    public readonly struct SweepGap
    {
        public SweepGap(string description, double share)
        {
            Description = description;
            Share = share;
        }

        public string Description { get; }

        /// <summary>Part utilisée de la borne de <see cref="PrismTolerance"/>, infinie contre un obstacle qui n'en a pas.</summary>
        public double Share { get; }

        public bool IsError => Share > 1;

        public override string ToString() =>
            $"{(IsError ? "ERREUR" : "admis")}, {FormatShare(Share)} : {Description}";

        public static string FormatShare(double share) =>
            double.IsInfinity(share) ? "sans borne" : FormattableString.Invariant($"{100 * share:0} % de la borne");
    }
}
