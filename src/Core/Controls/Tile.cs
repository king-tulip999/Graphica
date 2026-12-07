using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Core.Theme;

namespace Core.Controls;

public class Tile : Border
{
    public static Geometry Shape(Rect bounds, CornerRadius radius)
    {
        double r = Math.Min(radius.TopLeft, Math.Min(bounds.Width, bounds.Height) / 2);
        var g = new RectangleGeometry(bounds, r, r);
        g.Freeze();
        return g;
    }

    public static Geometry CardShape(Rect bounds, double radius) => Shape(bounds, ThemeManager.Round(radius));

    public static readonly DependencyProperty LiftedProperty = DependencyProperty.RegisterAttached("Lifted", typeof(bool), typeof(Tile),
        new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender | FrameworkPropertyMetadataOptions.AffectsArrange));

    public static bool GetLifted(DependencyObject d) => (bool)d.GetValue(LiftedProperty);

    public static void SetLifted(DependencyObject d, bool value) => d.SetValue(LiftedProperty, value);

    private bool Lifted => GetLifted(this);

    private bool ClipsToCard => Lifted && ClipToBounds && !ClipChild;

    protected override Geometry? GetLayoutClip(Size layoutSlotSize) => ClipsToCard ? null : base.GetLayoutClip(layoutSlotSize);

    protected override HitTestResult? HitTestCore(PointHitTestParameters hitTestParameters) =>
        Lifted && !new Rect(RenderSize).Contains(hitTestParameters.HitPoint) ? null : base.HitTestCore(hitTestParameters);

    private (double W, double H, double R, DrawingGroup Drawing)? _shadow;

    private void DrawShadow(DrawingContext dc)
    {
        double w = ActualWidth, h = ActualHeight;
        if (w <= 0 || h <= 0) return;
        double r = Math.Min(CornerRadius.TopLeft, Math.Min(w, h) / 2);
        if (_shadow is not { } cached || cached.W != w || cached.H != h || cached.R != r)
        {
            cached = (w, h, r, CardShadow.Build(w, h, r));
            _shadow = cached;
        }
        dc.DrawDrawing(cached.Drawing);
    }

    private void ClipToCard(UIElement child, Size size)
    {
        var b = BorderThickness;
        var offset = VisualTreeHelper.GetOffset(child);
        var inner = new Rect(b.Left - offset.X, b.Top - offset.Y, Math.Max(0, size.Width - b.Left - b.Right), Math.Max(0, size.Height - b.Top - b.Bottom));
        double r = Math.Max(0, Math.Min(CornerRadius.TopLeft, Math.Min(size.Width, size.Height) / 2) - Math.Max(b.Left, b.Top));
        if (child.Clip is RectangleGeometry old && old.Rect == inner && old.RadiusX == r) return;
        var clip = new RectangleGeometry(inner, r, r);
        clip.Freeze();
        child.Clip = clip;
    }

    protected override Size MeasureOverride(Size constraint)
    {
        var size = base.MeasureOverride(constraint);
        if (LayoutPadding() is not { } whole) return size;
        var padding = Padding;
        return new Size(
            Math.Max(0, size.Width + whole.Left + whole.Right - padding.Left - padding.Right),
            Math.Max(0, size.Height + whole.Top + whole.Bottom - padding.Top - padding.Bottom));
    }

    public bool ClipChild { get; set; }

    protected override Size ArrangeOverride(Size finalSize)
    {
        if (Child is not { } child || LayoutPadding() is not { } whole)
        {
            if (Child is { } only)
            {
                var b = BorderThickness;
                var p = Padding;
                ClipToInside(only, new Size(Math.Max(0, finalSize.Width - b.Left - b.Right - p.Left - p.Right), Math.Max(0, finalSize.Height - b.Top - b.Bottom - p.Top - p.Bottom)));
            }
            var arranged = base.ArrangeOverride(finalSize);
            if (ClipsToCard && Child is { } clipped) ClipToCard(clipped, finalSize);
            return arranged;
        }
        var dpi = VisualTreeHelper.GetDpi(this);
        var edge = Hairline.WholePixels(BorderThickness, dpi.DpiScaleX, dpi.DpiScaleY);
        double left = edge.Left + whole.Left, top = edge.Top + whole.Top;
        var inside = new Rect(left, top,
            Math.Max(0, finalSize.Width - left - edge.Right - whole.Right),
            Math.Max(0, finalSize.Height - top - edge.Bottom - whole.Bottom));
        ClipToInside(child, inside.Size);
        child.Arrange(inside);
        if (ClipsToCard) ClipToCard(child, finalSize);
        return finalSize;
    }

    private void ClipToInside(UIElement child, Size size)
    {
        if (!ClipChild) return;
        double r = Math.Max(0, CornerRadius.TopLeft - Math.Max(BorderThickness.Left + Padding.Left, BorderThickness.Top + Padding.Top));
        if (child.Clip is { } old && old.Bounds.Size == size && _clipRadius == r) return;
        _clipRadius = r;
        var clip = new RectangleGeometry(new Rect(size), r, r);
        clip.Freeze();
        child.Clip = clip;
    }

    private double _clipRadius = -1;

    private Thickness? LayoutPadding()
    {
        if (!UseLayoutRounding) return null;
        var padding = Padding;
        var dpi = VisualTreeHelper.GetDpi(this);
        var whole = Hairline.WholePixels(padding, dpi.DpiScaleX, dpi.DpiScaleY);
        return whole == padding ? null : whole;
    }

    protected override void OnRender(DrawingContext dc)
    {
        if (Lifted && !AppIdentity.IsVelocita) DrawShadow(dc);
        if (IsSquareWithEdge) DrawSquare(dc);
        else if (EvenEdge && BorderBrush is not null) DrawRounded(dc);
        else base.OnRender(dc);
    }

    public bool EvenEdge { get; set; }

    public const double HoverMix = 0.5, HoverInMs = 160, HoverOutMs = 260;

    private static Tile? _hovered;
    private SolidColorBrush? _hoverEdge;

    private bool IsCard => Style is { } style && ReferenceEquals(style, TryFindResource("Card"));

    protected override void OnMouseEnter(System.Windows.Input.MouseEventArgs e)
    {
        base.OnMouseEnter(e);
        if (IsCard) Hover(this);
    }

    protected override void OnMouseLeave(System.Windows.Input.MouseEventArgs e)
    {
        base.OnMouseLeave(e);
        if (!ReferenceEquals(_hovered, this)) return;
        Tile? outer = null;
        for (var d = VisualTreeHelper.GetParent(this); d is not null && outer is null; d = VisualTreeHelper.GetParent(d))
            if (d is Tile { IsMouseOver: true } t && t.IsCard) outer = t;
        Hover(outer);
    }

    private static void Hover(Tile? tile)
    {
        if (ReferenceEquals(_hovered, tile)) return;
        _hovered?.Glow(false);
        _hovered = tile;
        tile?.Glow(true);
    }

    private void Glow(bool on)
    {
        if (!Views.Motion.Enabled) return;
        if (on)
        {
            if (_hoverEdge is null && DependencyPropertyHelper.GetValueSource(this, BorderBrushProperty).BaseValueSource == BaseValueSource.Local) return;
            if (TryFindResource("CardEdge") is not SolidColorBrush { Color: var edge } || TryFindResource("Accent") is not SolidColorBrush { Color: var accent }) return;
            bool dashed = _dashHover is not null || (BorderBrush is DrawingBrush && BorderBrush == TryFindResource("DashEdge"));
            if (dashed && TryFindResource("DashInk") is SolidColorBrush { Color: var ls }) edge = ls;
            var from = _hoverEdge?.Color ?? edge;
            _hoverEdge ??= new SolidColorBrush(edge);
            Brush shown = dashed ? _dashHover ??= Dashes(_hoverEdge) : _hoverEdge;
            if (!ReferenceEquals(BorderBrush, shown)) BorderBrush = shown;
            Fade(from, ThemeManager.Mix(edge, accent, HoverMix), HoverInMs, null);
        }
        else if (_hoverEdge is { } brush)
        {
            var edge = _dashHover is not null && TryFindResource("DashInk") is SolidColorBrush { Color: var ls } ? ls : TryFindResource("CardEdge") is SolidColorBrush { Color: var c } ? c : brush.Color;
            Fade(brush.Color, edge, HoverOutMs, () =>
            {
                if (ReferenceEquals(_hovered, this) || !ReferenceEquals(_hoverEdge, brush)) return;
                _hoverEdge = null;
                if (ReferenceEquals(BorderBrush, brush) || ReferenceEquals(BorderBrush, _dashHover)) ClearValue(BorderBrushProperty);
                _dashHover = null;
            });
        }
    }

    private DrawingBrush? _dashHover;

    private static DrawingBrush Dashes(Brush ink) => new(new DrawingGroup
    {
        Children =
        {
            new GeometryDrawing(Brushes.Transparent, null, Geometry.Parse("M0,0 H8 V8 H0 Z")),
            new GeometryDrawing(ink, null, Geometry.Parse("M0,0 H4 V4 H0 Z M4,4 H8 V8 H4 Z")),
        },
    })
    {
        TileMode = TileMode.Tile, Viewport = new Rect(0, 0, 8, 8), ViewportUnits = BrushMappingMode.Absolute,
        Viewbox = new Rect(0, 0, 8, 8), ViewboxUnits = BrushMappingMode.Absolute,
    };

    private void Fade(Color from, Color to, double ms, Action? done)
    {
        var brush = _hoverEdge!;
        brush.Color = to;
        var anim = new System.Windows.Media.Animation.ColorAnimation(from, to, TimeSpan.FromMilliseconds(ms))
        {
            EasingFunction = Views.Motion.Ease,
            FillBehavior = System.Windows.Media.Animation.FillBehavior.Stop,
        };
        if (done is not null) anim.Completed += (_, _) => done();
        brush.BeginAnimation(SolidColorBrush.ColorProperty, anim);
    }

    private (double W, double H, double R, Thickness Edge, Geometry Ring, Geometry Fill)? _rounded;

    private void DrawRounded(DrawingContext dc)
    {
        double w = ActualWidth, h = ActualHeight;
        if (w <= 0 || h <= 0) return;
        var e = DeviceEdge(BorderThickness);
        double r = Math.Min(CornerRadius.TopLeft, Math.Min(w, h) / 2);
        if (_rounded is not { } cached || cached.W != w || cached.H != h || cached.R != r || cached.Edge != e)
        {
            var inner = new Rect(e.Left, e.Top, Math.Max(0, w - e.Left - e.Right), Math.Max(0, h - e.Top - e.Bottom));
            var fill = new RectangleGeometry(inner, Math.Max(0, r - e.Left), Math.Max(0, r - e.Top));
            var ring = new GeometryGroup { FillRule = FillRule.EvenOdd, Children = { new RectangleGeometry(new Rect(0, 0, w, h), r, r), fill } };
            fill.Freeze();
            ring.Freeze();
            cached = (w, h, r, e, ring, fill);
            _rounded = cached;
        }
        dc.PushGuidelineSet(new GuidelineSet(new[] { 0, e.Left, w - e.Right, w }, new[] { 0, e.Top, h - e.Bottom, h }));
        if (Background is { } background) dc.DrawGeometry(background, null, cached.Fill);
        dc.DrawGeometry(BorderBrush, null, cached.Ring);
        dc.Pop();
    }

    private bool IsSquareWithEdge
    {
        get
        {
            var r = CornerRadius;
            var e = BorderThickness;
            return r.TopLeft == 0 && r.TopRight == 0 && r.BottomLeft == 0 && r.BottomRight == 0 && BorderBrush is not null
                && (e.Left > 0 || e.Top > 0 || e.Right > 0 || e.Bottom > 0);
        }
    }

    private sealed class Outline
    {
        public required (double W, double H, Thickness Edge) Key { get; init; }
        public Geometry? Ring { get; init; }
        public required Geometry Fill { get; init; }
    }

    private Outline? _outline;

    private void DrawSquare(DrawingContext dc)
    {
        double w = ActualWidth, h = ActualHeight;
        if (w <= 0 || h <= 0) return;
        var e = EdgeShows ? DeviceEdge(BorderThickness) : default;
        var key = (w, h, e);
        if (_outline is null || !_outline.Key.Equals(key))
            _outline = BuildOutline(key);
        dc.PushGuidelineSet(new GuidelineSet(new[] { 0, e.Left, w - e.Right, w }, new[] { 0, e.Top, h - e.Bottom, h }));
        if (_outline.Ring is { } ring && BorderBrush is { } border)
            dc.DrawGeometry(border, null, ring);
        if (Background is { } background)
            dc.DrawGeometry(background, null, _outline.Fill);
        dc.Pop();
    }

    private bool _awaitingSource;

    private Thickness DeviceEdge(Thickness edge)
    {
        if (PresentationSource.FromVisual(this) is not { RootVisual: { } root, CompositionTarget: { } target })
        {
            if (!_awaitingSource)
            {
                _awaitingSource = true;
                PresentationSource.AddSourceChangedHandler(this, OnSourceChanged);
            }
            return edge;
        }
        var toRoot = Matrix.Identity;
        DependencyObject? at = this;
        while (at is Visual v && !ReferenceEquals(v, root))
        {
            var t = v is FrameworkElement fe ? fe.LayoutTransform : VisualTreeHelper.GetTransform(v);
            if (t is not null && !t.Value.IsIdentity) toRoot.Append(t.Value);
            at = VisualTreeHelper.GetParent(v);
        }
        if (!ReferenceEquals(at, root)) return edge;
        var unit = new Vector(toRoot.M11 + toRoot.M21, toRoot.M12 + toRoot.M22);
        var device = Services.ScreenshotRunner.DrawsAt96 ? Matrix.Identity : target.TransformToDevice;
        double sx = Math.Abs(unit.X) * device.M11, sy = Math.Abs(unit.Y) * device.M22;
        if (sx < 0.01 || sy < 0.01) return edge;
        return Hairline.Edge(edge, sx, sy);
    }

    private bool EdgeShows => BorderBrush is { } brush && !(brush is SolidColorBrush { Color.A: 0 } || brush.Opacity <= 0);

    private void OnSourceChanged(object sender, SourceChangedEventArgs e)
    {
        if (e.NewSource is null) return;
        PresentationSource.RemoveSourceChangedHandler(this, OnSourceChanged);
        _awaitingSource = false;
        InvalidateVisual();
    }

    protected override void OnDpiChanged(DpiScale oldDpi, DpiScale newDpi)
    {
        base.OnDpiChanged(oldDpi, newDpi);
        InvalidateVisual();
    }

    private static Outline BuildOutline((double W, double H, Thickness Edge) key)
    {
        var e = key.Edge;
        var outer = new Rect(0, 0, key.W, key.H);
        var inner = new Rect(e.Left, e.Top, Math.Max(0, key.W - e.Left - e.Right), Math.Max(0, key.H - e.Top - e.Bottom));
        var fill = new RectangleGeometry(inner);
        fill.Freeze();
        Geometry? ring = null;
        if (e.Left > 0 || e.Top > 0 || e.Right > 0 || e.Bottom > 0)
        {
            var stream = new StreamGeometry { FillRule = FillRule.EvenOdd };
            using (var ctx = stream.Open())
            {
                foreach (var box in new[] { outer, inner })
                {
                    ctx.BeginFigure(box.TopLeft, true, true);
                    ctx.PolyLineTo(new[] { box.TopRight, box.BottomRight, box.BottomLeft }, false, false);
                }
            }
            stream.Freeze();
            ring = stream;
        }
        return new Outline { Key = key, Ring = ring, Fill = fill };
    }
}
