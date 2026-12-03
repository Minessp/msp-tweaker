using System.IO;
using Microsoft.Win32;
using Windows.Management.Deployment;

namespace MspTweaker;

/// Preinstalled apps and startup entries. Apps go through the WinRT PackageManager, startup entries through
/// the StartupApproved flags Task Manager uses; both back up first so Revert restores them.
static class Debloat
{
    public sealed record App(string Name, Loc Title, bool Background);

    static readonly Loc DiskOnly = new("Only takes disk space; removing it does not make games faster.",
                                       "Só ocupa espaço em disco; remover não deixa os jogos mais rápidos.");

    // Background = keeps a process running; the rest are listed because people ask, with the honest note above
    public static readonly App[] Apps =
    [
        new("Microsoft.YourPhone", new("Phone Link", "Vincular ao Celular"), true),
        new("MicrosoftWindows.Client.WebExperience", new("Widgets", "Widgets"), true),
        new("MSTeams", new("Microsoft Teams (personal)", "Microsoft Teams (pessoal)"), true),
        new("MicrosoftTeams", new("Microsoft Teams (personal, old)", "Microsoft Teams (pessoal, antigo)"), true),
        new("Microsoft.Copilot", new("Copilot", "Copilot"), true),
        new("Microsoft.OutlookForWindows", new("Outlook (new)", "Outlook (novo)"), false),
        new("Microsoft.BingNews", new("News", "Notícias"), false),
        new("Microsoft.BingWeather", new("Weather", "Clima"), false),
        new("Microsoft.BingSearch", new("Bing Search", "Pesquisa Bing"), false),
        new("Microsoft.GetHelp", new("Get Help", "Obter Ajuda"), false),
        new("Microsoft.Getstarted", new("Tips", "Dicas"), false),
        new("Microsoft.MicrosoftSolitaireCollection", new("Solitaire Collection", "Solitaire Collection"), false),
        new("Microsoft.MicrosoftOfficeHub", new("Microsoft 365 (Office hub)", "Microsoft 365 (hub do Office)"), false),
        new("Microsoft.PowerAutomateDesktop", new("Power Automate", "Power Automate"), false),
        new("Microsoft.Todos", new("Microsoft To Do", "Microsoft To Do"), false),
        new("Microsoft.WindowsFeedbackHub", new("Feedback Hub", "Hub de Feedback"), false),
        new("Microsoft.ZuneVideo", new("Movies & TV", "Filmes e TV"), false),
        new("Clipchamp.Clipchamp", new("Clipchamp", "Clipchamp"), false),
        new("Microsoft.549981C3F5F10", new("Cortana", "Cortana"), false),
        new("Microsoft.WindowsMaps", new("Maps", "Mapas"), false),
        new("Microsoft.Windows.DevHome", new("Dev Home", "Dev Home"), false),
        new("Microsoft.People", new("People", "Pessoas"), false),
        new("Microsoft.MixedReality.Portal", new("Mixed Reality Portal", "Portal de Realidade Misturada"), false),
        new("king.com.CandyCrushSaga", new("Candy Crush Saga", "Candy Crush Saga"), false),
        new("king.com.CandyCrushSodaSaga", new("Candy Crush Soda Saga", "Candy Crush Soda Saga"), false),
    ];

    public static string Why(App a) => a.Background
        ? L.T("Keeps a process running in the background, using memory and some CPU while you play.",
              "Mantém um processo rodando em segundo plano, usando memória e um pouco de CPU enquanto você joga.")
        : DiskOnly.ToString();

    public static string Id(App a) => "appx-" + a.Name;

    /// Installed apps from the list for the current user: (app, full name, family name).
    public static List<(App App, string FullName, string Family)> Installed()
    {
        var byName = Apps.ToDictionary(a => a.Name, StringComparer.OrdinalIgnoreCase);
        return new PackageManager().FindPackagesForUser(string.Empty)
            .Where(p => byName.ContainsKey(p.Id.Name) && !p.IsFramework)
            .Select(p => (byName[p.Id.Name], p.Id.FullName, p.Id.FamilyName))
            .DistinctBy(x => x.Item1.Name).ToList();
    }

