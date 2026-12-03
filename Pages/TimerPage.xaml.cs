using System.Windows;
using System.Windows.Controls;

namespace MspTweaker;

public partial class TimerPage : UserControl
{
    const string Id = "timer-hold";

    public TimerPage()
    {
        InitializeComponent();
        IsVisibleChanged += (_, _) => { if (IsVisible) Refresh(); };
    }

    static string Ms(uint units) => $"{units / 10000.0:0.###} ms";

    // Windows 11 keeps a process's request to itself unless the global flag (System tab) is on
    static bool GlobalOk() => Environment.OSVersion.Version.Build < 22000 || Sys.RegGet(Catalog.KernelKey, "GlobalTimerResolutionRequests") is 1;

    public async void Refresh()
    {
        try
        {
            var (coarsest, finest, now) = TimerRes.Query();
            Now.Text = Ms(now);
            Finest.Text = Ms(finest);
            Coarsest.Text = Ms(coarsest);
            HoldDosage.Text = L.T("Logon task ", "Tarefa de logon ") + $"\"{TimerRes.Task}\": {Environment.ProcessPath} --timer\nNtSetTimerResolution({finest})";

            var held = await Task.Run(() => Sys.TaskExists(TimerRes.Task));
            var global = GlobalOk();
            HoldButton.Content = held ? L.T("Revert", "Reverter") : L.T("Apply", "Aplicar");
            HoldButton.SetResourceReference(StyleProperty, held ? "Secondary" : "Primary");
            HoldButton.IsEnabled = held ? Backup.Has(Id) : global;
            HoldNote.Visibility = held && global ? Visibility.Collapsed : Visibility.Visible;
            HoldNote.SetResourceReference(TextBlock.ForegroundProperty, global ? "Muted" : "Warn");
            HoldNote.Text = !global
                ? L.T("Turn on Global timer resolution in the System tab first. Without it, Windows 11 gives the fine timer only to msp-tweaker itself.",
                      "Ligue antes a Resolução de timer global na aba Sistema. Sem ela, o Windows 11 dá o timer fino só ao próprio msp-tweaker.")
                : held ? L.T("Held by a task msp-tweaker did not create, so it cannot revert it.", "Mantido por uma tarefa que o msp-tweaker não criou, então ele não pode reverter.")
                : L.T("Takes effect now and at every logon. msp-tweaker does not need to stay open.",
                      "Vale na hora e em todo logon. O msp-tweaker não precisa ficar aberto.");
        }
        catch (Exception ex) { HoldNote.Text = MainWindow.Msg(ex); HoldNote.Visibility = Visibility.Visible; }
    }

    async void Hold_Click(object sender, RoutedEventArgs e)
    {
        HoldButton.IsEnabled = false;
        try
        {
            var held = Sys.TaskExists(TimerRes.Task);
            await Task.Run(() => { if (held) Backup.Restore(Id); else Sys.TimerInstall(Id); });
            await Task.Delay(500); // the task needs a moment to start before the resolution shows
        }
        catch (Exception ex) { HoldNote.Text = MainWindow.Msg(ex); HoldNote.Visibility = Visibility.Visible; return; }
        Refresh();
    }

    async void Measure_Click(object sender, RoutedEventArgs e)
    {
        MeasureButton.IsEnabled = false;
        Measured.Visibility = Visibility.Visible;
        Measured.Text = L.T("Measuring…", "Medindo…");
        var (avg, max) = await Task.Run(() => TimerRes.Measure());
        Measured.Text = L.T($"Sleep(1) takes {avg:0.00} ms on average, {max:0.00} ms at worst (100 calls)",
                            $"Sleep(1) leva {avg:0.00} ms em média, {max:0.00} ms no pior caso (100 chamadas)");
        MeasureButton.IsEnabled = true;
        Refresh();
    }
}
