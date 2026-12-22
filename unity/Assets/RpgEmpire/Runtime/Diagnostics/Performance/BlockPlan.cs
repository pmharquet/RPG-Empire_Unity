using System;
using System.Collections.Generic;
using System.Linq;

namespace RpgEmpire.Runtime.Diagnostics.Performance
{
    /// <summary>Un essai de mesure d'un bloc d'images, avec la charge des autres programmes pendant ce temps.</summary>
    public sealed class MeasuredBlock
    {
        internal MeasuredBlock(int firstFrame, int frames, MachineLoad others, bool isDisturbed)
        {
            FirstFrame = firstFrame;
            Frames = frames;
            OtherCpu = others.Cpu;
            OtherCpuPeak = others.CpuPeak;
            OtherGpu = others.Gpu;
            IsDisturbed = isDisturbed;
        }

        public int FirstFrame { get; }

        public int Frames { get; }

        public double OtherCpu { get; }

        public double OtherCpuPeak { get; }

        public double? OtherGpu { get; }

        /// <summary>Vrai si les autres programmes ont dépassé une limite.</summary>
        public bool IsDisturbed { get; }

        /// <summary>Vrai pour le seul essai du bloc qui compte dans les mesures.</summary>
        public bool IsKept { get; internal set; }
    }

    /// <summary>
    /// Découpe une mesure en blocs et fait refaire ceux que les autres programmes ont gênés, au lieu de les compter
    /// dans la moyenne. Si la machine ne se calme pas, garde l'essai le moins gêné et le dit. Seule la charge des
    /// autres décide : une lenteur du jeu n'est jamais jetée.
    /// </summary>
    public sealed class BlockPlan
    {
        /// <summary>Une à trois secondes : assez pour lire la charge, assez court pour ne refaire que peu.</summary>
        public const int BlockFrames = 300;

        /// <summary>Essais d'un bloc, le premier compris.</summary>
        public const int MaxTries = 4;

        public const double CpuLimit = 0.10;
        public const double CpuPeakLimit = 0.25;
        public const double GpuLimit = 0.05;

        private readonly int _frames;
        private readonly List<MeasuredBlock> _blocks = new List<MeasuredBlock>();
        private MeasuredBlock? _best;
        private double _bestExcess;
        private int _tries;

        public BlockPlan(int frames)
        {
            if (frames <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(frames));
            }

            _frames = frames;
        }

        /// <summary>Première image du bloc à mesurer.</summary>
        public int First { get; private set; }

        /// <summary>Nombre d'images du bloc à mesurer.</summary>
        public int Count => Math.Min(BlockFrames, _frames - First);

        public bool IsDone => First >= _frames;

        /// <summary>Vrai si le dernier essai jugé est le moins gêné de son bloc : ses mesures sont à retenir.</summary>
        public bool IsLastBest { get; private set; }

        /// <summary>Vrai si au moins un bloc gardé a été gêné.</summary>
        public bool IsDisturbed => _blocks.Any(block => block.IsKept && block.IsDisturbed);

        /// <summary>Tous les essais, dans l'ordre.</summary>
        public IReadOnlyList<MeasuredBlock> Blocks => _blocks;

        /// <summary>
        /// Juge l'essai qui vient de finir. Un bloc est réglé par un essai sans gêne ou, faute de mieux, par le moins
        /// gêné de ses essais.
        /// </summary>
        /// <param name="canRetry">Faux quand le temps manque : le bloc est réglé tout de suite.</param>
        /// <returns>Vrai si le bloc est réglé, faux s'il est à refaire.</returns>
        public bool Judge(MachineLoad others, bool canRetry = true)
        {
            if (IsDone)
            {
                throw new InvalidOperationException("Tous les blocs sont déjà mesurés.");
            }

            double excess = Excess(others);
            var block = new MeasuredBlock(First, Count, others, excess > 1d);
            _blocks.Add(block);
            _tries++;
            IsLastBest = _best == null || excess < _bestExcess;
            if (IsLastBest)
            {
                _best = block;
                _bestExcess = excess;
            }

            if (block.IsDisturbed && canRetry && _tries < MaxTries)
            {
                return false;
            }

            _best!.IsKept = true;
            _best = null;
            _tries = 0;
            First += Count;
            return true;
        }

        /// <summary>Charge la plus proche de sa limite, ou la plus au-delà : 1 à la limite.</summary>
        private static double Excess(MachineLoad others) => Math.Max(
            Math.Max(others.Cpu / CpuLimit, others.CpuPeak / CpuPeakLimit), (others.Gpu ?? 0d) / GpuLimit);
    }
}
