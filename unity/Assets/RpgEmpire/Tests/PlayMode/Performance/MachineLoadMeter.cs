using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using RpgEmpire.Runtime.Diagnostics.Performance;

namespace RpgEmpire.Tests.PlayMode.Performance
{
    /// <summary>
    /// Charge de tous les programmes sauf celui-ci, lue dans les compteurs de Windows. Les outils que l'éditeur lance à
    /// part, comme le compilateur de shaders, comptent parmi les autres.
    /// </summary>
    internal sealed class MachineLoadMeter : IDisposable
    {
        private const double WindowSeconds = 0.1;
        private const string GpuCounter = @"\GPU Engine(*)\Utilization Percentage";

        // Compose toutes les fenêtres à l'écran : sa charge suit la cadence du jeu. Un programme qui affiche beaucoup
        // se voit par sa propre charge.
        private const string WindowComposer = "dwm.exe";

        private const uint PdhDouble = 0x00000200;
        private const uint PdhNoCap = 0x00008000;
        private const uint PdhMoreData = 0x800007D2;
        private const uint PdhNoData = 0x800007D5;
        private const uint PdhInvalidData = 0xC0000BC6;
        private const uint SnapshotProcesses = 0x00000002;

        private readonly IntPtr _process = GetCurrentProcess();
        private readonly int[] _ignored;
        private readonly IntPtr _query;
        private readonly IntPtr _counter;
        private CpuTimes _blockStart;
        private CpuTimes _windowStart;
        private long _windowEnd;
        private double _peak;

        public MachineLoadMeter()
        {
            _ignored = new[] { GetCurrentProcessId(), FindProcess(WindowComposer) };
            if (PdhOpenQueryW(null, IntPtr.Zero, out _query) == 0
                && PdhAddEnglishCounterW(_query, GpuCounter, IntPtr.Zero, out IntPtr counter) == 0)
            {
                _counter = counter;
            }
        }

        /// <summary>Mémoire vive disponible. Trop basse, Windows écrit sur le disque et tout ralentit.</summary>
        public static long FreeMemoryMegabytes
        {
            get
            {
                var status = new MemoryStatus { Length = (uint)Marshal.SizeOf<MemoryStatus>() };
                return GlobalMemoryStatusEx(ref status) ? (long)(status.AvailablePhysical / (1024 * 1024)) : 0;
            }
        }

        /// <summary>Commence un bloc. Prend quelques millisecondes : à appeler avant des images non mesurées.</summary>
        public void Begin()
        {
            if (_counter != IntPtr.Zero)
            {
                PdhCollectQueryData(_query);
            }

            _peak = 0d;
            _blockStart = ReadCpu();
            StartWindow(_blockStart);
        }

        /// <summary>À chaque image du bloc. N'alloue rien.</summary>
        public void Tick()
        {
            if (Stopwatch.GetTimestamp() >= _windowEnd)
            {
                CpuTimes now = ReadCpu();
                _peak = Math.Max(_peak, now.OthersSince(_windowStart));
                StartWindow(now);
            }
        }

        /// <summary>Termine le bloc et donne la charge des autres depuis <see cref="Begin"/>.</summary>
        public MachineLoad End()
        {
            double cpu = ReadCpu().OthersSince(_blockStart);
            return new MachineLoad(cpu, Math.Max(cpu, _peak), ReadGpu());
        }

        public void Dispose()
        {
            if (_query != IntPtr.Zero)
            {
                PdhCloseQuery(_query);
            }
        }

        private void StartWindow(CpuTimes now)
        {
            _windowStart = now;
            _windowEnd = Stopwatch.GetTimestamp() + (long)(WindowSeconds * Stopwatch.Frequency);
        }

        private CpuTimes ReadCpu()
        {
            if (!GetSystemTimes(out long idle, out long kernel, out long user)
                || !GetProcessTimes(_process, out _, out _, out long ownKernel, out long ownUser))
            {
                throw new Win32Exception(Marshal.GetLastWin32Error());
            }

            // Windows compte l'inactivité dans le temps du noyau.
            return new CpuTimes(kernel + user, idle + ownKernel + ownUser);
        }

