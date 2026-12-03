using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace MspTweaker;

public partial class MemoryPage : UserControl
{
    // ISLC's defaults: act only when both the cache is big and free memory is short, the case where loading stutters
    const long AutoStandbyMb = 1024, AutoFreeMb = 1024;

    readonly DispatcherTimer view = new() { Interval = TimeSpan.FromSeconds(1) };
    readonly DispatcherTimer auto = new() { Interval = TimeSpan.FromSeconds(5) };
    int autoRuns;
    DateTime autoLast;

    public MemoryPage()
    {
        InitializeComponent();
        view.Tick += async (_, _) => Show(await Task.Run(Mem.Read));
        auto.Tick += async (_, _) =>
        {
            var c = await Task.Run(Mem.Read);
            if (c.StandbyMb < AutoStandbyMb || c.FreeMb >= AutoFreeMb) return;
            try { await Task.Run(Mem.ClearStandby); autoRuns++; autoLast = DateTime.Now; }
            catch (Exception ex) { AutoStatus.Text = MainWindow.Msg(ex); }
            UpdateAuto();
        };
        IsVisibleChanged += async (_, _) =>
        {
            view.IsEnabled = IsVisible;
            if (IsVisible) Show(await Task.Run(Mem.Read));
        };
        if (Sys.RegGet(MainWindow.Prefs, "memAuto") is "1") auto.Start();
        UpdateAuto();
    }

    static string Mb(long mb) => mb < 0 ? "—" : mb >= 1024 ? $"{mb / 1024.0:0.0} GB" : $"{mb} MB";

    void Show(Mem.Counters c)
    {
        InUse.Text = $"{Mb(c.InUseMb)} / {Mb(c.TotalMb)}";
        Standby.Text = Mb(c.StandbyMb);
        Modified.Text = Mb(c.ModifiedMb);
        Free.Text = Mb(c.FreeMb);
    }

    public void UpdateAuto()
    {
        AutoButton.Content = auto.IsEnabled ? L.T("Turn off", "Desligar") : L.T("Turn on", "Ligar");
        AutoButton.SetResourceReference(StyleProperty, auto.IsEnabled ? "Secondary" : "Primary");
        AutoStatus.Visibility = auto.IsEnabled ? Visibility.Visible : Visibility.Collapsed;
        AutoStatus.SetResourceReference(TextBlock.ForegroundProperty, "Muted");
        AutoStatus.Text = autoRuns == 0
            ? L.T("On. Nothing cleared yet in this session.", "Ligado. Nada limpo ainda nesta sessão.")
            : L.F("On. Cleared {0}× in this session, last at {1:t}.", "Ligado. Limpou {0}× nesta sessão, a última às {1:t}.", autoRuns, autoLast);
    }

    void Auto_Click(object sender, RoutedEventArgs e)
    {
        auto.IsEnabled = !auto.IsEnabled;
        MainWindow.SavePref("memAuto", auto.IsEnabled ? "1" : "0");
        UpdateAuto();
    }

    async void Standby_Click(object sender, RoutedEventArgs e) =>
        await Act(StandbyButton, () => { var before = Mem.Read().StandbyMb; Mem.ClearStandby(); return before - Mem.Read().StandbyMb; },
            mb => L.F("Standby list cleared: {0} returned to free memory.", "Lista standby limpa: {0} voltaram à memória livre.", Mb(mb)));

    async void Trim_Click(object sender, RoutedEventArgs e) =>
        await Act(TrimButton, () => { var before = Mem.Read().InUseMb; Mem.TrimBackground(); return before - Mem.Read().InUseMb; },
            mb => L.F("Background apps trimmed: in-use memory down by {0}.", "Apps em segundo plano reduzidos: memória em uso caiu {0}.", Mb(mb)));

    async Task Act(Button b, Func<long> work, Func<long, string> done)
    {
        b.IsEnabled = false;
        Result.Visibility = Visibility.Visible;
        Result.SetResourceReference(TextBlock.ForegroundProperty, "Muted");
        try { Result.Text = done(Math.Max(0, await Task.Run(work))); }
        catch (Exception ex) { Result.Text = MainWindow.Msg(ex); Result.SetResourceReference(TextBlock.ForegroundProperty, "Warn"); }
        finally { b.IsEnabled = true; }
        Show(await Task.Run(Mem.Read));
    }
}
