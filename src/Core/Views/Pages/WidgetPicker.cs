using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using Core.SimRacing.Hud;
using Core.Theme;

namespace Core.Views.Pages;

internal sealed class WidgetPicker
{
    private const double DialogWidth = 1160, BodyHeight = 600, SideWidth = 190, ListWidth = 456, TileWidth = 88, FadeHeight = 30, ReachUp = 34, TileImageHeight = 32, JumpQuiet = 400, GlideMs = 320;
    private const string StyleTip = "Pick a style: the widget is added in the one you pick. You can change it later in its settings.";
    private const string ShowsTip = "Pick what it shows: the widget is added showing this. You can change it later in its settings.";

    private readonly IModalHost _modal;
    private readonly IReadOnlyList<HudWidgetDef> _widgets;
    private readonly Func<HudWidgetDef, IReadOnlyDictionary<string, string>, double, ImageSource?> _render;
    private readonly Action<HudWidgetDef, IReadOnlyDictionary<string, string>> _add;
    private readonly TextBox _search = Ui.Search(new TextBox { Tag = "Find a widget" });
    private readonly StackPanel _list = new();
    private readonly ScrollViewer _scroll;
    private readonly UniformGrid _side = new() { Columns = 1, VerticalAlignment = VerticalAlignment.Top };
    private readonly Image _image = new() { Stretch = Stretch.Uniform, StretchDirection = StretchDirection.DownOnly };
    private readonly TextBlock _name = TextFit.TipWhenTrimmed(new TextBlock { TextTrimming = TextTrimming.CharacterEllipsis });
    private readonly TextBlock _about = new() { TextWrapping = TextWrapping.Wrap };
    private readonly StackPanel _choices = new();
    private readonly List<(int Copy, int Category, FrameworkElement Head)> _sections = new();
    private readonly List<(FrameworkElement Card, HudWidgetDef Def, string Colour)> _cards = new();
    private readonly List<Border> _sideRows = new();
    private List<AddWidgetCategory> _groups = new();
    private HudWidgetDef? _picked;
    private string _pickedColour = "Accent";
    private readonly Dictionary<string, string> _options = new(StringComparer.OrdinalIgnoreCase);
    private int _category;
    private long _quietUntil;
    private bool _wrapping;
    private EventHandler? _glide;

    public WidgetPicker(IModalHost modal, IReadOnlyList<HudWidgetDef> widgets, Func<HudWidgetDef, IReadOnlyDictionary<string, string>, double, ImageSource?> render, Action<HudWidgetDef, IReadOnlyDictionary<string, string>> add)
    {
        _modal = modal;
        _widgets = widgets;
        _render = render;
        _add = add;
        _scroll = new ScrollViewer { Content = _list, VerticalScrollBarVisibility = ScrollBarVisibility.Hidden, Focusable = false, Padding = new Thickness(10, 0, 10, 0) };
        _list.Margin = new Thickness(0, FadeHeight, 0, FadeHeight);
        _scroll.ScrollChanged += (_, _) => Scrolled();
        _search.TextChanged += (_, _) => Fill(true);
        _search.PreviewKeyDown += (_, e) =>
        {
            if (e.Key != Key.Enter || _groups.SelectMany(g => g.Widgets).FirstOrDefault() is not { } top) return;
            e.Handled = true;
            Add(top, new Dictionary<string, string>());
        };
        System.Windows.Automation.AutomationProperties.SetName(_search, "Find a widget");
        _name.Style = Ui.Res<Style>("H3");
        _about.Style = Ui.Res<Style>("Muted");
    }

