using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Core.Config;
using Core.Controls;
using Core.Processes;
using Core.Services;
using Core.SimRacing;
using Core.SimRacing.IracingFiles;
using Core.SimRacing.Setups;
using Core.Theme;
using Core.Views;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

namespace Core.LiveryShop;
internal sealed class LiveryShopPage : UserControl, IPage, ITitleTools, IFullWidthPage, IFlushOnQuit, IConfirmQuit
{
    private const string Host = "liveryshop.velocita";
    private const string ModelHost = "models.graphica";
    private const string PaintHost = "paints.graphica";

    private readonly Grid _root = new();
    private readonly Grid _editor = new();
    private readonly Border _host = new();
    private readonly TextBlock _status;
    private readonly Button _undo, _redo;
    private WebView2CompositionControl? _web;
    private bool _started;
    private DispatcherTimer? _reload;

    private readonly bool _demo;
    private WrittenPaints? _written;
    private readonly AppServices _app;
    private PaintGuard? _guard;
    private string? _tradingPaints;
    private const string Consumer = "Livery Shop";

    public LiveryShopPage(AppServices app, MainWindow window)
    {
        _demo = app.Demo;
        _app = app;
        _status = new TextBlock
        {
            Text = "Opening Graphica…",
            FontSize = 15,
            TextWrapping = TextWrapping.Wrap,
            TextAlignment = TextAlignment.Center,
            MaxWidth = 480,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        };
        _status.SetResourceReference(TextBlock.ForegroundProperty, "TextMuted");
        _editor.Children.Add(_host);
        _editor.Children.Add(_status);

        var tools = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        Button Add(Button button, string id)
        {
            button.Margin = new Thickness(tools.Children.Count == 0 ? 0 : 8, 0, 0, 0);
            System.Windows.Shell.WindowChrome.SetIsHitTestVisibleInChrome(button, true);
            button.Click += (_, _) => Press(id);
            tools.Children.Add(button);
            return button;
        }
        Button Tool(string text, string id, string? style = null)
        {
            var button = new Button { Content = text };
            if (style is not null) button.Style = Ui.Res<Style>(style);
            return Add(button, id);
        }
        Button IconTool(string icon, string tip, string id)
        {
            var button = new Button
            {
                Style = Ui.Res<Style>("IconButton"), ToolTip = tip,
                Content = new Icon { Data = Ui.Res<Geometry>(icon), Width = TitleIconSize, Height = TitleIconSize },
            };
            System.Windows.Automation.AutomationProperties.SetName(button, tip);
            return Add(button, id);
        }
        Tool("New design", "newB");
        Tool("My designs", "verB");
        _undo = IconTool("I.Undo", "Undo (Ctrl+Z)", "undo");
        _redo = IconTool("I.Redo", "Redo (Ctrl+Y)", "redo");
        _undo.IsEnabled = _redo.IsEnabled = false;
        IconTool("I.Help", "Help", "helpB");
        Tool("Save to iRacing", "exportB", "PrimaryButton");
        TitleTools = tools;

        _editor.Margin = new Thickness(Ui.PageSide, EditorTop, Ui.PageSide, Ui.PageSide);
        _root.Children.Add(_editor);
        Ui.Anchor(_root, LiveryShopPlugin.Anchor);
        Content = _root;
        IsVisibleChanged += (_, _) => { if (IsVisible) Wake(); else Park(); };
        Unloaded += async (_, _) =>
        {
            await Task.Delay(SuspendAfter);
            if (IsLoaded) return;
            await FlushAsync();
            if (!IsLoaded) Close();
        };
    }

    private const double EditorTop = 12, TitleIconSize = 15;

    public FrameworkElement TitleTools { get; }

    public void OnShown()
    {
        Wake();
        if (_started) return;
        _started = true;
        _ = StartAsync();
    }

    public void OnHidden() => Park();

    private static readonly TimeSpan SuspendAfter = TimeSpan.FromSeconds(2), CloseAfter = TimeSpan.FromMinutes(3), FlushLimit = TimeSpan.FromSeconds(3);

    private bool _changedAtFlush;

    public async Task FlushAsync()
    {
        if (_web?.CoreWebView2 is not { } core) return;
        try
        {
            if (_suspended) { _suspended = false; core.Resume(); }
            var call = core.CallDevToolsProtocolMethodAsync("Runtime.evaluate", "{\"expression\":\"window.graphicaFlush ? window.graphicaFlush() : false\",\"awaitPromise\":true,\"returnByValue\":true}");
            _ = call.ContinueWith(t => _ = t.Exception, TaskContinuationOptions.OnlyOnFaulted);
            if (await Task.WhenAny(call, Task.Delay(FlushLimit)) == call && call.IsCompletedSuccessfully) _changedAtFlush = FlushSaysChanged(call.Result);
        }
        catch (Exception ex) when (ex is InvalidOperationException or COMException or ObjectDisposedException) { }
    }

    internal static bool FlushSaysChanged(string reply)
    {
        try
        {
            using var parsed = JsonDocument.Parse(reply);
            return parsed.RootElement.TryGetProperty("result", out var result) && result.TryGetProperty("value", out var value) && value.ValueKind == JsonValueKind.True;
        }
        catch (JsonException) { return false; }
    }

    public async Task<bool> ConfirmQuitAsync()
    {
        if (_app.Config.Ui.DesignQuitAskOff || Application.Current.MainWindow is not MainWindow window) return true;
        bool open = _web?.CoreWebView2 is not null;
        if (open ? !await PageSaysChangedAsync() : !_changedAtFlush) return true;
        if (!window.IsVisible || window.WindowState == WindowState.Minimized) window.ShowFromTray(null);
        int choice = await AskKeepAsync(window);
        if (choice == 2)
        {
            if (_web?.CoreWebView2 is null)
            {
                window.Navigate(LiveryShopPlugin.PageKey);
                if (!await EditorReadyAsync()) return true;
            }
            await RunAsync("window.graphicaRevert && window.graphicaRevert()");
        }
        return choice != 0;
    }

    private async Task<bool> PageSaysChangedAsync()
    {
        if (_web?.CoreWebView2 is { } core && _suspended) { _suspended = false; core.Resume(); }
        return await RunAsync("window.graphicaChanged ? window.graphicaChanged() : false") == "true";
    }

    private static readonly TimeSpan ReadyLimit = TimeSpan.FromSeconds(30), ReadyPoll = TimeSpan.FromMilliseconds(200);

    private async Task<bool> EditorReadyAsync()
    {
        var until = DateTime.UtcNow + ReadyLimit;
        while (DateTime.UtcNow < until)
        {
            if (await RunAsync("window.graphicaReady === true") == "true") return true;
            await Task.Delay(ReadyPoll);
        }
        return false;
    }

    private async Task<string?> RunAsync(string script)
    {
        if (_web?.CoreWebView2 is not { } core) return null;
        try { return await core.ExecuteScriptAsync(script); }
        catch (Exception ex) when (ex is InvalidOperationException or COMException or ObjectDisposedException) { return null; }
    }

    private async Task<int> AskKeepAsync(MainWindow window)
    {
        int choice = 0;
        var card = window.DialogCard("Keep this session's changes?",
            $"{AppIdentity.Name} saves your design as you work, so it opens exactly like this next time, and Undo still works after reopening. Nothing is sent to iRacing until you save there.", out var buttons, width: 480);
        var never = new Button { Content = "Don't ask again", Margin = Ui.AfterButton, ToolTip = "Always keep the design when quitting" };
        var cancel = new Button { Content = "Cancel", Margin = Ui.AfterButton, IsCancel = true };
        var revert = new Button { Content = "Undo this session's changes", Style = (Style)window.FindResource("GhostButton"), Margin = Ui.AfterButton, ToolTip = "Goes back to the design as it was when you opened " + AppIdentity.Name };
        var keep = new Button { Content = "Keep and quit", Style = (Style)window.FindResource("PrimaryButton"), IsDefault = true };
        never.Click += (_, _) => { _app.Config.Ui.DesignQuitAskOff = true; _app.Save(); choice = 1; window.CloseModal(true); };
        cancel.Click += (_, _) => window.CloseModal(false);
        revert.Click += (_, _) => { choice = 2; window.CloseModal(true); };
        keep.Click += (_, _) => { choice = 1; window.CloseModal(true); };
        buttons.Children.Add(never);
        buttons.Children.Add(cancel);
        buttons.Children.Add(revert);
        buttons.Children.Add(keep);
        var shown = window.ShowModal(card);
        keep.Focus();
        await shown;
        return choice;
    }

