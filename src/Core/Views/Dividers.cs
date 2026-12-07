using System.Windows;
using System.Windows.Media;
using Core.Theme;

namespace Core.Views;

internal static class Dividers
{
    public static Color? AccentOf(FrameworkElement element) => (element.TryFindResource("Accent") as SolidColorBrush)?.Color;

    public static void Draw(DrawingContext dc, double left, double right, double y, bool fromStart = false, Color? accent = null)
    {
        if (right - left < 40) return;
        double c = Center(y);
        var line = new LineGeometry(new Point(left, c), new Point(right, c));
        line.Freeze();
        dc.PushOpacityMask(Fade(fromStart));
        Stroke(dc, line, accent);
        dc.Pop();
    }

    private static readonly double[] HaloBands = [11, 9, 7, 5, 3];

    internal static double Center(double v) => Math.Floor(v) + Hairline.Width / 2;

    internal static void Stroke(DrawingContext dc, Geometry path, Color? accent, bool glow = true)
    {
        if (Pens(accent) is not var (halo, core)) return;
        if (glow) foreach (var pen in halo) dc.DrawGeometry(null, pen, path);
        dc.DrawGeometry(null, core, path);
    }

    private static (Pen[] Halo, Pen Core)? _pens;
    private static Color _pensAccent;
    private static double _pensScale;
    private static ThemeSpec? _pensSpec;

    private static (Pen[] Halo, Pen Core)? Pens(Color? wanted)
    {
        if ((wanted ?? GlobalAccent()) is not { } accent) return null;
        var spec = ThemeManager.Current;
        if (_pens is { } cached && _pensAccent == accent && _pensScale == Hairline.Scale && ReferenceEquals(_pensSpec, spec)) return cached;
        double glow = Math.Min(0.95, spec.GlowStrength * (spec.Dark ? 0.22 : 0.16)), line = spec.Dark ? 0.7 : 0.85;
        double layer = 1 - Math.Pow(1 - glow, 1.0 / HaloBands.Length);
        Color A(double alpha) => Color.FromArgb((byte)Math.Round(255 * alpha), accent.R, accent.G, accent.B);
        var halo = HaloBands.Select(width => Frozen(new Pen(new SolidColorBrush(A(layer)), width))).ToArray();
        var core = Frozen(new Pen(new SolidColorBrush(A(line)), Hairline.Width));
        (_pensAccent, _pensScale, _pensSpec) = (accent, Hairline.Scale, spec);
        _pens = (halo, core);
        return _pens;
    }

    private static Pen Frozen(Pen pen)
    {
        pen.StartLineCap = pen.EndLineCap = PenLineCap.Flat;
        pen.LineJoin = PenLineJoin.Round;
        pen.Freeze();
        return pen;
    }

    private static Color? GlobalAccent() => Ui.Res<Brush>("Accent") is SolidColorBrush { Color: var accent } ? accent : null;

    private static Brush? _fadeIn, _fadeOut;

    private static Brush Fade(bool fromStart)
    {
        if ((fromStart ? _fadeOut : _fadeIn) is { } made) return made;
        var fade = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 0) };
        if (fromStart)
        {
            fade.GradientStops.Add(new GradientStop(Colors.Transparent, 0));
            fade.GradientStops.Add(new GradientStop(Color.FromArgb(90, 0, 0, 0), 0.035));
            fade.GradientStops.Add(new GradientStop(Colors.Black, 0.1));
            fade.GradientStops.Add(new GradientStop(Colors.Black, 0.25));
            fade.GradientStops.Add(new GradientStop(Colors.Transparent, 1));
        }
        else
        {
            fade.GradientStops.Add(new GradientStop(Colors.Transparent, 0));
            fade.GradientStops.Add(new GradientStop(Colors.Black, 0.18));
            fade.GradientStops.Add(new GradientStop(Colors.Black, 0.82));
            fade.GradientStops.Add(new GradientStop(Colors.Transparent, 1));
        }
        fade.Freeze();
        if (fromStart) _fadeOut = fade;
        else _fadeIn = fade;
        return fade;
    }
}

internal sealed class DividerLine : FrameworkElement
{
    public DividerLine()
    {
        IsHitTestVisible = false;
        Height = 9;
    }

    public bool FromStart { get; set; }

    public double BrightFrom { get; set; }

    public double BrightTo { get; set; }

    public bool Solid { get; set; }

    protected override void OnRender(DrawingContext dc)
    {
        double width = ActualWidth, y = Math.Floor(ActualHeight / 2);
        if (Solid)
        {
            double mid = Dividers.Center(y);
            var whole = new GeometryGroup();
            whole.Children.Add(new LineGeometry(new Point(0, mid), new Point(width, mid)));
            whole.Children.Add(new LineGeometry(new Point(0, mid + 1), new Point(width, mid + 1)));
            whole.Freeze();
            Dividers.Stroke(dc, whole, Dividers.AccentOf(this), false);
            return;
        }
        if (BrightTo <= BrightFrom || width < 40)
        {
            Dividers.Draw(dc, 0, width, y, FromStart, Dividers.AccentOf(this));
            return;
        }
        double from = Math.Clamp(BrightFrom / width, 0, 1), to = Math.Clamp(BrightTo / width, from, 1);
        var mask = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 0) };
        mask.GradientStops.Add(new GradientStop(Color.FromArgb(40, 0, 0, 0), 0));
        mask.GradientStops.Add(new GradientStop(Colors.Black, from));
        mask.GradientStops.Add(new GradientStop(Colors.Black, to));
        mask.GradientStops.Add(new GradientStop(Color.FromArgb(40, 0, 0, 0), 1));
        mask.Freeze();
        double c = Dividers.Center(y);
        var line = new LineGeometry(new Point(0, c), new Point(width, c));
        line.Freeze();
        dc.PushOpacityMask(mask);
        Dividers.Stroke(dc, line, Dividers.AccentOf(this));
        dc.Pop();
    }
}