    public Task<bool> Open()
    {
        var side = new DockPanel { Width = SideWidth, Margin = new Thickness(2, 2, 10, 0) };
        _search.Margin = new Thickness(0, 0, 0, 8);
        DockPanel.SetDock(_search, Dock.Top);
        side.Children.Add(_search);
        side.Children.Add(_side);

        var listFrame = new Border { Width = ListWidth, Child = Faded(_scroll), BorderThickness = Hairline.Edges(Sides.Left | Sides.Right) };
        listFrame.SetResourceReference(Border.BorderBrushProperty, "Line");
        listFrame.Margin = new Thickness(0, -ReachUp, 0, 0);

        var well = new Border { Child = _image, Padding = new Thickness(14), Margin = new Thickness(0, 0, 0, 10) };
        well.SetResourceReference(Border.BackgroundProperty, "SurfaceAlt");
        well.SetResourceReference(Border.CornerRadiusProperty, "R.Card");
        var details = new StackPanel { Children = { _name, _about, _choices } };
        _about.Margin = new Thickness(0, 2, 0, 0);
        _choices.Margin = new Thickness(0, 8, 0, 0);
        var right = new DockPanel { Margin = new Thickness(14, 0, 0, 0) };
        var buttons = Ui.DialogButtons(_modal, "Add widget", () =>
        {
            if (_picked is null) return false;
            _add(_picked, new Dictionary<string, string>(_options));
            return true;
        });
        buttons.Orientation = Orientation.Horizontal;
        buttons.HorizontalAlignment = HorizontalAlignment.Right;
        buttons.Margin = new Thickness(0, 12, 0, 0);
        DockPanel.SetDock(buttons, Dock.Bottom);
        right.Children.Add(buttons);
        DockPanel.SetDock(details, Dock.Bottom);
        right.Children.Add(details);
        right.Children.Add(well);

        var body = new Grid { Height = BodyHeight };
        body.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        body.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        body.ColumnDefinitions.Add(new ColumnDefinition());
        Grid.SetColumn(listFrame, 1);
        Grid.SetColumn(right, 2);
        body.Children.Add(side);
        body.Children.Add(listFrame);
        body.Children.Add(right);

        var dialog = Ui.Dialog(_modal, "Add widget", "", body, new StackPanel(), width: DialogWidth);
        Fill(false);
        Pick(_groups.SelectMany(g => g.Widgets).FirstOrDefault(), "Accent");
        dialog.Loaded += (_, _) =>
        {
            _search.Focus();
            dialog.Dispatcher.BeginInvoke(() => Jump(0), System.Windows.Threading.DispatcherPriority.Loaded);
        };
        return _modal.ShowModal(dialog);
    }

    public void Show(string kind)
    {
        foreach (var (category, group) in _groups.Select((g, i) => (i, g)))
            if (group.Widgets.FirstOrDefault(w => w.Kind == kind) is { } def)
            {
                Pick(def, group.Colour);
                Jump(category);
                return;
            }
    }

    private static FrameworkElement Faded(ScrollViewer scroll)
    {
        var back = (Ui.Res<Brush>("LiftedBg") as SolidColorBrush)?.Color ?? Colors.Black;
        var clear = Color.FromArgb(0, back.R, back.G, back.B);
        Border Edge(VerticalAlignment at, bool down) => new()
        {
            Height = FadeHeight, VerticalAlignment = at, IsHitTestVisible = false,
            Background = new LinearGradientBrush(down ? back : clear, down ? clear : back, 90),
        };
        return new Grid { Children = { scroll, Edge(VerticalAlignment.Top, true), Edge(VerticalAlignment.Bottom, false) } };
    }

    private bool Searching => _search.Text.Trim().Length > 0;

