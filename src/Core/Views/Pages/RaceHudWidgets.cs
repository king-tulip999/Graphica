using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Core.Config;
using Core.Controls;
using Core.Plugins;
using Core.Plugins.BuiltIn;
using Core.Services;
using Core.SimRacing.Hud;
using Core.SimRacing.Hud.Editors;
using Core.SimRacing.Hud.Widgets;
using Core.SimRacing.Telemetry;
using Core.Theme;
using Core.Views.HudSettings;

namespace Core.Views.Pages;

internal sealed partial class RaceHudWidgets
{
    internal static readonly string[] SessionKinds = { "Practice", "Qualify", "Race", "TimeTrial" };

    private readonly AppServices _app;
    private readonly IHudEditorHost _section;
    private readonly ContentControl _list = new() { Focusable = false };
    private readonly HudPainter _painter = new() { Items = new(), Regions = new(), Overflow = new() };
    private Image? _preview;
    private Canvas? _previewMarks;
    private Canvas? _previewHighlight;
    private float _previewScale = 1;
    private double _previewPixels = 1;
    private readonly TranslateTransform _previewNudge = new();
    private (string Key, string Id, Point From)? _press;
    private Point? _click;
    private bool _dragging;
    private Border? _previewWell;
    private TextBlock? _previewNote;
    private TextBlock? _previewTip;
    private FrameworkElement? _previewHidden;
    private FrameworkElement? _pickedCard;
    private string? _selected;
    private HudSettingContext? _context;
    private readonly List<(HudSetting Setting, FrameworkElement Row)> _rows = new();
    private string? _hoverSetting;

    public RaceHudWidgets(AppServices app, IHudEditorHost section)
    {
        _app = app;
        _section = section;
        Root = new Tile { Style = Ui.Res<Style>("Card"), Padding = new Thickness(15, 13, 15, 15), Margin = new Thickness(0, 0, 0, Ui.PanelSpacing), Child = _list };
        Root.Unloaded += (_, _) => ReleaseNative();
        Fill();
    }

    private string? _decodedWidget;
    private readonly HashSet<string> _decodedWidgets = new();

    private void StopPreview()
    {
        _previewTimer?.Stop();
        _previewPush?.Cancel();
        if (Host is { } host) host.PagePreviewHz = 0;
    }

    private void ReleaseNative()
    {
        StopPreview();
        _painter.ReleaseText();
        _picturePainter.ReleaseText();
        _probe.ReleaseText();
        _previewBitmap?.Dispose();
        _previewBitmap = null;
        _pictureBitmap?.Dispose();
        _pictureBitmap = null;
    }


    public FrameworkElement Root { get; }

    private RaceHudSettings S => _app.Config.SimRacing.Hud;
    private HudHost? Host => _app.Plugins.Find(PluginIds.SimRacing) is SimRacingPlugin { Hud: { } hud } ? hud : null;

    private HudLayout? Layout => S.Layout(_section.ShownLayout) ?? S.Layouts.FirstOrDefault();

    private bool Full(string kind) => Layout?.Widgets.Count(x => x.Kind == kind) >= SimRacing.Hud.Web.HudWebServer.MaxSlot;

    private int SlotOf(HudWidgetConfig w)
    {
        if (Layout?.Widgets is not { } all) return 1;
        int slot = 0;
        foreach (var other in all)
        {
            if (other.Kind != w.Kind) continue;
            slot++;
            if (ReferenceEquals(other, w)) return slot;
        }
        return 1;
    }

    private string NameOf(HudWidgetConfig w)
    {
        if (!string.IsNullOrWhiteSpace(w.Name)) return w.Name;
        return KindName(w);
    }

    private string KindName(HudWidgetConfig w)
    {
        string name = HudCatalog.Find(w.Kind)?.Name ?? w.Kind;
        if (Layout?.Widgets is not { } all) return name;
        int index = 0, count = 0;
        foreach (var other in all)
        {
            if (other.Kind != w.Kind) continue;
            if (ReferenceEquals(other, w)) index = count;
            count++;
        }
        return count > 1 && index > 0 ? $"{name} {index + 1}" : name;
    }

    private string? _filledFor;

    public void FollowLayout()
    {
        if (Layout?.Name == _filledFor) return;
        if (_selected is not null && Layout?.Widgets.Any(w => w.Id == _selected) == true)
        {
            Fill(keepRail: true);
            Host?.Pick(_selected);
            return;
        }
        _selected = null;
        Host?.Pick(null);
        Fill();
    }

    private void Changed()
    {
        _section.Changed();
        Host?.Pick(_selected);
    }

    public void SelectId(string? id)
    {
        if (id == _selected) return;
        _selected = id;
        Fill();
        _list.Dispatcher.BeginInvoke(ScrollToPicked, System.Windows.Threading.DispatcherPriority.ContextIdle);
    }

    internal void SetOption(string kind, string key, string? value)
    {
        if (Layout?.Widgets.FirstOrDefault(w => w.Kind == kind) is not { } w) return;
        if (value is null) w.Options.Remove(key); else w.Options[key] = value;
        _selected = null;
        Select(kind);
    }

    internal void ShowAll(string kind) => Open(kind, new PanelTarget(null, null, null));

    internal void Reveal(string kind, string settingId) => Open(kind, new PanelTarget(settingId, null, null));

    private void Open(string kind, PanelTarget target)
    {
        _selected = Layout?.Widgets.FirstOrDefault(w => w.Kind == kind)?.Id ?? _selected;
        _tab = target.SettingId is null ? null : _tab;
        _pendingTarget = target;
        Fill();
    }

    public void Select(string kind)
    {
        _selected = Layout?.Widgets.FirstOrDefault(w => w.Kind == kind)?.Id ?? _selected;
        Fill();
        _list.Dispatcher.BeginInvoke(ScrollToPicked, System.Windows.Threading.DispatcherPriority.ContextIdle);
    }

    internal void ShowLook(string kind, string? font)
    {
        if (Layout?.Widgets.FirstOrDefault(w => w.Kind == kind) is not { } w) return;
        _selected = w.Id;
        _tab = LookTab;
        Fill();
        _list.Dispatcher.BeginInvoke(ScrollToPicked, System.Windows.Threading.DispatcherPriority.ContextIdle);
    }

    internal void ShowInVr(string kind)
    {
        if (Layout?.Widgets.FirstOrDefault(w => w.Kind == kind) is not { } w) return;
        w.Vr = HudVrPlacement.Cockpit;
        if (w.VrWidth <= 0) PlaceInVr(w);
        _selected = w.Id;
        _tab = WhenTab;
        Fill();
        _list.Dispatcher.BeginInvoke(() => { if (PageOf(_pickedCard) is { } page) page.ScrollToEnd(); }, System.Windows.Threading.DispatcherPriority.ContextIdle);
    }

    private string? _addedForShot;

    internal void ShowWhenNeeded(string? kind)
    {
        if (kind is null)
        {
            if (_addedForShot is { } id) Layout?.Widgets.RemoveAll(x => x.Id == id);
            _addedForShot = null;
            _selected = null;
            Fill();
            return;
        }
        if (Layout is { } layout && layout.Widgets.All(x => x.Kind != kind) && HudCatalog.Find(kind) is { } def)
        {
            _addedForShot = HudWidgetConfig.NewId(kind);
            layout.Widgets.Add(new HudWidgetConfig { Id = _addedForShot, Kind = kind, W = def.W, H = def.H });
        }
        if (Layout?.Widgets.FirstOrDefault(x => x.Kind == kind) is not { } w) return;
        w.OnlyWhenNeeded = true;
        _selected = w.Id;
        _tab = WhenTab;
        Fill();
    }

    internal void ScrollPageBy(double dy)
    {
        if (PageOf(_pickedCard) is { } page) page.ScrollToVerticalOffset(page.VerticalOffset + dy);
    }

    private static ScrollViewer? PageOf(DependencyObject? d)
    {
        while (d is not null and not ScrollViewer) d = VisualTreeHelper.GetParent(d);
        return d as ScrollViewer;
    }

    private void ScrollToPicked()
    {
        if (_pickedCard is not { IsLoaded: true } card) return;
        if (PageOf(card) is not { } page) { card.BringIntoView(); return; }
        double top = card.TransformToVisual(page).Transform(new Point(0, 0)).Y;
        page.ScrollToVerticalOffset(page.VerticalOffset + top - 24);
    }

    private System.Windows.Threading.DispatcherTimer? _previewTimer;
    private long _heartbeat;
    private System.Drawing.Bitmap? _previewBitmap;
    private System.Windows.Media.Imaging.WriteableBitmap? _previewTarget;

    private HudWidgetConfig? Selected() => _selected is null ? null : Layout?.Widgets.FirstOrDefault(w => w.Id == _selected);

    public void Tick()
    {
        _heartbeat = Environment.TickCount64;
        if (_preview is null || Selected() is not { } w) return;
        int hz = Math.Clamp(w.UpdateHz > 0 ? w.UpdateHz : HudCatalog.Find(w.Kind) is { } def ? def.Hz(new HudOptions(def, w)) : 10, 1, PreviewHzCap);
        var interval = TimeSpan.FromMilliseconds(1000.0 / hz);
        if (Host is { } host) host.PagePreviewHz = hz;
        if (_previewTimer is null)
        {
            _previewTimer = new System.Windows.Threading.DispatcherTimer(System.Windows.Threading.DispatcherPriority.Render);
            _previewTimer.Tick += (_, _) => PreviewFrame();
        }
        if (_previewTimer.Interval != interval) _previewTimer.Interval = interval;
        if (!_previewTimer.IsEnabled) _previewTimer.Start();
    }

    private void PreviewFrame()
    {
        if (Environment.TickCount64 - _heartbeat > 800 || !Root.IsLoaded) { StopPreview(); return; }
        if (_dragging) return;
        if (_preview is null || Selected() is not { } w) return;
        _section.Preview.Advance(Host);
        DrawPreview(w);
    }

    private ScrollViewer? _railScroll;
    private string? _filledSelected;
    private Grid? _split;
    private StackPanel? _railList;

    private static void FillScreen(FrameworkElement split, FrameworkElement rail)
    {
        if (PageOf(split) is not { } page || page.Content is not UIElement content || !content.IsAncestorOf(split)) return;
        double top = split.TransformToVisual(content).Transform(new Point(0, 0)).Y;
        double room = Math.Floor(page.ViewportHeight - top - Ui.PanelSpacing * 2);
        if (room > 0) split.MinHeight = Math.Max(room, RailMinHeight);
        var shift = rail.RenderTransform as TranslateTransform ?? new TranslateTransform();
        rail.RenderTransform = shift;
        void Stick()
        {
            if (!split.IsLoaded || split.ActualHeight <= 0 || !page.IsAncestorOf(split)) return;
            double pad = Ui.PanelSpacing;
            double splitTop = split.TransformToVisual(page).Transform(new Point(0, 0)).Y;
            double railTop = Math.Max(splitTop, pad);
            double height = Math.Min(Math.Max(page.ViewportHeight - pad - railTop, RailMinHeight), split.ActualHeight);
            double y = Math.Min(railTop - splitTop, split.ActualHeight - height);
            if (Math.Abs(rail.MaxHeight - height) > 0.5) rail.MaxHeight = height;
            if (Math.Abs(shift.Y - y) > 0.5) shift.Y = Math.Max(0, y);
        }
        ScrollChangedEventHandler scrolled = (_, _) => Stick();
        SizeChangedEventHandler sized = (_, _) => Stick();
        page.ScrollChanged += scrolled;
        split.SizeChanged += sized;
        split.Unloaded += (_, _) => { page.ScrollChanged -= scrolled; split.SizeChanged -= sized; };
        Stick();
    }

