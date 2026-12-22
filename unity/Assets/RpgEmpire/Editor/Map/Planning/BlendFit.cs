using System;

namespace RpgEmpire.Editor.Map.Planning
{
    /// <summary>
    /// Cherche, pour chaque texel semi-transparent d'une image, la couleur S et le facteur k tels que S + k × fond,
    /// en linéaire, soit au plus près du mélange sRGB sur tous les fonds donnés. k est commun aux trois canaux.
    /// </summary>
    internal sealed class BlendFit
    {
        private const int Channels = 3;

        /// <summary>Rappel vers la pente exacte au fond moyen, sensible seulement si les fonds varient peu.</summary>
        private const double Pull = 1e-4;

        private readonly Sums[] _sums;
        private byte[] _source = Array.Empty<byte>();

        /// <param name="pixelCount">Nombre de pixels d'une image.</param>
        public BlendFit(int pixelCount)
        {
            _sums = new Sums[pixelCount * Channels];
        }

        /// <param name="source">Pixels RGBA en sRGB.</param>
        public void Start(byte[] source)
        {
            _source = source;
            Array.Clear(_sums, 0, _sums.Length);
        }

        /// <param name="backdrop">Fond affiché, trois octets par pixel.</param>
        /// <param name="texels">Texel de l'image montré par chaque pixel affiché.</param>
        public void Add(byte[] backdrop, int[] texels, double weight)
        {
            for (int pixel = 0; pixel < texels.Length; pixel++)
            {
                int texel = texels[pixel];
                if (IsPartial(_source[(texel * 4) + 3]))
                {
                    for (int channel = 0; channel < Channels; channel++)
                    {
                        Add(texel, channel, backdrop[(pixel * Channels) + channel], weight);
                    }
                }
            }
        }

        /// <summary>Ajoute un fond uni.</summary>
        public void Add((byte R, byte G, byte B) backdrop, double weight)
        {
            for (int texel = 0; texel < _source.Length / 4; texel++)
            {
                if (IsPartial(_source[(texel * 4) + 3]))
                {
                    Add(texel, 0, backdrop.R, weight);
                    Add(texel, 1, backdrop.G, weight);
                    Add(texel, 2, backdrop.B, weight);
                }
            }
        }

        /// <returns>S en sRGB et 1 − k, à zéro pour les texels opaques ou vides.</returns>
        public byte[] Solve()
        {
            var result = new byte[_source.Length];
            for (int texel = 0; texel < _source.Length / 4; texel++)
            {
                if (IsPartial(_source[(texel * 4) + 3]))
                {
                    Solve(texel, result);
                }
            }

            return result;
        }

        public static bool IsPartial(byte alpha) => alpha > 0 && alpha < 255;

        private void Add(int texel, int channel, byte backdrop, double weight)
        {
            byte wanted = SrgbMath.Mix(_source[(texel * 4) + channel], _source[(texel * 4) + 3], backdrop);
            double below = SrgbMath.Linear[backdrop];
            double target = SrgbMath.Linear[wanted];
            double w = weight * SrgbMath.ErrorWeight[wanted];
            ref Sums sums = ref _sums[(texel * Channels) + channel];
            sums.Weight += w;
            sums.Below += w * below;
            sums.Target += w * target;
            sums.BelowBelow += w * below * below;
            sums.BelowTarget += w * below * target;
        }

        private void Solve(int texel, byte[] result)
        {
            double alpha = _source[(texel * 4) + 3] / 255.0;
            Span<double> below = stackalloc double[Channels];
            Span<double> target = stackalloc double[Channels];
            Span<double> slope = stackalloc double[Channels];
            Span<bool> free = stackalloc bool[Channels];
            for (int channel = 0; channel < Channels; channel++)
            {
                Sums sums = _sums[(texel * Channels) + channel];
                below[channel] = sums.Below / sums.Weight;
                target[channel] = sums.Target / sums.Weight;
                double mean = SrgbMath.ToSrgb(below[channel]);
                double mixed = (_source[(texel * 4) + channel] / 255.0 * alpha) + (mean * (1 - alpha));
                slope[channel] = (1 - alpha) * SrgbMath.Slope(mixed) / SrgbMath.Slope(mean);
                free[channel] = true;
            }

            // Un canal dont S serait négatif est fixé à S = 0, ce qui change le meilleur k des autres.
            double k = 0;
            for (int turn = 0; turn <= Channels; turn++)
            {
                double covariance = 0;
                double variance = 0;
                for (int channel = 0; channel < Channels; channel++)
                {
                    Sums sums = _sums[(texel * Channels) + channel];
                    double pull = sums.Weight * Pull;
                    double shift = free[channel] ? sums.Below / sums.Weight : 0;
                    covariance += sums.BelowTarget - (shift * sums.Target) + (pull * slope[channel]);
                    variance += sums.BelowBelow - (shift * sums.Below) + pull;
                }

                k = covariance / variance;
                for (int channel = 0; channel < Channels; channel++)
                {
                    free[channel] &= target[channel] - (k * below[channel]) >= 0;
                }
            }

            // 0 et 255 sont réservés aux texels vides et opaques. S est calculé avec le k arrondi.
            var coverage = (byte)Math.Min(Math.Max(Math.Round((1 - k) * 255), 1), 254);
            k = 1 - (coverage / 255.0);
            for (int channel = 0; channel < Channels; channel++)
            {
                result[(texel * 4) + channel] = SrgbMath.ToByte(target[channel] - (k * below[channel]));
            }

            result[(texel * 4) + 3] = coverage;
        }

        private struct Sums
        {
            public double Weight;
            public double Below;
            public double Target;
            public double BelowBelow;
            public double BelowTarget;
        }
    }
}
