using System.Globalization;
using System.Net;
using System.Text.Json;
using Microsoft.Win32;

namespace MspTweaker;

/// Bridge methods for the tool pages: network, memory, timer and debloat.
static class ToolApi
{
    const string Prefs = @"HKCU\Software\msp-tweaker";
    const string DnsId = "dns", TimerId = "timer-hold";
    const int NearestRegions = 8;

    public sealed record DnsServer(string Name, string[] Ips, string Url, bool Filter = false, string[]? Countries = null);

    static readonly DnsServer[] Servers = LoadServers();
    static readonly Dictionary<string, Dns.Result> measured = [];

    static DnsServer[] LoadServers()
    {
        using var s = typeof(ToolApi).Assembly.GetManifestResourceStream("MspTweaker.Data.dns.json")!;
        using var doc = JsonDocument.Parse(s);
        return doc.RootElement.GetProperty("servers").Deserialize<DnsServer[]>(Bridge.Json)!;
    }

    static string Country => Sys.RegGet(Prefs, "country") as string ?? RegionInfo.CurrentRegion.TwoLetterISORegionName;

    static void SavePref(string name, string value)
    {
        using var k = Registry.CurrentUser.CreateSubKey(@"Software\msp-tweaker", true);
        k.SetValue(name, value);
    }

    public static void Register(Bridge b)
    {
        RegisterNetwork(b);
        RegisterMemory(b);
        RegisterTimer(b);
        RegisterDebloat(b);
    }

    // ---- network

    // every country .NET knows, named in the Windows display language
    static IEnumerable<object> Countries() =>
        CultureInfo.GetCultures(CultureTypes.SpecificCultures)
            .Select(c => { try { return new RegionInfo(c.Name); } catch (ArgumentException) { return null; } })
            .OfType<RegionInfo>().Where(r => r.TwoLetterISORegionName.Length == 2)
            .DistinctBy(r => r.TwoLetterISORegionName).OrderBy(r => r.DisplayName)
            .Select(r => new { code = r.TwoLetterISORegionName, name = r.DisplayName });

    static string ProviderNote(GamePing.Game g) => g.Provider switch
    {
        "aws" => L.T("Hosted on Amazon GameLift: pings the GameLift beacon of each AWS region (UDP 7770).",
                     "Hospedado no Amazon GameLift: pinga o beacon do GameLift de cada região AWS (UDP 7770)."),
        "valve" => L.T("Valve's relay network: pings one relay of each point of presence Steam lists for this game (ICMP).",
                       "Rede de relays da Valve: pinga um relay de cada ponto de presença que a Steam lista para o jogo (ICMP)."),
        _ => L.T("Epic's own ping host for each Fortnite region (ICMP).", "Host de ping da própria Epic para cada região do Fortnite (ICMP)."),
    } + " " + L.F("Shows the {0} regions nearest to the chosen country; 10 samples each.",
                  "Mostra as {0} regiões mais próximas do país escolhido; 10 amostras cada.", NearestRegions);

    static object Ping(Sys.PingStats s) => new
    {
        name = s.Target, avg = s.AvgMs, jitter = s.JitterMs, lost = s.Lost, sent = s.Sent,
        text = s.Lost == s.Sent ? L.T("No reply", "Sem resposta")
            : L.F("{0:0} ms, jitter {1:0.0} ms, {2:0}% loss", "{0:0} ms, variação {1:0.0} ms, {2:0}% de perda", s.AvgMs, s.JitterMs, 100.0 * s.Lost / s.Sent),
    };

    static string DnsText(Dns.Result r) =>
        r.Lost == r.Sent ? L.T("No reply", "Sem resposta")
        : r.Lost == 0 ? $"{r.MedianMs:0} ms"
        : L.F("{0:0} ms, {1:0}% lost", "{0:0} ms, {1:0}% perdidas", r.MedianMs, 100.0 * r.Lost / r.Sent);

