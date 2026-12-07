using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Core.Services;

namespace Core.Views;

internal static class PageCascade
{
    public const int MaxCards = 14, MaxVisits = 4000;
    public const double StepMs = 30, FadeMs = 280;

    public static void Play(FrameworkElement page)
    {
        if (!Motion.Flourish || !PcClass.Effects || page.ActualHeight < 1 || page.TryFindResource("Card") is not Style card) return;
        var found = new List<(FrameworkElement Card, Point At)>();
        var queue = new Queue<DependencyObject>();
        queue.Enqueue(page);
        int visits = 0;
        while (queue.Count > 0 && visits++ < MaxVisits)
        {
            var node = queue.Dequeue();
            if (node is UIElement { Visibility: not Visibility.Visible }) continue;
            if (!ReferenceEquals(node, page) && node is FrameworkElement element && Uses(element, card))
            {
                if (Placed(element, page) is { } at) found.Add((element, at));
                continue;
            }
            int count = VisualTreeHelper.GetChildrenCount(node);
            for (int i = 0; i < count; i++) queue.Enqueue(VisualTreeHelper.GetChild(node, i));
        }
        var order = found.OrderBy(f => Math.Round(f.At.Y / 8)).ThenBy(f => f.At.X).Take(MaxCards).ToList();
        for (int i = 0; i < order.Count; i++) Enter(order[i].Card, i * StepMs);
    }

    public static bool Uses(FrameworkElement element, Style wanted)
    {
        for (var style = element.Style; style is not null; style = style.BasedOn)
            if (ReferenceEquals(style, wanted)) return true;
        return false;
    }

    private static Point? Placed(FrameworkElement element, FrameworkElement page)
    {
        if (element.ActualWidth < 1 || element.ActualHeight < 1) return null;
        try
        {
            var at = element.TransformToAncestor(page).Transform(new Point(0, 0));
            return at.Y > page.ActualHeight || at.Y + element.ActualHeight < 0 ? null : at;
        }
        catch (InvalidOperationException)
        {
            return null;
        }
    }

    private static void Enter(FrameworkElement card, double delayMs)
    {
        card.BeginAnimation(UIElement.OpacityProperty, Reveal.Keys(delayMs + FadeMs, Motion.Ease, (0, 0), (delayMs, 0), (delayMs + FadeMs, 1)));
        RenderStall.Guard(card, delayMs + FadeMs);
    }
}

internal static class ChartReveal
{
    public const double WipeMs = 560;

    public static void Once(FrameworkElement chart, bool upward = false) =>
        Reveal.Once(chart, () => chart.Clip = new RectangleGeometry(Rect.Empty), () => Play(chart, upward));

    private static void Play(FrameworkElement chart, bool upward)
    {
        var size = chart.RenderSize;
        if (size.Width < 1 || size.Height < 1 || !Motion.Flourish)
        {
            chart.Clip = null;
            return;
        }
        var from = upward ? new Rect(0, size.Height, size.Width, 0) : new Rect(0, 0, 0, size.Height);
        var clip = new RectangleGeometry(from);
        chart.Clip = clip;
        var grow = new RectAnimation(from, new Rect(size), TimeSpan.FromMilliseconds(WipeMs)) { EasingFunction = Motion.Smooth };
        grow.Completed += (_, _) => { if (ReferenceEquals(chart.Clip, clip)) chart.Clip = null; };
        clip.BeginAnimation(RectangleGeometry.RectProperty, grow);
    }
}

internal static class LivePulse
{
    public const double RingMs = 900, RingGapMs = 260, SweepMs = 900, Reach = 11;

    public static void Connected(FrameworkElement dot, FrameworkElement? sweep)
    {
        if (!Motion.Flourish || !dot.IsVisible) return;
        if (dot is System.Windows.Shapes.Shape { Fill: SolidColorBrush { Color: var color } })
            Add(dot, new RingsAdorner(dot, color));
        if (sweep is { IsVisible: true } && sweep.TryFindResource("Accent") is SolidColorBrush { Color: var accent } && !PcClass.Weak)
            Add(sweep, new SweepAdorner(sweep, accent));
    }

    private static void Add(FrameworkElement target, TimedAdorner adorner)
    {
        if (AdornerLayer.GetAdornerLayer(target) is not { } layer) return;
        layer.Add(adorner);
        void Remove()
        {
            target.Unloaded -= Gone;
            layer.Remove(adorner);
        }
        void Gone(object? _, RoutedEventArgs __) => Remove();
        target.Unloaded += Gone;
        adorner.Done += Remove;
    }

    private sealed class RingsAdorner(UIElement dot, Color color) : TimedAdorner(dot)
    {
        private readonly (AnimationClock Radius, AnimationClock Fade)[] _rings = new (AnimationClock, AnimationClock)[2];

