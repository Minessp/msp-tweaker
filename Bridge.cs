using System.Text.Json;
using System.Text.Json.Serialization;
using System.Windows;
using Microsoft.Web.WebView2.Core;

namespace MspTweaker;

/// JSON-RPC between the page and C#. The page sends {id, m, p}; C# answers {id, r} or {id, e}
/// and pushes {ev, d} for live data. Handlers run off the UI thread; window calls hop back with Ui().
sealed class Bridge
{
    // nulls are kept: null is a real answer (a tweak that does not apply to this PC)
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals,
    };

    readonly CoreWebView2 web;
    readonly Window window;
    readonly Dictionary<string, Func<JsonElement, Task<object?>>> methods = [];

    public Bridge(CoreWebView2 web, Window window)
    {
        this.web = web;
        this.window = window;
        web.WebMessageReceived += (_, e) => _ = Handle(e.TryGetWebMessageAsString());
    }

    public void On(string name, Func<JsonElement, object?> f) => methods[name] = p => Task.FromResult(f(p));
    public void OnAsync(string name, Func<JsonElement, Task<object?>> f) => methods[name] = f;

    public T Ui<T>(Func<T> f) => window.Dispatcher.Invoke(f);
    public void Ui(Action f) => window.Dispatcher.Invoke(f);
    public IntPtr Hwnd() => Ui(() => new System.Windows.Interop.WindowInteropHelper(window).Handle);

    /// Push live data to the page; safe from any thread.
    public void Emit(string ev, object? data)
    {
        var json = JsonSerializer.Serialize(new { ev, d = data }, Json);
        window.Dispatcher.InvokeAsync(() => web.PostWebMessageAsString(json));
    }

    async Task Handle(string message)
    {
        long id = 0;
        string json;
        try
        {
            using var doc = JsonDocument.Parse(message);
            var root = doc.RootElement;
            id = root.GetProperty("id").GetInt64();
            var name = root.GetProperty("m").GetString() ?? "";
            if (!methods.TryGetValue(name, out var f)) throw new InvalidOperationException("unknown method: " + name);
            var p = root.TryGetProperty("p", out var pe) ? pe.Clone() : default;
            var result = await Task.Run(() => f(p));
            json = JsonSerializer.Serialize(new { id, r = result }, Json);
        }
        catch (Exception ex)
        {
            json = JsonSerializer.Serialize(new { id, e = ex.GetBaseException().Message.Trim() }, Json);
        }
        await window.Dispatcher.InvokeAsync(() => web.PostWebMessageAsString(json));
    }
}

static class JsonArgs
{
    public static string Str(this JsonElement p, string name) => p.GetProperty(name).GetString() ?? "";
}