    private DispatcherTimer? _park;
    private DateTime _hiddenSince;
    private bool _suspended;

    private void Park()
    {
        if (_web is null || IsVisible) return;
        _hiddenSince = DateTime.UtcNow;
        if (_park is null)
        {
            _park = new DispatcherTimer(DispatcherPriority.Background);
            _park.Tick += async (_, _) => await ParkStepAsync();
        }
        _park.Interval = SuspendAfter;
        _park.Start();
    }

    private async Task ParkStepAsync()
    {
        _park!.Stop();
        if (IsVisible || _web?.CoreWebView2 is not { } core) return;
        var hidden = DateTime.UtcNow - _hiddenSince;
        if (hidden >= CloseAfter)
        {
            await FlushAsync();
            if (!IsVisible) Close();
            return;
        }
        if (!_suspended)
        {
            await FlushAsync();
            if (IsVisible || _web?.CoreWebView2 is null) return;
            try { _suspended = await core.TrySuspendAsync(); }
            catch (Exception ex) when (ex is InvalidOperationException or COMException) { }
        }
        if (IsVisible) return;
        _park.Interval = CloseAfter - hidden;
        _park.Start();
    }

    private void Wake()
    {
        _park?.Stop();
        if (!_suspended) return;
        _suspended = false;
        try { _web?.CoreWebView2?.Resume(); }
        catch (Exception ex) when (ex is InvalidOperationException or COMException) { }
    }

    private void Close()
    {
        StopGuards();
        CarModels.Progress -= OnModelProgress;
        CarModels.ReleaseRoom();
        ReleaseModelBuffer();
        _renderStop.Cancel();
        _renderStop.Dispose();
        _renderStop = new CancellationTokenSource();
        _park?.Stop();
        ThemeManager.Changed -= OnThemeChanged;
        _host.Child = null;
        _web?.Dispose();
        _web = null;
        _suspended = false;
        _started = false;
        _undo.IsEnabled = _redo.IsEnabled = false;
        _status.Text = "Opening Graphica…";
        _status.Visibility = Visibility.Visible;
    }

    private static string Folder => Path.Combine(ConfigStore.Folder, "livery-shop");

    private static string DemoFolder => Path.Combine(Path.GetTempPath(), AppIdentity.DataName + " demo", "livery-shop");

    private string Root => _demo ? DemoFolder : Folder;

    private static bool _demoStorageCleared;

    private async Task StartAsync()
    {
        try
        {
            string root = Root;
            var (site, stamp) = await Task.Run(() => WriteSite(root));
            var environment = await CoreWebView2Environment.CreateAsync(null, Path.Combine(root, "webview"));
            _environment = environment;
            var web = new WebView2CompositionControl { Visibility = Visibility.Hidden, DefaultBackgroundColor = System.Drawing.Color.Transparent };
            _host.Child = web;
            _web = web;
            await web.EnsureCoreWebView2Async(environment);
            if (!ReferenceEquals(_host.Child, web)) return;
            var core = web.CoreWebView2;
            if (_demo && !_demoStorageCleared)
            {
                _demoStorageCleared = true;
                await core.Profile.ClearBrowsingDataAsync(CoreWebView2BrowsingDataKinds.AllDomStorage);
                if (!ReferenceEquals(_web, web)) return;
            }
            string stampPath = Path.Combine(root, "site.stamp");
            if (!File.Exists(stampPath) || File.ReadAllText(stampPath) != stamp)
            {
                await core.Profile.ClearBrowsingDataAsync(CoreWebView2BrowsingDataKinds.DiskCache);
                if (!ReferenceEquals(_web, web)) return;
                File.WriteAllText(stampPath, stamp);
            }
            core.Settings.IsStatusBarEnabled = false;
            core.Settings.IsZoomControlEnabled = false;
            core.Settings.AreDefaultContextMenusEnabled = false;
            core.Settings.AreBrowserAcceleratorKeysEnabled = false;
            core.Settings.IsSwipeNavigationEnabled = false;
            core.Settings.AreDevToolsEnabled = Debugger.IsAttached;
            core.SetVirtualHostNameToFolderMapping(Host, site, CoreWebView2HostResourceAccessKind.Deny);
            core.AddWebResourceRequestedFilter($"https://{ModelHost}/*", CoreWebView2WebResourceContext.All);
            core.WebResourceRequested += (_, e) => ServeModel(environment, e);
            core.AddWebResourceRequestedFilter($"https://{PaintHost}/*", CoreWebView2WebResourceContext.All);
            core.WebResourceRequested += (_, e) => ServePaint(environment, e);
            await core.AddScriptToExecuteOnDocumentCreatedAsync(ThemeScript());
            if (!ReferenceEquals(_web, web)) return;
            if (TaggerScript() is { } tagger)
            {
                await core.AddScriptToExecuteOnDocumentCreatedAsync(tagger);
                if (!ReferenceEquals(_web, web)) return;
            }
            ThemeManager.Changed += OnThemeChanged;
            CarModels.Progress += OnModelProgress;
            core.WebMessageReceived += OnMessage;
            core.NewWindowRequested += (_, e) => { e.Handled = true; OpenOutside(e.Uri); };
            if (_demo) core.DownloadStarting += (_, e) => e.Cancel = true;
            core.PermissionRequested += (_, e) =>
            {
                if (e.PermissionKind == Microsoft.Web.WebView2.Core.CoreWebView2PermissionKind.MultipleAutomaticDownloads)
                    e.State = Microsoft.Web.WebView2.Core.CoreWebView2PermissionState.Allow;
            };
            core.NavigationStarting += (_, e) =>
            {
                if (IsOwn(e.Uri)) return;
                e.Cancel = true;
                OpenOutside(e.Uri);
            };
            core.ProcessFailed += (_, e) => OnProcessFailed(web, e.ProcessFailedKind, e.ExitCode);
            StartGuards();
            core.NavigationCompleted += (_, _) =>
            {
                web.Visibility = Visibility.Visible;
                _status.Visibility = Visibility.Collapsed;
            };
            long version = File.GetLastWriteTimeUtc(Path.Combine(site, "index.html")).Ticks;
            core.Navigate($"https://{Host}/index.html?v={version}");
        }
        catch (ObjectDisposedException) { }
        catch (WebView2RuntimeNotFoundException)
        {
            Fail("Graphica needs Microsoft Edge WebView2. It comes with Windows 11; on Windows 10, install the WebView2 Runtime from Microsoft, then open this page again.");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException or COMException or ArgumentException)
        {
            App.LogError(ex);
            Fail("Graphica's editor couldn't start: " + ex.Message + " Restart Graphica and try again.");
        }
    }

    private static readonly TimeSpan ReloadWindow = TimeSpan.FromMinutes(1);
    private const int ReloadLimit = 3;
    private readonly Queue<DateTime> _reloads = new();

    private void OnProcessFailed(WebView2CompositionControl web, CoreWebView2ProcessFailedKind kind, int exitCode)
    {
        if (!ReferenceEquals(_web, web)) return;
        bool restart = kind == CoreWebView2ProcessFailedKind.BrowserProcessExited;
        if (!restart && kind != CoreWebView2ProcessFailedKind.RenderProcessExited) return;
        App.LogError(new InvalidOperationException($"The editor's {(restart ? "browser" : "page")} process stopped (exit code {exitCode})."));
        if (!TakeReload()) return;
        Dispatcher.BeginInvoke(() =>
        {
            if (!ReferenceEquals(_web, web)) return;
            if (restart)
            {
                Close();
                if (!IsVisible) return;
                _started = true;
                _ = StartAsync();
                return;
            }
            _suspended = false;
            try { web.CoreWebView2?.Reload(); }
            catch (Exception ex) when (ex is InvalidOperationException or COMException or ObjectDisposedException) { }
        });
    }

    private bool TakeReload()
    {
        var now = DateTime.UtcNow;
        while (_reloads.Count > 0 && now - _reloads.Peek() > ReloadWindow) _reloads.Dequeue();
        if (_reloads.Count >= ReloadLimit) return false;
        _reloads.Enqueue(now);
        return true;
    }

    private CoreWebView2Environment? _environment;

