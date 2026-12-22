using System;
using System.Collections.Generic;
using System.Linq;

namespace RpgEmpire.Tests.EditMode.Reference
{
    /// <summary>Position, en pixels et y vers le haut, et état après une image.</summary>
    internal readonly struct ActorSample
    {
        public ActorSample(float x, float y, string state)
        {
            X = x;
            Y = y;
            State = state;
        }

        public float X { get; }

        public float Y { get; }

        public string State { get; }

        public float DistanceTo(ActorSample other) => Math.Max(Math.Abs(X - other.X), Math.Abs(Y - other.Y));

        public override string ToString() => FormattableString.Invariant($"({X:0.##} ; {Y:0.##}) {State}");
    }

    /// <summary>Dégâts retirés à une cible.</summary>
    internal readonly struct RecordedHit
    {
        public RecordedHit(int image, int target, int damage)
        {
            Image = image;
            Target = target;
            Damage = damage;
        }

        public int Image { get; }

        public int Target { get; }

        public int Damage { get; }

        public override string ToString() => $"cible {Target} : {Damage} à l'image {Image}";
    }

    /// <summary>Trajet, états et coups d'un essai, image par image.</summary>
    internal sealed class ActorTrack
    {
        private const float PixelTolerance = 1f;
        private const int ImageTolerance = 1;

        public ActorTrack(IReadOnlyList<ActorSample> samples, IEnumerable<RecordedHit> hits)
        {
            Samples = samples;
            Hits = hits.OrderBy(hit => hit.Target).ThenBy(hit => hit.Image).ToList();
        }

        public IReadOnlyList<ActorSample> Samples { get; }

        public IReadOnlyList<RecordedHit> Hits { get; }

        /// <param name="lines">Lignes d'un essai, découpées : voir rejouer.py.</param>
        /// <param name="kind">« P » pour le joueur, « M » pour un monstre.</param>
        public static ActorTrack Read(IReadOnlyList<string[]> lines, string kind, int images)
        {
            string[][] segments = lines.Where(line => line[0] == kind).ToArray();
            var samples = new List<ActorSample>(images);
            for (int i = 0; i < segments.Length; i++)
            {
                string[] segment = segments[i];
                int first = ReferenceFiles.Integer(segment[1]);
                int end = i + 1 < segments.Length ? ReferenceFiles.Integer(segments[i + 1][1]) : images;
                float[] values = segment.Skip(2).Take(4).Select(ReferenceFiles.Number).ToArray();
                string state = string.Join(" ", segment.Skip(6));
                for (int image = first; image < end; image++)
                {
                    int elapsed = image - first;
                    samples.Add(new ActorSample(
                        values[0] + (values[2] * elapsed), values[1] + (values[3] * elapsed), state));
                }
            }

            return new ActorTrack(samples, lines.Where(line => line[0] == "H").Select(line => new RecordedHit(
                ReferenceFiles.Integer(line[1]), ReferenceFiles.Integer(line[2]), ReferenceFiles.Integer(line[3]))));
        }

        /// <summary>
        /// Compare à un pixel et une image près, dans les deux sens pour qu'aucun des deux trajets n'ait d'image en trop.
        /// Les dégâts sont exacts.
        /// </summary>
        /// <returns>Première différence, ou une chaîne vide.</returns>
        public string Compare(ActorTrack actual)
        {
            if (Samples.Count != actual.Samples.Count)
            {
                return $"{Samples.Count} images attendues, {actual.Samples.Count} obtenues";
            }

            for (int image = 0; image < Samples.Count; image++)
            {
                if (!actual.PassesNear(Samples[image], image) || !PassesNear(actual.Samples[image], image))
                {
                    return $"image {image}, attendu {Samples[image]}, obtenu {actual.Samples[image]}";
                }
            }

            return SameHits(actual)
                ? string.Empty
                : $"coups attendus [{string.Join(", ", Hits)}], obtenus [{string.Join(", ", actual.Hits)}]";
        }

        private bool PassesNear(ActorSample sample, int image)
        {
            bool near = false;
            bool sameState = false;
            int last = Math.Min(Samples.Count - 1, image + ImageTolerance);
            for (int i = Math.Max(0, image - ImageTolerance); i <= last; i++)
            {
                near |= Samples[i].DistanceTo(sample) <= PixelTolerance;
                sameState |= Samples[i].State == sample.State;
            }

            return near && sameState;
        }

        private bool SameHits(ActorTrack actual) =>
            Hits.Count == actual.Hits.Count
            && Hits.Zip(actual.Hits, (left, right) =>
                left.Target == right.Target
                && left.Damage == right.Damage
                && Math.Abs(left.Image - right.Image) <= ImageTolerance).All(same => same);
    }
}
