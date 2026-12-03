using System.Windows;
using System.Windows.Controls;

namespace MspTweaker;

public partial class DebloatPage : UserControl
{
    internal sealed record AppRow(Debloat.App App, string? FullName, string? Family)
    {
        public string Title => App.Title.ToString();
        public string Why => Debloat.Why(App);
        public string Action => FullName is null ? L.T("Reinstall", "Reinstalar") : L.T("Remove", "Remover");
    }

    internal sealed record StartupRow(Debloat.Startup S)
    {
        public string Title => S.Enabled ? S.Name : S.Name + L.T(" (off)", " (desligado)");
        public string Action => S.Enabled ? L.T("Turn off", "Desligar") : L.T("Turn on", "Ligar");
    }

    public DebloatPage()
    {
        InitializeComponent();
        IsVisibleChanged += (_, _) => { if (IsVisible) Refresh(); };
    }

    public async void Refresh()
    {
        try
        {
            var (installed, startup) = await Task.Run(() => (Debloat.Installed(), Debloat.StartupItems()));
            // removed by msp-tweaker stays listed so it can be reinstalled
            var removed = Debloat.Apps.Where(a => Backup.Has(Debloat.Id(a)) && installed.All(i => i.App != a)).Select(a => new AppRow(a, null, null));
            AppList.ItemsSource = installed.Select(i => new AppRow(i.App, i.FullName, i.Family)).Concat(removed)
                .OrderBy(r => !r.App.Background).ThenBy(r => r.Title).ToList();
            AppsEmpty.Text = L.T("None of the listed apps is installed for this user.", "Nenhum dos apps da lista está instalado para este usuário.");
            AppsEmpty.Visibility = AppList.Items.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            StartupList.ItemsSource = startup.Select(s => new StartupRow(s)).OrderBy(r => !r.S.Enabled).ThenBy(r => r.S.Name).ToList();
        }
        catch (Exception ex) { Show(ex); }
    }

    async void App_Click(object sender, RoutedEventArgs e)
    {
        var r = (AppRow)((Button)sender).Tag;
        await Change((Button)sender, () =>
        {
            if (r.FullName is null) Backup.Restore(Debloat.Id(r.App));
            else Debloat.Remove(Debloat.Id(r.App), r.FullName, r.Family!);
        });
    }

    async void Startup_Click(object sender, RoutedEventArgs e)
    {
        var s = ((StartupRow)((Button)sender).Tag).S;
        await Change((Button)sender, () => { if (s.Enabled) Debloat.StartupDisable(s); else Debloat.StartupEnable(s); });
    }

    async Task Change(Button b, Action change)
    {
        b.IsEnabled = false;
        Error.Visibility = Visibility.Collapsed;
        try { await Task.Run(change); }
        catch (Exception ex) { Show(ex); }
        Refresh();
    }

    void Show(Exception ex)
    {
        Error.Text = MainWindow.Msg(ex);
        Error.Visibility = Visibility.Visible;
    }
}
