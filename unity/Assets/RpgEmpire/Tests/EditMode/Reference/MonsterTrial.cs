using System;
using System.Collections.Generic;
using System.Linq;
using RpgEmpire.Domain.World;

namespace RpgEmpire.Tests.EditMode.Reference
{
    /// <summary>Un monstre et un joueur aux entrées fixes, joués dans le vrai jeu Java, et ce que le monstre a fait.</summary>
    internal sealed class MonsterTrial
    {
        private const string Subject = "monstres";

        private MonsterTrial(IReadOnlyList<string[]> lines)
        {
            Name = lines[0][1];
            Images = ReferenceFiles.Integer(lines[0][5]);
            string[] monster = lines.Single(line => line[0] == "N");
            Species = monster[1];
            Start = new TileVector(ReferenceFiles.Number(monster[2]), ReferenceFiles.Number(monster[3]));
            Player = ActorTrack.Read(lines, "P", Images);
            Java = new MonsterMeasures(
                Start,
                ActorTrack.Read(lines, "M", Images).Samples.Select(sample => new TileVector(sample.X, sample.Y)),
                ReadStrikes(lines));
        }

        public string Name { get; }

        public int Images { get; }

        public string Species { get; }

        /// <summary>Coin de la case du monstre, en pixels, y vers le haut.</summary>
        public TileVector Start { get; }

        public ActorTrack Player { get; }

        public MonsterMeasures Java { get; }

        /// <param name="kind">Genre d'essai : « reperage », « contact », « errance »…</param>
        public bool Is(string kind) => Name.StartsWith($"{Species}-{kind}", StringComparison.Ordinal);

        public static List<MonsterTrial> ReadAll() =>
            ReferenceFiles.SplitTrials(ReferenceFiles.ReadRecording(Subject)).Select(lines => new MonsterTrial(lines)).ToList();

        /// <returns>Par essai qui s'écarte du Java, la réaction ou les coups attendus chez nous.</returns>
        public static Dictionary<string, MonsterDifference> ReadDifferences() =>
            ReferenceFiles.SplitTrials(ReferenceFiles.ReadDifferences(Subject)).ToDictionary(
                lines => lines[0][1],
                lines => new MonsterDifference(
                    lines[0].Skip(2).ToArray(),
                    lines.Any(line => line[0] == "R" && line[1] == "oui"),
                    ReadStrikes(lines)));

        private static List<(int Image, int Damage)> ReadStrikes(IEnumerable<string[]> lines) => lines
            .Where(line => line[0] == "J")
            .Select(line => (ReferenceFiles.Integer(line[1]), ReferenceFiles.Integer(line[2])))
            .ToList();
    }

    internal sealed class MonsterDifference
    {
        public MonsterDifference(string[] causes, bool reacts, IReadOnlyList<(int Image, int Damage)> strikes)
        {
            Causes = causes;
            Reacts = reacts;
            Strikes = strikes;
        }

        public string[] Causes { get; }

        public bool Reacts { get; }

        public IReadOnlyList<(int Image, int Damage)> Strikes { get; }
    }

    /// <summary>
    /// Ce qui se compare d'un jeu à l'autre. Les trajets diffèrent : l'errance est tirée au sort et la recherche de chemin
    /// a changé (CHOIX-40, CHOIX-63).
    /// </summary>
    internal sealed class MonsterMeasures
    {
        /// <summary>En pixels ; l'enregistrement est arrondi au millième.</summary>
        private const float SmallestStep = 0.01f;

        public MonsterMeasures(
            TileVector start, IEnumerable<TileVector> path, IReadOnlyList<(int Image, int Damage)> strikes)
        {
            Strikes = strikes;
            TileVector previous = start;
            int image = 0;
            foreach (TileVector position in path)
            {
                float step = previous.DistanceTo(position);
                if (step > SmallestStep && FirstMove < 0)
                {
                    FirstMove = image;
                }

                LongestStep = Math.Max(LongestStep, step);
                Farthest = Math.Max(Farthest, start.DistanceTo(position));
                previous = position;
                image++;
            }
        }

        /// <summary>Image du premier pas, ou -1.</summary>
        public int FirstMove { get; } = -1;

        /// <summary>Plus grand pas d'une image, en pixels : la vitesse du monstre, s'il a marché.</summary>
        public float LongestStep { get; }

        /// <summary>Plus grande distance au départ, en pixels.</summary>
        public float Farthest { get; }

        public IReadOnlyList<(int Image, int Damage)> Strikes { get; }

        public bool Reacts => FirstMove >= 0 || Strikes.Count > 0;
    }
}