    private async Task RestartForGraphicsAsync()
    {
        if (_web is null || !TakeReload()) return;
        App.LogError(new InvalidOperationException("The 3D view's graphics stayed lost, so the editor was restarted."));
        var exited = new TaskCompletionSource();
        var environment = _environment;
        if (environment is not null) environment.BrowserProcessExited += (_, _) => exited.TrySetResult();
        else exited.TrySetResult();
        Close();
        await Task.WhenAny(exited.Task, Task.Delay(TimeSpan.FromSeconds(5)));
        if (!IsVisible || _web is not null) return;
        _started = true;
        await StartAsync();
    }

    private void Press(string id)
    {
        if (_web?.CoreWebView2 is { } core) _ = core.ExecuteScriptAsync($"document.getElementById('{id}')?.click()");
    }

    private void OnThemeChanged()
    {
        if (_web?.CoreWebView2 is { } core) _ = core.ExecuteScriptAsync(ThemeScript());
    }

    private static string ThemeScript()
    {
        var css = new System.Text.StringBuilder(":root{color-scheme:dark;");
        foreach (var (name, key) in new[] { ("bg", "Bg"), ("panel", "Surface"), ("ink", "Text"), ("mute", "TextMuted"), ("line", "InputEdge"),
                     ("accent", "Accent"), ("accent-ink", "OnAccent"), ("danger", "Danger"), ("sel", "AccentSoft"), ("edge", "InputEdge"), ("edge-hover", "InputEdgeHover"),
                     ("raised", "TileRaised"), ("heading", "Heading"), ("focus", "FocusEdge"), ("rule", "Line"), ("hover", "Hover"), ("accent-text", "AccentText") })
            if (Application.Current.TryFindResource(key) is SolidColorBrush brush)
                css.Append(CultureInfo.InvariantCulture, $"--{name}:rgba({brush.Color.R},{brush.Color.G},{brush.Color.B},{brush.Color.A / 255.0 * brush.Opacity:0.###});");
        if (Application.Current.TryFindResource("Surface") is SolidColorBrush surface)
            css.Append(CultureInfo.InvariantCulture, $"--panel-solid:rgb({surface.Color.R},{surface.Color.G},{surface.Color.B});");
        css.Append('}');
        css.Append("@font-face{font-family:AppUi;src:url(fonts/Saira-Regular.ttf)}@font-face{font-family:AppUi;font-weight:600;src:url(fonts/Saira-SemiBold.ttf)}@font-face{font-family:AppUi;font-weight:700 900;src:url(fonts/Saira-Bold.ttf)}@font-face{font-family:AppRace;font-weight:700;src:url(fonts/SairaCondensed-Bold.ttf)}@font-face{font-family:AppRace;font-weight:800 900;src:url(fonts/SairaCondensed-ExtraBold.ttf)}");
        css.Append("html{background:transparent!important}body{background:transparent!important;font-family:AppUi,system-ui,sans-serif}header{display:none!important}.app{grid-template-rows:minmax(0,1fr)!important}");
        css.Append(ScrollBarCss());
        css.Append(".modal:not(.v3blendM){background:" + CssColor("Dim") + "!important}");
        css.Append("h2,.modal h1{font-family:AppRace,sans-serif!important}");
        css.Append(".toast{background:var(--panel-solid)!important;color:var(--ink)!important;border:1px solid var(--edge);box-shadow:0 6px 24px rgba(0,0,0,.5);font-weight:500!important}");
        css.Append("body{font-size:13px!important}h2{font-size:15px!important;margin-bottom:6px!important}.main{grid-template-columns:250px minmax(0,1fr) 250px!important}aside{padding:10px!important;gap:12px!important;overflow-x:hidden}.tabs{margin:-10px -10px 0!important;top:-10px!important;padding:6px 10px 0!important}aside.r{--pad:10px!important}.tl .btn.mini{min-height:20px!important;padding:0 7px!important;font-size:11.5px!important}");
        css.Append(".btn,.hud .btn,.adds .btn{display:inline-flex;align-items:center;justify-content:center;min-height:28px!important;padding:0 10px!important;font-size:12.5px!important}.adds .btn{justify-content:flex-start}.adds svg{width:14px!important;height:14px!important}.ico{width:26px!important;height:26px!important}.zoom{line-height:28px!important;font-size:12.5px}");
        css.Append(".f label{font-size:12px!important}.f input[type=text],.f input[type=number],.f select,.f input[type=color],.f .fontBtn{min-height:28px!important;height:28px;font-size:13px!important}.chk{min-height:28px!important}.ro{min-height:28px!important;font-size:13px!important}.stFind{min-height:28px!important;font-size:13px!important;border-color:var(--edge)!important}");
        css.Append(".tabs button{min-height:34px!important;font-size:13px}.team input{height:28px!important}.chip{width:24px!important;height:24px!important}.layers li canvas{width:26px!important;height:26px!important}.note,.empty{font-size:12px!important}");
        css.Append(".main{gap:8px;background:transparent;padding:0 2px 2px 1px}aside,.stage{border:1px solid var(--edge);border-radius:8px;background:var(--panel)}aside.l,aside.r{border:1px solid var(--edge)}.modal .card,.cmenu,.qbar{backdrop-filter:blur(6px);-webkit-backdrop-filter:blur(6px)}.stage{background:var(--panel)!important}html,body,.app,.main{overflow:hidden!important}.modal .card,.cmenu,.qbar,.pv{background:var(--panel-solid)!important}");
        css.Append(".btn{min-height:28px;border-radius:8px;border-color:var(--edge);background:transparent}.btn:hover{border-color:var(--edge-hover)}.btn.primary{background:var(--accent);border-color:var(--accent)}.btn[aria-pressed=true],.tools .btn[aria-pressed=true],.hud .btn[aria-pressed=true]{background:var(--sel);border-color:var(--accent);color:var(--ink)}");
        return "(()=>{const put=()=>{let s=document.getElementById('app-theme');if(!s){s=document.createElement('style');s.id='app-theme';(document.head||document.documentElement).appendChild(s);}"
            + "s.textContent=" + JsonSerializer.Serialize(css.ToString()) + ";if(s.nextSibling)s.parentNode.appendChild(s);};"
            + "const watch=()=>{const u=document.getElementById('undo'),r=document.getElementById('redo');if(!u||!r||!window.chrome?.webview)return;const send=()=>chrome.webview.postMessage({type:'history',undo:!u.disabled,redo:!r.disabled});new MutationObserver(send).observe(u,{attributes:true});new MutationObserver(send).observe(r,{attributes:true});send()};"
            + "if(document.readyState==='loading')document.addEventListener('DOMContentLoaded',watch);else watch();"
            + "if(!window.__pinned){window.__pinned=1;document.addEventListener('scroll',e=>{const t=e.target===document?document.scrollingElement:e.target;if(t&&t.matches&&t.matches('html,body,.app,.main')&&(t.scrollLeft||t.scrollTop)){t.scrollLeft=0;t.scrollTop=0}},true)}"
            + "if(document.readyState==='loading')document.addEventListener('DOMContentLoaded',put);else put();})();";
    }

    private static string CssColor(string key) =>
        Application.Current.TryFindResource(key) is SolidColorBrush brush
            ? string.Create(CultureInfo.InvariantCulture, $"rgba({brush.Color.R},{brush.Color.G},{brush.Color.B},{brush.Color.A / 255.0 * brush.Opacity:0.###})")
            : "transparent";

