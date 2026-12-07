using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Media;
using Core.Theme;

namespace Core.Controls;

public sealed class WordmarkText : FrameworkElement
{
    public const double Tracking = 0.24, InkScale = 0.8;

    public static readonly DependencyProperty InkHeightProperty = DependencyProperty.Register(
        nameof(InkHeight), typeof(double), typeof(WordmarkText), new FrameworkPropertyMetadata(24.0, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender, Reshape));

    public static readonly DependencyProperty LeadForegroundProperty = DependencyProperty.Register(
        nameof(LeadForeground), typeof(Brush), typeof(WordmarkText), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender, Reshape));

    public static readonly DependencyProperty LeadScaleProperty = DependencyProperty.Register(
        nameof(LeadScale), typeof(double), typeof(WordmarkText), new FrameworkPropertyMetadata(1.0, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender, Reshape));

    public double LeadScale
    {
        get => (double)GetValue(LeadScaleProperty);
        set => SetValue(LeadScaleProperty, value);
    }

    public Brush? LeadForeground
    {
        get => (Brush?)GetValue(LeadForegroundProperty);
        set => SetValue(LeadForegroundProperty, value);
    }

    public static readonly DependencyProperty ForegroundProperty = DependencyProperty.Register(
        nameof(Foreground), typeof(Brush), typeof(WordmarkText), new FrameworkPropertyMetadata(Brushes.White, FrameworkPropertyMetadataOptions.AffectsRender, Reshape));

    public static readonly DependencyProperty SkipLeadProperty = DependencyProperty.Register(
        nameof(SkipLead), typeof(bool), typeof(WordmarkText), new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender, Reshape));

    public static readonly DependencyProperty TextProperty = DependencyProperty.Register(
        nameof(Text), typeof(string), typeof(WordmarkText), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender, Reshape));

    public string? Text
    {
        get => (string?)GetValue(TextProperty);
        set => SetValue(TextProperty, value);
    }

    public bool SkipLead
    {
        get => (bool)GetValue(SkipLeadProperty);
        set => SetValue(SkipLeadProperty, value);
    }

    public double InkHeight
    {
        get => (double)GetValue(InkHeightProperty);
        set => SetValue(InkHeightProperty, value);
    }

    public Brush Foreground
    {
        get => (Brush)GetValue(ForegroundProperty);
        set => SetValue(ForegroundProperty, value);
    }

    private FormattedText[]? _letters;
    private Point[] _origins = [];
    private double _width;

    public WordmarkText() => AutomationProperties.SetName(this, Brand.Name);

    private static void Reshape(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var mark = (WordmarkText)d;
        mark._letters = null;
        mark._ink = null;
    }

    public const double RingMs = 2000, RingGapMs = 450, RingBand = 0.22, SecondRing = 0.6;

    private static readonly System.Windows.Media.Animation.IEasingFunction Spread = Views.Motion.Frozen(new System.Windows.Media.Animation.SineEase { EasingMode = System.Windows.Media.Animation.EasingMode.EaseOut });

    private Geometry? _ink;
    private Brush[] _rings = [];

    public void Glow(Color light, double delayMs = 0)
    {
        if (!Views.Motion.Flourish || ActualWidth <= 0) return;
        var middle = new Point(ActualWidth / 2, InkHeight / 2);
        double reach = Math.Sqrt(middle.X * middle.X + middle.Y * middle.Y) * (1 + RingBand) + 2;
        var rings = new Brush[] { Ring(light, middle, reach, delayMs), Ring(light with { A = (byte)(light.A * SecondRing) }, middle, reach, delayMs + RingGapMs) };
        _rings = rings;
        InvalidateVisual();
    }

    private Brush Ring(Color light, Point middle, double reach, double delayMs)
    {
        var clear = light with { A = 0 };
        var inner = new GradientStop(clear, -1 - RingBand);
        var crest = new GradientStop(light, -1);
        var outer = new GradientStop(clear, -1 + RingBand);
        var ring = new RadialGradientBrush
        {
            MappingMode = BrushMappingMode.Absolute,
            Center = middle,
            GradientOrigin = middle,
            RadiusX = reach,
            RadiusY = reach,
            GradientStops = { inner, crest, outer },
        };
        var duration = TimeSpan.FromMilliseconds(RingMs);
        var begin = TimeSpan.FromMilliseconds(delayMs);
        System.Windows.Media.Animation.DoubleAnimation Travel(double from) =>
            new(from, from + 1 + RingBand, duration) { BeginTime = begin, EasingFunction = Spread, FillBehavior = System.Windows.Media.Animation.FillBehavior.HoldEnd };
        var lead = Travel(0);
        lead.Completed += (_, _) =>
        {
            if (!ReferenceEquals(_rings.LastOrDefault(), ring)) return;
            _rings = [];
            InvalidateVisual();
        };
        inner.BeginAnimation(GradientStop.OffsetProperty, Travel(-RingBand));
        crest.BeginAnimation(GradientStop.OffsetProperty, lead);
        outer.BeginAnimation(GradientStop.OffsetProperty, Travel(RingBand));
        return ring;
    }

    protected override void OnDpiChanged(DpiScale oldDpi, DpiScale newDpi)
    {
        _letters = null;
        _ink = null;
        InvalidateMeasure();
        InvalidateVisual();
    }

    private void Shape()
    {
        if (_letters is not null) return;
        double dip = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        var probe = Formatted(Brand.Wordmark, Brand.WordmarkBody, 100, Brushes.Black, dip);
        bool lead = !SkipLead;
        string word = Text ?? (SkipLead ? Brand.Wordmark[1..] : Brand.Wordmark);
        double size = 100 * InkHeight * InkScale / probe.Extent, k = size / 100;
        double inkTop = (probe.Height + probe.OverhangAfter - probe.Extent) * k;
        double top = Snap((InkHeight - probe.Extent * k) / 2 - inkTop, dip);
        double gap = Tracking * size, x = 0;
        _letters = new FormattedText[word.Length];
        _origins = new Point[word.Length];
        for (int i = 0; i < word.Length; i++)
        {
            bool leads = lead && (i == 0 || Text is not null && word[i - 1] == ' ');
            double letterSize = leads ? size * LeadScale : size;
            var letter = Formatted(word[i].ToString(), leads ? Brand.WordmarkLead : Brand.WordmarkBody, letterSize, leads && LeadForeground is { } leadInk ? leadInk : Foreground, dip);
            _letters[i] = letter;
            _origins[i] = new Point(Snap(x, dip), Snap(top - letter.Baseline * (1 - size / letterSize), dip));
            x += letter.WidthIncludingTrailingWhitespace + (i < word.Length - 1 ? gap : 0);
        }
        _width = Math.Ceiling(x);
    }

    private static double Snap(double value, double dip) => Math.Round(value * dip) / dip;

    private static FormattedText Formatted(string text, Typeface typeface, double size, Brush brush, double dip) =>
        new(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, typeface, size, brush, dip);

    protected override Size MeasureOverride(Size available)
    {
        Shape();
        return new Size(_width, InkHeight);
    }

    protected override void OnRender(DrawingContext dc)
    {
        Shape();
        for (int i = 0; i < _letters!.Length; i++) dc.DrawText(_letters[i], _origins[i]);
        if (_rings.Length == 0) return;
        if (_ink is null)
        {
            var ink = new GeometryGroup();
            for (int i = 0; i < _letters.Length; i++) ink.Children.Add(_letters[i].BuildGeometry(_origins[i]));
            ink.Freeze();
            _ink = ink;
        }
        foreach (var ring in _rings) dc.DrawGeometry(ring, null, _ink);
    }
}
