using System.IO;
using System.Buffers.Binary;
using System.Diagnostics;
using System.IO.Enumeration;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace MspTweaker;

/// WinDirStat-style map of one drive, kept as parallel arrays (millions of entries, no object per file).
/// Folder sizes and file counts include everything below them.
sealed class DiskTree
{
    public string Root = "", Method = "";
    public int RootId;
    public long Elapsed;
    public string?[] Name = [];
    public int[] Parent = [];
    public long[] Size = [];
    public int[] Files = [];
    public bool[] Dir = [];
    public int[] FirstChild = [], NextSibling = [];
    public Dictionary<string, (long Size, int Count)> Exts = [];

    public string PathOf(int id)
    {
        var parts = new List<string>();
        for (var x = id; x != RootId; x = Parent[x]) parts.Add(Name[x]!);
        parts.Reverse();
        return Path.Join([Root, .. parts]);
    }

    public IEnumerable<int> Children(int id)
    {
        for (var c = FirstChild[id]; c >= 0; c = NextSibling[c]) yield return c;
    }

    public static string Ext(string name)
    {
        var dot = name.LastIndexOf('.');
        return dot > 0 && dot < name.Length - 1 && name.Length - dot <= 12 ? name[(dot + 1)..].ToLowerInvariant() : "";
    }

    /// Links children to parents, then adds sizes bottom-up. Entries that do not reach the root are left out.
    public void Finish()
    {
        var n = Name.Length;
        FirstChild = new int[n]; NextSibling = new int[n];
        Array.Fill(FirstChild, -1); Array.Fill(NextSibling, -1);
        for (var i = 0; i < n; i++)
        {
            var p = Parent[i];
            if (Name[i] is null || i == RootId || (uint)p >= (uint)n || p == i || Name[p] is null || !Dir[p]) continue;
            NextSibling[i] = FirstChild[p];
            FirstChild[p] = i;
        }
        var order = new List<int>(n);
        var stack = new Stack<int>();
        stack.Push(RootId);
        while (stack.Count > 0)
        {
            var x = stack.Pop();
            order.Add(x);
            Files[x] = 0;
            if (Dir[x]) Size[x] = 0; // a folder's own data (its index) is not counted, as in Explorer
            for (var c = FirstChild[x]; c >= 0; c = NextSibling[c]) stack.Push(c);
        }
        Exts = [];
        for (var k = order.Count - 1; k > 0; k--) // reversed pre-order: children before parents
        {
            var x = order[k];
            Size[Parent[x]] += Size[x];
            Files[Parent[x]] += Dir[x] ? Files[x] : 1;
            if (Dir[x]) continue;
            var e = Ext(Name[x]!);
            Exts[e] = Exts.TryGetValue(e, out var v) ? (v.Size + Size[x], v.Count + 1) : (Size[x], 1);
        }
    }

    /// Drops an entry after it was deleted; Finish leaves its subtree out and recounts sizes and file types.
    public void Remove(int id)
    {
        Name[id] = null;
        Finish();
    }
}

static class DiskScan
{
    public sealed record Drive(string Root, string Label, string Format, long Total, long Free);

    public static List<Drive> Drives() =>
        [.. DriveInfo.GetDrives().Where(d => d.IsReady && d.DriveType is DriveType.Fixed or DriveType.Removable)
            .Select(d => new Drive(d.RootDirectory.FullName, d.VolumeLabel, d.DriveFormat, d.TotalSize, d.TotalFreeSpace))];

    /// progress(done, total, method): total is 0 while walking, since the number of entries is unknown.
    public static DiskTree Scan(string root, Action<long, long, string> progress, CancellationToken ct)
    {
        var sw = Stopwatch.StartNew();
        DiskTree t;
        try { t = new DriveInfo(root).DriveFormat == "NTFS" ? ReadMft(root, progress, ct) : Walk(root, progress, ct); }
        catch (Exception e) when (e is UnauthorizedAccessException or IOException or InvalidDataException) { t = Walk(root, progress, ct); } // not elevated, or an MFT layout this reader does not handle
        t.Finish();
        t.Elapsed = sw.ElapsedMilliseconds;
        return t;
    }

    // ---- folder walk: any file system, no admin needed

