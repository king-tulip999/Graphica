using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Core.Config;
using Core.Controls;
using Core.Plugins.BuiltIn;
using Core.Services;
using Core.Theme;
using Core.SimRacing.Hud.Widgets;
using Core.SimRacing.Race;

namespace Core.Views.Pages;

internal sealed partial class WidgetCreatorWindow
{
    private static bool _partLookOpen, _colorOpen, _motionOpen, _widgetLookOpen, _pagesOpen, _paintOpen;
    private int _editPage;
    private string? _pageKey;

    private bool Here(HudWidgetConfig part) => CustomPages.Count(_w) <= 1 || CustomPages.OnPage(part, _editPage);

    private static ComboBox Pick((string Id, string Label)[] list, string? id, Action<string?> set, double width = 170) =>
        Ui.Combo(list.Select(x => new Choice(x.Id, x.Label)), id ?? list[0].Id, c => set(PartRules.Known(list, c.Id)), width);

    private void PartEffects(HudWidgetConfig part)
    {
        if (CustomPages.Count(_w) > 1)
        {
            var choices = new List<Choice> { new("0", "Every page") };
            for (int i = 0; i < CustomPages.Count(_w); i++) choices.Add(new Choice((i + 1).ToString(System.Globalization.CultureInfo.InvariantCulture), CustomPages.Name(_w, i)));
            var page = Ui.Combo(choices, part.Page.ToString(System.Globalization.CultureInfo.InvariantCulture), c => Change(() =>
            {
                part.Page = int.Parse(c.Id!, System.Globalization.CultureInfo.InvariantCulture);
                if (part.Page > 0) SetEditPage(part.Page - 1);
            }), 170);
            _inspector.Children.Add(Field("Page", page));
        }

        var look = new StackPanel();
        look.Children.Add(Field("Fill", Pick(PartRules.Fills, part.Fill, v => Change(() => part.Fill = v))));
        var shape = Pick(PartRules.Clips, part.Clip, v => Change(() => part.Clip = v));
        shape.ToolTip = "Whatever the part draws is cut to this shape";
        look.Children.Add(Field("Shape", shape));
        string lookNote = string.Join(" · ", new[] { part.Fill is null ? null : PartRules.Label(PartRules.Fills, part.Fill), part.Clip is null ? null : PartRules.Label(PartRules.Clips, part.Clip) }.Where(x => x is not null));
        _inspector.Children.Add(Fold("Fill and shape", lookNote.Length == 0 ? "Plain" : lookNote, look, () => _partLookOpen, v => _partLookOpen = v));

        var color = new StackPanel();
        color.Children.Add(Field("When", Pick(PartRules.ColorRules, part.ColorWhen, v => Change(() =>
        {
            part.ColorWhen = v;
            if (v is not null) part.ColorOn ??= "border";
        }))));
        if (part.ColorWhen == "value")
            color.Children.Add(ValueRule(part.ColorSource ?? "deltaBest", part.ColorAbove, part.ColorValue, s => part.ColorSource = s, a => part.ColorAbove = a, x => part.ColorValue = x));
        if (part.ColorWhen is not null)
        {
            color.Children.Add(Field("Changes", Pick(PartRules.ColorTargets, part.ColorOn ?? "border", v => Change(() => part.ColorOn = v))));
            color.Children.Add(Field("Color", Pick(PartRules.ColorTones, part.ColorTone ?? "danger", v => Change(() => part.ColorTone = v))));
        }
        string colorNote = part.ColorWhen is null ? "Off" : $"{PartRules.Label(PartRules.ColorTones, part.ColorTone ?? "danger")} {PartRules.Label(PartRules.ColorTargets, part.ColorOn ?? "border").ToLowerInvariant()}";
        _inspector.Children.Add(Fold("Rule color", colorNote, color, () => _colorOpen, v => _colorOpen = v));

        var motion = new StackPanel();
        motion.Children.Add(Field("Animation", Pick(PartRules.Animations, part.Animate, v => Change(() => part.Animate = v))));
        if (part.Animate is not null)
        {
            var trigger = Pick(PartRules.Triggers, part.AnimateOn ?? "appears", v => Change(() => part.AnimateOn = v));
            trigger.ToolTip = "Shows up = when its Show when rule turns true or its page opens";
            motion.Children.Add(Field("Plays", trigger));
            if (part.AnimateOn == "change")
            {
                string current = part.AnimateSource ?? (part.Options.TryGetValue("src", out var src) ? src : "position");
                motion.Children.Add(Field("Value", Ui.Combo(HudElements.Sources.Select(x => new Choice(x.Id, x.Label)), current, c => Change(() => part.AnimateSource = c.Id), 170)));
            }
            var play = Ui.LabeledButton("I.Play", "Play it", () => CustomWidget.Replay(part.Id));
            play.HorizontalAlignment = HorizontalAlignment.Left;
            play.Margin = new Thickness(0, 6, 0, 0);
            motion.Children.Add(play);
        }
        string motionNote = part.Animate is null ? "None" : $"{PartRules.Label(PartRules.Animations, part.Animate)} · {PartRules.Label(PartRules.Triggers, part.AnimateOn ?? "appears").ToLowerInvariant()}";
        _inspector.Children.Add(Fold("Animation", motionNote, motion, () => _motionOpen, v => _motionOpen = v));
    }

