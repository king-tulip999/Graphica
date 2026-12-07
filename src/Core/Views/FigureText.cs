using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Core.Views;

internal sealed class FigureText : TextBlock
{
    public const double FirstMs = 700, ChangeMs = 450, CalmMs = 1500, WriteMs = 15;

    static FigureText()
    {
        DefaultStyleKeyProperty.OverrideMetadata(typeof(FigureText), new FrameworkPropertyMetadata(typeof(TextBlock)));
        TextProperty.OverrideMetadata(typeof(FigureText), new FrameworkPropertyMetadata((d, e) => ((FigureText)d).TextChanged(e)));
    }

    private bool _writing, _played;
    private long _changedAt;
    private Figure? _roll;
    private string _real = "";

    public bool Settled { get; set; }

    public FigureTrend Trend { get; set; }

    public bool Scrambles { get; set; } = true;

    public FigureText() => Loaded += (_, _) => FirstShow();

    private void FirstShow()
    {
        if (_played) return;
        _played = true;
        if (!Motion.Flourish) return;
        if (Scrambles)
        {
            if (TerminalFx.HasDigit(Text)) TerminalFx.FirstShow(this, Text, () => { if (_roll is null && IsLoaded) Scramble(Text); });
            return;
        }
        if (Settled) return;
        if (Figure.Parse(Text) is not { } to) return;
        var from = to.Zeroed();
        string real = Text, held = from.Format(0, from);
        Write(held);
        Motion.AfterPageSettles(Dispatcher, () =>
        {
            if (_roll is null && Text == held) Start(from, to, real, FirstMs);
        });
    }

    public void RollFrom(string old)
    {
        _played = true;
        Settled = true;
        if (!Motion.Flourish || Figure.Parse(old) is not { } from || Figure.Parse(Text) is not { } to || !from.SameShape(to) || old == Text) return;
        Start(from, to, Text, ChangeMs);
    }

    private void TextChanged(DependencyPropertyChangedEventArgs e)
    {
        if (_writing || (_real.Length > 0 && Text == _real)) return;
        Stop();
        long now = Environment.TickCount64;
        bool calm = now - _changedAt > CalmMs;
        _changedAt = now;
        if (!_played || !IsLoaded || !IsVisible || !Motion.Flourish) return;
        var old = e.OldValue as string ?? "";
        if (Scrambles)
        {
            if (old != Text && TerminalFx.HasDigit(Text) && TerminalFx.ChangeShows(this)) Scramble(Text);
            return;
        }
        if (Figure.Parse(Text) is not { } to) return;
        if (Figure.Parse(old) is { } from)
        {
            if (calm && from.SameShape(to))
            {
                Start(from, to, Text, ChangeMs);
                if (ChangeWash.BrushFor(Trend, from, to) is { } wash) ChangeWash.Play(this, wash);
            }
        }
        else Start(to.Zeroed(), to, Text, FirstMs);
    }

    private void Start(Figure from, Figure to, string real, double ms)
    {
        _real = real;
        _roll = to;
        Rolls.Add(new Roll(this, from, to, Environment.TickCount64, ms));
    }

    private void Scramble(string real)
    {
        _real = real;
        _roll = Figure.Parse(real);
        Rolls.Add(new Roll(this, null, null, Environment.TickCount64, ChangeMs));
    }

    private void Stop()
    {
        if (_roll is null) return;
        _roll = null;
        Rolls.Remove(this);
    }

    private void Write(string text)
    {
        if (Text == text) return;
        _writing = true;
        try { Text = text; }
        finally { _writing = false; }
    }

    private void Finish()
    {
        _roll = null;
        Write(_real);
    }

    private sealed record Roll(FigureText Owner, Figure? From, Figure? To, long Start, double Ms)
    {
        public long WrittenAt { get; set; }
    }

    private static class Rolls
    {
        private static readonly List<Roll> Active = [];
        private static bool _hooked;

        public static void Add(Roll roll)
        {
            Active.RemoveAll(r => r.Owner == roll.Owner);
            Active.Add(roll);
            roll.Owner.Write(roll.From is null ? TerminalFx.Scrambled(roll.Owner._real, 0, 0) : roll.From.Format(0, roll.From));
            if (_hooked) return;
            _hooked = true;
            CompositionTarget.Rendering += Tick;
        }

