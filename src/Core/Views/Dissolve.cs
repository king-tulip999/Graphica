using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using Core.Services;

namespace Core.Views;

internal static class Dissolve
{
    public const double FadeMs = 220, MinKept = 0.25;
    public const int MaxFades = 400;

    private readonly record struct Key(Type Type, int X, int Y, int W, int H, object? Look);

    private sealed class Before
    {
        public readonly HashSet<Key> Drawn = [];
        public readonly Dictionary<(int X, int Y), string> Figures = [];
    }

    public static void Swap(ContentControl host, FrameworkElement? next)
    {
        if (next is null || !Motion.Flourish || !host.IsLoaded || !host.IsVisible || host.Content is not Visual old)
        {
            host.Content = next;
            if (next is not null) Motion.FadeIn(next);
            return;
        }
        var before = new Before();
        Walk(host, old, default, (e, key) =>
        {
            before.Drawn.Add(key);
            if (e is FigureText f) before.Figures[(key.X, key.Y)] = f.Text;
            return true;
        });
        host.Content = next;
        host.UpdateLayout();
        Settle(host, next, before);
    }

    private static void Settle(ContentControl host, FrameworkElement next, Before before)
    {
        var view = Viewport(host);
        var fades = new List<FrameworkElement>();
        var rolls = new List<(FigureText Figure, string From)>();
        int kept = 0, seen = 0;
        Walk(host, next, default, (e, key) =>
        {
            bool inView = view.IntersectsWith(new Rect(key.X, key.Y, key.W, e.ActualHeight));
            if (before.Drawn.Contains(key))
            {
                if (inView) { kept++; seen++; }
                if (e is FigureText f) f.Settled = true;
                return true;
            }
            if (e is FigureText figure)
            {
                figure.Settled = true;
                if (before.Figures.TryGetValue((key.X, key.Y), out var was))
                {
                    rolls.Add((figure, was));
                    if (inView) { kept++; seen++; }
                    return false;
                }
            }
            if (inView)
            {
                seen++;
                fades.Add(e);
            }
            return false;
        });
        if (seen == 0 || kept < seen * MinKept || fades.Count > MaxFades || PcClass.Weak)
        {
            foreach (var (figure, _) in rolls) figure.Settled = false;
            Motion.FadeIn(next);
            return;
        }
        foreach (var (figure, from) in rolls) figure.RollFrom(from);
        foreach (var element in fades)
        {
            if (element.HasAnimatedProperties) continue;
            double to = element.Opacity;
            element.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, to, TimeSpan.FromMilliseconds(FadeMs)) { EasingFunction = Motion.Ease, FillBehavior = FillBehavior.Stop });
        }
    }

    private static Rect Viewport(FrameworkElement host)
    {
        var whole = new Rect(0, 0, host.ActualWidth, host.ActualHeight);
        for (var d = VisualTreeHelper.GetParent(host); d is not null; d = VisualTreeHelper.GetParent(d))
        {
            if (d is not ScrollViewer scroll) continue;
            try
            {
                var at = scroll.TranslatePoint(new Point(0, 0), host);
                whole.Intersect(new Rect(at.X, at.Y, scroll.ViewportWidth, scroll.ViewportHeight));
            }
            catch (InvalidOperationException)
            {
            }
            break;
        }
        return whole;
    }

    private static void Walk(Visual root, Visual element, Vector offset, Func<FrameworkElement, Key, bool> visit)
    {
        if (element is UIElement { Visibility: not Visibility.Visible } || element is UIElement { Opacity: <= 0 }) return;
        if (!ReferenceEquals(element, root)) offset += VisualTreeHelper.GetOffset(element);
        int count = VisualTreeHelper.GetChildrenCount(element);
        if (element is FrameworkElement fe && !ReferenceEquals(element, root) && KeyOf(fe, offset, count) is { } key && !visit(fe, key)) return;
        for (int i = 0; i < count; i++)
            if (VisualTreeHelper.GetChild(element, i) is Visual child) Walk(root, child, offset, visit);
    }

    private static Key? KeyOf(FrameworkElement e, Vector at, int children)
    {
        int x = (int)Math.Round(at.X), y = (int)Math.Round(at.Y), w = (int)Math.Round(e.ActualWidth), h = (int)Math.Round(e.ActualHeight);
        return e switch
        {
            TextBlock t => new Key(typeof(TextBlock), x, y, w, h, t.Text + "\u0001" + Ink(t.Foreground)),
            Path p => new Key(typeof(Path), x, y, w, h, (p.Data, Ink(p.Stroke), Ink(p.Fill))),
            Shape s => new Key(s.GetType(), x, y, w, h, (Ink(s.Stroke), Ink(s.Fill))),
            Image i => new Key(typeof(Image), x, y, w, h, i.Source),
            Border b when Draws(b.Background) || Draws(b.BorderBrush) && b.BorderThickness != default => new Key(typeof(Border), x, y, w, 0, (Ink(b.Background), Ink(b.BorderBrush))),
            Panel p when Draws(p.Background) => new Key(typeof(Panel), x, y, w, 0, Ink(p.Background)),
            Control or Decorator or Panel or ContentPresenter => null,
            _ when children == 0 => new Key(e.GetType(), x, y, w, h, new object()),
            _ => null,
        };
    }

    private static bool Draws(Brush? brush) => brush is not null && !(brush is SolidColorBrush { Color.A: 0 });

    private static object? Ink(Brush? brush) => brush is SolidColorBrush s ? s.Color : brush;
}