    private FrameworkElement ValueRule(string source, bool above, double value, Action<string?> setSource, Action<bool> setAbove, Action<double> setValue)
    {
        var pick = Ui.Combo(HudElements.Sources.Select(x => new Choice(x.Id, x.Label)), source, c => Change(() => setSource(c.Id)), 150);
        var op = Ui.Combo(new[] { new Choice("below", "Below"), new Choice("above", "Above") }, above ? "above" : "below", c => Change(() => setAbove(c.Id == "above")), 90);
        var number = new TextBox { Text = value.ToString(System.Globalization.CultureInfo.InvariantCulture), Width = 60, Margin = new Thickness(Ui.InlineGap * 2, 0, 0, 0) };
        System.Windows.Automation.AutomationProperties.SetName(number, "Value");
        void Apply()
        {
            if (double.TryParse(number.Text, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var v) && v != value) Change(() => setValue(v));
        }
        number.LostKeyboardFocus += (_, _) => Apply();
        number.KeyDown += (_, e) => { if (e.Key == Key.Enter) { Apply(); e.Handled = true; } };
        op.Margin = new Thickness(Ui.InlineGap * 2, 0, 0, 0);
        return new WrapPanel { HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 0, 0, 4), Children = { pick, op, number } };
    }

    private void WidgetEffects()
    {
        var look = new StackPanel();
        look.Children.Add(Field("Fill", Pick(PartRules.Fills, _w.Fill, v => Change(() => _w.Fill = v))));
        string note = _w.Fill is null ? "Plain" : PartRules.Label(PartRules.Fills, _w.Fill);
        _inspector.Children.Add(Fold("Fill", note, look, () => _widgetLookOpen, v => _widgetLookOpen = v));

        _inspector.Children.Add(Fold("Colors from your paint", _w.PaintName ?? "Off", PaintBody(), () => _paintOpen, v => _paintOpen = v));
        int count = CustomPages.Count(_w);
        _inspector.Children.Add(Fold("Pages", count > 1 ? RaceFormat.Count(count, "page") : "One page", PagesBody(), () => _pagesOpen, v => _pagesOpen = v));
    }

    private FrameworkElement PaintBody()
    {
        var body = new StackPanel();
        if (_w.PaintColors is { Count: > 0 } colors)
        {
            var row = new WrapPanel { Margin = new Thickness(0, 0, 0, 6) };
            foreach (var hex in colors)
                if (PaintColors.Parse(hex) is { } c)
                {
                    var swatch = new Border { Width = 34, Height = 20, Margin = new Thickness(0, 0, Ui.InlineGap, 0), CornerRadius = ThemeManager.Round(4), Background = new SolidColorBrush(System.Windows.Media.Color.FromArgb(255, c.R, c.G, c.B)), ToolTip = hex };
                    swatch.SetResourceReference(Border.BorderBrushProperty, "LineStrong");
                    swatch.BorderThickness = Hairline.Edges();
                    row.Children.Add(swatch);
                }
            body.Children.Add(row);
            var note = Ui.Text("The first color is the accent, the second ends the gradient fill.", "Caption");
            note.TextWrapping = TextWrapping.Wrap;
            body.Children.Add(note);
        }
        var pick = Ui.LabeledButton("I.Palette", _w.PaintColors is null ? "Pick a paint" : "Pick another paint", () => _ = PickPaint());
        pick.Margin = new Thickness(0, 6, Ui.ButtonGap, 0);
        var buttons = new WrapPanel { Children = { pick } };
        if (_w.PaintColors is not null)
        {
            var clear = Ui.LabeledButton("I.X", "Use the overlay colors", () => Change(() => { _w.PaintColors = null; _w.PaintName = null; }));
            clear.Margin = new Thickness(0, 6, 0, 0);
            buttons.Children.Add(clear);
        }
        body.Children.Add(buttons);
        return body;
    }

    private async Task PickPaint()
    {
        var list = new StackPanel();
        list.Children.Add(Ui.Text("Looking for your paints…", "Caption"));
        var scroll = new ScrollViewer { Content = list, MaxHeight = 340, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        var cancel = new Button { Content = "Cancel" };
        cancel.Click += (_, _) => CloseModal(false);
        string? chosen = null, label = null;
        var task = ShowModal(Ui.Dialog(this, "Colors from your paint", "Your car's paint files in iRacing, and the ones Graphica saved. Night mode keeps its one color.", scroll, new StackPanel { Children = { cancel } }, width: 460));
        List<PaintColors.Choice> found;
        try { found = await Task.Run(PaintColors.Find); }
        catch (Exception ex)
        {
            App.LogError(ex);
            found = new();
        }
        list.Children.Clear();
        if (found.Count == 0) list.Children.Add(Ui.EmptyState("I.Palette", "No paints found", "Paint files are car_<your id>.tga in Documents\\iRacing\\paint. Drive once so your id is known."));
        foreach (var paint in found)
        {
            string tag = paint.Current ? "Your last car" : paint.FromGraphica ? "Graphica" : "";
            var name = TextFit.TipWhenTrimmed(new TextBlock { Text = paint.Label, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center });
            var line = new DockPanel();
            if (tag.Length > 0)
            {
                var small = Ui.Text(tag, "Caption");
                small.VerticalAlignment = VerticalAlignment.Center;
                DockPanel.SetDock(small, Dock.Right);
                line.Children.Add(small);
            }
            line.Children.Add(name);
            var b = new Button { Content = line, HorizontalContentAlignment = HorizontalAlignment.Stretch, Margin = new Thickness(0, 0, 0, Ui.InlineGap), ToolTip = paint.Path };
            var pick = paint;
            b.Click += (_, _) =>
            {
                chosen = pick.Path;
                label = pick.Label;
                CloseModal(true);
            };
            list.Children.Add(b);
        }
        if (!await task || chosen is null) return;
        List<System.Drawing.Color> colors;
        try { colors = await Task.Run(() => PaintColors.Of(chosen)); }
        catch (Exception ex) when (ex is System.IO.IOException or UnauthorizedAccessException)
        {
            _app.Notify("Couldn't read the paint", ex.Message, NoticeKind.Warning);
            return;
        }
        if (colors.Count == 0)
        {
            _app.Notify("Couldn't read the paint", "The file isn't a paint picture this can read.", NoticeKind.Warning);
            return;
        }
        Change(() =>
        {
            _w.PaintColors = colors.Select(PaintColors.Hex).ToList();
            _w.PaintName = label;
        });
    }

    private FrameworkElement PagesBody()
    {
        var body = new StackPanel();
        var pages = _w.Pages ?? new();
        for (int i = 0; i < pages.Count; i++)
        {
            var page = pages[i];
            int index = i;
            var name = new TextBox { Text = page.Name, Width = 120, MaxLength = HudWidgetPage.NameLength, VerticalAlignment = VerticalAlignment.Center };
            System.Windows.Automation.AutomationProperties.SetName(name, $"Page {i + 1} name");
            name.GotKeyboardFocus += (_, _) => Remember();
            name.LostKeyboardFocus += (_, _) =>
            {
                page.Name = name.Text.Trim();
                Edited();
            };
            var when = Pick(CustomPages.Situations, page.When, v => Change(() => page.When = v), 130);
            when.ToolTip = "Opens this page by itself; the keybind still flips pages";
            when.Margin = new Thickness(Ui.InlineGap, 0, 0, 0);
            var remove = Ui.IconButton("I.Trash", "Remove this page", () => Change(() => RemovePage(index)), "QuietIconButton");
            remove.IsEnabled = pages.Count > 2;
            var number = Ui.Text($"{i + 1}", "Caption");
            number.Width = 16;
            number.VerticalAlignment = VerticalAlignment.Center;
            var row = new DockPanel { Margin = new Thickness(0, 0, 0, 4) };
            DockPanel.SetDock(number, Dock.Left);
            DockPanel.SetDock(remove, Dock.Right);
            row.Children.Add(number);
            row.Children.Add(remove);
            row.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Children = { name, when } });
            body.Children.Add(row);
        }
        var add = Ui.LabeledButton("I.Plus", pages.Count == 0 ? "Split into pages" : "Add a page", () => Change(() =>
        {
            _w.Pages ??= new();
            if (_w.Pages.Count == 0)
            {
                _w.Pages.Add(new HudWidgetPage { Name = "Racing", When = "track" });
                foreach (var p in _w.Parts ?? new()) p.Page = 0;
            }
            _w.Pages.Add(new HudWidgetPage { Name = _w.Pages.Count == 1 ? "Pits" : "", When = _w.Pages.Count == 1 ? "pits" : null });
            SetEditPage(_w.Pages.Count - 1);
        }));
        add.IsEnabled = pages.Count < HudWidgetConfig.MaxPages;
        add.HorizontalAlignment = HorizontalAlignment.Left;
        add.Margin = new Thickness(0, 4, 0, 6);
        body.Children.Add(add);
        if (pages.Count > 1)
        {
            var key = new HotkeyBox { Width = 150, ToolTip = "Flips to the next page; works in any program" };
            key.SetHotkey(_pageKey);
            key.HotkeyChanged += hk =>
            {
                if (_savedAs is not null && _app.Hotkeys.Clash(hk, PageKeyId()) is { } clash)
                {
                    _app.Notify("Keybind not changed", clash, NoticeKind.Warning, important: true);
                    key.SetHotkey(_pageKey);
                    return;
                }
                _pageKey = string.IsNullOrWhiteSpace(hk) ? null : hk;
            };
            body.Children.Add(Field("Next page keybind", key));
            var hint = Ui.Text("Parts on Every page show on all of them. The keybind works once the widget is saved.", "Caption");
            hint.TextWrapping = TextWrapping.Wrap;
            body.Children.Add(hint);
        }
        return body;
    }

    private string PageKeyId() =>
        (S.Layout(_layoutName) ?? S.Layouts.FirstOrDefault()) is { } layout ? SimRacingPlugin.PageHotkeyId(layout, _w) : "";

    private void RemovePage(int index)
    {
        if (_w.Pages is not { } pages || index >= pages.Count) return;
        pages.RemoveAt(index);
        foreach (var p in _w.Parts ?? new())
        {
            if (p.Page == index + 1) p.Page = Math.Min(index + 1, pages.Count);
            else if (p.Page > index + 1) p.Page--;
        }
        if (pages.Count < 2)
        {
            _w.Pages = null;
            foreach (var p in _w.Parts ?? new()) p.Page = 0;
        }
        SetEditPage(Math.Min(_editPage, Math.Max(0, CustomPages.Count(_w) - 1)));
    }

    private ComboBox? _pagePicker;

    private void SetEditPage(int page)
    {
        _editPage = Math.Clamp(page, 0, Math.Max(0, CustomPages.Count(_w) - 1));
        SyncPagePicker();
    }

    private void SyncPagePicker()
    {
        if (_pagePicker is null) return;
        int count = CustomPages.Count(_w);
        if (_editPage >= count) _editPage = 0;
        _pagePicker.Visibility = count > 1 ? Visibility.Visible : Visibility.Collapsed;
        var items = new List<Choice>();
        for (int i = 0; i < count; i++) items.Add(new Choice(i.ToString(System.Globalization.CultureInfo.InvariantCulture), "Showing " + CustomPages.Name(_w, i)));
        _syncingPages = true;
        try
        {
            _pagePicker.Items.Clear();
            foreach (var item in items) _pagePicker.Items.Add(item);
            _pagePicker.SelectedItem = items.ElementAtOrDefault(_editPage);
        }
        finally { _syncingPages = false; }
    }

    private bool _syncingPages;

    private ComboBox PagePicker()
    {
        _pagePicker = Ui.Combo(new[] { new Choice("0", "Page 1") }, "0", c =>
        {
            if (_syncingPages || c.Id is null) return;
            _editPage = int.Parse(c.Id, System.Globalization.CultureInfo.InvariantCulture);
            _picks.RemoveAll(id => _w.Parts?.FirstOrDefault(p => p.Id == id) is { } p && !Here(p));
            Draw();
            Inspect();
        }, 160);
        _pagePicker.ToolTip = "Which page the preview shows";
        _pagePicker.Margin = new Thickness(8, 0, 0, 0);
        SyncPagePicker();
        return _pagePicker;
    }

    private FrameworkElement StartFrom()
    {
        var panel = new StackPanel();
        var gallery = Ui.LabeledButton("I.Layers", "Templates", () => _ = OpenGallery());
        gallery.ToolTip = RaceFormat.Count(CustomTemplates.All.Length, "ready-made widget") + " to start from";
        gallery.HorizontalAlignment = HorizontalAlignment.Left;
        gallery.Margin = new Thickness(0, 0, 0, Ui.InlineGap);
        System.Windows.Automation.AutomationProperties.SetName(gallery, "Templates");
        panel.Children.Add(gallery);
        var import = Ui.LabeledButton("I.Download", "Import a widget", () => _ = ImportWidget());
        import.ToolTip = "Turn one of your widgets into parts you can move apart";
        import.HorizontalAlignment = HorizontalAlignment.Left;
        panel.Children.Add(import);
        return panel;
    }

    private void Replace(HudWidgetConfig made)
    {
        Remember();
        _w.Name = made.Name;
        _w.W = made.W;
        _w.H = made.H;
        _w.Background = made.Background;
        _w.Font = made.Font;
        _w.Fill = made.Fill;
        _w.Pages = made.Pages;
        _w.Parts = made.Parts;
        _part = null;
        _picks.Clear();
        _name.Text = _w.Name ?? "";
        SetEditPage(0);
        Edited();
    }

    private async Task ImportWidget()
    {
        var layout = S.Layout(_layoutName) ?? S.Layouts.FirstOrDefault();
        var widgets = layout?.Widgets.Where(x => CustomWidget.CanHold(x.Kind)).ToList() ?? new();
        var list = new StackPanel();
        HudWidgetConfig? chosen = null;
        if (widgets.Count == 0) list.Children.Add(Ui.EmptyState("I.Layers", "No widgets to import", "Widgets in this layout show here."));
        foreach (var widget in widgets)
        {
            var name = TextFit.TipWhenTrimmed(new TextBlock { Text = SimRacingPlugin.WidgetName(layout!, widget), TextTrimming = TextTrimming.CharacterEllipsis });
            var b = new Button { Content = name, HorizontalContentAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 0, 0, Ui.InlineGap) };
            var pick = widget;
            b.Click += (_, _) =>
            {
                chosen = pick;
                CloseModal(true);
            };
            list.Children.Add(b);
        }
        var cancel = new Button { Content = "Cancel" };
        cancel.Click += (_, _) => CloseModal(false);
        var scroll = new ScrollViewer { Content = list, MaxHeight = 360, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        if (!await ShowModal(Ui.Dialog(this, "Import a widget", "Its pieces become parts you can move apart. It replaces what's in the creator now; Undo brings it back.", scroll, new StackPanel { Children = { cancel } }, width: 420)) || chosen is null) return;
        HudWidgetConfig? made;
        int pieces;
        try { made = CustomTemplates.Import(chosen, _race.Race, S, out pieces); }
        catch (Exception ex)
        {
            App.LogError(ex);
            made = null;
            pieces = 0;
        }
        if (made is null)
        {
            _app.Notify("Couldn't import that widget", "It can't be drawn as a part.", NoticeKind.Warning);
            return;
        }
        Replace(made);
        if (pieces == 1) _app.Notify("Imported as one part", "That widget doesn't mark its pieces, so it came in whole.", NoticeKind.Info);
    }
}