        public static void Remove(FigureText owner) => Active.RemoveAll(r => r.Owner == owner);

        private static void Tick(object? sender, EventArgs e)
        {
            long now = Environment.TickCount64;
            for (int i = Active.Count - 1; i >= 0; i--)
            {
                var roll = Active[i];
                double t = Math.Clamp((now - roll.Start) / roll.Ms, 0, 1);
                if (t >= 1 || !roll.Owner.IsVisible)
                {
                    Active.RemoveAt(i);
                    roll.Owner.Finish();
                    continue;
                }
                if (now - roll.WrittenAt < WriteMs) continue;
                roll.WrittenAt = now;
                roll.Owner.Write(roll.To is null || roll.From is null ? TerminalFx.Scrambled(roll.Owner._real, (int)(t * roll.Owner._real.Length), (int)((now - roll.Start) / 45)) : roll.To.Format(Motion.Ease.Ease(t), roll.From));
            }
            if (Active.Count > 0) return;
            CompositionTarget.Rendering -= Tick;
            _hooked = false;
        }
    }
}

internal sealed class Figure
{
    private static readonly Regex Number = new(@"\d[\d,]*(?:\.\d+)?", RegexOptions.CultureInvariant);

    public const int MaxParts = 4, MaxDigits = 9;

    private readonly string[] _between;
    private readonly Part[] _parts;

    private readonly record struct Part(double Value, int Decimals, bool Grouped, int PadTo, string Raw);

    private Figure(string[] between, Part[] parts)
    {
        _between = between;
        _parts = parts;
    }

    public static Figure? Parse(string? text)
    {
        if (string.IsNullOrEmpty(text) || text.Contains(':')) return null;
        var matches = Number.Matches(text);
        if (matches.Count is 0 or > MaxParts) return null;
        var between = new string[matches.Count + 1];
        var parts = new Part[matches.Count];
        int at = 0;
        for (int i = 0; i < matches.Count; i++)
        {
            var m = matches[i];
            string raw = m.Value.TrimEnd(',');
            string digits = raw.Replace(",", "");
            int dot = digits.IndexOf('.');
            string whole = dot < 0 ? digits : digits[..dot];
            if (whole.Length > MaxDigits || !double.TryParse(digits, NumberStyles.Float, CultureInfo.InvariantCulture, out double value)) return null;
            between[i] = text[at..m.Index];
            at = m.Index + raw.Length;
            parts[i] = new Part(value, dot < 0 ? 0 : digits.Length - dot - 1, raw.Contains(','), whole.Length > 1 && whole[0] == '0' ? whole.Length : 0, raw);
        }
        between[^1] = text[at..];
        return new Figure(between, parts);
    }

    public bool SameShape(Figure other)
    {
        if (other._parts.Length != _parts.Length) return false;
        for (int i = 0; i < _between.Length; i++)
            if (_between[i] != other._between[i]) return false;
        return true;
    }

    public double Lead => _parts[0].Value * (_between[0].EndsWith('-') || _between[0].EndsWith('−') ? -1 : 1);

    public Figure Zeroed() => new(_between, _parts.Select(p => p with { Value = 0, Raw = "" }).ToArray());

    public string Format(double t, Figure from)
    {
        var text = new StringBuilder(_between[0]);
        for (int i = 0; i < _parts.Length; i++)
        {
            var p = _parts[i];
            if (t >= 1 && p.Raw.Length > 0) text.Append(p.Raw);
            else
            {
                double value = from._parts[i].Value + (p.Value - from._parts[i].Value) * t;
                string shown = Math.Round(value, p.Decimals).ToString((p.Grouped ? "N" : "F") + p.Decimals, CultureInfo.InvariantCulture);
                if (p.PadTo > 0)
                {
                    int dot = shown.IndexOf('.');
                    int whole = dot < 0 ? shown.Length : dot;
                    if (whole < p.PadTo) shown = new string('0', p.PadTo - whole) + shown;
                }
                text.Append(shown);
            }
            text.Append(_between[i + 1]);
        }
        return text.ToString();
    }
}
