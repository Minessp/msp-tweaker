using System.Diagnostics;
using System.Runtime.InteropServices;

namespace MspTweaker;

/// RAMMap's views from the memory manager: what every physical page is used for and which list it sits on,
/// standby by priority, physical ranges, per-process working sets, and the empty commands.
/// The page queries are the undocumented Superfetch class RAMMap uses; on a build where they fail, Use counts is left out.
static class MemMap
{
    [DllImport("ntdll.dll")] static extern int NtQuerySystemInformation(int infoClass, IntPtr info, int size, out int returned);
    [DllImport("ntdll.dll")] static extern int NtSetSystemInformation(int infoClass, IntPtr info, int size);

    const int SuperfetchInformation = 79, FileCacheInformationEx = 81, CombinePhysicalMemory = 130;
    const int PfnQuery = 6, MemoryRangesQuery = 17;

    // SUPERFETCH_INFORMATION: Version 45, Magic 'kuhC', class, data, length
    [StructLayout(LayoutKind.Sequential)]
    struct SuperfetchInfo { public uint Version, Magic; public int InfoClass; public IntPtr Data; public uint Length; }

    static int Superfetch(int infoClass, IntPtr data, int length)
    {
        var info = new SuperfetchInfo { Version = 45, Magic = 0x6B756843, InfoClass = infoClass, Data = data, Length = (uint)length };
        var h = GCHandle.Alloc(info, GCHandleType.Pinned);
        try { return NtQuerySystemInformation(SuperfetchInformation, h.AddrOfPinnedObject(), Marshal.SizeOf<SuperfetchInfo>(), out _); }
        finally { h.Free(); }
    }

    public sealed record Range(ulong StartPfn, ulong Pages);

    /// Physical memory ranges. Newer builds answer only to the version 2 layout (an extra flags field), older ones to version 1.
    public static List<Range> Ranges()
    {
        Mem.EnsurePrivilege();
        const int size = 64 * 1024;
        var buf = Marshal.AllocHGlobal(size);
        try
        {
            foreach (var version in new[] { 2, 1 })
            {
                Zero(buf, size);
                Marshal.WriteInt32(buf, version);
                if (Superfetch(MemoryRangesQuery, buf, size) < 0) continue;
                var count = Marshal.ReadInt32(buf, version == 2 ? 8 : 4);
                var first = version == 2 ? 16 : 8;
                return [.. Enumerable.Range(0, count).Select(i => new Range(
                    (ulong)Marshal.ReadInt64(buf, first + i * 16), (ulong)Marshal.ReadInt64(buf, first + i * 16 + 8)))];
            }
            throw new InvalidOperationException("this Windows build does not answer the memory range query");
        }
        finally { Marshal.FreeHGlobal(buf); }
    }

    public const int Uses = 14, Lists = 8; // 12 = pages on the zeroed, free or bad lists (RAMMap's Unused), 13 = use codes past kernel stack

    /// Pages by use (process private, mapped file, shareable, page table, paged and nonpaged pool, system PTE,
    /// session private, metafile, AWE, driver locked, kernel stack) and by list (zeroed, free, standby, modified,
    /// modified no-write, bad, active, transition).
    public static long[,] UseCounts(List<Range> ranges, Action<double>? progress = null)
    {
        Mem.EnsurePrivilege();
        // PF_PFN_PRIO_REQUEST: version, flags, count, SYSTEM_MEMORY_LIST_INFORMATION (22 pointers), then 24-byte MMPFN_IDENTITY entries
        const int batch = 4096, head = 16 + 22 * 8, entry = 24;
        var size = head + batch * entry;
        var counts = new long[Uses, Lists];
        var total = ranges.Aggregate(0UL, (a, r) => a + r.Pages);
        ulong done = 0;
        var buf = Marshal.AllocHGlobal(size);
        try
        {
            foreach (var r in ranges)
                for (var pfn = r.StartPfn; pfn < r.StartPfn + r.Pages; pfn += batch)
                {
                    var n = (int)Math.Min(batch, r.StartPfn + r.Pages - pfn);
                    Zero(buf, size);
                    Marshal.WriteInt32(buf, 0, 1);
                    Marshal.WriteInt32(buf, 4, 1);
                    Marshal.WriteInt64(buf, 8, n);
                    for (var i = 0; i < n; i++) Marshal.WriteInt64(buf, head + i * entry + 8, (long)(pfn + (ulong)i));
                    var st = Superfetch(PfnQuery, buf, size);
                    if (st < 0) throw new InvalidOperationException($"page query failed: 0x{st:X8}");
                    for (var i = 0; i < n; i++)
                    {
                        var info = (ulong)Marshal.ReadInt64(buf, head + i * entry); // MEMORY_FRAME_INFORMATION bit fields
                        var use = (int)(info & 0xF);
                        var list = (int)(info >> 4 & 0x7);
                        use = list is 0 or 1 or 5 ? 12 : Math.Min(use, 12) + (use >= 12 ? 1 : 0); // zeroed, free and bad pages have no use
                        counts[use, list]++;
                    }
                    done += (ulong)n;
                    progress?.Invoke((double)done / total);
                }
        }
        finally { Marshal.FreeHGlobal(buf); }
        return counts;
    }

