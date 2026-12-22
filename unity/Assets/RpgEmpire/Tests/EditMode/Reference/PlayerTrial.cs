using System;
using System.Collections.Generic;
using System.Linq;

namespace RpgEmpire.Tests.EditMode.Reference
{
    /// <summary>Cible immobile d'un essai, en pixels, y vers le haut.</summary>
    internal readonly struct TrialTarget
    {
        public TrialTarget(int id, float x, float y, float width, float height, int health)
        {
            Id = id;
            X = x;
            Y = y;
            Width = width;
            Height = height;
            Health = health;
        }

        public int Id { get; }

        public float X { get; }

        public float Y { get; }

        public float Width { get; }

        public float Height { get; }

        public int Health { get; }
    }

    /// <summary>Entrées fixes jouées dans le vrai jeu Java, et ce qu'il en a fait.</summary>
    internal sealed class PlayerTrial
    {
        private const string Subject = "joueur";

        private PlayerTrial(IReadOnlyList<string[]> lines)
        {
            string[] start = lines[0];
            Name = start[1];
            X = ReferenceFiles.Number(start[2]);
            Y = ReferenceFiles.Number(start[3]);
            Face = start[4];
            int images = ReferenceFiles.Integer(start[5]);
            Keys = Enumerable.Repeat(string.Empty, images).ToArray();
            Presses = Enumerable.Repeat(string.Empty, images).ToArray();
            foreach (string[] line in lines)
            {
                if (line[0] == "E")
                {
                    int from = ReferenceFiles.Integer(line[1]);
                    string keys = line[2] == "-" ? string.Empty : line[2];
                    Array.Fill(Keys, keys, from, images - from);
                }
                else if (line[0] == "A")
                {
                    Presses[ReferenceFiles.Integer(line[1])] += line[2];
                }
            }

            Targets = lines.Where(line => line[0] == "T").Select(line => new TrialTarget(
                ReferenceFiles.Integer(line[1]),
                ReferenceFiles.Number(line[2]),
                ReferenceFiles.Number(line[3]),
                ReferenceFiles.Number(line[4]),
                ReferenceFiles.Number(line[5]),
                ReferenceFiles.Integer(line[6]))).ToArray();
            Java = ActorTrack.Read(lines, "P", images);
        }

        public string Name { get; }

        /// <summary>Centre du sprite au départ, en pixels, y vers le haut.</summary>
        public float X { get; }

        public float Y { get; }

        /// <summary>H, B, G ou D.</summary>
        public string Face { get; }

        /// <summary>Touches tenues à chaque image : H B G D, + pour courir.</summary>
        public string[] Keys { get; }

        /// <summary>Appuis de chaque image : C clic gauche, P clic droit, 1 2 3.</summary>
        public string[] Presses { get; }

        public IReadOnlyList<TrialTarget> Targets { get; }

        public ActorTrack Java { get; }

        public static List<PlayerTrial> ReadAll() =>
            ReferenceFiles.SplitTrials(ReferenceFiles.ReadRecording(Subject)).Select(lines => new PlayerTrial(lines)).ToList();

        /// <returns>Par essai qui s'écarte du Java : les numéros en cause et le trajet attendu chez nous.</returns>
        public static Dictionary<string, (string[] Causes, ActorTrack Track)> ReadDifferences(
            IEnumerable<PlayerTrial> trials)
        {
            Dictionary<string, int> images = trials.ToDictionary(trial => trial.Name, trial => trial.Keys.Length);
            return ReferenceFiles.SplitTrials(ReferenceFiles.ReadDifferences(Subject)).ToDictionary(
                lines => lines[0][1],
                lines => (lines[0].Skip(2).ToArray(), ActorTrack.Read(lines, "P", images[lines[0][1]])));
        }
    }
}
