using System.Windows;
using System.Windows.Controls;
using Core.Config;
using Core.Services;
using Core.SimRacing.Hud;
using Core.SimRacing.Hud.Widgets;
using Core.Views.HudSettings;

namespace Core.Views.Pages;

internal sealed partial class RaceHudWidgets
{
    private const string StyleTab = "Style";

    private readonly HudPainter _probe = new() { Items = new(), Regions = new(), Overflow = new(), SeenLabels = new(StringComparer.OrdinalIgnoreCase) };
    private string? _probedFor;

    private void AddStyleGroups(List<(string Tab, string Title, Func<List<FrameworkElement>> Rows)> groups, HudWidgetConfig w)
    {
        groups.Add((StyleTab, "Copy and saved looks", () => PresetRows(w)));
        groups.Add((StyleTab, "Colors", () => ColorRows(w)));
        groups.Add((StyleTab, "Background", () => BackgroundRows(w)));
        groups.Add((StyleTab, "Border and corners", () => ShapeRows(w)));
        groups.Add((StyleTab, "Layout", () => LayoutRows(w)));
        groups.Add((StyleTab, "Text", () => TextRows(w)));
        groups.Add((StyleTab, "Label names", () => RenameRows(w)));
    }

    private void Probe(HudWidgetConfig w)
    {
        string stamp = w.Id + "|" + string.Join(",", w.Options.Where(o => !HudStyle.IsKey(o.Key)).Select(o => o.Key + "=" + o.Value));
        if (stamp == _probedFor || Host is not { } host) return;
        _probedFor = stamp;
        _probe.SeenLabels!.Clear();
        try
        {
            var probe = w.Copy();
            foreach (var key in probe.Options.Keys.Where(HudStyle.IsKey).ToList()) probe.Options.Remove(key);
            probe.Id = w.Id + "-probe";
            host.MeasurePreview(probe, _section.Preview.Race, _probe);
        }
        catch (Exception ex)
        {
            App.LogError(ex);
        }
    }

    private bool HasRowParts(HudWidgetConfig w)
    {
        Probe(w);
        return (_probe.Items ?? new()).Where(i => HudArrange.IsKey(i.Key)).GroupBy(i => i.Key)
            .Any(g => g.Select(i => i.Id).Distinct().Count() > 1 && !HudItemDrag.Vertical(g.Select(i => (i.Id, i.Box)).ToList()));
    }

    private string? StyleValue(HudWidgetConfig w, string key) => w.Options.TryGetValue(key, out var v) ? v : null;

    private void SetStyle(HudWidgetConfig w, string key, string? value)
    {
        if (string.IsNullOrEmpty(value)) w.Options.Remove(key); else w.Options[key] = value;
        StyleChanged(w);
    }

    private void StyleChanged(HudWidgetConfig w)
    {
        Changed();
        if (_preview is not null) DrawPreview(w);
    }

    private static FrameworkElement Shown(FrameworkElement row, bool on)
    {
        row.Visibility = on ? Visibility.Visible : Visibility.Collapsed;
        return row;
    }

    private FrameworkElement ColorField(HudWidgetConfig w, string key, Func<string> fallback)
    {
        var field = RaceHudSection.HexField(() => StyleValue(w, key) ?? fallback(), v => SetStyle(w, key, v), () => { SetStyle(w, key, null); RebuildTab(); }, () => StyleValue(w, key) is not null);
        return field;
    }

    private static string Hex(System.Drawing.Color c) => PaintColors.Hex(c);

    private HudPalette OverlayPalette => HudPalette.Of(S.Appearance);

