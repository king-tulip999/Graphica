using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Core.Controls;
using Core.LiveryShop;
using Core.Services;
using Core.SimRacing.Race;
using Core.SimRacing.Setups;
using Core.Theme;

namespace Core.Views;

internal sealed class SetupModelPicker : Grid
{
    private sealed record Car(string Dir, string Name, string Class, List<string> Keys);

    private const string All = "All";
    private const double ClassWidth = 172, ListWidth = 252, PaneGap = 12;

    private readonly AppServices _app;
    private readonly HashSet<string> _picked = new(StringComparer.OrdinalIgnoreCase);
    private readonly StackPanel _classes = new();
    private readonly StackPanel _cars = new();
    private readonly StackPanel _queue = new();
    private readonly ScrollViewer _carScroll;
    private readonly TextBlock _current = new() { FontSize = 16, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center };
    private readonly TextBlock _currentMeta = new() { FontSize = 12, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 1, 0, 0) };
    private readonly TextBlock _queueCount = new() { FontSize = 12, VerticalAlignment = VerticalAlignment.Center };
    private readonly TextBlock _total = new() { FontSize = 13, FontWeight = FontWeights.SemiBold };
    private readonly TextBlock _note = new() { FontSize = 11.5, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 0) };
    private readonly ColumnDefinition _meterOn = new(), _meterOff = new();
    private readonly TextBox _search = Ui.Search(new TextBox { Height = 28, Margin = new Thickness(10, 0, 4, 8) });
    private readonly Button _tickClass = SetupScreen.GhostButton("Tick all");
    private readonly Dictionary<string, Action> _painters = new(StringComparer.OrdinalIgnoreCase);
    private List<Car> _list = new();
    private List<string> _present = new();
    private string _class = All;
    private bool _fillWanted, _waitingToFill;

    public event Action? PicksChanged;

    public Button AllButton { get; }

    public bool HasPicks => _picked.Count > 0;

    public SetupModelPicker(AppServices app)
    {
        _app = app;
        _current.SetResourceReference(TextBlock.ForegroundProperty, "Heading");
        _currentMeta.SetResourceReference(TextBlock.ForegroundProperty, "TextFaint");
        _queueCount.SetResourceReference(TextBlock.ForegroundProperty, "TextFaint");
        _total.SetResourceReference(TextBlock.ForegroundProperty, "Heading");
        _note.SetResourceReference(TextBlock.ForegroundProperty, "TextFaint");
        _search.Tag = "Find a car";
        _search.TextChanged += (_, _) => FillCars();
        _tickClass.Click += (_, _) => TickShown();
        AllButton = new Button { Style = Ui.Res<Style>("GhostButton"), Height = 28, Padding = new Thickness(14, 0, 14, 0) };
        AllButton.Click += (_, _) =>
        {
            foreach (var car in _list.Where(CanPick)) _picked.Add(car.Dir);
            Picked();
        };

        foreach (var width in new[] { new GridLength(ClassWidth), new GridLength(PaneGap), new GridLength(1, GridUnitType.Star), new GridLength(PaneGap), new GridLength(ListWidth) })
            ColumnDefinitions.Add(new ColumnDefinition { Width = width });

        var classScroll = new ScrollViewer { Content = _classes, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false };
        var classHead = Eyebrow("Classes");
        classHead.Margin = new Thickness(16, 0, 16, 8);
        DockPanel.SetDock(classHead, Dock.Top);
        Add(Pane(new DockPanel { LastChildFill = true, Children = { classHead, classScroll } }, new Thickness(0, 12, 0, 12), "Surface"), 0);

        _carScroll = new ScrollViewer { Content = _cars, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false };
        var carList = new Border { Child = _carScroll, BorderThickness = new Thickness(0, Hairline.Width, 0, 0), Padding = new Thickness(0, 6, 0, 0) };
        carList.SetResourceReference(Border.BorderBrushProperty, "Line");
        _tickClass.VerticalAlignment = VerticalAlignment.Center;
        DockPanel.SetDock(_tickClass, Dock.Right);
        var carHead = new DockPanel { LastChildFill = true, Margin = new Thickness(10, 0, 4, 10), Children = { _tickClass, new StackPanel { Orientation = Orientation.Horizontal, Children = { _current, _currentMeta } } } };
        DockPanel.SetDock(carHead, Dock.Top);
        DockPanel.SetDock(_search, Dock.Top);
        Add(Pane(new DockPanel { LastChildFill = true, Children = { carHead, _search, carList } }, new Thickness(10, 14, 10, 10), "Surface"), 2);

        Add(Pane(QueuePane(), new Thickness(12, 14, 12, 14), "SurfaceAlt"), 4);

        Loaded += (_, _) =>
        {
            CarModels.Changed += OnChanged;
            _ = CarModels.RefreshAsync(_app.Demo);
            _fillWanted = true;
            _waitingToFill = true;
            Motion.AfterPageSettles(Dispatcher, () =>
            {
                _waitingToFill = false;
                if (IsLoaded && _fillWanted) Fill();
            });
        };
        Unloaded += (_, _) =>
        {
            CarModels.Changed -= OnChanged;
        };
        Fill();
    }

    private void Add(FrameworkElement pane, int column)
    {
        SetColumn(pane, column);
        Children.Add(pane);
    }

    private static Border Pane(UIElement child, Thickness padding, string background)
    {
        var pane = new Tile { Style = Ui.Res<Style>("Card"), Padding = padding, Child = child, BorderThickness = new Thickness(Hairline.Width) };
        pane.SetResourceReference(Border.BorderBrushProperty, "Line");
        pane.SetResourceReference(Border.BackgroundProperty, background);
        pane.SetResourceReference(Border.CornerRadiusProperty, "R.Control");
        return pane;
    }

    private static TextBlock Eyebrow(string text)
    {
        var block = Ui.SubHeader(text, true);
        block.FontSize = 12;
        return block;
    }

    private static TextBlock Text(string text, double size, string brush, FontWeight? weight = null)
    {
        var block = new TextBlock { Text = text, FontSize = size, FontWeight = weight ?? FontWeights.Normal, VerticalAlignment = VerticalAlignment.Center };
        block.SetResourceReference(TextBlock.ForegroundProperty, brush);
        return block;
    }

    private FrameworkElement QueuePane()
    {
        var icon = new Icon { Data = Ui.Res<Geometry>("I.Download"), Width = 16, Height = 16, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) };
        icon.SetResourceReference(Control.ForegroundProperty, "AccentText");
        DockPanel.SetDock(icon, Dock.Left);
        DockPanel.SetDock(_queueCount, Dock.Right);
        var head = new DockPanel { LastChildFill = true, Margin = new Thickness(2, 0, 2, 10), Children = { icon, _queueCount, Text("To download", 15, "Heading", FontWeights.SemiBold) } };
        DockPanel.SetDock(head, Dock.Top);

        var totalRow = new DockPanel { LastChildFill = false };
        DockPanel.SetDock(_total, Dock.Right);
        totalRow.Children.Add(_total);
        totalRow.Children.Add(Text("Total", 13, "TextMuted"));
        var meter = new Grid { Height = 6, Margin = new Thickness(0, 8, 0, 0), ColumnDefinitions = { _meterOn, _meterOff } };
        var track = new Border();
        track.SetResourceReference(Border.CornerRadiusProperty, "R.Tiny");
        track.SetResourceReference(Border.BackgroundProperty, "MeterTrack");
        SetColumnSpan(track, 2);
        var fill = new Border();
        fill.SetResourceReference(Border.CornerRadiusProperty, "R.Tiny");
        fill.SetResourceReference(Border.BackgroundProperty, "Accent");
        meter.Children.Add(track);
        meter.Children.Add(fill);
        var foot = new Border
        {
            BorderThickness = new Thickness(0, Hairline.Width, 0, 0), Padding = new Thickness(2, 12, 2, 0),
            Child = new StackPanel { Children = { totalRow, meter, _note } },
        };
        foot.SetResourceReference(Border.BorderBrushProperty, "Line");
        DockPanel.SetDock(foot, Dock.Bottom);
        var list = new ScrollViewer { Content = _queue, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false };
        return new DockPanel { LastChildFill = true, Children = { head, foot, list } };
    }

    public void DownloadPicked()
    {
        var keys = _list.Where(c => _picked.Contains(c.Dir)).SelectMany(c => c.Keys).Where(CarModels.Missing).ToList();
        if (keys.Count > 0 && !_app.Demo) _ = DownloadAsync(keys);
    }

    private async Task DownloadAsync(List<string> keys)
    {
        var (done, failedKey, error) = await CarModels.DownloadManyAsync(keys, _app.Demo);
        if (failedKey is { } key) _app.Notify("Download stopped", $"{_list.FirstOrDefault(c => c.Keys.Contains(key))?.Name ?? key}: {error}", NoticeKind.Warning, important: true);
        else if (done > 0) _app.Notify("3D car models downloaded", RaceFormat.Count(done, "model") + " ready.", NoticeKind.Success);
    }

    private void OnChanged() => Dispatcher.BeginInvoke(new Action(() => { if (_waitingToFill) _fillWanted = true; else Fill(); }));

    private static bool IsShowroom(string key) =>
        key.Equals(CarModels.ShowroomKey, StringComparison.OrdinalIgnoreCase) || key.Equals(BlenderRender.SceneKey, StringComparison.OrdinalIgnoreCase);

    private static long MissingSize(Car car) => car.Keys.Where(CarModels.Missing).Sum(k => CarModels.Find(k)?.Size ?? 0);

    private static bool CanPick(Car car) =>
        CarModels.Supported && car.Keys.Any(CarModels.Missing) && !car.Keys.Any(k => CarModels.StateOf(k) == CarModelState.Downloading);

    private static List<Car> Load()
    {
        var keys = CarModels.Catalog.Select(e => e.Key).Concat(CarModels.LocalKeys).Distinct(StringComparer.OrdinalIgnoreCase).Where(k => !IsShowroom(k));
        return keys.GroupBy(k => CarModelPack.Split(k).Car, StringComparer.OrdinalIgnoreCase)
            .Select(g =>
            {
                var (name, cls, _, _) = SetupCars.Describe(g.Key, null);
                return new Car(g.Key, name, SetupCars.IsLegacy(g.Key) ? SetupCars.LegacyGroup : cls, g.OrderBy(k => k.Length).ToList());
            })
            .OrderBy(c => c.Name, StringComparer.OrdinalIgnoreCase).ToList();
    }

    private List<Car> InClass(string cls) => cls == All ? _list : _list.Where(c => c.Class == cls).ToList();

    private void Fill()
    {
        _fillWanted = false;
        _list = Load();
        _picked.RemoveWhere(d => !_list.Any(c => c.Dir.Equals(d, StringComparison.OrdinalIgnoreCase) && CanPick(c)));
        var order = SetupCars.Classes.Append(SetupCars.LegacyGroup).ToList();
        _present = order.Where(cls => _list.Any(c => c.Class == cls)).ToList();
        if (_class != All && !_present.Contains(_class)) _class = All;
        FillClasses();
        FillCars();
        Picked();
    }

    private void FillClasses()
    {
        _classes.Children.Clear();
        if (_list.Count == 0) return;
        foreach (var cls in _present.Prepend(All)) _classes.Children.Add(ClassRow(cls));
    }

    private FrameworkElement ClassRow(string cls)
    {
        bool picked = cls == _class;
        var cars = InClass(cls);
        int ticked = cars.Count(c => _picked.Contains(c.Dir));
        var name = Text(cls, 13.5, picked ? "Heading" : "Text", FontWeights.SemiBold);
        var count = Text((ticked > 0 ? ticked : cars.Count).ToString(System.Globalization.CultureInfo.CurrentCulture), 11, ticked > 0 ? "OnAccent" : "TextFaint", ticked > 0 ? FontWeights.Bold : FontWeights.Normal);
        count.HorizontalAlignment = HorizontalAlignment.Center;
        var badge = new Border { Height = 18, MinWidth = 20, Padding = new Thickness(6, 0, 6, 0), Child = count, VerticalAlignment = VerticalAlignment.Center };
        badge.SetResourceReference(Border.CornerRadiusProperty, "R.Chip");
        if (ticked > 0) badge.SetResourceReference(Border.BackgroundProperty, "Accent");
        DockPanel.SetDock(badge, Dock.Right);
        var row = new Border
        {
            Height = 33, Padding = new Thickness(15, 0, 12, 0), BorderThickness = Hairline.Edges(), Background = Brushes.Transparent,
            Child = new DockPanel { LastChildFill = true, Children = { badge, name } }, Cursor = Cursors.Hand, Focusable = true, FocusVisualStyle = Ui.Res<Style>("FocusRing"),
        };
        System.Windows.Automation.AutomationProperties.SetName(row, cls);
        Ui.Picked(row, picked);
        void Paint()
        {
            row.BorderBrush = Brushes.Transparent;
            if (picked) row.SetResourceReference(Border.BackgroundProperty, "Accent");
            else if (row.IsMouseOver) row.SetResourceReference(Border.BackgroundProperty, "TileRaised");
            else row.Background = Brushes.Transparent;
        }
        void Pick()
        {
            _class = cls;
            _search.Clear();
            FillClasses();
            FillCars();
            _carScroll.ScrollToTop();
        }
        Paint();
        row.MouseEnter += (_, _) => Paint();
        row.MouseLeave += (_, _) => Paint();
        row.MouseLeftButtonUp += (_, e) => { e.Handled = true; Pick(); };
        row.KeyDown += (_, e) =>
        {
            if (e.Key is not (Key.Space or Key.Enter)) return;
            e.Handled = true;
            Pick();
        };
        return row;
    }

    private List<Car> Shown()
    {
        string filter = _search.Text.Trim();
        return InClass(_class).Where(c => filter.Length == 0 || c.Name.Contains(filter, StringComparison.OrdinalIgnoreCase) || c.Dir.Contains(filter, StringComparison.OrdinalIgnoreCase)).ToList();
    }

    private void FillCars()
    {
        _painters.Clear();
        _cars.Children.Clear();
        var inClass = InClass(_class);
        _current.Text = _class == All ? "All classes" : _class;
        _currentMeta.Text = _list.Count == 0 ? "" : RaceFormat.Count(inClass.Count, "car") + ", " + StorageCleanup.Size(inClass.Sum(MissingSize));
        bool ready = CarModels.Supported && _list.Count > 0;
        _search.Visibility = _tickClass.Visibility = ready ? Visibility.Visible : Visibility.Collapsed;
        if (!ready)
        {
            string text = !CarModels.Supported ? "This build can't open 3D car models."
                : CarModels.CatalogError ?? (CarModels.Checked ? "No 3D car models are published yet." : "Loading the list…");
            _cars.Children.Add(Ui.EmptyState("I.Download", "No cars to show", text));
            return;
        }
        var shown = Shown();
        if (shown.Count == 0) _cars.Children.Add(Ui.EmptyState("I.Search", "No cars found", "Try another class or name."));
        foreach (var car in shown) _cars.Children.Add(CarRow(car));
        TickLabel();
    }

    private FrameworkElement CarRow(Car car)
    {
        bool canPick = CanPick(car);
        bool downloading = car.Keys.Any(k => CarModels.StateOf(k) == CarModelState.Downloading);
        var lamp = new Lamp { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 10, 0), Visibility = canPick ? Visibility.Visible : Visibility.Hidden };
        DockPanel.SetDock(lamp, Dock.Left);
        var size = Text(downloading ? "Downloading" : canPick ? StorageCleanup.Size(MissingSize(car)) : "Installed", 12, "TextFaint");
        size.MinWidth = 52;
        size.TextAlignment = TextAlignment.Right;
        size.Margin = new Thickness(8, 0, 0, 0);
        DockPanel.SetDock(size, Dock.Right);
        var line = new DockPanel { LastChildFill = true, Children = { lamp, size } };
        if (_class == All)
        {
            var cls = Text(car.Class, 11.5, "TextFaint");
            cls.Margin = new Thickness(8, 0, 0, 0);
            DockPanel.SetDock(cls, Dock.Right);
            line.Children.Add(cls);
        }
        var name = Text(car.Name, 13, "Text");
        name.TextTrimming = TextTrimming.CharacterEllipsis;
        TextFit.TipWhenTrimmed(name);
        line.Children.Add(name);
        var row = new Border
        {
            Child = line, Padding = new Thickness(10, 7, 10, 7), Background = Brushes.Transparent,
            Focusable = canPick, FocusVisualStyle = Ui.Res<Style>("FocusRing"), Cursor = canPick ? Cursors.Hand : null,
        };
        row.SetResourceReference(Border.CornerRadiusProperty, "R.Small");
        System.Windows.Automation.AutomationProperties.SetName(row, car.Name);
        void Paint()
        {
            bool on = _picked.Contains(car.Dir);
            lamp.On = on;
            lamp.Hot = canPick && row.IsMouseOver;
            if (canPick && row.IsMouseOver) row.SetResourceReference(Border.BackgroundProperty, "TileRaised");
            else row.Background = Brushes.Transparent;
            System.Windows.Automation.AutomationProperties.SetItemStatus(row, on ? "On" : "Off");
        }
        _painters[car.Dir] = Paint;
        Paint();
        if (!canPick) return row;
        void Flip()
        {
            if (!_picked.Remove(car.Dir)) _picked.Add(car.Dir);
            Picked();
        }
        row.MouseEnter += (_, _) => Paint();
        row.MouseLeave += (_, _) => Paint();
        row.MouseLeftButtonUp += (_, e) => { e.Handled = true; Flip(); };
        row.KeyDown += (_, e) =>
        {
            if (e.Key is not (Key.Space or Key.Enter)) return;
            e.Handled = true;
            Flip();
        };
        return row;
    }

    private void TickShown()
    {
        var open = Shown().Where(CanPick).ToList();
        bool all = open.Count > 0 && open.All(c => _picked.Contains(c.Dir));
        foreach (var car in open)
            if (all) _picked.Remove(car.Dir); else _picked.Add(car.Dir);
        Picked();
    }

    private void TickLabel()
    {
        var open = Shown().Where(CanPick).ToList();
        string label = open.Count > 0 && open.All(c => _picked.Contains(c.Dir)) ? "Untick all" : "Tick all";
        _tickClass.Content = new TextBlock { Text = label, FontSize = 12.5, FontWeight = FontWeights.SemiBold };
        System.Windows.Automation.AutomationProperties.SetName(_tickClass, label);
        _tickClass.IsEnabled = open.Count > 0;
    }

    private void Picked()
    {
        foreach (var paint in _painters.Values) paint();
        FillClasses();
        TickLabel();
        var picked = _list.Where(c => _picked.Contains(c.Dir)).ToList();
        _queue.Children.Clear();
        if (picked.Count == 0)
        {
            var empty = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 60, 0, 0) };
            var icon = new Icon { Data = Ui.Res<Geometry>("I.Download"), Width = 26, Height = 26, HorizontalAlignment = HorizontalAlignment.Center };
            icon.SetResourceReference(Control.ForegroundProperty, "TextFaint");
            empty.Children.Add(icon);
            var title = Text("No cars ticked", 13.5, "Heading", FontWeights.SemiBold);
            title.HorizontalAlignment = HorizontalAlignment.Center;
            title.Margin = new Thickness(0, 8, 0, 0);
            empty.Children.Add(title);
            var text = Text("You can get models later in Settings.", 12, "TextFaint");
            text.HorizontalAlignment = HorizontalAlignment.Center;
            text.TextWrapping = TextWrapping.Wrap;
            text.TextAlignment = TextAlignment.Center;
            text.Margin = new Thickness(0, 8, 0, 0);
            empty.Children.Add(text);
            _queue.Children.Add(empty);
        }
        foreach (var car in picked) _queue.Children.Add(QueueRow(car));
        _queueCount.Text = RaceFormat.Count(picked.Count, "car");
        long chosen = picked.Sum(MissingSize), total = _list.Where(CanPick).Sum(MissingSize);
        _total.Text = StorageCleanup.Size(chosen) + " of " + StorageCleanup.Size(total);
        _meterOn.Width = new GridLength(Math.Max(0, chosen), GridUnitType.Star);
        _meterOff.Width = new GridLength(Math.Max(0, total - chosen), GridUnitType.Star);
        _note.Text = _app.Demo ? "Downloads are off in demo mode." : CarModels.CatalogError ?? "";
        _note.Visibility = _note.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        AllButton.Content = Ui.IconLabel("I.Download", total > 0 ? $"Download all ({StorageCleanup.Size(total)})" : "Download all", 14, 12.5);
        System.Windows.Automation.AutomationProperties.SetName(AllButton, "Download all");
        AllButton.IsEnabled = total > 0;
        PicksChanged?.Invoke();
    }

    private FrameworkElement QueueRow(Car car)
    {
        var remove = Ui.IconButton("I.X", "Remove " + car.Name, () =>
        {
            _picked.Remove(car.Dir);
            Picked();
        });
        remove.Margin = new Thickness(6, 0, 0, 0);
        DockPanel.SetDock(remove, Dock.Right);
        var size = Text(StorageCleanup.Size(MissingSize(car)), 12, "TextFaint");
        DockPanel.SetDock(size, Dock.Right);
        var name = Text(car.Name, 12.5, "Text");
        name.TextTrimming = TextTrimming.CharacterEllipsis;
        name.Margin = new Thickness(0, 0, 6, 0);
        TextFit.TipWhenTrimmed(name);
        return new DockPanel { LastChildFill = true, Margin = new Thickness(6, 3, 2, 3), Children = { remove, size, name } };
    }
}
