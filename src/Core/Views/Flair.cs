using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Core.Services;

namespace Core.Views;

internal static class Flair
{
    public const double BurstMs = 620, ShakeMs = 380;

    public static void InstallButtons() =>
        EventManager.RegisterClassHandler(typeof(Button), ButtonBase.ClickEvent, new RoutedEventHandler((s, e) =>
        {
            if (ReferenceEquals(s, e.OriginalSource) && s is Button button && IsPrimary(button)) Burst(button, "PrimaryBg", sparks: true);
        }));

    private static bool IsPrimary(FrameworkElement element)
    {
        var primary = element.TryFindResource("PrimaryButton") as Style;
        for (var style = element.Style; style is not null; style = style.BasedOn)
            if (ReferenceEquals(style, primary)) return true;
        return false;
    }

    public static void Burst(FrameworkElement target, string brush, bool sparks)
    {
        if (!Motion.Flourish || !target.IsVisible || target.ActualWidth <= 0 || AdornerLayer.GetAdornerLayer(target) is not { } layer) return;
        if (target.TryFindResource(brush) is not SolidColorBrush { Color: var color }) return;
        var burst = new BurstAdorner(target, color, Radius(target), sparks && !PcClass.Weak);
        layer.Add(burst);
        void Remove()
        {
            target.Unloaded -= Gone;
            layer.Remove(burst);
        }
        void Gone(object? _, RoutedEventArgs __) => Remove();
        target.Unloaded += Gone;
        burst.Done += Remove;
    }

    public const double PourMs = 420, PourReach = 40, PourRecentMs = 1500;

    public static void Later(UIElement element, double ms, Action work)
    {
        if (!Motion.Flourish) return;
        var timer = new System.Windows.Threading.DispatcherTimer(System.Windows.Threading.DispatcherPriority.Background, element.Dispatcher) { Interval = TimeSpan.FromMilliseconds(ms) };
        timer.Tick += (_, _) =>
        {
            timer.Stop();
            if (element.IsVisible) work();
        };
        timer.Start();
    }

