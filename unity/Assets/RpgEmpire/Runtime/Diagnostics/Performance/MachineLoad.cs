namespace RpgEmpire.Runtime.Diagnostics.Performance
{
    /// <summary>Part de la machine prise par les autres programmes pendant un bloc de mesure, de 0 à 1.</summary>
    public readonly struct MachineLoad
    {
        public MachineLoad(double cpu, double cpuPeak, double? gpu)
        {
            Cpu = cpu;
            CpuPeak = cpuPeak;
            Gpu = gpu;
        }

        /// <summary>Moyenne du bloc, tous cœurs confondus.</summary>
        public double Cpu { get; }

        /// <summary>Plus forte part sur un dixième de seconde : une moyenne cacherait un pic court.</summary>
        public double CpuPeak { get; }

        /// <summary>Moyenne du moteur graphique le plus pris ; null si Windows ne la donne pas.</summary>
        public double? Gpu { get; }
    }
}