    static void RegisterNetwork(Bridge b)
    {
        b.On("net.init", _ => new
        {
            country = Country,
            countries = Countries(),
            games = GamePing.Games.Select(g => new { name = g.Name, note = ProviderNote(g) }),
        });

        b.On("net.country", p => { SavePref("country", p.Str("code")); return null; });

        // each region is pushed as "net.ping.row" when it finishes, so the list fills in live
        b.OnAsync("net.ping", async p =>
        {
            var game = GamePing.Games.First(g => g.Name == p.Str("game"));
            var regions = GamePing.Nearest(await GamePing.Regions(game), Country, NearestRegions);
            b.Emit("net.ping.start", regions.Select(r => r.Name));
            var stats = await Task.WhenAll(regions.Select(async r =>
            {
                var s = await GamePing.Measure(r);
                b.Emit("net.ping.row", Ping(s));
                return s;
            }));
            return stats.Length;
        });

        b.On("dns.list", _ =>
        {
            var current = Sys.CurrentDns();
            var country = Country;
            return new
            {
                current = current.Length == 0 ? "—" : string.Join(", ", current),
                canRevert = Backup.Has(DnsId),
                // fastest first, loss weighs as 100 ms per 1%; unmeasured and silent ones last
                servers = Servers.Where(x => x.Countries is null || x.Countries.Contains(country))
                    .OrderBy(x => measured.TryGetValue(x.Ips[0], out var m) && m.Lost < m.Sent ? m.MedianMs + 10000.0 * m.Lost / m.Sent : double.MaxValue)
                    .Select(x => new
                    {
                        name = x.Filter ? x.Name + L.T(" (blocks malware domains)", " (bloqueia domínios de malware)") : x.Name,
                        ips = x.Ips,
                        inUse = current.Length > 0 && current[0] == x.Ips[0],
                        ms = measured.TryGetValue(x.Ips[0], out var m) && m.Lost < m.Sent ? m.MedianMs : (double?)null,
                        text = measured.TryGetValue(x.Ips[0], out var r) ? DnsText(r) : null,
                    }),
            };
        });

        b.OnAsync("dns.bench", async p =>
        {
            var ips = p.GetProperty("ips").EnumerateArray().Select(e => e.GetString()!).ToList();
            await Task.WhenAll(ips.Select(async ip =>
            {
                var r = await Dns.Bench(ip);
                lock (measured) measured[r.Server] = r;
                b.Emit("dns.row", new { ip, text = DnsText(r) });
            }));
            return null;
        });

        b.On("dns.use", p => { Sys.DnsSet(DnsId, p.GetProperty("ips").EnumerateArray().Select(e => e.GetString()!).ToArray()); return null; });
        b.On("dns.revert", _ => { Backup.Restore(DnsId); return null; });

        b.On("net.diag", _ =>
        {
            var gw = Sys.Gateway();
            var lanTask = gw is null ? Task.FromResult<Sys.PingStats?>(null) : Task.Run<Sys.PingStats?>(() => Sys.PingTest(gw, "lan"));
            var wan = Sys.PingTest(IPAddress.Parse("1.1.1.1"), "wan");
            var lan = lanTask.Result;
            // a bad first hop means Wi-Fi or the cable; a clean first hop with trouble past it points at the ISP or the route
            var lanBad = lan is { } l && (l.Lost > 0 || l.JitterMs > 5 || l.AvgMs > 10);
            var wanBad = wan.Lost * 100 > wan.Sent || wan.JitterMs > 10;
            return new
            {
                lan = lan is null ? null : Ping(lan),
                lanMissing = lan is null ? L.T("No gateway found", "Gateway não encontrado") : null,
                wan = Ping(wan),
                bad = lanBad || wanBad,
                verdict = lanBad
                    ? L.T("The problem starts inside your home: loss or jitter already on the way to the router. Use a cable, or try the Wi-Fi tweak in System.",
                          "O problema começa dentro de casa: perda ou variação já no caminho até o roteador. Use cabo, ou teste o ajuste de Wi-Fi em Sistema.")
                    : wanBad
                        ? L.T("Your home network is clean; loss or jitter starts past the router (ISP or route). Check whether another device is uploading.",
                              "Sua rede de casa está limpa; a perda ou variação começa depois do roteador (provedor ou rota). Veja se outro aparelho está enviando arquivos.")
                        : L.T("No loss and steady latency. For the game server itself, use Game server ping above.",
                              "Sem perda e latência estável. Para o servidor do jogo, use Ping dos servidores do jogo acima."),
            };
        });
    }

    // ---- memory

    // ISLC's defaults: act only when both the cache is big and free memory is short, the case where loading stutters
    const long AutoStandbyMb = 1024, AutoFreeMb = 1024;
    static System.Threading.Timer? auto;
    static int autoRuns;
    static DateTime autoLast;

    static string Mb(long mb) => mb < 0 ? "—" : mb >= 1024 ? $"{mb / 1024.0:0.0} GB" : $"{mb} MB";