    private static string ScrollBarCss()
    {
        const int Taper = 7, Fade = 9, Bar = 11, RailFade = 48, RailInset = 2;
        string rail = CssColor("Line");

        static string Cap(string color, int thick, bool start, bool across)
        {
            string P(double along, double side) => across ? FormattableString.Invariant($"{along},{side}") : FormattableString.Invariant($"{side},{along}");
            string points = start
                ? $"{P(0, thick / 2.0)} {P(Taper, thick)} {P(Fade, thick)} {P(Fade, 0)} {P(Taper, 0)}"
                : $"{P(0, 0)} {P(0, thick)} {P(Fade - Taper, thick)} {P(Fade, thick / 2.0)} {P(Fade - Taper, 0)}";
            var (x2, y2) = across ? ("1", "0") : ("0", "1");
            var (from, to) = start ? ("0", "1") : ("1", "0");
            string w = (across ? Fade : thick).ToString(CultureInfo.InvariantCulture), h = (across ? thick : Fade).ToString(CultureInfo.InvariantCulture);
            string svg = $"<svg xmlns='http://www.w3.org/2000/svg' width='{w}' height='{h}'><defs><linearGradient id='g' x2='{x2}' y2='{y2}'><stop offset='0' stop-color='{color}' stop-opacity='{from}'/><stop offset='1' stop-color='{color}' stop-opacity='{to}'/></linearGradient></defs><polygon points='{points}' fill='url(%23g)'/></svg>";
            return "url(\"data:image/svg+xml," + svg.Replace("<", "%3C").Replace(">", "%3E").Replace("\"", "'") + "\")";
        }

        static string Thumb(string color, int thick, bool across)
        {
            string size = across ? $"{Fade}px {thick}px" : $"{thick}px {Fade}px";
            string middle = across ? $"calc(100% - {2 * Fade}px) {thick}px" : $"{thick}px calc(100% - {2 * Fade}px)";
            var (first, last) = across ? ("left center", "right center") : ("center top", "center bottom");
            return $"background:{Cap(color, thick, true, across)} {first}/{size} no-repeat,{Cap(color, thick, false, across)} {last}/{size} no-repeat,linear-gradient({color},{color}) center/{middle} no-repeat";
        }

        string thumb = CssColor("ScrollThumbBrushHover"), drag = CssColor("ScrollThumbBrushDrag");
        return $"::-webkit-scrollbar{{width:{Bar}px;height:{Bar}px;background:transparent}}::-webkit-scrollbar-corner{{background:transparent}}"
            + $"::-webkit-scrollbar-track:vertical{{background:linear-gradient(to bottom,transparent {RailInset}px,{rail} {RailInset + RailFade}px,{rail} calc(100% - {RailInset + RailFade}px),transparent calc(100% - {RailInset}px)) center/1px 100% no-repeat}}"
            + $"::-webkit-scrollbar-track:horizontal{{background:linear-gradient(to right,transparent {RailInset}px,{rail} {RailInset + RailFade}px,{rail} calc(100% - {RailInset + RailFade}px),transparent calc(100% - {RailInset}px)) center/100% 1px no-repeat}}"
            + $"::-webkit-scrollbar-thumb:vertical{{{Thumb(thumb, 4, false)}}}::-webkit-scrollbar-thumb:vertical:hover,::-webkit-scrollbar-thumb:vertical:active{{{Thumb(drag, 6, false)}}}"
            + $"::-webkit-scrollbar-thumb:horizontal{{{Thumb(thumb, 4, true)}}}::-webkit-scrollbar-thumb:horizontal:hover,::-webkit-scrollbar-thumb:horizontal:active{{{Thumb(drag, 6, true)}}}"
            + "::-webkit-scrollbar-button{display:none}";
    }

    private void Fail(string message)
    {
        Close();
        _status.Text = message;
    }

    private static bool IsOwn(string uri) =>
        uri.StartsWith($"https://{Host}/", StringComparison.OrdinalIgnoreCase)
        || uri.StartsWith("blob:", StringComparison.OrdinalIgnoreCase)
        || uri.StartsWith("data:", StringComparison.OrdinalIgnoreCase)
        || uri.StartsWith("about:", StringComparison.OrdinalIgnoreCase);

    private static readonly System.Text.RegularExpressions.Regex OwnVersionName = new(@" \(\d+\)\.json$", System.Text.RegularExpressions.RegexOptions.CultureInvariant);

    private static string VersionsFolder => Path.Combine(Folder, "versions");