        protected override void Start(Size size)
        {
            double r = Math.Min(size.Width, size.Height) / 2;
            for (int i = 0; i < _rings.Length; i++)
            {
                var begin = TimeSpan.FromMilliseconds(i * RingGapMs);
                var time = TimeSpan.FromMilliseconds(RingMs);
                var radius = Clock(new DoubleAnimation(r, r + Reach, time) { BeginTime = begin, EasingFunction = Motion.Ease });
                var fade = Clock(new DoubleAnimation(0.9, 0, time) { BeginTime = begin, EasingFunction = Motion.Ease });
                _rings[i] = (radius, fade);
            }
            _rings[^1].Fade.Completed += (_, _) => Finish();
        }

        protected override void Paint(DrawingContext dc, Size size)
        {
            var ink = new SolidColorBrush(color);
            ink.Freeze();
            var pen = new Pen(ink, 1.6);
            pen.Freeze();
            var center = new Point(size.Width / 2, size.Height / 2);
            foreach (var (radius, fade) in _rings)
            {
                dc.PushOpacity(0, fade);
                dc.DrawEllipse(null, pen, center, null, 0, radius, 0, radius);
                dc.Pop();
            }
        }
    }

    private sealed class SweepAdorner(UIElement target, Color accent) : TimedAdorner(target)
    {
        private const double BandShare = 0.35;
        private AnimationClock? _move;

        protected override void Start(Size size)
        {
            double band = Math.Max(40, size.Width * BandShare);
            _move = Clock(new DoubleAnimation(-band, size.Width, TimeSpan.FromMilliseconds(SweepMs)) { EasingFunction = Motion.Smooth });
            _move.Completed += (_, _) => Finish();
        }

        protected override void Paint(DrawingContext dc, Size size)
        {
            double band = Math.Max(40, size.Width * BandShare);
            var light = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 0) };
            var clear = accent;
            clear.A = 0;
            var lit = accent;
            lit.A = 46;
            light.GradientStops.Add(new GradientStop(clear, 0));
            light.GradientStops.Add(new GradientStop(lit, 0.5));
            light.GradientStops.Add(new GradientStop(clear, 1));
            light.Freeze();
            var at = new TranslateTransform();
            at.ApplyAnimationClock(TranslateTransform.XProperty, _move);
            dc.PushClip(new RectangleGeometry(new Rect(size)));
            dc.PushTransform(at);
            dc.DrawRectangle(light, null, new Rect(0, 0, band, size.Height));
            dc.Pop();
            dc.Pop();
        }
    }
}

internal abstract class TimedAdorner : Adorner
{
    private bool _started;

    public event Action? Done;

    protected TimedAdorner(UIElement target) : base(target) => IsHitTestVisible = false;

    protected static AnimationClock Clock(AnimationTimeline animation)
    {
        animation.FillBehavior = FillBehavior.HoldEnd;
        return animation.CreateClock();
    }

    protected void Finish() => Done?.Invoke();

    protected abstract void Start(Size size);

    protected abstract void Paint(DrawingContext dc, Size size);

    protected override void OnRender(DrawingContext dc)
    {
        var size = AdornedElement.RenderSize;
        if (!_started)
        {
            _started = true;
            Start(size);
        }
        Paint(dc, size);
    }
}

internal enum FigureTrend { Neutral, HigherBetter, LowerBetter }

internal static class ChangeWash
{
    public const double WashMs = 760, Inflate = 3;

    public static void Play(FrameworkElement target, string brush)
    {
        if (!Motion.Flourish || !target.IsVisible || AdornerLayer.GetAdornerLayer(target) is not { } layer) return;
        if (target.TryFindResource(brush) is not SolidColorBrush { Color: var color }) return;
        foreach (var old in layer.GetAdorners(target)?.OfType<WashAdorner>().ToList() ?? []) layer.Remove(old);
        var wash = new WashAdorner(target, color);
        layer.Add(wash);
        void Remove()
        {
            target.Unloaded -= Gone;
            layer.Remove(wash);
        }
        void Gone(object? _, RoutedEventArgs __) => Remove();
        target.Unloaded += Gone;
        wash.Done += Remove;
    }

    public static string? BrushFor(FigureTrend trend, Figure from, Figure to)
    {
        if (from.Lead == to.Lead) return null;
        if (trend == FigureTrend.Neutral) return "Accent";
        bool rose = to.Lead > from.Lead;
        return rose == (trend == FigureTrend.HigherBetter) ? "SageDeep" : "Danger";
    }

    private sealed class WashAdorner(UIElement target, Color color) : TimedAdorner(target)
    {
        private AnimationClock? _fade;

        protected override void Start(Size size)
        {
            _fade = Clock(Reveal.Keys(WashMs, null, (0, 0), (WashMs * 0.12, 1), (WashMs, 0)));
            _fade.Completed += (_, _) => Finish();
        }

