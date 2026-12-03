using System.Diagnostics;
using System.Runtime.InteropServices;

namespace MspTweaker;

/// Physical memory lists and the two clean-ups Windows exposes for them. Sizes in MB.
static class Mem
{
    public sealed record Counters(long TotalMb, long InUseMb, long StandbyMb, long ModifiedMb, long FreeMb);

    [DllImport("ntdll.dll")] static extern int NtQuerySystemInformation(int infoClass, ulong[] info, int size, out int returned);
    [DllImport("ntdll.dll")] static extern int NtSetSystemInformation(int infoClass, ref int info, int size);
    [DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx(ref MemoryStatus status);
    [DllImport("psapi.dll")] static extern bool EmptyWorkingSet(IntPtr process);
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr window, out uint pid);
    [DllImport("advapi32.dll", SetLastError = true)] static extern bool OpenProcessToken(IntPtr process, uint access, out IntPtr token);
    [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)] static extern bool LookupPrivilegeValue(string? system, string name, out long luid);
    [DllImport("advapi32.dll", SetLastError = true)] static extern bool AdjustTokenPrivileges(IntPtr token, bool disableAll, ref TokenPrivilege state, int size, IntPtr prev, IntPtr ret);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr handle);

    [StructLayout(LayoutKind.Sequential)]
    struct MemoryStatus { public uint Length, Load; public ulong Total, Avail, TotalPage, AvailPage, TotalVirtual, AvailVirtual, AvailExtended; }

    [StructLayout(LayoutKind.Sequential, Pack = 4)]
    struct TokenPrivilege { public int Count; public long Luid; public int Attributes; }

    const int MemoryListInfo = 80; // SystemMemoryListInformation
    const int PurgeStandby = 4; // SYSTEM_MEMORY_LIST_COMMAND

    // the memory-list query and commands check this privilege; admins hold it disabled
    static readonly bool privileged = Enable("SeProfileSingleProcessPrivilege");

    static bool Enable(string privilege)
    {
        if (!OpenProcessToken(Process.GetCurrentProcess().Handle, 0x28, out var token)) return false; // ADJUST_PRIVILEGES | QUERY
        try
        {
            if (!LookupPrivilegeValue(null, privilege, out var luid)) return false;
            var tp = new TokenPrivilege { Count = 1, Luid = luid, Attributes = 2 }; // SE_PRIVILEGE_ENABLED
            return AdjustTokenPrivileges(token, false, ref tp, Marshal.SizeOf<TokenPrivilege>(), IntPtr.Zero, IntPtr.Zero)
                && Marshal.GetLastWin32Error() == 0; // ERROR_NOT_ALL_ASSIGNED also returns true
        }
        finally { CloseHandle(token); }
    }

    public static Counters Read()
    {
        var ms = new MemoryStatus { Length = (uint)Marshal.SizeOf<MemoryStatus>() };
        GlobalMemoryStatusEx(ref ms);
        const long mb = 1024 * 1024;
        // SYSTEM_MEMORY_LIST_INFORMATION: zero, free, modified, modified-no-write, bad, standby by priority[8], repurposed[8], modified-pagefile
        var info = new ulong[22];
        var st = privileged ? NtQuerySystemInformation(MemoryListInfo, info, info.Length * 8, out _) : -1;
        if (st < 0) return new((long)(ms.Total / mb), (long)((ms.Total - ms.Avail) / mb), -1, -1, -1); // -1 = unknown without the privilege
        long Pages(int from, int count) => (long)info.Skip(from).Take(count).Aggregate(0UL, (a, b) => a + b) * Environment.SystemPageSize / mb;
        return new((long)(ms.Total / mb), (long)((ms.Total - ms.Avail) / mb), Pages(5, 8), Pages(2, 2), Pages(0, 2));
    }

    /// Drops cached file pages; they are read from disk again when needed.
    public static void ClearStandby() => Command(PurgeStandby);

    /// Trims every process except the one in the foreground (the game), so it is not hit by page faults.
    public static int TrimBackground()
    {
        GetWindowThreadProcessId(GetForegroundWindow(), out var fg);
        var trimmed = 0;
        foreach (var p in Process.GetProcesses())
            using (p)
            {
                if (p.Id == fg || p.Id <= 4) continue; // Idle and System
                try { if (EmptyWorkingSet(p.Handle)) trimmed++; }
                catch (Exception e) when (e is System.ComponentModel.Win32Exception or InvalidOperationException) { } // protected or already exited
            }
        return trimmed;
    }

    /// Raw SYSTEM_MEMORY_LIST_INFORMATION in pages: zero, free, modified, modified-no-write, bad, standby[8], repurposed[8], modified-pagefile.
    public static long[] ListPages()
    {
        EnsurePrivilege();
        var info = new ulong[22];
        var st = NtQuerySystemInformation(MemoryListInfo, info, info.Length * 8, out _);
        if (st < 0) throw new InvalidOperationException($"NtQuerySystemInformation failed: 0x{st:X8}");
        return [.. info.Select(v => (long)v)];
    }

    public static void EnsurePrivilege(string name = "SeProfileSingleProcessPrivilege")
    {
        if (name == "SeProfileSingleProcessPrivilege" ? !privileged : !Enable(name))
            throw new UnauthorizedAccessException(NoPrivilege(name));
    }

    static string NoPrivilege(string name) =>
        L.F("Windows did not grant {0}. Run msp-tweaker as administrator.", "O Windows não concedeu {0}. Abra o msp-tweaker como administrador.", name);

    internal static void Command(int command)
    {
        if (!privileged) throw new UnauthorizedAccessException(NoPrivilege("SeProfileSingleProcessPrivilege"));
        var st = NtSetSystemInformation(MemoryListInfo, ref command, sizeof(int));
        if (st < 0) throw new InvalidOperationException($"NtSetSystemInformation failed: 0x{st:X8}");
    }
}