    /// Standby pages and pages repurposed from standby, by priority 0..7 (SYSTEM_MEMORY_LIST_INFORMATION).
    public static (long[] Standby, long[] Repurposed) Priorities()
    {
        var l = Mem.ListPages();
        return (l[5..13], l[13..21]);
    }

    public sealed record ProcessRow(int Pid, string Name, long WorkingSet, long Private, long PeakWorkingSet);

    // documented counters; RAMMap's per-process standby needs a private-source query whose layout changes per build
    public static List<ProcessRow> Processes()
    {
        var rows = new List<ProcessRow>();
        foreach (var p in Process.GetProcesses())
            using (p)
            {
                try { rows.Add(new(p.Id, p.ProcessName, p.WorkingSet64, p.PrivateMemorySize64, p.PeakWorkingSet64)); }
                catch (Exception e) when (e is InvalidOperationException or System.ComponentModel.Win32Exception) { } // exited
            }
        return [.. rows.OrderByDescending(r => r.WorkingSet)];
    }

    // ---- RAMMap's Empty menu

    public static void EmptyWorkingSets() => Mem.Command(2);      // MemoryEmptyWorkingSets
    public static void FlushModified() => Mem.Command(3);         // MemoryFlushModifiedList
    public static void PurgeStandby() => Mem.Command(4);          // MemoryPurgeStandbyList
    public static void PurgeLowPriorityStandby() => Mem.Command(5); // MemoryPurgeLowPriorityStandbyList

    /// Shrinks the system file cache working set to nothing (SYSTEM_FILECACHE_INFORMATION with -1 limits).
    public static void EmptySystemWorkingSet()
    {
        Mem.EnsurePrivilege("SeIncreaseQuotaPrivilege");
        const int size = 64; // x64 layout: sizes at 0 and 8, fault count at 16, min and max working set at 24 and 32
        var buf = Marshal.AllocHGlobal(size);
        try
        {
            Zero(buf, size);
            Marshal.WriteInt64(buf, 24, -1); // MinimumWorkingSet
            Marshal.WriteInt64(buf, 32, -1); // MaximumWorkingSet
            var st = NtSetSystemInformation(FileCacheInformationEx, buf, size);
            if (st < 0) throw new InvalidOperationException($"NtSetSystemInformation failed: 0x{st:X8}");
        }
        finally { Marshal.FreeHGlobal(buf); }
    }

    /// Merges identical pages (MEMORY_COMBINE_INFORMATION_EX); returns how many were combined.
    public static long CombinePages()
    {
        Mem.EnsurePrivilege();
        const int size = 24;
        var buf = Marshal.AllocHGlobal(size);
        try
        {
            Zero(buf, size);
            var st = NtSetSystemInformation(CombinePhysicalMemory, buf, size);
            if (st < 0) throw new InvalidOperationException($"NtSetSystemInformation failed: 0x{st:X8}");
            return Marshal.ReadInt64(buf, 8);
        }
        finally { Marshal.FreeHGlobal(buf); }
    }

    static void Zero(IntPtr p, int size)
    {
        for (var i = 0; i < size; i += 8) Marshal.WriteInt64(p, i, 0);
    }
}
