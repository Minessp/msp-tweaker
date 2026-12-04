using System.IO;
using System.Diagnostics;

namespace MspTweaker;

/// Disk map tab: scan a drive, then serve the tree in pieces the page can draw.
static class DiskApi
{
    static DiskTree? tree;
    static CancellationTokenSource? scan;

    public static void Register(Bridge b)
    {
        b.On("disk.drives", _ => DiskScan.Drives());

        b.On("disk.scan", p =>
        {
            scan?.Cancel();
            var cts = scan = new CancellationTokenSource();
            var last = 0L;
            var sw = Stopwatch.StartNew();
            tree = null;
            try
            {
                tree = DiskScan.Scan(p.Str("root"), (done, total, method) =>
                {
                    if (sw.ElapsedMilliseconds - last < 100) return;
                    last = sw.ElapsedMilliseconds;
                    b.Emit("disk.progress", new { done, total, method });
                }, cts.Token);
            }
            catch (OperationCanceledException) { return null; }
            return Summary(tree);
        });

        b.On("disk.cancel", _ => { scan?.Cancel(); return null; });

        b.On("disk.tree", p =>
        {
            var t = Need();
            var id = p.TryGetProperty("id", out var v) && v.ValueKind == System.Text.Json.JsonValueKind.Number ? v.GetInt32() : t.RootId;
            if (t.Name[id] is null) id = t.RootId;
            // items under this share of the view are merged, which keeps the page under a few thousand rectangles
            var min = Math.Max(1, t.Size[id] / 2500);
            var path = new List<object>();
            for (var x = id; ; x = t.Parent[x]) { path.Insert(0, new { id = x, name = x == t.RootId ? t.Root : t.Name[x] }); if (x == t.RootId) break; }
            return new { path, node = Node(t, id, 8, min) };
        });

        b.On("disk.exts", _ =>
        {
            var t = Need();
            return t.Exts.OrderByDescending(e => e.Value.Size).Take(40).Select(e => new { ext = e.Key, size = e.Value.Size, count = e.Value.Count });
        });

        b.On("disk.open", p =>
        {
            var path = Need().PathOf(p.GetProperty("id").GetInt32());
            Process.Start(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe"), $"/select,\"{path}\"")?.Dispose();
            return null;
        });

        b.On("disk.delete", p =>
        {
            var t = Need();
            var id = p.GetProperty("id").GetInt32();
            var path = t.PathOf(id);
            if (DiskScan.Protected(path, t.Root))
                throw new UnauthorizedAccessException(L.T("msp-tweaker does not delete the drive root, Windows or NTFS system files.", "O msp-tweaker não apaga a raiz do disco, o Windows nem arquivos de sistema do NTFS."));
            b.Ui(() => DiskScan.Recycle(path, b.Hwnd()));
            if (File.Exists(path) || Directory.Exists(path)) throw new IOException(L.T("Part of it is still there: a file may be in use.", "Parte ainda está lá: algum arquivo pode estar em uso."));
            t.Remove(id);
            return Summary(t);
        });
    }

    static DiskTree Need() => tree ?? throw new InvalidOperationException(L.T("Map a drive first.", "Mapeie um disco primeiro."));

    static object Summary(DiskTree t) => new
    {
        root = t.Root, method = t.Method, ms = t.Elapsed, rootId = t.RootId,
        size = t.Size[t.RootId], files = t.Files[t.RootId],
    };

    static object Node(DiskTree t, int id, int depth, long min)
    {
        object[]? kids = null;
        if (t.Dir[id] && depth > 0)
        {
            var all = t.Children(id).OrderByDescending(c => t.Size[c]).ToList();
            var big = all.TakeWhile(c => t.Size[c] >= min).Take(400).ToList();
            var rest = all.Skip(big.Count).ToList();
            var list = big.Select(c => Node(t, c, depth - 1, min)).ToList();
            if (rest.Count > 0)
                list.Add(new { id = -1, name = L.F("{0} smaller items", "{0} itens menores", rest.Count), size = rest.Sum(c => t.Size[c]), files = rest.Sum(c => t.Dir[c] ? t.Files[c] : 1), dir = false, ext = (string?)null, kids = (object[]?)null });
            kids = [.. list];
        }
        return new { id, name = id == t.RootId ? t.Root : t.Name[id], size = t.Size[id], files = t.Dir[id] ? t.Files[id] : 1, dir = t.Dir[id], ext = t.Dir[id] ? null : DiskTree.Ext(t.Name[id]!), kids };
    }
}
