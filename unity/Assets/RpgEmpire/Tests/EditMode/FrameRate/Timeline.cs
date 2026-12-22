using System;
using System.Collections.Generic;
using RpgEmpire.Domain.Combat;
using RpgEmpire.Domain.World;

namespace RpgEmpire.Tests.EditMode.FrameRate
{
    /// <summary>Une image : ce qui se passe de <see cref="Start"/> inclus à <see cref="End"/> exclu.</summary>
    internal readonly struct Frame
    {
        public Frame(double start, double end)
        {
            Start = start;
            End = end;
        }

        public double Start { get; }

        public double End { get; }

        public float Delta => (float)(End - Start);
    }

    /// <summary>Découpe une même durée en images, à chaque cadence à prouver.</summary>
    internal static class Frames
    {
        /// <summary>Images par seconde.</summary>
        public static readonly int[] Rates = { 30, 60, 144, 240 };

        /// <summary>À-coup : une seule image pour ce temps.</summary>
        public const double HitchSeconds = 0.2;

        /// <summary>
        /// Une image et un pas : l'écart entre deux cadences pour un appui qui tombe entre deux images. L'appui est
        /// servi au premier pas de son image, et l'affichage a jusqu'à un pas de retard sur la simulation.
        /// </summary>
        public static double Tolerance(int fps) => (1d / fps) + (1d / 60d);

        /// <summary>Les huit directions du clavier, de la droite dans le sens inverse des aiguilles.</summary>
        public static (int X, int Row) Direction(int index) => (
            Math.Sign(Math.Round(Math.Cos(index * Math.PI / 4d), 3)),
            Math.Sign(Math.Round(Math.Sin(index * Math.PI / 4d), 3)));

        /// <param name="hitchAt">Début de l'à-coup, ou nul.</param>
        public static IEnumerable<Frame> Cut(int fps, double seconds, double? hitchAt = null)
        {
            const double Rounding = 1e-9;
            double time = 0d;
            bool hitch = hitchAt.HasValue;
            while (time < seconds - Rounding)
            {
                double end;
                if (hitch && time >= hitchAt!.Value - Rounding)
                {
                    end = time + HitchSeconds;
                    hitch = false;
                }
                else
                {
                    end = time + (1d / fps);
                }

                yield return new Frame(time, end);
                time = end;
            }
        }
    }

    /// <summary>Entrées du joueur, datées en secondes : les mêmes quelle que soit la cadence.</summary>
    internal sealed class InputScript
    {
        private readonly List<(double From, double To, TileVector Move, bool Run)> _moves =
            new List<(double, double, TileVector, bool)>();

        private readonly List<(double At, bool Secondary, int? Set)> _presses = new List<(double, bool, int?)>();

        public InputScript Hold(double from, double to, float x, float row, bool run = false)
        {
            _moves.Add((from, to, new TileVector(x, row), run));
            return this;
        }

        public InputScript Primary(params double[] times) => Press(times, false, null);

        public InputScript Secondary(params double[] times) => Press(times, true, null);

        public InputScript Select(double time, int set) => Press(new[] { time }, false, set);

        /// <summary>Appuis survenus pendant l'image, et direction tenue à sa fin, comme les lit le clavier.</summary>
        public PlayerInput Read(Frame frame)
        {
            const double Rounding = 1e-6;
            TileVector move = default;
            bool run = false;
            foreach ((double from, double to, TileVector direction, bool running) in _moves)
            {
                if (from < frame.End - Rounding && to >= frame.End - Rounding)
                {
                    move = direction;
                    run = running;
                }
            }

            bool primary = false;
            bool secondary = false;
            int? selected = null;
            foreach ((double at, bool isSecondary, int? set) in _presses)
            {
                if (at < frame.Start - Rounding || at >= frame.End - Rounding)
                {
                    continue;
                }

                selected = set ?? selected;
                primary |= set == null && !isSecondary;
                secondary |= isSecondary;
            }

            return new PlayerInput(move, run, primary, secondary, selected);
        }

        /// <summary>Vrai si rien ne change strictement entre ces deux instants.</summary>
        public bool IsQuiet(double from, double to)
        {
            const double Rounding = 1e-6;
            bool Inside(double time) => time > from + Rounding && time < to - Rounding;
            return !_presses.Exists(press => Inside(press.At))
                && !_moves.Exists(move => Inside(move.From) || Inside(move.To));
        }

        private InputScript Press(double[] times, bool secondary, int? set)
        {
            foreach (double time in times)
            {
                _presses.Add((time, secondary, set));
            }

            return this;
        }
    }
}
