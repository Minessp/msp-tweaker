using System.ComponentModel;
using System.Globalization;
using System.Text.Json;
using System.Windows;

namespace MspTweaker;

/// UI language. XAML binds static labels as {Binding [key], Source={x:Static m:L.I}}.
/// Source strings are English + Portuguese in code; other languages map the English text in Lang/<code>.json.
public sealed class L : INotifyPropertyChanged
{
    public static readonly L I = new();

    public static readonly (string Code, string Name)[] Languages =
    [
        ("en", "English"), ("pt", "Português"), ("es", "Español"), ("fr", "Français"), ("de", "Deutsch"),
        ("nl", "Nederlands"), ("tr", "Türkçe"), ("ru", "Русский"), ("el", "Ελληνικά"), ("ar", "العربية"),
    ];

    public static string Code { get; private set; } = Pick(CultureInfo.CurrentUICulture.TwoLetterISOLanguageName);
    static Dictionary<string, string> table = Load(Code);

    public FlowDirection Flow => Code == "ar" ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;

    public static string T(string en, string pt) => Code switch
    {
        "en" => en,
        "pt" => pt,
        _ => table.TryGetValue(en, out var t) ? t : en, // untranslated text falls back to English
    };

    static string Pick(string code) => Languages.Any(l => l.Code == code) ? code : "en";

    public static void Set(string code)
    {
        Code = Pick(code);
        table = Load(Code);
        I.PropertyChanged?.Invoke(I, new PropertyChangedEventArgs("Item[]"));
        I.PropertyChanged?.Invoke(I, new PropertyChangedEventArgs(nameof(Flow)));
    }

    static Dictionary<string, string> Load(string code)
    {
        using var s = typeof(L).Assembly.GetManifestResourceStream($"MspTweaker.Lang.{code}.json");
        return s is null ? [] : JsonSerializer.Deserialize<Dictionary<string, string>>(s) ?? [];
    }

    public string this[string key] => Labels.TryGetValue(key, out var t) ? T(t.En, t.Pt) : key;

    static readonly Dictionary<string, (string En, string Pt)> Labels = new()
    {
        ["system"] = ("System", "Sistema"),
        ["games"] = ("Games", "Jogos"),
        ["network"] = ("Network", "Rede"),
        ["timer"] = ("Timer", "Timer"),
        ["timerNow"] = ("Current resolution", "Resolução atual"),
        ["timerFinest"] = ("Finest available", "Mais fina disponível"),
        ["timerDefault"] = ("Windows default", "Padrão do Windows"),
        ["timerHold"] = ("Keep the finest timer", "Manter o timer mais fino"),
        ["timerHoldBody"] = ("A small resident process requests the finest timer resolution at every logon, so games and frame limiters that sleep wake up on time instead of in 1 to 15.6 ms steps. Costs a little idle power and more timer interrupts; does nothing for games that already request it.",
                             "Um processo residente pequeno pede a resolução de timer mais fina em todo logon, então jogos e limitadores de quadro que dormem acordam na hora certa em vez de em degraus de 1 a 15,6 ms. Custa um pouco de energia em ociosidade e mais interrupções de timer; não muda nada em jogos que já pedem isso."),
        ["timerTest"] = ("Sleep precision test", "Teste de precisão do sleep"),
        ["timerTestBody"] = ("Times 100 calls of Sleep(1), what a sleep-based frame limiter does every frame. Close to 1 ms is precise; 2 ms or more means coarse wake-ups. Nothing is changed.",
                             "Mede 100 chamadas de Sleep(1), o que um limitador de quadro baseado em sleep faz a cada quadro. Perto de 1 ms é preciso; 2 ms ou mais indica despertares grosseiros. Nada é alterado."),
        ["tweaks"] = ("Tweaks", "Ajustes"),
        ["cpu"] = ("Processor", "Processador"),
        ["gpu"] = ("Graphics", "Vídeo"),
        ["effect"] = ("What it does", "O que faz"),
        ["contra"] = ("Trade-offs", "Contras"),
        ["dosage"] = ("What changes", "O que muda"),
        ["reboot"] = ("Needs reboot", "Exige reinício"),
        ["rebootNow"] = ("Reboot now", "Reiniciar agora"),
        ["backupNote"] = ("Originals backed up in", "Originais guardados em"),
        ["diag"] = ("Connection test", "Teste de conexão"),
        ["diagBody"] = ("40 pings to your router and 40 to the internet (1.1.1.1). Shows whether loss or jitter starts inside your home or past it. Nothing is changed.",
                        "40 pings até o roteador e 40 até a internet (1.1.1.1). Mostra se perda ou variação começa dentro de casa ou depois dela. Nada é alterado."),
        ["diagRun"] = ("Run test", "Testar"),
        ["diagLan"] = ("Router", "Roteador"),
        ["diagWan"] = ("Internet", "Internet"),
        ["cancel"] = ("Cancel", "Cancelar"),
        ["theme"] = ("Switch theme", "Trocar tema"),
        ["language"] = ("Language", "Idioma"),
        ["minimize"] = ("Minimize", "Minimizar"),
        ["close"] = ("Close", "Fechar"),
    };

    public event PropertyChangedEventHandler? PropertyChanged;
}

/// A string with its English and Portuguese source; other languages come from Lang/<code>.json.
public sealed record Loc(string En, string Pt)
{
    public override string ToString() => L.T(En, Pt);
}
