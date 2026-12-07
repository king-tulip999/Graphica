using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Core.Config;
using Core.Services;
using Core.SimRacing.Hud;
using Core.SimRacing.Hud.Widgets;
using Core.Views.HudSettings;

namespace Core.Views.Pages;

internal sealed partial class RaceHudWidgets
{
    private static readonly string[] SpeedKinds = { "inputs", "weather", "wind", "block", "relative", "standings", "overtake", CustomWidget.Kind };
    private static readonly string[] TempKinds = { "tyres", "weather", "session", "cover", "block", "relative", "standings", CustomWidget.Kind };
    private static readonly string[] FuelKinds = { "fuel", "burn", "laps", "pitbox", "block", "relative", "standings", CustomWidget.Kind };
    private static readonly string[] PressureKinds = { "tyres", "block", CustomWidget.Kind };

    private static bool Shows(string[] kinds, string kind) => kinds.Contains(kind, StringComparer.OrdinalIgnoreCase);

    private static bool HasUnits(HudWidgetDef def) =>
        Shows(SpeedKinds, def.Kind) || Shows(TempKinds, def.Kind) || Shows(FuelKinds, def.Kind) || Shows(PressureKinds, def.Kind);

    private static ComboBox Pick((string Id, string Label)[] list, string? id, Action<string?> set, double width = ComboWidth) =>
        Ui.Combo(list.Select(x => new Choice(x.Id, x.Label)), id ?? list[0].Id, c => set(c.Id == list[0].Id ? null : c.Id), width);

    private List<FrameworkElement> MotionRows(HudWidgetConfig w)
    {
        var rows = new List<FrameworkElement>();
        var lengthRow = SettingRows.Row("Animation length", null, true,
            Ui.SliderWithValue(HudWidgetConfig.MinMotionMs, HudWidgetConfig.MaxMotionMs, w.MotionMs, "{0:0} " + Units.Ms, v => { w.MotionMs = (int)v; Changed(); }, ComboWidth - 42, 50));
        var enterRow = SettingRows.Row("Entrance", "Plays when the widget shows up on screen, like with Only when needed, show rules or its keybind. Not in VR or browser sources.", true,
            Pick(HudMotion.Enters, w.Enter, v => { w.Enter = v; ShowLength(); Changed(); }));
        var exitRow = SettingRows.Row("Exit", "Plays when the widget hides on screen.", true,
            Pick(HudMotion.Exits, w.Exit, v => { w.Exit = v; ShowLength(); Changed(); }));
        var rollRow = SettingRows.Row("Rolling numbers", "Numbers roll up like an odometer when they change. Numbers that change all the time, like a running lap time, don't roll.", true,
            Ui.Switch(w.Roll, on => { w.Roll = on; Changed(); }));
        void ShowLength() => lengthRow.Visibility = !w.Still && (w.Enter is not null || w.Exit is not null) ? Visibility.Visible : Visibility.Collapsed;
        void ShowMoving()
        {
            var shown = w.Still ? Visibility.Collapsed : Visibility.Visible;
            enterRow.Visibility = exitRow.Visibility = rollRow.Visibility = shown;
            ShowLength();
        }
        rows.Add(SettingRows.Row("Animations", "Off: this widget stays still. No entrance or exit, no rolling numbers, and its own pulses and flashes hold steady.", true,
            Ui.Switch(!w.Still, on =>
            {
                w.Still = !on;
                ShowMoving();
                Changed();
                if (_preview is not null) DrawPreview(w);
            })));
        rows.Add(enterRow);
        rows.Add(exitRow);
        rows.Add(lengthRow);
        rows.Add(rollRow);
        ShowMoving();
        return rows;
    }

    private List<FrameworkElement> IdleRows(HudWidgetConfig w)
    {
        var rows = new List<FrameworkElement>();
        int after = w.IdleDim > 0 ? w.IdleDim : 10;
        var afterRow = SettingRows.Row("Dim after", null, true,
            Ui.SliderWithValue(3, HudWidgetConfig.MaxIdleDim, after, v => $"{v:0} {Units.S}", v => { w.IdleDim = (int)v; Changed(); }, ComboWidth - 42));
        var toRow = SettingRows.Row("Dim to", null, true,
            Ui.SliderWithValue(HudWidgetConfig.MinIdleTo, HudWidgetConfig.MaxIdleTo, w.IdleTo, "{0:0}%", v => { w.IdleTo = (int)v; Changed(); }, ComboWidth - 42, 5));
        void Show() => afterRow.Visibility = toRow.Visibility = w.IdleDim > 0 ? Visibility.Visible : Visibility.Collapsed;
        rows.Add(SettingRows.Row("Dim when nothing changes", "The widget fades back while what it shows stays the same, and comes back as soon as something changes. On screen only, not while positioning widgets.", true,
            Ui.Switch(w.IdleDim > 0, on =>
            {
                w.IdleDim = on ? after : 0;
                Show();
                Changed();
            })));
        rows.Add(afterRow);
        rows.Add(toRow);
        Show();
        return rows;
    }

