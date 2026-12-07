using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Core.Controls;
using Core.Theme;

namespace Core.Views;

internal static class SidePick
{
    public const double ListWidth = 250, Gap = 12, RowHeight = 36;

    public static Grid Panes(FrameworkElement list, FrameworkElement main)
    {
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(ListWidth) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(Gap) });
        grid.ColumnDefinitions.Add(new ColumnDefinition());
        var left = Pane(list, new Thickness(8, 12, 8, 12));
        var right = Pane(main, new Thickness(12, 14, 12, 10));
        Grid.SetColumn(right, 2);
        grid.Children.Add(left);
        grid.Children.Add(right);
        return grid;
    }

    public static Border Pane(UIElement child, Thickness padding)
    {
        var pane = new Tile { Style = Ui.Res<Style>("Card"), Padding = padding, Child = child, BorderThickness = new Thickness(Hairline.Width) };
        pane.SetResourceReference(Border.BorderBrushProperty, "Line");
        pane.SetResourceReference(Border.BackgroundProperty, "SurfaceAlt");
        pane.SetResourceReference(Border.CornerRadiusProperty, "R.Control");
        return pane;
    }

    public static TextBlock Eyebrow(string text, Thickness margin)
    {
        var block = Ui.SubHeader(text, true);
        block.FontSize = 12;
        block.Margin = margin;
        return block;
    }

    public static Border Divider()
    {
        var line = new Border { Height = Hairline.Width, Margin = new Thickness(8, 10, 8, 10) };
        line.SetResourceReference(Border.BackgroundProperty, "Line");
        return line;
    }

    public static TextBlock Text(string text, double size, string brush, FontWeight? weight = null)
    {
        var block = new TextBlock { Text = text, FontSize = size, FontWeight = weight ?? FontWeights.Normal, VerticalAlignment = VerticalAlignment.Center };
        block.SetResourceReference(TextBlock.ForegroundProperty, brush);
        return block;
    }

    public static Border Badge(int count)
    {
        var text = Text(count.ToString(System.Globalization.CultureInfo.CurrentCulture), 11, "OnAccent", FontWeights.Bold);
        text.HorizontalAlignment = HorizontalAlignment.Center;
        var badge = new Border { Height = 18, MinWidth = 18, Padding = new Thickness(5, 0, 5, 0), Child = text, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 0, 0) };
        badge.SetResourceReference(Border.CornerRadiusProperty, "R.Chip");
        badge.SetResourceReference(Border.BackgroundProperty, "Accent");
        return badge;
    }

    public static Border NavRow(string name, int count, int ticked, bool selected, Action pick)
    {
        var label = Text(name, 13.5, selected ? "Heading" : "Text", FontWeights.SemiBold);
        label.TextTrimming = TextTrimming.CharacterEllipsis;
        TextFit.TipWhenTrimmed(label);
        var number = Text(count.ToString(System.Globalization.CultureInfo.CurrentCulture), 12, "TextFaint");
        number.MinWidth = 24;
        number.TextAlignment = TextAlignment.Right;
        DockPanel.SetDock(number, Dock.Right);
        var line = new DockPanel { LastChildFill = true };
        line.Children.Add(number);
        if (ticked > 0)
        {
            var badge = Badge(ticked);
            DockPanel.SetDock(badge, Dock.Right);
            line.Children.Add(badge);
        }
        line.Children.Add(label);
        var row = new Border
        {
            Height = 33, Padding = new Thickness(15, 0, 10, 0), BorderThickness = Hairline.Edges(), Background = Brushes.Transparent,
            Child = line, Cursor = Cursors.Hand, Focusable = true, FocusVisualStyle = Ui.Res<Style>("FocusRing"),
        };
        row.SetResourceReference(Border.CornerRadiusProperty, "R.Small");
        System.Windows.Automation.AutomationProperties.SetName(row, name);
        void Paint()
        {
            Ui.Picked(row, selected);
            if (!selected && row.IsMouseOver) row.SetResourceReference(Border.BackgroundProperty, "TileRaised");
            else row.Background = Brushes.Transparent;
        }
        Paint();
        row.MouseEnter += (_, _) => Paint();
        row.MouseLeave += (_, _) => Paint();
        row.MouseLeftButtonUp += (_, e) => { e.Handled = true; pick(); };
        row.KeyDown += (_, e) =>
        {
            if (e.Key is not (Key.Space or Key.Enter)) return;
            e.Handled = true;
            pick();
        };
        return row;
    }

    public static Border TickRow(string name, Func<bool> on, bool canPick, FrameworkElement? right, Action flip, bool partly = false)
    {
        var lamp = new Lamp { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 10, 0), Visibility = canPick ? Visibility.Visible : Visibility.Hidden };
        DockPanel.SetDock(lamp, Dock.Left);
        var line = new DockPanel { LastChildFill = true, Children = { lamp } };
        if (right is not null)
        {
            right.VerticalAlignment = VerticalAlignment.Center;
            right.Margin = new Thickness(10, 0, 0, 0);
            DockPanel.SetDock(right, Dock.Right);
            line.Children.Add(right);
        }
        var label = Text(name, 13, "Text");
        label.TextTrimming = TextTrimming.CharacterEllipsis;
        TextFit.TipWhenTrimmed(label);
        line.Children.Add(label);
        var row = new Border
        {
            Child = line, MinHeight = RowHeight, Padding = new Thickness(10, 0, 10, 0), Background = Brushes.Transparent,
            Focusable = canPick, FocusVisualStyle = Ui.Res<Style>("FocusRing"), Cursor = canPick ? Cursors.Hand : null,
        };
        row.SetResourceReference(Border.CornerRadiusProperty, "R.Small");
        System.Windows.Automation.AutomationProperties.SetName(row, name);
        void Paint()
        {
            bool ticked = on();
            lamp.On = ticked || partly;
            lamp.Opacity = ticked || !partly ? 1 : 0.45;
            lamp.Hot = canPick && row.IsMouseOver;
            if (ticked) row.SetResourceReference(Border.BackgroundProperty, "AccentSoft");
            else if (canPick && row.IsMouseOver) row.SetResourceReference(Border.BackgroundProperty, "TileRaised");
            else row.Background = Brushes.Transparent;
            System.Windows.Automation.AutomationProperties.SetItemStatus(row, ticked ? "On" : "Off");
        }
        Paint();
        row.Tag = (Action)Paint;
        if (!canPick) return row;
        row.MouseEnter += (_, _) => Paint();
        row.MouseLeave += (_, _) => Paint();
        row.MouseLeftButtonUp += (_, e) => { e.Handled = true; flip(); Paint(); };
        row.KeyDown += (_, e) =>
        {
            if (e.Key is not (Key.Space or Key.Enter)) return;
            e.Handled = true;
            flip();
            Paint();
        };
        return row;
    }

    public static TextBlock GroupHead(string text, string? note = null)
    {
        var head = Ui.SubHeader(note is null ? text : text + "   " + note, false);
        head.FontSize = 12;
        head.Margin = new Thickness(10, 12, 10, 6);
        return head;
    }

    public static DockPanel Head(TextBlock title, TextBlock meta, FrameworkElement? right)
    {
        title.FontSize = 16;
        title.FontWeight = FontWeights.SemiBold;
        title.SetResourceReference(TextBlock.ForegroundProperty, "Heading");
        meta.FontSize = 12;
        meta.Margin = new Thickness(10, 1, 0, 0);
        meta.VerticalAlignment = VerticalAlignment.Center;
        meta.SetResourceReference(TextBlock.ForegroundProperty, "TextFaint");
        var head = new DockPanel { LastChildFill = true, Margin = new Thickness(4, 0, 0, 10) };
        if (right is not null)
        {
            right.VerticalAlignment = VerticalAlignment.Center;
            DockPanel.SetDock(right, Dock.Right);
            head.Children.Add(right);
        }
        head.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Children = { title, meta } });
        return head;
    }
}
