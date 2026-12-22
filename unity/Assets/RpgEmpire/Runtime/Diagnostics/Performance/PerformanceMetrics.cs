namespace RpgEmpire.Runtime.Diagnostics.Performance
{
    /// <summary>Noms des mesures dans le budget et dans le rapport.</summary>
    public static class PerformanceMetrics
    {
        /// <summary>Le plus long du fil principal et du fil de rendu, en millisecondes.</summary>
        public const string CpuTime = "cpuMs";
        public const string GpuTime = "gpuMs";
        public const string DrawCalls = "drawCalls";
        public const string SetPassCalls = "setPassCalls";
        public const string Triangles = "triangles";
        public const string UsedMemory = "usedMemoryBytes";
        public const string ManagedMemory = "managedMemoryBytes";

        /// <summary>Allocations gérées de l'image, tout le processus compris.</summary>
        public const string AllocatedTotal = "allocatedTotalBytes";

        /// <summary>Les mêmes, au-delà de la médiane relevée sans le jeu (éditeur et cadre de test).</summary>
        public const string Allocated = "allocatedBytes";
    }
}