    private static object ListVersions(int? id)
    {
        var list = new List<Dictionary<string, JsonElement>>();
        var present = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (Directory.Exists(VersionsFolder))
            foreach (string file in Directory.EnumerateFiles(VersionsFolder, "*.json"))
            {
                present.Add(file);
                try
                {
                    if (VersionSummaryOf(file) is { } summary) list.Add(summary);
                }
                catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException) { }
            }
        lock (VersionSummaries)
            foreach (string gone in VersionSummaries.Keys.Where(k => !present.Contains(k)).ToList())
                VersionSummaries.Remove(gone);
        list.Sort((a, b) => SummaryId(b).CompareTo(SummaryId(a)));
        return new { id, list };
    }

    private sealed record KnownVersion(long Length, DateTime WrittenUtc, Dictionary<string, JsonElement>? Summary);

    private static readonly Dictionary<string, KnownVersion> VersionSummaries = new(StringComparer.OrdinalIgnoreCase);

    private static Dictionary<string, JsonElement>? VersionSummaryOf(string file)
    {
        var info = new FileInfo(file);
        lock (VersionSummaries)
            if (VersionSummaries.TryGetValue(file, out var known) && known.Length == info.Length && known.WrittenUtc == info.LastWriteTimeUtc)
                return known.Summary;
        var summary = VersionSummary(File.ReadAllBytes(file));
        lock (VersionSummaries) VersionSummaries[file] = new KnownVersion(info.Length, info.LastWriteTimeUtc, summary);
        return summary;
    }

    internal static Dictionary<string, JsonElement>? VersionSummary(ReadOnlySpan<byte> json)
    {
        var reader = new Utf8JsonReader(json);
        if (!reader.Read() || reader.TokenType != JsonTokenType.StartObject) return null;
        var summary = new Dictionary<string, JsonElement>();
        bool hasData = false;
        while (reader.Read() && reader.TokenType == JsonTokenType.PropertyName)
        {
            string name = reader.GetString() ?? "";
            if (name == "data")
            {
                hasData = true;
                reader.Skip();
                continue;
            }
            summary[name] = JsonElement.ParseValue(ref reader);
        }
        return hasData ? summary : null;
    }

    private static double SummaryId(Dictionary<string, JsonElement> summary) =>
        summary.TryGetValue("id", out var value) && value.TryGetDouble(out double number) ? number : 0;

    private static string ReadVersion(JsonElement message, int? id)
    {
        string? file = message.TryGetProperty("vid", out var raw) && raw.TryGetDouble(out double versionId) ? VersionFileOf(versionId) : null;
        if (file is null) return JsonSerializer.Serialize(new { id, error = "That design is gone. It may have been deleted in File Explorer." });
        try
        {
            byte[] bytes = File.ReadAllBytes(file);
            var reader = new Utf8JsonReader(bytes);
            if (!reader.Read() || reader.TokenType != JsonTokenType.StartObject) throw new JsonException("Not a version file.");
            reader.Skip();
            if (reader.Read()) throw new JsonException("Text after the version.");
            return "{\"id\":" + JsonSerializer.Serialize(id) + ",\"version\":" + System.Text.Encoding.UTF8.GetString(bytes) + "}";
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
        {
            return JsonSerializer.Serialize(new { id, error = "That design could not be read." });
        }
    }

    private static double VersionId(JsonElement version) =>
        version.TryGetProperty("id", out var value) && value.TryGetDouble(out double number) ? number : 0;

    private static string VersionFile(JsonElement version)
    {
        string name = Text(version, "name") ?? "Version";
        var invalid = Path.GetInvalidFileNameChars();
        string safe = new string(name.Select(c => invalid.Contains(c) ? ' ' : c).ToArray()).Trim();
        if (safe.Length > 40) safe = safe[..40].Trim();
        return $"{(safe.Length == 0 ? "Version" : safe)} ({VersionId(version).ToString("0", CultureInfo.InvariantCulture)}).json";
    }

    private static readonly object VersionGate = new();

    private static string? VersionFileOf(double versionId)
    {
        string suffix = $" ({versionId.ToString("0", CultureInfo.InvariantCulture)}).json";
        return Directory.Exists(VersionsFolder)
            ? Directory.EnumerateFiles(VersionsFolder, "*.json").FirstOrDefault(f => f.EndsWith(suffix, StringComparison.OrdinalIgnoreCase) && OwnVersionName.IsMatch(Path.GetFileName(f)))
            : null;
    }

    private static object SetVersions(JsonElement message, int? id)
    {
        bool hasList = message.TryGetProperty("list", out var list) && list.ValueKind == JsonValueKind.Array;
        bool hasRemove = message.TryGetProperty("remove", out var remove) && remove.ValueKind == JsonValueKind.Array;
        if (!hasList && !hasRemove) throw new ArgumentException("No versions were sent.");
        lock (VersionGate)
        {
            Directory.CreateDirectory(VersionsFolder);
            if (hasList)
                foreach (var version in list.EnumerateArray())
                {
                    if (version.ValueKind != JsonValueKind.Object) continue;
                    string path = Path.GetFullPath(Path.Combine(VersionsFolder, VersionFile(version)));
                    string? old = VersionFileOf(VersionId(version));
                    byte[] bytes = System.Text.Encoding.UTF8.GetBytes(version.GetRawText());
                    if (File.Exists(path) && File.ReadAllBytes(path).AsSpan().SequenceEqual(bytes)) continue;
                    File.WriteAllBytes(path + ".tmp", bytes);
                    File.Move(path + ".tmp", path, overwrite: true);
                    if (old != null && !string.Equals(Path.GetFullPath(old), path, StringComparison.OrdinalIgnoreCase)) File.Delete(old);
                }
            if (hasRemove)
            {
                var gone = new List<string>();
                foreach (var item in remove.EnumerateArray())
                    if (item.TryGetDouble(out double versionId) && VersionFileOf(versionId) is { } file) gone.Add(file);
                if (gone.Count > 0) RecycleBin.Send(gone);
            }
        }
        return new { id };
    }

    private static object OpenVersions(int? id)
    {
        Directory.CreateDirectory(VersionsFolder);
        if (!External.Allowed("versions folder")) return new { id };
        try { Process.Start(new ProcessStartInfo(VersionsFolder) { UseShellExecute = true })?.Dispose(); }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException) { return new { id, error = ex.Message }; }
        return new { id };
    }

    private static void OpenOutside(string uri)
    {
        if (!Uri.TryCreate(uri, UriKind.Absolute, out var link) || link.Scheme is not ("https" or "http")) return;
        if (!External.Allowed("open a link")) return;
        try { Process.Start(new ProcessStartInfo(link.AbsoluteUri) { UseShellExecute = true })?.Dispose(); }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException) { App.LogError(ex); }
    }
    private static (string Site, string Stamp) WriteSite(string root)
    {
        string site = Path.Combine(root, "app");
        Directory.CreateDirectory(site);
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var assembly = System.Reflection.Assembly.GetEntryAssembly() ?? typeof(LiveryShopPage).Assembly;
        const string prefix = "livery-shop/";
        foreach (string resource in assembly.GetManifestResourceNames())
        {
            if (!resource.StartsWith(prefix, StringComparison.Ordinal)) continue;
            string relative = resource[prefix.Length..].Replace('\\', '/');
            string path = Path.GetFullPath(Path.Combine(site, relative));
            if (!path.StartsWith(Path.GetFullPath(site), StringComparison.OrdinalIgnoreCase)) continue;
            using var stream = assembly.GetManifestResourceStream(resource);
            if (stream is null) continue;
            using var memory = new MemoryStream();
            stream.CopyTo(memory);
            byte[] bytes = memory.ToArray();
            hash.AppendData(System.Text.Encoding.UTF8.GetBytes(relative));
            hash.AppendData(bytes);
            if (File.Exists(path) && File.ReadAllBytes(path).AsSpan().SequenceEqual(bytes)) continue;
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllBytes(path + ".tmp", bytes);
            File.Move(path + ".tmp", path, overwrite: true);
        }
        if (!File.Exists(Path.Combine(site, "index.html"))) throw new InvalidOperationException("The editor is missing from this build of Graphica. Download Graphica again.");
        string fonts = Path.Combine(site, "fonts");
        Directory.CreateDirectory(fonts);
        foreach (var font in new[] { "Saira/Saira-Regular.ttf", "Saira/Saira-SemiBold.ttf", "Saira/Saira-Bold.ttf", "Saira/Condensed/SairaCondensed-Bold.ttf", "Saira/Condensed/SairaCondensed-ExtraBold.ttf" })
        {
            string target = Path.Combine(fonts, Path.GetFileName(font));
            if (File.Exists(target)) continue;
            var info = Application.GetResourceStream(new Uri($"pack://application:,,,/Core;component/Assets/Fonts/{font}"));
            if (info is null) continue;
            using (var source = info.Stream)
            using (var file = File.Create(target + ".tmp"))
                source.CopyTo(file);
            File.Move(target + ".tmp", target, overwrite: true);
        }
        return (site, Convert.ToHexString(hash.GetHashAndReset()));
    }

    private async void OnMessage(object? sender, CoreWebView2WebMessageReceivedEventArgs e)
    {
        JsonElement message;
        try
        {
            using var parsed = JsonDocument.Parse(e.WebMessageAsJson);
            message = parsed.RootElement.Clone();
        }
        catch (JsonException) { return; }
        if (message.ValueKind != JsonValueKind.Object) return;
        int? id = message.TryGetProperty("id", out var raw) && raw.TryGetInt32(out var n) ? n : null;
        var origin = sender as CoreWebView2;
        void Post(object payload)
        {
            if (origin is not null && ReferenceEquals(_web?.CoreWebView2, origin)) origin.PostWebMessageAsJson(JsonSerializer.Serialize(payload));
        }
        try
        {
            switch (Text(message, "type"))
            {
                case "history":
                    _undo.IsEnabled = message.TryGetProperty("undo", out var u) && u.ValueKind == JsonValueKind.True;
                    _redo.IsEnabled = message.TryGetProperty("redo", out var r) && r.ValueKind == JsonValueKind.True;
                    break;
                case "versions" when !_demo:
                    Post(await Task.Run(() => ListVersions(id)));
                    break;
                case "version" when !_demo:
                    string json = await Task.Run(() => ReadVersion(message, id));
                    if (origin is not null && ReferenceEquals(_web?.CoreWebView2, origin)) origin.PostWebMessageAsJson(json);
                    break;
                case "versions-set" when !_demo:
                    Post(await Task.Run(() => SetVersions(message, id)));
                    break;
                case "versions-open" when !_demo:
                    Post(OpenVersions(id));
                    break;
                case "hello":
                    Post(await Task.Run(() => HostInfo(_demo)));
                    PostTradingPaints();
                    break;
                case "save" when _demo:
                    Post(new { id, error = "Saving into iRacing is off in demo mode." });
                    break;
                case "save":
                    Post(await SaveAsync(message, id));
                    break;
                case "ids":
                    Post(new { id, list = (await Task.Run(IracingPaint.Identities)).Select(x => new { id = x.Id, team = x.Team, name = x.Name }).ToList() });
                    break;
                case "paints":
                    Post(await PaintsAsync(message, id));
                    break;
                case "template":
                    Post(await TemplateAsync(message, id));
                    break;
                case "model":
                    Post(await ModelAsync(message, id));
                    break;
                case "models":
                    Post(await ModelsAsync(id));
                    break;
                case "model-cars":
                    Post(new { id, cars = CarModels.LocalKeys.Select(k => CarModelPack.Split(k).Car).Distinct(StringComparer.OrdinalIgnoreCase).ToList() });
                    break;
                case "model-get":
                    Post(await ModelGetAsync(message, id));
                    break;
                case "model-stop":
                    if (Text(message, "car") is { } stopKey) CarModels.Stop(stopKey);
                    break;
                case "model-update":
                    Post(await ModelUpdateAsync(message, id));
                    break;
                case "model-bytes":
                    await ModelBytesAsync(message, id, origin);
                    break;
                case "model-bytes-done":
                    ReleaseModelBuffer();
                    break;
                case "perf":
                    ViewStats.Save(message, _demo);
                    break;
                case "blender":
                    Post(await BlenderStateAsync(id));
                    break;
                case "blender-render":
                    Post(await BlenderRenderAsync(message, id));
                    break;
                case "blender-picture":
                    Post(BlenderPicture(message, id));
                    break;
                case "tags-save" when Tagging:
                    {
                        string key = Text(message, "key") ?? "";
                        var parts = message.TryGetProperty("parts", out var list) ? list.Clone() : default;
                        await Task.Run(() => CarModels.SaveTags(key, parts));
                        Post(new { type = "tags-saved", key });
                    }
                    break;
                case "gpu-stuck":
                    _ = RestartForGraphicsAsync();
                    break;
                case "save-picture":
                    Post(await SavePictureAsync(message, id));
                    break;
                case "fonts":
                    Post(new { id, list = (await Task.Run(() => InstalledFonts.All)).Select(f => new { name = f.Name, faces = f.Faces.Select(x => new { w = x.Weight, i = x.Italic }).ToList() }).ToList() });
                    break;
                case "font-face":
                    {
                        int weight = message.TryGetProperty("w", out var w) && w.TryGetInt32(out int wv) ? wv : 400;
                        bool italic = message.TryGetProperty("i", out var it) && it.ValueKind == JsonValueKind.True;
                        var face = await Task.Run(() => InstalledFonts.Read(Text(message, "family") ?? "", weight, italic));
                        Post(face is { } f ? new { id, data = $"data:{f.Mime};base64,{Convert.ToBase64String(f.Bytes)}" } : (object)new { id, error = "That font isn't on this PC anymore." });
                    }
                    break;
                default:
                    if (id is not null) Post(new { id, error = _demo ? "This is off in demo mode." : "Graphica can't do that here." });
                    break;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException or ArgumentException or FormatException)
        {
            if (ex is IOException or UnauthorizedAccessException) App.LogError(ex);
            Post(new { id, error = ErrorText(ex) });
        }
        catch (OperationCanceledException)
        {
            Post(new { id, error = "That took too long and was stopped. Try again." });
        }
        catch (Exception ex)
        {
            App.LogError(ex);
            Post(new { id, error = "Something went wrong: " + ex.Message });
        }
    }

    private static string ErrorText(Exception ex) => (ex.HResult & 0xFFFF) is 32 or 33
        ? "Another program, like iRacing or Trading Paints, has that file open. Wait a moment, then try again."
        : ex.Message;

    private static string? _monkeyScript;

    private static bool Tagging => CarModels.CanTag && Environment.GetCommandLineArgs().Contains("--tag-parts", StringComparer.OrdinalIgnoreCase);

    private static string? TaggerScript() => Tagging ? DevScript("livery-tagger.js") : null;

    private static string? DevScript(string name)
    {
        using var stream = typeof(LiveryShopPage).Assembly.GetManifestResourceStream(name);
        if (stream is null) return null;
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    internal async Task<(string Done, string[] Errors)?> MonkeyStepAsync(int seed)
    {
        if (_web?.CoreWebView2 is not { } core || _web.Visibility != Visibility.Visible) return null;
        if (_monkeyScript is null)
        {
            using var stream = typeof(LiveryShopPage).Assembly.GetManifestResourceStream("livery-monkey.js");
            if (stream is null) return null;
            using var reader = new StreamReader(stream);
            _monkeyScript = reader.ReadToEnd();
        }
        string raw = await core.ExecuteScriptAsync(_monkeyScript.Replace("SEED", seed.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal));
        if (JsonSerializer.Deserialize<string>(raw) is not { } json) return ("script returned nothing", []);
        using var parsed = JsonDocument.Parse(json);
        var root = parsed.RootElement;
        return (Text(root, "done") ?? "?", root.GetProperty("errors").EnumerateArray().Select(e => e.GetString() ?? "").ToArray());
    }

    internal CoreWebView2? MonkeyCore => _web?.CoreWebView2;

    internal string MonkeyState => $"page visible {IsVisible}, web view suspended {_suspended}, park timer {(_park?.IsEnabled == true ? "running" : "stopped")}, web view {(_web is null ? "none" : _web.CoreWebView2 is null ? "starting" : "ready")}";

    private void Post(object payload)
    {
        if (_web?.CoreWebView2 is { } core) core.PostWebMessageAsJson(JsonSerializer.Serialize(payload));
    }

    private static string? Text(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private static readonly string RunId = Guid.NewGuid().ToString("N");

    private static object HostInfo(bool demo)
    {
        var (member, car) = IracingPaint.Recent();
        var cars = IracingPaint.Cars();
        if (car is not null && IracingPaint.IsCarDir(car) && !cars.Any(c => c.Dir.Equals(car, StringComparison.OrdinalIgnoreCase)))
            cars.Add((car, car));
        return new
        {
            type = "host",
            id = member,
            run = RunId,
            car,
            paintFolder = IracingPaint.Folder,
            versions = !demo,
            sample = demo,
            demo,
            cars = cars.Select(c => new { dir = c.Dir, name = c.Name, cls = CarClasses.Of(c.Dir) }).ToList(),
            classes = CarClasses.Order,
            ramGb = Math.Round(GC.GetGCMemoryInfo().TotalAvailableMemoryBytes / 1073741824.0, 1),
        };
    }

    private async Task<object> ModelAsync(JsonElement message, int? id)
    {
        string? key = Text(message, "car");
        if (_demo) await CarModels.RefreshAsync(_demo);
        if (!CarModels.Supported || key is null || !CarModelPack.IsKey(key)) return new { id, state = "off" };
        if (!CarModels.HasLocal(key)) await CarModels.RefreshAsync(_demo);
        return ModelState(key, id);
    }

    private async Task<object> ModelsAsync(int? id)
    {
        if (_demo) await CarModels.RefreshAsync(_demo);
        if (!CarModels.Supported) return new { id, list = Array.Empty<object>() };
        await CarModels.RefreshKeepingCachedAsync(_demo);
        var keys = CarModels.Catalog.Select(e => e.Key).Concat(CarModels.LocalKeys).Distinct(StringComparer.OrdinalIgnoreCase)
            .Where(k => !k.Equals(CarModels.ShowroomKey, StringComparison.OrdinalIgnoreCase) && !k.Equals(BlenderRender.SceneKey, StringComparison.OrdinalIgnoreCase));
        var names = (await Task.Run(IracingPaint.Cars)).GroupBy(c => c.Dir, StringComparer.OrdinalIgnoreCase).ToDictionary(g => g.Key, g => g.First().Name, StringComparer.OrdinalIgnoreCase);
        var list = keys.Select(key =>
        {
            var progress = CarModels.ProgressOf(key);
            var (car, variant) = CarModelPack.Split(key);
            return new
            {
                key,
                car,
                variant = variant is null ? null : CarModelPack.VariantName(variant),
                label = CarModels.Find(key)?.Label,
                name = names.TryGetValue(car, out var name) ? name : car,
                cls = SetupCars.Describe(car, null).Class,
                size = CarModels.Find(key)?.Size ?? CarModels.SizeOnDisk(key),
                state = progress is not null ? "downloading" : CarModels.HasLocal(key) ? "ready" : "available",
                done = progress?.Done ?? 0,
                total = progress?.Total ?? 0,
            };
        }).ToList();
        return new { id, list, classes = SetupCars.Classes, error = CarModels.CatalogError };
    }

    private object ModelState(string key, int? id)
    {
        if (CarModels.HasLocal(key)) return new { id, state = "ready", url = $"https://{ModelHost}/{Uri.EscapeDataString(key)}.glb" };
        if (CarModels.Find(key) is { } entry)
            return new { id, state = CarModels.StateOf(key) == CarModelState.Downloading ? "downloading" : "available", size = entry.Size, demo = _demo };
        return new { id, state = "none" };
    }

    private async Task<object> ModelGetAsync(JsonElement message, int? id)
    {
        string? key = Text(message, "car");
        if (key is null || !CarModelPack.IsKey(key)) return new { id, error = "Pick a car first." };
        try { await CarModels.DownloadAsync(key, _demo); }
        catch (DownloadStoppedException) { return new { id, stopped = true }; }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or IOException or InvalidOperationException)
        {
            return new { id, error = "The 3D model couldn't be downloaded: " + ex.Message };
        }
        return ModelState(key, id);
    }

    private async Task<object> ModelUpdateAsync(JsonElement message, int? id)
    {
        string? key = Text(message, "car");
        if (_demo || !CarModels.Supported || key is null || !CarModelPack.IsKey(key) || !CarModels.IsDownloaded(key)) return new { id, update = false };
        await CarModels.RefreshAsync(_demo);
        if (CarModels.StateOf(key) != CarModelState.UpdateAvailable || CarModels.Find(key) is not { } entry) return new { id, update = false };
        return new { id, update = true, size = entry.Size };
    }

    private CoreWebView2SharedBuffer? _modelBuffer;

    private async Task ModelBytesAsync(JsonElement message, int? id, CoreWebView2? core)
    {
        string? key = Text(message, "car");
        byte[]? bytes = null;
        if (key is not null && CarModelPack.IsKey(key))
        {
            try { bytes = await Task.Run(() => CarModels.Read(key)); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or CryptographicException or OutOfMemoryException) { App.LogError(ex); }
        }
        bool sent = false;
        if (bytes is not null && core is not null && ReferenceEquals(_web?.CoreWebView2, core))
        {
            ReleaseModelBuffer();
            try
            {
                var shared = core.Environment.CreateSharedBuffer((ulong)bytes.Length);
                _modelBuffer = shared;
                using (var stream = shared.OpenStream()) stream.Write(bytes, 0, bytes.Length);
                core.PostSharedBufferToScript(shared, CoreWebView2SharedBufferAccess.ReadOnly, JsonSerializer.Serialize(new { id }));
                sent = true;
            }
            catch (Exception ex) when (ex is COMException or InvalidOperationException or NotImplementedException or OutOfMemoryException or IOException or ArgumentException)
            {
                ReleaseModelBuffer();
            }
        }
        if (!sent) Post(new { id, error = "The 3D model couldn't be handed over." });
        if (bytes is not null) _ = CompactAfterModelAsync();
    }

    private void ReleaseModelBuffer()
    {
        try { _modelBuffer?.Dispose(); }
        catch (Exception ex) when (ex is COMException or InvalidOperationException) { }
        _modelBuffer = null;
    }

    private static async Task CompactAfterModelAsync()
    {
        await Task.Delay(TimeSpan.FromSeconds(15));
        System.Runtime.GCSettings.LargeObjectHeapCompactionMode = System.Runtime.GCLargeObjectHeapCompactionMode.CompactOnce;
        GC.Collect(2, GCCollectionMode.Aggressive, blocking: true, compacting: true);
    }

    private static async Task<object> BlenderStateAsync(int? id)
    {
        var blender = await BlenderRender.FindAsync();
        return new
        {
            id,
            found = blender is not null,
            version = blender?.Version.ToString(2),
            tooOld = blender is null ? BlenderRender.TooOld?.ToString(2) : null,
            minimum = BlenderRender.Minimum.ToString(2),
            busy = BlenderRender.Busy,
            open = CarModels.CanTag,
        };
    }

    private async Task<object> BlenderRenderAsync(JsonElement message, int? id)
    {
        if (await BlenderRender.FindAsync() is not { } blender) return new { id, error = $"Blender {BlenderRender.Minimum.ToString(2)} or newer wasn't found on this PC." };
        string? key = Text(message, "car");
        if (key is null || !CarModelPack.IsKey(key) || await Task.Run(() => CarModels.Read(key)) is not { } car)
            return new { id, error = "Load the car's 3D model first." };
        if (CarModelTextures.IsCompressed(car))
        {
            if (_blenderCar != key || _blenderPictures.Count == 0) return new { id, error = "The car's pictures for Blender weren't ready. Try again." };
            var pictures = new Dictionary<int, (byte[] Bytes, string Mime)>(_blenderPictures);
            car = await Task.Run(() => CarModelTextures.Swap(car, pictures));
        }
        _blenderPictures.Clear();
        if (Text(message, "livery") is not { } liveryText || !message.TryGetProperty("job", out var job) || job.ValueKind != JsonValueKind.Object)
            return new { id, error = "The render settings were unreadable." };
        byte[]? scene = null;
        if (!BlenderRender.IsBuiltInScene(job))
        {
            var (showroom, problem) = await SceneForBlenderAsync(BlenderRender.SceneKey);
            if (showroom is null) return new { id, error = problem };
            scene = showroom;
        }
        byte[] livery = Convert.FromBase64String(liveryText);
        var dispatcher = Dispatcher;
        if (job.TryGetProperty("save", out var save) && save.ValueKind == JsonValueKind.True)
        {
            if (!CarModels.CanTag) return new { id, error = "Graphica can't do that here." };
            string folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Graphica", "Blender cars");
            Directory.CreateDirectory(folder);
            string name = string.Concat((Text(message, "name") ?? key).Split(Path.GetInvalidFileNameChars())).Trim();
            string blend = Path.Combine(folder, (name.Length > 0 ? name : key) + ".blend");
            await BlenderRender.RenderAsync(blender, job, car, null, livery,
                text => dispatcher.BeginInvoke(() => Post(new { type = "blender-progress", text })), _renderStop.Token, blend);
            BlenderRender.OpenInBlender(blender, blend);
            return new { id, path = blend };
        }
        byte[] picture = await BlenderRender.RenderAsync(blender, job, car, scene, livery,
            text => dispatcher.BeginInvoke(() => Post(new { type = "blender-progress", text })), _renderStop.Token);
        return new { id, png = Convert.ToBase64String(picture) };
    }

    private string? _blenderCar;
    private readonly Dictionary<int, (byte[] Bytes, string Mime)> _blenderPictures = [];

    private object BlenderPicture(JsonElement message, int? id)
    {
        string? key = Text(message, "car");
        if (key is null || !message.TryGetProperty("image", out var i) || !i.TryGetInt32(out int image) || Text(message, "data") is not { } data) return new { id, error = "A picture for Blender was unreadable." };
        if (_blenderCar != key) { _blenderPictures.Clear(); _blenderCar = key; }
        _blenderPictures[image] = (Convert.FromBase64String(data), Text(message, "mime") == "image/png" ? "image/png" : "image/jpeg");
        return new { id, ok = true };
    }

    private async Task<(byte[]? Scene, string Problem)> SceneForBlenderAsync(string key)
    {
        await CarModels.RefreshAsync(_demo);
        string name = key.Equals(BlenderRender.SceneKey, StringComparison.OrdinalIgnoreCase) ? "The showroom for Blender" : "This Blender scene";
        var sceneState = CarModels.StateOf(key);
        if (sceneState != CarModelState.Downloaded)
        {
            bool haveOld = sceneState == CarModelState.UpdateAvailable;
            if (!haveOld && CarModels.Find(key) is null) return (null, name + " isn't available to download yet.");
            Post(new { type = "blender-progress", text = "downloading" });
            try { await CarModels.DownloadAsync(key, _demo); }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
            {
                if (!haveOld) return (null, name + " couldn't be downloaded: " + ex.Message);
            }
        }
        if (await Task.Run(() => CarModels.Read(key)) is not { } scene) return (null, name + " couldn't be opened.");
        return (scene, "");
    }

    private async Task<object> SavePictureAsync(JsonElement message, int? id)
    {
        byte[] picture = Convert.FromBase64String(Text(message, "data") ?? "");
        if (picture.Length == 0) throw new InvalidOperationException("There was no picture to save.");
        string name = string.Concat((Text(message, "name") ?? "").Split(Path.GetInvalidFileNameChars())).Trim();
        string extension = Path.GetExtension(name).ToLowerInvariant();
        var (filter, defaultExtension) = extension switch
        {
            ".jpg" or ".jpeg" => ("JPG picture (*.jpg)|*.jpg", ".jpg"),
            ".webp" => ("WebP picture (*.webp)|*.webp", ".webp"),
            _ => ("PNG picture (*.png)|*.png", ".png"),
        };
        if (!External.Allowed("save dialog")) return new { id, canceled = true };
        var dialog = new Microsoft.Win32.SaveFileDialog
        {
            Title = "Save picture",
            Filter = filter,
            DefaultExt = defaultExtension,
            AddExtension = true,
            FileName = name.Length > 0 ? name : "Graphica render.png",
            InitialDirectory = _app.Config.Ui.PictureFolder is { } last && Directory.Exists(last) ? last : Environment.GetFolderPath(Environment.SpecialFolder.MyPictures),
        };
        if (dialog.ShowDialog(Window.GetWindow(this)) != true) return new { id, canceled = true };
        await File.WriteAllBytesAsync(dialog.FileName, picture);
        _app.Config.Ui.PictureFolder = Path.GetDirectoryName(dialog.FileName);
        _app.Save();
        return new { id, file = Path.GetFileName(dialog.FileName) };
    }

    private void OnModelProgress(string key, long done, long total) => Post(new { type = "model-progress", key, done, total });

    private static async void ServeModel(CoreWebView2Environment environment, CoreWebView2WebResourceRequestedEventArgs e)
    {
        if (!Uri.TryCreate(e.Request.Uri, UriKind.Absolute, out var uri) || uri.Host != ModelHost) return;
        string name = Uri.UnescapeDataString(uri.AbsolutePath.TrimStart('/'));
        string key = name.EndsWith(".glb", StringComparison.OrdinalIgnoreCase) ? name[..^4] : "";
        const string headers = "Content-Type: model/gltf-binary\r\nCache-Control: no-store\r\nAccess-Control-Allow-Origin: https://" + Host;
        var deferral = e.GetDeferral();
        try
        {
            byte[]? bytes = null;
            try { bytes = await Task.Run(() => CarModels.Read(key)); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or CryptographicException or OutOfMemoryException) { App.LogError(ex); }
            e.Response = bytes is null
                ? environment.CreateWebResourceResponse(null, 404, "Not found", "Cache-Control: no-store\r\nAccess-Control-Allow-Origin: https://" + Host)
                : environment.CreateWebResourceResponse(new MemoryStream(bytes, writable: false), 200, "OK", headers + "\r\nContent-Length: " + bytes.Length.ToString(System.Globalization.CultureInfo.InvariantCulture));
        }
        catch (Exception ex) when (ex is InvalidOperationException or COMException or ObjectDisposedException) { }
        finally
        {
            try { deferral.Complete(); }
            catch (Exception ex) when (ex is InvalidOperationException or COMException or ObjectDisposedException) { }
        }
        await CompactAfterModelAsync();
    }

    private static async Task<object> PaintsAsync(JsonElement message, int? id)
    {
        string? car = Text(message, "car");
        if (car is null || !IracingPaint.IsCarDir(car)) return new { id, error = "Pick the car in the Export tab first." };
        long? member = message.TryGetProperty("member", out var m) && m.TryGetInt64(out long n) && n > 0 ? n : null;
        var list = await Task.Run(() => PaintLibrary.List(car, member));
        return new
        {
            id,
            list = list.Select(e => new
            {
                file = e.File,
                spec = e.Spec,
                owner = e.Owner,
                team = e.Team,
                num = e.Numbers,
                name = e.Name,
                changed = e.Changed,
                mine = e.Mine,
                thumb = $"https://{PaintHost}/thumb/{Uri.EscapeDataString(car)}/{Uri.EscapeDataString(e.File)}",
                url = $"https://{PaintHost}/file/{Uri.EscapeDataString(car)}/{Uri.EscapeDataString(e.File)}",
                specUrl = e.Spec is null ? null : $"https://{PaintHost}/file/{Uri.EscapeDataString(car)}/{Uri.EscapeDataString(e.Spec)}",
            }).ToList(),
        };
    }

    private static async void ServePaint(CoreWebView2Environment environment, CoreWebView2WebResourceRequestedEventArgs e)
    {
        if (!Uri.TryCreate(e.Request.Uri, UriKind.Absolute, out var uri) || uri.Host != PaintHost) return;
        var parts = uri.AbsolutePath.Trim('/').Split('/').Select(Uri.UnescapeDataString).ToArray();
        const string cors = "Cache-Control: no-store\r\nAccess-Control-Allow-Origin: https://" + Host;
        var deferral = e.GetDeferral();
        byte[]? bytes = null;
        bool thumb = parts.Length == 3 && parts[0] == "thumb";
        try
        {
            if (parts.Length == 3 && (thumb || parts[0] == "file") && PaintLibrary.PathOf(parts[1], parts[2]) is { } path)
            {
                try { bytes = await Task.Run(() => thumb ? PaintLibrary.Thumb(path) : File.ReadAllBytes(path)); }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException or ArgumentException or OutOfMemoryException or OverflowException or IndexOutOfRangeException) { }
            }
            e.Response = bytes is null
                ? environment.CreateWebResourceResponse(null, 404, "Not found", cors)
                : environment.CreateWebResourceResponse(new MemoryStream(bytes, writable: false), 200, "OK",
                    $"Content-Type: {(thumb ? "image/png" : "application/octet-stream")}\r\n{cors}\r\nContent-Length: {bytes.Length.ToString(CultureInfo.InvariantCulture)}");
        }
        catch (Exception ex) when (ex is InvalidOperationException or COMException or ObjectDisposedException) { }
        finally
        {
            try { deferral.Complete(); }
            catch (Exception ex) when (ex is InvalidOperationException or COMException or ObjectDisposedException) { }
        }
    }

    private async Task<object> TemplateAsync(JsonElement message, int? id)
    {
        string? car = Text(message, "car");
        if (car is null || !IracingPaint.IsCarDir(car)) throw new InvalidOperationException("Pick the car in the Export tab first.");
        if (PaintTemplates.Url(car) is not { } url)
            return new { id, error = "There's no template to download for this car. Cars with locked paint can't be painted; for any other car, download it in iRacing: My Content → Car Manager → pick the car → Download Template." };
        string site = Path.Combine(Root, "app");
        string path = await PaintTemplates.GetAsync(url, Path.Combine(site, "templates"));
        string relative = string.Join('/', Path.GetRelativePath(site, path).Split(Path.DirectorySeparatorChar).Select(Uri.EscapeDataString));
        return new { id, url = relative, name = Path.GetFileName(path) };
    }

    private async Task<object> SaveAsync(JsonElement message, int? id)
    {
        string? car = Text(message, "car");
        var files = new List<(string Name, byte[] Bytes)>();
        if (message.TryGetProperty("files", out var list) && list.ValueKind == JsonValueKind.Array)
            foreach (var file in list.EnumerateArray())
                files.Add((Text(file, "name") ?? "", Convert.FromBase64String(Text(file, "data") ?? "")));
        if (files.Count == 0) throw new InvalidOperationException("There was nothing to save.");
        bool auto = message.TryGetProperty("auto", out var a) && a.ValueKind == JsonValueKind.True;
        await _saveGate.WaitAsync();
        try { return await SaveLockedAsync(car, files, id, auto); }
        finally { _saveGate.Release(); }
    }

    private readonly SemaphoreSlim _saveGate = new(1, 1);
    private CancellationTokenSource _renderStop = new();

    private async Task<object> SaveLockedAsync(string? car, List<(string Name, byte[] Bytes)> files, int? id, bool auto)
    {
        var written = _written ??= new WrittenPaints(Path.Combine(Folder, "written.json"));
        if (auto && await Task.Run(() => IracingPaint.NotOurs(car, files, written)) is { Count: > 0 } held)
            return new { id, held };
        _guard?.Saving();
        string folder;
        try { folder = await Task.Run(() => IracingPaint.Save(car, files, written, Path.Combine(Folder, "replaced"))); }
        catch
        {
            _guard?.SaveFailed();
            throw;
        }
        _guard?.Saved(folder, files);
        bool inSim = AppWatcher.IsRunningNow(SimRacing.Telemetry.TelemetryService.SimProcess);
        if (inSim) ReloadSoon();
        return new { id, folder, reloaded = inSim };
    }
    private void StartGuards()
    {
        if (_demo || _guard is not null) return;
        _guard = new PaintGuard();
        _guard.Replaced += files => Post(new { type = "replaced", files });
        CompanionApp.Hold(CompanionApp.TradingPaints, Consumer, true);
        string exe = _app.Plugins.Find(Plugins.PluginIds.SimRacing) is Plugins.BuiltIn.SimRacingPlugin { TradingPaints: { } tp } && tp.ExePath is { } path
            ? path : "Trading Paints.exe";
        _tradingPaints = AppWatcher.Normalize(exe);
        _app.Watcher.Started += OnProcessChanged;
        _app.Watcher.Stopped += OnProcessChanged;
        _app.Watcher.Acquire(Consumer, new[] { _tradingPaints });
    }

    private void StopGuards()
    {
        if (_guard is null) return;
        _guard.Dispose();
        _guard = null;
        _app.Watcher.Started -= OnProcessChanged;
        _app.Watcher.Stopped -= OnProcessChanged;
        _app.Watcher.Release(Consumer);
        _tradingPaints = null;
        CompanionApp.Hold(CompanionApp.TradingPaints, Consumer, false);
    }

    private void OnProcessChanged(string name)
    {
        if (name == _tradingPaints) PostTradingPaints();
    }

    private void PostTradingPaints()
    {
        if (_tradingPaints is null) return;
        Post(new { type = "tp", running = _app.Watcher.IsRunning(_tradingPaints) });
    }

    private void ReloadSoon()
    {
        if (_reload is null)
        {
            var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
            timer.Tick += (_, _) =>
            {
                timer.Stop();
                _ = Task.Run(IracingPaint.ReloadInSim);
            };
            _reload = timer;
        }
        _reload.Stop();
        _reload.Start();
    }
}
