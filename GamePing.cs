using System.Diagnostics;
using System.Net;
using System.Net.Http;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;

namespace MspTweaker;

/// Latency to the regions a game is hosted in. Only endpoints the provider publishes (Data/games.json).
static class GamePing
{
    public sealed record Game(string Name, string Provider, int Appid, string Source);
    public sealed record Region(string Name, double Lat, double Lon, string Host, bool Udp);

    sealed record Place(string Id, string Name, double Lat, double Lon, string? Host);

    static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);
    static readonly JsonElement Data = LoadData();
    public static readonly Game[] Games = Data.GetProperty("games").Deserialize<Game[]>(Web)!;
    static readonly Dictionary<int, Region[]> valveCache = [];

    static JsonElement LoadData()
    {
        using var s = typeof(GamePing).Assembly.GetManifestResourceStream("MspTweaker.Data.games.json")!;
        return JsonDocument.Parse(s).RootElement.Clone();
    }

    public static async Task<Region[]> Regions(Game g)
    {
        switch (g.Provider)
        {
            case "aws": // GameLift ping beacons echo UDP on 7770; the documented way to measure latency to a GameLift region
                return Data.GetProperty("aws").Deserialize<Place[]>(Web)!
                    .Select(p => new Region(p.Name, p.Lat, p.Lon, $"gamelift-ping.{p.Id}.api.aws", true)).ToArray();
            case "epic":
                return Data.GetProperty("epic").Deserialize<Place[]>(Web)!.Select(p => new Region(p.Name, p.Lat, p.Lon, p.Host!, false)).ToArray();
            case "valve":
                lock (valveCache) if (valveCache.TryGetValue(g.Appid, out var cached)) return cached;
                var r = await ValveRegions(g.Appid);
                lock (valveCache) valveCache[g.Appid] = r;
                return r;
            default: throw new InvalidOperationException("unknown provider " + g.Provider);
        }
    }

    // Valve publishes its relay points of presence per game, with coordinates; relays answer ICMP
    static async Task<Region[]> ValveRegions(int appid)
    {
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
        using var doc = JsonDocument.Parse(await http.GetStringAsync($"https://api.steampowered.com/ISteamApps/GetSDRConfig/v1/?appid={appid}"));
        var list = new List<Region>();
        foreach (var pop in doc.RootElement.GetProperty("pops").EnumerateObject())
        {
            if (!pop.Value.TryGetProperty("relays", out var relays) || relays.GetArrayLength() == 0) continue;
            var geo = pop.Value.TryGetProperty("geo", out var g) ? g : default;
            var (lon, lat) = geo.ValueKind == JsonValueKind.Array ? (geo[0].GetDouble(), geo[1].GetDouble()) : (0, 0); // geo is [lon, lat]
            var desc = pop.Value.TryGetProperty("desc", out var d) ? d.GetString() : pop.Name;
            list.Add(new(desc ?? pop.Name, lat, lon, relays[0].GetProperty("ipv4").GetString()!, false));
        }
        return [.. list];
    }

    // nearest regions to a country, by great-circle distance from the coordinates Windows keeps per country
    public static Region[] Nearest(Region[] regions, string country, int count)
    {
        if (CountryPoint(country) is not { } p) return regions;
        return regions.OrderBy(r => Km(p.Lat, p.Lon, r.Lat, r.Lon)).Take(count).ToArray();
    }

    internal static double Km(double lat1, double lon1, double lat2, double lon2)
    {
        double Rad(double d) => d * Math.PI / 180;
        var a = Math.Pow(Math.Sin(Rad(lat2 - lat1) / 2), 2) + Math.Cos(Rad(lat1)) * Math.Cos(Rad(lat2)) * Math.Pow(Math.Sin(Rad(lon2 - lon1) / 2), 2);
        return 6371 * 2 * Math.Asin(Math.Sqrt(a));
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern int GetGeoInfo(int geoId, int geoType, StringBuilder data, int size, ushort lang);

    static (double Lat, double Lon)? CountryPoint(string country)
    {
        try
        {
            var id = new System.Globalization.RegionInfo(country).GeoId;
            string Get(int type) { var b = new StringBuilder(32); return GetGeoInfo(id, type, b, b.Capacity, 0) > 0 ? b.ToString() : ""; }
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            return double.TryParse(Get(2), inv, out var lat) && double.TryParse(Get(3), inv, out var lon) ? (lat, lon) : null; // GEO_LATITUDE, GEO_LONGITUDE
        }
        catch (ArgumentException) { return null; }
    }

    /// 10 samples after one warm-up (the first reply is always slower); jitter as in Sys.PingTest.
    public static async Task<Sys.PingStats> Measure(Region r, int count = 10)
    {
        IPAddress ip;
        try { ip = IPAddress.TryParse(r.Host, out var a) ? a : (await System.Net.Dns.GetHostAddressesAsync(r.Host)).First(x => x.AddressFamily == AddressFamily.InterNetwork); }
        catch (Exception e) when (e is SocketException or InvalidOperationException) { return new(r.Name, count, count, 0, 0); }
        var times = new List<double>();
        using var ping = new Ping();
        using var udp = r.Udp ? new UdpClient() : null;
        var gap = r.Udp ? 500 : 100; // GameLift beacons drop replies when probed faster than about 2 per second
        var clock = Stopwatch.StartNew();
        for (var i = 0; i <= count; i++)
        {
            var ms = await Probe(ip, ping, udp, (byte)i);
            if (i > 0 && ms is { } t) times.Add(t);
            else if (i == 3 && times.Count == 0) return new(r.Name, count, count, 0, 0); // dead region: don't wait out every timeout
            var wait = (i + 1) * gap - (int)clock.ElapsedMilliseconds; // fixed send cadence: the round trip counts toward the gap
            if (wait > 0) await Task.Delay(wait);
        }
        var jitter = times.Count > 1 ? times.Zip(times.Skip(1), (a, b) => Math.Abs(a - b)).Average() : 0;
        return new(r.Name, count, count - times.Count, times.Count > 0 ? times.Average() : 0, jitter);
    }

    static async Task<double?> Probe(IPAddress ip, Ping ping, UdpClient? udp, byte seq)
    {
        if (udp is null)
        {
            var reply = await ping.SendPingAsync(ip, 1000);
            return reply.Status == IPStatus.Success ? reply.RoundtripTime : null;
        }
        using var cts = new CancellationTokenSource(1000);
        var sw = Stopwatch.StartNew();
        try
        {
            await udp.SendAsync(new byte[] { 0x6d, 0x73, 0x70, seq }, new IPEndPoint(ip, 7770), cts.Token);
            while (true) // a late echo of an earlier sample must not count for this one
                if ((await udp.ReceiveAsync(cts.Token)).Buffer is [0x6d, 0x73, 0x70, var s] && s == seq) return sw.Elapsed.TotalMilliseconds;
        }
        catch (OperationCanceledException) { return null; }
        catch (SocketException) { return null; }
    }
}
