using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using Core.Controls;
using Core.SimRacing.Hud;
using Core.Theme;

namespace Core.Views;

internal static class GroupedPicker
{
    private const double ListWidth = 460, ListHeight = 380, ItemHeight = 26;

    public static Button Create(IReadOnlyList<HudChoice> choices, string current, Action<HudChoice> pick, double width)
    {
        var button = new Button { Style = Ui.Res<Style>("MenuButton"), Width = width, HorizontalContentAlignment = HorizontalAlignment.Stretch };
        void Face(string id)
        {
            var label = choices.FirstOrDefault(c => c.Id == id)?.Label ?? id;
            button.Content = Ui.MenuFace(TextFit.TipWhenTrimmed(new TextBlock { Text = label, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis }));
        }
        Face(current);
        button.Click += (_, _) => Open(button, choices, current, choice =>
        {
            current = choice.Id;
            Face(current);
            pick(choice);
        });
        return button;
    }

    public static void Open(FrameworkElement anchor, IReadOnlyList<HudChoice> choices, string current, Action<HudChoice> pick)
    {
        var popup = new Popup { PlacementTarget = anchor, Placement = PlacementMode.Bottom, VerticalOffset = 4, StaysOpen = false, AllowsTransparency = true, PopupAnimation = PopupAnimation.Fade, UseLayoutRounding = true };
        var list = new StackPanel();
        FrameworkElement? picked = null;
        foreach (var group in choices.GroupBy(c => c.Group ?? ""))
        {
            if (group.Key.Length > 0) list.Children.Add(Heading(group.Key));
            var grid = new UniformGrid { Columns = 2, Margin = new Thickness(0, 0, 0, 2) };
            foreach (var choice in group)
            {
                var row = Row(choice, choice.Id == current, () =>
                {
                    popup.IsOpen = false;
                    pick(choice);
                });
                if (choice.Id == current) picked = row;
                grid.Children.Add(row);
            }
            list.Children.Add(grid);
        }
        var scroll = new ScrollViewer { Content = list, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, MaxHeight = ListHeight, Focusable = false };
        var frame = new Tile { Style = Ui.Res<Style>("LiftedCard"), Padding = new Thickness(6), BorderThickness = new Thickness(1.5), Width = ListWidth, Child = scroll };
        frame.SetResourceReference(Border.BackgroundProperty, "TileRaised");
        frame.SetResourceReference(Border.BorderBrushProperty, "InputEdge");
        popup.Child = frame;
        WindowScale.Follow(popup);
        if (OpensUp(anchor)) { popup.Placement = PlacementMode.Top; popup.VerticalOffset = -4; }
        popup.Opened += (_, _) => picked?.BringIntoView();
        popup.IsOpen = true;
        (picked ?? list.Children.OfType<UniformGrid>().FirstOrDefault()?.Children.OfType<FrameworkElement>().FirstOrDefault())?.Focus();
    }

    private static FrameworkElement Heading(string text)
    {
        var name = new TextBlock { Text = text, FontWeight = FontWeights.Bold, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(9, 0, 8, 0) };
        name.SetResourceReference(TextBlock.ForegroundProperty, "AccentText");
        var line = Hairline.Rule(new Border { Opacity = 0.35, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) });
        line.SetResourceReference(Border.BackgroundProperty, "Accent");
        var stripe = new Border { Width = 3 };
        stripe.SetResourceReference(Border.BackgroundProperty, "Accent");
        var row = new DockPanel { Height = 24 };
        DockPanel.SetDock(stripe, Dock.Left);
        DockPanel.SetDock(name, Dock.Left);
        row.Children.Add(stripe);
        row.Children.Add(name);
        row.Children.Add(line);
        var bar = new Border { Child = row, Margin = new Thickness(2, 8, 2, 4), ClipToBounds = true };
        bar.SetResourceReference(Border.BackgroundProperty, "AccentSoft");
        bar.SetResourceReference(Border.CornerRadiusProperty, "R.Tiny");
        return bar;
    }

    private static FrameworkElement Row(HudChoice choice, bool current, Action pick)
    {
        var text = TextFit.TipWhenTrimmed(new TextBlock { Text = choice.Label, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center });
        text.SetResourceReference(TextBlock.ForegroundProperty, current ? "Heading" : "Text");
        var row = new Border { Child = text, Height = ItemHeight, Padding = new Thickness(9, 0, 6, 0), Margin = new Thickness(1), Cursor = Cursors.Hand, Focusable = true, FocusVisualStyle = Ui.Res<Style>("FocusRing"), ToolTip = choice.Help };
        row.SetResourceReference(Border.CornerRadiusProperty, "R.Small");
        void Rest()
        {
            if (current) row.SetResourceReference(Border.BackgroundProperty, "AccentSoft");
            else row.Background = Brushes.Transparent;
        }
        Rest();
        System.Windows.Automation.AutomationProperties.SetName(row, choice.Label);
        row.MouseEnter += (_, _) => row.SetResourceReference(Border.BackgroundProperty, "Hover");
        row.MouseLeave += (_, _) => Rest();
        row.MouseLeftButtonUp += (_, e) => { e.Handled = true; pick(); };
        row.KeyDown += (_, e) =>
        {
            if (e.Key is not (Key.Enter or Key.Space)) return;
            e.Handled = true;
            pick();
        };
        return row;
    }

    private static bool OpensUp(FrameworkElement anchor)
    {
        if (Window.GetWindow(anchor) is not { } window || anchor.ActualHeight <= 0) return false;
        var bounds = anchor.TransformToAncestor(window).TransformBounds(new Rect(anchor.RenderSize));
        double scale = bounds.Height / anchor.ActualHeight;
        double below = window.ActualHeight - bounds.Bottom, above = bounds.Top, needed = (ListHeight + 20) * scale;
        return below < needed && above > below;
    }
}
