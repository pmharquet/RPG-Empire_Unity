namespace RpgEmpire.Domain.Common
{
    /// <summary>Source de hasard injectée.</summary>
    public interface IRandom
    {
        /// <summary>Valeur dans [0 ; 1[.</summary>
        double NextDouble();

        /// <summary>Entier dans [minInclusive ; maxExclusive[.</summary>
        int Next(int minInclusive, int maxExclusive);
    }
}
