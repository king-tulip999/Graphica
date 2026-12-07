using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace Core.Views;

internal static partial class TerminalFx
{
    public static readonly DependencyProperty TypesProperty =
        DependencyProperty.RegisterAttached("Types", typeof(bool), typeof(TerminalFx), new PropertyMetadata(false));

    private const double TypeCharsPerMs = 0.09, FlashMs = 160, DialogMs = 210;
    private static readonly List<Func<double, bool>> Jobs = new();
    private static bool _hooked;

    public static void SetTypes(DependencyObject d, bool on) => d.SetValue(TypesProperty, on);

    public static void Install()
    {
        EventManager.RegisterClassHandler(typeof(TextBlock), FrameworkElement.LoadedEvent, new RoutedEventHandler(OnTextLoaded));
        EventManager.RegisterClassHandler(typeof(TextBlock), FrameworkElement.SizeChangedEvent, new SizeChangedEventHandler(OnTextSized));
        EventManager.RegisterClassHandler(typeof(ButtonBase), ButtonBase.ClickEvent, new RoutedEventHandler(OnClick));
        EventManager.RegisterClassHandler(typeof(TextBox), UIElement.GotKeyboardFocusEvent, new KeyboardFocusChangedEventHandler(OnFocus));
        EventManager.RegisterClassHandler(typeof(TextBox), UIElement.LostKeyboardFocusEvent, new KeyboardFocusChangedEventHandler(OnBlur));
    }

    private static void Run(Func<double, bool> step)
    {
        long start = Environment.TickCount64;
        Jobs.Add(ms => step(ms - start));
        if (_hooked) return;
        _hooked = true;
        CompositionTarget.Rendering += Frame;
    }

    private static void Frame(object? sender, EventArgs e)
    {
        long now = Environment.TickCount64;
        for (int i = Jobs.Count - 1; i >= 0; i--)
            if (!Jobs[i](now)) Jobs.RemoveAt(i);
        if (Jobs.Count > 0) return;
        CompositionTarget.Rendering -= Frame;
        _hooked = false;
    }

    private static void OnTextLoaded(object sender, RoutedEventArgs e)
    {
        if (sender is not TextBlock tb) return;
        if (!(bool)tb.GetValue(TypesProperty) && IsHeading(tb)) Prompt(tb);
        if ((bool)tb.GetValue(TypesProperty)) Type(tb);
    }

    public static void PageShown(FrameworkElement page)
    {
        long now = Environment.TickCount64;
        _pageShownAt = now;
        if (PageTexts.TryGetValue(page, out var memory) && memory.FirstShown == 0) memory.FirstShown = now;
        Scan(page);
    }