    internal void ClickRail(string kind)
    {
        if (Layout?.Widgets.FirstOrDefault(w => w.Kind == kind) is not { } w || _railList is null) return;
        string name = NameOf(w);
        static IEnumerable<FrameworkElement> All(DependencyObject d)
        {
            foreach (var c in LogicalTreeHelper.GetChildren(d).OfType<DependencyObject>())
            {
                if (c is FrameworkElement f) yield return f;
                foreach (var x in All(c)) yield return x;
            }
        }
        var row = All(_railList).FirstOrDefault(r => r is Border && System.Windows.Automation.AutomationProperties.GetName(r) == name);
        row?.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = UIElement.MouseLeftButtonUpEvent });
    }

    internal static void KeepScroll(DependencyObject inPage)
    {
        if (PageOf(inPage) is not { VerticalOffset: > 0 } page) return;
        double offset = page.VerticalOffset;
        void Put() { if (page.VerticalOffset != offset) page.ScrollToVerticalOffset(offset); }
        page.Dispatcher.BeginInvoke(Put, System.Windows.Threading.DispatcherPriority.Loaded);
        page.Dispatcher.BeginInvoke(Put, System.Windows.Threading.DispatcherPriority.ContextIdle);
    }

    private void Fill(bool keepRail = false)
    {
        bool same = _selected == _filledSelected;
        if (same) KeepScroll(_list);
        double railOffset = _railScroll?.VerticalOffset ?? 0;
        CloseMenu();
        _preview = null;
        _previewWell = null;
        _well = null;
        _tabBody = null;
        _settings = null;
        _pin = (null, null);
        _laidSize = default;
        _previewHidden = null;
        _previewHighlight = null;
        _pickedCard = null;
        _context = null;
        _rows.Clear();
        var layout = Layout;
        _filledFor = layout?.Name;
        var widgets = layout?.Widgets ?? new List<HudWidgetConfig>();
        if (_selected is null || widgets.All(x => x.Id != _selected)) _selected = widgets.FirstOrDefault()?.Id;
        _filledSelected = _selected;

        var body = new StackPanel { VerticalAlignment = VerticalAlignment.Top };
        var picked = widgets.FirstOrDefault(x => x.Id == _selected);
        var bar = WidgetBar(widgets, picked);
        _pickedCard = bar;
        var pickedDef = picked is null ? null : HudCatalog.Find(picked.Kind);
        if (pickedDef is null) body.Children.Add(bar);
        Grid split;
        if (keepRail && _split is { } kept && _railList is not null && ReferenceEquals(_list.Content, kept) && kept.Children.Count == 2)
        {
            split = kept;
            split.Children.RemoveAt(1);
            _railList.Children.Clear();
            foreach (var w in widgets) _railList.Children.Add(RailRow(w));
            Grid.SetColumn(body, 1);
            split.Children.Add(body);
        }
        else
        {
            split = new Grid();
            split.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            split.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            var rail = WidgetRail(widgets);
            split.Children.Add(rail);
            split.SizeChanged += (_, e) =>
            {
                bool narrow = e.NewSize.Width < RailAutoFoldWidth;
                if (narrow == _railNarrow) return;
                _railNarrow = narrow;
                _list.Dispatcher.BeginInvoke(() => Fill(), System.Windows.Threading.DispatcherPriority.Background);
            };
            Grid.SetColumn(body, 1);
            split.Children.Add(body);
            rail.VerticalAlignment = VerticalAlignment.Top;
            split.Loaded += (_, _) => FillScreen(split, rail);
            _split = split;
        }
        if (picked is null)
            body.Children.Add(new TextBlock { Text = "No widgets in this layout yet: add one.", Style = Ui.Res<Style>("Caption"), TextWrapping = TextWrapping.Wrap });
        else
        {
            var def = HudCatalog.Find(picked.Kind);
            if (def is null) body.Children.Add(TitleCard(NameOf(picked), "This widget was made by a newer version of Velocita. It's kept, but not drawn.", null));
            if (def is not null) body.Children.Add(Editor(picked, def, bar));
        }
        if (!ReferenceEquals(_list.Content, split))
        {
            _list.Content = split;
            if (_railScroll is { } rail2 && railOffset > 0)
                rail2.Dispatcher.BeginInvoke(() => rail2.ScrollToVerticalOffset(railOffset), System.Windows.Threading.DispatcherPriority.Loaded);
        }
        RiseIn(body);
        if (_preview is not null && Selected() is { } shown2)
        {
            if (_previewWell is { ActualWidth: > 40 }) DrawPreview(shown2);
            ShowPreviewHidden(shown2);
        }
        if (_pendingTarget is { } target && _tabBody is not null)
            _list.Dispatcher.BeginInvoke(() => OpenPanel(target), System.Windows.Threading.DispatcherPriority.Loaded);
        _pendingTarget = null;
    }

    private PanelTarget? _pendingTarget;

    private const int PreviewHzCap = 30;
    private const string LookTab = StyleTab, WhenTab = "Visibility", PlacementTab = "Placement";

    private const double ComboWidth = 194;

    private List<(string Tab, string Title, Func<List<FrameworkElement>> Rows)> CommonGroups(HudWidgetConfig w, HudWidgetDef def)
    {
        var groups = new List<(string Tab, string Title, Func<List<FrameworkElement>> Rows)>();
        AddStyleGroups(groups, w);
        groups.Add((WhenTab, "Visibility", () => WhenRows(w, def)));
        groups.Add((WhenTab, "Focus keybind", () => FocusRows(w)));
        groups.Add((WhenTab, "Refresh rate", () => LookRows(w, def)));
        groups.Add((WhenTab, "VR", () => VrRows(w)));
        groups.Add(("Style", "Motion", () => MotionRows(w)));
        groups.Add(("Style", "Dim when idle", () => IdleRows(w)));
        groups.Add(("Style", "Color rules", () => RuleRows(w)));
        if (HasUnits(def)) groups.Add(("Style", "Units", () => UnitRows(w, def)));
        if (AppIdentity.SimHub) return groups;
        groups.Add((PlacementTab, "Placement", () => PlaceRows(w)));
        groups.Add((PlacementTab, "Move together", () => ScreenGroupRows(w)));
        groups.Add((PlacementTab, "Browser source", () => BrowserSourceRows(w)));
        return groups;
    }

    private List<FrameworkElement> WhenRows(HudWidgetConfig w, HudWidgetDef def)
    {
        var when = new List<FrameworkElement>();
        FrameworkElement? peekRow = null, plainRow = null;
        if (def.HideWhenEmpty is { } hideByDefault && !def.HideAlways)
        {
            FrameworkElement? stayRow = null;
            if (def.NeededStay is { } stayKey && def.Option(stayKey) is { } stay)
            {
                int seconds = new HudOptions(def, w).Int(stayKey);
                stayRow = SettingRows.Row(stay.Label, null, true, Ui.SliderWithValue(stay.Min, stay.Max, seconds, v => $"{v:0} {Units.S}", v =>
                {
                    w.Options[stayKey] = ((int)v).ToString(System.Globalization.CultureInfo.InvariantCulture);
                    Changed();
                }, ComboWidth - 42, 5));
                stayRow.Visibility = w.OnlyWhenNeeded ?? hideByDefault ? Visibility.Visible : Visibility.Collapsed;
            }
            when.Add(SettingRows.Row("Only when needed", def.Needed, true,
                Ui.Switch(w.OnlyWhenNeeded ?? hideByDefault, v =>
                {
                    w.OnlyWhenNeeded = v;
                    if (stayRow is not null) stayRow.Visibility = v ? Visibility.Visible : Visibility.Collapsed;
                    if (peekRow is not null) peekRow.Visibility = v ? Visibility.Visible : Visibility.Collapsed;
                    if (plainRow is not null) plainRow.Visibility = v ? Visibility.Collapsed : Visibility.Visible;
                    Changed();
                })));
            if (stayRow is not null && Layout is { } peekOwner)
            {
                bool on = w.OnlyWhenNeeded ?? hideByDefault;
                var peekBox = KeybindBox(peekOwner, w);
                var plainBox = KeybindBox(peekOwner, w);
                peekBox.HotkeyChanged += _ => plainBox.SetHotkey(w.Hotkey);
                plainBox.HotkeyChanged += _ => peekBox.SetHotkey(w.Hotkey);
                peekRow = SettingRows.Row("Show / hide keybind", $"Toggles this widget. While Only when needed has it hidden, shows it for the stay time (at least {HudHost.MinPeekSeconds} {Units.S}).", true, peekBox);
                plainRow = SettingRows.Row("Show / hide keybind", "Toggles this widget on and off.", true, plainBox);
                peekRow.Visibility = on ? Visibility.Visible : Visibility.Collapsed;
                plainRow.Visibility = on ? Visibility.Collapsed : Visibility.Visible;
                when.Add(stayRow);
                when.Add(peekRow);
            }
        }
        when.Add(SettingRows.Row("Only in the car", "Hidden in the garage and while you're out of the car. Only matters when Show the widgets in Overlay settings isn't In the car.", true, Ui.Switch(w.OnlyOnTrack, v => { w.OnlyOnTrack = v; Changed(); })));
        when.Add(SettingRows.Row("Hide in replays", null, true, Ui.Switch(w.HideInReplay, v => { w.HideInReplay = v; Changed(); })));
        if (plainRow is not null) when.Add(plainRow);
        else if (Layout is { } owner) when.Add(SettingRows.Row("Show / hide keybind", "Toggles this widget on and off.", true, KeybindBox(owner, w)));
        return when;
    }

    private List<FrameworkElement> LookRows(HudWidgetConfig w, HudWidgetDef def)
    {
        var look = new List<FrameworkElement>();
        var rates = new[] { 0, 1, 2, 5, 10, 15, 20, 30, 60 }.Select(r => new Choice(r.ToString(), r == 0 ? def.MovingHz > 0 ? $"Default ({def.DefaultHz} per second, {def.MovingHz} while it moves)" : $"Default ({def.DefaultHz} per second)" : $"{r} per second"));
        look.Add(SettingRows.Row("Refresh rate", null, true, Ui.Combo(rates, w.UpdateHz.ToString(), c => { w.UpdateHz = int.Parse(c.Id!); Changed(); }, ComboWidth)));
        return look;
    }

    private List<FrameworkElement> PlaceRows(HudWidgetConfig w)
    {
        var place = new List<FrameworkElement>();
        var monitors = HudHost.MonitorChoices().Select(m => new Choice(m.Id, m.Label)).ToList();
        place.Add(SettingRows.Row("Monitor", null, true, Ui.Combo(monitors, w.Monitor, c => { w.Monitor = c.Id!; Changed(); }, ComboWidth)));
        place.Add(SettingRows.Row("Locked", "Can't be dragged while positioning widgets.", true, Ui.Switch(w.Locked, v => { w.Locked = v; Changed(); })));
        var scaleText = new TextBlock { Text = $"{w.Scale * 100:0}%", Style = Ui.Res<Style>("Body"), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 10, 0) };
        var resetScale = Ui.LabeledButton("I.Undo", "Reset to 100%", () =>
        {
            Host?.RecordUndo();
            w.Scale = 1;
            Changed();
            Fill();
        }, "GhostButton");
        resetScale.Visibility = Math.Abs(w.Scale - 1) > 0.001 ? Visibility.Visible : Visibility.Collapsed;
        place.Add(SettingRows.Row("Scale", "Drag the widget's corner while positioning widgets to scale it.", true,
            new StackPanel { Orientation = Orientation.Horizontal, Children = { scaleText, resetScale } }));
        var heightText = new TextBlock { Text = w.ScreenHeight > 0 ? $"{w.ScreenHeight:0} px" : "Auto", Style = Ui.Res<Style>("Body"), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 10, 0) };
        var resetHeight = Ui.LabeledButton("I.Undo", "Reset to auto", () =>
        {
            Host?.RecordUndo();
            w.ScreenHeight = 0;
            Changed();
            Fill();
        }, "GhostButton");
        resetHeight.Visibility = w.ScreenHeight > 0 ? Visibility.Visible : Visibility.Collapsed;
        place.Add(SettingRows.Row("Height", "Drag the widget's bottom edge while positioning widgets. Auto fits the content; taller shows more rows where the widget has them.", true,
            new StackPanel { Orientation = Orientation.Horizontal, Children = { heightText, resetHeight } }));
        var home = Ui.LabeledButton("I.Target", "Bring back to the middle", () =>
        {
            Host?.RecordUndo();
            w.Monitor = "primary";
            w.Anchor = HudAnchor.Center;
            w.X = 0;
            w.Y = 0;
            w.Clamp();
            Changed();
            Fill();
        }, "GhostButton");
        home.ToolTip = "Puts this widget in the middle of the main display, e.g. when it's off screen or behind something";
        home.HorizontalAlignment = HorizontalAlignment.Left;
        home.Margin = new Thickness(0, 4, 0, 4);
        place.Add(home);
        return place;
    }

    private void PlaceInVr(HudWidgetConfig w)
    {
        if (Host is { } host) { host.PlaceInVr(w); return; }
        var monitor = HudGeometry.MonitorFor(w.Monitor, HudHost.ReadMonitors());
        SimRacing.Hud.Vr.VrPlacement.PlaceFromScreen(w, HudGeometry.Place(w, monitor), monitor.Bounds);
    }

    private List<FrameworkElement> VrRows(HudWidgetConfig w)
    {
        var rows = new List<FrameworkElement>();
        var modes = new[]
        {
            new Choice(nameof(HudVrPlacement.Off), "Off"),
            new Choice(nameof(HudVrPlacement.Cockpit), "Fixed in the cockpit"),
            new Choice(nameof(HudVrPlacement.Head), "Follows your head"),
        };
        rows.Add(SettingRows.Row("Show in VR", null, true, Ui.Combo(modes, w.Vr.ToString(), c =>
        {
            w.Vr = Enum.Parse<HudVrPlacement>(c.Id!);
            if (w.Vr != HudVrPlacement.Off && w.VrWidth <= 0) PlaceInVr(w);
            bool switchedOn = w.Vr != HudVrPlacement.Off && !S.VrOverlays;
            if (switchedOn) S.VrOverlays = true;
            Changed();
            if (switchedOn)
            {
                Host?.SyncVr();
                _app.Hotkeys.RegisterAll();
                _app.Notify("VR widgets turned on", AppIdentity.SimHub
                    ? "They were off in VR settings. Keep them on in only one of Velocita and Velocita for SimHub."
                    : "They were off in VR settings.", NoticeKind.Success);
            }
            _list.Dispatcher.BeginInvoke(() => Fill(), System.Windows.Threading.DispatcherPriority.Background);
        }, ComboWidth)));
        if (w.Vr == HudVrPlacement.Off) return rows;
        if (!S.VrOverlays)
        {
            var off = Ui.LabeledButton("I.Settings", "VR settings", () => _section.ShowSettings(RaceHudSection.VrAnchor), "GhostButton");
            off.HorizontalAlignment = HorizontalAlignment.Left;
            off.Margin = new Thickness(0, 2, 0, 4);
            rows.Add(new TextBlock { TextWrapping = TextWrapping.Wrap, Text = "VR widgets are off in VR settings, so this widget won't show in the headset.", Style = Ui.Res<Style>("Caption"), Margin = new Thickness(0, 0, 0, 4) });
            rows.Add(off);
        }
        FrameworkElement Slider(string label, string? help, double min, double max, double metres, Action<double> set) =>
            SettingRows.Row(label, help, true, Ui.SliderWithValue(min, max, Math.Round(metres * 100), v => $"{v:0} {Units.Cm}", v => { set(v / 100); Changed(); }, ComboWidth - 42, 1));
        double reach = HudWidgetConfig.VrReach * 100;
        var placed = Layout?.Widgets.Where(o => o.Enabled) ?? Enumerable.Empty<HudWidgetConfig>();
        void Move(double dx, double dy, double dDistance)
        {
            double x = w.VrX, y = w.VrY, d = w.VrDistance;
            w.VrX += dx;
            w.VrY += dy;
            w.VrDistance += dDistance;
            w.Clamp();
            SimRacing.Hud.Vr.VrGroups.Shift(w, placed, w.VrX - x, w.VrY - y, w.VrDistance - d);
        }
        void Turn(double turn, double tilt)
        {
            double oldTurn = w.VrTurn, oldTilt = w.VrTilt;
            w.VrTurn = turn;
            w.VrTilt = tilt;
            w.Clamp();
            SimRacing.Hud.Vr.VrGroups.Rotate(w, placed, oldTurn, oldTilt);
        }
        var groups = Enumerable.Range(0, SimRacing.Hud.Vr.VrGroups.Count + 1).Select(g => new Choice(g.ToString(), g == 0 ? "None" : "Group " + SimRacing.Hud.Vr.VrGroups.Name(g))).ToList();
        rows.Add(SettingRows.Row("Group", "Widgets in the same group move and turn together, and Face my head turns them into one flat panel.", true,
            Ui.Combo(groups, w.VrGroup.ToString(), c => { w.VrGroup = int.Parse(c.Id!); Changed(); }, ComboWidth)));
        rows.Add(Slider("Sideways", "Right of your head is positive.", -reach, reach, w.VrX, v => Move(v - w.VrX, 0, 0)));
        rows.Add(Slider("Up / down", "Above your eyes is positive.", -reach, reach, w.VrY, v => Move(0, v - w.VrY, 0)));
        rows.Add(Slider("Distance", null, HudWidgetConfig.MinVrDistance * 100, HudWidgetConfig.MaxVrDistance * 100, w.VrDistance, v => Move(0, 0, v - w.VrDistance)));
        rows.Add(Slider("Width", null, HudWidgetConfig.MinVrWidth * 100, HudWidgetConfig.MaxVrWidth * 100, w.VrWidth, v => w.VrWidth = v));
        rows.Add(SettingRows.Row("Height", "Auto fits the content. Taller shows more rows where the widget has them.", true,
            Ui.SliderWithValue(0, HudWidgetConfig.MaxVrHeight * 100, Math.Round(w.VrHeight * 100), v => v <= 0 ? "Auto" : $"{v:0} {Units.Cm}", v =>
            {
                w.VrHeight = v <= 0 ? 0 : v / 100;
                w.Clamp();
                Changed();
            }, ComboWidth - 42, 1)));
        FrameworkElement Angle(string label, string help, double degrees, Action<double> set) =>
            SettingRows.Row(label, help, true, Ui.SliderWithValue(-HudWidgetConfig.MaxVrAngle, HudWidgetConfig.MaxVrAngle, Math.Round(degrees), v => $"{v:0}°", v => { set(v); Changed(); }, ComboWidth - 42, 1));
        rows.Add(Angle("Turn", "Positive turns the face to the right.", w.VrTurn, v => Turn(v, w.VrTilt)));
        rows.Add(Angle("Tilt", "Positive tilts the face up.", w.VrTilt, v => Turn(w.VrTurn, v)));
        Button Center(string label, bool below, string tip)
        {
            var b = Ui.LabeledButton("I.Target", label, () =>
            {
                if (w.VrWidth <= 0) PlaceInVr(w);
                SimRacing.Hud.Vr.VrPlacement.Center(w, below);
                Changed();
                Fill();
            }, "GhostButton");
            b.ToolTip = tip + " Its size and distance stay the same";
            return b;
        }
        var placeButtons = new System.Windows.Controls.Primitives.UniformGrid { Columns = 2, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 4, -Ui.ButtonGap, 0) };
        void AddPlaceButton(Button b)
        {
            b.Margin = new Thickness(0, 0, Ui.ButtonGap, Ui.ButtonGap);
            b.HorizontalAlignment = HorizontalAlignment.Stretch;
            placeButtons.Children.Add(b);
        }
        AddPlaceButton(Center("Center at eye level", false, "Straight ahead in your line of sight, facing you."));
        AddPlaceButton(Center("Center below eye level", true, "Straight ahead, a little below your eyes so it sits over the dash, facing you."));
        var face = Ui.LabeledButton("I.Rotate", "Face my head", () =>
        {
            if (!SimRacing.Hud.Vr.VrGroups.FaceTogether(w, placed))
                (w.VrTurn, w.VrTilt) = SimRacing.Hud.Vr.VrPlacement.FacingHead(w.VrX, w.VrY, w.VrDistance);
            Changed();
            Fill();
        }, "GhostButton");
        face.ToolTip = w.VrGroup > 0
            ? "Turns its whole group to face your head as one flat panel"
            : "Turns and tilts it to point straight at your head from where it sits";
        AddPlaceButton(face);
        if (w.Vr == HudVrPlacement.Cockpit)
        {
            var recenter = Ui.LabeledButton("I.Target", "Recenter VR widgets", () => Host?.RecenterVr(), "GhostButton");
            recenter.ToolTip = "Puts every cockpit widget back in front of where your head is now"
                + (string.IsNullOrWhiteSpace(S.VrRecenterHotkey) || AppIdentity.SimHub ? "" : $" ({Core.Hotkeys.Hotkey.Display(S.VrRecenterHotkey)})");
            AddPlaceButton(recenter);
        }
        rows.Add(placeButtons);
        rows.Add(SettingRows.Row("Curve around your head", "In OpenXR games only where the headset supports curved panels.", true, Ui.Switch(w.VrCurve, v => { w.VrCurve = v; Changed(); })));
        if (!AppIdentity.SimHub)
            rows.Add(SettingRows.Row("Hide on the monitor", "Still shown while positioning widgets.", true, Ui.Switch(w.VrOnly, v => { w.VrOnly = v; Changed(); })));
        return rows;
    }

    private List<FrameworkElement> BrowserSourceRows(HudWidgetConfig w)
    {
        var url = TextFit.TipWhenTrimmed(new TextBlock { Style = Ui.Res<Style>("Body"), TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 10, 0) });
        var copy = Ui.LabeledButton("I.Copy", "Copy URL", () =>
        {
            if (Host?.WebPort is not { } live) return;
            string link = SimRacing.Hud.Web.HudWebServer.Url(live, w.Kind, SlotOf(w));
            try
            {
                Clipboard.SetText(link);
                _app.Notify("URL copied", link, NoticeKind.Success);
            }
            catch (System.Runtime.InteropServices.ExternalException) { }
        });
        ToolTipService.SetShowOnDisabled(copy, true);
        DockPanel.SetDock(copy, Dock.Right);
        var urlRow = new DockPanel { LastChildFill = true, Margin = new Thickness(0, 4, 0, 4), Children = { copy, url } };
        bool running = Host?.WebPort is not null;
        url.Text = SimRacing.Hud.Web.HudWebServer.Url(Host?.WebPort ?? S.WebPort, w.Kind, SlotOf(w));
        url.SetResourceReference(TextBlock.ForegroundProperty, running ? "Heading" : "TextFaint");
        copy.IsEnabled = running;
        copy.ToolTip = running ? "This widget as a web page on this PC only, for a wheel screen or streaming software. It follows these options and stays blank outside a session."
            : S.WebOverlays ? "Not running: see Overlay settings" : "Off: turn on Browser sources in Overlay settings";
        var rows = new List<FrameworkElement> { urlRow };
        if (!running)
        {
            var off = Ui.LabeledButton("I.Settings", "Overlay settings", () => _section.ShowSettings(RaceHudSection.WebAnchor), "GhostButton");
            off.HorizontalAlignment = HorizontalAlignment.Left;
            off.Margin = new Thickness(0, 2, 0, 4);
            rows.Add(new TextBlock { Text = S.WebOverlays ? "Not running." : "Browser sources are off.", Style = Ui.Res<Style>("Caption"), Margin = new Thickness(0, 0, 0, 4) });
            rows.Add(off);
        }
        return rows;
    }

    private HotkeyBox KeybindBox(HudLayout layout, HudWidgetConfig w)
    {
        var box = new HotkeyBox { Width = ComboWidth, ToolTip = AppIdentity.SimHub ? "Shows or hides this widget in the headset. A key or a wheel button" : "Works in any program" };
        box.SetHotkey(w.Hotkey);
        box.HotkeyChanged += hk =>
        {
            if (_app.Hotkeys.Clash(hk, SimRacingPlugin.WidgetHotkeyId(layout, w)) is { } clash)
            {
                _app.Notify("Keybind not changed", clash, NoticeKind.Warning, important: true);
                box.SetHotkey(w.Hotkey);
                return;
            }
            w.Hotkey = string.IsNullOrWhiteSpace(hk) ? null : hk;
            _app.Save();
            _app.Hotkeys.RegisterAll();
        };
        return box;
    }

    private FrameworkElement ActionsRow(HudWidgetConfig w)
    {
        var actions = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        var dup = Ui.IconButton("I.Copy", "Duplicate", () =>
        {
            var copy = w.Copy();
            copy.Id = HudWidgetConfig.NewId(w.Kind);
            copy.Y += 24;
            Layout!.Widgets.Add(copy);
            _selected = copy.Id;
            Changed();
            Fill();
        });
        dup.Margin = Ui.AfterButton;
        if (AppIdentity.SimHub && Full(w.Kind))
        {
            dup.IsEnabled = false;
            dup.ToolTip = $"SimHub takes up to {SimRacing.Hud.Web.HudWebServer.MaxSlot} of each widget";
            ToolTipService.SetShowOnDisabled(dup, true);
        }
        var rename = Ui.IconButton("I.Pencil", "Rename", () => { });
        rename.Click += (_, _) => Rename(rename, w);
        rename.Margin = Ui.AfterButton;
        actions.Children.Add(rename);
        actions.Children.Add(dup);
        var reset = Ui.IconButton("I.Undo", "Reset to defaults", () =>
        {
            var before = new Dictionary<string, string>(w.Options, StringComparer.OrdinalIgnoreCase);
            w.Options.Clear();
            Changed();
            Fill();
            _app.Notify("Options reset", "This widget's display options are back to their defaults.", NoticeKind.Success, action: new NoticeAction("Undo", () =>
            {
                w.Options = before;
                Changed();
                Fill();
            }));
        });
        reset.ToolTip = "Puts this widget's display options back as they were when it was added (place and size stay)";
        reset.Margin = Ui.AfterButton;
        actions.Children.Add(reset);
        var shown = Ui.IconButton(w.Enabled ? "I.Eye" : "I.EyeOff", w.Enabled ? "Shown in game (click to hide)" : "Hidden in game (click to show)", () =>
        {
            w.Enabled = !w.Enabled;
            Changed();
            Fill();
        });
        shown.Margin = Ui.AfterButton;
        if (!w.Enabled) shown.Opacity = 0.45;
        actions.Children.Add(shown);
        actions.Children.Add(RemoveButton(w));
        var tray = new Border { Child = actions, Padding = new Thickness(6), BorderThickness = Hairline.Edges(), CornerRadius = ThemeManager.Round(10), VerticalAlignment = VerticalAlignment.Center };
        tray.SetResourceReference(Border.BackgroundProperty, "TileRaised");
        tray.SetResourceReference(Border.BorderBrushProperty, "LineStrong");
        return tray;
    }

    private FrameworkElement WidgetBar(List<HudWidgetConfig> widgets, HudWidgetConfig? picked)
    {
        var def = picked is null ? null : HudCatalog.Find(picked.Kind);
        var name = TextFit.TipWhenTrimmed(new TextBlock
        {
            Text = picked is null ? "No widgets" : NameOf(picked), Style = Ui.Res<Style>("H2"), TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center,
            MaxWidth = WidgetPickWidth,
        });
        var row = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Children = { name } };
        if (picked is not null)
        {
            var w = picked;
            string about = string.Join("\n\n", new[] { def?.Description, def?.Limits }.OfType<string>());
            if (about.Length > 0)
            {
                var tip = HelpTip.For(about, NameOf(w));
                tip.VerticalAlignment = VerticalAlignment.Center;
                tip.Margin = new Thickness(Ui.ButtonGap, 0, 0, 4);
                row.Children.Add(tip);
            }
        }
        var bar = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, Ui.PanelSpacing), MinHeight = 30 };
        if (picked is not null)
        {
            var actions = ActionsRow(picked);
            actions.Margin = new Thickness(0, 0, Ui.GroupGap, 0);
            bar.Children.Add(actions);
        }
        bar.Children.Add(row);
        return bar;
    }

    private const double WidgetPickWidth = 260;

    internal static List<T> DownColumns<T>(IReadOnlyList<T> items, int columns)
    {
        int rows = (items.Count + columns - 1) / columns;
        var ordered = new List<T>(items.Count);
        for (int row = 0; row < rows; row++)
            for (int column = 0; column < columns; column++)
                if (column * rows + row < items.Count) ordered.Add(items[column * rows + row]);
        return ordered;
    }

    private const double RailWidth = 196, RailFoldedWidth = 36, RailRowHeight = 30, RailAutoFoldWidth = 880, RailMinHeight = 360;
    private static bool _railFolded;
    private bool _railNarrow;

    private FrameworkElement WidgetRail(List<HudWidgetConfig> widgets)
    {
        var tile = new Tile { Style = Ui.Res<Style>("Inset"), Padding = new Thickness(0, 0, 0, 6), Margin = new Thickness(0, 0, Ui.PanelSpacing, 0), VerticalAlignment = VerticalAlignment.Stretch };
        System.Windows.Automation.AutomationProperties.SetName(tile, "Widgets");
        var fold = Ui.IconButton(_railFolded ? "I.SidebarOpen" : "I.SidebarClose", _railFolded ? "Show the widget list" : "Hide the widget list", () =>
        {
            _railFolded = !_railFolded;
            Fill();
        }, "QuietIconButton");
        fold.VerticalAlignment = VerticalAlignment.Center;
        if (_railFolded || _railNarrow)
        {
            tile.Width = RailFoldedWidth;
            fold.HorizontalAlignment = HorizontalAlignment.Center;
            fold.Margin = new Thickness(0, 6, 0, 0);
            if (_railNarrow) fold.Visibility = Visibility.Collapsed;
            var pickButton = Ui.IconButton("I.Layers", "Pick a widget", () => { }, "QuietIconButton");
            pickButton.HorizontalAlignment = HorizontalAlignment.Center;
            pickButton.Margin = new Thickness(0, 6, 0, 0);
            pickButton.Click += (_, _) => PickMenu(pickButton, widgets);
            var add = Ui.IconButton("I.Plus", "Add widget", () => { }, "QuietIconButton");
            add.HorizontalAlignment = HorizontalAlignment.Center;
            add.Margin = new Thickness(0, 4, 0, 0);
            add.Click += (_, _) => AddMenu();
            tile.Child = new StackPanel { Children = { TelemetryCard(true), fold, pickButton, add } };
            return tile;
        }
        tile.Width = RailWidth;
        var head = new DockPanel { LastChildFill = true, Margin = new Thickness(12, 6, 4, 4) };
        DockPanel.SetDock(fold, Dock.Right);
        head.Children.Add(fold);
        int shown = widgets.Count(w => w.Enabled);
        var title = new TextBlock { Text = "Widgets", Style = Ui.Res<Style>("Eyebrow"), VerticalAlignment = VerticalAlignment.Center };
        var count = new TextBlock { Text = $"{shown} / {widgets.Count}", Style = Ui.Res<Style>("Caption"), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 0, 0), ToolTip = "Shown in game / in this layout" };
        System.Windows.Documents.Typography.SetNumeralAlignment(count, FontNumeralAlignment.Tabular);
        head.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Children = { title, count } });
        var list = new StackPanel();
        _railList = list;
        foreach (var w in widgets) list.Children.Add(RailRow(w));
        if (widgets.Count == 0)
            list.Children.Add(new TextBlock { Text = "No widgets yet.", Style = Ui.Res<Style>("Caption"), Margin = new Thickness(12, 4, 12, 4) });
        var addButton = Ui.LabeledButton("I.Plus", "Add widget", () => { }, "PrimaryButton");
        addButton.Margin = new Thickness(8, 6, 8, 0);
        addButton.HorizontalAlignment = HorizontalAlignment.Stretch;
        addButton.HorizontalContentAlignment = HorizontalAlignment.Center;
        addButton.Click += (_, _) => AddMenu();
        _addButton = addButton;
        var body = new DockPanel { LastChildFill = true };
        DockPanel.SetDock(head, Dock.Top);
        addButton.Margin = new Thickness(8, 0, 8, 6);
        DockPanel.SetDock(addButton, Dock.Top);
        var live = TelemetryCard(false);
        DockPanel.SetDock(live, Dock.Top);
        body.Children.Add(live);
        body.Children.Add(head);
        body.Children.Add(addButton);
        _railScroll = new ScrollViewer { Content = list, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false, VerticalAlignment = VerticalAlignment.Top };
        body.Children.Add(_railScroll);
        tile.Child = body;
        return tile;
    }

    private System.Windows.Shapes.Ellipse? _liveDot;
    private TextBlock? _liveText, _liveWhere, _liveWhereLabel;

    private static TextBlock TileLabel(string text)
    {
        var label = new TextBlock { Text = TextCase.Capitals(text), FontSize = 11 };
        label.SetResourceReference(TextBlock.ForegroundProperty, "TextFaint");
        return label;
    }
    private FrameworkElement? _liveCard;
    private (string Text, string Brush, string Where) _liveShown;

    private FrameworkElement TelemetryCard(bool folded)
    {
        _liveDot = new System.Windows.Shapes.Ellipse { Width = 8, Height = 8, VerticalAlignment = VerticalAlignment.Center };
        _liveText = null;
        _liveWhere = null;
        _liveWhereLabel = null;
        _liveShown = default;
        FrameworkElement card;
        if (folded)
        {
            _liveDot.HorizontalAlignment = HorizontalAlignment.Center;
            _liveDot.Margin = new Thickness(0, 10, 0, 4);
            card = _liveDot;
        }
        else
        {
            _liveText = new TextBlock { FontSize = 15, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center };
            _liveWhere = TextFit.TipWhenTrimmed(new TextBlock { Style = Ui.Res<Style>("Caption"), TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 2, 0, 0) });
            _liveDot.Visibility = Visibility.Collapsed;
            _liveWhereLabel = TileLabel("Session · track");
            _liveWhereLabel.Margin = new Thickness(0, 8, 0, 0);
            var state = new Grid { Margin = new Thickness(0, 2, 0, 0), Children = { _liveDot, _liveText } };
            var lines = new StackPanel { Children = { TileLabel("iRacing"), state, _liveWhereLabel, _liveWhere } };
            var frame = Hairline.Frame(new Border { Padding = new Thickness(12, 9, 12, 9), Margin = new Thickness(0, 0, 0, 2), Child = lines }, Sides.Bottom);
            frame.SetResourceReference(Border.BorderBrushProperty, "Line");
            card = frame;
        }
        System.Windows.Automation.AutomationProperties.SetName(card, "iRacing telemetry");
        _liveCard = card;
        SyncTelemetry();
        return card;
    }

    public void SyncTelemetry()
    {
        if (_liveDot is null) return;
        var telemetry = _app.Telemetry;
        var host = Host;
        var (text, brush) = telemetry.Simulated && _app.Demo ? ("Simulated (demo)", "PlumDeep")
            : telemetry.Status switch
            {
                SimStatus.Connected => (host?.Preview == true ? "Preview" : "Telemetry live", "SageDeep"),
                SimStatus.Waiting => ("iRacing loading", "WarnDeep"),
                _ => ("Waiting for iRacing", "SlateDeep"),
            };
        string where = "";
        if (telemetry.Status == SimStatus.Connected && host?.Race.Frame is { } frame)
        {
            string session = frame.CurrentSession?.Type is { Length: > 0 } type ? type : frame.SessionKind.ToString();
            string track = frame.Session.TrackDisplayName is { Length: > 0 } name ? name : frame.Session.TrackName;
            where = track.Length > 0 ? $"{session} · {track}" : session;
        }
        if ((text, brush, where) == _liveShown) return;
        bool connected = _liveShown.Brush is { } before && before != "SageDeep" && brush == "SageDeep";
        _liveShown = (text, brush, where);
        _liveDot.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, brush);
        _liveDot.ToolTip = where.Length > 0 ? $"{text} · {where}" : text;
        if (_liveText is not null)
        {
            TextCase.Set(_liveText, text);
            _liveText.SetResourceReference(TextBlock.ForegroundProperty, brush);
        }
        if (_liveWhere is not null)
        {
            TextCase.Set(_liveWhere, where);
            _liveWhere.Visibility = where.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
            if (_liveWhereLabel is not null) _liveWhereLabel.Visibility = _liveWhere.Visibility;
        }
        if (connected && _liveDot is { } dot)
        {
            var card = _liveCard;
            dot.Dispatcher.BeginInvoke(() => LivePulse.Connected(dot, card), System.Windows.Threading.DispatcherPriority.Render);
        }
    }

    private FrameworkElement RailRow(HudWidgetConfig w)
    {
        bool picked = w.Id == _selected;
        var name = TextFit.TipWhenTrimmed(new TextBlock
        {
            Text = NameOf(w), TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center,
            Opacity = w.Enabled ? 1 : ToggleCards.OffOpacity, FontWeight = picked ? FontWeights.SemiBold : FontWeights.Normal,
        });
        name.SetResourceReference(TextBlock.ForegroundProperty, picked ? "Heading" : w.Enabled ? "Text" : "TextMuted");
        var eye = Ui.IconButton(w.Enabled ? "I.Eye" : "I.EyeOff", w.Enabled ? "Shown in game: click to hide it" : "Hidden in game: click to show it", () =>
        {
            w.Enabled = !w.Enabled;
            Changed();
            Fill();
        }, "QuietIconButton");
        eye.VerticalAlignment = VerticalAlignment.Center;
        eye.SetResourceReference(Control.ForegroundProperty, w.Enabled ? "Text" : "TextFaint");
        System.Windows.Automation.AutomationProperties.SetName(eye, (w.Enabled ? "Hide " : "Show ") + NameOf(w));
        var grid = new Grid { Height = RailRowHeight, Background = Brushes.Transparent };
        eye.Visibility = w.Enabled ? Visibility.Hidden : Visibility.Visible;
        grid.MouseEnter += (_, _) => eye.Visibility = Visibility.Visible;
        grid.MouseLeave += (_, _) => eye.Visibility = w.Enabled ? Visibility.Hidden : Visibility.Visible;
        grid.ColumnDefinitions.Add(new ColumnDefinition());
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        name.Margin = new Thickness(12, 0, 4, 0);
        grid.Children.Add(name);
        Grid.SetColumn(eye, 2);
        eye.Margin = new Thickness(0, 0, 4, 0);
        grid.Children.Add(eye);
        var row = new Border { Child = grid, Cursor = Cursors.Hand, Focusable = true, FocusVisualStyle = Ui.Res<Style>("FocusRing"), Background = Brushes.Transparent };
        Ui.Picked(row, picked);
        System.Windows.Automation.AutomationProperties.SetName(row, NameOf(w));
        System.Windows.Automation.AutomationProperties.SetItemStatus(row, (w.Enabled ? "Shown" : "Hidden") + (picked ? ", selected" : ""));
        void Pick()
        {
            if (w.Id == _selected) return;
            _selected = w.Id;
            Host?.Pick(w.Id);
            Fill(keepRail: true);
        }
        row.MouseEnter += (_, _) => { if (!picked) row.SetResourceReference(Border.BackgroundProperty, "Hover"); };
        row.MouseLeave += (_, _) => { if (!picked) row.Background = Brushes.Transparent; };
        if (!picked) TerminalFx.HoverMark(row);
        row.ToolTip = "Drag to reorder";
        Point? press = null;
        row.MouseLeftButtonDown += (_, e) => press = e.GetPosition(row);
        row.MouseMove += (_, e) =>
        {
            if (press is not { } start || e.LeftButton != MouseButtonState.Pressed) return;
            if (Math.Abs(e.GetPosition(row).Y - start.Y) < SystemParameters.MinimumVerticalDragDistance) return;
            press = null;
            DragDrop.DoDragDrop(row, new DataObject(typeof(HudWidgetConfig), w), DragDropEffects.Move);
        };
        row.AllowDrop = true;
        row.DragOver += (_, e) =>
        {
            e.Effects = e.Data.GetDataPresent(typeof(HudWidgetConfig)) ? DragDropEffects.Move : DragDropEffects.None;
            e.Handled = true;
        };
        row.Drop += (_, e) =>
        {
            if (e.Data.GetData(typeof(HudWidgetConfig)) is not HudWidgetConfig moved || ReferenceEquals(moved, w) || Layout?.Widgets is not { } all) return;
            int to = all.IndexOf(w);
            if (to < 0 || !all.Remove(moved)) return;
            all.Insert(Math.Min(to, all.Count), moved);
            e.Handled = true;
            Changed();
            Fill();
        };
        row.MouseLeftButtonUp += (_, e) => { press = null; if (!e.Handled) Pick(); };
        row.KeyDown += (_, e) =>
        {
            if (e.Key is Key.Enter or Key.Space) { Pick(); e.Handled = true; }
        };
        return row;
    }

    private async void Rename(FrameworkElement from, HudWidgetConfig w)
    {
        if (Window.GetWindow(from) is not MainWindow window) return;
        var name = await window.Prompt("Rename widget", $"Leave it empty for “{KindName(w)}” again.", w.Name ?? KindName(w), _ => null);
        if (name is null) return;
        name = name.Trim();
        w.Name = name.Length == 0 || name == KindName(w) ? null : name;
        Changed();
        Fill();
    }

    private void PickMenu(FrameworkElement anchor, List<HudWidgetConfig> widgets)
    {
        var menu = new ContextMenu { PlacementTarget = anchor, MinWidth = RailWidth };
        Ui.DropBelow(menu);
        foreach (var w in widgets)
        {
            var widget = w;
            var item = new MenuItem { Header = NameOf(w), IsCheckable = true, IsChecked = w.Id == _selected, Opacity = w.Enabled ? 1 : ToggleCards.OffOpacity };
            item.Click += (_, _) =>
            {
                if (widget.Id == _selected) return;
                _selected = widget.Id;
                Host?.Pick(widget.Id);
                Fill();
            };
            menu.Items.Add(item);
        }
        if (menu.Items.Count > 0) menu.IsOpen = true;
    }

    private FrameworkElement? _addButton;
    private bool _picking;
    private WidgetPicker? _picker;
    public async Task LightFirstColumn()
    {
        OpenPanel(new PanelTarget(null, null, null, "Columns"));
        await Task.Delay(400);
        if (_lit.Where(l => l.Key is not null).Skip(2).FirstOrDefault() is { Box: not null } l) Highlight(l.Setting, (l.Key!, l.Id!));
    }

    public void ShowInPicker(string kind) => _picker?.Show(kind);
    public async Task ShowAddMenu(bool open)
    {
        if (!open)
        {
            if (_picking) _section.Modal.CloseModal(false);
            return;
        }
        for (int wait = 0; wait < 40 && _addButton is not { IsVisible: true }; wait++) await Task.Delay(50);
        AddMenu();
        await Task.Delay(300);
    }

    private void AddMenu()
    {
        var addable = HudCatalog.All.Where(d => !(AppIdentity.SimHub && Full(d.Kind))).ToList();
        var picker = new WidgetPicker(_section.Modal, addable, PickerPicture, Add);
        _picking = true;
        _picker = picker;
        _ = picker.Open().ContinueWith(_ => _picking = false, TaskScheduler.FromCurrentSynchronizationContext());
    }

    private ImageSource? PickerPicture(HudWidgetDef def, IReadOnlyDictionary<string, string> options, double size)
    {
        if (Host is not { } host) return null;
        try
        {
            var config = new HudWidgetConfig { Id = "picker-" + def.Kind, Kind = def.Kind, W = def.W, H = def.H, Background = def.Background };
            foreach (var (key, value) in options)
                if (def.Option(key) is { } option && value != option.Default) config.Options[key] = value;
            double k = _previewPixels;
            host.RenderPreview(config, _section.Preview.Race, _picturePainter, (float)(size * k), ref _pictureBitmap);
            var bitmap = _pictureBitmap!;
            return Crop(bitmap, new System.Drawing.Rectangle(0, 0, bitmap.Width, bitmap.Height), k, 0);
        }
        catch (Exception ex)
        {
            App.LogError(ex);
            return null;
        }
    }

    private static FrameworkElement TitleCard(string title, string text, FrameworkElement? toggle, string? more = null)
    {
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition());
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var words = new StackPanel();
        var name = TextFit.TipWhenTrimmed(new TextBlock { Text = title, Style = Ui.Res<Style>("H2"), TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center });
        if (more is null) words.Children.Add(name);
        else
        {
            var tip = HelpTip.For(more, title);
            tip.VerticalAlignment = VerticalAlignment.Center;
            words.Children.Add(new TrimRow { Children = { name, tip } });
        }
        words.Children.Add(new TextBlock { Text = text, Style = Ui.Res<Style>("Muted"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 5, 13, 0) });
        grid.Children.Add(words);
        if (toggle is not null)
        {
            toggle.VerticalAlignment = VerticalAlignment.Top;
            Grid.SetColumn(toggle, 1);
            grid.Children.Add(toggle);
        }
        return new Tile { Style = Ui.Res<Style>("Card"), Padding = new Thickness(16, 13, 16, 13), Margin = new Thickness(0, 0, 0, 8), Child = grid };
    }

    private FrameworkElement Linked(HudSetting setting, FrameworkElement row, Func<(string Key, string Id)?>? item = null)
    {
        var box = new Border { Child = row, Tag = setting.Id, Background = Brushes.Transparent, Padding = new Thickness(5, 0, 5, 0), Margin = new Thickness(-5, 0, -5, 0) };
        Lights(box, setting.Id, null, null);
        box.MouseEnter += (_, _) => Highlight(setting.Id, item?.Invoke());
        box.MouseLeave += (_, _) => { if (!box.IsKeyboardFocusWithin && _hoverSetting == setting.Id) Highlight(null); };
        box.IsKeyboardFocusWithinChanged += (_, e) =>
        {
            if (e.NewValue is true) Highlight(setting.Id, item?.Invoke());
            else if (_hoverSetting == setting.Id && !box.IsMouseOver) Highlight(null);
        };
        return box;
    }

    private void RefreshVisibility()
    {
        if (_context is null) return;
        var o = _context.Options;
        foreach (var (setting, row) in _rows)
        {
            bool show = setting.Visible(o);
            bool appears = show && row.Visibility != Visibility.Visible && row.IsLoaded;
            row.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
            if (show) HudSettings.SettingRows.MarkUnavailable(setting, row, o);
            if (appears) Motion.FadeIn(row);
        }
        foreach (var (indent, rows) in _subRows)
            indent.Visibility = rows.Children.Cast<UIElement>().Any(r => r.Visibility == Visibility.Visible) ? Visibility.Visible : Visibility.Collapsed;
        foreach (var (head, rows) in _groupHeads) head.Visibility = rows.Any(r => r.Visibility == Visibility.Visible) ? Visibility.Visible : Visibility.Collapsed;
        RefreshMenuRows();
    }

    private void SetValues(HudWidgetConfig w, HudWidgetDef def, IReadOnlyDictionary<string, string?> values)
    {
        foreach (var (key, value) in values)
        {
            if (def.Option(key) is not { } o) continue;
            if (value is null || value == o.Default) w.Options.Remove(key); else w.Options[key] = value;
        }
        Changed();
        if (def.EditorDef.Settings.OfType<PickerSetting>().Any(p => p.OffersFollow is { } follows && values.ContainsKey(follows)))
        {
            Fill();
            return;
        }
        if (_preview is not null) DrawPreview(w);
        RefreshVisibility();
        RefreshTabs(w, def);
    }

    internal static string SessionLabel(string kind) => kind switch { "Qualify" => "Qualifying", "TimeTrial" => "Time trial", _ => kind };

    private Button RemoveButton(HudWidgetConfig w)
    {
        var remove = Ui.IconButton("I.Trash", "Remove this widget from the layout", async () =>
        {
            if (!await _section.Confirm($"Remove this {HudCatalog.Find(w.Kind)?.Name ?? w.Kind}?", $"It's taken out of the {Layout?.Name} layout with its settings.", "Remove", danger: true)) return;
            Layout?.Widgets.Remove(w);
            if (_selected == w.Id) _selected = null;
            Changed();
            if (w.Hotkey is not null) _app.Hotkeys.RegisterAll();
            Fill();
        }, "QuietIconButton");
        remove.VerticalAlignment = VerticalAlignment.Center;
        System.Windows.Automation.AutomationProperties.SetName(remove, "Remove " + (HudCatalog.Find(w.Kind)?.Name ?? w.Kind));
        return remove;
    }

    public void WarmPreview()
    {
        if ((Selected() ?? Layout?.Widgets.FirstOrDefault()) is { } w && Host is { } host) host.SizeOf(w, _section.Preview.Race);
    }

    private void DrawPreview(HudWidgetConfig w)
    {
        if (_preview is null) return;
        if (Host is not { } host) { _previewNote!.Text = "The preview needs the Sim Racing Tools plugin on."; return; }
        var race = _section.Preview.Race;
        try
        {
            double room = _well is { ActualWidth: > 40 } well ? well.ActualWidth - WellPad * 2 - 4 : 560;
            var laid = host.ScreenSizeOf(w, race);
            double tall = _pageScroll is { ViewportHeight: > 200 } page ? page.ViewportHeight - WellPad * 2 - NoteRoom - 80 : double.PositiveInfinity;
            float scale = (float)Math.Clamp(Math.Min(room / Math.Max(1, laid.Width), tall / Math.Max(1, laid.Height)), MinPreviewScale, MaxPreviewScale);
            AlignPreview();
            double k = _previewPixels;
            if (_decodedWidget != w.Id && Motion.Flourish && _decodedWidgets.Add(w.Id))
            {
                _decodedWidget = w.Id;
                _painter.DecodeFrom = long.MaxValue / 2;
                Motion.AfterPageSettles(_preview.Dispatcher, () =>
                {
                    _painter.DecodeFrom = Environment.TickCount64;
                    TerminalFx.Frames(() => { if (_decodedWidget == w.Id) DrawPreview(w); });
                });
            }
            host.RenderPreview(w, race, _painter, (float)(scale * k), ref _previewBitmap);
            var bitmap = _previewBitmap!;
            _previewScale = scale;
            _previewEdge.CornerRadius = ThemeManager.Round(PreviewCorner * scale + 1);
            ShowPreviewTip(w);
            if (_previewTarget is null || _previewTarget.PixelWidth != bitmap.Width || _previewTarget.PixelHeight != bitmap.Height || Math.Abs(_previewTarget.DpiX - 96 * k) > 0.01)
                _previewTarget = new System.Windows.Media.Imaging.WriteableBitmap(bitmap.Width, bitmap.Height, 96 * k, 96 * k, PixelFormats.Pbgra32, null);
            (_previewPush ??= new LivePixels(PushPreview)).Push();
            if (_preview.Source != _previewTarget) _preview.Source = _previewTarget;
            _preview.Opacity = w.Opacity / 100.0;
            _preview.Width = bitmap.Width / k;
            _preview.Height = bitmap.Height / k;
            string note = $"{laid.Width:0} × {laid.Height:0} px";
            if (!TextCase.Plain(_previewNote!.Text).Equals(note, StringComparison.OrdinalIgnoreCase)) _previewNote.Text = note;
            DrawHighlight();
            float drawnWidth = (float)Math.Max(laid.Width, _preview.Width / scale), drawnHeight = (float)Math.Max(laid.Height, _preview.Height / scale);
            if (_laidSize != (drawnWidth, drawnHeight, scale))
            {
                _laidSize = (drawnWidth, drawnHeight, scale);
                _laidWidth = drawnWidth;
                _laidHeight = drawnHeight;
                if (_well is not null) _well.MinHeight = WellHeight();
                FollowScroll();
            }
        }
        catch (Exception ex)
        {
            _previewNote!.Text = "Couldn't draw the preview: " + ex.Message;
            App.LogError(ex);
        }
    }

    private LivePixels? _previewPush;

    private bool PushPreview()
    {
        if (_previewBitmap is not { } bitmap || _previewTarget is not { } target || target.PixelWidth != bitmap.Width || target.PixelHeight != bitmap.Height) return true;
        var data = bitmap.LockBits(new System.Drawing.Rectangle(0, 0, bitmap.Width, bitmap.Height), System.Drawing.Imaging.ImageLockMode.ReadOnly, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
        try { return LivePixels.TryWrite(target, new Int32Rect(0, 0, bitmap.Width, bitmap.Height), data.Scan0, data.Stride * bitmap.Height, data.Stride); }
        finally { bitmap.UnlockBits(data); }
    }

    private void AlignPreview()
    {
        if (_preview is null || PresentationSource.FromVisual(_preview) is not { RootVisual: { } root, CompositionTarget: { } target }) return;
        var m = Matrix.Identity;
        DependencyObject? at = _preview;
        while (at is Visual v && !ReferenceEquals(v, root))
        {
            if (VisualTreeHelper.GetTransform(v) is { } t) m.Append(t.Value);
            var offset = VisualTreeHelper.GetOffset(v);
            m.Translate(offset.X, offset.Y);
            at = VisualTreeHelper.GetParent(v);
        }
        if (!ReferenceEquals(at, root)) return;
        if (!ScreenshotRunner.DrawsAt96) m.Append(target.TransformToDevice);
        double k = m.M11;
        if (k < 0.1 || Math.Abs(m.M22 - k) > 0.001 || m.M12 != 0 || m.M21 != 0) return;
        _previewPixels = k;
        var origin = m.Transform(new Point(0, 0));
        _previewNudge.X = Math.Clamp(_previewNudge.X - (origin.X - Math.Round(origin.X)) / k, -1, 1);
        _previewNudge.Y = Math.Clamp(_previewNudge.Y - (origin.Y - Math.Round(origin.Y)) / k, -1, 1);
    }

    private List<(string Id, System.Drawing.RectangleF Box)> Drawn(string key) =>
        (_painter.Items ?? new()).Where(i => i.Key == key).Select(i => (i.Id, i.Box)).ToList();

    private System.Drawing.PointF PainterPoint(Point at) => new((float)(at.X / _previewScale), (float)(at.Y / _previewScale));

    private (string Key, string Id)? ItemAt(Point at)
    {
        if (_painter.Items is not { } items) return null;
        var p = PainterPoint(at);
        (string Key, string Id)? best = null;
        float bestArea = float.MaxValue;
        for (int i = items.Count - 1; i >= 0; i--)
        {
            float area = items[i].Box.Width * items[i].Box.Height;
            if (area >= bestArea || !items[i].Box.Contains(p) || Drawn(items[i].Key).Count < 2) continue;
            best = (items[i].Key, items[i].Id);
            bestArea = area;
        }
        return best;
    }

    private const float MinPreviewScale = 0.5f, MaxPreviewScale = 1.5f, PreviewCorner = 8;
    private Border _previewEdge = new();
    private (double Width, double Height, float Scale) _laidSize;
    private (string Key, string Id)? _hoverItem;

    private void Highlight(string? settingId, (string Key, string Id)? item = null)
    {
        if (_hoverSetting == settingId && _hoverItem == item) return;
        _hoverSetting = settingId;
        _hoverItem = item;
        _highlightBoxes.Clear();
        DrawHighlight();
        PaintLit();
    }

    private readonly List<(Border Box, string Setting, string? Key, string? Id)> _lit = new();

    internal Border Lights(Border box, string setting, string? key, string? id)
    {
        _lit.Add((box, setting, key, id));
        box.Unloaded += (_, _) => _lit.RemoveAll(l => l.Box == box && !box.IsLoaded);
        box.Loaded += (_, _) => { if (!_lit.Any(l => l.Box == box)) _lit.Add((box, setting, key, id)); PaintLit(); };
        return box;
    }

    private void PaintLit()
    {
        foreach (var (box, setting, key, id) in _lit)
        {
            bool on = _hoverSetting == setting && (key is null ? !_lit.Any(o => o.Key is not null && o.Setting == setting && _hoverItem is { } h && h.Key == o.Key && h.Id == o.Id) : _hoverItem is { } item && item.Key == key && item.Id == id);
            if (key is not null) Ui.Picked(box, on);
            else if (on) box.SetResourceReference(Border.BackgroundProperty, "AccentSoft");
            else box.SetValue(Border.BackgroundProperty, Brushes.Transparent);
        }
    }

    private readonly List<System.Drawing.RectangleF> _highlightBoxes = new();
    private HudWidgetConfig? _highlightWidget;
    private Point? _lastHover;

    private void DrawHighlight()
    {
        if (_previewHighlight is null) return;
        var shown = _previewHighlight.Children;
        if (_hoverSetting is not { } id || _dragging || Selected() is not { } w || HudCatalog.Find(w.Kind) is not { } def)
        {
            if (shown.Count > 0) shown.Clear();
            return;
        }
        if (!ReferenceEquals(_highlightWidget, w))
        {
            _highlightWidget = w;
            _highlightBoxes.Clear();
        }
        List<System.Drawing.RectangleF> boxes;
        if (_hoverItem is { } item)
        {
            boxes = (_painter.Items ?? new()).Where(i => i.Key == item.Key && (item.Id.Length == 0 || i.Id == item.Id)).Select(i => i.Box).ToList();
            if (item.Id.Length == 0 && boxes.Count > 1) boxes = new() { boxes.Aggregate(System.Drawing.RectangleF.Union) };
        }
        else
        {
            var names = def.EditorDef.RegionsOf(id).ToHashSet(StringComparer.OrdinalIgnoreCase);
            boxes = (_painter.Regions ?? new()).Where(r => names.Contains(r.Id)).Select(r => r.Box).ToList();
            foreach (var group in (_painter.Items ?? new()).Where(i => names.Contains(i.Key)).GroupBy(i => i.Key))
                boxes.Add(group.Select(i => i.Box).Aggregate(System.Drawing.RectangleF.Union));
        }
        if (boxes.Count > 0 || _hoverItem is not null)
        {
            _highlightBoxes.Clear();
            _highlightBoxes.AddRange(boxes);
        }
        double s = _previewScale;
        var dpi = VisualTreeHelper.GetDpi(_previewHighlight);
        double sx = dpi.DpiScaleX, sy = dpi.DpiScaleY;
        double maxW = _previewHighlight.ActualWidth, maxH = _previewHighlight.ActualHeight;
        var edge = new Thickness(Math.Round(2 * sx) / sx, Math.Round(2 * sy) / sy, Math.Round(2 * sx) / sx, Math.Round(2 * sy) / sy);
        while (shown.Count > _highlightBoxes.Count) shown.RemoveAt(shown.Count - 1);
        while (shown.Count < _highlightBoxes.Count)
        {
            var mark = new Border { BorderThickness = edge, SnapsToDevicePixels = true };
            mark.SetResourceReference(Border.BorderBrushProperty, "AccentText");
            var fill = (Ui.Res<Brush>("AccentSoft") as SolidColorBrush)?.Clone();
            if (fill is not null) { fill.Opacity = 0.35; fill.Freeze(); mark.Background = fill; }
            shown.Add(mark);
        }
        for (int i = 0; i < _highlightBoxes.Count; i++)
        {
            var box = _highlightBoxes[i];
            var mark = (Border)shown[i];
            if (mark.BorderThickness != edge) mark.BorderThickness = edge;
            double l = Math.Max(0, box.X * s - 2), t = Math.Max(0, box.Y * s - 2);
            double r = box.Right * s + 2, b = box.Bottom * s + 2;
            if (maxW > 0) r = Math.Min(maxW, r);
            if (maxH > 0) b = Math.Min(maxH, b);
            double left = Math.Round(l * sx) / sx, top = Math.Round(t * sy) / sy;
            double width = Math.Max(4, Math.Round(r * sx) / sx - left), height = Math.Max(4, Math.Round(b * sy) / sy - top);
            if (mark.Width != width) mark.Width = width;
            if (mark.Height != height) mark.Height = height;
            if (Canvas.GetLeft(mark) != left) Canvas.SetLeft(mark, left);
            if (Canvas.GetTop(mark) != top) Canvas.SetTop(mark, top);
        }
    }

    private string? _dragBefore;
    private System.Windows.Vector _grab;
    private ImageBrush? _liftedLook;
    private Point _dragAt;
    private Point? _dragChecked;
    private (string Order, Point At)? _lastSwap;
    private IFrameStep? _dragFrame;
    private readonly Dictionary<string, System.Windows.Shapes.Rectangle> _dragOutlines = new();
    private System.Windows.Shapes.Path? _dragScrim;
    private Canvas? _dragStage;
    private readonly Dictionary<string, Border> _dragTiles = new();
    private string? _dragOver;
    private bool _scrimStale;
    private readonly Dictionary<FrameworkElement, Rect> _markTargets = new();
    private Border? _dragSlot;
    private Tile? _dragLifted;
    private readonly ScaleTransform _liftScale = new();
    private int _dragRound;
    private const double LiftScale = 1.05, LiftMs = 140, SlideMs = 170, SettleMs = 190, SwapBackDistance = 10, ScrimOpacity = 0.55, SpotOpacity = 0.75;

    private sealed class FrameStep(Func<bool> step) : IFrameStep
    {
        public bool Step(double nowMs) => step();
    }

    private void HookPreviewDrag(FrameworkElement host, HudWidgetConfig w)
    {
        var editor = HudCatalog.Find(w.Kind)?.EditorDef;
        host.MouseMove += (_, e) =>
        {
            var at = e.GetPosition(host);
            if (DragTitle(host, w, at)) return;
            if (_press is not { } press)
            {
                if (_click is not null || editor is null) return;
                if (_lastHover is { } last && (at - last).Length < 0.5) return;
                _lastHover = at;
                var part = PartAt(editor, at);
                host.Cursor = ItemAt(at) is not null ? Cursors.SizeAll : part is null ? HasParts(editor) ? null : Cursors.Hand : Cursors.Hand;
                if (part is { } hover) Highlight(hover.Setting, hover.Id is { } hoverId ? (hover.Key, hoverId) : null);
                else Highlight(_pin.Setting, _pin.Item);
                return;
            }
            DragPartTo(w, at);
        };
        host.MouseLeave += (_, _) =>
        {
            _lastHover = null;
            if (_press is not null) return;
            Highlight(_pin.Setting, _pin.Item);
        };
        host.MouseRightButtonUp += (_, e) =>
        {
            if (_press is not null || editor is null) return;
            ShowPartMenu(host, w, editor, e.GetPosition(host));
            e.Handled = true;
        };
        host.MouseLeftButtonDown += (_, e) =>
        {
            var at = e.GetPosition(host);
            if (!PressPart(host, w, at) && !PressTitle(host, at)) _click = at;
            e.Handled = true;
        };
        host.MouseLeftButtonUp += (_, e) =>
        {
            var at = e.GetPosition(host);
            if (DropTitle(host, w, editor, at)) return;
            if (_click is { } click)
            {
                _click = null;
                if ((at - click).Length >= 4 || editor is null) return;
                if (PartAt(editor, at) is { } part) OpenPanel(new PanelTarget(part.Setting, part.Key, part.Id));
                else if (!HasParts(editor)) OpenPanel(new PanelTarget(null, null, null));
                else ClosePanel();
                return;
            }
            if (_press is not { } press) return;
            if (DropPart(host, w, at)) return;
            if (editor?.SettingForRegion(press.Key) is { } id) OpenPanel(new PanelTarget(id, press.Key, press.Id));
            else if (editor is not null && PartAt(editor, at) is { } part) OpenPanel(new PanelTarget(part.Setting, part.Key, part.Id));
        };
        host.LostMouseCapture += (_, _) =>
        {
            _titleDrag = false;
            if (_press is not { } press) return;
            bool dragged = _dragging;
            EndDrag(host);
            if (!dragged) return;
            string store = HudArrange.StoreKey(press.Key);
            if (_dragBefore is null) w.Options.Remove(store); else w.Options[store] = _dragBefore;
            DrawPreview(w);
        };
    }

    internal bool PressPart(FrameworkElement host, HudWidgetConfig w, Point at)
    {
        if (ItemAt(at) is not { } item) return false;
        _press = (item.Key, item.Id, at);
        _dragBefore = w.Options.GetValueOrDefault(HudArrange.StoreKey(item.Key));
        var box = Drawn(item.Key).FirstOrDefault(d => d.Id == item.Id).Box;
        _grab = new System.Windows.Vector(at.X - box.X * _previewScale, at.Y - box.Y * _previewScale);
        host.CaptureMouse();
        return true;
    }

    internal void DragPartTo(HudWidgetConfig w, Point at)
    {
        if (_press is not { } press) return;
        if (!_dragging && (at - press.From).Length < 4) return;
        _dragAt = at;
        if (!_dragging)
        {
            _dragging = true;
            _liftedLook = Lift(press.Key, press.Id);
            Highlight(null);
            StartDragMarks(press.Key, press.Id);
            if (_dragFrame is not null) FrameDriver.Stop(_dragFrame);
            _dragFrame = new FrameStep(() => DragStep(w));
            FrameDriver.Run(_dragFrame);
        }
        MoveLifted(at);
    }

    internal bool DropPart(FrameworkElement host, HudWidgetConfig w, Point at)
    {
        if (_press is not { } press) return false;
        bool dragged = _dragging;
        if (dragged) Reorder(w, press.Key, press.Id, at);
        _press = null;
        EndDrag(host, keepMarks: dragged);
        if (!dragged) return false;
        Commit(w, press.Key);
        Settle(press.Key, press.Id);
        return true;
    }

    private bool DragStep(HudWidgetConfig w)
    {
        if (!_dragging || _press is not { } press) return false;
        if (_dragChecked != _dragAt)
        {
            _dragChecked = _dragAt;
            Reorder(w, press.Key, press.Id, _dragAt);
        }
        PlaceDragMarks(press.Key, press.Id, true);
        MarkSpotUnder();
        return true;
    }

    private void ShowPreviewTip(HudWidgetConfig w)
    {
        if (_previewTip is null || HudCatalog.Find(w.Kind) is not { } def) return;
        bool canDrag = (_painter.Items ?? new()).GroupBy(i => i.Key).Any(g => g.Count() > 1 && (HudArrange.IsKey(g.Key) || def.Option(g.Key) is { Kind: HudOptionKind.Columns }));
        string text = IsCustom(w) ? "Change the parts in the widget creator" : canDrag ? "Drag to move, click to edit, right-click for more" : "Click a part to edit it, right-click for more options";
        if (_previewTip.Text != text) _previewTip.Text = text;
    }

    private void EndDrag(FrameworkElement host, bool keepMarks = false)
    {
        _press = null;
        _dragging = false;
        if (_dragFrame is not null) FrameDriver.Stop(_dragFrame);
        _dragFrame = null;
        if (host.IsMouseCaptured) host.ReleaseMouseCapture();
        if (!keepMarks) ClearDragMarks();
    }

    private void Reorder(HudWidgetConfig w, string key, string id, Point at)
    {
        var def = HudCatalog.Find(w.Kind);
        bool arranged = HudArrange.IsKey(key);
        var option = def?.Option(key);
        if (def is null || !arranged && option is not { Kind: HudOptionKind.Columns }) return;
        var drawn = Drawn(key);
        if (drawn.Count == 0) return;
        var box = drawn.FirstOrDefault(d => d.Id == id).Box;
        var centre = new System.Drawing.PointF((float)((at.X - _grab.X) / _previewScale + box.Width / 2), (float)((at.Y - _grab.Y) / _previewScale + box.Height / 2));
        var before = HudItemDrag.Before(drawn, id, centre);
        string? last = drawn.Where(d => d.Id != id).Select(d => d.Id).LastOrDefault();
        var defaults = drawn.Select(d => d.Id).ToList();
        var link = HudArrange.LinkOf(key);
        string? saved = link is { } l ? HudArrange.LinkedOrder(l, new HudOptions(def, w).Choice(l.Option), defaults) : w.Options.GetValueOrDefault(key);
        IReadOnlyList<string> order = arranged ? HudArrange.Order(saved, defaults) : new HudOptions(def, w).Columns(key);
        bool mirrored = arranged && link is null && HudStyle.Of(w).Mirror && !HudItemDrag.Vertical(drawn);
        var moved = mirrored ? Enumerable.Reverse(HudItemDrag.Move(order.Reverse().ToList(), id, before, null)).ToList() : HudItemDrag.Move(order, id, before, last);
        string value = string.Join(",", moved), now = string.Join(",", order);
        if (value == now) return;
        if (_lastSwap is { } swap && swap.Order == value && (at - swap.At).Length < SwapBackDistance) return;
        _lastSwap = (now, at);
        if (link is { } linked)
        {
            string side = moved[0] == linked.FirstId ? linked.FirstValue : linked.OtherValue;
            if (side == def.Option(linked.Option)?.Default) w.Options.Remove(linked.Option); else w.Options[linked.Option] = side;
        }
        else
        {
            string standard = arranged ? string.Join(",", defaults) : option!.Default;
            if (value == standard) w.Options.Remove(key); else w.Options[key] = value;
        }
        DrawPreview(w);
        if (_dragging) PlaceDragMarks(key, id, true);
    }

    private void StartDragMarks(string key, string id)
    {
        if (_previewMarks is null) return;
        ClearDragMarks();
        _dragRound++;
        _lastSwap = null;
        _dragChecked = null;
        double s = _previewScale;
        var drawn = Drawn(key);
        var (_, box) = drawn.FirstOrDefault(d => d.Id == id);
        if (box.Width <= 0) return;
        BuildStage(drawn, id);
        _dragScrim = new System.Windows.Shapes.Path { Opacity = 0, IsHitTestVisible = false };
        _dragScrim.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, "Dim");
        Motion.FadeTo(_dragScrim, ScrimOpacity, LiftMs);
        _previewMarks.Children.Add(_dragScrim);
        _scrimStale = true;
        var spotFill = (Ui.Res<Brush>("AccentSoft") as SolidColorBrush)?.Clone();
        if (spotFill is not null) { spotFill.Opacity = 0.3; spotFill.Freeze(); }
        foreach (var (otherId, _) in drawn)
        {
            if (otherId == id) continue;
            var spot = new System.Windows.Shapes.Rectangle { Fill = spotFill, StrokeThickness = 1.5, StrokeDashArray = new DoubleCollection { 3, 2 }, RadiusX = 2, RadiusY = 2, Opacity = 0, SnapsToDevicePixels = true };
            spot.SetResourceReference(System.Windows.Shapes.Shape.StrokeProperty, "AccentText");
            Motion.FadeTo(spot, SpotOpacity, LiftMs);
            _dragOutlines[otherId] = spot;
            _previewMarks.Children.Add(spot);
        }
        _dragSlot = new Border { BorderThickness = new Thickness(1.5), Opacity = 0 };
        _dragSlot.SetResourceReference(Border.BorderBrushProperty, "AccentText");
        _dragSlot.SetResourceReference(Border.BackgroundProperty, "AccentSoft");
        Motion.FadeTo(_dragSlot, 0.45, LiftMs);
        _previewMarks.Children.Add(_dragSlot);
        double width = box.Width * s, height = box.Height * s;
        _liftScale.BeginAnimation(ScaleTransform.ScaleXProperty, null);
        _liftScale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
        _liftScale.ScaleX = _liftScale.ScaleY = 1;
        _dragLifted = new Tile
        {
            Width = width, Height = height, BorderThickness = new Thickness(2), Child = new Border { Background = _liftedLook },
            RenderTransform = _liftScale, RenderTransformOrigin = new Point(Math.Clamp(_grab.X / width, 0, 1), Math.Clamp(_grab.Y / height, 0, 1)),
        };
        Tile.SetLifted(_dragLifted, true);
        _dragLifted.SetResourceReference(Border.BackgroundProperty, "LiftedBg");
        _dragLifted.SetResourceReference(Border.BorderBrushProperty, "Accent");
        RenderOptions.SetBitmapScalingMode(_dragLifted, BitmapScalingMode.HighQuality);
        _previewMarks.Children.Add(_dragLifted);
        PlaceDragMarks(key, id, false);
        MoveLifted(_dragAt);
        Motion.To(_liftScale, ScaleTransform.ScaleXProperty, LiftScale, LiftMs);
        Motion.To(_liftScale, ScaleTransform.ScaleYProperty, LiftScale, LiftMs);
    }

    private void BuildStage(List<(string Id, System.Drawing.RectangleF Box)> drawn, string id)
    {
        if (_previewMarks is null || _preview?.Source is not System.Windows.Media.Imaging.BitmapSource source) return;
        double s = _previewScale;
        var still = source.Clone();
        still.Freeze();
        var holes = new GeometryGroup { FillRule = FillRule.Nonzero };
        foreach (var (_, part) in drawn) holes.Children.Add(new RectangleGeometry(new Rect(part.X * s, part.Y * s, part.Width * s, part.Height * s)));
        var rest = new CombinedGeometry(GeometryCombineMode.Exclude, new RectangleGeometry(new Rect(0, 0, _preview.Width, _preview.Height)), holes);
        rest.Freeze();
        var backdrop = new Image { Source = still, Stretch = Stretch.None, Width = _preview.Width, Height = _preview.Height, Clip = rest, IsHitTestVisible = false };
        RenderOptions.SetBitmapScalingMode(backdrop, BitmapScalingMode.NearestNeighbor);
        _dragStage = new Canvas { RenderTransform = _previewNudge, Opacity = _preview.Opacity, IsHitTestVisible = false, Children = { backdrop } };
        foreach (var (partId, part) in drawn)
        {
            if (partId == id) continue;
            var tile = new Border { Width = part.Width * s, Height = part.Height * s, Background = Cut(part) };
            RenderOptions.SetBitmapScalingMode(tile, BitmapScalingMode.NearestNeighbor);
            _dragTiles[partId] = tile;
            _dragStage.Children.Add(tile);
        }
        _previewMarks.Children.Add(_dragStage);
        _preview.Visibility = Visibility.Hidden;
    }

    private void MoveLifted(Point at)
    {
        if (_dragLifted is not { } lifted) return;
        Canvas.SetLeft(lifted, at.X - _grab.X);
        Canvas.SetTop(lifted, at.Y - _grab.Y);
    }

    private void PlaceDragMarks(string key, string id, bool animate)
    {
        double s = _previewScale;
        foreach (var (otherId, other) in Drawn(key))
        {
            var target = new Rect(other.X * s, other.Y * s, other.Width * s, other.Height * s);
            if (otherId == id) { if (_dragSlot is not null) _scrimStale |= Slide(_dragSlot, target, animate); }
            else if (_dragOutlines.TryGetValue(otherId, out var outline)) _scrimStale |= Slide(outline, target, animate);
            if (_dragTiles.TryGetValue(otherId, out var tile)) Glide(tile, target.TopLeft, animate);
        }
        if (_scrimStale) CutScrim();
    }

    private void CutScrim()
    {
        _scrimStale = false;
        if (_dragScrim is null || _preview is null) return;
        var holes = new GeometryGroup { FillRule = FillRule.Nonzero };
        foreach (var rect in _markTargets.Values)
        {
            var hole = rect;
            hole.Inflate(2, 2);
            holes.Children.Add(new RectangleGeometry(hole, 3, 3));
        }
        var all = new RectangleGeometry(new Rect(0, 0, _previewHost?.ActualWidth ?? _preview.ActualWidth, _previewHost?.ActualHeight ?? _preview.ActualHeight));
        var cut = new CombinedGeometry(GeometryCombineMode.Exclude, all, holes);
        cut.Freeze();
        _dragScrim.Data = cut;
    }

    private void MarkSpotUnder()
    {
        if (_dragLifted is not { } lifted) return;
        var centre = new Point(_dragAt.X - _grab.X + lifted.Width / 2, _dragAt.Y - _grab.Y + lifted.Height / 2);
        string? over = null;
        foreach (var (otherId, spot) in _dragOutlines)
            if (_markTargets.TryGetValue(spot, out var rect) && rect.Contains(centre)) { over = otherId; break; }
        if (over == _dragOver) return;
        if (_dragOver is { } was && _dragOutlines.TryGetValue(was, out var old)) LightSpot(old, false);
        _dragOver = over;
        if (over is not null && _dragOutlines.TryGetValue(over, out var now)) LightSpot(now, true);
    }

    private static void LightSpot(System.Windows.Shapes.Rectangle spot, bool on)
    {
        spot.SetResourceReference(System.Windows.Shapes.Shape.StrokeProperty, on ? "Accent" : "AccentText");
        spot.StrokeThickness = on ? 2 : 1.5;
        spot.StrokeDashArray = on ? null : new DoubleCollection { 3, 2 };
        Motion.FadeTo(spot, on ? 1 : SpotOpacity, 90);
    }

    private bool Slide(FrameworkElement mark, Rect to, bool animate)
    {
        if (_markTargets.TryGetValue(mark, out var was) && was == to) return false;
        _markTargets[mark] = to;
        animate &= Motion.Enabled && !double.IsNaN(Canvas.GetLeft(mark));
        Put(mark, Canvas.LeftProperty, to.X, animate);
        Put(mark, Canvas.TopProperty, to.Y, animate);
        Put(mark, FrameworkElement.WidthProperty, Math.Max(1, to.Width), animate);
        Put(mark, FrameworkElement.HeightProperty, Math.Max(1, to.Height), animate);
        return true;
    }

    private readonly Dictionary<FrameworkElement, Point> _tileTargets = new();

    private void Glide(FrameworkElement tile, Point to, bool animate)
    {
        if (_tileTargets.TryGetValue(tile, out var was) && was == to) return;
        _tileTargets[tile] = to;
        animate &= Motion.Enabled && !double.IsNaN(Canvas.GetLeft(tile));
        Put(tile, Canvas.LeftProperty, to.X, animate);
        Put(tile, Canvas.TopProperty, to.Y, animate);
    }

    private static void Put(FrameworkElement mark, DependencyProperty property, double to, bool animate)
    {
        if (animate)
        {
            Motion.To(mark, property, to, SlideMs);
            return;
        }
        mark.BeginAnimation(property, null);
        mark.SetValue(property, to);
    }

    private void Settle(string key, string id)
    {
        var (_, box) = Drawn(key).FirstOrDefault(d => d.Id == id);
        if (_dragLifted is not { } lifted || !Motion.Enabled || box.Width <= 0)
        {
            ClearDragMarks();
            return;
        }
        int round = _dragRound;
        double s = _previewScale;
        Motion.To(lifted, Canvas.LeftProperty, box.X * s, SettleMs);
        Motion.To(lifted, Canvas.TopProperty, box.Y * s, SettleMs);
        Motion.To(_liftScale, ScaleTransform.ScaleXProperty, 1, SettleMs);
        Motion.To(_liftScale, ScaleTransform.ScaleYProperty, 1, SettleMs);
        foreach (var outline in _dragOutlines.Values) Motion.FadeTo(outline, 0, SettleMs);
        if (_dragSlot is not null) Motion.FadeTo(_dragSlot, 0, SettleMs);
        if (_dragScrim is not null) Motion.FadeTo(_dragScrim, 0, SettleMs);
        var fade = new System.Windows.Media.Animation.DoubleAnimation(0, TimeSpan.FromMilliseconds(110)) { BeginTime = TimeSpan.FromMilliseconds(SettleMs - 50) };
        fade.Completed += (_, _) => { if (round == _dragRound) ClearDragMarks(); };
        lifted.BeginAnimation(UIElement.OpacityProperty, fade);
        if (_dragStage is { } stage && _preview is not null)
        {
            _preview.Visibility = Visibility.Visible;
            var handover = new System.Windows.Media.Animation.DoubleAnimation(0, TimeSpan.FromMilliseconds(SettleMs + 60)) { EasingFunction = Motion.Smooth };
            stage.BeginAnimation(UIElement.OpacityProperty, handover);
        }
    }

    private void ClearDragMarks()
    {
        _dragRound++;
        _previewMarks?.Children.Clear();
        _dragOutlines.Clear();
        _markTargets.Clear();
        _dragSlot = null;
        _dragLifted = null;
        _dragScrim = null;
        _dragOver = null;
        _dragStage = null;
        _dragTiles.Clear();
        _tileTargets.Clear();
        if (_preview is not null) _preview.Visibility = Visibility.Visible;
    }

    private ImageBrush? Lift(string key, string id) => Cut(Drawn(key).FirstOrDefault(d => d.Id == id).Box);

    private ImageBrush? Cut(System.Drawing.RectangleF box)
    {
        if (_preview?.Source is not System.Windows.Media.Imaging.BitmapSource bitmap) return null;
        double s = _previewScale * _previewPixels;
        var crop = new Int32Rect((int)Math.Max(0, box.X * s), (int)Math.Max(0, box.Y * s), 0, 0);
        crop.Width = (int)Math.Min(bitmap.PixelWidth - crop.X, Math.Ceiling(box.Width * s));
        crop.Height = (int)Math.Min(bitmap.PixelHeight - crop.Y, Math.Ceiling(box.Height * s));
        if (crop.Width <= 0 || crop.Height <= 0) return null;
        var copy = new System.Windows.Media.Imaging.CroppedBitmap(bitmap, crop);
        var frozen = new System.Windows.Media.Imaging.WriteableBitmap(copy);
        frozen.Freeze();
        var brush = new ImageBrush(frozen) { Stretch = Stretch.None, AlignmentX = AlignmentX.Left, AlignmentY = AlignmentY.Top };
        brush.Freeze();
        return brush;
    }

    private void Commit(HudWidgetConfig w, string key)
    {
        string? now = w.Options.GetValueOrDefault(HudArrange.StoreKey(key));
        if (now == _dragBefore) return;
        Changed();
        DrawPreview(w);
        RebuildPanel();
    }

    public void DrawEveryKind()
    {
        if (Host is not { } host) return;
        string? dir = ScreenshotRunner.Folder is { } folder ? System.IO.Path.Combine(folder, "hud-widgets") : null;
        if (dir is not null) System.IO.Directory.CreateDirectory(dir);
        foreach (var def in HudCatalog.All)
        {
            var config = new HudWidgetConfig { Id = "check-" + def.Kind, Kind = def.Kind, W = def.W, H = def.H };
            using (var a = host.RenderPreview(config, _section.Preview.Race, _painter, 1))
                if (dir is not null) a.Save(System.IO.Path.Combine(dir, def.Kind + ".png"));
            config.W = def.MinW;
            config.H = def.MinH;
            using (var b = host.RenderPreview(config, _section.Preview.Race, _painter, 1))
                if (dir is not null) b.Save(System.IO.Path.Combine(dir, def.Kind + "-min.png"));
        }
    }

    private void Add(HudWidgetDef def) => Add(def, new Dictionary<string, string>());

    private void Add(HudWidgetDef def, IReadOnlyDictionary<string, string> options)
    {
        var layout = Layout;
        if (layout is null) return;
        if (def.Kind == CustomWidget.Kind)
        {
            _selected = null;
            OpenCreator();
            return;
        }
        var w = new HudWidgetConfig { Id = HudWidgetConfig.NewId(def.Kind), Kind = def.Kind, W = def.W, H = def.H, Anchor = HudAnchor.Center, Background = def.Background };
        foreach (var (key, value) in options)
            if (def.Option(key) is { } option && value != option.Default) w.Options[key] = value;
        var monitors = HudHost.ReadMonitors();
        var monitor = HudGeometry.MonitorFor("primary", monitors);
        var others = layout.Widgets.Where(x => x.Enabled && HudGeometry.MonitorFor(x.Monitor, monitors) == monitor).Select(x => HudGeometry.Place(x, monitor)).ToList();
        var rect = HudGeometry.Resolve(HudGeometry.Place(w, monitor), others, monitor.Bounds);
        HudGeometry.Store(w, rect, monitor);
        layout.Widgets.Add(w);
        _selected = w.Id;
        Changed();
        Fill();
    }
}