    private List<FrameworkElement> ColorRows(HudWidgetConfig w)
    {
        var rows = new List<FrameworkElement>();
        var palette = OverlayPalette;
        var good = Row("Good", ColorField(w, HudStyle.GoodKey, () => Hex(palette.Good)));
        var warn = Row("Warning", ColorField(w, HudStyle.WarnKey, () => Hex(palette.Warn)));
        var danger = Row("Danger", ColorField(w, HudStyle.DangerKey, () => Hex(palette.Danger)));
        bool own = StyleValue(w, HudStyle.GoodKey) is not null || StyleValue(w, HudStyle.WarnKey) is not null || StyleValue(w, HudStyle.DangerKey) is not null;
        rows.Add(SettingRows.Row("Own status colors", "Good, warning and danger colors for this widget instead of the overlay's.", true, Ui.Switch(own, on =>
        {
            if (on)
            {
                w.Options[HudStyle.GoodKey] = Hex(palette.Good);
                w.Options[HudStyle.WarnKey] = Hex(palette.Warn);
                w.Options[HudStyle.DangerKey] = Hex(palette.Danger);
            }
            else
            {
                w.Options.Remove(HudStyle.GoodKey);
                w.Options.Remove(HudStyle.WarnKey);
                w.Options.Remove(HudStyle.DangerKey);
            }
            StyleChanged(w);
            RebuildTab();
        })));
        rows.Add(Shown(good, own));
        rows.Add(Shown(warn, own));
        rows.Add(Shown(danger, own));
        var paint = Ui.LabeledButton("I.Palette", "Use my paint colors", () => _ = PickPaint(w));
        paint.ToolTip = "Takes the main colors of your car's paint for this widget's gradient background and border";
        string? paintName = StyleValue(w, HudStyle.PaintKey);
        var team = new StackPanel { Orientation = Orientation.Horizontal, Children = { paint } };
        if (paintName is not null)
        {
            var from = Ui.Text(paintName, "Caption");
            from.VerticalAlignment = VerticalAlignment.Center;
            from.Margin = new Thickness(Ui.ButtonGap, 0, 0, 0);
            team.Children.Add(from);
        }
        rows.Add(SettingRows.Row("Team colors", null, true, team));
        var night = Ui.Text("Night mode keeps its one color.", "Caption");
        night.Margin = new Thickness(0, 2, 0, 4);
        rows.Add(night);
        return rows;
    }

    private static FrameworkElement Row(string label, FrameworkElement control) => SettingRows.Row(label, null, true, control);

    private List<FrameworkElement> BackgroundRows(HudWidgetConfig w)
    {
        var rows = new List<FrameworkElement>();
        if (w.Opacity < 100)
            rows.Add(SettingRows.Row("Opacity", null, true, Ui.SliderWithValue(20, 100, w.Opacity, "{0:0}%", v => { w.Opacity = (int)v; StyleChanged(w); }, ComboWidth - 42, 5)));
        var backgroundRow = Row("Background opacity", Ui.SliderWithValue(0, 100, w.Background ?? S.Appearance.Background, "{0:0}%", v => { w.Background = (int)v; StyleChanged(w); }, ComboWidth - 42, 5));
        rows.Add(SettingRows.Row("Own background opacity", "Off: uses the background opacity from Overlay settings.", true, Ui.Switch(w.Background is not null, on =>
        {
            w.Background = on ? S.Appearance.Background : null;
            backgroundRow.Visibility = on ? Visibility.Visible : Visibility.Collapsed;
            StyleChanged(w);
        })));
        rows.Add(Shown(backgroundRow, w.Background is not null));
        rows.AddRange(PitOpacityRows(w));
        string? head = StyleValue(w, HudStyle.HeaderOpacityKey);
        int headValue = int.TryParse(head, out var h) ? h : w.Background ?? S.Appearance.Background;
        var headRow = Row("Title row opacity", Ui.SliderWithValue(0, 100, headValue, "{0:0}%", v => SetStyle(w, HudStyle.HeaderOpacityKey, ((int)v).ToString(System.Globalization.CultureInfo.InvariantCulture)), ComboWidth - 42, 5));
        rows.Add(SettingRows.Row("Own title row opacity", "The title row can be more or less see-through than the rest.", true, Ui.Switch(head is not null, on =>
        {
            SetStyle(w, HudStyle.HeaderOpacityKey, on ? (w.Background ?? S.Appearance.Background).ToString(System.Globalization.CultureInfo.InvariantCulture) : null);
            RebuildTab();
        })));
        rows.Add(Shown(headRow, head is not null));
        bool gradient = string.Equals(StyleValue(w, HudStyle.FillKey), HudStyle.Gradient, StringComparison.OrdinalIgnoreCase);
        rows.Add(Row("Fill", Ui.Segmented(new[] { "Plain", "Gradient" }, gradient ? 1 : 0, i =>
        {
            SetStyle(w, HudStyle.FillKey, i == 1 ? HudStyle.Gradient : null);
            RebuildTab();
        }, "hudstylefill")));
        if (!gradient) return rows;
        var palette = OverlayPalette;
        rows.Add(Row("From", ColorField(w, HudStyle.FromKey, () => Hex(palette.Surface))));
        rows.Add(Row("To", ColorField(w, HudStyle.ToKey, () => Hex(HudPalette.Mix(palette.Surface, palette.Accent, 0.3)))));
        int angle = int.TryParse(StyleValue(w, HudStyle.AngleKey), out var a) ? a : HudStyle.DefaultAngle;
        rows.Add(SettingRows.Row("Direction", "0° runs left to right, 90° top to bottom.", true, Ui.SliderWithValue(0, 345, angle, v => $"{v:0}°", v =>
            SetStyle(w, HudStyle.AngleKey, (int)v == HudStyle.DefaultAngle ? null : ((int)v).ToString(System.Globalization.CultureInfo.InvariantCulture)), ComboWidth - 42, 15)));
        return rows;
    }

