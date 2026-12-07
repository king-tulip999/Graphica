using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Core.Config;
using Core.Controls;
using Core.SimRacing.Hud;
using Core.SimRacing.Hud.Editors;
using Core.SimRacing.Race;
using Core.Theme;
using Core.Views.HudSettings;

namespace Core.Views.Pages;

internal sealed partial class RaceHudWidgets
{
    private const double WellPad = 8, NoteRoom = 22, WellMinHeight = 160, SettingsWidth = 480, StackBelowWidth = 820;

    internal readonly record struct PanelTarget(string? SettingId, string? Key, string? Id, string? Tab = null);

    private sealed record EditorGroup(string Title, Func<List<FrameworkElement>> Rows, IReadOnlyList<string> Settings);

    private sealed record EditorTab(string Title, IReadOnlyList<EditorGroup> Groups);

    private Grid? _well;
    private Grid? _previewHost;
    private ScrollViewer? _pageScroll;
    private readonly TranslateTransform _previewFollow = new();
    private double _laidWidth, _laidHeight;
    private string? _tab;
    private StackPanel? _tabBody;
    private Border? _settings;
    private List<EditorTab> _tabs = new();
    private string _foldKind = "";
    private readonly Dictionary<string, string?> _openFolds = new(StringComparer.OrdinalIgnoreCase);
    private (string? Setting, (string Key, string Id)? Item) _pin;
    private readonly List<(FrameworkElement Head, List<FrameworkElement> Rows)> _groupHeads = new();

