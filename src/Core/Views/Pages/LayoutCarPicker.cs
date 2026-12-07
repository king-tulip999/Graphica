using System.Windows;
using System.Windows.Controls;
using Core.Config;
using Core.SimRacing.Race;
using Core.SimRacing.Setups;

namespace Core.Views.Pages;

internal sealed class LayoutCarPicker : ContentControl
{
    private const string Here = "Here", ClassList = "Classes";

    private readonly RaceHudSettings _settings;
    private readonly HudLayout _layout;
    private readonly List<string> _classNames;
    private readonly List<(string Group, List<string> Cars)> _groups;
    private readonly StackPanel _views = new();
    private readonly StackPanel _groupRows = new();
    private readonly StackPanel _rows = new();
    private readonly ScrollViewer _scroll;
    private readonly TextBlock _title = new(), _meta = new();
    private readonly TextBlock _summary = new() { TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center };
    private readonly TextBox _search = Ui.Search(new TextBox { Margin = new Thickness(0, 0, 0, 8) });
    private readonly Button _tickAll = new() { Style = Ui.Res<Style>("GhostButton") };
    private string _view = ClassList;

    public HashSet<string> Classes { get; }

    public HashSet<string> Cars { get; }

    public LayoutCarPicker(RaceHudSettings settings, HudLayout layout, IEnumerable<string> classes, IEnumerable<string> cars)
    {
        _settings = settings;
        _layout = layout;
        Classes = new HashSet<string>(layout.Classes, StringComparer.OrdinalIgnoreCase);
        Cars = new HashSet<string>(layout.Cars, StringComparer.OrdinalIgnoreCase);
        _classNames = classes.Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(c => c, StringComparer.OrdinalIgnoreCase).ToList();
        var order = SetupCars.Classes.ToList();
        _groups = cars.Distinct(StringComparer.OrdinalIgnoreCase).GroupBy(SetupCars.ClassOfName, StringComparer.OrdinalIgnoreCase)
            .OrderBy(g => order.IndexOf(g.Key) is var i && i >= 0 ? i : order.Count)
            .Select(g => (g.Key, g.OrderBy(c => c, StringComparer.OrdinalIgnoreCase).ToList())).ToList();

        _summary.Style = Ui.Res<Style>("Caption");
        _summary.Margin = new Thickness(0, 12, 0, 0);
        _search.TextChanged += (_, _) => FillRows();
        _tickAll.Click += (_, _) => TickShown();

        var groupScroll = new ScrollViewer { Content = _groupRows, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false };
        var left = new DockPanel { LastChildFill = true };
        foreach (var top in new FrameworkElement[] { _views, SidePick.Divider(), SidePick.Eyebrow("Classes", new Thickness(16, 0, 16, 8)) })
        {
            DockPanel.SetDock(top, Dock.Top);
            left.Children.Add(top);
        }
        left.Children.Add(groupScroll);

        _scroll = new ScrollViewer { Content = _rows, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false };
        var head = SidePick.Head(_title, _meta, _tickAll);
        var right = new DockPanel { LastChildFill = true };
        DockPanel.SetDock(head, Dock.Top);
        DockPanel.SetDock(_search, Dock.Top);
        right.Children.Add(head);
        right.Children.Add(_search);
        right.Children.Add(_scroll);

        var body = new DockPanel { LastChildFill = true };
        DockPanel.SetDock(_summary, Dock.Bottom);
        body.Children.Add(_summary);
        body.Children.Add(SidePick.Panes(left, right));
        Content = body;
        Height = 560;
        FillViews();
        FillRows();
        Loaded += (_, _) => _search.Focus();
    }

    private string? OwnerOf(string name, bool isClass)
    {
        foreach (var layout in _settings.Layouts)
        {
            if (ReferenceEquals(layout, _layout)) continue;
            var list = isClass ? layout.Classes : layout.Cars;
            if (list.Contains(name, StringComparer.OrdinalIgnoreCase)) return layout.Name;
        }
        return null;
    }

    private void Pick(string view)
    {
        _view = view;
        _search.Clear();
        FillViews();
        FillRows();
        _scroll.ScrollToTop();
    }

    private void FillViews()
    {
        _views.Children.Clear();
        _groupRows.Children.Clear();
        _views.Children.Add(SidePick.NavRow("On this layout", Classes.Count + Cars.Count, 0, _view == Here, () => Pick(Here)));
        _views.Children.Add(SidePick.NavRow("iRacing classes", _classNames.Count, _classNames.Count(Classes.Contains), _view == ClassList, () => Pick(ClassList)));
        foreach (var (group, cars) in _groups)
            _groupRows.Children.Add(SidePick.NavRow(group, cars.Count, cars.Count(Cars.Contains), _view == group, () => Pick(group)));
    }

    private bool Matches(string name)
    {
        string find = _search.Text.Trim();
        return find.Length == 0 || name.Contains(find, StringComparison.OrdinalIgnoreCase);
    }

    private List<string> ShownIds()
    {
        if (_view == ClassList) return _classNames.Where(Matches).Select(c => "class:" + c).ToList();
        if (_view == Here) return [];
        return _groups.FirstOrDefault(g => g.Group == _view).Cars?.Where(Matches).Select(c => "car:" + c).ToList() ?? [];
    }