    static DiskTree Walk(string root, Action<long, long, string> progress, CancellationToken ct)
    {
        var name = new List<string?> { root };
        var parent = new List<int> { 0 };
        var size = new List<long> { 0 };
        var dir = new List<bool> { true };
        // hidden and system files are real used space; reparse points are not followed (they would count data twice)
        var opts = new EnumerationOptions { IgnoreInaccessible = true, AttributesToSkip = 0, RecurseSubdirectories = false };
        var stack = new Stack<(string Path, int Id)>();
        stack.Push((root, 0));
        while (stack.Count > 0)
        {
            ct.ThrowIfCancellationRequested();
            var (path, id) = stack.Pop();
            var items = new FileSystemEnumerable<(string Name, long Length, bool Dir, bool Link)>(path,
                (ref FileSystemEntry e) => (e.FileName.ToString(), e.Length, e.IsDirectory, (e.Attributes & FileAttributes.ReparsePoint) != 0), opts);
            try
            {
                foreach (var it in items)
                {
                    name.Add(it.Name); parent.Add(id); size.Add(it.Dir ? 0 : it.Length); dir.Add(it.Dir);
                    if (it.Dir && !it.Link) stack.Push((Path.Join(path, it.Name), name.Count - 1));
                }
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } // folder vanished or locked mid-scan
            if (name.Count % 2048 < 64) progress(name.Count, 0, "walk");
        }
        return new DiskTree { Root = root, Method = "walk", RootId = 0, Name = [.. name], Parent = [.. parent], Size = [.. size], Dir = [.. dir], Files = new int[name.Count] };
    }

    // ---- NTFS master file table

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern SafeFileHandle CreateFile(string name, uint access, uint share, IntPtr security, uint disposition, uint flags, IntPtr template);
    [DllImport("kernel32.dll", SetLastError = true)]
    static extern bool DeviceIoControl(SafeFileHandle h, uint code, IntPtr inBuf, int inSize, byte[] outBuf, int outSize, out int returned, IntPtr overlapped);

    const uint GenericRead = 0x80000000, ShareReadWrite = 3, OpenExisting = 3, FsctlGetNtfsVolumeData = 0x00090064;
    const int RootRecord = 5;

