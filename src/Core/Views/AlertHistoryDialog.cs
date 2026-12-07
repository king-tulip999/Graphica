using System.Windows;
using System.Windows.Controls;
using Core.Theme;
using System.Windows.Shapes;
using Core.SimRacing.Race;

namespace Core.Views;

internal static class AlertHistoryDialog
{
    public static Task<bool> Show(IModalHost window, RaceState? race, bool clock24h)
    {
        var alerts = race?.Alerts.History.ToArray() ?? Array.Empty<HudAlert>();
        FrameworkElement content;
        if (alerts.Length == 0) content = Ui.EmptyState("I.Clock", "No alerts yet", "Alerts raised while the overlay runs are listed here, newest first, until you close the app.");
        else
        {
            var list = new StackPanel();
            for (int i = alerts.Length - 1; i >= 0; i--) list.Children.Add(Row(alerts[i], clock24h, i < alerts.Length - 1));
            content = new ScrollViewer { Content = list, MaxHeight = Math.Max(200, window.ModalRoom - 220), VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
        }
        var buttons = new StackPanel();
        var close = new Button { Content = "Close", Style = Ui.Res<Style>("PrimaryButton"), IsCancel = true, IsDefault = true };
        close.Click += (_, _) => window.CloseModal(true);
        buttons.Children.Add(close);
        string subtitle = alerts.Length == 0 ? "" : $"{RaceFormat.Count(alerts.Length, "alert")} since the app started, newest first.";
        return window.ShowModal(Ui.Dialog(window, "Alert history", subtitle, content, buttons, null, 560));
    }

    private static string ToneOf(AlertLevel level) => level switch
    {
        AlertLevel.Critical => "Danger",
        AlertLevel.Warning => "Warn",
        AlertLevel.Good => "Sage",
        _ => "Accent",
    };

    private static FrameworkElement Row(HudAlert a, bool clock24h, bool line)
    {
        var grid = new Grid { Margin = new Thickness(0, 0, 6, 0) };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(96) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(18) });
        grid.ColumnDefinitions.Add(new ColumnDefinition());
        string when = RaceFormat.TimeOfDay(a.At, clock24h);
        var time = new TextBlock { Text = a.Lap is { } lap ? $"{when}{Environment.NewLine}Lap {lap}" : when, Style = Ui.Res<Style>("Caption"), VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 2, 0, 0) };
        grid.Children.Add(time);
        var dot = new Ellipse { Width = 8, Height = 8, VerticalAlignment = VerticalAlignment.Top, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(2, 6, 0, 0) };
        dot.SetResourceReference(Shape.FillProperty, ToneOf(a.Level));
        Grid.SetColumn(dot, 1);
        grid.Children.Add(dot);
        var text = new StackPanel();
        text.Children.Add(new TextBlock { Text = a.Title, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap });
        if (a.Detail is { Length: > 0 } detail) text.Children.Add(new TextBlock { Text = detail, Style = Ui.Res<Style>("Muted"), TextWrapping = TextWrapping.Wrap });
        Grid.SetColumn(text, 2);
        grid.Children.Add(text);
        var cell = new Border { Child = grid, Padding = new Thickness(0, 7, 0, 7) };
        if (line)
        {
            Hairline.Frame(cell, Sides.Top);
            cell.SetResourceReference(Border.BorderBrushProperty, "Line");
        }
        return cell;
    }
}