    private static readonly (HudBorder Value, string Label)[] Borders =
    {
        (HudBorder.Default, "Overlay default"), (HudBorder.None, "None"), (HudBorder.Thin, "Thin line"), (HudBorder.Thick, "Thick line"),
        (HudBorder.Glow, "Glow"), (HudBorder.Stripe, "Stripe on the left"),
    };

    private static readonly (HudCorners Value, string Label)[] CornerChoices =
    {
        (HudCorners.Default, "Overlay default"), (HudCorners.Square, "Square"), (HudCorners.Rounded, "Rounded"), (HudCorners.Cut, "Cut"),
    };

    private List<FrameworkElement> ShapeRows(HudWidgetConfig w)
    {
        var rows = new List<FrameworkElement>();
        var style = HudStyle.Of(w);
        rows.Add(Row("Border", Ui.Combo(Borders.Select(b => new Choice(HudStyle.Key(b.Value), b.Label)), HudStyle.Key(style.Border), c =>
        {
            SetStyle(w, HudStyle.BorderKey, c.Id == HudStyle.Key(HudBorder.Default) ? null : c.Id);
            RebuildTab();
        }, ComboWidth)));
        if (style.Border is not (HudBorder.Default or HudBorder.None))
        {
            var palette = OverlayPalette;
            rows.Add(Row("Border color", ColorField(w, HudStyle.BorderColorKey, () => Hex(style.Border == HudBorder.Thin ? HudPalette.Mix(palette.LineStrong, palette.Muted, 0.35) : palette.Accent))));
        }
        rows.Add(SettingRows.Row("Corners", "Panels and badges. Table rows stay square.", true, Ui.Combo(CornerChoices.Select(b => new Choice(HudStyle.Key(b.Value), b.Label)), HudStyle.Key(style.Corners),
            c => SetStyle(w, HudStyle.CornersKey, c.Id == HudStyle.Key(HudCorners.Default) ? null : c.Id), ComboWidth)));
        return rows;
    }

    private List<FrameworkElement> LayoutRows(HudWidgetConfig w)
    {
        var rows = new List<FrameworkElement>();
        var style = HudStyle.Of(w);
        Probe(w);
        if (_probe.DrewTitle || style.Header != HudHeaderAt.Top)
        {
            var places = new[] { HudHeaderAt.Top, HudHeaderAt.Bottom, HudHeaderAt.Hidden };
            rows.Add(Row("Title row", Ui.Segmented(new[] { "Top", "Bottom", "Hidden" }, Array.IndexOf(places, style.Header), i =>
                SetStyle(w, HudStyle.HeaderKey, places[i] == HudHeaderAt.Top ? null : HudStyle.Key(places[i])), "hudstyleheader")));
        }
        if (style.Mirror || HasRowParts(w))
            rows.Add(SettingRows.Row("Mirror left to right", "Swaps the sides of parts laid out in a row, for a widget on the right of the screen. Text still reads left to right.", true,
                Ui.Switch(style.Mirror, on => SetStyle(w, HudStyle.MirrorKey, on ? "true" : null))));
        return rows;
    }

