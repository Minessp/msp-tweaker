using System.Diagnostics;
using System.Runtime.InteropServices;

namespace MspTweaker;

/// Bridge methods for the tweak catalog, the apply/revert step timeline and the live home counters.
static class TweakApi
{
    static bool restorePointDone; // created, or knowingly skipped, in this session

    [DllImport("kernel32.dll")] static extern bool GetSystemTimes(out long idle, out long kernel, out long user);

    public static void Register(Bridge b)
    {
        b.On("tweaks.list", _ => Catalog.All.Select(t => new
        {
            id = t.Id,
            game = Catalog.IsGame(t),
            group = t.Group.ToString(),
            stripe = t.Stripe.ToString().ToLowerInvariant(),
            title = t.Title.ToString(),
            when = t.Indication.ToString(),
            what = t.Effect.ToString(),
            tradeoffs = t.Contraindication.ToString(),
            change = t.Dosage.ToString(),
            reboot = t.Reboot,
            impact = t.Impact.ToString().ToLowerInvariant(),
        }));

        b.On("tweak.state", p => Read(Find(p.Str("id"))));

        // Steps are pushed as "tweak.step" events so the page can show each one as it runs.
        b.On("tweak.run", p =>
        {
            var t = Find(p.Str("id"));
            var revert = p.GetProperty("revert").GetBoolean();
            var sw = new Stopwatch();
            void Step(string step, string status, string? msg = null) =>
                b.Emit("tweak.step", new { id = t.Id, step, status, ms = sw.ElapsedMilliseconds, msg });
            string Msg(Exception ex) => ex.GetBaseException().Message.Trim();

            if (!revert && t.Stripe != Stripe.None && !restorePointDone)
            {
                if (p.TryGetProperty("skipRestorePoint", out var skip) && skip.GetBoolean())
                {
                    restorePointDone = true;
                    Step("restore", "skip");
                }
                else
                {
                    sw.Restart();
                    Step("restore", "run");
                    try
                    {
                        Sys.CreateRestorePoint();
                        restorePointDone = true;
                        Step("restore", "ok");
                    }
                    catch (Exception ex)
                    {
                        Step("restore", "fail", Msg(ex));
                        return new { restoreFailed = Msg(ex) }; // the page asks whether to go on without it
                    }
                }
            }

            sw.Restart();
            Step(revert ? "undo" : "write", "run");
            try
            {
                if (revert) t.Revert(); else t.Apply();
                Step(revert ? "undo" : "write", "ok");
            }
            catch (Exception ex)
            {
                Step(revert ? "undo" : "write", "fail", Msg(ex));
                return (object)new { error = Msg(ex), state = Read(t) };
            }

            sw.Restart();
            Step("verify", "run");
            var r = Read(t);
            // a reboot-only change keeps reading the old value until Windows restarts
            Step("verify", r.state == !revert ? "ok" : t.Reboot ? "reboot" : "fail",
                r.state == !revert || t.Reboot ? null : L.T("Windows still reports the old value.", "O Windows ainda mostra o valor antigo."));
            return new { state = r };
        });

        b.On("sys.reboot", _ => { Sys.Run(Sys.Shutdown, "/r /t 5"); return null; });

        // one sample per second for the home gauges; CPU load is the busy share of time since the last sample
        long lastIdle = 0, lastTotal = 0;
        var timer = new System.Threading.Timer(_ =>
        {
            if (!GetSystemTimes(out var idle, out var kernel, out var user)) return;
            var total = kernel + user; // kernel time includes idle time
            var cpu = lastTotal == 0 || total == lastTotal ? 0 : 100.0 * (1 - (double)(idle - lastIdle) / (total - lastTotal));
            (lastIdle, lastTotal) = (idle, total);
            var m = Mem.Read();
            b.Emit("sys.live", new { cpu = Math.Round(Math.Clamp(cpu, 0, 100), 1), ramUsed = m.InUseMb, ramTotal = m.TotalMb, standby = m.StandbyMb, modified = m.ModifiedMb, free = m.FreeMb });
        });
        timer.Change(0, 1000);
        live = timer;

        // the exe sits in <install>\FortniteGame\Binaries\Win64
        b.On("game.fortnite", _ =>
        {
            try { return Sys.FortniteExe() is { } exe ? System.IO.Path.GetFullPath(System.IO.Path.Combine(System.IO.Path.GetDirectoryName(exe)!, @"..\..\..")) : null; }
            catch (Exception) { return null; }
        });
    }

    static System.Threading.Timer? live; // held so the timer is not collected

    static Tweak Find(string id) => Catalog.All.FirstOrDefault(t => t.Id == id) ?? throw new ArgumentException("unknown tweak: " + id);

    record State(bool? state, bool backup, string? error);

    static State Read(Tweak t)
    {
        try { return new(t.State(), Backup.Has(t.Id), null); }
        catch (Exception ex) { return new(null, Backup.Has(t.Id), L.T("Could not read the state: ", "Não consegui ler o estado: ") + ex.GetBaseException().Message.Trim()); }
    }
}