        protected override void Paint(DrawingContext dc, Size size)
        {
            var tint = color;
            tint.A = 64;
            var fill = new SolidColorBrush(tint);
            fill.Freeze();
            var box = new Rect(size);
            box.Inflate(Inflate, Inflate * 0.5);
            dc.PushOpacity(0, _fade);
            dc.DrawRoundedRectangle(fill, null, box, 5, 5);
            dc.Pop();
        }
    }
}

internal static class SliderGrab
{
    public const double GlowMs = 140, Halo = 15, BubbleGap = 6;

    public static void Install()
    {
        EventManager.RegisterClassHandler(typeof(Slider), Thumb.DragStartedEvent, new DragStartedEventHandler((s, e) => Grab((Slider)s, e.OriginalSource as Thumb)));
        EventManager.RegisterClassHandler(typeof(Slider), Thumb.DragCompletedEvent, new DragCompletedEventHandler((s, _) => Let((Slider)s)));
    }

    private static readonly DependencyProperty GripProperty = DependencyProperty.RegisterAttached("Grip", typeof(GripAdorner), typeof(SliderGrab));

    private static void Grab(Slider slider, Thumb? thumb)
    {
        Let(slider);
        if (!Motion.Flourish || thumb is null || AdornerLayer.GetAdornerLayer(thumb) is not { } layer) return;
        if (slider.TryFindResource("Accent") is not SolidColorBrush { Color: var accent }) return;
        var grip = new GripAdorner(thumb, slider, accent, layer);
        layer.Add(grip);
        slider.SetValue(GripProperty, grip);
        slider.ValueChanged += grip.Changed;
        grip.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(GlowMs)) { FillBehavior = FillBehavior.Stop });
    }

    private static void Let(Slider slider)
    {
        if (slider.GetValue(GripProperty) is not GripAdorner grip) return;
        slider.ClearValue(GripProperty);
        slider.ValueChanged -= grip.Changed;
        grip.IsHitTestVisible = false;
        grip.Opacity = 0;
        var fade = new DoubleAnimation(1, 0, TimeSpan.FromMilliseconds(GlowMs * 1.5)) { FillBehavior = FillBehavior.Stop };
        fade.Completed += (_, _) => grip.Layer.Remove(grip);
        grip.BeginAnimation(UIElement.OpacityProperty, fade);
    }

    private static string Shown(Slider slider)
    {
        if (Core.Controls.SliderFace.GetText(slider) is { Length: > 0 } face) return face;
        double step = slider.SmallChange > 0 ? slider.SmallChange : slider.TickFrequency;
        int decimals = step is > 0 and < 1 ? Math.Clamp((int)Math.Ceiling(-Math.Log10(step)), 0, 3) : 0;
        return slider.Value.ToString("F" + decimals, CultureInfo.CurrentCulture);
    }

    private sealed class GripAdorner : Adorner
    {
        private readonly Slider _slider;
        private readonly Brush _halo, _bubble, _ink;

        public AdornerLayer Layer { get; }

        public GripAdorner(UIElement thumb, Slider slider, Color accent, AdornerLayer layer) : base(thumb)
        {
            IsHitTestVisible = false;
            _slider = slider;
            Layer = layer;
            var glow = accent;
            glow.A = 110;
            var clear = accent;
            clear.A = 0;
            var halo = new RadialGradientBrush(glow, clear);
            halo.Freeze();
            _halo = halo;
            _bubble = new SolidColorBrush(accent);
            _bubble.Freeze();
            _ink = slider.TryFindResource("OnAccent") as Brush ?? Brushes.White;
        }

        public void Changed(object? sender, RoutedPropertyChangedEventArgs<double> e) => InvalidateVisual();

        protected override void OnRender(DrawingContext dc)
        {
            var size = AdornedElement.RenderSize;
            var center = new Point(size.Width / 2, size.Height / 2);
            dc.DrawEllipse(_halo, null, center, Halo, Halo);
            var text = new FormattedText(Shown(_slider), CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
                new Typeface(_slider.FontFamily, FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal), 12, _ink, VisualTreeHelper.GetDpi(this).PixelsPerDip);
            double w = text.Width + 14, h = text.Height + 6;
            var box = new Rect(center.X - w / 2, -BubbleGap - h, w, h);
            dc.DrawRoundedRectangle(_bubble, null, box, h / 2, h / 2);
            dc.DrawText(text, new Point(box.X + 7, box.Y + 3));
        }
    }
}

internal static class CardPress
{
    public const double Squeeze = 0.97, MinHeight = 40, DownMs = 80, UpMs = 260;

