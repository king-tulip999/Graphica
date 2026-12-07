using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Core.Config;
using Core.SimRacing.Hud;
using Core.SimRacing.Hud.Widgets;
using Core.SimRacing.Hud.Editors;
using Core.SimRacing.Race;
using Core.Theme;
using Core.Views.HudSettings;

namespace Core.Views.Pages;

internal sealed partial class WidgetCreatorWindow
{
    private const double FieldWidth = 130;

    private static bool _placeOpen, _lookOpen;

    private void Inspect()
    {
        _inspector.Children.Clear();
        _inspector.Children.Add(Ui.SubHeader("Parts in this widget", first: true));
        var parts = _w.Parts ?? new();
        if (parts.Count == 0) _inspector.Children.Add(Ui.Text("No parts yet.", "Caption"));
        var list = new StackPanel();
        for (int i = parts.Count - 1; i >= 0; i--) list.Children.Add(PartRow(parts[i]));
        if (parts.Count > 0) _inspector.Children.Add(list);

        if (_picks.Count > 1) MultiSection(Selection());
        else if (Picked() is { } part && HudCatalog.Find(part.Kind) is { } def) PartSection(part, def);
        else
        {
            var hint = Ui.Text("Click a part in the preview to change it, or add one from the list on the left.", "Caption");
            hint.TextWrapping = TextWrapping.Wrap;
            hint.Margin = new Thickness(0, 14, 0, 0);
            _inspector.Children.Add(hint);
        }

        _inspector.Children.Add(Ui.SubHeader("Whole widget"));
        _inspector.Children.Add(Field("Width", SizeSlider(60, 1600, _w.W, v => CustomWidget.Resize(_w, v, _w.H))));
        _inspector.Children.Add(Field("Height", SizeSlider(40, 1000, _w.H, v => CustomWidget.Resize(_w, _w.W, v))));
        var look = new StackPanel();
        look.Children.Add(Field("Background", Valued(Ui.SliderWithValue(0, 100, _w.Background ?? 75, v => $"{v:0}%", v => Live(() => _w.Background = (int)Math.Round(v)), 100), v => $"{v:0}%")));
        look.Children.Add(Field("Opacity", Valued(Ui.SliderWithValue(20, 100, _w.Opacity, v => $"{v:0}%", v => Live(() => _w.Opacity = (int)Math.Round(v)), 100), v => $"{v:0}%")));
        _inspector.Children.Add(Fold("Background and opacity", $"{_w.Background ?? 75}% · {_w.Opacity}%", look, () => _lookOpen, v => _lookOpen = v));
        WidgetEffects();
    }

    private static FrameworkElement Fold(string title, string summary, FrameworkElement body, Func<bool> isOpen, Action<bool> setOpen)
    {
        var head = Ui.FoldHead(title, isOpen(), out var chevron, out _);
        var note = Ui.Text(summary, "Caption");
        note.VerticalAlignment = VerticalAlignment.Center;
        var top = new DockPanel();
        DockPanel.SetDock(note, Dock.Right);
        top.Children.Add(note);
        top.Children.Add(head);
        body.Margin = new Thickness(0, 6, 0, 0);
        body.Visibility = isOpen() ? Visibility.Visible : Visibility.Collapsed;
        head.Click += (_, _) =>
        {
            bool open = !isOpen();
            setOpen(open);
            Ui.SetFold(chevron, open);
            body.Visibility = open ? Visibility.Visible : Visibility.Collapsed;
            note.Visibility = open ? Visibility.Collapsed : Visibility.Visible;
        };
        note.Visibility = isOpen() ? Visibility.Collapsed : Visibility.Visible;
        return new Controls.Tile { Style = Ui.Res<Style>("Inset"), Padding = new Thickness(10, 6, 10, 8), Margin = new Thickness(0, 10, 0, 4), Child = new StackPanel { Children = { top, body } } };
    }