    // shortcut: current user only, provisioned copies stay, so a feature update or a new account can bring an app back.
    // Upgrade to RemovePackageAsync(..., RemovalOptions.RemoveForAllUsers) + DeprovisionPackageForAllUsersAsync if users ask.
    public static void Remove(string id, string fullName, string family)
    {
        Backup.Remember(id, "appx|" + family, fullName);
        var r = new PackageManager().RemovePackageAsync(fullName).AsTask().GetAwaiter().GetResult();
        if (r.ExtendedErrorCode is { } e) throw new InvalidOperationException(r.ErrorText is { Length: > 0 } t ? t : e.Message);
    }

    // Revert: re-register from the copy Windows keeps while the package is still staged or provisioned
    internal static void Register(string family)
    {
        var r = new PackageManager().RegisterPackageByFamilyNameAsync(family, null, DeploymentOptions.None, null, null).AsTask().GetAwaiter().GetResult();
        if (r.ExtendedErrorCode is not null)
            throw new InvalidOperationException(L.T("Windows no longer has a copy of this app; install it again from the Microsoft Store: ",
                "O Windows não tem mais uma cópia deste app; instale de novo pela Microsoft Store: ") + "ms-windows-store://pdp/?PFN=" + family);
    }

    // ---------- startup ----------

    public sealed record Startup(string Name, string Command, string Approved, bool Enabled)
    {
        public string Id => "startup|" + Approved + "|" + Name;
    }

    const string Cv = @"Software\Microsoft\Windows\CurrentVersion";

    // Run keys and Startup folders, each with the StartupApproved key Task Manager writes its on/off flag to
    public static List<Startup> StartupItems()
    {
        var list = new List<Startup>();
        void FromKey(string hive, RegistryKey root, string run, string approved)
        {
            using var k = root.OpenSubKey(run);
            foreach (var n in k?.GetValueNames() ?? [])
                if (n.Length > 0) list.Add(Make(n, k!.GetValue(n)?.ToString() ?? "", $@"{hive}\{Cv}\Explorer\StartupApproved\{approved}"));
        }
        void FromFolder(string hive, Environment.SpecialFolder folder)
        {
            var dir = Environment.GetFolderPath(folder);
            if (!Directory.Exists(dir)) return;
            foreach (var f in Directory.GetFiles(dir).Where(f => !f.EndsWith("desktop.ini", StringComparison.OrdinalIgnoreCase)))
                list.Add(Make(Path.GetFileName(f), f, $@"{hive}\{Cv}\Explorer\StartupApproved\StartupFolder"));
        }
        FromKey("HKCU", Registry.CurrentUser, Cv + @"\Run", "Run");
        FromKey("HKLM", Registry.LocalMachine, Cv + @"\Run", "Run");
        FromKey("HKLM", Registry.LocalMachine, @"Software\WOW6432Node\Microsoft\Windows\CurrentVersion\Run", "Run32");
        FromFolder("HKCU", Environment.SpecialFolder.Startup);
        FromFolder("HKLM", Environment.SpecialFolder.CommonStartup);
        return list;
    }

    // first byte even (02, 06) or no value = enabled; odd (03, 07) = disabled
    static Startup Make(string name, string command, string approved) =>
        new(name, command, approved, Sys.RegGet(approved, name) is not byte[] { Length: > 0 } b || (b[0] & 1) == 0);

    public static void StartupDisable(Startup s)
    {
        var flag = new byte[12];
        flag[0] = 3;
        BitConverter.GetBytes(DateTime.UtcNow.ToFileTimeUtc()).CopyTo(flag, 4); // when it was disabled, as Task Manager records it
        Sys.RegSet(s.Id, s.Approved, s.Name, flag);
    }

    public static void StartupEnable(Startup s)
    {
        if (Backup.Has(s.Id)) Backup.Restore(s.Id);
        else Sys.RegSet(s.Id, s.Approved, s.Name, new byte[12] { 2, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 });
    }
}