        private double? ReadGpu()
        {
            if (_counter == IntPtr.Zero || PdhCollectQueryData(_query) != 0)
            {
                return null;
            }

            const uint format = PdhDouble | PdhNoCap;
            uint size = 0;
            uint status = PdhGetFormattedCounterArrayW(_counter, format, ref size, out uint count, IntPtr.Zero);
            if (status != PdhMoreData)
            {
                return null;
            }

            IntPtr buffer = Marshal.AllocHGlobal((int)size);
            try
            {
                if (PdhGetFormattedCounterArrayW(_counter, format, ref size, out count, buffer) != 0)
                {
                    return null;
                }

                var load = new GpuEngineLoad(_ignored);
                int stride = Marshal.SizeOf<CounterItem>();
                for (int i = 0; i < count; i++)
                {
                    CounterItem item = Marshal.PtrToStructure<CounterItem>(buffer + (i * stride));

                    // Un programme apparu pendant le bloc n'a pas encore de valeur.
                    if (item.Status != PdhNoData && item.Status != PdhInvalidData && item.Value > 0d)
                    {
                        load.Add(Marshal.PtrToStringUni(item.Name)!, item.Value);
                    }
                }

                return load.Highest();
            }
            finally
            {
                Marshal.FreeHGlobal(buffer);
            }
        }

        private static int FindProcess(string name)
        {
            IntPtr snapshot = CreateToolhelp32Snapshot(SnapshotProcesses, 0);
            try
            {
                var entry = new ProcessEntry { Size = (uint)Marshal.SizeOf<ProcessEntry>() };
                bool isRead = Process32FirstW(snapshot, ref entry);
                while (isRead)
                {
                    if (string.Equals(entry.Name, name, StringComparison.OrdinalIgnoreCase))
                    {
                        return (int)entry.Id;
                    }

                    isRead = Process32NextW(snapshot, ref entry);
                }

                return 0;
            }
            finally
            {
                CloseHandle(snapshot);
            }
        }

        [DllImport("kernel32.dll")]
        private static extern IntPtr GetCurrentProcess();

        [DllImport("kernel32.dll")]
        private static extern int GetCurrentProcessId();

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetSystemTimes(out long idle, out long kernel, out long user);

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetProcessTimes(
            IntPtr process, out long creation, out long exit, out long kernel, out long user);

        [DllImport("kernel32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GlobalMemoryStatusEx(ref MemoryStatus status);

        [DllImport("kernel32.dll")]
        private static extern IntPtr CreateToolhelp32Snapshot(uint flags, uint process);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool Process32FirstW(IntPtr snapshot, ref ProcessEntry entry);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool Process32NextW(IntPtr snapshot, ref ProcessEntry entry);

        [DllImport("kernel32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool CloseHandle(IntPtr handle);

        [DllImport("pdh.dll", CharSet = CharSet.Unicode)]
        private static extern uint PdhOpenQueryW(string? source, IntPtr userData, out IntPtr query);

        [DllImport("pdh.dll", CharSet = CharSet.Unicode)]
        private static extern uint PdhAddEnglishCounterW(
            IntPtr query, string path, IntPtr userData, out IntPtr counter);

        [DllImport("pdh.dll")]
        private static extern uint PdhCollectQueryData(IntPtr query);

        [DllImport("pdh.dll")]
        private static extern uint PdhGetFormattedCounterArrayW(
            IntPtr counter, uint format, ref uint size, out uint count, IntPtr items);

        [DllImport("pdh.dll")]
        private static extern uint PdhCloseQuery(IntPtr query);

        /// <summary>Temps de tous les cœurs depuis le démarrage, en unités de Windows.</summary>
        private readonly struct CpuTimes
        {
            private readonly long _total;
            private readonly long _idleAndOwn;

            public CpuTimes(long total, long idleAndOwn)
            {
                _total = total;
                _idleAndOwn = idleAndOwn;
            }

            /// <summary>Part des autres programmes, de 0 à 1.</summary>
            public double OthersSince(CpuTimes start)
            {
                double total = _total - start._total;
                return total > 0d ? Math.Max(0d, 1d - ((_idleAndOwn - start._idleAndOwn) / total)) : 0d;
            }
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct CounterItem
        {
            public IntPtr Name;
            public uint Status;
            public double Value;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct MemoryStatus
        {
            public uint Length;
            public uint Load;
            public ulong TotalPhysical;
            public ulong AvailablePhysical;
            public ulong TotalPageFile;
            public ulong AvailablePageFile;
            public ulong TotalVirtual;
            public ulong AvailableVirtual;
            public ulong AvailableExtendedVirtual;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct ProcessEntry
        {
            public uint Size;
            public uint Usage;
            public uint Id;
            public UIntPtr HeapId;
            public uint ModuleId;
            public uint Threads;
            public uint ParentId;
            public int Priority;
            public uint Flags;

            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
            public string Name;
        }
    }
}
