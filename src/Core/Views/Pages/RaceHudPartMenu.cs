using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using Core.Config;
using Core.Controls;
using Core.SimRacing.Hud;
using Core.SimRacing.Hud.Editors;
using Core.Theme;
using Core.Views.HudSettings;

namespace Core.Views.Pages;

internal sealed partial class RaceHudWidgets
{
    private const double MenuColumnWidth = 440, MenuMaxHeight = 620, MenuGap = 8;
    private const int MenuOneColumn = 9, MenuMaxColumns = 2;

    private Popup? _partMenu;
    private Action? _menuLayout;
    private readonly List<(FrameworkElement Head, List<FrameworkElement> Rows)> _menuHeads = new();
    private readonly List<(HudSetting Setting, FrameworkElement Row)> _menuRows = new();

    private void ShowPartMenu(FrameworkElement host, HudWidgetConfig w, HudEditorDef editor, Point at, bool background = false)
    {
        if (_context is null || HudCatalog.Find(w.Kind) is not { } def) return;
        bool onTitle = !background && OnTitle(at);
        var found = background ? ((string Setting, string Key, string? Id)?)("", "", null) : MenuPartAt(editor, at);
        if (found is null && !onTitle) return;
        var part = found ?? ("", "", null);
        bool whole = false;
        var settings = found is null ? new List<HudSetting>() : editor.PartSettings(def, w, part.Key, part.Id, out whole);
        var column = part.Id is { } itemId && def.Option(part.Key) is { Kind: HudOptionKind.Columns } list ? list.Choices.FirstOrDefault(c => c.Id == itemId) : null;
        string? partSetting = !whole && part.Setting.Length > 0 && (column is not null || settings.Any(x => string.Equals(x.Id, part.Setting, StringComparison.OrdinalIgnoreCase) || editor.GroupOf(part.Setting)?.Settings.Contains(x) == true)) ? part.Setting : null;
        if (!onTitle && (settings.Count == 0 || column is null && !settings.Any(x => x.Visible(_context.Options)))) return;
        if (partSetting is not null) OpenPanel(new PanelTarget(partSetting, part.Key, part.Id));
        else if (whole) ClosePanel();
        else if (settings.Count > 0)
        {
            _pin = (settings[0].Id, (part.Key, part.Id ?? ""));
            Highlight(_pin.Setting, _pin.Item);
        }
        string title = found is null ? "Title row" : whole ? def.Name : column is not null ? column.Label + " column"
            : partSetting is not null ? editor.GroupOf(partSetting)?.Title ?? editor.Setting(partSetting)?.Label ?? def.Option(partSetting)?.Label ?? def.Name
            : settings.Count > 0 ? editor.GroupOf(settings[0].Id)?.Title ?? def.Name : def.Name;

        _partMenu?.SetCurrentValue(Popup.IsOpenProperty, false);
        _menuRows.Clear();
        var stack = new StackPanel();
        var head = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
        var kind = new TextBlock { Text = def.Name, Style = Ui.Res<Style>("Caption"), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(16, 0, 0, 0), Visibility = title == def.Name ? Visibility.Collapsed : Visibility.Visible };
        DockPanel.SetDock(kind, Dock.Right);
        head.Children.Add(kind);
        head.Children.Add(new TextBlock { Text = title, Style = Ui.Res<Style>("H3"), VerticalAlignment = VerticalAlignment.Center });
        stack.Children.Add(head);

        var rows = new List<FrameworkElement>();
        if (onTitle) rows.Add(TitlePlaceRow(w));
        if (column is not null)
        {
            var o = _context.Options;
            var tick = new CheckBox { Content = "Show " + TheColumn(column.Label), IsChecked = o.Columns(part.Key).Contains(column.Id), Margin = new Thickness(0, 5, 0, 5) };
            ToggleCards.Row(tick, ToggleCards.RowTitle((string)tick.Content), null, null);
            string key = part.Key, id = column.Id;
            tick.Click += (_, _) =>
            {
                var now = _context.Options.Columns(key).Where(c => c != id).ToList();
                if (tick.IsChecked == true) now.Add(id);
                _context.SetOne(key, string.Join(",", now));
            };
            rows.Add(tick);
        }
        _menuHeads.Clear();
        bool sections = settings.Select(x => editor.GroupOf(x.Id)).Distinct().Count() > 1;
        HudGroup? lastGroup = null;
        foreach (var s in settings)
        {
            if (sections && editor.GroupOf(s.Id) is { } group && group != lastGroup)
            {
                lastGroup = group;
                var sub = Ui.SubHeader(group.Title ?? def.Name, rows.Count == 0);
                _menuHeads.Add((sub, new List<FrameworkElement>()));
                rows.Add(sub);
            }
            var row = s is OptionSetting ticks && def.Option(ticks.Key) is { Kind: HudOptionKind.Columns } ? SettingRows.ColumnTicks(ticks, _context) : SettingRows.Build(s, _context);
            SettingRows.MarkUnavailable(s, row, _context.Options);
            row.Visibility = s.Visible(_context.Options) ? Visibility.Visible : Visibility.Collapsed;
            _menuRows.Add((s, row));
            if (sections && _menuHeads.Count > 0) _menuHeads[^1].Rows.Add(row);
            rows.Add(row);
        }
        foreach (var (sub, under) in _menuHeads) sub.Visibility = under.Any(r => r.Visibility == Visibility.Visible) ? Visibility.Visible : Visibility.Collapsed;

        int maxColumns = TwoColumnsFitBeside(host) ? MenuMaxColumns : 1;
        var grid = new Grid();
        var lanes = new List<StackPanel>();
        for (int i = 0; i < MenuMaxColumns; i++)
        {
            if (i > 0) grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(0) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var lane = new StackPanel { Width = MenuColumnWidth };
            Grid.SetColumn(lane, i * 2);
            grid.Children.Add(lane);
            lanes.Add(lane);
        }
        _menuLayout = () =>
        {
            foreach (var lane in lanes) lane.Children.Clear();
            var visible = rows.Where(r => r.Visibility == Visibility.Visible).ToList();
            int count = visible.Count <= MenuOneColumn ? 1 : maxColumns;
            int per = (visible.Count + count - 1) / Math.Max(1, count);
            int at = 0, placed = 0;
            for (int i = 0; i < rows.Count; i++)
            {
                var r = rows[i];
                if (r.Visibility == Visibility.Visible)
                {
                    bool lonelyHead = _menuHeads.Any(h => h.Head == r) && placed == per - 1;
                    if ((placed >= per || lonelyHead) && at < count - 1) { at++; placed = 0; }
                    placed++;
                }
                lanes[at].Children.Add(r);
            }
            for (int i = 0; i < lanes.Count; i++)
            {
                bool used = i < count && lanes[i].Children.Cast<UIElement>().Any(c => c.Visibility == Visibility.Visible);
                lanes[i].Visibility = used ? Visibility.Visible : Visibility.Collapsed;
                if (i > 0) grid.ColumnDefinitions[i * 2 - 1].Width = new GridLength(used ? Ui.PanelSpacing * 2 : 0);
            }
        };
        _menuLayout();
        stack.Children.Add(new ScrollViewer { Content = grid, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, MaxHeight = maxColumns == 1 ? Math.Max(MenuMaxHeight, WindowRoom(host) - 140) : MenuMaxHeight, Focusable = false });

        var foot = new DockPanel { Margin = new Thickness(0, 10, 0, 0) };
        var target = partSetting is not null ? new PanelTarget(partSetting, part.Key, part.Id) : new PanelTarget(settings.FirstOrDefault()?.Id, null, null);
        var open = Ui.LabeledButton("I.Sliders", "Show in settings", () => { CloseMenu(); OpenPanel(target); });
        DockPanel.SetDock(open, Dock.Left);
        foot.Children.Add(open);
        if (column is not null && settings.Count > 0)
        {
            var keys = settings.SelectMany(s => s.Keys).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            var reset = Ui.LabeledButton("I.Undo", "Reset " + TheColumn(column.Label), () =>
            {
                _context.Set(keys.ToDictionary(k => k, _ => (string?)null, StringComparer.OrdinalIgnoreCase));
                ShowPartMenu(host, w, editor, at, background);
            });
            reset.HorizontalAlignment = HorizontalAlignment.Right;
            foot.Children.Add(reset);
        }
        else foot.Children.Add(new FrameworkElement());
        stack.Children.Add(foot);

        var menu = new Popup
        {
            PlacementTarget = host, Placement = PlacementMode.Relative, HorizontalOffset = InWindowX(host, stack, host.ActualWidth + MenuGap), VerticalOffset = InWindowY(host, stack, at.Y), StaysOpen = false, AllowsTransparency = true, PopupAnimation = PopupAnimation.Fade, UseLayoutRounding = true,
            Child = new Tile { Style = Ui.Res<Style>("LiftedCard"), BorderThickness = new Thickness(1.5), Padding = new Thickness(0), Margin = new Thickness(0, 4, 0, 0), Child = MenuFace(stack) },
        };
        ((Tile)menu.Child).SetResourceReference(Border.BorderBrushProperty, "Accent");
        ((Tile)menu.Child).SetResourceReference(Border.BackgroundProperty, "Panel");
        RenderOptions.SetClearTypeHint(menu.Child, ClearTypeHint.Enabled);
        menu.PreviewKeyDown += (_, e) => { if (e.Key == System.Windows.Input.Key.Escape) { menu.IsOpen = false; e.Handled = true; } };
        menu.Closed += (_, _) => { if (_partMenu == menu) { _partMenu = null; _menuRows.Clear(); _menuLayout = null; } };
        WindowScale.Follow(menu);
        _partMenu = menu;
        menu.IsOpen = true;
    }

