using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text;

namespace MspTweaker;

/// DNS resolver benchmark with hand-built UDP queries: no PowerShell, every server measured at once.
static class Dns
{
    public sealed record Result(string Server, double MedianMs, int Lost, int Sent);

    // popular names any resolver has cached: this measures the resolver's own latency, which is what you feel
    static readonly string[] Names = ["google.com", "youtube.com", "microsoft.com", "cloudflare.com", "amazon.com"];

    public static async Task<Result> Bench(string server, int rounds = 4, int timeoutMs = 1000)
    {
        var ip = IPAddress.Parse(server);
        var times = new List<double>();
        var lost = 0;
        var sent = (rounds - 1) * Names.Length;
        for (var r = 0; r < rounds; r++)
        {
            // the names of one round go out together, as a browser or launcher would send them
            var round = await Task.WhenAll(Names.Select(n => Query(ip, n, timeoutMs)));
            if (r == 0)
            {
                if (round.All(t => t is null)) return new(server, 0, sent, sent); // dead or DoH-only: don't wait out every timeout
                continue; // the first round warms the resolver's cache for these names
            }
            foreach (var t in round)
                if (t is { } ms) times.Add(ms); else lost++;
        }
        times.Sort();
        var median = times.Count == 0 ? 0 : times.Count % 2 == 1 ? times[times.Count / 2] : (times[times.Count / 2 - 1] + times[times.Count / 2]) / 2;
        return new(server, median, lost, (rounds - 1) * Names.Length);
    }

    // round-trip time of one A query, or null on timeout or a malformed reply
    static async Task<double?> Query(IPAddress server, string name, int timeoutMs)
    {
        using var udp = new UdpClient(server.AddressFamily);
        var id = (ushort)Random.Shared.Next(ushort.MaxValue);
        var packet = Build(id, name);
        using var cts = new CancellationTokenSource(timeoutMs);
        var sw = Stopwatch.StartNew();
        try
        {
            await udp.SendAsync(packet, new IPEndPoint(server, 53), cts.Token);
            while (true)
            {
                var reply = await udp.ReceiveAsync(cts.Token);
                if (IsAnswer(reply.Buffer, id)) return sw.Elapsed.TotalMilliseconds;
            }
        }
        catch (OperationCanceledException) { return null; }
        catch (SocketException) { return null; } // ICMP port unreachable
    }

    internal static byte[] Build(ushort id, string name)
    {
        var b = new List<byte> { (byte)(id >> 8), (byte)id, 0x01, 0x00, 0, 1, 0, 0, 0, 0, 0, 0 }; // RD set, one question
        foreach (var label in name.Split('.'))
        {
            b.Add((byte)label.Length);
            b.AddRange(Encoding.ASCII.GetBytes(label));
        }
        b.AddRange([0, 0, 1, 0, 1]); // root, QTYPE A, QCLASS IN
        return [.. b];
    }

    // our id, QR set, RCODE no error or NXDOMAIN (both are real answers from the resolver)
    internal static bool IsAnswer(byte[] r, ushort id) =>
        r.Length >= 12 && r[0] == (byte)(id >> 8) && r[1] == (byte)id && (r[2] & 0x80) != 0 && (r[3] & 0x0F) is 0 or 3;
}