    static object AutoState() => new
    {
        on = auto is not null,
        text = autoRuns == 0
            ? L.T("On. Nothing cleared yet in this session.", "Ligado. Nada limpo ainda nesta sessão.")
            : L.F("On. Cleared {0}× in this session, last at {1:t}.", "Ligado. Limpou {0}× nesta sessão, a última às {1:t}.", autoRuns, autoLast),
    };

    static void SetAuto(Bridge b, bool on)
    {
        auto?.Dispose();
        auto = !on ? null : new System.Threading.Timer(_ =>
        {
            var c = Mem.Read();
            if (c.StandbyMb < AutoStandbyMb || c.FreeMb >= AutoFreeMb) return;
            try { Mem.ClearStandby(); autoRuns++; autoLast = DateTime.Now; b.Emit("mem.auto", AutoState()); }
            catch (Exception) { } // the next tick tries again; a failure here has nobody to show it to
        }, null, 5000, 5000);
    }

    static void RegisterMemory(Bridge b)
    {
        if (Sys.RegGet(Prefs, "memAuto") is "1") SetAuto(b, true);

        b.On("mem.read", _ => Mem.Read());
        b.On("mem.auto", _ => AutoState());
        b.On("mem.autoSet", p =>
        {
            var on = p.GetProperty("on").GetBoolean();
            SetAuto(b, on);
            SavePref("memAuto", on ? "1" : "0");
            return AutoState();
        });
        // RAMMap views; the page scan takes under a second per 16 GB and reports progress
        b.On("mem.map", _ =>
        {
            var ranges = MemMap.Ranges();
            var last = 0.0;
            var counts = MemMap.UseCounts(ranges, p => { if (p - last >= 0.05) { last = p; b.Emit("mem.map.progress", p); } });
            return new
            {
                pageKb = Environment.SystemPageSize / 1024,
                ranges = ranges.Select(r => new { start = r.StartPfn, pages = r.Pages }),
                counts = Enumerable.Range(0, MemMap.Uses).Select(u => Enumerable.Range(0, MemMap.Lists).Select(l => counts[u, l])),
            };
        });
        b.On("mem.priorities", _ => { var (s, r) = MemMap.Priorities(); return new { standby = s, repurposed = r, pageKb = Environment.SystemPageSize / 1024 }; });
        b.On("mem.processes", _ => MemMap.Processes());
        b.On("mem.empty", p =>
        {
            var before = Mem.Read();
            long combined = -1;
            switch (p.Str("what"))
            {
                case "ws": MemMap.EmptyWorkingSets(); break;
                case "system": MemMap.EmptySystemWorkingSet(); break;
                case "modified": MemMap.FlushModified(); break;
                case "standby": MemMap.PurgeStandby(); break;
                case "standby0": MemMap.PurgeLowPriorityStandby(); break;
                case "combine": combined = MemMap.CombinePages(); break;
                default: throw new ArgumentException("unknown command");
            }
            var after = Mem.Read();
            if (combined >= 0) return L.F("Done: {0} identical pages combined.", "Pronto: {0} páginas idênticas combinadas.", combined);
            // report the list the command empties, so the number that moved is the one the user sees change
            return p.Str("what") switch
            {
                "modified" => L.F("Done. Modified went from {0} to {1}.", "Pronto. A modificada foi de {0} para {1}.", Mb(before.ModifiedMb), Mb(after.ModifiedMb)),
                "standby" or "standby0" => L.F("Done. Standby went from {0} to {1}.", "Pronto. O standby foi de {0} para {1}.", Mb(before.StandbyMb), Mb(after.StandbyMb)),
                _ => L.F("Done. Memory in use went from {0} to {1}.", "Pronto. A memória em uso foi de {0} para {1}.", Mb(before.InUseMb), Mb(after.InUseMb)),
            };
        });

        b.On("mem.clear", _ =>
        {
            var before = Mem.Read().StandbyMb;
            Mem.ClearStandby();
            return L.F("Standby list cleared: {0} returned to free memory.", "Lista standby limpa: {0} voltaram à memória livre.",
                Mb(Math.Max(0, before - Mem.Read().StandbyMb)));
        });
        b.On("mem.trim", _ =>
        {
            var before = Mem.Read().InUseMb;
            Mem.TrimBackground();
            return L.F("Background apps trimmed: in-use memory down by {0}.", "Apps em segundo plano reduzidos: memória em uso caiu {0}.",
                Mb(Math.Max(0, before - Mem.Read().InUseMb)));
        });
    }

    // ---- timer

    // Windows 11 keeps a process's request to itself unless the global flag (System tab) is on
    static bool GlobalOk() => Environment.OSVersion.Version.Build < 22000 || Sys.RegGet(Catalog.KernelKey, "GlobalTimerResolutionRequests") is 1;