    internal async Task SweepPartMenu(string kind, string? key, string? id, bool background = false)
    {
        Select(kind);
        await Task.Delay(1500);
        if (_previewHost is not { } host || Selected() is not { } w || HudCatalog.Find(kind)?.EditorDef is not { } editor) return;
        var box = (_painter.Items ?? new()).FirstOrDefault(i => (key is null || i.Key == key) && (id is null || i.Id == id) && (editor.SettingForRegion(i.Key) is not null || HudArrange.IsKey(i.Key))).Box;
        if (box.IsEmpty && key is null) box = (_painter.Regions ?? new()).FirstOrDefault(r => editor.SettingForRegion(r.Id) is not null).Box;
        if (box.IsEmpty) box = new System.Drawing.RectangleF(4, 0, 8, 8);
        ShowPartMenu(host, w, editor, new Point((box.X + box.Width / 2) * _previewScale, (box.Y + 6) * _previewScale), background);
    }

    internal async Task SweepTitleMenu(string kind)
    {
        Select(kind);
        await Task.Delay(1500);
        if (_previewHost is not { } host || Selected() is not { } w || HudCatalog.Find(kind)?.EditorDef is not { } editor || _painter.TitleBox.IsEmpty) return;
        var box = _painter.TitleBox;
        ShowPartMenu(host, w, editor, new Point((box.X + box.Width / 2) * _previewScale, (box.Y + box.Height / 2) * _previewScale));
    }