    private List<FrameworkElement> UnitRows(HudWidgetConfig w, HudWidgetDef def)
    {
        var rows = new List<FrameworkElement>();
        void Add(string[] kinds, string label, string metric, string imperial, Func<HudUnits?> get, Action<HudUnits?> set)
        {
            if (!Shows(kinds, def.Kind)) return;
            int index = get() switch { HudUnits.Metric => 1, HudUnits.Imperial => 2, _ => 0 };
            rows.Add(SettingRows.Row(label, null, true, Ui.Segmented(new[] { "Overlay", metric, imperial }, index, i =>
            {
                set(i switch { 1 => HudUnits.Metric, 2 => HudUnits.Imperial, _ => null });
                Changed();
                if (_preview is not null) DrawPreview(w);
            }, "units-" + label + "-" + w.Id)));
        }
        Add(SpeedKinds, "Speed", Units.Kmh, Units.Mph, () => w.UnitsSpeed, v => w.UnitsSpeed = v);
        Add(TempKinds, "Temperature", "°C", "°F", () => w.UnitsTemp, v => w.UnitsTemp = v);
        Add(FuelKinds, "Fuel", "Liters", "Gallons", () => w.UnitsFuel, v => w.UnitsFuel = v);
        Add(PressureKinds, "Pressure", Units.KPa, Units.Psi, () => w.UnitsPressure, v => w.UnitsPressure = v);
        var note = new TextBlock { Text = "Overlay uses the units from Overlay settings.", Style = Ui.Res<Style>("Caption"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 2) };
        rows.Add(note);
        return rows;
    }

    private List<FrameworkElement> RuleRows(HudWidgetConfig w)
    {
        var rows = new List<FrameworkElement>();
        var intro = new TextBlock
        {
            Text = "Change this widget's color while a value is above or below a limit, like fuel turning amber under 3 laps. The first rule that matches wins.",
            Style = Ui.Res<Style>("Caption"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 4),
        };
        rows.Add(intro);
        var rules = w.Rules ?? new List<HudValueRule>();
        for (int i = 0; i < rules.Count; i++) rows.AddRange(RuleBlock(w, rules[i], i));
        if (rules.Count < HudWidgetConfig.MaxRules)
        {
            var add = Ui.LabeledButton("I.Plus", rules.Count == 0 ? "Add a color rule" : "Add another rule", () =>
            {
                var rule = new HudValueRule();
                rule.Clean();
                (w.Rules ??= new()).Add(rule);
                Changed();
                RebuildTab();
                if (_preview is not null) DrawPreview(w);
            }, "SoftButton");
            add.HorizontalAlignment = HorizontalAlignment.Left;
            add.Margin = new Thickness(0, 6, 0, 4);
            rows.Add(add);
        }
        return rows;
    }

    private IEnumerable<FrameworkElement> RuleBlock(HudWidgetConfig w, HudValueRule rule, int index)
    {
        void Redraw()
        {
            Changed();
            if (_preview is not null) DrawPreview(w);
        }
        yield return Ui.SubHeader($"Rule {index + 1}", index == 0);
        yield return SettingRows.Row("Value", null, true,
            Ui.Combo(HudElements.Sources.Select(s => new Choice(s.Id, s.Label)), rule.Source, c => { rule.Source = c.Id ?? rule.Source; Redraw(); }, ComboWidth));
        var number = new TextBox { Text = rule.Limit.ToString(CultureInfo.InvariantCulture), Width = 70, VerticalContentAlignment = VerticalAlignment.Center, Margin = new Thickness(Ui.InlineGap * 2, 0, 0, 0) };
        System.Windows.Automation.AutomationProperties.SetName(number, "Limit");
        void Apply()
        {
            if (double.TryParse(number.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) && double.IsFinite(v))
            {
                if (v != rule.Limit) { rule.Limit = v; rule.Clean(); Redraw(); }
            }
            number.Text = rule.Limit.ToString(CultureInfo.InvariantCulture);
        }
        number.LostKeyboardFocus += (_, _) => Apply();
        number.KeyDown += (_, e) => { if (e.Key == Key.Enter) { Apply(); e.Handled = true; } };
        var above = Ui.Segmented(new[] { "Below", "Above" }, rule.Above ? 1 : 0, i => { rule.Above = i == 1; Redraw(); }, "rule-above-" + w.Id + "-" + index);
        yield return SettingRows.Row("When it's", null, true, new StackPanel { Orientation = Orientation.Horizontal, Children = { above, number } });
        var custom = RaceHudSection.HexField(() => rule.Color ?? "", hex => { rule.Color = hex; rule.Clean(); Redraw(); });
        var customRow = SettingRows.Row("Your color", "Night mode uses its one color instead.", true, custom);
        customRow.Visibility = rule.Tone == ValueRules.Custom ? Visibility.Visible : Visibility.Collapsed;
        yield return SettingRows.Row("Color", null, true, Ui.Combo(ValueRules.Tones.Select(t => new Choice(t.Id, t.Label)), rule.Tone, c =>
        {
            rule.Tone = ValueRules.KnownTone(c.Id);
            customRow.Visibility = rule.Tone == ValueRules.Custom ? Visibility.Visible : Visibility.Collapsed;
            Redraw();
        }, ComboWidth));
        yield return customRow;
        yield return SettingRows.Row("Colors the", null, true, Ui.Combo(ValueRules.Targets.Select(t => new Choice(t.Id, t.Label)), rule.Target, c => { rule.Target = ValueRules.KnownTarget(c.Id); Redraw(); }, ComboWidth));
        var remove = Ui.LabeledButton("I.Trash", "Remove this rule", () =>
        {
            w.Rules?.Remove(rule);
            if (w.Rules is { Count: 0 }) w.Rules = null;
            Changed();
            RebuildTab();
            if (_preview is not null) DrawPreview(w);
        });
        remove.HorizontalAlignment = HorizontalAlignment.Left;
        remove.Margin = new Thickness(0, 2, 0, 6);
        yield return remove;
    }
}
