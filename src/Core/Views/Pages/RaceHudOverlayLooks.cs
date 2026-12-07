using System.Windows;
using System.Windows.Controls;
using Core.Config;
using Core.Services;
using Core.SimRacing.Hud;
using Core.SimRacing.Race;

namespace Core.Views.Pages;

internal sealed partial class RaceHudSection
{
    private string? _accentClassPick;
    private FrameworkElement? _overlayLooksGroup;

    private void AddOverlayLooks(StackPanel root)
    {
        var a = S.Appearance;
        var std = new HudAppearance();
        Ui.SettingDefault D(Func<bool> same, Action reset, string shown) => new(same, () => { reset(); Changed(); Build(); }, shown);
        var groups = new UIElement[]
        {
            Group("Readability", null,
                Ui.SettingRow("Readability boost", "Bigger, bolder text on every widget. Widgets grow to fit it.",
                    Ui.Switch(a.Readable, on => { a.Readable = on; Changed(); }), D(() => !a.Readable, () => a.Readable = false, "Off")),
                Ui.SettingRow("Color-blind colors", "Blue for good, orange for bad and yellow for warnings, instead of green and red, on every widget. Widgets with their own status colors keep them. Night mode keeps its one color.",
                    Ui.Switch(a.ColorBlind, on => { a.ColorBlind = on; Changed(); }), D(() => !a.ColorBlind, () => a.ColorBlind = false, "Off"))),
            Group("Animation", null,
                Ui.SettingRow("Animation feel", "How entrances, exits, rolling numbers and widget creator animations move.",
                    Ui.Segmented(new[] { "Smooth", "Snappy", "Bouncy" }, (int)a.MotionFeel, i => { a.MotionFeel = (HudMotionFeel)i; Changed(); }, "hudmotionfeel"),
                    D(() => a.MotionFeel == std.MotionFeel, () => a.MotionFeel = std.MotionFeel, "Smooth")),
                Ui.SettingRow("Calm mode", "Nothing flashes, blinks or pulses on any widget. Rolling numbers, entrances and exits still move.",
                    Ui.Switch(a.Calm, on => { a.Calm = on; Changed(); }), D(() => !a.Calm, () => a.Calm = false, "Off"))),
            Group("Your car's colors", null, CarColorRows(a)),
        };
        _overlayLooksGroup = (FrameworkElement)groups[^1];
        int at = Math.Min(3, root.Children.Count);
        foreach (var g in groups) root.Children.Insert(at++, g);
    }

    private UIElement[] CarColorRows(HudAppearance a)
    {
        var rows = new List<UIElement>();
        var accents = a.ClassAccents;
        var list = new StackPanel();
        foreach (var accent in accents.ToList())
        {
            var field = HexField(() => accent.Color, hex => { accent.Color = hex; Changed(); });
            var remove = Ui.IconButton("I.Trash", $"Stop using an accent for {accent.Class}", () =>
            {
                accents.Remove(accent);
                Changed();
                Build();
            }, "QuietIconButton");
            remove.Margin = new Thickness(Ui.InlineGap, 0, 0, 0);
            field.Children.Add(remove);
            var name = TextFit.TipWhenTrimmed(new TextBlock { Text = accent.Class, Width = 90, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center });
            list.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, Ui.InlineGap), Children = { name, field } });
        }
        var me = Preview.Race.Frame.Session.Player?.ClassName;
        var offered = SessionNames.Merge(null, S.KnownClasses.Append(me), SessionNames.Classes)
            .Where(c => !string.IsNullOrWhiteSpace(c) && !accents.Any(x => string.Equals(x.Class, c, StringComparison.OrdinalIgnoreCase))).ToList();
        if (offered.Count > 0 && accents.Count < HudAppearance.MaxClassAccents)
        {
            if (_accentClassPick is null || !offered.Contains(_accentClassPick, StringComparer.OrdinalIgnoreCase))
                _accentClassPick = offered.FirstOrDefault(c => me is not null && string.Equals(c, me, StringComparison.OrdinalIgnoreCase)) ?? offered[0];
            var combo = Ui.Combo(offered.Select(c => new Choice(c, c)), _accentClassPick, c => _accentClassPick = c.Id, 150);
            var add = Ui.LabeledButton("I.Plus", "Add", () =>
            {
                if (_accentClassPick is not { } pick) return;
                accents.Add(new HudClassAccent { Class = pick, Color = Core.SimRacing.Hud.Widgets.PaintColors.Hex(HudPalette.Of(a).Accent) });
                _accentClassPick = null;
                Changed();
                Build();
            });
            add.Margin = new Thickness(Ui.ButtonGap, 0, 0, 0);
            list.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Children = { combo, add } });
        }
        rows.Add(Ui.SettingRow("Accent by class", "The overlay's accent color while you drive that class. Night mode keeps its one color.", list));
        var layoutName = ShownLayout;
        var use = Ui.LabeledButton("I.Palette", "Use my paint colors", () => _ = PaintEveryWidget());
        var clear = Ui.LabeledButton("I.Undo", "Remove", () => ClearPaint(), "GhostButton");
        clear.Margin = new Thickness(Ui.ButtonGap, 0, 0, 0);
        clear.IsEnabled = S.Layout(layoutName)?.Widgets.Any(w => w.Options.ContainsKey(HudStyle.PaintKey)) == true;
        rows.Add(Ui.SettingRow("Team colors", $"Your paint's colors as the background and border of every widget in “{layoutName}”. Each widget's Style tab can change it.",
            new StackPanel { Orientation = Orientation.Horizontal, Children = { use, clear } }));
        return rows.ToArray();
    }

    private async Task PaintEveryWidget()
    {
        if (S.Layout(ShownLayout) is not { } layout || layout.Widgets.Count == 0) return;
        if (await PaintPickDialog.Ask(_window, _app) is not { } paint) return;
        var before = layout.Widgets.Select(w => (w, PaintPickDialog.Saved(w))).ToList();
        foreach (var w in layout.Widgets) PaintPickDialog.Apply(w, paint.Colors, paint.Label);
        Changed();
        Build();
        _app.Notify("Team colors used", $"Every widget in “{layout.Name}” now uses your paint's colors.", NoticeKind.Success, action: new NoticeAction("Undo", () => PutBack(before)));
    }

    private void ClearPaint()
    {
        if (S.Layout(ShownLayout) is not { } layout) return;
        var before = layout.Widgets.Select(w => (w, PaintPickDialog.Saved(w))).ToList();
        foreach (var w in layout.Widgets)
            if (w.Options.ContainsKey(HudStyle.PaintKey)) PaintPickDialog.Restore(w, new());
        Changed();
        Build();
        _app.Notify("Team colors removed", $"Widgets in “{layout.Name}” are back to the overlay colors.", NoticeKind.Success, action: new NoticeAction("Undo", () => PutBack(before)));
    }

    private void PutBack(List<(HudWidgetConfig W, List<KeyValuePair<string, string>> Saved)> before)
    {
        foreach (var (w, saved) in before) PaintPickDialog.Restore(w, saved);
        Changed();
        Build();
    }
}