    private (string Setting, string Key, string? Id)? MenuPartAt(HudEditorDef editor, Point at)
    {
        var p = PainterPoint(at);
        (string, string, string?)? Smallest(bool arranged)
        {
            (string, string, string?)? best = null;
            float bestArea = float.MaxValue;
            foreach (var (key, id, box) in _painter.Items ?? new())
            {
                float area = box.Width * box.Height;
                if (!box.Contains(p) || area >= bestArea || HudArrange.IsKey(key) != arranged) continue;
                string? setting = editor.SettingForRegion(key);
                if (setting is null && !arranged) continue;
                best = (setting ?? "", key, id);
                bestArea = area;
            }
            return best;
        }
        return Smallest(false) ?? PartAt(editor, at) ?? Smallest(true);
    }

    private static string TheColumn(string label)
    {
        string lower = label.ToLowerInvariant();
        return (lower.StartsWith("your ", StringComparison.Ordinal) ? "" : "the ") + lower + " column";
    }

    private static readonly HudHeaderAt[] TitlePlaces = { HudHeaderAt.Top, HudHeaderAt.Bottom, HudHeaderAt.Hidden };

    private FrameworkElement TitlePlaceRow(HudWidgetConfig w) =>
        SettingRows.Row("Position", "Drag the title row to move it to the top or bottom", true, Ui.Segmented(new[] { "Top", "Bottom", "Hidden" }, Array.IndexOf(TitlePlaces, HudStyle.Of(w).Header), i => PlaceTitle(w, TitlePlaces[i]), "hudmenuheader"));

    private void PlaceTitle(HudWidgetConfig w, HudHeaderAt place)
    {
        if (HudStyle.Of(w).Header == place) return;
        SetStyle(w, HudStyle.HeaderKey, place == HudHeaderAt.Top ? null : HudStyle.Key(place));
    }

    private bool OnTitle(Point at) => !_painter.TitleBox.IsEmpty && _painter.TitleBox.Contains(PainterPoint(at));

    private bool _titleDrag;
    private Point _titleFrom;

