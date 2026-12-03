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
}