    public static void Scan(DependencyObject root)
    {
        if (!Motion.Flourish) return;
        root.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded, () => ScanNow(root));
    }

    private static void ScanNow(DependencyObject root)
    {
        var stack = new Stack<DependencyObject>();
        stack.Push(root);
        while (stack.Count > 0)
        {
            var d = stack.Pop();
            if (d is TextBox) continue;
            if (d is TextBlock tb)
            {
                Watch(tb);
                continue;
            }
            for (int n = VisualTreeHelper.GetChildrenCount(d) - 1; n >= 0; n--) stack.Push(VisualTreeHelper.GetChild(d, n));
        }
    }

    private const long SameBurstMs = 300, ChangeQuietMs = 1200;
    private static long _pageShownAt;

    private sealed class PageMemory
    {
        public readonly Dictionary<string, long> Texts = new();
        public long FirstShown;
    }

    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<FrameworkElement, PageMemory> PageTexts = new();

    public static void TrackPage(FrameworkElement page) => PageTexts.GetOrCreateValue(page);

    private static readonly DependencyProperty FirstDoneProperty =
        DependencyProperty.RegisterAttached("FirstDone", typeof(bool), typeof(TerminalFx), new PropertyMetadata(false));

    private static PageMemory? MemoryOf(DependencyObject element, out FrameworkElement? page)
    {
        page = null;
        for (DependencyObject? p = element; p is not null; p = VisualTreeHelper.GetParent(p))
            if (p is FrameworkElement found && PageTexts.TryGetValue(found, out var memory))
            {
                page = found;
                return memory;
            }
        return null;
    }

    private static bool StillMoving(DependencyObject element, FrameworkElement? page)
    {
        for (DependencyObject? p = element; p is not null; p = VisualTreeHelper.GetParent(p))
        {
            if (p is UIElement ui && ui.HasAnimatedProperties && ui.Opacity < 1) return true;
            if (ReferenceEquals(p, page)) return page.Opacity < 1;
        }
        return false;
    }

    private static bool AlreadyDecoded(DependencyObject element, string key) =>
        MemoryOf(element, out _) is { } memory && memory.Texts.TryGetValue(key, out long at) && Environment.TickCount64 - at >= SameBurstMs;

    public static void FirstShow(UIElement element, string key, Action decode, Action? skipped = null)
    {
        if (!Motion.Flourish || (bool)element.GetValue(FirstDoneProperty))
        {
            skipped?.Invoke();
            return;
        }
        element.SetValue(FirstDoneProperty, true);
        void Try()
        {
            if (!element.IsVisible)
            {
                void Shown(object sender, DependencyPropertyChangedEventArgs e)
                {
                    if (!element.IsVisible) return;
                    element.IsVisibleChanged -= Shown;
                    Motion.AfterPageSettles(element.Dispatcher, Try);
                }
                element.IsVisibleChanged += Shown;
                return;
            }
            var memory = MemoryOf(element, out var page);
            if (element is FrameworkElement { IsLoaded: false } fe)
            {
                void Loaded(object s, RoutedEventArgs a)
                {
                    fe.Loaded -= Loaded;
                    Motion.AfterPageSettles(fe.Dispatcher, Try);
                }
                fe.Loaded += Loaded;
                return;
            }
            if ((page is not null && memory!.FirstShown == 0) || StillMoving(element, page))
            {
                var wait = new System.Windows.Threading.DispatcherTimer(System.Windows.Threading.DispatcherPriority.Background, element.Dispatcher) { Interval = TimeSpan.FromMilliseconds(40) };
                wait.Tick += (_, _) => { wait.Stop(); Try(); };
                wait.Start();
                return;
            }
            long now = Environment.TickCount64;
            bool decodes = true;
            if (memory is not null)
            {
                if (memory.Texts.TryGetValue(key, out long at)) decodes = now - at < SameBurstMs;
                else memory.Texts[key] = now;
            }
            if (decodes) decode();
            else skipped?.Invoke();
        }
        Motion.AfterPageSettles(element.Dispatcher, Try);
    }

    public static bool ChangeShows(UIElement element) =>
        Motion.Flourish && element.IsVisible && (bool)element.GetValue(FirstDoneProperty)
        && Environment.TickCount64 - _pageShownAt > ChangeQuietMs;

    private const double DrawnMs = 460;
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Visual, StrongBox<long>> DrawnStart = new();

    public static string Drawn(Visual owner, string text)
    {
        if (!Motion.Flourish || !text.Any(char.IsDigit) || owner is not UIElement element) return text;
        long now = Environment.TickCount64;
        if (!DrawnStart.TryGetValue(owner, out var start))
        {
            if (AlreadyDecoded(owner, "drawn:" + owner.GetType().Name))
            {
                DrawnStart.Add(owner, new StrongBox<long>(long.MinValue / 2));
                return text;
            }
            start = new StrongBox<long>(0);
            DrawnStart.Add(owner, start);
            var box = start;
            FirstShow(element, "drawn:" + owner.GetType().Name, () =>
            {
                box.Value = Environment.TickCount64;
                Run(ms =>
                {
                    element.InvalidateVisual();
                    return ms < DrawnMs + 40;
                });
            }, () =>
            {
                box.Value = long.MinValue / 2;
                element.InvalidateVisual();
            });
        }
        if (start.Value == 0) return Digits(text, 0, 0);
        double t = (now - start.Value) / DrawnMs;
        return t >= 1 ? text : Digits(text, (int)(Math.Max(0, t) * text.Length), (int)((now - start.Value) / 45));
    }

    public static string DecodingSince(string text, long from)
    {
        long now = Environment.TickCount64;
        if (from <= 0 || from > now || !text.Any(char.IsDigit)) return text;
        long age = now - from;
        if (age >= DrawnMs) return text;
        return Digits(text, (int)(Math.Max(0, age / DrawnMs) * text.Length), (int)(age / 45));
    }

    public static void Frames(Action draw) => Run(ms =>
    {
        draw();
        return ms < DrawnMs + 40;
    });

    public static bool DrawnActive(Visual owner) =>
        DrawnStart.TryGetValue(owner, out var start) && (start.Value == 0 || Environment.TickCount64 - start.Value < DrawnMs + 120);

    public static bool HasDigit(string text) => text.Length <= 400 && text.Any(char.IsDigit);

    private static void OnTextSized(object sender, SizeChangedEventArgs e)
    {
        if (sender is not TextBlock tb || (bool)tb.GetValue(WatchedProperty) || !Motion.Flourish) return;
        if (tb.IsLoaded)
        {
            Watch(tb);
            return;
        }
        void Loaded(object s, RoutedEventArgs a)
        {
            tb.Loaded -= Loaded;
            Watch(tb);
        }
        tb.Loaded += Loaded;
    }

    private static void Watch(TextBlock tb)
    {
        if ((bool)tb.GetValue(WatchedProperty) || !tb.IsLoaded || tb is FigureText) return;
        tb.SetValue(WatchedProperty, true);
        tb.SetValue(RealProperty, tb.Text);
        TextWatch.AddValueChanged(tb, OnTextChanged);
        tb.Unloaded += Unwatch;
        if (!(bool)tb.GetValue(FirstDoneProperty) && HasDigit(tb.Text))
            FirstShow(tb, tb.Text, () => { if (!(bool)tb.GetValue(ActiveProperty)) Later(tb, Stagger(), 420); });
    }

    private static readonly DependencyProperty WatchedProperty =
        DependencyProperty.RegisterAttached("Watched", typeof(bool), typeof(TerminalFx), new PropertyMetadata(false));

    private static readonly System.ComponentModel.DependencyPropertyDescriptor TextWatch =
        System.ComponentModel.DependencyPropertyDescriptor.FromProperty(TextBlock.TextProperty, typeof(TextBlock));

    private static void Unwatch(object sender, RoutedEventArgs e)
    {
        if (sender is not TextBlock tb) return;
        tb.Unloaded -= Unwatch;
        TextWatch.RemoveValueChanged(tb, OnTextChanged);
        tb.ClearValue(WatchedProperty);
    }

    private static readonly DependencyProperty RealProperty =
        DependencyProperty.RegisterAttached("Real", typeof(string), typeof(TerminalFx), new PropertyMetadata(null));

    private static void OnTextChanged(object? sender, EventArgs e)
    {
        if (sender is not TextBlock tb || !tb.IsLoaded || (bool)tb.GetValue(ActiveProperty)) return;
        if ((string?)tb.GetValue(RealProperty) == tb.Text) return;
        tb.SetValue(RealProperty, tb.Text);
        if (!HasDigit(tb.Text)) return;
        if (!(bool)tb.GetValue(FirstDoneProperty))
        {
            FirstShow(tb, tb.Text, () => { if (!(bool)tb.GetValue(ActiveProperty)) Later(tb, Stagger(), 420); });
            return;
        }
        if (ChangeShows(tb)) Later(tb, 0, 420);
    }

    private static long _burstAt;
    private static int _burstCount;

    private static double Stagger()
    {
        long now = Environment.TickCount64;
        if (now - _burstAt > 250) { _burstAt = now; _burstCount = 0; }
        return Math.Min(_burstCount++, 40) * 10;
    }

    public static bool IsNumber(string text)
    {
        if (text.Length is < 1 or > 24) return false;
        int digits = 0, letters = 0;
        foreach (char c in text)
            if (char.IsDigit(c)) digits++;
            else if (char.IsLetter(c)) letters++;
        return digits > 0 && letters <= digits && letters <= 4;
    }

    private static bool InInput(TextBlock tb)
    {
        for (var p = VisualTreeHelper.GetParent(tb); p is not null; p = VisualTreeHelper.GetParent(p))
            if (p is TextBox or ComboBox) return true;
        return false;
    }


    private static bool IsHeading(TextBlock tb) =>
        (Same(tb.Style, "Eyebrow") || Same(tb.Style, "H2"))
        && tb.Text.Length is > 1 and < 40 && tb.TemplatedParent is null && !InButton(tb);

    private static bool Same(Style? style, string key)
    {
        if (style is null || Application.Current.TryFindResource(key) is not Style app) return false;
        if (ReferenceEquals(style, app)) return true;
        if (style.Setters.Count != app.Setters.Count) return false;
        for (int i = 0; i < app.Setters.Count; i++)
            if (style.Setters[i] is not Setter a || app.Setters[i] is not Setter b || a.Property != b.Property || !Equals(a.Value?.ToString(), b.Value?.ToString())) return false;
        return true;
    }

    private static bool InButton(DependencyObject at)
    {
        for (var p = VisualTreeHelper.GetParent(at); p is not null; p = VisualTreeHelper.GetParent(p))
            if (p is ButtonBase or Window) return p is ButtonBase;
        return false;
    }

    public static T Prompted<T>(T tb) where T : TextBlock { Prompt(tb); return tb; }

    private static void Prompt(TextBlock tb)
    {
        tb.SetValue(TypesProperty, true);
        if (tb.Inlines.FirstInline is System.Windows.Documents.Run { Text: "// " }) return;
        string text = tb.Text;
        tb.Inlines.Clear();
        var slash = new System.Windows.Documents.Run("// ");
        slash.SetResourceReference(TextElement.ForegroundProperty, "TextFaint");
        tb.Inlines.Add(slash);
        tb.Inlines.Add(new System.Windows.Documents.Run(text));
    }

    public static T Shelled<T>(T tb) where T : TextBlock
    {
        tb.SetValue(TypesProperty, true);
        if (tb.Inlines.FirstInline is System.Windows.Documents.Run { Text: "> " }) return tb;
        string text = tb.Text;
        tb.Inlines.Clear();
        var mark = new System.Windows.Documents.Run("> ");
        mark.SetResourceReference(TextElement.ForegroundProperty, "AccentText");
        tb.Inlines.Add(mark);
        tb.Inlines.Add(new System.Windows.Documents.Run(text));
        return tb;
    }

    public static void Type(TextBlock tb)
    {
        if (tb.Inlines.LastInline is not System.Windows.Documents.Run run || run.Text.Length < 2) return;
        string full = run.Text, shown = "";
        run.Text = shown;
        Run(ms =>
        {
            if (run.Text != shown) return false;
            int n = Math.Min(full.Length, (int)(ms * TypeCharsPerMs) + 1);
            shown = full[..n];
            run.Text = shown;
            return n < full.Length;
        });
    }

    private const string DecodeGlyphs = "ABCDEFGHJKLMNPQRSTUVWXYZ0123456789#%&*/_<>";

    private static readonly DependencyProperty ActiveProperty =
        DependencyProperty.RegisterAttached("Active", typeof(bool), typeof(TerminalFx), new PropertyMetadata(false));

    public static DependencyObject? VisualOf(DependencyObject? d)
    {
        while (d is not null and not Visual and not System.Windows.Media.Media3D.Visual3D)
            d = d is FrameworkContentElement fce ? fce.Parent : LogicalTreeHelper.GetParent(d);
        return d;
    }

    public static void DecodeChange(TextBlock tb, string text)
    {
        if (tb.Text == text) return;
        bool had = tb.Text.Length > 0;
        tb.Text = text;
        if (had && tb.IsLoaded && ChangeShows(tb) && !(bool)tb.GetValue(ActiveProperty))
            Later(tb, 0, 420);
    }

    private static void Later(TextBlock tb, double delayMs, double durationMs) =>
        tb.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded, () => Scramble(tb, delayMs, durationMs));

    private static void Scramble(TextBlock tb, double delayMs, double durationMs)
    {
        if (!tb.IsLoaded || (bool)tb.GetValue(ActiveProperty)) return;
        var runs = tb.Inlines.OfType<System.Windows.Documents.Run>().Where(r => r.Text.Any(char.IsDigit)).ToArray();
        if (runs.Length == 0) return;
        var full = runs.Select(r => r.Text).ToArray();
        string all = string.Concat(full);
        if (all.Length < 1) return;
        var shown = full.Select(f => Digits(f, 0, 0)).ToArray();
        tb.SetValue(RealProperty, tb.Text);
        tb.SetValue(ActiveProperty, true);
        for (int i = 0; i < runs.Length; i++) runs[i].Text = shown[i];
        Run(ms =>
        {
            for (int i = 0; i < runs.Length; i++)
                if (runs[i].Text != shown[i] || runs[i].Parent != tb)
                {
                    tb.ClearValue(ActiveProperty);
                    return false;
                }
            double t = (ms - delayMs) / durationMs;
            bool done = t >= 1 || !tb.IsLoaded;
            for (int i = 0; i < runs.Length; i++)
            {
                shown[i] = done ? full[i] : Digits(full[i], t <= 0 ? 0 : (int)(t * full[i].Length), (int)(ms / 45));
                runs[i].Text = shown[i];
            }
            if (done) tb.Dispatcher.BeginInvoke(() => tb.ClearValue(ActiveProperty));
            return !done;
        });
    }

    private static string Digits(string full, int settled, int frame)
    {
        settled = Math.Clamp(settled, 0, full.Length);
        if (IsNumber(full)) return Scrambled(full, settled, frame);
        var chars = full.ToCharArray();
        for (int i = settled; i < chars.Length; i++)
            if (char.IsDigit(chars[i])) chars[i] = (char)('0' + DecodeIndex(i, frame, full[i], 10));
        return new string(chars);
    }

    public static string Scrambled(string full, int settled, int frame)
    {
        settled = Math.Clamp(settled, 0, full.Length);
        var chars = full.ToCharArray();
        for (int i = settled; i < chars.Length; i++)
            if (!char.IsWhiteSpace(chars[i])) chars[i] = DecodeGlyphs[DecodeIndex(i, frame, full[i], DecodeGlyphs.Length)];
        return new string(chars);
    }

    private static int DecodeIndex(int i, int frame, char value, int count)
    {
        long index = ((long)i * 7 + (long)frame * 13 + value) % count;
        return (int)((index + count) % count);
    }

    private static void OnClick(object sender, RoutedEventArgs e)
    {
        if (sender is not ButtonBase b) return;
        b.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0.45, b.Opacity, TimeSpan.FromMilliseconds(FlashMs)) { FillBehavior = FillBehavior.Stop });
    }

    public static void OpenDialog(FrameworkElement dialog)
    {
        Scan(dialog);
        var scale = new ScaleTransform(1, 1);
        dialog.RenderTransformOrigin = new Point(0.5, 0.5);
        dialog.RenderTransform = scale;
        var grow = new DoubleAnimationUsingKeyFrames { Duration = TimeSpan.FromMilliseconds(DialogMs), FillBehavior = FillBehavior.Stop };
        grow.KeyFrames.Add(new DiscreteDoubleKeyFrame(0.02, KeyTime.FromPercent(0)));
        grow.KeyFrames.Add(new DiscreteDoubleKeyFrame(0.25, KeyTime.FromPercent(0.2)));
        grow.KeyFrames.Add(new DiscreteDoubleKeyFrame(0.5, KeyTime.FromPercent(0.4)));
        grow.KeyFrames.Add(new DiscreteDoubleKeyFrame(0.75, KeyTime.FromPercent(0.6)));
        grow.KeyFrames.Add(new DiscreteDoubleKeyFrame(1, KeyTime.FromPercent(0.8)));
        scale.BeginAnimation(ScaleTransform.ScaleYProperty, grow);
    }

    public static void HoverMark(FrameworkElement row, TextBlock? target = null)
    {
        System.Windows.Documents.Run? mark = null;
        row.MouseEnter += (_, _) =>
        {
            if (mark is not null || (target ?? FirstText(row)) is not { } tb || tb.Inlines.FirstInline is null) return;
            mark = new System.Windows.Documents.Run("> ") { FontWeight = FontWeights.Bold };
            mark.SetResourceReference(TextElement.ForegroundProperty, "AccentText");
            tb.Inlines.InsertBefore(tb.Inlines.FirstInline, mark);
        };
        row.MouseLeave += (_, _) =>
        {
            if (mark?.Parent is TextBlock tb) tb.Inlines.Remove(mark);
            mark = null;
        };
    }

    private static TextBlock? FirstText(DependencyObject at)
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(at); i++)
        {
            var child = VisualTreeHelper.GetChild(at, i);
            if (child is TextBlock { Text.Length: > 0, Visibility: Visibility.Visible } tb) return tb;
            if (FirstText(child) is { } found) return found;
        }
        return null;
    }

    public static TextBlock AsciiBox(string title)
    {
        var tb = new TextBlock { FontFamily = new FontFamily("Cascadia Mono, Consolas"), FontSize = 14, HorizontalAlignment = HorizontalAlignment.Center, LineHeight = 17, LineStackingStrategy = LineStackingStrategy.BlockLineHeight };
        string rule = new('─', title.Length + 2);
        void Edge(string text)
        {
            var run = new System.Windows.Documents.Run(text);
            run.SetResourceReference(TextElement.ForegroundProperty, "Accent");
            tb.Inlines.Add(run);
        }
        Edge("┌" + rule + "┐");
        tb.Inlines.Add(new LineBreak());
        Edge("│ ");
        var name = new System.Windows.Documents.Run(title) { FontWeight = FontWeights.SemiBold };
        name.SetResourceReference(TextElement.ForegroundProperty, "Heading");
        tb.Inlines.Add(name);
        Edge(" │");
        tb.Inlines.Add(new LineBreak());
        Edge("└" + rule + "┘");
        return tb;
    }

    private static readonly Dictionary<TextBox, BlockCaret> Carets = new();

    private static void OnFocus(object sender, KeyboardFocusChangedEventArgs e)
    {
        if (sender is not TextBox box || Carets.ContainsKey(box) || AdornerLayer.GetAdornerLayer(box) is not { } layer) return;
        var caret = new BlockCaret(box);
        layer.Add(caret);
        Carets[box] = caret;
        box.CaretBrush = Brushes.Transparent;
    }

    private static void OnBlur(object sender, KeyboardFocusChangedEventArgs e)
    {
        if (sender is not TextBox box || !Carets.Remove(box, out var caret)) return;
        AdornerLayer.GetAdornerLayer(box)?.Remove(caret);
        box.ClearValue(TextBoxBase.CaretBrushProperty);
    }

    private sealed class BlockCaret : Adorner
    {
        private readonly TextBox _box;

        public BlockCaret(TextBox box) : base(box)
        {
            _box = box;
            IsHitTestVisible = false;
            box.SelectionChanged += Redraw;
            box.TextChanged += Redraw;
            box.LayoutUpdated += Redraw;
            var blink = new DoubleAnimationUsingKeyFrames { Duration = TimeSpan.FromMilliseconds(1000), RepeatBehavior = RepeatBehavior.Forever };
            blink.KeyFrames.Add(new DiscreteDoubleKeyFrame(1, KeyTime.FromPercent(0)));
            blink.KeyFrames.Add(new DiscreteDoubleKeyFrame(0, KeyTime.FromPercent(0.55)));
            BeginAnimation(OpacityProperty, blink);
        }

        private Rect _last;

        private void Redraw(object? sender, EventArgs e)
        {
            if (!_box.IsKeyboardFocused) { Detach(); return; }
            var at = Spot();
            if (at == _last) return;
            _last = at;
            InvalidateVisual();
        }

        private void Detach()
        {
            _box.SelectionChanged -= Redraw;
            _box.TextChanged -= Redraw;
            _box.LayoutUpdated -= Redraw;
            BeginAnimation(OpacityProperty, null);
        }

        private Rect Spot()
        {
            if (_box.SelectionLength > 0) return Rect.Empty;
            var r = _box.GetRectFromCharacterIndex(_box.CaretIndex);
            if (r.IsEmpty || double.IsInfinity(r.X)) return Rect.Empty;
            return new Rect(r.X, r.Y + 1, Math.Max(6, r.Height * 0.52), Math.Max(0, r.Height - 2));
        }

        protected override void OnRender(DrawingContext dc)
        {
            if (Spot() is { IsEmpty: false } r)
                dc.DrawRectangle(Ui.Res<Brush>("AccentText"), null, r);
        }
    }
}
