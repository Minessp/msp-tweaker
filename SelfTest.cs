namespace MspTweaker;

/// Pure parser checks, no system access. Run: msp-tweaker.exe --selftest
static class SelfTest
{
    public static List<string> Run()
    {
        var failures = new List<string>();
        void Check(bool ok, string name) { if (!ok) failures.Add(name); }

        Check(Sys.KvSet("VRROptimizeEnable=0;", "SwapEffectUpgradeEnable", "1") == "VRROptimizeEnable=0;SwapEffectUpgradeEnable=1;", "KvSet keeps other keys");
        Check(Sys.KvSet("SwapEffectUpgradeEnable=0;AutoHDREnable=1;", "SwapEffectUpgradeEnable", "1") == "AutoHDREnable=1;SwapEffectUpgradeEnable=1;", "KvSet replaces without duplicating");
        Check(Sys.KvSet(null, "A", "1") == "A=1;", "KvSet on missing value");
        Check(Sys.KvGet("A=1;B=2;", "B") == "2" && Sys.KvGet("AB=1;", "A") is null && Sys.KvGet(null, "A") is null, "KvGet");

        const string powercfg = """
            Power Setting GUID: 893dee8e-2bef-41e0-89c6-b55d0929964c  (Estado mínimo do processador)
              Configuração Mínima Possível: 0x00000000
              Configuração Máxima Possível: 0x00000064
              Incremento de Configurações Possíveis: 0x00000001
            Índice de Configuração de Energia CA Atual: 0x00000064
            Índice de Configuração de Energia CC Atual: 0x00000005
            """;
        Check(Sys.ParseAcDc(powercfg) == (100, 5), "ParseAcDc reads the last two values (AC, DC) on localized output");

        const string bcd = """
            Carregador de Inicialização do Windows
            -------------------------------
            identifier              {current}
            description             Windows 11
            useplatformclock        Yes
            hypervisorlaunchtype    Auto
            """;
        var b = Sys.ParseBcd(bcd.Replace("\n", "\r\n"));
        Check(b["hypervisorlaunchtype"] == "Auto" && b.ContainsKey("USEPLATFORMCLOCK") && b.Count == 4, "ParseBcd skips the header and handles CRLF");

        Check(MftFixture(), "MFT record: fixup, long name over the DOS alias, $DATA size");
        var runs = DiskScan.Runs([0x21, 0x18, 0x34, 0x56, 0x11, 0x05, 0xF0, 0x00], 0);
        Check(runs.Count == 2 && runs[0] == (0x5634, 0x18) && runs[1] == (0x5634 - 16, 5), "MFT run list with a negative offset");
        var tree = new DiskTree { Root = @"X:\", RootId = 0, Name = [@"X:\", "a", "b.txt", "c.TXT", "lost"], Parent = [0, 0, 1, 0, 9],
            Size = [0, 0, 100, 50, 7], Dir = [true, true, false, false, false], Files = new int[5] };
        tree.Finish();
        Check(tree.Size[0] == 150 && tree.Files[0] == 2 && tree.Size[1] == 100 && tree.Exts["txt"] == (150, 2) && tree.PathOf(2) == @"X:\a\b.txt", "disk tree sums sizes bottom-up and skips orphans");
        tree.Remove(2);
        Check(tree.Size[0] == 50 && tree.Size[1] == 0 && tree.Files[0] == 1 && tree.FirstChild[1] == -1, "disk tree removal updates every ancestor");
        Check(Catalog.All.Select(t => t.Id).Distinct().Count() == Catalog.All.Length, "tweak ids are unique (they key the backups)");
        Check(Sys.Encode(Sys.Decode("dword:2")) == "dword:2" && Sys.Decode("sz:a=1;b") is "a=1;b" && Sys.Decode(null) is null, "backup Encode/Decode");

        string[] ini = [";META", "[A]", "bX=1", "bXY=2", "", "[B]", "bX=3", ""];
        Check(Sys.IniValue(ini, "B", "bX") == "3" && Sys.IniValue(ini, "A", "bXY") == "2" && Sys.IniValue(ini, "C", "bX") is null, "IniValue reads the key in its own section");
        Check(Sys.IniEdit(ini, "A", "bX", "0").SequenceEqual([";META", "[A]", "bX=0", "bXY=2", "", "[B]", "bX=3", ""]), "IniEdit replaces only in its section");
        Check(Sys.IniEdit(ini, "A", "bZ", "5").SequenceEqual([";META", "[A]", "bX=1", "bXY=2", "bZ=5", "", "[B]", "bX=3", ""]), "IniEdit adds after the section's last line");
        Check(Sys.IniEdit(ini, "C", "k", "v").SequenceEqual([.. ini, "[C]", "k=v"]), "IniEdit creates a missing section");
        Check(Sys.IniEdit(Sys.IniEdit(ini, "B", "new", "1"), "B", "new", null).SequenceEqual(ini), "IniEdit delete undoes an insert");
        Check(Sys.IniEdit(ini, "A", "missing", null).SequenceEqual(ini), "IniEdit delete of a missing key changes nothing");

        var q = Dns.Build(0x1234, "a.bc");
        Check(q.SequenceEqual(new byte[] { 0x12, 0x34, 1, 0, 0, 1, 0, 0, 0, 0, 0, 0, 1, (byte)'a', 2, (byte)'b', (byte)'c', 0, 0, 1, 0, 1 }), "Dns.Build makes an A query with recursion");
        Check(Dns.IsAnswer([0x12, 0x34, 0x81, 0x80, 0, 1, 0, 1, 0, 0, 0, 0], 0x1234) && Dns.IsAnswer([0x12, 0x34, 0x81, 0x83, 0, 1, 0, 0, 0, 0, 0, 0], 0x1234)
              && !Dns.IsAnswer([0x12, 0x35, 0x81, 0x80, 0, 1, 0, 1, 0, 0, 0, 0], 0x1234) && !Dns.IsAnswer([0x12, 0x34, 0x81, 0x82, 0, 1, 0, 0, 0, 0, 0, 0], 0x1234),
              "Dns.IsAnswer accepts NOERROR/NXDOMAIN for our id only");
        Check(Math.Abs(GamePing.Km(-23.5, -46.6, 50.1, 8.7) - 9823) < 20, "GamePing.Km great-circle distance");
        Check(GamePing.Games.Length > 0 && GamePing.Games.All(g => g.Provider is "aws" or "epic" or "valve" && (g.Provider != "valve" || g.Appid > 0) && g.Source.StartsWith("https://")),
              "games.json: every game has a known provider, an appid for Valve and a source");

        foreach (var (code, _) in L.Languages)
        {
            if (code is "en" or "pt") continue;
            var table = L.Load(code);
            Check(L.LabelTexts.All(t => t.En == t.Pt || table.ContainsKey(t.En)), $"Lang/{code}.json covers every label");
            Check(table.All(e => Holes(e.Key) == Holes(e.Value)), $"Lang/{code}.json keeps the format holes of the English text");
        }

        return failures;
    }

