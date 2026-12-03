using System.Windows;
using System.Windows.Controls;

namespace MspTweaker;

public partial class NetworkPage : UserControl
{
    const string DnsId = "dns";

    public sealed record DnsServer(string Name, string[] Ips, string Url, bool Filter = false, string[]? Countries = null);

    public sealed record DnsRow(DnsServer S, string Result, bool Current)
    {
        public string Name => S.Filter ? S.Name + L.T(" (blocks malware domains)", " (bloqueia domínios de malware)") : S.Name;
        public string IpText => string.Join("  ", S.Ips);
        public string UseText => Current ? L.T("In use", "Em uso") : L.T("Use", "Usar");
        public bool CanUse => !Current;
    }

    static readonly DnsServer[] Servers = LoadServers();
    readonly Dictionary<string, Dns.Result> measured = [];
    string country;

    static DnsServer[] LoadServers()
    {
        using var s = typeof(NetworkPage).Assembly.GetManifestResourceStream("MspTweaker.Data.dns.json")!;
        using var doc = System.Text.Json.JsonDocument.Parse(s);
        return System.Text.Json.JsonSerializer.Deserialize<DnsServer[]>(doc.RootElement.GetProperty("servers"), new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web))!;
    }

    public NetworkPage()
    {
        InitializeComponent();
        country = Sys.RegGet(MainWindow.Prefs, "country") as string ?? System.Globalization.RegionInfo.CurrentRegion.TwoLetterISORegionName;
        IsVisibleChanged += (_, _) => { if (IsVisible) Refresh(); };
    }

    // every country .NET knows, named in the Windows display language
    static IEnumerable<(string Code, string Name)> Countries() =>
        System.Globalization.CultureInfo.GetCultures(System.Globalization.CultureTypes.SpecificCultures)
            .Select(c => { try { return new System.Globalization.RegionInfo(c.Name); } catch (ArgumentException) { return null; } })
            .OfType<System.Globalization.RegionInfo>().Where(r => r.TwoLetterISORegionName.Length == 2)
            .DistinctBy(r => r.TwoLetterISORegionName).Select(r => (r.TwoLetterISORegionName, r.DisplayName)).OrderBy(r => r.DisplayName);

    public sealed record PingRow(string Name, string Result, bool Best)
    {
        public FontWeight Weight => Best ? FontWeights.SemiBold : FontWeights.Normal;
    }

    const int NearestRegions = 8;
    GamePing.Game game = GamePing.Games[0];

    string ProviderNote() => game.Provider switch
    {
        "aws" => L.T("Hosted on Amazon GameLift: pings the GameLift beacon of each AWS region (UDP 7770).",
                     "Hospedado no Amazon GameLift: pinga o beacon do GameLift de cada região AWS (UDP 7770)."),
        "valve" => L.T("Valve's relay network: pings one relay of each point of presence Steam lists for this game (ICMP).",
                       "Rede de relays da Valve: pinga um relay de cada ponto de presença que a Steam lista para o jogo (ICMP)."),
        _ => L.T("Epic's own ping host for each Fortnite region (ICMP).", "Host de ping da própria Epic para cada região do Fortnite (ICMP)."),
    } + " " + L.T($"Shows the {NearestRegions} regions nearest to the chosen country; 10 samples each.",
                  $"Mostra as {NearestRegions} regiões mais próximas do país escolhido; 10 amostras cada.");

    void Game_Click(object sender, RoutedEventArgs e)
    {
        GameList.ItemsSource ??= GamePing.Games;
        GamePopup.IsOpen = true;
    }

    void GamePick_Click(object sender, RoutedEventArgs e)
    {
        GamePopup.IsOpen = false;
        game = (GamePing.Game)((Button)sender).Tag;
        PingList.ItemsSource = null;
        Refresh();
    }

    async void PingRun_Click(object sender, RoutedEventArgs e)
    {
        PingRun.IsEnabled = false;
        PingError.Visibility = Visibility.Collapsed;
        try
        {
            var regions = GamePing.Nearest(await GamePing.Regions(game), country, NearestRegions);
            PingList.ItemsSource = regions.Select(r => new PingRow(r.Name, L.T("Measuring…", "Medindo…"), false)).ToList();
            var stats = await Task.WhenAll(regions.Select(r => GamePing.Measure(r)));
            var best = stats.Where(x => x.Lost < x.Sent).OrderBy(x => x.AvgMs).FirstOrDefault();
            PingList.ItemsSource = stats.OrderBy(x => x.Lost == x.Sent ? double.MaxValue : x.AvgMs)
                .Select(x => new PingRow(x.Target, Describe(x), x == best)).ToList();
        }
        catch (Exception ex) { PingError.Text = MainWindow.Msg(ex); PingError.Visibility = Visibility.Visible; }
        finally { PingRun.IsEnabled = true; }
    }

    public void Refresh()
    {
        CountryButton.Content = Countries().FirstOrDefault(c => c.Code == country).Name ?? country;
        GameButton.Content = game.Name;
        PingBody.Text = ProviderNote();
        var current = Sys.CurrentDns();
        DnsCurrent.Text = L.T("In use now: ", "Em uso agora: ") + (current.Length == 0 ? "—" : string.Join(", ", current));
        DnsRevert.Visibility = Backup.Has(DnsId) ? Visibility.Visible : Visibility.Collapsed;
        DnsList.ItemsSource = Servers.Where(x => x.Countries is null || x.Countries.Contains(country))
            .Select(x => new DnsRow(x, measured.TryGetValue(x.Ips[0], out var r) ? Describe(r) : "", current.Length > 0 && current[0] == x.Ips[0]))
            .OrderBy(r => measured.TryGetValue(r.S.Ips[0], out var m) && m.Lost < m.Sent ? m.MedianMs + 10000.0 * m.Lost / m.Sent : double.MaxValue)
            .ToList();
    }

    static string Describe(Dns.Result r) =>
        r.Lost == r.Sent ? L.T("No reply", "Sem resposta")
        : r.Lost == 0 ? $"{r.MedianMs:0} ms"
        : L.T($"{r.MedianMs:0} ms, {100.0 * r.Lost / r.Sent:0}% lost", $"{r.MedianMs:0} ms, {100.0 * r.Lost / r.Sent:0}% perdidas");

    void Country_Click(object sender, RoutedEventArgs e)
    {
        CountryList.ItemsSource ??= Countries().Select(c => new { c.Code, c.Name }).ToList();
        CountryPopup.IsOpen = true;
    }

    void CountryPick_Click(object sender, RoutedEventArgs e)
    {
        CountryPopup.IsOpen = false;
        country = (string)((Button)sender).Tag;
        MainWindow.SavePref("country", country);
        PingList.ItemsSource = null; // other country, other nearest regions
        Refresh();
    }

    async void DnsRun_Click(object sender, RoutedEventArgs e)
    {
        DnsRun.IsEnabled = false;
        DnsError.Visibility = Visibility.Collapsed;
        var shown = ((IEnumerable<DnsRow>)DnsList.ItemsSource).Select(r => r.S.Ips[0]).ToList();
        DnsList.ItemsSource = ((IEnumerable<DnsRow>)DnsList.ItemsSource).Select(r => r with { Result = L.T("Measuring…", "Medindo…") }).ToList();
        foreach (var r in await Task.WhenAll(shown.Select(ip => Dns.Bench(ip)))) measured[r.Server] = r;
        DnsRun.IsEnabled = true;
        Refresh();
    }

    async void DnsUse_Click(object sender, RoutedEventArgs e) =>
        await DnsChange(() => Sys.DnsSet(DnsId, ((DnsRow)((Button)sender).Tag).S.Ips));

    async void DnsRevert_Click(object sender, RoutedEventArgs e) => await DnsChange(() => Backup.Restore(DnsId));

    async Task DnsChange(Action change)
    {
        DnsError.Visibility = Visibility.Collapsed;
        try { await Task.Run(change); }
        catch (Exception ex) { DnsError.Text = MainWindow.Msg(ex); DnsError.Visibility = Visibility.Visible; }
        Refresh();
    }

    async void Diag_Click(object sender, RoutedEventArgs e)
    {
        DiagRun.IsEnabled = false;
        DiagResults.Visibility = Visibility.Visible;
        DiagLan.Text = DiagWan.Text = L.T("Measuring…", "Medindo…");
        DiagVerdict.Visibility = Visibility.Collapsed;
        try
        {
            var gw = await Task.Run(Sys.Gateway);
            var lanTask = gw is null ? Task.FromResult<Sys.PingStats?>(null) : Task.Run<Sys.PingStats?>(() => Sys.PingTest(gw, "lan"));
            var wanTask = Task.Run(() => Sys.PingTest(System.Net.IPAddress.Parse("1.1.1.1"), "wan"));
            var lan = await lanTask;
            var wan = await wanTask;
            DiagLan.Text = lan is null ? L.T("No gateway found", "Gateway não encontrado") : Describe(lan);
            DiagWan.Text = Describe(wan);

            // a bad first hop means Wi-Fi or the cable; a clean first hop with trouble past it points at the ISP or the route
            var lanBad = lan is { } l && (l.Lost > 0 || l.JitterMs > 5 || l.AvgMs > 10);
            var wanBad = wan.Lost * 100 > wan.Sent || wan.JitterMs > 10;
            DiagVerdict.Text = lanBad
                ? L.T("The problem starts inside your home: loss or jitter already on the way to the router. Use a cable, or try the Wi-Fi tweak in System.",
                      "O problema começa dentro de casa: perda ou variação já no caminho até o roteador. Use cabo, ou teste o ajuste de Wi-Fi em Sistema.")
                : wanBad
                    ? L.T("Your home network is clean; loss or jitter starts past the router (ISP or route). Check whether another device is uploading.",
                          "Sua rede de casa está limpa; a perda ou variação começa depois do roteador (provedor ou rota). Veja se outro aparelho está enviando arquivos.")
                    : L.T("No loss and steady latency. For the game server itself, use Game server ping above.",
                          "Sem perda e latência estável. Para o servidor do jogo, use Ping dos servidores do jogo acima.");
            DiagVerdict.SetResourceReference(TextBlock.ForegroundProperty, lanBad || wanBad ? "Warn" : "Muted");
            DiagVerdict.Visibility = Visibility.Visible;
        }
        catch (Exception ex) { DiagLan.Text = DiagWan.Text = MainWindow.Msg(ex); }
        finally { DiagRun.IsEnabled = true; }
    }

    static string Describe(Sys.PingStats s) =>
        s.Lost == s.Sent ? L.T("No reply", "Sem resposta")
        : L.T($"{s.AvgMs:0} ms, jitter {s.JitterMs:0.0} ms, {100.0 * s.Lost / s.Sent:0}% loss",
              $"{s.AvgMs:0} ms, variação {s.JitterMs:0.0} ms, {100.0 * s.Lost / s.Sent:0}% de perda");

}