    private FrameworkElement Stepper(string label, double value, double min, double max, Action<double> set)
    {
        var box = new Controls.NumberBox(Math.Round(value), "px", 52) { Minimum = 0, Maximum = 9999, Step = 1, Decimals = 0 };
        System.Windows.Automation.AutomationProperties.SetName(box, label);
        box.ValueChanged += v => Change(() => set(Math.Clamp(v, min, Math.Max(min, max))));
        return Field(label, box);
    }

    private void PartSection(HudWidgetConfig part, HudWidgetDef def)
    {
        var duplicate = Ui.IconButton("I.Plus", "Duplicate (Ctrl+D)", () => Paste(new[] { part }), "QuietIconButton");
        var copy = Ui.IconButton("I.Copy", "Copy (Ctrl+C, then Ctrl+V to paste)", () => CopyPart(part), "QuietIconButton");
        var remove = Ui.IconButton("I.Trash", "Remove this part", () => Remove(part), "QuietIconButton");
        remove.SetResourceReference(Control.ForegroundProperty, "Danger");
        var actions = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Bottom, Children = { duplicate, copy, remove } };
        var title = Ui.SubHeader(def.Name);
        var heading = new DockPanel { Margin = title.Margin };
        title.Margin = new Thickness(0);
        title.VerticalAlignment = VerticalAlignment.Center;
        DockPanel.SetDock(actions, Dock.Right);
        heading.Children.Add(actions);
        heading.Children.Add(title);
        _inspector.Children.Add(heading);
        if (part.Group is not null) _inspector.Children.Add(GroupNote(part));

        if (part.Kind is "el.text" or "el.title")
        {
            var words = new TextBox { Text = part.Name ?? "", MaxLength = part.Kind == "el.text" ? TextLength : Ui.NameLength };
            System.Windows.Automation.AutomationProperties.SetName(words, part.Kind == "el.text" ? "Text" : "Title");
            words.GotKeyboardFocus += (_, _) => Remember();
            words.TextChanged += (_, _) =>
            {
                part.Name = words.Text.Length == 0 ? null : words.Text;
                Draw();
            };
            words.Width = 200;
            _inspector.Children.Add(Field(part.Kind == "el.text" ? "Text" : "Title", words));
            if (part.Kind == "el.text") InsertValueButton(words);
        }
        if (CreatorFields.Of(part.Kind) is { } extra) CreatorFieldRows(part, extra);

        var context = new HudSettingContext
        {
            Def = def, W = part, Frame = _race.Race.Frame, KnownClasses = S.KnownClasses,
            Set = values => Change(() =>
            {
                foreach (var (key, value) in values)
                {
                    if (def.Option(key) is not { } o) continue;
                    if (value is null || value == o.Default) part.Options.Remove(key); else part.Options[key] = value;
                }
            }),
            Rebuild = Inspect,
        };
        var options = new HudOptions(def, part);
        var editor = def.EditorDef;
        foreach (var g in editor.Groups)
        {
            var settings = g.Settings.Where(s => s.Visible(options) && s is not (PickerSetting or LanesSetting) && !(s is OptionSetting o && def.Option(o.Key) is { Kind: HudOptionKind.Columns })).ToList();
            if (settings.Count == 0) continue;
            var head = Ui.Text(g.Title ?? editor.PageOf(g), "Caption");
            head.FontWeight = FontWeights.SemiBold;
            head.Margin = new Thickness(0, 12, 0, 4);
            _inspector.Children.Add(head);
            foreach (var s in settings)
            {
                try
                {
                    SettingRows.Stacked = true;
                    FrameworkElement row;
                    try { row = SettingRows.Build(s, context); }
                    finally { SettingRows.Stacked = false; }
                    row.Margin = new Thickness(0, 4, 0, 6);
                    _inspector.Children.Add(row);
                }
                catch (Exception ex) { App.LogError(ex); }
            }
        }