    // "{0}", "{1:t}" and the like, sorted: a translation must keep exactly the holes of its English key
    static string Holes(string s) => string.Join(",", System.Text.RegularExpressions.Regex.Matches(s, @"\{\d[^}]*\}").Select(m => m.Value).Order());

    // a 1 KB FILE record with two strides, a DOS and a Win32 name, and non-resident $DATA
    static bool MftFixture()
    {
        var r = new byte[1024];
        void W16(int at, int v) { r[at] = (byte)v; r[at + 1] = (byte)(v >> 8); }
        void W32(int at, long v) { for (var i = 0; i < 4; i++) r[at + i] = (byte)(v >> (8 * i)); }
        void W64(int at, long v) { for (var i = 0; i < 8; i++) r[at + i] = (byte)(v >> (8 * i)); }
        "FILE"u8.CopyTo(r);
        W16(4, 0x30); W16(6, 3); W16(0x14, 0x38); W16(0x16, 1);
        var off = 0x38;
        foreach (var (name, ns) in new[] { ("PROGRA~1", 2), ("Program Files", 1) })
        {
            var len = (0x18 + 0x42 + name.Length * 2 + 7) & ~7;
            W32(off, 0x30); W32(off + 4, len); W32(off + 0x10, 0x42 + name.Length * 2); W16(off + 0x14, 0x18);
            W64(off + 0x18, 5 | (1L << 48));
            r[off + 0x18 + 0x40] = (byte)name.Length; r[off + 0x18 + 0x41] = (byte)ns;
            System.Text.Encoding.Unicode.GetBytes(name).CopyTo(r, off + 0x18 + 0x42);
            off += len;
        }
        W32(off, 0x80); W32(off + 4, 0x48); r[off + 8] = 1; W16(off + 0x20, 0x40); W64(off + 0x30, 12345);
        r[off + 0x40] = 0x11; r[off + 0x41] = 1; r[off + 0x42] = 9;
        off += 0x48;
        W32(off, unchecked((int)0xFFFFFFFF));
        // update sequence: the real bytes move into the array, the sequence number takes their place
        W16(0x30, 7);
        for (var i = 1; i <= 2; i++) { r[0x30 + i * 2] = r[i * 512 - 2]; r[0x30 + i * 2 + 1] = r[i * 512 - 1]; W16(i * 512 - 2, 7); }
        r[0x30 + 4] = 0xAB; // a byte the fixup must restore
        if (!DiskScan.ParseRecord(r, out var rec)) return false;
        return rec.InUse && !rec.IsDir && rec.Base == -1 && rec.Name == "Program Files" && rec.Parent == 5 && rec.Size == 12345 && rec.HasSize
            && r[1022] == 0xAB && DiskScan.DataRuns(r) is [(9, 1)];
    }
}