    internal bool PressTitle(FrameworkElement host, Point at)
    {
        if (!OnTitle(at)) return false;
        _titleDrag = true;
        _titleFrom = at;
        host.CaptureMouse();
        return true;
    }

    internal bool DragTitle(FrameworkElement host, HudWidgetConfig w, Point at)
    {
        if (!_titleDrag) return false;
        if ((at - _titleFrom).Length >= 4) PlaceTitle(w, at.Y > host.ActualHeight / 2 ? HudHeaderAt.Bottom : HudHeaderAt.Top);
        return true;
    }

    internal bool DropTitle(FrameworkElement host, HudWidgetConfig w, HudEditorDef? editor, Point at)
    {
        if (!_titleDrag) return false;
        _titleDrag = false;
        if (host.IsMouseCaptured) host.ReleaseMouseCapture();
        if ((at - _titleFrom).Length < 4 && editor is not null) ShowPartMenu(host, w, editor, at);
        return true;
    }

    private static Grid MenuFace(FrameworkElement content)
    {
        var tint = new Border { Opacity = 0.35, CornerRadius = ThemeManager.Round(7), IsHitTestVisible = false };
        tint.SetResourceReference(Border.BackgroundProperty, "AccentSoft");
        var under = new Border { Opacity = 0.75, CornerRadius = ThemeManager.Round(7), IsHitTestVisible = false };
        under.SetResourceReference(Border.BackgroundProperty, "LiftedBg");
        content.Margin = new Thickness(15, 11, 15, 13);
        return new Grid { Children = { under, tint, content } };
    }

    private static bool TwoColumnsFitBeside(FrameworkElement host)
    {
        if (Window.GetWindow(host) is not { } window) return true;
        var toWindow = host.TransformToAncestor(window);
        double scale = Math.Max(0.1, toWindow.Transform(new Point(1, 0)).X - toWindow.Transform(new Point(0, 0)).X);
        double right = toWindow.Transform(new Point(host.ActualWidth + MenuGap, 0)).X;
        double need = (MenuColumnWidth * MenuMaxColumns + Ui.PanelSpacing * 2 + 30 + 40) * scale;
        return window.ActualWidth - 16 - right >= need;
    }

    private static double WindowRoom(FrameworkElement host)
    {
        if (Window.GetWindow(host) is not { } window) return MenuMaxHeight;
        var toWindow = host.TransformToAncestor(window);
        double scale = Math.Max(0.1, toWindow.Transform(new Point(0, 1)).Y - toWindow.Transform(new Point(0, 0)).Y);
        return window.ActualHeight / scale;
    }

    private static double InWindowX(FrameworkElement host, FrameworkElement content, double x)
    {
        if (Window.GetWindow(host) is not { } window) return x;
        var toWindow = host.TransformToAncestor(window);
        double scale = Math.Max(0.1, toWindow.Transform(new Point(1, 0)).X - toWindow.Transform(new Point(0, 0)).X);
        double left = toWindow.Transform(new Point(0, 0)).X;
        content.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        double width = (content.DesiredSize.Width + 40) * scale;
        double fits = (window.ActualWidth - 16 - width - left) / scale;
        return Math.Max(-left / scale + 8, Math.Min(x, fits));
    }

    private static double InWindowY(FrameworkElement host, FrameworkElement content, double y)
    {
        if (Window.GetWindow(host) is not { } window) return y;
        var toWindow = host.TransformToAncestor(window);
        double scale = Math.Max(0.1, toWindow.Transform(new Point(0, 1)).Y - toWindow.Transform(new Point(0, 0)).Y);
        double top = toWindow.Transform(new Point(0, 0)).Y;
        content.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        double height = (content.DesiredSize.Height + 40) * scale;
        double fits = (window.ActualHeight - 16 - height - top) / scale;
        return Math.Max(-top / scale + 8, Math.Min(y - 24, fits));
    }

    private void CloseMenu()
    {
        if (_partMenu is { } menu) menu.IsOpen = false;
    }

    private void RefreshMenuRows()
    {
        if (_context is null) return;
        var o = _context.Options;
        foreach (var (setting, row) in _menuRows)
        {
            bool show = setting.Visible(o);
            row.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
            if (show) SettingRows.MarkUnavailable(setting, row, o);
        }
        foreach (var (head, under) in _menuHeads) head.Visibility = under.Any(r => r.Visibility == Visibility.Visible) ? Visibility.Visible : Visibility.Collapsed;
        _menuLayout?.Invoke();
    }
}
