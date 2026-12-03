using System.Text.RegularExpressions;
using System.Windows;
using Microsoft.Win32;

namespace MspTweaker;

/// Bridge methods the page can call, grouped by area.
static class Api
{
    const string Prefs = @"HKCU\Software\msp-tweaker";

    public static void Register(Bridge b, Shell w)
    {
        b.On("app.init", _ => new
        {
            version = typeof(Api).Assembly.GetName().Version?.ToString(3),
            theme = Sys.RegGet(Prefs, "theme") as string
                    ?? (Sys.RegGet(@"HKCU\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme") is 0 ? "dark" : "light"),
            languages = L.Languages.Select(l => new { code = l.Code, name = l.Name }),
            i18n = I18n(),
        });

        b.On("app.lang", p =>
        {
            L.Set(p.Str("code"));
            SavePref("lang", L.Code);
            return I18n();
        });

        b.On("app.theme", p => { SavePref("theme", p.Str("theme") == "light" ? "light" : "dark"); return null; });

        b.On("win.min", _ => { b.Ui(() => w.WindowState = WindowState.Minimized); return null; });
        b.On("win.max", _ => b.Ui(() => (w.WindowState = w.WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized) == WindowState.Maximized));
        b.On("win.close", _ => { b.Ui(w.Close); return null; });
        w.StateChanged += (_, _) => b.Emit("win.state", w.WindowState == WindowState.Maximized);

        b.On("sys.spec", _ =>
        {
            const string nt = @"HKLM\SOFTWARE\Microsoft\Windows NT\CurrentVersion";
            string? gpu;
            try { gpu = Sys.GpuNames(); } catch (Exception) { gpu = null; } // WMI can be broken; the spec panel just shows unknown
            return new
            {
                cpu = Regex.Replace(Sys.CpuName(), @"\((R|TM)\)|\s*CPU\s*@.*$", "").Trim() is { Length: > 0 } c ? c : null,
                gpu,
                windows = $"{Sys.RegGet(nt, "DisplayVersion")}, build {Sys.RegGet(nt, "CurrentBuild")}",
            };
        });
    }

    static object I18n() => new { code = L.Code, rtl = L.Code == "ar", labels = L.AllLabels() };

    static void SavePref(string name, string value)
    {
        using var k = Registry.CurrentUser.CreateSubKey(@"Software\msp-tweaker", true);
        k.SetValue(name, value);
    }
}
