using System.Windows;
using System.Windows.Controls;
using Core.Config;
using Core.Controls;
using Core.SimRacing.Race;
using Units = Core.Services.Units;

namespace Core.Views.Pages;

internal static class AlertRowExtras
{
    private const double LabelWidth = 96;

    public static FrameworkElement Rename(AlertDef def, Func<HudAlertSetting> mine, Func<string?> current, Action changed)
    {
        var box = new TextBox
        {
            Text = current() ?? "",
            Tag = "Usual title",
            MaxLength = AlertText.MaxLength,
            MaxWidth = 220,
            MinWidth = 90,
            VerticalContentAlignment = VerticalAlignment.Center,
            ToolTip = "Your own words for this alert. Empty: " + def.Title,
        };
        System.Windows.Automation.AutomationProperties.SetName(box, def.Title + " shown as");
        box.TextChanged += (_, _) =>
        {
            string? text = AlertText.Clean(box.Text);
            if (text == current()) return;
            mine().Text = text;
            changed();
        };
        return Line("Shown as", box);
    }

    public static FrameworkElement TireRanges(Func<HudAlertSetting> mine, Func<HudAlertSetting?> current, HudUnits units, Action changed)
    {
        bool imperial = units == HudUnits.Imperial;
        double PressureShown(double? kpa) => kpa is { } k ? imperial ? Math.Round(k * 0.145038, 1) : Math.Round(k) : 0;
        double? PressureKept(double v) => v > 0 ? imperial ? v / 0.145038 : v : null;
        double TempShown(double? c) => c is { } x ? Math.Round(imperial ? x * 9 / 5 + 32 : x) : 0;
        double? TempKept(double v) => v > 0 ? imperial ? (v - 32) * 5 / 9 : v : null;
        string pUnit = imperial ? Units.Psi : Units.KPa, tUnit = imperial ? "°F" : "°C";
        NumberBox Box(double value, string unit, double max, double step, int decimals, Action<double> set, string name)
        {
            var b = new NumberBox(value, unit, 52) { Minimum = 0, Maximum = max, Step = step, Decimals = decimals, ToolTip = "0 = not checked" };
            System.Windows.Automation.AutomationProperties.SetName(b, name);
            b.ValueChanged += v => { set(v); changed(); };
            return b;
        }
        var s = current();
        var pMin = Box(PressureShown(s?.PressureMin), pUnit, imperial ? 100 : 700, imperial ? 0.5 : 5, imperial ? 1 : 0, v => mine().PressureMin = PressureKept(v), "Lowest tire pressure");
        var pMax = Box(PressureShown(s?.PressureMax), pUnit, imperial ? 100 : 700, imperial ? 0.5 : 5, imperial ? 1 : 0, v => mine().PressureMax = PressureKept(v), "Highest tire pressure");
        var tMin = Box(TempShown(s?.TempMin), tUnit, imperial ? 400 : 200, 1, 0, v => mine().TempMin = TempKept(v), "Coldest tire temperature");
        var tMax = Box(TempShown(s?.TempMax), tUnit, imperial ? 400 : 200, 1, 0, v => mine().TempMax = TempKept(v), "Hottest tire temperature");
        var stack = new StackPanel();
        stack.Children.Add(Line("Pressure", Between(pMin, pMax)));
        stack.Children.Add(Line("Temperature", Between(tMin, tMax)));
        var note = new TextBlock { Text = "Cold pressures, and temperatures from the pit box. 0 = not checked.", Style = Ui.Res<Style>("Caption"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 0) };
        stack.Children.Add(note);
        return stack;
    }

    private static FrameworkElement Between(FrameworkElement low, FrameworkElement high)
    {
        var to = new TextBlock { Text = "to", Style = Ui.Res<Style>("Caption"), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 6, 0) };
        var row = new StackPanel { Orientation = Orientation.Horizontal };
        row.Children.Add(low);
        row.Children.Add(to);
        row.Children.Add(high);
        return row;
    }

    private static FrameworkElement Line(string label, FrameworkElement control)
    {
        var grid = new Grid { Margin = new Thickness(0, 3, 0, 0) };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(LabelWidth) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var text = new TextBlock { Text = label, Style = Ui.Res<Style>("Caption"), VerticalAlignment = VerticalAlignment.Center };
        grid.Children.Add(text);
        Grid.SetColumn(control, 1);
        grid.Children.Add(control);
        return grid;
    }
}
