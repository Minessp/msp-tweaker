using System.Diagnostics;
using System.Runtime.InteropServices;

namespace MspTweaker;

/// Kernel timer resolution, in 100 ns units (5000 = 0.5 ms, 156250 = 15.625 ms).
static class TimerRes
{
    [DllImport("ntdll.dll")] static extern int NtQueryTimerResolution(out uint coarsest, out uint finest, out uint current);
    [DllImport("ntdll.dll")] static extern int NtSetTimerResolution(uint desired, bool set, out uint current);
    [DllImport("kernel32.dll")] static extern bool SetProcessInformation(IntPtr process, int infoClass, ref PowerThrottling info, int size);
    [DllImport("kernel32.dll")] static extern IntPtr GetCurrentProcess();
    [DllImport("psapi.dll")] static extern bool EmptyWorkingSet(IntPtr process);

    [StructLayout(LayoutKind.Sequential)]
    struct PowerThrottling { public uint Version, ControlMask, StateMask; }

    public const string Task = "msp-tweaker timer";

    public static (uint Coarsest, uint Finest, uint Current) Query()
    {
        Check(NtQueryTimerResolution(out var c, out var f, out var cur), "NtQueryTimerResolution");
        return (c, f, cur);
    }

    // resident mode started by the logon task: holds the finest resolution until the task ends
    public static void Hold()
    {
        HonorTimer();
        Check(NtSetTimerResolution(Query().Finest, true, out _), "NtSetTimerResolution");
        EmptyWorkingSet(GetCurrentProcess()); // from here on it only sleeps, so its ~45 MB of startup pages can go
        Thread.Sleep(Timeout.Infinite);
    }

    // Windows 11 ignores the timer for a process it considers not visible (background, minimized, windowless) unless it opts out
    static void HonorTimer()
    {
        var info = new PowerThrottling { Version = 1, ControlMask = 0x4, StateMask = 0 }; // PROCESS_POWER_THROTTLING_IGNORE_TIMER_RESOLUTION
        SetProcessInformation(GetCurrentProcess(), 4, ref info, Marshal.SizeOf<PowerThrottling>()); // ProcessPowerThrottling
    }

    /// How long Sleep(1) really takes: the number games with a sleep-based frame limiter live with.
    public static (double AvgMs, double MaxMs) Measure(int count = 100)
    {
        HonorTimer(); // measure what a foreground game gets, not what this window gets while covered
        var sw = new Stopwatch();
        double sum = 0, max = 0;
        for (var i = 0; i < count; i++)
        {
            sw.Restart();
            Thread.Sleep(1);
            var ms = sw.Elapsed.TotalMilliseconds;
            sum += ms;
            max = Math.Max(max, ms);
        }
        return (sum / count, max);
    }

    static void Check(int status, string what)
    {
        if (status < 0) throw new InvalidOperationException($"{what} failed: 0x{status:X8}");
    }
}
