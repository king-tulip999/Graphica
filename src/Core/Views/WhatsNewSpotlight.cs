using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Core.Controls;
using Core.Plugins;
using Core.Plugins.BuiltIn;
using Core.Services;
using Core.Theme;

namespace Core.Views;

internal static class WhatsNewSpotlight
{
    public const string Id = "right-click-menus";
    private const double CardWidth = 1000, CardHeight = 660, Side = 21, CellGap = 14;

    public static bool Due(AppServices app) =>
        AppIdentity.IsVelocita && !AppIdentity.SimHub && app.Config.SimRacing.Hud.ShowPage
        && !app.Config.Ui.SpotlightsSeen.Contains(Id, StringComparer.OrdinalIgnoreCase)
        && app.Plugins.Find(PluginIds.SimRacing) is SimRacingPlugin { Hud: not null };

    private static Action<int>? _showSlide;

    internal static void ShowSlide(int index) => _showSlide?.Invoke(index);

    private static readonly (string Caption, string Image)[] Snippets =
    {
        ("Right-click the gap column in Standings", "RightClickGap.png"),
        ("Right-click the RPM gauge in Inputs", "RightClickInputs.png"),
    };

    public static async Task Show(MainWindow window, AppServices app)
    {
        if (!app.Config.Ui.SpotlightsSeen.Contains(Id, StringComparer.OrdinalIgnoreCase))
        {
            app.Config.Ui.SpotlightsSeen.Add(Id);
            app.Save();
        }
        string version = UpdateService.Tag(app.Updates.Installed).TrimStart('v');
        var slides = new (string Title, string Subtitle)[]
        {
            ("A new, quicker way to edit widgets", $"New in {AppIdentity.Name} {version}"),
            ("What else changed", $"{AppIdentity.Name} {version}"),
        };

        var mark = new BrandMark { Trimmed = true, Height = 40, Margin = new Thickness(0, 0, 14, 0), VerticalAlignment = VerticalAlignment.Center };
        mark.SetResourceReference(BrandMark.ForegroundProperty, "LogoFg");
        mark.SetResourceReference(BrandMark.AccentProperty, "LogoAccent");
        Grid.SetRowSpan(mark, 2);
        var title = new TextBlock { Style = Ui.Res<Style>("H2"), FontSize = 28, TextWrapping = TextWrapping.Wrap };
        Grid.SetColumn(title, 1);
        var subtitle = new TextBlock { Style = Ui.Res<Style>("Muted"), Margin = new Thickness(0, 2, 0, 0) };
        Grid.SetColumn(subtitle, 1);
        Grid.SetRow(subtitle, 1);
        var head = new Grid { Margin = new Thickness(Side, 20, Side, 16) };
        head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        head.ColumnDefinitions.Add(new ColumnDefinition());
        head.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        head.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        head.Children.Add(mark);
        head.Children.Add(title);
        head.Children.Add(subtitle);
        DockPanel.SetDock(head, Dock.Top);

        var grid = new Grid { Margin = new Thickness(Side, 14, Side, 14) };
        for (int i = 0; i < Snippets.Length; i++)
        {
            if (i > 0) grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(CellGap) });
            grid.RowDefinitions.Add(new RowDefinition());
            var (caption, file) = Snippets[i];
            var picture = new Image { Source = new BitmapImage(new Uri("pack://application:,,,/Core;component/Assets/WhatsNew/" + file)), Stretch = Stretch.Uniform, StretchDirection = StretchDirection.DownOnly };
            RenderOptions.SetBitmapScalingMode(picture, BitmapScalingMode.HighQuality);
            var label = new TextBlock { Text = caption, Style = Ui.Res<Style>("Eyebrow"), Margin = new Thickness(0, 0, 0, 6) };
            DockPanel.SetDock(label, Dock.Top);
            var cell = new DockPanel { HorizontalAlignment = HorizontalAlignment.Center, Children = { label, picture } };
            Grid.SetRow(cell, i * 2);
            grid.Children.Add(cell);
        }
        var snippets = Inset(grid);
        var points = Points(
            ("I.Sliders", "Right-click a column, row or title in the preview to jump straight to its options"),
            ("I.Layers", "Right-click the widget's background for its other options"),
            ("I.Palette", "Every option is still in the Settings panel too: the menu just gets you there faster"));
        DockPanel.SetDock(points, Dock.Bottom);
        var styles = new DockPanel { Children = { points, snippets } };

        var notes = Inset(ChangelogDialog.Notes(app.Updates, app.Updates.UpdatedFrom, justUpdated: true));
        notes.VerticalAlignment = VerticalAlignment.Stretch;

        var pages = new FrameworkElement[] { styles, notes };
        var deck = new Grid();
        foreach (var page in pages) deck.Children.Add(page);

        var dots = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        var dotList = new List<Border>();
        for (int i = 0; i < pages.Length; i++)
        {
            var dot = new Border { Height = 8, Width = 8, CornerRadius = ThemeManager.Round(4), Margin = new Thickness(3, 0, 3, 0) };
            dotList.Add(dot);
            dots.Children.Add(dot);
        }
        var back = new Button { Content = "Back", Style = Ui.Res<Style>("GhostButton") };
        var next = new Button { Style = Ui.Res<Style>("PrimaryButton"), IsDefault = true };
        DockPanel.SetDock(back, Dock.Left);
        DockPanel.SetDock(next, Dock.Right);
        var footer = new DockPanel { Margin = new Thickness(Side, 14, Side, 16), Children = { back, next, dots } };
        DockPanel.SetDock(footer, Dock.Bottom);

        var card = new Tile
        {
            Style = Ui.Res<Style>("LiftedCard"), Width = CardWidth, Height = Math.Min(CardHeight, Ui.DialogMaxHeight(window.ModalRoom)), MaxHeight = Ui.DialogMaxHeight(window.ModalRoom), Padding = new Thickness(0),
            Child = new Grid { Children = { Under(), new DockPanel { Children = { head, footer, deck } } } },
        };
        card.SetResourceReference(Border.BackgroundProperty, "Panel");
        card.PreviewKeyDown += (_, e) => { if (e.Key == System.Windows.Input.Key.Escape) e.Handled = true; };

        int at = 0;
        void Go(int index)
        {
            at = index;
            for (int i = 0; i < pages.Length; i++)
            {
                pages[i].Visibility = i == at ? Visibility.Visible : Visibility.Hidden;
                dotList[i].Width = i == at ? 22 : 8;
                dotList[i].SetResourceReference(Border.BackgroundProperty, i == at ? "Accent" : "LineStrong");
            }
            title.Text = slides[at].Title;
            subtitle.Text = slides[at].Subtitle;
            System.Windows.Automation.AutomationProperties.SetName(card, title.Text);
            back.Visibility = at > 0 ? Visibility.Visible : Visibility.Hidden;
            next.Content = at < pages.Length - 1 ? "Next" : $"Continue to {AppIdentity.Name}";
            Motion.FadeIn(pages[at]);
            next.Focus();
        }
        back.Click += (_, _) => { if (at > 0) Go(at - 1); };
        next.Click += (_, _) => { if (at < pages.Length - 1) Go(at + 1); else window.CloseModal(true); };

        var shown = window.ShowModal(card);
        Go(0);
        _showSlide = Go;
        await shown;
        _showSlide = null;
    }

    private static Border Under()
    {
        var under = new Border { Opacity = 0.75, IsHitTestVisible = false };
        under.SetResourceReference(Border.BackgroundProperty, "LiftedBg");
        return under;
    }

    private static Tile Inset(FrameworkElement child) =>
        new() { Style = Ui.Res<Style>("Inset"), Padding = new Thickness(0), ClipToBounds = true, Margin = new Thickness(Side, 0, Side, 0), Child = child };

    private static FrameworkElement Points(params (string Icon, string Text)[] items)
    {
        var points = new System.Windows.Controls.Primitives.UniformGrid { Columns = items.Length, Margin = new Thickness(Side, 16, Side, 4) };
        foreach (var (icon, text) in items)
        {
            var line = Ui.IconText(icon, new TextBlock { Text = text, Style = Ui.Res<Style>("Muted"), TextWrapping = TextWrapping.Wrap }, "AccentText");
            ((TextBlock)line.Children[1]).SetResourceReference(TextBlock.ForegroundProperty, "TextMuted");
            line.Margin = new Thickness(0, 0, 14, 0);
            line.VerticalAlignment = VerticalAlignment.Top;
            points.Children.Add(line);
        }
        return points;
    }
}