    public static void Pour(FrameworkElement content, Visual window, (Point At, long When)? pressed)
    {
        if (!Motion.Flourish)
        {
            content.Clip = null;
            return;
        }
        var hidden = new EllipseGeometry(new Point(-1e5, -1e5), 0, 0);
        content.Clip = hidden;
        content.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded, () =>
        {
            if (!ReferenceEquals(content.Clip, hidden)) return;
            var size = content.RenderSize;
            var origin = new Point(size.Width / 2, size.Height / 2);
            if (pressed is { } p && Environment.TickCount64 - p.When < PourRecentMs)
            {
                try { origin = window.TransformToDescendant(content)?.Transform(p.At) ?? origin; }
                catch (InvalidOperationException) { }
            }
            var box = new Rect(size);
            box.Inflate(PourReach, PourReach);
            double reach = 0;
            foreach (var corner in new[] { box.TopLeft, box.TopRight, box.BottomLeft, box.BottomRight })
                reach = Math.Max(reach, (corner - origin).Length);
            var circle = new EllipseGeometry(origin, 0, 0);
            content.Clip = circle;
            var grow = new DoubleAnimation(0, reach, TimeSpan.FromMilliseconds(PourMs)) { EasingFunction = Motion.Ease };
            grow.Completed += (_, _) => { if (ReferenceEquals(content.Clip, circle)) content.Clip = null; };
            circle.BeginAnimation(EllipseGeometry.RadiusXProperty, grow);
            circle.BeginAnimation(EllipseGeometry.RadiusYProperty, grow);
        });
    }

    public static void Fail(FrameworkElement target)
    {
        Burst(target, "Danger", sparks: false);
        Shake(target);
    }

    public static void Shake(FrameworkElement target)
    {
        if (!Motion.Flourish) return;
        var move = target.RenderTransform as TranslateTransform;
        if (move is null || move.IsFrozen)
        {
            if (target.RenderTransform is { } other && other != Transform.Identity) return;
            move = new TranslateTransform();
            target.RenderTransform = move;
        }
        var shake = new DoubleAnimationUsingKeyFrames { Duration = TimeSpan.FromMilliseconds(ShakeMs), FillBehavior = FillBehavior.Stop };
        double[] steps = [0, -7, 6, -4, 3, -1.5, 0];
        for (int i = 0; i < steps.Length; i++)
            shake.KeyFrames.Add(new EasingDoubleKeyFrame(move.X + steps[i], KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(ShakeMs * i / (steps.Length - 1))), Motion.Smooth));
        move.BeginAnimation(TranslateTransform.XProperty, shake);
    }

    public static void WatchError(FrameworkElement card, TextBlock error)
    {
        var text = System.ComponentModel.DependencyPropertyDescriptor.FromProperty(TextBlock.TextProperty, typeof(TextBlock));
        void Changed(object? _, EventArgs __)
        {
            if (!string.IsNullOrWhiteSpace(error.Text) && card.IsLoaded) Fail(card);
        }
        card.Loaded += (_, _) => text.AddValueChanged(error, Changed);
        card.Unloaded += (_, _) => text.RemoveValueChanged(error, Changed);
    }

    private static double Radius(FrameworkElement target)
    {
        var face = target is Control { Template: { } template } control && template.FindName("Bd", control) is Border bd ? bd : target as Border;
        double r = face?.CornerRadius.TopLeft ?? 0;
        return Math.Min(r, Math.Min(target.ActualWidth, target.ActualHeight) / 2);
    }

    private sealed class BurstAdorner : Adorner
    {
        private const int Sparks = 10;
        private const double Spread = 14, Travel = 22;

        private readonly Color _color;
        private readonly double _radius;
        private readonly bool _sparks;
        private AnimationClock? _ring, _ringRadius, _ringFade, _sparkFade, _sparkSize;
        private AnimationClock[] _sparkMoves = [];
        private Point[] _sparkStarts = [];

        public event Action? Done;

        public BurstAdorner(UIElement target, Color color, double radius, bool sparks) : base(target)
        {
            IsHitTestVisible = false;
            _color = color;
            _radius = radius;
            _sparks = sparks;
        }

        private static AnimationClock Clock(AnimationTimeline animation)
        {
            animation.FillBehavior = FillBehavior.HoldEnd;
            return animation.CreateClock();
        }

        private void Start(Size size)
        {
            var duration = TimeSpan.FromMilliseconds(BurstMs);
            var box = new Rect(size);
            var grown = box;
            grown.Inflate(Spread, Spread);
            _ring = Clock(new RectAnimation(box, grown, duration) { EasingFunction = Motion.Ease });
            _ringRadius = Clock(new DoubleAnimation(_radius, _radius + Spread, duration) { EasingFunction = Motion.Ease });
            _ringFade = Clock(new DoubleAnimation(0.85, 0, duration) { EasingFunction = Motion.Ease });
            _ring.Completed += (_, _) => Done?.Invoke();
            if (!_sparks) return;
            _sparkFade = Clock(Reveal.Keys(BurstMs, null, (0, 1), (BurstMs * 0.45, 0.9), (BurstMs, 0)));
            _sparkSize = Clock(new DoubleAnimation(2.4, 0.6, duration) { EasingFunction = Motion.Ease });
            var center = new Point(size.Width / 2, size.Height / 2);
            _sparkStarts = new Point[Sparks];
            _sparkMoves = new AnimationClock[Sparks];
            var random = new Random();
            for (int i = 0; i < Sparks; i++)
            {
                double angle = (i + random.NextDouble() * 0.6) / Sparks * Math.PI * 2;
                var direction = new Vector(Math.Cos(angle), Math.Sin(angle));
                double reach = Math.Min(size.Width / 2 / Math.Max(0.01, Math.Abs(direction.X)), size.Height / 2 / Math.Max(0.01, Math.Abs(direction.Y)));
                var edge = center + direction * reach;
                _sparkStarts[i] = edge;
                double travel = Travel * (0.6 + random.NextDouble() * 0.6);
                _sparkMoves[i] = Clock(new PointAnimation(edge, edge + direction * travel, duration) { EasingFunction = Motion.Ease });
            }
        }

        protected override void OnRender(DrawingContext dc)
        {
            var size = AdornedElement.RenderSize;
            if (_ring is null) Start(size);
            var ink = new SolidColorBrush(_color);
            ink.Freeze();
            var pen = new Pen(ink, 1.6);
            pen.Freeze();
            dc.PushOpacity(1, _ringFade);
            dc.DrawRoundedRectangle(null, pen, Rect.Empty, _ring, _radius, _ringRadius, _radius, _ringRadius);
            dc.Pop();
            if (_sparkFade is null) return;
            dc.PushOpacity(1, _sparkFade);
            for (int i = 0; i < _sparkMoves.Length; i++)
                dc.DrawEllipse(ink, null, _sparkStarts[i], _sparkMoves[i], 2.4, _sparkSize, 2.4, _sparkSize);
            dc.Pop();
        }
    }
}