    private FrameworkElement Editor(HudWidgetConfig w, HudWidgetDef def, FrameworkElement bar)
    {
        var preview = new DockPanel { LastChildFill = true };
        DockPanel.SetDock(bar, Dock.Top);
        preview.Children.Add(bar);
        preview.Children.Add(PreviewCard(w, def));
        var settings = SettingsColumn(w, def);
        var grid = new Grid();
        var previewColumn = new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) };
        var gapColumn = new ColumnDefinition { Width = new GridLength(Ui.PanelSpacing) };
        var settingsColumn = new ColumnDefinition { Width = new GridLength(SettingsWidth) };
        grid.ColumnDefinitions.Add(previewColumn);
        grid.ColumnDefinitions.Add(gapColumn);
        grid.ColumnDefinitions.Add(settingsColumn);
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        Grid.SetColumn(settings, 2);
        grid.Children.Add(preview);
        grid.Children.Add(settings);
        bool stacked = false;
        grid.SizeChanged += (_, e) =>
        {
            bool stack = e.NewSize.Width < StackBelowWidth;
            if (stack == stacked) return;
            stacked = stack;
            gapColumn.Width = new GridLength(stack ? 0 : Ui.PanelSpacing);
            settingsColumn.Width = stack ? new GridLength(0) : new GridLength(SettingsWidth);
            Grid.SetColumn(settings, stack ? 0 : 2);
            Grid.SetRow(settings, stack ? 1 : 0);
            settings.Margin = new Thickness(0, stack ? Ui.PanelSpacing : 0, 0, 0);
        };
        return grid;
    }

    private FrameworkElement PreviewCard(HudWidgetConfig w, HudWidgetDef def)
    {
        _context = new HudSettingContext
        {
            Def = def, W = w, Frame = _section.Preview.Race.Frame, KnownClasses = S.KnownClasses,
            Set = values => SetValues(w, def, values), Rebuild = () => Fill(), Pictures = (id, choices) => Pictures(w, def, id, choices),
            Overlay = S, OverlayChanged = () => { Changed(); if (_preview is not null) DrawPreview(w); },
        };
        _preview = new LiveImage { Stretch = Stretch.None, RenderTransform = _previewNudge };
        RenderOptions.SetBitmapScalingMode(_preview, BitmapScalingMode.NearestNeighbor);
        _previewMarks = new Canvas { IsHitTestVisible = false };
        _previewEdge = Hairline.Frame(new Border { Margin = new Thickness(-1), IsHitTestVisible = false, SnapsToDevicePixels = true });
        _previewEdge.Visibility = Visibility.Collapsed;
        _previewHighlight = new Canvas { IsHitTestVisible = false };
        var previewHost = new Grid
        {
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(WellPad),
            Background = Brushes.Transparent, Children = { _preview, _previewEdge, _previewHighlight, _previewMarks },
        };
        _previewHost = previewHost;
        if (!IsCustom(w)) HookPreviewDrag(previewHost, w);
        _previewNote = TextFit.TipWhenTrimmed(new TextBlock { Style = Ui.Res<Style>("Caption"), TextWrapping = TextWrapping.NoWrap, TextTrimming = TextTrimming.CharacterEllipsis, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(WellPad, 0, WellPad, 0) });
        var scroll = new ScrollViewer
        {
            Content = new StackPanel { Children = { previewHost, _previewNote } }, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
            VerticalAlignment = VerticalAlignment.Top, Focusable = false, RenderTransform = _previewFollow,
        };
        _well = new Grid { ClipToBounds = true, MinHeight = WellMinHeight, Children = { scroll } };
        _well.MouseLeftButtonDown += (_, e) => { if (!e.Handled) ClosePanel(); };
        _well.SizeChanged += (_, e) =>
        {
            if (Math.Abs(e.NewSize.Width - e.PreviousSize.Width) > 1) DrawPreview(w);
            FollowScroll();
        };
        _well.Loaded += (_, _) => HookPageScroll();
        _well.Unloaded += (_, _) => UnhookPageScroll();
        _well.Background = WidgetCreatorWindow.Backdrop(8);

        var title = Ui.StripTitle("Preview");
        title.Margin = new Thickness(0, 0, 10, 0);
        _previewHidden = Ui.IconText("I.EyeOff", new TextBlock { Text = "Hidden in game", Style = Ui.Res<Style>("Caption"), TextWrapping = TextWrapping.NoWrap }, "TextMuted");
        _previewHidden.VerticalAlignment = VerticalAlignment.Center;
        _previewHidden.Margin = new Thickness(0, 0, 10, 0);
        _previewHidden.Visibility = w.Enabled ? Visibility.Collapsed : Visibility.Visible;
        var head = new DockPanel { LastChildFill = true };
        DockPanel.SetDock(title, Dock.Left);
        DockPanel.SetDock(_previewHidden, Dock.Left);
        head.Children.Add(title);
        head.Children.Add(_previewHidden);
        {
            _previewTip = TextFit.TipWhenTrimmed(new TextBlock
            {
                Text = "Click a part to edit it, right-click for more options", Style = Ui.Res<Style>("Caption"),
                TextWrapping = TextWrapping.NoWrap, TextTrimming = TextTrimming.CharacterEllipsis,
            });
            var tip = Ui.IconText("I.Move", _previewTip, "TextMuted");
            tip.VerticalAlignment = VerticalAlignment.Center;
            tip.HorizontalAlignment = HorizontalAlignment.Right;
            tip.Margin = new Thickness(10, 0, 0, 0);
            head.Children.Add(tip);
        }
        var headBar = new Tile { Style = Ui.Res<Style>("Inset"), Padding = new Thickness(14, 10, 10, 10), Child = head, Margin = new Thickness(0, 0, 0, Ui.PanelSpacing) };
        headBar.SetResourceReference(Border.BackgroundProperty, "SurfaceAlt");

        var body = new DockPanel { LastChildFill = true };
        DockPanel.SetDock(headBar, Dock.Top);
        body.Children.Add(headBar);
        body.Children.Add(_well);
        var card = new Border { Child = body };
        _previewWell = card;
        return card;
    }

    private FrameworkElement SettingsColumn(HudWidgetConfig w, HudWidgetDef def)
    {
        _settings = new Border();
        FillSettings(w, def);
        return _settings;
    }

    private void RefreshTabs(HudWidgetConfig w, HudWidgetDef def)
    {
        if (_settings is null || Tabs(w, def).Select(t => t.Title).SequenceEqual(_tabs.Select(t => t.Title))) return;
        FillSettings(w, def);
    }

    private void FillSettings(HudWidgetConfig w, HudWidgetDef def)
    {
        _tabs = Tabs(w, def);
        _foldKind = w.Kind;
        if (!_openFolds.ContainsKey(w.Kind)) _openFolds[w.Kind] = _tabs[0].Title;
        if (_tab is { } wanted && _tabs.Any(t => t.Title == wanted)) OpenFold = wanted;
        _tabBody = new StackPanel();
        var headBar = new Tile
        {
            Style = Ui.Res<Style>("Inset"), Padding = new Thickness(14, 10, 10, 10), Margin = new Thickness(0, 0, 0, Ui.PanelSpacing),
            Child = Ui.StripTitle("Settings"),
        };
        headBar.SetResourceReference(Border.BackgroundProperty, "SurfaceAlt");
        var column = new DockPanel { LastChildFill = true };
        DockPanel.SetDock(headBar, Dock.Top);
        column.Children.Add(headBar);
        column.Children.Add(_tabBody);
        _settings!.Child = column;
        ShowTab();
    }

    private string? OpenFold
    {
        get => _openFolds.GetValueOrDefault(_foldKind);
        set => _openFolds[_foldKind] = value;
    }

    private void ToggleFold(string tab)
    {
        if (OpenFold == tab) OpenFold = null;
        else
        {
            OpenFold = tab;
            _tab = tab;
        }
        ShowTab();
    }

    private void ShowTab()
    {
        if (_tabBody is null || _tabs.Count == 0) return;
        KeepScroll(_tabBody);
        _rows.Clear();
        _groupHeads.Clear();
        _subRows.Clear();
        _tabBody.Children.Clear();
        var open = OpenFold;
        foreach (var tab in _tabs)
        {
            bool isOpen = open == tab.Title;
            var fold = new StackPanel { Children = { FoldHead(tab, isOpen) } };
            if (isOpen)
            {
                var body = new StackPanel { Margin = new Thickness(0, 0, 0, 4) };
                foreach (var group in tab.Groups)
                {
                    var rows = group.Rows();
                    var box = new SettingGroup(group.Title, true, null, foldable: false);
                    foreach (var r in Arrange(group, rows)) box.Add(r);
                    _groupHeads.Add((box, rows));
                    body.Children.Add(box);
                }
                fold.Children.Add(body);
            }
            _tabBody.Children.Add(new Tile { Style = Ui.Res<Style>("Inset"), Padding = new Thickness(6, 2, 12, 2), Margin = new Thickness(0, 0, 0, 8), Child = fold });
        }
        if (_tabBody.Children[^1] is FrameworkElement last) last.Margin = new Thickness(0);
        RefreshVisibility();
    }

    private List<FrameworkElement> Arrange(EditorGroup group, List<FrameworkElement> rows)
    {
        if (_context is not { } c || group.Settings.Count != rows.Count) return rows;
        var editor = c.Def.EditorDef;
        var settings = group.Settings.Select(id => editor.Setting(id)).ToList();
        bool IsSwitch(HudSetting? s) => s is OptionSetting o && c.Def.Option(o.Key) is { Kind: HudOptionKind.Bool };
        int PairKind(HudSetting? s) => IsSwitch(s) ? 1 : s is OptionSetting o && c.Def.Option(o.Key) is { Kind: HudOptionKind.Int or HudOptionKind.Number, Slider: false } ? 2 : 0;
        int pairKind = 0;
        var parent = new int[rows.Count];
        for (int i = 0; i < rows.Count; i++)
        {
            parent[i] = -1;
            if (settings[i] is not { ShowIf: not null } s) continue;
            for (int p = i - 1; p >= 0; p--)
                if (IsSwitch(settings[p]) && Follows(c, s, ((OptionSetting)settings[p]!).Key)) { parent[i] = p; break; }
        }
        var laid = new List<FrameworkElement>();
        var pairs = new List<FrameworkElement>();
        void Flush()
        {
            if (pairs.Count == 1) laid.Add(pairs[0]);
            else if (pairs.Count > 1)
            {
                var split = new SplitColumns { ColumnGap = 12 };
                foreach (var r in pairs) split.Children.Add(r);
                laid.Add(split);
            }
            pairs.Clear();
        }
        for (int i = 0; i < rows.Count; i++)
        {
            if (parent[i] >= 0) continue;
            var children = Enumerable.Range(i + 1, rows.Count - i - 1).Where(k => parent[k] == i).ToList();
            if (children.Count == 0 && PairKind(settings[i]) is > 0 and var kind)
            {
                if (kind != pairKind) Flush();
                pairKind = kind;
                pairs.Add(rows[i]);
                continue;
            }
            Flush();
            laid.Add(rows[i]);
            if (children.Count == 0) continue;
            var under = new StackPanel();
            foreach (var k in children) under.Children.Add(rows[k]);
            var indent = new Border { Child = under, BorderThickness = Hairline.Edges(Sides.Left), Padding = new Thickness(12, 0, 0, 0), Margin = new Thickness(SubIndent, 0, 0, 2) };
            indent.SetResourceReference(Border.BorderBrushProperty, "LineStrong");
            _subRows.Add((indent, under));
            laid.Add(indent);
        }
        Flush();
        return laid;
    }

    private const double SubIndent = 9;

    private readonly List<(Border Indent, StackPanel Rows)> _subRows = new();

    private static bool Follows(HudSettingContext c, HudSetting s, string key)
    {
        var on = new HudWidgetConfig { Options = new Dictionary<string, string>(c.W.Options, StringComparer.OrdinalIgnoreCase) { [key] = "true" } };
        var off = new HudWidgetConfig { Options = new Dictionary<string, string>(c.W.Options, StringComparer.OrdinalIgnoreCase) { [key] = "false" } };
        return s.Visible(new HudOptions(c.Def, on)) && !s.Visible(new HudOptions(c.Def, off));
    }

    private Button FoldHead(EditorTab tab, bool open)
    {
        var chevron = new Icon { Width = 11, Height = 11, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 9, 0), Data = Ui.Res<Geometry>(open ? "I.ChevronDown" : "I.ChevronRight") };
        chevron.SetResourceReference(Control.ForegroundProperty, open ? "Accent" : "TextMuted");
        var text = new StackPanel { Children = { new TextBlock { Text = tab.Title, Style = Ui.Res<Style>("Body"), FontWeight = FontWeights.SemiBold } } };
        var line = new DockPanel { LastChildFill = true };
        DockPanel.SetDock(chevron, Dock.Left);
        line.Children.Add(chevron);
        line.Children.Add(text);
        var head = new Button { Style = Ui.Res<Style>("QuietButton"), Content = line, HorizontalContentAlignment = HorizontalAlignment.Stretch, Padding = new Thickness(6, 8, 2, 8) };
        ClickGuard.SetAllowRepeat(head, true);
        System.Windows.Automation.AutomationProperties.SetName(head, tab.Title);
        head.Click += (_, _) => ToggleFold(tab.Title);
        return head;
    }

    private void RebuildTab() => _tabBody?.Dispatcher.BeginInvoke(ShowTab, System.Windows.Threading.DispatcherPriority.Background);

    private List<EditorTab> Tabs(HudWidgetConfig w, HudWidgetDef def)
    {
        var editor = def.EditorDef;
        var common = CommonGroups(w, def);
        List<EditorGroup> WidgetGroups(string page) => editor.Groups.Where(g => editor.PageOf(g) == page)
            .Select(g => new EditorGroup(g.Title ?? page, () => g.Settings.Select(s => IsList(def, s) ? ListRow(def, w, s, g.Settings.Count(x => IsList(def, x)) > 1) : Row(s)).ToList(), g.Settings.Select(s => s.Id).ToList()))
            .ToList();
        var commonTabs = common.Select(c => c.Tab).Distinct().ToList();
        var options = new HudOptions(def, w);
        bool Shows(string page) => editor.Groups.Where(g => editor.PageOf(g) == page).SelectMany(g => g.Settings).Any(s => s.Visible(options));
        var tabs = new List<EditorTab>();
        foreach (var page in editor.Pages.Where(p => !commonTabs.Contains(p) && Shows(p)))
            tabs.Add(new EditorTab(page, WidgetGroups(page)));
        if (IsCustom(w)) tabs.Add(PartsEditorTab(w));
        foreach (var tab in commonTabs)
            tabs.Add(new EditorTab(tab, common.Where(c => c.Tab == tab).Select(c => new EditorGroup(c.Title, c.Rows, Array.Empty<string>())).Concat(WidgetGroups(tab)).ToList()));
        return tabs.OrderBy(t => TabRank(t.Title)).ToList();
    }

    private static double TabRank(string title) => title switch
    {
        PartsTab => -1,
        "Display" => 0,
        SimRacing.Hud.Editors.TablePages.Shows => 1,
        SimRacing.Hud.Editors.TablePages.Look => 2,
        "Bars" => 3,
        SimRacing.Hud.Editors.TablePages.Warnings => 3.5,
        SimRacing.Hud.Editors.TablePages.More => 5,
        "Sections" => 4,
        StyleTab => 6,
        "Visibility" => 7,
        "Placement" => 8,
        _ => 2,
    };

    private string? TabOf(string settingId) =>
        _tabs.FirstOrDefault(t => t.Groups.Any(g => g.Settings.Contains(settingId, StringComparer.OrdinalIgnoreCase)))?.Title;

    private void HookPageScroll()
    {
        UnhookPageScroll();
        DependencyObject? node = _well;
        while (node is not null && node is not ScrollViewer) node = VisualTreeHelper.GetParent(node);
        _pageScroll = node as ScrollViewer;
        if (_pageScroll is not null) _pageScroll.ScrollChanged += OnPageScroll;
        FollowScroll();
    }

    private void UnhookPageScroll()
    {
        if (_pageScroll is not null) _pageScroll.ScrollChanged -= OnPageScroll;
        _pageScroll = null;
    }

    private void OnPageScroll(object sender, ScrollChangedEventArgs e) => FollowScroll();

    private void FollowScroll()
    {
        if (_well is null) return;
        double shift = 0;
        if (_pageScroll is not null && _well.IsVisible && _pageScroll.IsAncestorOf(_well))
        {
            double above = -_well.TranslatePoint(new Point(0, 0), _pageScroll).Y;
            double room = _well.ActualHeight - WellPad * 2 - NoteRoom - _laidHeight * _previewScale;
            shift = Math.Round(Math.Clamp(above, 0, Math.Max(0, room)));
        }
        if (Math.Abs(_previewFollow.Y - shift) > 0.1) _previewFollow.Y = shift;
    }

    private double WellHeight() => Math.Max(WellMinHeight, Math.Ceiling(_laidHeight * _previewScale + WellPad * 2 + NoteRoom));

    private void ClosePanel()
    {
        _pin = (null, null);
        Highlight(null);
    }

    private void RebuildPanel() => RebuildTab();

    private void OpenPanel(PanelTarget target)
    {
        string? tab = target.Tab ?? (target.SettingId is { } sid ? TabOf(sid) : _tabs.FirstOrDefault()?.Title);
        if (tab is not null && _tabs.Any(t => t.Title == tab))
        {
            _tab = tab;
            if (OpenFold != tab)
            {
                OpenFold = tab;
                ShowTab();
            }
        }
        _pin = (target.SettingId, target.Key is { } k && target.Id is { } id ? (k, id) : null);
        Highlight(_pin.Setting, _pin.Item);
        if (_pin.Item is { } pinned)
        {
            System.Windows.Threading.Dispatcher.CurrentDispatcher.BeginInvoke(() =>
            {
                if (_lit.FirstOrDefault(l => l.Setting == _pin.Setting && l.Key == pinned.Key && l.Id == pinned.Id).Box is { } lit) lit.BringIntoView();
            }, System.Windows.Threading.DispatcherPriority.Loaded);
            return;
        }
        if (target.SettingId is { } setting && _rows.FirstOrDefault(r => string.Equals(r.Setting.Id, setting, StringComparison.OrdinalIgnoreCase)).Row is { } row)
            row.Dispatcher.BeginInvoke(() => row.BringIntoView(), System.Windows.Threading.DispatcherPriority.Loaded);
    }

    private static bool IsList(HudWidgetDef def, HudSetting s) =>
        s is PickerSetting or LanesSetting || s is OptionSetting o && def.Option(o.Key) is { Kind: HudOptionKind.Columns };

    private FrameworkElement Row(HudSetting setting)
    {
        var row = Linked(setting, SettingRows.Build(setting, _context!));
        SettingRows.MarkUnavailable(setting, row, _context!.Options);
        _rows.Add((setting, row));
        return row;
    }

    private FrameworkElement ListRow(HudWidgetDef def, HudWidgetConfig w, HudSetting setting, bool titled)
    {
        var row = Linked(setting, PickerGrid(def, w, setting, titled), () => _laneKey.TryGetValue(setting.Id, out var key) ? (key, "") : null);
        _rows.Add((setting, row));
        return row;
    }

    private readonly Dictionary<string, int> _lanePick = new(StringComparer.OrdinalIgnoreCase);

    private readonly Dictionary<string, string> _laneKey = new(StringComparer.OrdinalIgnoreCase);

    private FrameworkElement PickerGrid(HudWidgetDef def, HudWidgetConfig w, HudSetting setting, bool titled)
    {
        var picker = setting switch
        {
            PickerSetting p => p,
            OptionSetting o => new PickerSetting(o.Key, FieldSettings.NoCategories) { Label = o.Label },
            _ => null,
        };
        var lanes = setting is LanesSetting ls ? ls.Lanes.Select(x => (x.Key, Lane: (string?)x.Lane)).ToList() : new List<(string Key, string? Lane)> { (picker!.Key, null) };
        var option = def.Option(lanes[0].Key)!;
        var options = _context!.Options;
        Func<string, bool> offered = id => picker?.Offers?.Invoke(options, id) ?? true;
        var choices = option.Choices.Where(c => offered(c.Id)).ToList();
        var categories = setting is LanesSetting lc ? lc.Categories : picker!.Categories;
        var model = new ItemPickerModel(choices, lanes.Select(l => ItemPickerModel.Split(options.Value(l.Key))));
        var hidden = (_painter.Overflow ?? new()).ToHashSet();
        int lane = Math.Clamp(_lanePick.TryGetValue(setting.Id, out int picked) ? picked : Math.Max(0, model.Lanes.FindIndex(l => l.Count > 0)), 0, lanes.Count - 1);
        (string Key, string Id)? laneMark = lanes.Count > 1 ? (lanes[lane].Key, "") : null;
        if (laneMark is { } mark) _laneKey[setting.Id] = mark.Key; else _laneKey.Remove(setting.Id);

        void Apply()
        {
            var values = model.Values;
            var change = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < lanes.Count; i++)
                change[lanes[i].Key] = picker?.Offers is null ? values[i] : ItemPickerModel.KeepUnoffered(values[i], options.Value(lanes[i].Key), offered);
            _context!.Set(change);
        }

        var groups = new List<(string? Title, List<FrameworkElement> Ticks)>();
        foreach (var (title, items) in model.Grouped(categories, ""))
        {
            var ticks = new List<FrameworkElement>();
            foreach (var choice in items)
            {
                string id = choice.Id;
                int at = model.Lanes.FindIndex(l => l.Contains(id));
                var tick = PickTick(choice, at == lane, at >= 0 && at != lane ? lanes[at].Lane : null, hidden.Contains((lanes[lane].Key, id)), now =>
                {
                    for (int i = 0; i < model.Lanes.Count; i++) model.Remove(i, id);
                    if (now) model.Add(id, lane);
                    Apply();
                    RebuildTab();
                });
                string key = lanes[lane].Key;
                tick = Lights(new Border { Child = tick, BorderThickness = Hairline.Edges(), Padding = new Thickness(8, 0, 4, 0), Background = Brushes.Transparent, BorderBrush = Brushes.Transparent }, setting.Id, key, id);
                tick.MouseEnter += (_, _) => Highlight(setting.Id, (key, id));
                tick.MouseLeave += (_, _) => { if (_hoverSetting == setting.Id) Highlight(setting.Id, laneMark); };
                ticks.Add(tick);
            }
            groups.Add((title, ticks));
        }

        var grid = new Grid { Margin = new Thickness(0, lanes.Count > 1 ? 10 : 4, 0, 2) };
        int laidColumns = 0;
        double laidWidth = 0;
        void Lay()
        {
            double width = grid.ActualWidth;
            int columns = width is > 0 and < 520 ? 2 : 3;
            if (grid.Children.Count > 0 && columns == laidColumns && Math.Abs(width - laidWidth) < 24) return;
            laidColumns = columns;
            laidWidth = width;
            grid.Children.Clear();
            grid.ColumnDefinitions.Clear();
            var stacks = new StackPanel[columns];
            for (int c = 0; c < columns; c++)
            {
                if (c > 0) grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(Ui.PanelSpacing) });
                grid.ColumnDefinitions.Add(new ColumnDefinition());
                stacks[c] = new StackPanel();
                Grid.SetColumn(stacks[c], c * 2);
                grid.Children.Add(stacks[c]);
            }
            bool loose = groups.Count == 1 && groups[0].Title is null;
            var blocks = new List<StackPanel>();
            foreach (var (title, ticks) in loose ? groups[0].Ticks.Select(t => ((string?)null, new List<FrameworkElement> { t })).ToList() : groups)
            {
                var block = new StackPanel();
                if (title is not null) block.Children.Add(TerminalFx.Prompted(new TextBlock { Text = title, Style = Ui.Res<Style>("Eyebrow"), Margin = new Thickness(0, 0, 0, 4) }));
                foreach (var tick in ticks)
                {
                    if (tick.Parent is Panel old) old.Children.Remove(tick);
                    block.Children.Add(tick);
                }
                blocks.Add(block);
            }
            double gap = loose ? 0 : 10;
            double columnWidth = width > 0 ? Math.Max(60, (width - Ui.PanelSpacing * (columns - 1)) / columns) : 200;
            var heights = blocks.Select(b =>
            {
                System.Windows.Documents.TextElement.SetFontFamily(b, System.Windows.Documents.TextElement.GetFontFamily(grid));
                System.Windows.Documents.TextElement.SetFontSize(b, System.Windows.Documents.TextElement.GetFontSize(grid));
                b.Measure(new Size(columnWidth, double.PositiveInfinity));
                return b.DesiredSize.Height + gap;
            }).ToList();
            var placed = GridLayout.SplitEven(heights, columns);
            for (int i = 0; i < blocks.Count; i++)
            {
                var column = stacks[placed[i]];
                blocks[i].Margin = new Thickness(0, column.Children.Count == 0 ? 0 : gap, 0, 0);
                column.Children.Add(blocks[i]);
            }
        }
        Lay();
        grid.SizeChanged += (_, e) => { if (e.WidthChanged) Lay(); };

        var root = new StackPanel { Margin = new Thickness(0, 4, 0, 2) };
        if (titled && categories.Count == 0) root.Children.Add(Ui.SubHeader(picker?.Label ?? option.Label, first: true));
        if (lanes.Count > 1)
        {
            var pair = new Grid();
            pair.ColumnDefinitions.Add(new ColumnDefinition());
            pair.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(Ui.PanelSpacing) });
            pair.ColumnDefinitions.Add(new ColumnDefinition());
            var first = LaneButton(setting.Id, lanes[0].Key, lanes[0].Lane, model.Lanes[0].Count, lane == 0, 0, top: true, laneMark);
            var second = LaneButton(setting.Id, lanes[1].Key, lanes[1].Lane, model.Lanes[1].Count, lane == 1, 1, top: false, laneMark);
            Grid.SetColumn(second, 2);
            pair.Children.Add(first);
            pair.Children.Add(second);
            root.Children.Add(pair);
        }
        root.Children.Add(grid);
        return root;
    }

    private Border LaneButton(string settingId, string key, string? name, int count, bool on, int index, bool top, (string Key, string Id)? current)
    {
        var glyph = new Border { Width = 22, Height = 15, BorderThickness = new Thickness(1.5, top ? 4 : 1.5, 1.5, top ? 1.5 : 4), CornerRadius = ThemeManager.Round(3), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 10, 0) };
        glyph.SetResourceReference(Border.BorderBrushProperty, on ? "Accent" : "TextFaint");
        var label = new TextBlock { Text = (name ?? "") + " bar", Style = Ui.Res<Style>("Body"), FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center };
        var tally = new TextBlock { Text = RaceFormat.Count(count, "item"), Style = Ui.Res<Style>("Caption"), VerticalAlignment = VerticalAlignment.Center };
        var dock = new DockPanel();
        DockPanel.SetDock(glyph, Dock.Left);
        DockPanel.SetDock(tally, Dock.Right);
        dock.Children.Add(glyph);
        dock.Children.Add(tally);
        dock.Children.Add(label);
        var button = Hairline.Frame(new Border { Height = 36, Padding = new Thickness(12, 0, 12, 0), CornerRadius = ThemeManager.Round(8), Child = dock, Cursor = on ? null : Cursors.Hand, Focusable = !on, FocusVisualStyle = Ui.Res<Style>("FocusRing") });
        button.SetResourceReference(Border.BackgroundProperty, on ? "AccentSoft" : "TileRaised");
        button.SetResourceReference(Border.BorderBrushProperty, on ? "Accent" : "Line");
        System.Windows.Automation.AutomationProperties.SetName(button, label.Text);
        button.MouseEnter += (_, _) => Highlight(settingId, (key, ""));
        button.MouseLeave += (_, _) => { if (_hoverSetting == settingId) Highlight(settingId, current); };
        if (!on)
        {
            void Pick() { _lanePick[settingId] = index; RebuildTab(); }
            button.MouseEnter += (_, _) => button.SetResourceReference(Border.BorderBrushProperty, "LineStrong");
            button.MouseLeave += (_, _) => button.SetResourceReference(Border.BorderBrushProperty, "Line");
            button.MouseLeftButtonUp += (_, e) => { e.Handled = true; Pick(); };
            button.KeyDown += (_, e) => { if (e.Key is Key.Enter or Key.Space) { e.Handled = true; Pick(); } };
        }
        return button;
    }

    private static FrameworkElement PickTick(HudChoice choice, bool on, string? otherLane, bool doesntFit, Action<bool> toggle)
    {
        var name = new TextBlock { Text = choice.Label, Style = Ui.Res<Style>("Body"), TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center };
        if (!on) name.SetResourceReference(TextBlock.ForegroundProperty, "TextMuted");
        var tick = ToggleCards.Row(Ui.Switch(on, toggle), name, null);
        tick.VerticalAlignment = VerticalAlignment.Center;
        tick.Margin = new Thickness(0, 2, 0, 2);
        System.Windows.Automation.AutomationProperties.SetName(tick, choice.Label);
        if (otherLane is not null)
        {
            tick.Opacity = 0.45;
            tick.ToolTip = "On the " + otherLane.ToLowerInvariant() + " bar. Tick to move it here";
        }
        else if (doesntFit) tick.ToolTip = "No room for it in the widget, so it isn't drawn";
        else if (choice.Help is { } help) tick.ToolTip = help;
        if (!doesntFit || !on) return tick;
        var tag = new TextBlock { Text = "Doesn't fit", Style = Ui.Res<Style>("Caption"), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 0, 0) };
        var dock = new DockPanel();
        DockPanel.SetDock(tag, Dock.Right);
        dock.Children.Add(tag);
        dock.Children.Add(tick);
        return dock;
    }

    private (string Setting, string Key, string? Id)? PartAt(HudEditorDef editor, Point at)
    {
        var p = PainterPoint(at);
        (string, string, string?)? best = null;
        float bestArea = float.MaxValue;
        void Consider(string key, string? id, System.Drawing.RectangleF box)
        {
            float area = box.Width * box.Height;
            if (!box.Contains(p) || area >= bestArea || editor.SettingForRegion(key) is not { } setting) return;
            best = (setting, key, id);
            bestArea = area;
        }
        foreach (var (id, box) in _painter.Regions ?? new()) Consider(id, null, box);
        foreach (var (key, id, box) in _painter.Items ?? new()) Consider(key, id, box);
        return best;
    }

    internal (string? Selected, string? Tab) Keep() => (_selected, _tab);

    internal void Restore((string? Selected, string? Tab) keep)
    {
        if (keep.Selected is null || Layout?.Widgets.All(w => w.Id != keep.Selected) != false) return;
        _selected = keep.Selected;
        _tab = keep.Tab;
        Fill();
    }

    internal void SweepSelect(string kind)
    {
        if (Layout is not { } layout || HudCatalog.Find(kind) is not { } def) return;
        if (layout.Widgets.Any(w => w.Kind == kind)) Select(kind);
        else Add(def);
    }

    internal IReadOnlyList<(string Name, PanelTarget Target)> SweepParts()
    {
        var list = new List<(string, PanelTarget)>();
        if (Selected() is null) return list;
        foreach (var tab in _tabs)
            list.Add(("tab-" + string.Join("-", tab.Title.ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries)), new PanelTarget(null, null, null, tab.Title)));
        if (_tabs.Count > 0) list.Add(("all", new PanelTarget(null, null, null, _tabs[0].Title)));
        return list;
    }

    internal void SweepOpen(PanelTarget target) => OpenPanel(target);

    private List<ComboBox> PanelCombos()
    {
        var found = new List<ComboBox>();
        void Walk(DependencyObject node)
        {
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(node); i++)
            {
                var child = VisualTreeHelper.GetChild(node, i);
                if (child is ComboBox { IsVisible: true } combo) found.Add(combo);
                else Walk(child);
            }
        }
        if (_tabBody is not null) Walk(_tabBody);
        return found;
    }

    internal int SweepDropdowns() => PanelCombos().Count;

    internal void SweepOpenDropdown(int index)
    {
        var combos = PanelCombos();
        foreach (var c in combos) c.IsDropDownOpen = false;
        if (index < combos.Count)
        {
            combos[index].BringIntoView();
            combos[index].IsDropDownOpen = true;
        }
    }

    private List<Control> PanelControls()
    {
        var found = new List<Control>();
        void Walk(DependencyObject node)
        {
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(node); i++)
            {
                var child = VisualTreeHelper.GetChild(node, i);
                if (child is UIElement { IsVisible: false } or UIElement { IsEnabled: false }) continue;
                if (child is ComboBox combo) { found.Add(combo); continue; }
                if (child is HotkeyBox or TextBox) continue;
                if (child is System.Windows.Controls.Primitives.ButtonBase button) { found.Add(button); continue; }
                Walk(child);
            }
        }
        if (_tabBody is not null) Walk(_tabBody);
        return found;
    }

    internal async Task SweepExercise(string kind)
    {
        var reported = new HashSet<string>(StringComparer.Ordinal);
        void Report(string issue)
        {
            if (reported.Add(issue)) Services.ScreenshotRunner.RecordError(new InvalidOperationException(issue));
        }
        foreach (var (name, target) in SweepParts())
        {
            OpenPanel(target);
            await Task.Delay(40);
            for (int i = 0; i < SweepActionCap; i++)
            {
                var controls = PanelControls();
                if (i >= controls.Count) break;
                var control = controls[i];
                string label = System.Windows.Automation.AutomationProperties.GetName(control) is { Length: > 0 } n ? n : control is ContentControl { Content: string text } ? text : control.GetType().Name;
                try
                {
                    var peer = System.Windows.Automation.Peers.UIElementAutomationPeer.CreatePeerForElement(control);
                    switch (control)
                    {
                        case ComboBox combo:
                            int before = combo.SelectedIndex;
                            for (int j = 0; j < combo.Items.Count; j++)
                            {
                                combo.SelectedIndex = j;
                                await Task.Delay(10);
                            }
                            if (before >= 0 && before < combo.Items.Count) combo.SelectedIndex = before;
                            break;
                        case RadioButton when peer?.GetPattern(System.Windows.Automation.Peers.PatternInterface.SelectionItem) is System.Windows.Automation.Provider.ISelectionItemProvider pick:
                            pick.Select();
                            break;
                        case System.Windows.Controls.Primitives.ToggleButton when peer?.GetPattern(System.Windows.Automation.Peers.PatternInterface.Toggle) is System.Windows.Automation.Provider.IToggleProvider toggle:
                            toggle.Toggle();
                            await Task.Delay(10);
                            toggle.Toggle();
                            break;
                        default:
                            if (peer?.GetPattern(System.Windows.Automation.Peers.PatternInterface.Invoke) is System.Windows.Automation.Provider.IInvokeProvider invoke) invoke.Invoke();
                            break;
                    }
                }
                catch (Exception ex)
                {
                    Report($"hud {kind} {name}: “{label}” threw {ex.GetType().Name}: {ex.Message}");
                }
                await Task.Delay(30);
                if (_tab != target.Tab) OpenPanel(target);
                await Task.Delay(10);
                if (_tabBody is { } settle) await settle.Dispatcher.InvokeAsync(() => { }, System.Windows.Threading.DispatcherPriority.ContextIdle);
                _settings?.UpdateLayout();
                if (_settings is not null)
                    foreach (var finding in Services.ScreenshotRunner.Lint(_settings, $"hud {kind} {name}")) Report(finding);
            }
        }
    }

    private const int SweepActionCap = 160;

    private bool HasParts(HudEditorDef editor) =>
        (_painter.Regions ?? new()).Any(r => editor.SettingForRegion(r.Id) is not null) || (_painter.Items ?? new()).Any(i => editor.SettingForRegion(i.Key) is not null);
}