    static void RegisterTimer(Bridge b)
    {
        b.On("timer.state", _ =>
        {
            var (coarsest, finest, now) = TimerRes.Query();
            var held = Sys.TaskExists(TimerRes.Task);
            var ours = Backup.Has(TimerId);
            var global = GlobalOk();
            return new
            {
                now, finest, coarsest, // 100 ns units
                held = held ? HeldUnits() ?? finest : (uint?)null,
                canChange = held ? ours : global,
                exe = Environment.ProcessPath,
                warn = !global || held && !ours,
                note = !global
                    ? L.T("Turn on Global timer resolution in the System tab first. Without it, Windows 11 gives the fine timer only to msp-tweaker itself.",
                          "Ligue antes a Resolução de timer global na aba Sistema. Sem ela, o Windows 11 dá o timer fino só ao próprio msp-tweaker.")
                    : held && !ours ? L.T("Held by a task msp-tweaker did not create, so it cannot revert it.", "Mantido por uma tarefa que o msp-tweaker não criou, então ele não pode reverter.")
                    : held ? null
                    : L.T("Takes effect now and at every logon. msp-tweaker does not need to stay open.",
                          "Vale na hora e em todo logon. O msp-tweaker não precisa ficar aberto."),
            };
        });

        // units = keep that value (replaces a running task); null = revert
        b.OnAsync("timer.hold", async p =>
        {
            if (p.GetProperty("units").ValueKind == JsonValueKind.Null) Backup.Restore(TimerId);
            else
            {
                var (coarsest, finest, _) = TimerRes.Query();
                Sys.TimerInstall(TimerId, Math.Clamp(p.GetProperty("units").GetUInt32(), finest, coarsest));
            }
            await Task.Delay(600); // the task needs a moment to start before the resolution shows
            return null;
        });

        b.On("timer.measure", _ =>
        {
            var (avg, max, samples) = TimerRes.Measure();
            return new
            {
                avg, max, samples,
                text = L.F("Sleep(1) takes {0:0.00} ms on average, {1:0.00} ms at worst (100 calls)",
                           "Sleep(1) leva {0:0.00} ms em média, {1:0.00} ms no pior caso (100 chamadas)", avg, max),
            };
        });
    }

    // the value is the task's argument: "--timer 5070"; tasks from older versions have none
    static uint? HeldUnits()
    {
        try
        {
            var xml = Sys.Run(Sys.Schtasks, $"/query /tn \"{TimerRes.Task}\" /xml");
            var m = System.Text.RegularExpressions.Regex.Match(xml, @"--timer\s+(\d+)");
            return m.Success ? uint.Parse(m.Groups[1].Value) : null;
        }
        catch (InvalidOperationException) { return null; }
    }

    // ---- debloat

    static void RegisterDebloat(Bridge b)
    {
        b.On("debloat.list", _ =>
        {
            var installed = Debloat.Installed();
            var startup = Debloat.StartupItems();
            // removed by msp-tweaker stays listed so it can be reinstalled
            var removed = Debloat.Apps.Where(a => Backup.Has(Debloat.Id(a)) && installed.All(i => i.App != a))
                .Select(a => (App: a, FullName: (string?)null, Family: (string?)null));
            return new
            {
                apps = installed.Select(i => (i.App, FullName: (string?)i.FullName, Family: (string?)i.Family)).Concat(removed)
                    .OrderBy(r => !r.App.Background).ThenBy(r => r.App.Title.ToString())
                    .Select(r => new { id = Debloat.Id(r.App), title = r.App.Title.ToString(), why = Debloat.Why(r.App), background = r.App.Background, fullName = r.FullName, family = r.Family }),
                startup = startup.OrderBy(s => !s.Enabled).ThenBy(s => s.Name)
                    .Select(s => new { id = s.Id, name = s.Name, command = s.Command, enabled = s.Enabled }),
            };
        });

        b.On("debloat.app", p =>
        {
            var id = p.Str("id");
            if (p.TryGetProperty("fullName", out var f) && f.ValueKind == JsonValueKind.String)
                Debloat.Remove(id, f.GetString()!, p.Str("family"));
            else Backup.Restore(id);
            return null;
        });

        b.On("debloat.startup", p =>
        {
            var s = Debloat.StartupItems().First(x => x.Id == p.Str("id"));
            if (s.Enabled) Debloat.StartupDisable(s); else Debloat.StartupEnable(s);
            return null;
        });
    }
}