    private void FillRows()
    {
        double offset = _scroll.VerticalOffset;
        _rows.Children.Clear();
        _tickAll.Visibility = _view == Here ? Visibility.Collapsed : Visibility.Visible;
        int shown = 0;
        if (_view == ClassList)
        {
            _title.Text = "iRacing classes";
            _meta.Text = "A class covers every car racing in it";
            _search.Tag = "Find a class";
            foreach (var cls in _classNames.Where(Matches)) { _rows.Children.Add(ClassRow(cls)); shown++; }
        }
        else if (_view == Here)
        {
            _title.Text = "On this layout";
            _meta.Text = Classes.Count + Cars.Count == 0 ? "" : RaceFormat.Count(Classes.Count, "class") + ", " + RaceFormat.Count(Cars.Count, "car");
            _search.Tag = "Find a class or car";
            var classes = _classNames.Concat(Classes).Distinct(StringComparer.OrdinalIgnoreCase).Where(c => Classes.Contains(c) && Matches(c)).ToList();
            if (classes.Count > 0) _rows.Children.Add(SidePick.GroupHead("Classes"));
            foreach (var cls in classes) { _rows.Children.Add(ClassRow(cls)); shown++; }
            foreach (var (group, cars) in _groups)
            {
                var here = cars.Where(c => Cars.Contains(c) && Matches(c)).ToList();
                if (here.Count == 0) continue;
                _rows.Children.Add(SidePick.GroupHead(group));
                foreach (var car in here) { _rows.Children.Add(CarRow(car, group)); shown++; }
            }
        }
        else
        {
            var cars = _groups.FirstOrDefault(g => g.Group == _view).Cars ?? [];
            _title.Text = _view;
            _meta.Text = RaceFormat.Count(cars.Count, "car") + ". A car ticked here beats its class.";
            _search.Tag = "Find a car";
            foreach (var car in cars.Where(Matches)) { _rows.Children.Add(CarRow(car, _view)); shown++; }
        }
        if (shown == 0)
            _rows.Children.Add(_search.Text.Trim().Length > 0 ? Ui.EmptyState("I.Search", "Nothing found", "Try another name.")
                : Ui.EmptyState("I.Search", "Nothing on this layout yet", "Tick iRacing classes or cars to use this layout for them."));
        _scroll.ScrollToVerticalOffset(offset);
        Refresh();
    }

    private TextBlock State(string name, bool isClass, string? group)
    {
        var text = SidePick.Text("", 12, "TextFaint");
        text.Tag = (Action)(() =>
        {
            bool on = (isClass ? Classes : Cars).Contains(name);
            string? owner = OwnerOf(name, isClass);
            bool via = !isClass && !on && group is not null && Classes.Contains(group);
            text.Text = on && owner is not null ? $"Moves from “{owner}”"
                : owner is not null ? $"On “{owner}”"
                : via ? $"Through the {group} class" : "";
            text.SetResourceReference(TextBlock.ForegroundProperty, on && owner is not null ? "AccentText" : via ? "TextMuted" : "TextFaint");
        });
        ((Action)text.Tag)();
        return text;
    }

    private FrameworkElement ClassRow(string cls)
    {
        var state = State(cls, true, null);
        return SidePick.TickRow(cls, () => Classes.Contains(cls), true, state, () =>
        {
            if (!Classes.Remove(cls)) Classes.Add(cls);
            FillViews();
            Refresh();
        });
    }

    private FrameworkElement CarRow(string car, string group)
    {
        var state = State(car, false, group);
        return SidePick.TickRow(car, () => Cars.Contains(car), true, state, () =>
        {
            if (!Cars.Remove(car)) Cars.Add(car);
            FillViews();
            Refresh();
        }, partly: Classes.Contains(group));
    }

    private void TickShown()
    {
        var ids = ShownIds();
        bool all = ids.Count > 0 && ids.All(On);
        foreach (var id in ids)
        {
            var (set, name) = id.StartsWith("class:", StringComparison.Ordinal) ? (Classes, id[6..]) : (Cars, id[4..]);
            if (all) set.Remove(name); else set.Add(name);
        }
        FillViews();
        Refresh();
    }

    private bool On(string id) => id.StartsWith("class:", StringComparison.Ordinal) ? Classes.Contains(id[6..]) : Cars.Contains(id[4..]);

    private void Refresh()
    {
        foreach (var row in _rows.Children.OfType<Border>())
        {
            (row.Tag as Action)?.Invoke();
            if (row.Child is DockPanel line && line.Children.OfType<TextBlock>().FirstOrDefault(t => t.Tag is Action) is { } state) ((Action)state.Tag)();
        }
        var ids = ShownIds();
        _tickAll.Content = ids.Count > 0 && ids.All(On) ? "Untick all" : "Tick all";
        _tickAll.IsEnabled = ids.Count > 0;
        int moving = Classes.Count(c => OwnerOf(c, true) is not null) + Cars.Count(c => OwnerOf(c, false) is not null);
        _summary.Text = Classes.Count + Cars.Count == 0
            ? "Nothing ticked: this layout shows only if it's the default for other cars."
            : $"{RaceFormat.Count(Classes.Count, "class")} and {RaceFormat.Count(Cars.Count, "car")} on this layout."
              + (moving > 0 ? $" {moving} will move here from another layout when you save." : "");
    }
}