    private void Fill(bool jump)
    {
        _groups = AddWidgetGroups.Build(_widgets, _search.Text);
        _list.Children.Clear();
        _sections.Clear();
        _cards.Clear();
        int copies = 1;
        for (int copy = 0; copy < copies; copy++)
            for (int c = 0; c < _groups.Count; c++)
            {
                var group = _groups[c];
                if (group.Widgets.Count == 0) continue;
                var head = Heading(group);
                _list.Children.Add(head);
                _sections.Add((copy, c, head));
                var grid = new StackPanel { Margin = new Thickness(0, 0, 0, 6) };
                foreach (var def in group.Widgets) grid.Children.Add(Card(def, group.Colour));
                _list.Children.Add(grid);
            }
        if (_groups.All(g => g.Widgets.Count == 0))
            _list.Children.Add(new TextBlock { Text = "No widget matches that.", Style = Ui.Res<Style>("Muted"), Margin = new Thickness(2, 12, 0, 0) });
        FillSide();
        PaintCards();
        if (jump) _scroll.Dispatcher.BeginInvoke(() => _scroll.ScrollToVerticalOffset(0), System.Windows.Threading.DispatcherPriority.Loaded);
    }

    private void FillSide()
    {
        _side.Children.Clear();
        _sideRows.Clear();
        _side.Rows = _groups.Count;
        for (int c = 0; c < _groups.Count; c++)
        {
            int index = c;
            var group = _groups[c];
            var mark = new TextBlock { Text = ">", Style = Ui.Res<Style>("H2"), FontWeight = FontWeights.Bold, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) };
            mark.SetResourceReference(TextBlock.ForegroundProperty, group.Colour);
            var name = new TextBlock { Text = group.Name.ToLowerInvariant(), Style = Ui.Res<Style>("H2"), FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center };
            var row = new DockPanel();
            DockPanel.SetDock(mark, Dock.Left);
            row.Children.Add(mark);
            row.Children.Add(name);
            var box = new Border { Child = row, Height = 38, Padding = new Thickness(10, 0, 10, 0), Margin = new Thickness(0, 0, 0, 2), Cursor = Cursors.Hand, Focusable = true, FocusVisualStyle = Ui.Res<Style>("FocusRing") };
            System.Windows.Automation.AutomationProperties.SetName(box, group.Name);
            box.MouseLeftButtonUp += (_, e) => { e.Handled = true; Jump(index); };
            box.KeyDown += (_, e) =>
            {
                if (e.Key is not (Key.Enter or Key.Space)) return;
                e.Handled = true;
                Jump(index);
            };
            _sideRows.Add(box);
            _side.Children.Add(box);
        }
        PaintSide();
    }

    private void PaintSide()
    {
        for (int c = 0; c < _sideRows.Count; c++)
        {
            var box = _sideRows[c];
            bool on = c == _category;
            if (on) box.SetResourceReference(Border.BackgroundProperty, "AccentSoft"); else box.Background = Brushes.Transparent;
            box.SetResourceReference(Border.BorderBrushProperty, "Accent");
            box.BorderThickness = new Thickness(on ? 3 : 0, 0, 0, 0);
            if (box.Child is DockPanel { Children: [_, _, TextBlock name] }) name.SetResourceReference(TextBlock.ForegroundProperty, on ? "Heading" : "TextMuted");
        }
    }

    private FrameworkElement Heading(AddWidgetCategory group)
    {
        var name = new TextBlock { Text = "# " + group.Name.ToLowerInvariant(), FontWeight = FontWeights.Bold, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) };
        name.SetResourceReference(TextBlock.ForegroundProperty, group.Colour);
        var line = new Border { Height = Hairline.Width, VerticalAlignment = VerticalAlignment.Center };
        line.SetResourceReference(Border.BackgroundProperty, "Line");
        var head = new DockPanel { Margin = new Thickness(0, 12, 0, 4) };
        DockPanel.SetDock(name, Dock.Left);
        head.Children.Add(name);
        head.Children.Add(line);
        return head;
    }

    private FrameworkElement Card(HudWidgetDef def, string colour)
    {
        var mark = new TextBlock { Text = ">", FontWeight = FontWeights.Bold, Margin = new Thickness(0, 0, 8, 0) };
        mark.SetResourceReference(TextBlock.ForegroundProperty, colour);
        var name = TextFit.TipWhenTrimmed(new TextBlock { Text = def.Name, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis });
        name.SetResourceReference(TextBlock.ForegroundProperty, "Heading");
        var about = new TextBlock { Text = def.Description, Style = Ui.Res<Style>("Caption"), TextWrapping = TextWrapping.Wrap, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 2, 0, 0) };
        var row = new DockPanel();
        DockPanel.SetDock(mark, Dock.Left);
        row.Children.Add(mark);
        row.Children.Add(new StackPanel { Children = { name, about } });
        var card = new Border { Child = row, Padding = new Thickness(8, 6, 8, 7), BorderThickness = Hairline.Edges(Sides.Bottom), Cursor = Cursors.Hand, Focusable = true, FocusVisualStyle = Ui.Res<Style>("FocusRing") };
        System.Windows.Automation.AutomationProperties.SetName(card, def.Name);
        card.MouseEnter += (_, _) => { if (_picked != def) card.SetResourceReference(Border.BackgroundProperty, "HoverRaised"); };
        card.MouseLeave += (_, _) => PaintCards();
        card.MouseLeftButtonDown += (_, e) =>
        {
            e.Handled = true;
            if (e.ClickCount == 2) Add(def, _picked == def ? _options : new Dictionary<string, string>());
            else Pick(def, colour);
        };
        card.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter && _picked == def) { e.Handled = true; Add(def, _options); }
            else if (e.Key is Key.Enter or Key.Space) { e.Handled = true; Pick(def, colour); }
        };
        _cards.Add((card, def, colour));
        return card;
    }

    private void PaintCards()
    {
        foreach (var (card, def, colour) in _cards)
        {
            bool on = def == _picked;
            if (on) card.SetResourceReference(Border.BackgroundProperty, "AccentSoft"); else card.SetValue(Border.BackgroundProperty, Brushes.Transparent);
            card.SetResourceReference(Border.BorderBrushProperty, "Line");
        }
    }

    private void Pick(HudWidgetDef? def, string colour)
    {
        if (def is null) return;
        if (_picked != def) _options.Clear();
        _picked = def;
        _pickedColour = colour;
        _name.Text = def.Name;
        _about.Text = def.Description;
        PaintCards();
        FillChoices();
        Redraw();
    }

    private void Redraw()
    {
        if (_picked is { } def) _image.Source = _render(def, _options, 1);
    }

    private void FillChoices()
    {
        _choices.Children.Clear();
        if (_picked is not { } def) return;
        if (AddWidgetGroups.StyleOf(def) is { } style)
        {
            _choices.Children.Add(new TextBlock { Text = StyleTip, Style = Ui.Res<Style>("Caption"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 6) });
            string current = _options.TryGetValue(style.Key, out var v) ? v : style.Default ?? style.Choices[0].Id;
            var tiles = new WrapPanel();
            foreach (var choice in style.Choices)
            {
                var options = new Dictionary<string, string>(_options) { [style.Key] = choice.Id };
                tiles.Children.Add(StyleTile(choice, _render(def, options, 0.5), choice.Id == current, () =>
                {
                    _options[style.Key] = choice.Id;
                    FillChoices();
                    Redraw();
                }));
            }
            _choices.Children.Add(tiles);
        }
        else if (AddWidgetGroups.ShowsOf(def) is { } shows)
        {
            _choices.Children.Add(new TextBlock { Text = ShowsTip, Style = Ui.Res<Style>("Caption"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 6) });
            string current = _options.TryGetValue(shows.Key, out var v) ? v : shows.Default ?? shows.Choices[0].Id;
            var button = GroupedPicker.Create(shows.Choices, current, choice =>
            {
                _options[shows.Key] = choice.Id;
                Redraw();
            }, 300);
            button.HorizontalAlignment = HorizontalAlignment.Left;
            System.Windows.Automation.AutomationProperties.SetName(button, shows.Label);
            _choices.Children.Add(button);
        }
    }

    private FrameworkElement StyleTile(HudChoice choice, ImageSource? picture, bool on, Action pick)
    {
        var image = new Image { Source = picture, Stretch = Stretch.Uniform, StretchDirection = StretchDirection.DownOnly, Height = TileImageHeight };
        var label = TextFit.TipWhenTrimmed(new TextBlock { Text = choice.Label, Style = Ui.Res<Style>("Caption"), TextTrimming = TextTrimming.CharacterEllipsis, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 3, 0, 0) });
        var tile = new Border { Width = TileWidth, Padding = new Thickness(4), Margin = new Thickness(0, 0, 6, 6), BorderThickness = new Thickness(1.5), Cursor = Cursors.Hand, Focusable = true, FocusVisualStyle = Ui.Res<Style>("FocusRing"), ToolTip = choice.Help ?? choice.Label, Child = new StackPanel { Children = { image, label } } };
        tile.SetResourceReference(Border.CornerRadiusProperty, "R.Small");
        tile.SetResourceReference(Border.BackgroundProperty, "SurfaceAlt");
        tile.SetResourceReference(Border.BorderBrushProperty, on ? _pickedColour : "LineStrong");
        System.Windows.Automation.AutomationProperties.SetName(tile, choice.Label);
        tile.MouseLeftButtonUp += (_, e) => { e.Handled = true; pick(); };
        tile.KeyDown += (_, e) =>
        {
            if (e.Key is not (Key.Enter or Key.Space)) return;
            e.Handled = true;
            pick();
        };
        return tile;
    }

    private void Add(HudWidgetDef def, IReadOnlyDictionary<string, string> options)
    {
        _add(def, new Dictionary<string, string>(options));
        _modal.CloseModal(true);
    }

    private double Top(FrameworkElement element) => element.TranslatePoint(new Point(0, 0), _list).Y;

    private void Jump(int category)
    {
        _category = category;
        PaintSide();
        int copy = 0;
        if (_sections.FirstOrDefault(s => s.Copy == copy && s.Category == category) is not { Head: { } head }) return;
        _quietUntil = Environment.TickCount64 + (long)JumpQuiet;
        Glide(Top(head));
    }

    private void Glide(double target)
    {
        if (_glide is not null) System.Windows.Media.CompositionTarget.Rendering -= _glide;
        double from = _scroll.VerticalOffset;
        long start = Environment.TickCount64;
        _wrapping = true;
        _glide = (_, _) =>
        {
            double t = Math.Min(1, (Environment.TickCount64 - start) / GlideMs);
            double eased = 1 - Math.Pow(1 - t, 3);
            _scroll.ScrollToVerticalOffset(from + (target - from) * eased);
            if (t < 1) return;
            System.Windows.Media.CompositionTarget.Rendering -= _glide;
            _glide = null;
            _wrapping = false;
        };
        System.Windows.Media.CompositionTarget.Rendering += _glide;
    }

    private void Scrolled()
    {
        if (_wrapping || _sections.Count == 0) return;
        double offset = _scroll.VerticalOffset;
        if (!Searching && _sections.FirstOrDefault(s => s.Copy == 0) is { Head: { } first } && _sections.FirstOrDefault(s => s.Copy == 1) is { Head: { } second })
        {
            double cycle = Top(second) - Top(first);
            if (cycle > 0 && (offset < cycle * 0.5 || offset > cycle * 2))
            {
                _wrapping = true;
                _scroll.ScrollToVerticalOffset(offset + (offset < cycle * 0.5 ? cycle : -cycle));
                _wrapping = false;
                return;
            }
        }
        if (Environment.TickCount64 < _quietUntil) return;
        int top = _category;
        foreach (var (_, category, head) in _sections)
            if (Top(head) <= offset + 8) top = category;
        if (top == _category) return;
        _category = top;
        PaintSide();
    }
}
