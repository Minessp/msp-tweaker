using System.Windows;
using System.Windows.Controls;

namespace MspTweaker;

public partial class NetworkPage : UserControl
{
    public NetworkPage() => InitializeComponent();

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
                    : L.T("No loss and steady latency. For the server ping, turn on Net Debug Stats in Fortnite's game UI settings.",
                          "Sem perda e latência estável. Para o ping do servidor, ligue o Net Debug Stats nas configurações de interface do Fortnite.");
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