        var rule = Ui.Combo(PartRules.All.Select(r => new Choice(r.Id, r.Label)), part.ShowWhen ?? "always", c => Change(() => part.ShowWhen = c.Id is null or "always" ? null : c.Id), 170);
        rule.ToolTip = "The overlay follows this; the creator always shows every part";
        var shows = Field("Show when", rule);
        shows.Margin = new Thickness(0, 10, 0, 3);
        _inspector.Children.Add(shows);
        if (part.ShowWhen == "value")
        {
            var source = Ui.Combo(HudElements.Sources.Select(x => new Choice(x.Id, x.Label)), part.RuleSource ?? "fuelLaps", c => Change(() => part.RuleSource = c.Id), 150);
            var op = Ui.Combo(new[] { new Choice("below", "Below"), new Choice("above", "Above") }, part.RuleAbove ? "above" : "below", c => Change(() => part.RuleAbove = c.Id == "above"), 90);
            var number = new TextBox { Text = part.RuleValue.ToString(System.Globalization.CultureInfo.InvariantCulture), Width = 60, Margin = new Thickness(Ui.InlineGap * 2, 0, 0, 0) };
            System.Windows.Automation.AutomationProperties.SetName(number, "Value");
            void Apply()
            {
                if (double.TryParse(number.Text, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var v) && v != part.RuleValue) Change(() => part.RuleValue = v);
            }
            number.LostKeyboardFocus += (_, _) => Apply();
            number.KeyDown += (_, e) => { if (e.Key == Key.Enter) { Apply(); e.Handled = true; } };
            op.Margin = new Thickness(Ui.InlineGap * 2, 0, 0, 0);
            _inspector.Children.Add(new WrapPanel { HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 0, 0, 4), Children = { source, op, number } });
        }
        if (def.HideWhenEmpty is { } hides && !def.HideAlways)
            _inspector.Children.Add(Tick("Only when needed", def.Needed, part.OnlyWhenNeeded ?? hides, v => part.OnlyWhenNeeded = v));
        PartEffects(part);

        var place = new StackPanel();
        var note = Ui.Text("Drag the part in the preview, or set it here", "Caption");
        note.TextWrapping = TextWrapping.Wrap;
        note.Margin = new Thickness(0, 0, 0, 4);
        place.Children.Add(note);
        place.Children.Add(Stepper("From the left", part.X * _w.W, 0, Math.Max(0, _w.W - part.W * _w.W), v => { part.X = Math.Round(v) / _w.W; Nudge(part); }));
        place.Children.Add(Stepper("From the top", part.Y * _w.H, 0, Math.Max(0, _w.H - part.H * _w.H), v => { part.Y = Math.Round(v) / _w.H; Nudge(part); }));
        place.Children.Add(Stepper("Width", part.W * _w.W, Math.Min(_w.W, def.MinW), _w.W - part.X * _w.W, v => { part.W = Math.Round(v) / _w.W; Nudge(part); }));
        place.Children.Add(Stepper("Height", part.H * _w.H, Math.Min(_w.H, def.MinH), _w.H - part.Y * _w.H, v => { part.H = Math.Round(v) / _w.H; Nudge(part); }));
        place.Children.Add(AlignRow(part));
        var resize = Ui.Combo(PartRules.Resizing.Select(r => new Choice(r.Id, r.Label)), part.ResizeWith ?? "none", c => Change(() => part.ResizeWith = c.Id is null or "none" ? null : c.Id), 170);
        place.Children.Add(Field("Widget resized", resize));
        var fill = Ui.LabeledButton("I.Move", "Fill the width", () => Change(() => { part.X = 0; part.W = 1; Nudge(part); }));
        fill.Margin = new Thickness(0, 0, Ui.ButtonGap, 0);
        var front = Ui.LabeledButton("I.Layers", "Bring to front", () => Change(() =>
        {
            _w.Parts!.Remove(part);
            _w.Parts.Add(part);
        }));
        place.Children.Add(new WrapPanel { Margin = new Thickness(0, 6, 0, 0), Children = { fill, front } });
        place.Children.Add(MirrorButtons(new List<HudWidgetConfig> { part }));
        string size = $"{Math.Round(part.W * _w.W)} × {Math.Round(part.H * _w.H)} px";
        _inspector.Children.Add(Fold("Position and size", size, place, () => _placeOpen, v => _placeOpen = v));
    }

    private FrameworkElement PartRow(HudWidgetConfig part)
    {
        bool picked = _picks.Contains(part.Id);
        var name = TextFit.TipWhenTrimmed(new TextBlock { Text = PartName(part), TextTrimming = TextTrimming.CharacterEllipsis });
        name.SetResourceReference(TextBlock.ForegroundProperty, part.Hidden ? "TextMuted" : "Text");
        var words = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { name } };
        string bad = Problem(part), note = bad.Length > 0 ? bad : PartNote(part);
        if (note.Length > 0)
        {
            var small = TextFit.TipWhenTrimmed(new TextBlock { Text = note, FontSize = 11, TextTrimming = TextTrimming.CharacterEllipsis });
            small.SetResourceReference(TextBlock.ForegroundProperty, bad.Length > 0 ? "Danger" : "TextMuted");
            words.Children.Add(small);
        }
        var eye = Ui.IconButton(part.Hidden ? "I.EyeOff" : "I.Eye", part.Hidden ? "Show this part" : "Hide this part", () => Change(() => part.Hidden = !part.Hidden), "QuietIconButton");
        var lockButton = Ui.IconButton(part.Locked ? "I.Lock" : "I.Unlock", part.Locked ? "Unlock this part" : "Lock this part", () => Change(() => part.Locked = !part.Locked), "QuietIconButton");
        var grip = new Controls.Icon { Data = Ui.Res<Geometry>("I.Grip"), Width = 14, Height = 14, Margin = new Thickness(0, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center, Cursor = Cursors.SizeNS };
        grip.SetResourceReference(Controls.Icon.ForegroundProperty, "TextMuted");
        var line = new DockPanel();
        DockPanel.SetDock(eye, Dock.Right);
        DockPanel.SetDock(lockButton, Dock.Right);
        DockPanel.SetDock(grip, Dock.Left);
        line.Children.Add(eye);
        line.Children.Add(lockButton);
        line.Children.Add(grip);
        line.Children.Add(words);
        var row = new Border { Child = line, Padding = new Thickness(picked ? 6 : 9, 2, 2, 2), Margin = new Thickness(0, 0, 0, 2), BorderThickness = new Thickness(picked ? 3 : 0, 0, 0, 0), MinHeight = 32, Cursor = Cursors.Hand, CornerRadius = ThemeManager.Round(4) };
        if (picked)
        {
            row.SetResourceReference(Border.BackgroundProperty, "AccentSoft");
            row.SetResourceReference(Border.BorderBrushProperty, "Accent");
        }
        else row.Background = Brushes.Transparent;
        row.MouseLeftButtonUp += (_, e) =>
        {
            if (e.Handled) return;
            if (Keyboard.Modifiers.HasFlag(ModifierKeys.Shift) || Keyboard.Modifiers.HasFlag(ModifierKeys.Control))
            {
                if (!_picks.Remove(part.Id)) _picks.Add(part.Id);
                Inspect();
                DrawFrames();
                return;
            }
            _part = part.Id;
            if (!Here(part))
            {
                SetEditPage(part.Page - 1);
                Draw();
            }
            Inspect();
            DrawFrames();
        };
        System.Windows.Automation.AutomationProperties.SetName(row, PartName(part));
        row.AllowDrop = true;
        Point? down = null;
        row.PreviewMouseLeftButtonDown += (_, e) => down = e.GetPosition(row);
        row.PreviewMouseMove += (_, e) =>
        {
            if (down is not { } from || e.LeftButton != MouseButtonState.Pressed || (e.GetPosition(row) - from).Length < 6) return;
            down = null;
            DragDrop.DoDragDrop(row, new DataObject("creator-part", part.Id), DragDropEffects.Move);
        };
        row.DragOver += (_, e) =>
        {
            e.Effects = e.Data.GetDataPresent("creator-part") ? DragDropEffects.Move : DragDropEffects.None;
            e.Handled = true;
        };
        row.Drop += (_, e) =>
        {
            if (e.Data.GetData("creator-part") is not string id || id == part.Id || _w.Parts is not { } list) return;
            var moving = list.FirstOrDefault(x => x.Id == id);
            if (moving is null) return;
            Change(() =>
            {
                list.Remove(moving);
                int at = list.IndexOf(part);
                bool above = e.GetPosition(row).Y < row.ActualHeight / 2;
                list.Insert(above ? at + 1 : at, moving);
            });
        };
        return row;
    }

    private void Change(Action change)
    {
        Remember();
        change();
        Edited();
    }

    private bool _sliding;

    private void Live(Action change)
    {
        if (!_sliding)
        {
            Remember();
            _sliding = true;
            Dispatcher.BeginInvoke(() => _sliding = false, System.Windows.Threading.DispatcherPriority.ContextIdle);
        }
        change();
        _w.Clamp();
        Draw();
    }

    private double _heldZoom;

    private FrameworkElement SizeSlider(double min, double max, double value, Action<double> set)
    {
        var panel = Ui.SliderWithValue(min, max, Math.Round(value), v => $"{v:0} px", v => Live(() => set(Math.Round(v))), 108, 2);
        var slider = (Slider)panel.Children[0];
        Valued(panel, v => $"{v:0} px");
        slider.PreviewMouseLeftButtonDown += (_, _) => _heldZoom = _k;
        slider.LostMouseCapture += (_, _) => Dispatcher.BeginInvoke(() => { _heldZoom = 0; Draw(); }, System.Windows.Threading.DispatcherPriority.Input);
        return panel;
    }

    private static StackPanel Valued(StackPanel panel, Func<double, string> format)
    {
        var slider = (Slider)panel.Children[0];
        Core.Controls.SliderFace.SetText(slider, null);
        var value = Ui.Text(format(slider.Value), "Body");
        value.Width = 64;
        value.TextAlignment = TextAlignment.Right;
        value.VerticalAlignment = VerticalAlignment.Center;
        value.Typography.NumeralAlignment = FontNumeralAlignment.Tabular;
        slider.ValueChanged += (_, e) =>
        {
            Core.Controls.SliderFace.SetText(slider, null);
            value.Text = format(e.NewValue);
        };
        panel.Children.Add(value);
        return panel;
    }

    private void MultiSection(List<HudWidgetConfig> parts)
    {
        _inspector.Children.Add(Ui.SubHeader(RaceFormat.Count(parts.Count, "part")));
        var free = parts.Where(p => !p.Locked).ToList();
        var row = new WrapPanel { Margin = new Thickness(0, 2, 0, 6) };
        void Icon(string icon, string tip, bool on, Action act)
        {
            var b = Ui.IconButton(icon, tip, () => Change(act));
            b.Margin = new Thickness(0, 0, Ui.InlineGap, 0);
            b.IsEnabled = on;
            row.Children.Add(b);
        }
        double L() => free.Min(p => p.X);
        double T() => free.Min(p => p.Y);
        double R() => free.Max(p => p.X + p.W);
        double B() => free.Max(p => p.Y + p.H);
        bool any = free.Count > 1;
        Icon("I.AlignLeft", "Align left edges", any, () => { double v = L(); free.ForEach(p => p.X = v); });
        Icon("I.AlignCenter", "Align centers across", any, () => { double v = (L() + R()) / 2; free.ForEach(p => p.X = v - p.W / 2); });
        Icon("I.AlignRight", "Align right edges", any, () => { double v = R(); free.ForEach(p => p.X = v - p.W); });
        Icon("I.AlignTop", "Align top edges", any, () => { double v = T(); free.ForEach(p => p.Y = v); });
        Icon("I.AlignMiddle", "Align middles", any, () => { double v = (T() + B()) / 2; free.ForEach(p => p.Y = v - p.H / 2); });
        Icon("I.AlignBottom", "Align bottom edges", any, () => { double v = B(); free.ForEach(p => p.Y = v - p.H); });
        _inspector.Children.Add(row);

        var buttons = new WrapPanel { Margin = new Thickness(0, 4, 0, 4) };
        void Add(Button b)
        {
            b.Margin = new Thickness(0, 0, Ui.ButtonGap, Ui.ButtonGap);
            buttons.Children.Add(b);
        }
        var spreadAcross = Ui.LabeledButton("I.Move", "Spread across", () => Change(() => Spread(free, true)));
        spreadAcross.IsEnabled = free.Count > 2;
        spreadAcross.ToolTip = "Even gaps from left to right; needs three parts";
        var spreadDown = Ui.LabeledButton("I.Move", "Spread down", () => Change(() => Spread(free, false)));
        spreadDown.IsEnabled = free.Count > 2;
        spreadDown.ToolTip = "Even gaps from top to bottom; needs three parts";
        var lead = parts.FirstOrDefault(p => p.Id == _part) ?? parts[^1];
        var sameW = Ui.LabeledButton("I.Resize", "Same width", () => Change(() => free.ForEach(p => p.W = Math.Min(lead.W, 1 - p.X))));
        sameW.ToolTip = "Match the last part you picked";
        var sameH = Ui.LabeledButton("I.Resize", "Same height", () => Change(() => free.ForEach(p => p.H = Math.Min(lead.H, 1 - p.Y))));
        sameH.ToolTip = "Match the last part you picked";
        bool allLocked = parts.All(p => p.Locked);
        var lockAll = Ui.LabeledButton(allLocked ? "I.Unlock" : "I.Lock", allLocked ? "Unlock" : "Lock", () => Change(() => parts.ForEach(p => p.Locked = !allLocked)));
        var duplicate = Ui.LabeledButton("I.Plus", "Duplicate", () => Paste(parts));
        var copy = Ui.LabeledButton("I.Copy", "Copy", () => CopyParts(parts));
        var remove = new Button { Content = "Remove", Style = Ui.Res<Style>("DangerButton") };
        remove.Click += (_, _) => RemoveMany(parts);
        bool oneGroup = parts[0].Group is { } g && parts.All(p => p.Group == g) && (_w.Parts ?? new()).Count(p => p.Group == g) == parts.Count;
        var group = oneGroup ? Ui.LabeledButton("I.Group", "Ungroup", UngroupPicked) : Ui.LabeledButton("I.Group", "Group", GroupPicked);
        group.ToolTip = oneGroup ? "Parts move and get picked on their own again (Ctrl+Shift+G)" : "Clicking one picks them all, and they move together (Ctrl+G)";
        var mirror = Ui.LabeledButton("I.Mirror", "Mirror", () => MirrorInPlace(parts));
        mirror.ToolTip = "Flips the picked parts left to right, looks included";
        mirror.IsEnabled = free.Count > 0;
        var mirrorCopy = Ui.LabeledButton("I.Mirror", "Mirrored copy", () => MirroredCopy(parts));
        mirrorCopy.ToolTip = "Flipped copies on the other side of the widget";
        foreach (var b in new[] { group, spreadAcross, spreadDown, sameW, sameH, mirror, mirrorCopy, lockAll, duplicate, copy, remove }) Add(b);
        _inspector.Children.Add(buttons);
        var hint = Ui.Text("Shift-click or Ctrl-click a part to add or drop it; drag on an empty spot to box-select.", "Caption");
        hint.TextWrapping = TextWrapping.Wrap;
        _inspector.Children.Add(hint);
    }

    private static void Spread(List<HudWidgetConfig> parts, bool across)
    {
        var order = parts.OrderBy(p => across ? p.X : p.Y).ToList();
        double start = across ? order[0].X : order[0].Y;
        double end = across ? order[^1].X + order[^1].W : order[^1].Y + order[^1].H;
        double used = order.Sum(p => across ? p.W : p.H);
        double gap = (end - start - used) / (order.Count - 1), at = start;
        foreach (var p in order)
        {
            if (across) { p.X = at; at += p.W + gap; }
            else { p.Y = at; at += p.H + gap; }
        }
    }

    private string Problem(HudWidgetConfig part)
    {
        if (!part.Cropped && HudCatalog.Find(part.Kind) is { } def && (part.W * _w.W < def.MinW - 0.5 || part.H * _w.H < def.MinH - 0.5)) return "Too small to draw";
        if (part.X < -0.001 || part.Y < -0.001 || part.X + part.W > 1.001 || part.Y + part.H > 1.001) return "Doesn't fit";
        return "";
    }

    private string PartNote(HudWidgetConfig part)
    {
        string tag = PartRules.Tag(part.ShowWhen);
        if (part.Group is not null) tag = tag.Length > 0 ? $"Group {CreatorGroups.Number(_w.Parts ?? new(), part.Group)} · {tag}" : $"Group {CreatorGroups.Number(_w.Parts ?? new(), part.Group)}";
        if (CustomPages.Count(_w) > 1 && part.Page > 0) tag = tag.Length > 0 ? CustomPages.Name(_w, part.Page - 1) + " · " + tag : CustomPages.Name(_w, part.Page - 1);
        string extra = part.Kind is "el.text" or "el.title" ? part.Name ?? "" : part.Kind == "el.value" && part.Options.TryGetValue("src", out var src) ? HudElements.Source(src).Label : "";
        return tag.Length > 0 && extra.Length > 0 ? extra + " · " + tag : tag + extra;
    }

    private FrameworkElement AlignRow(HudWidgetConfig part)
    {
        var row = new WrapPanel { Margin = new Thickness(0, 2, 0, 6) };
        (string Icon, string Tip, Action Act)[] all =
        {
            ("I.AlignLeft", "Align left in the widget", () => part.X = 0),
            ("I.AlignCenter", "Center across the widget", () => part.X = (1 - part.W) / 2),
            ("I.AlignRight", "Align right in the widget", () => part.X = 1 - part.W),
            ("I.AlignTop", "Align top in the widget", () => part.Y = 0),
            ("I.AlignMiddle", "Center down the widget", () => part.Y = (1 - part.H) / 2),
            ("I.AlignBottom", "Align bottom in the widget", () => part.Y = 1 - part.H),
        };
        foreach (var (icon, tip, act) in all)
        {
            var b = Ui.IconButton(icon, tip, () => Change(() => { act(); Nudge(part); }));
            b.Margin = new Thickness(0, 0, Ui.InlineGap, 0);
            b.IsEnabled = !part.Locked;
            row.Children.Add(b);
        }
        return row;
    }

    private static FrameworkElement Field(string label, FrameworkElement control)
    {
        var text = Ui.Text(label, "Body");
        text.VerticalAlignment = VerticalAlignment.Center;
        control.HorizontalAlignment = HorizontalAlignment.Right;
        control.VerticalAlignment = VerticalAlignment.Center;
        var dock = new DockPanel { Margin = new Thickness(0, 3, 0, 3), MinHeight = 30 };
        DockPanel.SetDock(control, Dock.Right);
        dock.Children.Add(control);
        dock.Children.Add(text);
        return dock;
    }

    private void CreatorFieldRows(HudWidgetConfig part, CreatorField field)
    {
        var box = new TextBox { Text = CreatorFields.Value(part, field), MaxLength = field.MaxLength, Width = 200 };
        System.Windows.Automation.AutomationProperties.SetName(box, field.Label);
        box.GotKeyboardFocus += (_, _) => Remember();
        box.TextChanged += (_, _) =>
        {
            part.Options[field.Key] = box.Text;
            Draw();
        };
        _inspector.Children.Add(Field(field.Label, box));
        if (field.Help is { } help)
        {
            var note = Ui.Text(help, "Caption");
            note.TextWrapping = TextWrapping.Wrap;
            note.Margin = new Thickness(0, 0, 0, 4);
            _inspector.Children.Add(note);
        }
    }


    private FrameworkElement Tick(string label, string? tip, bool on, Action<bool> set)
    {
        var box = new CheckBox { Content = label, IsChecked = on, ToolTip = tip, Margin = new Thickness(0, 4, 16, 4) };
        box.Click += (_, _) => Change(() => set(box.IsChecked == true));
        return box;
    }
}