    private static readonly IEasingFunction Spring = Motion.Frozen(new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.6 });

    private static readonly DependencyProperty PressedProperty = DependencyProperty.RegisterAttached("Pressed", typeof(ScaleTransform), typeof(CardPress));

    public static void Install()
    {
        EventManager.RegisterClassHandler(typeof(Border), UIElement.PreviewMouseLeftButtonDownEvent,
            new MouseButtonEventHandler((s, e) => { if (Pressable((Border)s, e.OriginalSource)) Down((Border)s); }));
        EventManager.RegisterClassHandler(typeof(Border), UIElement.PreviewMouseLeftButtonUpEvent, new MouseButtonEventHandler((s, _) => Up((Border)s)), handledEventsToo: true);
        EventManager.RegisterClassHandler(typeof(Border), UIElement.MouseLeaveEvent, new MouseEventHandler((s, _) => Up((Border)s)), handledEventsToo: true);
    }

    private static bool Pressable(Border card, object source)
    {
        if (!Motion.Enabled || card.Cursor != Cursors.Hand || card.ActualHeight < MinHeight || !card.IsEnabled) return false;
        if (card.RenderTransform is not { } now || now != Transform.Identity) return false;
        for (var d = source as DependencyObject; d is not null && !ReferenceEquals(d, card); d = d is Visual ? VisualTreeHelper.GetParent(d) : LogicalTreeHelper.GetParent(d))
            if (d is ButtonBase or TextBoxBase or Slider || d is Border { Cursor: var c } inner && c == Cursors.Hand && !ReferenceEquals(inner, card)) return false;
        return true;
    }

    private static void Down(Border card)
    {
        var scale = new ScaleTransform();
        card.RenderTransformOrigin = new Point(0.5, 0.5);
        card.RenderTransform = scale;
        card.SetValue(PressedProperty, scale);
        var squeeze = new DoubleAnimation(Squeeze, TimeSpan.FromMilliseconds(DownMs)) { EasingFunction = Motion.Ease, FillBehavior = FillBehavior.HoldEnd };
        scale.BeginAnimation(ScaleTransform.ScaleXProperty, squeeze);
        scale.BeginAnimation(ScaleTransform.ScaleYProperty, squeeze);
    }

    private static void Up(Border card)
    {
        if (card.GetValue(PressedProperty) is not ScaleTransform scale) return;
        card.ClearValue(PressedProperty);
        var back = new DoubleAnimation(1, TimeSpan.FromMilliseconds(UpMs)) { EasingFunction = Spring, FillBehavior = FillBehavior.Stop };
        back.Completed += (_, _) => { if (ReferenceEquals(card.RenderTransform, scale) && card.GetValue(PressedProperty) is null) card.RenderTransform = Transform.Identity; };
        scale.BeginAnimation(ScaleTransform.ScaleXProperty, back);
        scale.BeginAnimation(ScaleTransform.ScaleYProperty, back);
    }
}

internal static class Shimmer
{
    public const double BarHeight = 12, BarGap = 9, SweepMs = 1400;

    private static readonly double[] ShortBy = [0, 0.28, 0.12, 0.45, 0.2];

    public static FrameworkElement Bars(int count = 3)
    {
        var grid = new Grid { IsHitTestVisible = false, Margin = new Thickness(0, 2, 0, 10) };
        grid.ColumnDefinitions.Add(new ColumnDefinition());
        var sweep = new LinearGradientBrush { StartPoint = new Point(0, 0.5), EndPoint = new Point(1, 0.5) };
        var dull = Ui.Res<Brush>("TileRaised") is SolidColorBrush { Color: var d } ? d : Colors.DimGray;
        var bright = Ui.Res<Brush>("LineStrong") is SolidColorBrush { Color: var b } ? b : Colors.Gray;
        sweep.GradientStops.Add(new GradientStop(dull, 0.3));
        sweep.GradientStops.Add(new GradientStop(bright, 0.5));
        sweep.GradientStops.Add(new GradientStop(dull, 0.7));
        var move = new TranslateTransform();
        sweep.RelativeTransform = move;
        var stack = new StackPanel();
        for (int i = 0; i < count; i++)
        {
            var bar = new Border { Height = BarHeight, Background = sweep, CornerRadius = Theme.ThemeManager.Round(6), Margin = new Thickness(0, i == 0 ? 0 : BarGap, 0, 0) };
            var row = new Grid();
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1 - ShortBy[i % ShortBy.Length], GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(ShortBy[i % ShortBy.Length], GridUnitType.Star) });
            row.Children.Add(bar);
            stack.Children.Add(row);
        }
        grid.Children.Add(stack);
        grid.Loaded += (_, _) =>
        {
            if (!Motion.Flourish) return;
            move.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(-0.8, 0.8, TimeSpan.FromMilliseconds(SweepMs)) { RepeatBehavior = RepeatBehavior.Forever });
        };
        grid.Unloaded += (_, _) => move.BeginAnimation(TranslateTransform.XProperty, null);
        return grid;
    }
}
