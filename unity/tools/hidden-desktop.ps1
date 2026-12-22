#Requires -Version 7
# Un bureau Windows à part, jamais affiché : ce qui s'y lance ne peut ni se montrer, ni prendre le clavier ou la souris.
Add-Type -TypeDefinition @'
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

public static class RpgHiddenDesktop
{
    private const string Name = "RpgEmpireTools";
    private const uint AllAccess = 0x01FF;
    private const uint Suspended = 0x4;
    // Un programme console n'ouvre alors aucune console, que Windows Terminal pourrait afficher ailleurs.
    private const uint NoWindow = 0x08000000;
    private const uint KillOnJobClose = 0x2000;
    private const int ExtendedLimits = 9;
    private const int ProcessList = 3;
    private const int MaxMembers = 1024;
    // Le client de licence sert à tous les Unity ouverts, dont celui de l'utilisateur.
    private const string Spared = "Unity.Licensing.Client";

    // Un job par lancement, jamais fermé avant Stop : Windows ferme le dernier handle à la mort de PowerShell, et arrête
    // alors le processus et ses descendants, client de licence compris, faute de pouvoir trier.
    private static readonly Dictionary<int, IntPtr> Jobs = new Dictionary<int, IntPtr>();

    [StructLayout(LayoutKind.Sequential)]
    private struct BasicLimits
    {
        public long ProcessTime, JobTime;
        public uint Flags;
        public UIntPtr MinimumSet, MaximumSet;
        public uint ActiveProcesses;
        public UIntPtr Affinity;
        public uint Priority, Scheduling;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct JobLimits
    {
        public BasicLimits Basic;
        public ulong ReadCount, WriteCount, OtherCount, ReadBytes, WriteBytes, OtherBytes;
        public UIntPtr ProcessMemory, JobMemory, PeakProcessMemory, PeakJobMemory;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct StartupInfo
    {
        public int Size;
        public string Reserved, Desktop, Title;
        public int X, Y, Width, Height, CharsX, CharsY, Fill, Flags;
        public short Show, Reserved2;
        public IntPtr Reserved3, Input, Output, Error;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ProcessInfo
    {
        public IntPtr Process, Thread;
        public int Id, ThreadId;
    }

    [DllImport("user32", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr CreateDesktopW(string name, IntPtr device, IntPtr mode, int flags, uint access, IntPtr security);

    [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool CreateProcessW(string path, StringBuilder command, IntPtr processSecurity, IntPtr threadSecurity,
        bool inherit, uint flags, IntPtr environment, string folder, ref StartupInfo startup, out ProcessInfo process);

    [DllImport("kernel32")]
    private static extern uint ResumeThread(IntPtr thread);

    [DllImport("kernel32")]
    private static extern bool CloseHandle(IntPtr handle);

    [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr CreateJobObjectW(IntPtr security, string name);

    [DllImport("kernel32", SetLastError = true)]
    private static extern bool SetInformationJobObject(IntPtr job, int kind, ref JobLimits limits, int size);

    [DllImport("kernel32", SetLastError = true)]
    private static extern bool AssignProcessToJobObject(IntPtr job, IntPtr process);

    [DllImport("kernel32", SetLastError = true)]
    private static extern bool QueryInformationJobObject(IntPtr job, int kind, IntPtr information, int size, IntPtr returned);

    [DllImport("kernel32")]
    private static extern bool TerminateProcess(IntPtr process, uint exitCode);

    // Le bureau reste ouvert jusqu'à la fin de PowerShell, et Windows le supprime alors.
    public static Process Start(string path, string arguments, string folder)
    {
        if (CreateDesktopW(Name, IntPtr.Zero, IntPtr.Zero, 0, AllAccess, IntPtr.Zero) == IntPtr.Zero)
        {
            throw new Win32Exception();
        }

        IntPtr job = CreateJobObjectW(IntPtr.Zero, null);
        var limits = new JobLimits();
        limits.Basic.Flags = KillOnJobClose;
        if (job == IntPtr.Zero || !SetInformationJobObject(job, ExtendedLimits, ref limits, Marshal.SizeOf(typeof(JobLimits))))
        {
            throw new Win32Exception();
        }

        var startup = new StartupInfo { Desktop = "WinSta0\\" + Name };
        startup.Size = Marshal.SizeOf(typeof(StartupInfo));
        ProcessInfo created;
        var command = new StringBuilder("\"" + path + "\" " + arguments);
        if (!CreateProcessW(path, command, IntPtr.Zero, IntPtr.Zero, false, Suspended | NoWindow, IntPtr.Zero, folder, ref startup, out created))
        {
            throw new Win32Exception();
        }

        // Suspendu le temps d'entrer dans le job, avant tout descendant, et d'être suivi : son code de sortie serait perdu
        // s'il finissait avant.
        if (!AssignProcessToJobObject(job, created.Process))
        {
            var error = new Win32Exception();
            TerminateProcess(created.Process, 1);
            throw error;
        }

        Process process = Process.GetProcessById(created.Id);
        IntPtr followed = process.Handle;
        ResumeThread(created.Thread);
        CloseHandle(created.Thread);
        CloseHandle(created.Process);
        Jobs[process.Id] = job;
        return process;
    }

    // Arrête le processus et ses descendants, sauf le client de licence, puis ferme le job sans arrêt automatique.
    public static bool Stop(Process process)
    {
        IntPtr job;
        if (!Jobs.TryGetValue(process.Id, out job))
        {
            return false;
        }

        bool running = !process.HasExited;
        // Plusieurs passes : un processus peut en lancer un autre pendant qu'on arrête.
        for (int pass = 0; pass < 10 && StopMembers(job); pass++)
        {
        }

        var limits = new JobLimits();
        if (!SetInformationJobObject(job, ExtendedLimits, ref limits, Marshal.SizeOf(typeof(JobLimits))))
        {
            throw new Win32Exception();
        }

        CloseHandle(job);
        Jobs.Remove(process.Id);
        return running;
    }

    // Vrai s'il restait un processus à arrêter.
    private static bool StopMembers(IntPtr job)
    {
        bool found = false;
        foreach (int id in Members(job))
        {
            try
            {
                using (Process member = Process.GetProcessById(id))
                {
                    if (!string.Equals(member.ProcessName, Spared, StringComparison.OrdinalIgnoreCase))
                    {
                        found = true;
                        member.Kill();
                        member.WaitForExit(10000);
                    }
                }
            }
            // Fini entre-temps.
            catch (ArgumentException) { }
            catch (InvalidOperationException) { }
            catch (Win32Exception) { }
        }

        return found;
    }

    private static List<int> Members(IntPtr job)
    {
        // Deux entiers de 4 octets, puis un numéro de la taille d'un pointeur par processus.
        int size = 8 + MaxMembers * IntPtr.Size;
        IntPtr list = Marshal.AllocHGlobal(size);
        try
        {
            if (!QueryInformationJobObject(job, ProcessList, list, size, IntPtr.Zero))
            {
                throw new Win32Exception();
            }

            var members = new List<int>();
            for (int i = 0; i < Marshal.ReadInt32(list, 4); i++)
            {
                members.Add((int)Marshal.ReadIntPtr(list, 8 + i * IntPtr.Size));
            }

            return members;
        }
        finally
        {
            Marshal.FreeHGlobal(list);
        }
    }
}
'@

<#
.SYNOPSIS
Lance un programme sur le bureau invisible et renvoie son processus, dont le code de sortie reste lisible. Le processus
et ses descendants s'arrêtent avec PowerShell, même tué. Stop-HiddenDesktopProcess est à appeler avant une fin normale.
#>
function Start-HiddenDesktopProcess([string]$Path, [string[]]$Arguments) {
    [RpgHiddenDesktop]::Start($Path, $Arguments -join ' ', (Split-Path $Path -Parent))
}

<#
.SYNOPSIS
À appeler dans un finally : arrête un processus de Start-HiddenDesktopProcess et ses descendants, sauf le client de
licence d'Unity, qui survit alors à PowerShell. Renvoie $true si le processus vivait encore.
#>
function Stop-HiddenDesktopProcess([Diagnostics.Process]$Process) {
    [RpgHiddenDesktop]::Stop($Process)
}
