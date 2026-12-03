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

    // for text with values: the lookup key is the English format string, so translations keep the {0} holes
    public static string F(string en, string pt, params object[] args) => string.Format(T(en, pt), args);

    static string Pick(string code) => Languages.Any(l => l.Code == code) ? code : "en";

    public static void Set(string code)
    {
        Code = Pick(code);
        table = Load(Code);
        I.PropertyChanged?.Invoke(I, new PropertyChangedEventArgs("Item[]"));
        I.PropertyChanged?.Invoke(I, new PropertyChangedEventArgs(nameof(Flow)));
    }

    internal static Dictionary<string, string> Load(string code)
    {
        using var s = typeof(L).Assembly.GetManifestResourceStream($"MspTweaker.Lang.{code}.json");
        return s is null ? [] : JsonSerializer.Deserialize<Dictionary<string, string>>(s) ?? [];
    }

    internal static IEnumerable<(string En, string Pt)> LabelTexts => Labels.Values;

    /// Every static label in the current language, for the web UI.
    public static Dictionary<string, string> AllLabels() => Labels.ToDictionary(kv => kv.Key, kv => T(kv.Value.En, kv.Value.Pt));

    public string this[string key] => Labels.TryGetValue(key, out var t) ? T(t.En, t.Pt) : key;

    static readonly Dictionary<string, (string En, string Pt)> Labels = new()
    {
        ["system"] = ("System", "Sistema"),
        ["games"] = ("Games", "Jogos"),
        ["network"] = ("Network", "Rede"),
        ["country"] = ("Country", "País"),
        ["gamePing"] = ("Game server ping", "Ping dos servidores do jogo"),
        ["dnsBody"] = ("Times each public resolver from this PC: 4 rounds of 5 popular names, median in ms. A faster resolver speeds up name lookups (launchers, logins, matchmaking calls); it does not change your in-game ping.",
                       "Mede cada resolvedor público a partir deste PC: 4 rodadas de 5 nomes populares, mediana em ms. Um resolvedor mais rápido acelera a resolução de nomes (launchers, login, chamadas de matchmaking); não muda o ping dentro do jogo."),
        ["dnsRevert"] = ("Back to original", "Voltar ao original"),
        ["memory"] = ("Memory", "Memória"),
        ["memInUse"] = ("In use", "Em uso"),
        ["memStandby"] = ("Standby (file cache)", "Standby (cache de arquivos)"),
        ["memModified"] = ("Modified", "Modificada"),
        ["memFree"] = ("Free", "Livre"),
        ["memClean"] = ("Clean now", "Limpar agora"),
        ["memClear"] = ("Clean", "Limpar"),
        ["memStandbyTitle"] = ("Clear the standby list", "Limpar a lista standby"),
        ["memStandbyBody"] = ("Drops cached file pages so free memory goes up. Only helps when free memory is near zero and a game stutters while loading; otherwise Windows hands cache to games on its own and clearing just means reading those files from disk again.",
                              "Descarta páginas de arquivos em cache para a memória livre subir. Só ajuda quando a memória livre está perto de zero e o jogo trava ao carregar; fora disso o Windows já entrega o cache aos jogos sozinho, e limpar só faz ler esses arquivos do disco de novo."),
        ["memTrimTitle"] = ("Trim background apps", "Reduzir apps em segundo plano"),
        ["memTrimBody"] = ("Asks every process except the one in the foreground to give back the memory it is not using right now. Frees RAM before launching a heavy game; apps you switch back to page their memory in again, with a short hitch.",
                           "Pede a todo processo, menos o que está em primeiro plano, que devolva a memória que não está usando agora. Libera RAM antes de abrir um jogo pesado; apps que você reabrir carregam a memória de volta, com uma pausa curta."),
        ["memAuto"] = ("Clear standby automatically", "Limpar standby automaticamente"),
        ["memAutoBody"] = ("Every 5 seconds, clears the standby list when it holds more than 1 GB and free memory is under 1 GB. Runs only while msp-tweaker is open.",
                           "A cada 5 segundos, limpa a lista standby quando ela passa de 1 GB e a memória livre está abaixo de 1 GB. Só roda com o msp-tweaker aberto."),
        ["timer"] = ("Timer", "Timer"),
        ["debloat"] = ("Debloat", "Debloat"),
        ["home"] = ("Home", "Início"),
        ["disk"] = ("Disk", "Disco"),
        ["maximize"] = ("Maximize", "Maximizar"),
        ["unknown"] = ("Unknown", "Desconhecido"),
        ["when"] = ("When it helps", "Quando ajuda"),
        ["stRead"] = ("Reading…", "Lendo…"),
        ["stFailed"] = ("Failed", "Falhou"),
        ["stApplying"] = ("Applying…", "Aplicando…"),
        ["stReverting"] = ("Reverting…", "Revertendo…"),
        ["stReboot"] = ("Reboot pending", "Reinício pendente"),
        ["stNa"] = ("Does not apply", "Não se aplica"),
        ["stApplied"] = ("Applied", "Aplicado"),
        ["stOptimal"] = ("Already optimal", "Já no ideal"),
        ["stTodo"] = ("Can improve", "Pode melhorar"),
        ["riskRed"] = ("Changes a driver setting. Read the trade-offs first.", "Mexe em configuração de driver. Leia os contras antes."),
        ["riskBlack"] = ("Changes the kernel or security. Apply at your own risk.", "Mexe no kernel ou na segurança. Aplique por sua conta e risco."),
        ["apply"] = ("Apply", "Aplicar"),
        ["revert"] = ("Revert", "Reverter"),
        ["applyRisk"] = ("I understand the risk, apply", "Entendo o risco, aplicar"),
        ["noRestore"] = ("No restore point", "Sem ponto de restauração"),
        ["noRestoreBody"] = ("Windows did not create the restore point: ", "O Windows não criou o ponto de restauração: "),
        ["noRestoreNote"] = ("Msp Tweaker's Revert still works, but without the system's safety net.", "O Reverter do Msp Tweaker continua funcionando, mas fica sem a rede de segurança do sistema."),
        ["noRestoreGo"] = ("Continue without it", "Seguir sem ponto"),
        ["rebootAsk"] = ("Reboot now?", "Reiniciar agora?"),
        ["rebootBody"] = ("Save your open work. Windows restarts in 5 seconds.", "Salve o que estiver aberto. O Windows reinicia em 5 segundos."),
        ["stepRestore"] = ("Create a restore point", "Criar ponto de restauração"),
        ["stepWrite"] = ("Back up the original and apply", "Guardar o original e aplicar"),
        ["stepUndo"] = ("Put the original back", "Devolver o original"),
        ["stepVerify"] = ("Read the live state back", "Conferir o estado real"),
        ["stepReboot"] = ("Takes effect after a reboot", "Vale depois de reiniciar"),
        ["pick"] = ("Pick a tweak to see what it does and exactly what it changes.", "Escolha um ajuste para ver o que ele faz e exatamente o que muda."),
        ["canImprove1"] = ("1 tweak can improve this PC", "1 ajuste pode melhorar este PC"),
        ["canImprove"] = ("{0} tweaks can improve this PC", "{0} ajustes podem melhorar este PC"),
        ["nothingLeft"] = ("Nothing left to improve here", "Nada a melhorar aqui"),
        ["applySafe"] = ("Apply {0} safe tweaks", "Aplicar {0} ajustes seguros"),
        ["riskyLeft"] = ("{0} more only help in some cases, are debated, or touch drivers and security. Open them one by one and read the trade-offs.", "Mais {0} só ajudam em alguns casos, são controversos ou mexem em drivers e segurança. Abra um por um e leia os contras."),
        ["cpuLoad"] = ("Processor load", "Uso do processador"),
        ["ramUse"] = ("Memory in use", "Memória em uso"),
        ["gameLooking"] = ("Looking for the game…", "Procurando o jogo…"),
        ["gameMissing"] = ("Not installed on this PC.", "Não instalado neste PC."),
        ["gameAt"] = ("Installed in ", "Instalado em "),
        ["done"] = ("Done", "Pronto"),
        ["impMeasured"] = ("Measured gain", "Ganho medido"),
        ["impMeasuredBody"] = ("The effect was measured; the source is in What it does.", "O efeito foi medido; a fonte está em O que faz."),
        ["impSituational"] = ("Depends on your setup", "Depende do seu PC"),
        ["impSituationalBody"] = ("Helps only in the case under When it helps; otherwise it changes nothing.", "Só ajuda no caso descrito em Quando ajuda; fora dele não muda nada."),
        ["impSmall"] = ("Small gain", "Ganho pequeno"),
        ["impSmallBody"] = ("Real but small; you may not feel it in game.", "Real, mas pequeno; talvez você não sinta no jogo."),
        ["impDebated"] = ("Debated", "Controverso"),
        ["impDebatedBody"] = ("Tests disagree, and some measured it worse. Measure in your own game and revert if it gets worse.", "Os testes divergem, e alguns mediram piora. Meça no seu jogo e reverta se piorar."),
        ["measuring"] = ("Measuring…", "Medindo…"),
        ["use"] = ("Use", "Usar"),
        ["inUse"] = ("In use", "Em uso"),
        ["inUseNow"] = ("In use now: ", "Em uso agora: "),
        ["remove"] = ("Remove", "Remover"),
        ["reinstall"] = ("Reinstall", "Reinstalar"),
        ["turnOn"] = ("Turn on", "Ligar"),
        ["turnOff"] = ("Turn off", "Desligar"),
        ["appsEmpty"] = ("None of the listed apps is installed for this user.", "Nenhum dos apps da lista está instalado para este usuário."),
        ["dns"] = ("DNS", "DNS"),
        ["bgApp"] = ("Runs in the background", "Roda em segundo plano"),
        ["debloatApps"] = ("Preinstalled apps", "Apps pré-instalados"),
        ["debloatAppsBody"] = ("Removes the app for your user. Reinstall puts it back while Windows still keeps a copy; otherwise get it from the Microsoft Store. Apps marked as running in the background are the ones that cost memory and CPU while you play.",
                               "Remove o app para o seu usuário. Reinstalar devolve enquanto o Windows ainda guarda uma cópia; senão, baixe pela Microsoft Store. Os marcados como rodando em segundo plano são os que custam memória e CPU enquanto você joga."),
        ["debloatStartup"] = ("Apps that start with Windows", "Apps que iniciam com o Windows"),
        ["debloatStartupBody"] = ("Turning one off keeps it from starting at logon, the same switch as Task Manager's Startup tab. Nothing is deleted. Each one left on adds to boot time and to the memory in use before you open a game.",
                                  "Desligar impede que ele abra no logon, a mesma chave da aba Inicializar do Gerenciador de Tarefas. Nada é apagado. Cada um ligado aumenta o tempo de boot e a memória em uso antes de abrir um jogo."),
        ["timerNow"] = ("Current resolution", "Resolução atual"),
        ["timerFinest"] = ("Finest available", "Mais fina disponível"),
        ["timerDefault"] = ("Windows default", "Padrão do Windows"),
        ["timerHold"] = ("Keep the finest timer", "Manter o timer mais fino"),
        ["timerHoldBody"] = ("A small resident process requests the finest timer resolution at every logon, so games and frame limiters that sleep wake up on time instead of in 1 to 15.6 ms steps. Costs a little idle power and more timer interrupts; does nothing for games that already request it.",
                             "Um processo residente pequeno pede a resolução de timer mais fina em todo logon, então jogos e limitadores de quadro que dormem acordam na hora certa em vez de em degraus de 1 a 15,6 ms. Custa um pouco de energia em ociosidade e mais interrupções de timer; não muda nada em jogos que já pedem isso."),
        ["timerPick"] = ("Resolution to keep", "Resolução a manter"),
        ["timerPickBody"] = ("Lower is not always better. On some PCs 0.5 ms makes Sleep(1) overshoot, and a value just above it, around 0.502 to 0.507 ms, wakes closer to 1 ms. Pick a value, keep it, then run the Sleep precision test below.", "Menor nem sempre é melhor. Em alguns PCs 0,5 ms faz o Sleep(1) passar do ponto, e um valor logo acima, entre 0,502 e 0,507 ms, acorda mais perto de 1 ms. Escolha um valor, mantenha, e rode o teste de precisão do sleep abaixo."),
        ["timerKeep"] = ("Keep {0} ms", "Manter {0} ms"),
        ["timerHeldNow"] = ("msp-tweaker holds {0} ms", "O msp-tweaker mantém {0} ms"),
        ["timerOther"] = ("Another app asks for a finer timer, so Windows runs at {0} ms.", "Outro app pede um timer mais fino, então o Windows roda em {0} ms."),
        ["timerDashed"] = ("Dashed line: 1 ms target", "Linha tracejada: alvo de 1 ms"),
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