    static DiskTree ReadMft(string root, Action<long, long, string> progress, CancellationToken ct)
    {
        using var vol = CreateFile(@"\\.\" + root.TrimEnd('\\'), GenericRead, ShareReadWrite, IntPtr.Zero, OpenExisting, 0, IntPtr.Zero);
        if (vol.IsInvalid) throw new UnauthorizedAccessException($"cannot open the volume: error {Marshal.GetLastWin32Error()}");
        var info = new byte[128];
        if (!DeviceIoControl(vol, FsctlGetNtfsVolumeData, IntPtr.Zero, 0, info, info.Length, out _, IntPtr.Zero))
            throw new IOException($"FSCTL_GET_NTFS_VOLUME_DATA failed: error {Marshal.GetLastWin32Error()}");
        var cluster = BinaryPrimitives.ReadInt32LittleEndian(info.AsSpan(44));
        var recSize = BinaryPrimitives.ReadInt32LittleEndian(info.AsSpan(48));
        var mftBytes = BinaryPrimitives.ReadInt64LittleEndian(info.AsSpan(56));
        var mftLcn = BinaryPrimitives.ReadInt64LittleEndian(info.AsSpan(64));

        // record 0 is $MFT itself; its data runs say where the rest of the table lies
        var first = new byte[Math.Max(cluster, recSize)];
        RandomAccess.Read(vol, first, mftLcn * cluster);
        var rec0 = first.AsSpan(0, recSize);
        if (!Fixup(rec0)) throw new InvalidDataException("$MFT record is damaged");
        var runs = DataRuns(rec0);
        if (runs.Sum(r => r.Length) * cluster < mftBytes) throw new InvalidDataException("$MFT is spread over extension records");

        var count = (int)(mftBytes / recSize);
        var t = new DiskTree
        {
            Root = root, Method = "mft", RootId = RootRecord,
            Name = new string?[count], Parent = new int[count], Size = new long[count], Files = new int[count], Dir = new bool[count],
        };
        var nameSpace = new byte[count];
        const int chunk = 4 << 20;
        var buf = new byte[chunk];
        long index = 0;
        foreach (var (lcn, length) in runs)
        {
            for (long done = 0; done < length * cluster && index < count;)
            {
                ct.ThrowIfCancellationRequested();
                var want = (int)Math.Min(chunk, length * cluster - done);
                var got = RandomAccess.Read(vol, buf.AsSpan(0, want), lcn * cluster + done);
                if (got <= 0) throw new IOException("short read on the MFT");
                for (var o = 0; o + recSize <= got && index < count; o += recSize, index++)
                    Apply(t, nameSpace, (int)index, buf.AsSpan(o, recSize));
                done += got;
                progress(index, count, "mft");
            }
        }
        t.Name[RootRecord] = root;
        t.Dir[RootRecord] = true;
        return t;
    }

    static void Apply(DiskTree t, byte[] nameSpace, int index, Span<byte> rec)
    {
        if (!ParseRecord(rec, out var r) || !r.InUse) return;
        var id = r.Base >= 0 ? (int)Math.Min(r.Base, int.MaxValue) : index;
        if ((uint)id >= (uint)t.Name.Length) return;
        if (r.Base < 0) t.Dir[id] = r.IsDir;
        if (r.HasSize) t.Size[id] = r.Size;
        // the DOS 8.3 alias is the last choice; any long name replaces it
        if (r.Name is not null && (t.Name[id] is null || nameSpace[id] == 2 && r.NameSpace != 2))
        {
            t.Name[id] = r.Name;
            t.Parent[id] = (int)Math.Min(r.Parent, int.MaxValue);
            nameSpace[id] = r.NameSpace;
        }
    }

    public record struct Record(bool InUse, bool IsDir, long Base, string? Name, byte NameSpace, long Parent, long Size, bool HasSize);

    /// One FILE record, after Fixup. Base is the owning record for extension records, -1 for base records.
    public static bool ParseRecord(Span<byte> r, out Record rec)
    {
        rec = default;
        if (!Fixup(r)) return false;
        var flags = U16(r, 0x16);
        var baseRef = (long)(BinaryPrimitives.ReadUInt64LittleEndian(r[0x20..]) & 0xFFFFFFFFFFFF);
        rec = new Record((flags & 1) != 0, (flags & 2) != 0, baseRef == 0 ? -1 : baseRef, null, 0, 0, 0, false);
        for (int off = U16(r, 0x14); off + 16 <= r.Length;)
        {
            var type = BinaryPrimitives.ReadUInt32LittleEndian(r[off..]);
            var len = (int)BinaryPrimitives.ReadUInt32LittleEndian(r[(off + 4)..]);
            if (type == 0xFFFFFFFF || len < 16 || off + len > r.Length) break;
            var resident = r[off + 8] == 0;
            if (type == 0x30 && resident) // $FILE_NAME
            {
                var v = off + U16(r, off + 0x14);
                int nameLen = r[v + 0x40], ns = r[v + 0x41];
                if (v + 0x42 + nameLen * 2 <= off + len && (rec.Name is null || rec.NameSpace == 2 && ns != 2))
                    rec = rec with
                    {
                        Name = Encoding.Unicode.GetString(r.Slice(v + 0x42, nameLen * 2)), NameSpace = (byte)ns,
                        Parent = (long)(BinaryPrimitives.ReadUInt64LittleEndian(r[v..]) & 0xFFFFFFFFFFFF),
                    };
            }
            else if (type == 0x80 && r[off + 9] == 0) // unnamed $DATA; named streams are left out
            {
                if (resident) rec = rec with { Size = BinaryPrimitives.ReadUInt32LittleEndian(r[(off + 0x10)..]), HasSize = true };
                else if (BinaryPrimitives.ReadUInt64LittleEndian(r[(off + 0x10)..]) == 0) // only the first fragment holds the real size
                    rec = rec with { Size = BinaryPrimitives.ReadInt64LittleEndian(r[(off + 0x30)..]), HasSize = true };
            }
            off += len;
        }
        return true;
    }

    /// Restores the last two bytes of every 512-byte stride from the update sequence array; false on a torn or foreign record.
    public static bool Fixup(Span<byte> r)
    {
        if (r.Length < 0x30 || BinaryPrimitives.ReadUInt32LittleEndian(r) != 0x454C4946) return false; // "FILE"
        int usa = U16(r, 4), n = U16(r, 6);
        if (n == 0 || usa + n * 2 > r.Length) return false;
        var usn = U16(r, usa);
        for (var i = 1; i < n; i++)
        {
            var pos = i * 512 - 2;
            if (pos + 2 > r.Length) break;
            if (U16(r, pos) != usn) return false;
            r[pos] = r[usa + i * 2];
            r[pos + 1] = r[usa + i * 2 + 1];
        }
        return true;
    }

    /// Cluster runs of the unnamed non-resident $DATA in a fixed-up record.
    public static List<(long Lcn, long Length)> DataRuns(ReadOnlySpan<byte> r)
    {
        for (int off = U16(r, 0x14); off + 16 <= r.Length;)
        {
            var type = BinaryPrimitives.ReadUInt32LittleEndian(r[off..]);
            var len = (int)BinaryPrimitives.ReadUInt32LittleEndian(r[(off + 4)..]);
            if (type == 0xFFFFFFFF || len < 16 || off + len > r.Length) break;
            if (type == 0x80 && r[off + 8] != 0 && r[off + 9] == 0) return Runs(r[off..(off + len)], U16(r, off + 0x20));
            off += len;
        }
        throw new InvalidDataException("no $DATA runs");
    }

    public static List<(long Lcn, long Length)> Runs(ReadOnlySpan<byte> a, int at)
    {
        var runs = new List<(long, long)>();
        long lcn = 0;
        while (at < a.Length && a[at] != 0)
        {
            int lenBytes = a[at] & 0xF, offBytes = a[at] >> 4;
            at++;
            if (at + lenBytes + offBytes > a.Length) throw new InvalidDataException("run list overflows the attribute");
            long length = 0, delta = 0;
            for (var i = 0; i < lenBytes; i++) length |= (long)a[at + i] << (8 * i);
            at += lenBytes;
            for (var i = 0; i < offBytes; i++) delta |= (long)a[at + i] << (8 * i);
            if (offBytes > 0 && (a[at + offBytes - 1] & 0x80) != 0) delta |= -1L << (8 * offBytes); // the offset is signed
            at += offBytes;
            if (offBytes == 0) throw new InvalidDataException("sparse run in $MFT");
            lcn += delta;
            runs.Add((lcn, length));
        }
        return runs;
    }

    static int U16(ReadOnlySpan<byte> r, int at) => BinaryPrimitives.ReadUInt16LittleEndian(r[at..]);

    // ---- actions

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct ShFileOp
    {
        public IntPtr Hwnd; public uint Func;
        public string From; public string? To;
        public ushort Flags; public bool Aborted; public IntPtr Mappings; public string? Title;
    }
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SHFileOperation(ref ShFileOp op);

    /// Sends a file or folder to the Recycle Bin. Windows asks first when an item is too big to recycle, instead of deleting it for good.
    public static void Recycle(string path, IntPtr owner)
    {
        const ushort AllowUndo = 0x40, NoConfirmation = 0x10, WantNukeWarning = 0x4000;
        var op = new ShFileOp { Hwnd = owner, Func = 3, From = path + "\0\0", Flags = AllowUndo | NoConfirmation | WantNukeWarning };
        var err = SHFileOperation(ref op);
        if (err != 0) throw new IOException(L.F("Windows could not move it to the Recycle Bin (error {0}).", "O Windows não conseguiu mover para a Lixeira (erro {0}).", err));
        if (op.Aborted) throw new OperationCanceledException(L.T("Cancelled.", "Cancelado."));
    }

    /// The drive root, Windows itself and the NTFS metafiles are never offered for deletion.
    public static bool Protected(string path, string root)
    {
        var full = Path.GetFullPath(path).TrimEnd('\\');
        var win = Environment.GetFolderPath(Environment.SpecialFolder.Windows).TrimEnd('\\');
        return full.Length <= root.TrimEnd('\\').Length
            || full.Equals(win, StringComparison.OrdinalIgnoreCase) || full.StartsWith(win + "\\", StringComparison.OrdinalIgnoreCase)
            || Path.GetFileName(full).StartsWith('$') && Path.GetDirectoryName(full)?.TrimEnd('\\').Length == root.TrimEnd('\\').Length
            || full.Contains(@"\System Volume Information", StringComparison.OrdinalIgnoreCase);
    }
}
