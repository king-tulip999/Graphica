using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Shell;
using Core.Config;
using Core.Controls;
using Core.Plugins;
using Core.Plugins.BuiltIn;
using Core.Services;
using Core.SimRacing.Hud;
using Core.SimRacing.Hud.Widgets;
using Core.SimRacing.Race;
using Core.SimRacing.Telemetry;
using Core.Theme;

namespace Core.Views.Pages;

internal sealed partial class WidgetCreatorWindow : Window, IModalHost
{
    private const double SideWidth = 252, InspectorWidth = 372, Handle = 8, SnapReach = 5, StagePad = 48, TileWidth = 98, TileImage = 50;
    private static WidgetCreatorWindow? _open;

    private readonly AppServices _app;
    private readonly string _layoutName;
    private readonly Action<string> _saved;
    private HudWidgetConfig _w;
    private string? _savedAs;
    private string _savedLook;
    private readonly PreviewSource _race;
    private readonly HudPainter _painter = new();
    private readonly HudPainter _tilePainter = new();
    private System.Drawing.Bitmap? _bitmap, _tileBitmap;
    private WriteableBitmap? _target;
    private readonly Image _image = new() { Stretch = Stretch.Fill, SnapsToDevicePixels = true };
    private readonly Canvas _frames = new() { IsHitTestVisible = false };
    private readonly Canvas _board = new() { ClipToBounds = false, Background = Brushes.Transparent, Cursor = Cursors.Arrow };
    private readonly Rectangle _gridLayer = new() { IsHitTestVisible = false, Opacity = 0.45 };
    private readonly Border _edge = new() { IsHitTestVisible = false };
    private readonly Grid _stage = new() { ClipToBounds = true };
    private readonly TextBlock _sizeNote = new();
    private readonly TextBox _name = new() { Width = 240, VerticalAlignment = VerticalAlignment.Center };
    private readonly Button _undo, _redo;
    private readonly StackPanel _library = new();
    private readonly StackPanel _mine = new();
    private readonly TextBox _search = Ui.Search(new TextBox { Tag = "Find a part" });
    private readonly StackPanel _inspector = new() { Margin = new Thickness(18, 14, 18, 24) };
    private readonly System.Windows.Threading.DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(40) };
    private readonly List<HudWidgetConfig> _undoStack = new(), _redoStack = new();
    private readonly Dictionary<string, Image> _tiles = new(StringComparer.OrdinalIgnoreCase);
    private readonly Queue<HudWidgetDef> _tileQueue = new();
    private readonly Grid _modal = new() { Visibility = Visibility.Collapsed };
    private TaskCompletionSource<bool>? _confirm;
    private readonly List<string> _picks = new();
    private Dictionary<string, Rect>? _groupStart;
    private Point? _marqueeFrom;
    private readonly Rectangle _marquee = new() { Visibility = Visibility.Collapsed, IsHitTestVisible = false, StrokeThickness = 1 };

    private string? _part
    {
        get => _picks.Count > 0 ? _picks[^1] : null;
        set
        {
            _picks.Clear();
            if (value is not null) _picks.Add(value);
        }
    }

    private List<HudWidgetConfig> Selection() => (_w.Parts ?? new()).Where(p => _picks.Contains(p.Id)).ToList();
    private double _zoom;
    private int _grid = 4;
    private bool _paused;
    private string _situation = "race";
    private double _k = 1;
    private (string Id, int Edges, Point From, Rect Start, bool Moved)? _press;
    private bool _closing;

    public static bool Showing => _open is not null;

    public static void Open(AppServices app, string layout, HudWidgetConfig? widget, Action<string> saved)
    {
        if (_open is { } open)
        {
            if (open.WindowState == WindowState.Minimized) open.WindowState = WindowState.Normal;
            open.Activate();
            return;
        }
        _open = new WidgetCreatorWindow(app, layout, widget, saved);
        if (ScreenshotRunner.Active) _open.ShowActivated = false;
        _open.Show();
        if (!ScreenshotRunner.Active) _open.Activate();
    }

    private HudHost? Host => _app.Plugins.Find(PluginIds.SimRacing) is SimRacingPlugin { Hud: { } hud } ? hud : null;

    private RaceHudSettings S => _app.Config.SimRacing.Hud;

    private WidgetCreatorWindow(AppServices app, string layout, HudWidgetConfig? widget, Action<string> saved)
    {
        _app = app;
        _layoutName = layout;
        _saved = saved;
        _race = new PreviewSource(() => _app.Config.SimRacing.Hud);
        _race.Shape = Situation;
        _savedAs = widget?.Id;
        _w = widget?.Copy() ?? NewWidget();
        _w.Parts ??= CustomWidget.Starter();
        _savedLook = Look(_w);
        _pageKey = widget?.PageHotkey;
        _part = _w.Parts.FirstOrDefault()?.Id;
        _grid = CreatorGrid.Known(S.CreatorGrid);
        _gridShown = S.CreatorGridShown;

        Title = "Velocita · Widget creator";
        WindowChrome.SetWindowChrome(this, new WindowChrome { CaptionHeight = 38, ResizeBorderThickness = new Thickness(6), GlassFrameThickness = new Thickness(0), CornerRadius = ThemeManager.Round(0), UseAeroCaptionButtons = false });
        UseLayoutRounding = true;
        Resources[WindowScale.Key] = Transform.Identity;
        SetResourceReference(FontFamilyProperty, "UiFont");
        SetResourceReference(ForegroundProperty, "Text");
        SetResourceReference(BackgroundProperty, "Bg");
        SetResourceReference(BorderBrushProperty, "LineStrong");
        Hairline.Frame(this);
        FontSize = 13;
        TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);
        Icon = new BitmapImage(new Uri("pack://application:,,,/Core;component/Assets/Velocita.ico"));
        MinWidth = 1100;
        MinHeight = 680;
        var area = SystemParameters.WorkArea;
        Width = Math.Min(1460, area.Width);
        Height = Math.Min(900, area.Height);
        if (ScreenshotRunner.Active)
        {
            WindowStartupLocation = WindowStartupLocation.Manual;
            Left = -20000;
            Top = 0;
            Width = 1460;
            Height = 900;
        }
        else WindowStartupLocation = WindowStartupLocation.CenterScreen;

        _undo = Ui.LabeledButton("I.Undo", "Undo", Undo);
        _undo.ToolTip = "Undo (Ctrl+Z)";
        _redo = Ui.LabeledButton("I.Redo", "Redo", Redo);
        _redo.ToolTip = "Redo (Ctrl+Y)";
        _redo.Margin = new Thickness(6, 0, 0, 0);

        var root = new Grid();
        foreach (var h in new[] { new GridLength(38), GridLength.Auto, new GridLength(1, GridUnitType.Star) })
            root.RowDefinitions.Add(new RowDefinition { Height = h });
        root.SetResourceReference(Panel.BackgroundProperty, "WindowBg");
        var bar = CaptionBar();
        var tools = ToolBar();
        var body = Body();
        Grid.SetRow(tools, 1);
        Grid.SetRow(body, 2);
        root.Children.Add(bar);
        root.Children.Add(tools);
        root.Children.Add(body);
        Grid.SetRow(_modal, 1);
        Grid.SetRowSpan(_modal, 2);
        root.Children.Add(_modal);
        RenderOptions.SetClearTypeHint(root, ClearTypeHint.Enabled);
        Content = root;

        PreviewKeyDown += OnKey;
        _timer.Tick += (_, _) =>
        {
            if (_paused) return;
            _race.Advance(null);
            Draw();
            NextTile();
        };
        Loaded += (_, _) =>
        {
            BuildLibrary();
            Inspect();
            Draw();
            _timer.Start();
        };
        _stage.SizeChanged += (_, _) => Draw();
    }

    private HudWidgetConfig NewWidget()
    {
        var w = new HudWidgetConfig { Id = HudWidgetConfig.NewId(CustomWidget.Kind), Kind = CustomWidget.Kind, W = CustomWidget.StartW, H = CustomWidget.StartH, Anchor = HudAnchor.Center, Name = "My widget" };
        w.Parts = new List<HudWidgetConfig>();
        return w;
    }

    private static string Look(HudWidgetConfig w) => System.Text.Json.JsonSerializer.Serialize(w);

    private bool Unsaved => Look(_w) != _savedLook;

    private FrameworkElement CaptionBar()
    {
        var wordmark = new WordmarkText { Foreground = Brushes.White, LeadScale = 1.3, InkHeight = 12.5, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(13, 0, 0, 0) };
        wordmark.SetResourceReference(WordmarkText.LeadForegroundProperty, "NavAccent");
        var slash = new Border { Width = 1.5, Height = 14, Margin = new Thickness(11, 0, 10, 0), RenderTransform = new SkewTransform(-18, 0), VerticalAlignment = VerticalAlignment.Center };
        slash.SetResourceReference(Border.BackgroundProperty, "Accent");
        var name = new TextBlock { Text = "Widget creator", FontSize = 15, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center };
        name.SetResourceReference(TextBlock.ForegroundProperty, "AccentText");
        name.SetResourceReference(TextBlock.FontFamilyProperty, "DisplayFont");
        var brand = new StackPanel { Orientation = Orientation.Horizontal, Children = { wordmark, slash, name } };
        var min = Caption("CaptionButton", new CaptionGlyph { Kind = CaptionKind.Minimize }, "Minimize", () => WindowState = WindowState.Minimized);
        var max = Caption("CaptionButton", new CaptionGlyph { Kind = CaptionKind.Maximize }, "Maximize", () => WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized);
        var close = Caption("CloseCaptionButton", new CaptionGlyph { Kind = CaptionKind.Close }, "Close", Close);
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Top, Children = { min, max, close } };
        var bar = new DockPanel { LastChildFill = false, Height = 38 };
        DockPanel.SetDock(brand, Dock.Left);
        DockPanel.SetDock(buttons, Dock.Right);
        bar.Children.Add(brand);
        bar.Children.Add(buttons);
        return bar;
    }

    private static Button Caption(string style, UIElement glyph, string tip, Action click)
    {
        var b = new Button { Style = Ui.Res<Style>(style), Content = glyph, ToolTip = tip };
        System.Windows.Automation.AutomationProperties.SetName(b, tip);
        WindowChrome.SetIsHitTestVisibleInChrome(b, true);
        b.Click += (_, _) => click();
        return b;
    }

    private FrameworkElement ToolBar()
    {
        _name.Text = _w.Name ?? "My widget";
        System.Windows.Automation.AutomationProperties.SetName(_name, "Widget name");
        _name.TextChanged += (_, _) =>
        {
            string text = _name.Text.Trim();
            _w.Name = text.Length == 0 ? null : text;
        };
        _name.GotKeyboardFocus += (_, _) => Remember();
        var left = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Children = { _name } };
        _undo.Margin = new Thickness(12, 0, 0, 0);
        left.Children.Add(_undo);
        left.Children.Add(_redo);
        left.Children.Add(HistoryButton());
        var share = ShareButton();
        share.Margin = new Thickness(0, 0, Ui.GroupGap, 0);
        var cancel = new Button { Content = "Close", Margin = Ui.AfterButton };
        cancel.Click += (_, _) => Close();
        var save = Ui.LabeledButton("I.Check", "Save widget", Save, "PrimaryButton");
        var right = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Children = { share, cancel, save } };
        var dock = new DockPanel { LastChildFill = false, Height = 52, Margin = new Thickness(14, 0, 14, 0) };
        DockPanel.SetDock(left, Dock.Left);
        DockPanel.SetDock(right, Dock.Right);
        dock.Children.Add(left);
        dock.Children.Add(right);
        var host = Hairline.Frame(new Border { Child = dock }, Sides.Top | Sides.Bottom);
        host.SetResourceReference(Border.BorderBrushProperty, "Line");
        host.SetResourceReference(Border.BackgroundProperty, "Surface");
        SyncUndo();
        return host;
    }

    private FrameworkElement Body()
    {
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(SideWidth) });
        grid.ColumnDefinitions.Add(new ColumnDefinition());
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(InspectorWidth) });

        _search.Margin = new Thickness(0, 0, 0, 8);
        _search.TextChanged += (_, _) => BuildLibrary();
        var side = new StackPanel { Margin = new Thickness(14, 14, 14, 24) };
        side.Children.Add(Ui.SubHeader("Start from", first: true));
        side.Children.Add(StartFrom());
        side.Children.Add(Ui.SubHeader("Parts"));
        side.Children.Add(_search);
        side.Children.Add(_library);
        side.Children.Add(Ui.SubHeader("My widgets"));
        side.Children.Add(_mine);
        FillMine();
        var sideScroll = new ScrollViewer { Content = side, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
        var sideHost = Hairline.Frame(new Border { Child = sideScroll }, Sides.Right);
        sideHost.SetResourceReference(Border.BorderBrushProperty, "Line");
        sideHost.SetResourceReference(Border.BackgroundProperty, "Surface");
        grid.Children.Add(sideHost);

        var center = Center();
        Grid.SetColumn(center, 1);
        grid.Children.Add(center);

        var inspectorScroll = new ScrollViewer { Content = _inspector, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
        var inspectorHost = Hairline.Frame(new Border { Child = inspectorScroll }, Sides.Left);
        inspectorHost.SetResourceReference(Border.BorderBrushProperty, "Line");
        inspectorHost.SetResourceReference(Border.BackgroundProperty, "Surface");
        Grid.SetColumn(inspectorHost, 2);
        grid.Children.Add(inspectorHost);
        return grid;
    }

    private FrameworkElement Center()
    {
        var pause = Ui.LabeledButton("I.Pause", "Pause", () => { }, "GhostButton");
        pause.Click += (_, _) =>
        {
            _paused = !_paused;
            pause.Content = Ui.LabeledButton(_paused ? "I.Play" : "I.Pause", _paused ? "Play" : "Pause", () => { }).Content;
        };
        pause.ToolTip = "Stop or start the simulated race in the preview";
        var zoom = Ui.Combo(new[] { new Choice("fit", "Fit"), new Choice("0.5", "50%"), new Choice("1", "100%"), new Choice("2", "200%") }, "fit", c =>
        {
            _zoom = c.Id == "fit" ? 0 : double.Parse(c.Id!, System.Globalization.CultureInfo.InvariantCulture);
            Draw();
        }, 96);
        zoom.Margin = new Thickness(8, 0, 0, 0);
        var grid = GridControls();
        var situation = Ui.Combo(new[] { new Choice("race", "Racing"), new Choice("yellow", "Under yellow"), new Choice("pits", "In the pits"), new Choice("off", "Off track"), new Choice("garage", "In the garage") }, "race", c => _situation = c.Id ?? "race", 140);
        situation.ToolTip = "What the simulated race is doing";
        pause.Margin = new Thickness(8, 0, 0, 0);
        var row = new WrapPanel { Margin = new Thickness(16, 12, 16, 0), Children = { situation, PagePicker(), pause, zoom, grid } };

        _gridLayer.SetResourceReference(Shape.StrokeProperty, "Transparent");
        _edge.SetResourceReference(Border.BorderBrushProperty, "LineStrong");
        _edge.BorderThickness = Hairline.Edges();
        _board.Children.Add(_image);
        _board.Children.Add(_gridLayer);
        _board.Children.Add(_edge);
        _board.Children.Add(_frames);
        _board.HorizontalAlignment = HorizontalAlignment.Center;
        _board.VerticalAlignment = VerticalAlignment.Center;
        _stage.Children.Add(_board);
        _stage.MouseLeftButtonDown += (_, e) =>
        {
            if (e.Handled) return;
            _part = null;
            Inspect();
            DrawFrames();
        };
        HookBoard();
        var well = Hairline.Frame(new Border { Child = _stage, CornerRadius = ThemeManager.Round(8), Margin = new Thickness(16, 12, 16, 0), ClipToBounds = true });
        well.SetResourceReference(Border.BorderBrushProperty, "Line");

        _sizeNote.SetResourceReference(TextBlock.ForegroundProperty, "TextMuted");
        _sizeNote.FontSize = 12;
        _sizeNote.Margin = new Thickness(18, 8, 16, 12);

        var panel = new Grid();
        foreach (var h in new[] { GridLength.Auto, new GridLength(1, GridUnitType.Star), GridLength.Auto })
            panel.RowDefinitions.Add(new RowDefinition { Height = h });
        Grid.SetRow(well, 1);
        Grid.SetRow(_sizeNote, 2);
        panel.Children.Add(row);
        panel.Children.Add(well);
        panel.Children.Add(_sizeNote);
        return panel;
    }

    private void BuildLibrary()
    {
        _library.Children.Clear();
        _tileQueue.Clear();
        string find = _search.Text.Trim();
        bool any = false;
        void Group(string name, IEnumerable<HudWidgetDef> defs)
        {
            var shown = defs.Where(d => find.Length == 0 || d.Name.Contains(find, StringComparison.OrdinalIgnoreCase) || d.Description.Contains(find, StringComparison.OrdinalIgnoreCase)).ToList();
            if (shown.Count == 0) return;
            any = true;
            var head = Ui.Text(name, "Caption");
            head.FontWeight = FontWeights.SemiBold;
            head.Margin = new Thickness(2, 8, 0, 6);
            _library.Children.Add(head);
            var tiles = new WrapPanel();
            foreach (var def in shown) tiles.Children.Add(Tile(def));
            _library.Children.Add(tiles);
        }
        foreach (var (name, defs) in HudElements.Groups) Group(name, defs);
        Group("Whole overlays", CustomWidget.Pieces);
        if (!any) _library.Children.Add(Ui.Text("No part matches that.", "Caption"));
    }

    private FrameworkElement Tile(HudWidgetDef def)
    {
        if (!_tiles.TryGetValue(def.Kind, out var image) || image.Parent is not null)
        {
            var had = image?.Source;
            image = new Image { Height = TileImage, Stretch = Stretch.Uniform, StretchDirection = StretchDirection.DownOnly, Source = had };
            _tiles[def.Kind] = image;
        }
        if (image.Source is null) _tileQueue.Enqueue(def);
        var name = TextFit.TipWhenTrimmed(new TextBlock { Text = def.Name, FontSize = 12, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 6, 0, 0) });
        name.SetResourceReference(TextBlock.ForegroundProperty, "Heading");
        var face = new StackPanel { Children = { image, name } };
        var b = new Button { Style = Ui.Res<Style>("SoftButton"), Content = face, Width = TileWidth, Height = 96, Padding = new Thickness(8), Margin = new Thickness(0, 0, 6, 6), HorizontalContentAlignment = HorizontalAlignment.Stretch, ToolTip = def.Description };
        System.Windows.Automation.AutomationProperties.SetName(b, "Add " + def.Name);
        b.Click += (_, _) => AddPart(def);
        return b;
    }

    private void NextTile()
    {
        if (_tileQueue.Count == 0 || Host is not { } host) return;
        var def = _tileQueue.Dequeue();
        if (!_tiles.TryGetValue(def.Kind, out var image) || image.Source is not null) return;
        try
        {
            double roomW = TileWidth - 16, roomH = TileImage;
            double dpi = VisualTreeHelper.GetDpi(this).DpiScaleX;
            if (HudElements.Is(def.Kind))
            {
                var look = _app.Config.SimRacing.Hud.Appearance;
                float scale = (float)(Math.Min(roomW / ElementIcons.W, roomH / ElementIcons.H) * dpi);
                using var surface = new Core.Overlay.DibSurface();
                var g = surface.Ensure(new System.Drawing.Size((int)Math.Ceiling(ElementIcons.W * scale), (int)Math.Ceiling(ElementIcons.H * scale)));
                g.Clear(System.Drawing.Color.Transparent);
                _tilePainter.Begin(g, scale, new System.Drawing.SizeF(ElementIcons.W, ElementIcons.H), HudPalette.Of(look), look);
                ElementIcons.Draw(_tilePainter, def.Kind);
                _tilePainter.End(surface.Dc, surface.Size);
                image.Source = Frozen(surface.Bitmap!, dpi, null);
            }
            else
            {
                var config = new HudWidgetConfig { Id = "creator-" + def.Kind, Kind = def.Kind, W = def.W, H = def.H, Background = def.Background };
                double size = Math.Max(Math.Min(roomW / def.W, roomH / def.H), Math.Min(0.6, roomW / def.W));
                host.RenderPreview(config, _race.Race, _tilePainter, (float)(size * dpi), ref _tileBitmap);
                image.Source = Frozen(_tileBitmap!, dpi, (int)(roomH * dpi));
            }
        }
        catch (Exception ex) { App.LogError(ex); }
    }

    private static BitmapSource Frozen(System.Drawing.Bitmap bitmap, double dpi, int? tallest = null)
    {
        if (tallest is { } most && bitmap.Height > most)
        {
            using var top = bitmap.Clone(new System.Drawing.Rectangle(0, 0, bitmap.Width, most), bitmap.PixelFormat);
            return Frozen(top, dpi);
        }
        var data = bitmap.LockBits(new System.Drawing.Rectangle(0, 0, bitmap.Width, bitmap.Height), System.Drawing.Imaging.ImageLockMode.ReadOnly, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
        try
        {
            var source = BitmapSource.Create(bitmap.Width, bitmap.Height, 96 * dpi, 96 * dpi, PixelFormats.Pbgra32, null, data.Scan0, data.Stride * bitmap.Height, data.Stride);
            source.Freeze();
            return source;
        }
        finally { bitmap.UnlockBits(data); }
    }

    private void Draw()
    {
        if (!IsLoaded) return;
        if (Host is not { } host)
        {
            _sizeNote.Text = "The preview needs the Sim Racing Tools plugin on.";
            return;
        }
        double roomW = Math.Max(60, _stage.ActualWidth - StagePad * 2), roomH = Math.Max(60, _stage.ActualHeight - StagePad * 2);
        _k = _heldZoom > 0 ? _heldZoom : _zoom > 0 ? _zoom : Math.Clamp(Math.Min(roomW / _w.W, roomH / _w.H), 0.25, 3);
        double dpi = VisualTreeHelper.GetDpi(this).DpiScaleX;
        try
        {
            CustomPages.Editing(_w.Id, _editPage);
            host.RenderPreview(_w, _race.Race, _painter, (float)(_k * dpi), ref _bitmap);
            var bitmap = _bitmap!;
            if (_target is null || _target.PixelWidth != bitmap.Width || _target.PixelHeight != bitmap.Height)
            {
                _target = new WriteableBitmap(bitmap.Width, bitmap.Height, 96 * dpi, 96 * dpi, PixelFormats.Pbgra32, null);
                _image.Source = _target;
            }
            var data = bitmap.LockBits(new System.Drawing.Rectangle(0, 0, bitmap.Width, bitmap.Height), System.Drawing.Imaging.ImageLockMode.ReadOnly, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
            try { _target.WritePixels(new Int32Rect(0, 0, bitmap.Width, bitmap.Height), data.Scan0, data.Stride * bitmap.Height, data.Stride); }
            finally { bitmap.UnlockBits(data); }
            _image.Opacity = _w.Opacity / 100.0;
        }
        catch (Exception ex)
        {
            _sizeNote.Text = "Couldn't draw the preview: " + ex.Message;
            App.LogError(ex);
            return;
        }
        double width = _w.W * _k, height = _w.H * _k;
        _board.Width = _image.Width = _gridLayer.Width = _edge.Width = width;
        _board.Height = _image.Height = _gridLayer.Height = _edge.Height = height;
        DrawGrid();
        DrawBackdrop(width, height);
        DrawFrames();
        string grid = _grid > 0 ? $" · snap {_grid} px" : "";
        _sizeNote.Text = $"{_w.W:0} × {_w.H:0} px · {_k * 100:0}%{grid} · {(_w.Parts?.Count ?? 0)} of {HudWidgetConfig.MaxParts} parts";
    }

    private void Situation(TelemetryFrame f)
    {
        switch (_situation)
        {
            case "yellow":
                f.Flags |= RaceFlags.Yellow | RaceFlags.Caution;
                break;
            case "pits":
                f.OnPitRoad = true;
                f.PlayerSurface = TrackSurface.InPitStall;
                f.Warnings |= EngineWarnings.PitLimiter;
                f.Speed = 16;
                break;
            case "off":
                f.PlayerSurface = TrackSurface.OffTrack;
                break;
            case "garage":
                f.IsInGarage = true;
                f.IsOnTrack = false;
                f.Speed = 0;
                break;
        }
    }

    private double _gridFor = -1;

    private void DrawGrid()
    {
        int every = CreatorGrid.LineEvery(_grid, _k, 12);
        double step = _grid * _k * every;
        if (_grid <= 0 || !_gridShown || every <= 0)
        {
            _gridLayer.Fill = null;
            _gridFor = -1;
            return;
        }
        if (Math.Abs(_gridFor - step) < 0.01) return;
        _gridFor = step;
        var lines = new GeometryGroup();
        lines.Children.Add(new RectangleGeometry(new Rect(0, 0, 1, step)));
        lines.Children.Add(new RectangleGeometry(new Rect(0, 0, step, 1)));
        var drawing = new DrawingGroup();
        drawing.Children.Add(new GeometryDrawing(Brushes.Transparent, null, new RectangleGeometry(new Rect(0, 0, step, step))));
        drawing.Children.Add(new GeometryDrawing(Ui.Res<Brush>("GridLine"), null, lines));
        _gridLayer.Fill = new DrawingBrush(drawing) { TileMode = TileMode.Tile, Viewport = new Rect(0, 0, step, step), ViewportUnits = BrushMappingMode.Absolute, Viewbox = new Rect(0, 0, step, step), ViewboxUnits = BrushMappingMode.Absolute };
    }

    private string _backdropFor = "";

    private void DrawBackdrop(double width, double height)
    {
        double cell = (_grid > 0 ? _grid : 8) * _k;
        while (cell < 8) cell *= 2;
        double big = cell * 4;
        double left = (_stage.ActualWidth - width) / 2, top = (_stage.ActualHeight - height) / 2;
        double ox = ((left % big) + big) % big, oy = ((top % big) + big) % big;
        string key = $"{cell:0.###}|{ox:0.#}|{oy:0.#}";
        if (key == _backdropFor) return;
        _backdropFor = key;
        _stage.Background = Backdrop(cell, ox, oy);
    }

    internal static Brush Backdrop(double cell, double ox = 0, double oy = 0)
    {
        double big = cell * 4;
        var fine = new GeometryGroup();
        for (int i = 0; i < 4; i++)
        {
            fine.Children.Add(new RectangleGeometry(new Rect(i * cell, 0, 1, big)));
            fine.Children.Add(new RectangleGeometry(new Rect(0, i * cell, big, 1)));
        }
        var major = new GeometryGroup();
        major.Children.Add(new RectangleGeometry(new Rect(0, 0, 1, big)));
        major.Children.Add(new RectangleGeometry(new Rect(0, 0, big, 1)));
        var drawing = new DrawingGroup();
        drawing.Children.Add(new GeometryDrawing(Ui.Res<Brush>("Bg"), null, new RectangleGeometry(new Rect(0, 0, big, big))));
        drawing.Children.Add(new GeometryDrawing(Ui.Res<Brush>("GridLine"), null, fine));
        drawing.Children.Add(new GeometryDrawing(Ui.Res<Brush>("Line"), null, major));
        var brush = new DrawingBrush(drawing) { TileMode = TileMode.Tile, Viewport = new Rect(ox, oy, big, big), ViewportUnits = BrushMappingMode.Absolute, Viewbox = new Rect(0, 0, big, big), ViewboxUnits = BrushMappingMode.Absolute };
        brush.Freeze();
        return brush;
    }

    private Rect BoxOf(HudWidgetConfig part) => new(part.X * _w.W * _k, part.Y * _w.H * _k, part.W * _w.W * _k, part.H * _w.H * _k);

    private void DrawFrames()
    {
        _frames.Children.Clear();
        _marquee.SetResourceReference(Shape.StrokeProperty, "Accent");
        _marquee.SetResourceReference(Shape.FillProperty, "AccentSoft");
        _frames.Children.Add(_marquee);
        if (_w.Parts is not { } parts) return;
        foreach (var group in parts.Where(p => p.Group is not null && Here(p)).GroupBy(p => p.Group))
        {
            if (!group.All(p => _picks.Contains(p.Id))) continue;
            var all = group.Select(BoxOf).Aggregate(Rect.Union);
            all.Inflate(4, 4);
            var outline = new Rectangle { Width = all.Width, Height = all.Height, StrokeThickness = 1, StrokeDashArray = new DoubleCollection { 5, 3 }, SnapsToDevicePixels = true };
            outline.SetResourceReference(Shape.StrokeProperty, "Accent");
            Canvas.SetLeft(outline, all.X);
            Canvas.SetTop(outline, all.Y);
            _frames.Children.Add(outline);
        }
        foreach (var part in parts)
        {
            if (!Here(part)) continue;
            var box = BoxOf(part);
            bool picked = _picks.Contains(part.Id);
            var frame = new Rectangle
            {
                Width = Math.Max(1, box.Width), Height = Math.Max(1, box.Height),
                StrokeThickness = picked ? 1.5 : Hairline.Width, StrokeDashArray = picked ? null : new DoubleCollection { 3, 3 },
                Opacity = part.Hidden ? 0.35 : picked ? 1 : 0.6, SnapsToDevicePixels = true,
            };
            frame.SetResourceReference(Shape.StrokeProperty, picked ? "Accent" : "InputEdge");
            Canvas.SetLeft(frame, box.X);
            Canvas.SetTop(frame, box.Y);
            _frames.Children.Add(frame);
            if (PartRules.Tag(part.ShowWhen) is { Length: > 0 } tag && box.Width > 40)
            {
                var label = new TextBlock { Text = tag, FontSize = 10, Padding = new Thickness(4, 1, 4, 1) };
                label.SetResourceReference(TextBlock.ForegroundProperty, "Text");
                var chip = new Border { Child = label, CornerRadius = ThemeManager.Round(3) };
                chip.SetResourceReference(Border.BackgroundProperty, "Bg");
                chip.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                Canvas.SetLeft(chip, box.Right - chip.DesiredSize.Width - 2);
                Canvas.SetTop(chip, box.Y + 2);
                _frames.Children.Add(chip);
            }
            if (!picked || part.Locked || _picks.Count > 1) continue;
            foreach (var (point, _) in Handles(box))
            {
                var handle = new Rectangle { Width = Handle, Height = Handle, RadiusX = 2, RadiusY = 2, StrokeThickness = Hairline.Width };
                handle.SetResourceReference(Shape.FillProperty, "Accent");
                handle.SetResourceReference(Shape.StrokeProperty, "Bg");
                Canvas.SetLeft(handle, point.X - Handle / 2);
                Canvas.SetTop(handle, point.Y - Handle / 2);
                _frames.Children.Add(handle);
            }
        }
    }

    private const int L = 1, T = 2, R = 4, B = 8;

    private static IEnumerable<(Point At, int Edges)> Handles(Rect box)
    {
        double cx = box.X + box.Width / 2, cy = box.Y + box.Height / 2;
        yield return (new Point(box.Left, box.Top), L | T);
        yield return (new Point(cx, box.Top), T);
        yield return (new Point(box.Right, box.Top), R | T);
        yield return (new Point(box.Right, cy), R);
        yield return (new Point(box.Right, box.Bottom), R | B);
        yield return (new Point(cx, box.Bottom), B);
        yield return (new Point(box.Left, box.Bottom), L | B);
        yield return (new Point(box.Left, cy), L);
    }

    private HudWidgetConfig? Picked() => _picks.Count == 1 ? _w.Parts?.FirstOrDefault(p => p.Id == _part) : null;

    private int HandleAt(Point at)
    {
        if (Picked() is not { Locked: false } part) return 0;
        foreach (var (point, edges) in Handles(BoxOf(part)))
            if (Math.Abs(at.X - point.X) <= Handle && Math.Abs(at.Y - point.Y) <= Handle) return edges;
        return 0;
    }

    private HudWidgetConfig? PartAt(Point at)
    {
        if (_w.Parts is not { } parts) return null;
        for (int i = parts.Count - 1; i >= 0; i--)
            if (Here(parts[i]) && BoxOf(parts[i]).Contains(at)) return parts[i];
        return null;
    }

    private static Cursor CursorFor(int edges) => edges switch
    {
        L | T or R | B => Cursors.SizeNWSE,
        R | T or L | B => Cursors.SizeNESW,
        L or R => Cursors.SizeWE,
        T or B => Cursors.SizeNS,
        _ => Cursors.SizeAll,
    };

    private void HookBoard()
    {
        _board.MouseMove += (_, e) =>
        {
            var at = e.GetPosition(_board);
            if (_marqueeFrom is { } from)
            {
                var r = new Rect(from, at);
                _marquee.Visibility = Visibility.Visible;
                _marquee.Width = r.Width;
                _marquee.Height = r.Height;
                Canvas.SetLeft(_marquee, r.X);
                Canvas.SetTop(_marquee, r.Y);
                return;
            }
            if (_press is not { } press)
            {
                int edges = HandleAt(at);
                _board.Cursor = edges != 0 ? CursorFor(edges) : PartAt(at) is { Locked: false } ? Cursors.SizeAll : Cursors.Arrow;
                return;
            }
            if (!press.Moved && (at - press.From).Length < 3) return;
            if (!press.Moved) Remember();
            _press = press with { Moved = true };
            if (_w.Parts?.FirstOrDefault(p => p.Id == press.Id) is not { } part) return;
            var delta = at - press.From;
            if (press.Edges != 0) Resize(part, press.Start, press.Edges, delta);
            else
            {
                Move(part, press.Start, delta);
                if (_groupStart is { Count: > 1 } group) MoveGroup(part, press.Start, group);
            }
            Draw();
        };
        _board.MouseLeftButtonDown += (_, e) =>
        {
            e.Handled = true;
            Keyboard.Focus(_board);
            var at = e.GetPosition(_board);
            bool adding = Keyboard.Modifiers.HasFlag(ModifierKeys.Shift) || Keyboard.Modifiers.HasFlag(ModifierKeys.Control);
            int edges = adding ? 0 : HandleAt(at);
            var part = edges != 0 ? Picked() : PartAt(at);
            if (part is null)
            {
                if (!adding) _picks.Clear();
                _marqueeFrom = at;
                _board.CaptureMouse();
                Inspect();
                DrawFrames();
                return;
            }
            if (adding)
            {
                if (!_picks.Remove(part.Id)) _picks.Add(part.Id);
                Inspect();
                DrawFrames();
                return;
            }
            if (!_picks.Contains(part.Id))
            {
                PickWithGroup(part);
                Inspect();
                DrawFrames();
            }
            else if (_picks[^1] != part.Id)
            {
                _picks.Remove(part.Id);
                _picks.Add(part.Id);
            }
            if (part.Locked) return;
            var box = BoxOf(part);
            _groupStart = edges == 0 ? Selection().Where(p => !p.Locked).ToDictionary(p => p.Id, p => new Rect(p.X * _w.W, p.Y * _w.H, p.W * _w.W, p.H * _w.H)) : null;
            _press = (part.Id, edges, at, new Rect(box.X / _k, box.Y / _k, box.Width / _k, box.Height / _k), false);
            _board.CaptureMouse();
        };
        _board.MouseLeftButtonUp += (_, e) =>
        {
            if (_marqueeFrom is { } from)
            {
                _marqueeFrom = null;
                _marquee.Visibility = Visibility.Collapsed;
                if (_board.IsMouseCaptured) _board.ReleaseMouseCapture();
                var r = new Rect(from, e.GetPosition(_board));
                if (r.Width > 3 || r.Height > 3)
                    foreach (var p in _w.Parts ?? new())
                        if (!p.Hidden && Here(p) && r.IntersectsWith(BoxOf(p)) && !_picks.Contains(p.Id)) _picks.Add(p.Id);
                Inspect();
                DrawFrames();
                return;
            }
            if (_press is not { } press) return;
            _press = null;
            _groupStart = null;
            if (_board.IsMouseCaptured) _board.ReleaseMouseCapture();
            if (!press.Moved) return;
            if (_picks.Count == 1 && _w.Parts?.FirstOrDefault(x => x.Id == press.Id) is { } moved && Nudge(moved)) Draw();
            Inspect();
        };
        _board.LostMouseCapture += (_, _) =>
        {
            _press = null;
            _groupStart = null;
            if (_marqueeFrom is null) return;
            _marqueeFrom = null;
            _marquee.Visibility = Visibility.Collapsed;
        };
        _board.Focusable = true;
        _board.FocusVisualStyle = null;
    }

    private void Move(HudWidgetConfig part, Rect start, Vector delta)
    {
        bool free = Keyboard.Modifiers.HasFlag(ModifierKeys.Alt);
        double x = Math.Clamp(start.X + delta.X / _k, 0, _w.W - start.Width), y = Math.Clamp(start.Y + delta.Y / _k, 0, _w.H - start.Height);
        if (!free)
        {
            x = SnapEdge(OnGrid(x), start.Width, Edges(part, true));
            y = SnapEdge(OnGrid(y), start.Height, Edges(part, false));
        }
        part.X = Math.Round(Math.Clamp(x, 0, _w.W - start.Width)) / _w.W;
        part.Y = Math.Round(Math.Clamp(y, 0, _w.H - start.Height)) / _w.H;
        part.ClampPart();
    }

    private void MoveGroup(HudWidgetConfig lead, Rect leadStart, Dictionary<string, Rect> group)
    {
        double dx = lead.X * _w.W - leadStart.X, dy = lead.Y * _w.H - leadStart.Y;
        double left = group.Values.Min(r => r.Left), top = group.Values.Min(r => r.Top), right = group.Values.Max(r => r.Right), bottom = group.Values.Max(r => r.Bottom);
        dx = Math.Clamp(dx, -left, _w.W - right);
        dy = Math.Clamp(dy, -top, _w.H - bottom);
        foreach (var p in _w.Parts ?? new())
        {
            if (!group.TryGetValue(p.Id, out var start)) continue;
            p.X = Math.Round(start.X + dx) / _w.W;
            p.Y = Math.Round(start.Y + dy) / _w.H;
            p.ClampPart();
        }
    }

    private void Resize(HudWidgetConfig part, Rect start, int edges, Vector delta)
    {
        bool free = Keyboard.Modifiers.HasFlag(ModifierKeys.Alt);
        var (minW, minH) = CustomWidget.MinFraction(part, _w.W, _w.H);
        double minPxW = minW * _w.W, minPxH = minH * _w.H;
        double left = start.Left, top = start.Top, right = start.Right, bottom = start.Bottom;
        double Fix(double v, bool across) => free ? v : SnapLine(OnGrid(v), Edges(part, across));
        if ((edges & L) != 0) left = Math.Clamp(Fix(start.Left + delta.X / _k, true), 0, right - minPxW);
        if ((edges & R) != 0) right = Math.Clamp(Fix(start.Right + delta.X / _k, true), left + minPxW, _w.W);
        if ((edges & T) != 0) top = Math.Clamp(Fix(start.Top + delta.Y / _k, false), 0, bottom - minPxH);
        if ((edges & B) != 0) bottom = Math.Clamp(Fix(start.Bottom + delta.Y / _k, false), top + minPxH, _w.H);
        part.X = Math.Round(left) / _w.W;
        part.Y = Math.Round(top) / _w.H;
        part.W = (Math.Round(right) - Math.Round(left)) / _w.W;
        part.H = (Math.Round(bottom) - Math.Round(top)) / _w.H;
        part.ClampPart();
    }

    private double OnGrid(double v) => _grid > 0 ? Math.Round(v / _grid) * _grid : v;

    private List<double> Edges(HudWidgetConfig moving, bool across)
    {
        double size = across ? _w.W : _w.H;
        var edges = new List<double> { 0, size };
        foreach (var p in _w.Parts ?? new())
        {
            if (p == moving || p.Hidden || !Here(p)) continue;
            double start = (across ? p.X : p.Y) * size, end = start + (across ? p.W : p.H) * size;
            edges.Add(start);
            edges.Add(end);
            edges.Add(start - 4);
            edges.Add(end + 4);
        }
        return edges;
    }

    private static double SnapEdge(double start, double length, List<double> edges)
    {
        double best = start, gap = SnapReach;
        foreach (var e in edges)
        {
            if (Math.Abs(e - start) < gap) { gap = Math.Abs(e - start); best = e; }
            if (Math.Abs(e - (start + length)) < gap) { gap = Math.Abs(e - (start + length)); best = e - length; }
        }
        return best;
    }

    private static double SnapLine(double at, List<double> edges)
    {
        double best = at, gap = SnapReach;
        foreach (var e in edges)
            if (Math.Abs(e - at) < gap) { gap = Math.Abs(e - at); best = e; }
        return best;
    }

    private void OnKey(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape && _confirm is not null) { e.Handled = true; CloseModal(false); return; }
        bool typing = Keyboard.FocusedElement is TextBox;
        bool ctrl = Keyboard.Modifiers.HasFlag(ModifierKeys.Control);
        if (ctrl && e.Key == Key.Z && !typing) { e.Handled = true; Undo(); return; }
        if (ctrl && e.Key == Key.Y && !typing) { e.Handled = true; Redo(); return; }
        if (ctrl && e.Key == Key.S) { e.Handled = true; Save(); return; }
        if (ctrl && e.Key == Key.V && !typing) { e.Handled = true; PasteClip(); return; }
        if (typing) return;
        if (ctrl && e.Key == Key.A) { e.Handled = true; _picks.Clear(); _picks.AddRange((_w.Parts ?? new()).Where(p => !p.Hidden && Here(p)).Select(p => p.Id)); Inspect(); DrawFrames(); return; }
        if (e.Key == Key.Escape && _picks.Count > 0) { e.Handled = true; _picks.Clear(); Inspect(); DrawFrames(); return; }
        var picked = Selection();
        if (picked.Count == 0) return;
        if (ctrl && e.Key == Key.C) { e.Handled = true; CopyParts(picked); return; }
        if (ctrl && e.Key == Key.X) { e.Handled = true; CopyParts(picked); RemoveMany(picked); return; }
        if (ctrl && e.Key == Key.D) { e.Handled = true; Paste(picked); return; }
        if (ctrl && e.Key == Key.G) { e.Handled = true; if (Keyboard.Modifiers.HasFlag(ModifierKeys.Shift)) UngroupPicked(); else GroupPicked(); return; }
        if (e.Key is Key.Delete or Key.Back) { e.Handled = true; RemoveMany(picked); return; }
        var free = picked.Where(p => !p.Locked).ToList();
        if (free.Count == 0) return;
        double step = Keyboard.Modifiers.HasFlag(ModifierKeys.Shift) ? 10 : 1;
        var (dx, dy) = e.Key switch { Key.Left => (-step, 0.0), Key.Right => (step, 0.0), Key.Up => (0.0, -step), Key.Down => (0.0, step), _ => (0.0, 0.0) };
        if (dx == 0 && dy == 0) return;
        e.Handled = true;
        Remember();
        double left = free.Min(p => p.X * _w.W), top = free.Min(p => p.Y * _w.H), right = free.Max(p => (p.X + p.W) * _w.W), bottom = free.Max(p => (p.Y + p.H) * _w.H);
        dx = Math.Clamp(dx, -left, _w.W - right);
        dy = Math.Clamp(dy, -top, _w.H - bottom);
        foreach (var p in free)
        {
            p.X = Math.Round(p.X * _w.W + dx) / _w.W;
            p.Y = Math.Round(p.Y * _w.H + dy) / _w.H;
            p.ClampPart();
        }
        Edited(inspect: false);
        Inspect();
    }

    private void Remember()
    {
        _undoStack.Add(_w.Copy());
        if (_undoStack.Count > 100) _undoStack.RemoveAt(0);
        _redoStack.Clear();
        SyncUndo();
    }

    private void Undo()
    {
        if (_undoStack.Count == 0) return;
        _redoStack.Add(_w.Copy());
        _w = _undoStack[^1];
        _undoStack.RemoveAt(_undoStack.Count - 1);
        Restored();
    }

    private void Redo()
    {
        if (_redoStack.Count == 0) return;
        _undoStack.Add(_w.Copy());
        _w = _redoStack[^1];
        _redoStack.RemoveAt(_redoStack.Count - 1);
        Restored();
    }

    private const string SharePrefix = CreatorWidgetFile.SharePrefix;

    private void Share()
    {
        string code = CreatorWidgetFile.Code(_w);
        try
        {
            Clipboard.SetText(code);
            _app.Notify("Share code copied", "Anyone with Velocita can paste it into Open shared.", NoticeKind.Success);
        }
        catch (Exception ex)
        {
            App.LogError(ex);
            _app.Notify("Couldn't copy the code", "Another program is holding the clipboard. Try again.", NoticeKind.Warning);
        }
    }

    private static HudWidgetConfig? ReadShare(string text)
    {
        text = text.Trim();
        return text.StartsWith(SharePrefix, StringComparison.Ordinal) ? CreatorWidgetFile.Read(text) : null;
    }

    private async Task OpenShared()
    {
        var box = new TextBox { TextWrapping = TextWrapping.Wrap, AcceptsReturn = false, Height = 90, VerticalContentAlignment = VerticalAlignment.Top };
        System.Windows.Automation.AutomationProperties.SetName(box, "Share code");
        try { if (Clipboard.ContainsText() && Clipboard.GetText().Trim().StartsWith(SharePrefix, StringComparison.Ordinal)) box.Text = Clipboard.GetText().Trim(); }
        catch (Exception ex) { App.LogError(ex); }
        var cancel = new Button { Content = "Cancel", Margin = Ui.AfterButton };
        cancel.Click += (_, _) => CloseModal(false);
        var ok = new Button { Content = "Open", Style = Ui.Res<Style>("PrimaryButton") };
        ok.Click += (_, _) => CloseModal(true);
        var task = ShowModal(Ui.Dialog(this, "Open a shared widget", "Paste a share code. It replaces what's in the creator now; Undo brings it back.", box, new StackPanel { Children = { cancel, ok } }, width: 460));
        box.Focus();
        if (!await task) return;
        if (ReadShare(box.Text) is not { } shared)
        {
            _app.Notify("That isn't a widget code", "Share codes start with " + SharePrefix + " and come from Share in the widget creator.", NoticeKind.Warning);
            return;
        }
        UseShared(shared);
    }

    private void FillMine()
    {
        _mine.Children.Clear();
        var mine = (S.Layout(_layoutName) ?? S.Layouts.FirstOrDefault())?.Widgets.Where(x => x.Kind == CustomWidget.Kind).ToList() ?? new();
        if (mine.Count == 0)
        {
            _mine.Children.Add(Ui.EmptyState("I.Layers", "No saved widgets", "Widgets you save show here."));
            return;
        }
        foreach (var widget in mine)
        {
            bool here = widget.Id == _savedAs;
            var name = TextFit.TipWhenTrimmed(new TextBlock { Text = widget.Name ?? "My widget", TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center });
            var count = Ui.Text(RaceFormat.Count(widget.Parts?.Count ?? 0, "part"), "Caption");
            count.VerticalAlignment = VerticalAlignment.Center;
            var line = new DockPanel();
            DockPanel.SetDock(count, Dock.Right);
            line.Children.Add(count);
            line.Children.Add(name);
            var b = new Button { Content = line, HorizontalContentAlignment = HorizontalAlignment.Stretch, Margin = new Thickness(0, 0, 0, Ui.InlineGap) };
            Ui.SetToggled(b, here);
            b.Click += (_, _) => _ = OpenMine(widget);
            _mine.Children.Add(b);
        }
    }

    private async Task OpenMine(HudWidgetConfig widget)
    {
        if (widget.Id == _savedAs) return;
        if (Unsaved && !await Confirm("Discard your changes?", "The widget you're building has changes that aren't saved.", "Discard", danger: true)) return;
        _w = widget.Copy();
        _w.Parts ??= new();
        _savedAs = widget.Id;
        _pageKey = widget.PageHotkey;
        _savedLook = Look(_w);
        _undoStack.Clear();
        _redoStack.Clear();
        _part = null;
        _name.Text = _w.Name ?? "";
        SyncUndo();
        Edited();
        FillMine();
    }

    private void Restored()
    {
        SetEditPage(_editPage);
        if (_w.Parts?.All(p => p.Id != _part) != false) _part = _w.Parts?.FirstOrDefault()?.Id;
        _name.Text = _w.Name ?? "";
        SyncUndo();
        Edited();
    }

    private void SyncUndo()
    {
        _undo.IsEnabled = _undoStack.Count > 0;
        _redo.IsEnabled = _redoStack.Count > 0;
    }

    private void Edited(bool inspect = true)
    {
        _w.Clamp();
        SyncPagePicker();
        Draw();
        if (inspect) Inspect();
    }

    private void AddPart(HudWidgetDef def)
    {
        var parts = _w.Parts ??= new();
        if (parts.Count >= HudWidgetConfig.MaxParts)
        {
            _app.Notify("Widget is full", $"A widget holds up to {HudWidgetConfig.MaxParts} parts.", NoticeKind.Info);
            return;
        }
        Remember();
        var probe = new HudWidgetConfig { Kind = def.Kind };
        var (minW, minH) = CustomWidget.MinFraction(probe, _w.W, _w.H);
        double pw = Math.Clamp(def.W / Math.Max(1, _w.W), minW, 1), ph = Math.Clamp(def.H / Math.Max(1, _w.H), minH, 1);
        if (pw >= 1 && ph >= 1 && parts.Count > 0) { pw = Math.Max(minW, 0.5); ph = Math.Max(minH, 0.5); }
        var (x, y) = FreeSpot(parts, pw, ph);
        var part = CustomWidget.Part(def.Kind, x, y, pw, ph);
        if (CustomPages.Count(_w) > 1) part.Page = _editPage + 1;
        parts.Add(part);
        _part = part.Id;
        Edited();
    }

    private static List<HudWidgetConfig>? _clip;

    private void CopyPart(HudWidgetConfig part) => CopyParts(new[] { part });

    private void CopyParts(IReadOnlyCollection<HudWidgetConfig> parts)
    {
        _clip = parts.Select(p => p.Copy()).ToList();
        _app.Notify(parts.Count == 1 ? "Copied the part" : "Copied " + RaceFormat.Count(parts.Count, "part"), "Press Ctrl+V to paste, here or in another widget.", NoticeKind.Info);
    }

    private void RemoveMany(IReadOnlyCollection<HudWidgetConfig> parts)
    {
        if (_w.Parts is not { } list || parts.Count == 0) return;
        if (parts.Count == 1) { Remove(parts.First()); return; }
        Remember();
        foreach (var p in parts) list.Remove(p);
        _picks.Clear();
        Edited();
        _app.Notify("Removed " + RaceFormat.Count(parts.Count, "part"), "Undo puts them back.", NoticeKind.Info, action: new NoticeAction("Undo", Undo));
    }

    private void PasteClip()
    {
        if (_clip is { Count: > 0 } clip) Paste(clip);
    }

    private void Paste(IEnumerable<HudWidgetConfig> source)
    {
        var parts = _w.Parts ??= new();
        if (parts.Count >= HudWidgetConfig.MaxParts)
        {
            _app.Notify("Widget is full", $"A widget holds up to {HudWidgetConfig.MaxParts} parts.", NoticeKind.Info);
            return;
        }
        Remember();
        var pasted = new List<string>();
        var copies = new List<HudWidgetConfig>();
        foreach (var from in source.ToList().Take(HudWidgetConfig.MaxParts - parts.Count))
        {
            var copy = from.Copy();
            copies.Add(copy);
            copy.Id = HudWidgetConfig.NewId(copy.Kind);
            copy.Locked = false;
            copy.W = Math.Min(copy.W, 1);
            copy.H = Math.Min(copy.H, 1);
            copy.X = Math.Clamp(copy.X + 8 / Math.Max(1, _w.W), 0, 1 - copy.W);
            copy.Y = Math.Clamp(copy.Y + 8 / Math.Max(1, _w.H), 0, 1 - copy.H);
            parts.Add(copy);
            pasted.Add(copy.Id);
        }
        CreatorGroups.Renumber(copies);
        if (pasted.Count == 1 && parts.FirstOrDefault(p => p.Id == pasted[0]) is { } one) Nudge(one);
        if (pasted.Count > 0)
        {
            _picks.Clear();
            _picks.AddRange(pasted);
        }
        Edited();
    }

    private static bool Behind(HudWidgetConfig p) => p.Kind == "el.panel";

    private static bool Overlaps(HudWidgetConfig a, HudWidgetConfig b) =>
        a.X + a.W > b.X + 0.0005 && b.X + b.W > a.X + 0.0005 && a.Y + a.H > b.Y + 0.0005 && b.Y + b.H > a.Y + 0.0005;

    private bool Nudge(HudWidgetConfig placed)
    {
        if (_w.Parts is not { } parts || placed.Hidden || Behind(placed)) return false;
        bool any = false;
        var queue = new Queue<HudWidgetConfig>();
        var fixedParts = new HashSet<HudWidgetConfig> { placed };
        queue.Enqueue(placed);
        for (int guard = 0; queue.Count > 0 && guard < 200; guard++)
        {
            var mover = queue.Dequeue();
            foreach (var other in parts)
            {
                if (fixedParts.Contains(other) || other.Hidden || other.Locked || Behind(other) || !Here(other) || !Overlaps(mover, other)) continue;
                (double X, double Y)[] tries =
                {
                    (mover.X + mover.W, other.Y), (mover.X - other.W, other.Y),
                    (other.X, mover.Y + mover.H), (other.X, mover.Y - other.H),
                };
                var best = tries.Where(t => t.X >= -0.0005 && t.Y >= -0.0005 && t.X + other.W <= 1.0005 && t.Y + other.H <= 1.0005)
                    .OrderBy(t => Math.Abs(t.X - other.X) * _w.W + Math.Abs(t.Y - other.Y) * _w.H).Cast<(double X, double Y)?>().FirstOrDefault();
                if (best is not { } spot) continue;
                other.X = Math.Clamp(spot.X, 0, 1 - other.W);
                other.Y = Math.Clamp(spot.Y, 0, 1 - other.H);
                fixedParts.Add(other);
                queue.Enqueue(other);
                any = true;
            }
        }
        return any;
    }

    private static (double X, double Y) FreeSpot(List<HudWidgetConfig> parts, double w, double h)
    {
        const int steps = 20;
        for (int j = 0; j <= steps; j++)
            for (int i = 0; i <= steps; i++)
            {
                double x = (1 - w) * i / steps, y = (1 - h) * j / steps;
                if (parts.All(p => p.Hidden || x + w <= p.X || p.X + p.W <= x || y + h <= p.Y || p.Y + p.H <= y)) return (x, y);
            }
        return (0, 0);
    }

    private void Remove(HudWidgetConfig part)
    {
        if (_w.Parts is not { } parts) return;
        int at = parts.IndexOf(part);
        if (at < 0) return;
        Remember();
        parts.RemoveAt(at);
        _part = parts.Count > 0 ? parts[Math.Min(at, parts.Count - 1)].Id : null;
        Edited();
        _app.Notify("Part removed", $"{PartName(part)} is out of this widget.", action: new NoticeAction("Undo", Undo));
    }

    private static string PartName(HudWidgetConfig part) => HudCatalog.Find(part.Kind)?.Name ?? part.Kind;

    private void Save()
    {
        if ((S.Layout(_layoutName) ?? S.Layouts.FirstOrDefault()) is not { } layout)
        {
            _app.Notify("Couldn't save", "There is no layout to put the widget in.", NoticeKind.Warning);
            return;
        }
        _w.Clamp();
        var saved = _w.Copy();
        int at = _savedAs is null ? -1 : layout.Widgets.FindIndex(x => x.Id == _savedAs);
        if (at >= 0)
        {
            var old = layout.Widgets[at];
            saved.X = old.X;
            saved.Y = old.Y;
            saved.Anchor = old.Anchor;
            saved.Monitor = old.Monitor;
            saved.Hotkey = old.Hotkey;
            layout.Widgets[at] = saved;
        }
        else
        {
            var monitors = HudHost.ReadMonitors();
            var monitor = HudGeometry.MonitorFor("primary", monitors);
            var others = layout.Widgets.Where(x => x.Enabled && HudGeometry.MonitorFor(x.Monitor, monitors) == monitor).Select(x => HudGeometry.Place(x, monitor)).ToList();
            var rect = HudGeometry.Resolve(HudGeometry.Place(saved, monitor), others, monitor.Bounds);
            HudGeometry.Store(saved, rect, monitor);
            layout.Widgets.Add(saved);
        }
        saved.PageHotkey = CustomPages.Count(saved) > 1 ? _pageKey : null;
        _savedAs = saved.Id;
        _savedLook = Look(_w);
        FillMine();
        _app.Hotkeys.RegisterAll();
        if (Host is { } host) host.SettingsChanged(); else _app.Save();
        _saved(saved.Id);
        _app.Notify("Widget saved", $"{_w.Name ?? "Your widget"} is in the {layout.Name} layout.", NoticeKind.Success);
    }

    protected override async void OnClosing(System.ComponentModel.CancelEventArgs e)
    {
        if (_closing || !Unsaved || ScreenshotRunner.Active)
        {
            base.OnClosing(e);
            return;
        }
        e.Cancel = true;
        if (!await Confirm("Close without saving?", "Your changes to this widget will be lost.", "Close without saving", danger: true)) return;
        _closing = true;
        Close();
    }

    protected override void OnClosed(EventArgs e)
    {
        CloseModal(false);
        _timer.Stop();
        if (ReferenceEquals(_open, this)) _open = null;
        _bitmap?.Dispose();
        _tileBitmap?.Dispose();
        base.OnClosed(e);
    }

    public static async Task ShootAsync(string folder)
    {
        if (_open is not { } w) return;
        await Task.Delay(1500);
        System.IO.Directory.CreateDirectory(folder);
        ScreenshotRunner.CaptureWindow(w, System.IO.Path.Combine(folder, "widget-creator.png"));
        w._part = w._w.Parts?.LastOrDefault()?.Id;
        w.Inspect();
        w.DrawFrames();
        await Task.Delay(500);
        ScreenshotRunner.CaptureWindow(w, System.IO.Path.Combine(folder, "widget-creator-part.png"));
        if (w._inspector.Parent is ScrollViewer scroll)
        {
            scroll.ScrollToEnd();
            await Task.Delay(300);
            ScreenshotRunner.CaptureWindow(w, System.IO.Path.Combine(folder, "widget-creator-part-end.png"));
            scroll.ScrollToHome();
        }
        w._picks.Clear();
        w._picks.AddRange(w._w.Parts?.Take(3).Select(p => p.Id) ?? []);
        w.Inspect();
        w.DrawFrames();
        await Task.Delay(500);
        ScreenshotRunner.CaptureWindow(w, System.IO.Path.Combine(folder, "widget-creator-multi.png"));
        if (w.Selection() is { Count: > 1 } grouped)
        {
            CreatorGroups.Join(grouped);
            w.Edited();
            w.DrawFrames();
            await Task.Delay(400);
            ScreenshotRunner.CaptureWindow(w, System.IO.Path.Combine(folder, "widget-creator-group.png"));
        }
        w.Replace(CustomTemplates.All.First(t => t.Id == "endurance").Make());
        _partLookOpen = _colorOpen = _motionOpen = _pagesOpen = _widgetLookOpen = _paintOpen = true;
        w._picks.Clear();
        w._part = w._w.Parts?.FirstOrDefault()?.Id;
        if (w.Picked() is { } first)
        {
            first.Fill = "gradient";
            first.Clip = "hexagon";
            first.ColorWhen = "track";
            first.ColorOn = "border";
            first.Animate = "pulse";
        }
        w.Edited();
        w.DrawFrames();
        await Task.Delay(500);
        if (w._inspector.Parent is ScrollViewer effects)
        {
            effects.ScrollToVerticalOffset(520);
            await Task.Delay(300);
            ScreenshotRunner.CaptureWindow(w, System.IO.Path.Combine(folder, "widget-creator-effects.png"));
            effects.ScrollToEnd();
            await Task.Delay(300);
            ScreenshotRunner.CaptureWindow(w, System.IO.Path.Combine(folder, "widget-creator-pages.png"));
        }
        _partLookOpen = _colorOpen = _motionOpen = _pagesOpen = _widgetLookOpen = _paintOpen = false;
        var gallery = w.OpenGallery();
        await Task.Delay(800);
        ScreenshotRunner.CaptureWindow(w, System.IO.Path.Combine(folder, "widget-creator-gallery.png"));
        w.CloseModal(false);
        await gallery;
        foreach (var (kind, file, options) in new (string, string, Dictionary<string, string>)[]
        {
            ("el.text", "widget-creator-text.png", new() { ["units"] = "false" }),
            ("el.image", "widget-creator-picture.png", new() { ["swap"] = "value", ["swaps"] = "3" }),
            ("el.bar", "widget-creator-bar.png", new()),
        })
        {
            w.Replace(CustomTemplates.All.First(t => t.Id == "gt3").Make());
            var part = CustomWidget.Part(kind, 0.3, 0.3, 0.4, 0.4, options);
            if (kind == "el.text") part.Name = "Fuel {fuel} L, {fuelLaps:1} laps";
            w._w.Parts!.Add(part);
            w._part = part.Id;
            w.Edited();
            w.DrawFrames();
            await Task.Delay(400);
            if (w._inspector.Parent is ScrollViewer scroller)
            {
                scroller.ScrollToVerticalOffset(kind == "el.text" ? 0 : 380);
                await Task.Delay(300);
            }
            ScreenshotRunner.CaptureWindow(w, System.IO.Path.Combine(folder, file));
        }
        w._closing = true;
        w.Close();
    }

    public double ModalRoom => ActualHeight - 90;

    public Task<bool> ShowModal(FrameworkElement content)
    {
        _confirm?.TrySetResult(false);
        _confirm = new TaskCompletionSource<bool>();
        content.VerticalAlignment = VerticalAlignment.Center;
        content.HorizontalAlignment = HorizontalAlignment.Center;
        _modal.Children.Clear();
        var dim = new Border();
        dim.SetResourceReference(Border.BackgroundProperty, "Dim");
        dim.MouseLeftButtonDown += (_, _) => CloseModal(false);
        _modal.Children.Add(dim);
        _modal.Children.Add(content);
        _modal.Visibility = Visibility.Visible;
        return _confirm.Task;
    }

    public void CloseModal(bool result)
    {
        var pending = _confirm;
        _confirm = null;
        _modal.Visibility = Visibility.Collapsed;
        _modal.Children.Clear();
        pending?.TrySetResult(result);
    }

    public Task<bool> Confirm(string title, string message, string confirmText, bool danger = false)
    {
        var cancel = new Button { Content = "Cancel", Margin = Ui.AfterButton };
        cancel.Click += (_, _) => CloseModal(false);
        var ok = new Button { Content = confirmText, Style = Ui.Res<Style>(danger ? "DangerConfirmButton" : "PrimaryButton") };
        ok.Click += (_, _) => CloseModal(true);
        var task = ShowModal(Ui.Dialog(this, title, message, new Border(), new StackPanel { Children = { cancel, ok } }, width: 380));
        ok.Focus();
        return task;
    }
}
