using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Shell;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

namespace MspTweaker;

/// Borderless WPF window around WebView2. The page draws its own title bar; the window only keeps
/// resizing, snapping and the background color, so nothing flashes white before the page paints.
sealed class Shell : Window
{
    const string Origin = "https://app.local/";
    static readonly Color Back = Color.FromRgb(0x0C, 0x0E, 0x14); // same as --bg in ui/src/app.css

    readonly WebView2 view = new() { DefaultBackgroundColor = System.Drawing.Color.FromArgb(Back.R, Back.G, Back.B) };
    public Bridge Bridge { get; private set; } = null!;

    public Shell()
    {
        Title = "Msp Tweaker";
        Width = 1280; Height = 800; MinWidth = 960; MinHeight = 600;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Background = new SolidColorBrush(Back);
        WindowStyle = WindowStyle.None;
        WindowChrome.SetWindowChrome(this, new WindowChrome
        {
            CaptionHeight = 0,
            ResizeBorderThickness = new Thickness(6),
            GlassFrameThickness = new Thickness(1), // keeps the DWM shadow and rounded corners on Windows 11
            UseAeroCaptionButtons = false,
        });
        Content = view;
        // a maximized borderless window extends past the screen by the resize border
        StateChanged += (_, _) => BorderThickness = WindowState == WindowState.Maximized ? SystemParameters.WindowResizeBorderThickness : new Thickness(0);
        Loaded += async (_, _) => await Start();
    }

    async Task Start()
    {
        var data = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "msp-tweaker", "WebView2");
        var env = await CoreWebView2Environment.CreateAsync(null, data);
        await view.EnsureCoreWebView2Async(env);
        var web = view.CoreWebView2;
        var s = web.Settings;
        s.AreDefaultContextMenusEnabled = false;
        s.IsZoomControlEnabled = false;
        s.IsStatusBarEnabled = false;
        s.IsPinchZoomEnabled = false;
        s.IsSwipeNavigationEnabled = false;
        s.IsGeneralAutofillEnabled = false;
        s.IsPasswordAutosaveEnabled = false;
        s.IsNonClientRegionSupportEnabled = true; // CSS app-region: drag gives native drag, snap and double-click maximize
#if !DEBUG
        s.AreDevToolsEnabled = false;
        s.AreBrowserAcceleratorKeysEnabled = false;
#endif
        web.AddWebResourceRequestedFilter(Origin + "*", CoreWebView2WebResourceContext.All);
        web.WebResourceRequested += (_, e) => e.Response = Serve(env, e.Request.Uri);
        // links to the outside open in the default browser, never inside the app
        web.NewWindowRequested += (_, e) => { e.Handled = true; Open(e.Uri); };
        web.NavigationStarting += (_, e) => { if (!e.Uri.StartsWith(Origin)) { e.Cancel = true; Open(e.Uri); } };

        Bridge = new Bridge(web, this);
        Api.Register(Bridge, this);
        TweakApi.Register(Bridge);
        ToolApi.Register(Bridge); DiskApi.Register(Bridge);
        // --page=<section> opens on that page (screenshots and tests)
        var page = Environment.GetCommandLineArgs().FirstOrDefault(a => a.StartsWith("--page="))?[7..];
        web.Navigate(Origin + "index.html" + (page is null ? "" : "#" + Uri.EscapeDataString(page)));
    }

    static void Open(string uri)
    {
        if (uri.StartsWith("https://") || uri.StartsWith("ms-windows-store://")) Process.Start(new ProcessStartInfo(uri) { UseShellExecute = true });
    }

    static readonly Dictionary<string, string> Files = typeof(Shell).Assembly.GetManifestResourceNames()
        .Where(n => n.StartsWith("ui/")).ToDictionary(n => n[3..].Replace('\\', '/'), n => n, StringComparer.OrdinalIgnoreCase);

    static CoreWebView2WebResourceResponse Serve(CoreWebView2Environment env, string uri)
    {
        var path = Uri.UnescapeDataString(new Uri(uri).AbsolutePath.TrimStart('/'));
        if (path.Length == 0) path = "index.html";
        if (!Files.TryGetValue(path, out var name)) return env.CreateWebResourceResponse(null, 404, "Not Found", "");
        var stream = typeof(Shell).Assembly.GetManifestResourceStream(name)!;
        var type = Path.GetExtension(path).ToLowerInvariant() switch
        {
            ".html" => "text/html; charset=utf-8",
            ".js" => "text/javascript",
            ".css" => "text/css",
            ".svg" => "image/svg+xml",
            ".woff2" => "font/woff2",
            ".ttf" => "font/ttf",
            ".png" => "image/png",
            ".json" => "application/json",
            _ => "application/octet-stream",
        };
        const string csp = "default-src 'self'; style-src 'self' 'unsafe-inline'; img-src 'self' data:; font-src 'self'";
        return env.CreateWebResourceResponse(stream, 200, "OK", $"Content-Type: {type}\r\nContent-Security-Policy: {csp}\r\nCache-Control: no-store");
    }

    /// Missing WebView2 runtime: say so and offer Microsoft's installer instead of crashing.
    public static bool RuntimeReady()
    {
        try { return CoreWebView2Environment.GetAvailableBrowserVersionString() is { Length: > 0 }; }
        catch (WebView2RuntimeNotFoundException) { }
        if (MessageBox.Show(L.T("Msp Tweaker needs the Microsoft Edge WebView2 Runtime, which is not installed. Open the download page?",
                "O Msp Tweaker precisa do Microsoft Edge WebView2 Runtime, que não está instalado. Abrir a página de download?"),
                "Msp Tweaker", MessageBoxButton.YesNo, MessageBoxImage.Warning) == MessageBoxResult.Yes)
            Open("https://developer.microsoft.com/microsoft-edge/webview2/");
        return false;
    }

}