    private List<FrameworkElement> TextRows(HudWidgetConfig w)
    {
        var rows = new List<FrameworkElement>();
        var style = HudStyle.Of(w);
        rows.Add(Row("Text size", Ui.SliderWithValue(HudStyle.MinSize, HudStyle.MaxSize, style.Size, "{0:0}%",
            v => SetStyle(w, HudStyle.SizeKey, (int)v == 100 ? null : ((int)v).ToString(System.Globalization.CultureInfo.InvariantCulture)), ComboWidth - 42, 5)));
        string overlayFont = w.Font ?? S.Appearance.Font;
        rows.Add(Row("Font for numbers", Ui.Combo(RaceHudSection.FontChoices(overlayFont), style.NumberFont, c => SetStyle(w, HudStyle.NumberFontKey, c.Id), ComboWidth)));
        rows.Add(Row("Font for labels", Ui.Combo(RaceHudSection.FontChoices(overlayFont), style.LabelFont, c => SetStyle(w, HudStyle.LabelFontKey, c.Id), ComboWidth)));
        return rows;
    }

    private List<FrameworkElement> RenameRows(HudWidgetConfig w)
    {
        var rows = new List<FrameworkElement>();
        var renamed = w.Options.Where(o => o.Key.StartsWith(HudStyle.RenamePrefix, StringComparison.OrdinalIgnoreCase) && o.Key.Length > HudStyle.RenamePrefix.Length)
            .Select(o => (Key: o.Key, Original: o.Key[HudStyle.RenamePrefix.Length..], Text: o.Value)).OrderBy(r => r.Original, StringComparer.CurrentCultureIgnoreCase).ToList();
        foreach (var (key, original, text) in renamed)
        {
            var box = new TextBox { Width = ComboWidth - 34, Text = text, MaxLength = HudStyle.RenameLength, VerticalContentAlignment = VerticalAlignment.Center };
            System.Windows.Automation.AutomationProperties.SetName(box, "New name for " + original);
            box.LostKeyboardFocus += (_, _) =>
            {
                string now = HudStyle.Clean(box.Text);
                if (now == w.Options.GetValueOrDefault(key)) return;
                w.Options[key] = now;
                StyleChanged(w);
            };
            box.KeyDown += (_, e) => { if (e.Key == System.Windows.Input.Key.Enter) System.Windows.Input.Keyboard.ClearFocus(); };
            var remove = Ui.IconButton("I.Trash", "Use the normal name again", () =>
            {
                w.Options.Remove(key);
                StyleChanged(w);
                RebuildTab();
            }, "QuietIconButton");
            remove.Margin = new Thickness(Ui.InlineGap, 0, 0, 0);
            rows.Add(Row(original, new StackPanel { Orientation = Orientation.Horizontal, Children = { box, remove } }));
        }
        Probe(w);
        var taken = renamed.Select(r => r.Original).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var offered = _probe.SeenLabels!.Where(l => !string.IsNullOrWhiteSpace(l) && l.Length <= 40 && !taken.Contains(l))
            .OrderBy(l => l, StringComparer.CurrentCultureIgnoreCase).Select(l => new Choice(l, l)).ToList();
        if (renamed.Count >= HudStyle.MaxRenames || offered.Count == 0)
        {
            if (renamed.Count == 0) rows.Add(Ui.Text("This widget has no labels to rename.", "Caption"));
            return rows;
        }
        string? pick = offered[0].Id;
        var combo = Ui.Combo(offered, pick, c => pick = c.Id, ComboWidth);
        var add = Ui.LabeledButton("I.Pencil", "Rename", () =>
        {
            if (pick is null) return;
            w.Options[HudStyle.RenamePrefix + pick] = HudStyle.Clean(pick);
            StyleChanged(w);
            RebuildTab();
        });
        add.Margin = new Thickness(Ui.ButtonGap, 0, 0, 0);
        rows.Add(SettingRows.Row("Label", renamed.Count == 0 ? "Pick a label, then type its new name. Leave the name empty to hide that label." : null, true,
            new StackPanel { Orientation = Orientation.Horizontal, Children = { combo, add } }));
        return rows;
    }

    private async Task PickPaint(HudWidgetConfig w)
    {
        if (await PaintPickDialog.Ask(_section.Modal, _app) is not { } paint) return;
        var before = PaintPickDialog.Saved(w);
        PaintPickDialog.Apply(w, paint.Colors, paint.Label);
        StyleChanged(w);
        RebuildTab();
        _app.Notify("Paint colors used", "The background and border now use your paint's colors.", NoticeKind.Success, action: new NoticeAction("Undo", () =>
        {
            PaintPickDialog.Restore(w, before);
            StyleChanged(w);
            RebuildTab();
        }));
    }
}
