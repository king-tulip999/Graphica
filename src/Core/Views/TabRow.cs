using System.Windows;
using System.Windows.Controls;

namespace Core.Views;

internal sealed class TabRow : Panel
{
    private const double TightestPad = 6;
    private double _widestPad = -1;

    internal double TightestWidth { get; private set; }

    protected override Size MeasureOverride(Size available)
    {
        var tabs = InternalChildren.OfType<Control>().ToList();
        if (tabs.Count == 0) return new Size(0, 0);
        if (_widestPad < 0) _widestPad = tabs[0].Padding.Left;
        var free = new Size(double.PositiveInfinity, available.Height);
        foreach (var tab in tabs) tab.Measure(free);
        double fixedWidth = tabs.Sum(t => t.DesiredSize.Width - t.Padding.Left - t.Padding.Right);
        TightestWidth = fixedWidth + 2 * TightestPad * tabs.Count;
        if (!double.IsInfinity(available.Width))
        {
            double pad = Math.Floor(Math.Clamp((available.Width - fixedWidth) / (2 * tabs.Count), TightestPad, Math.Max(TightestPad, _widestPad)));
            foreach (var tab in tabs)
            {
                if (tab.Padding.Left == pad) continue;
                tab.Padding = new Thickness(pad, tab.Padding.Top, pad, tab.Padding.Bottom);
                tab.Measure(free);
            }
        }
        double width = tabs.Sum(t => t.DesiredSize.Width), height = tabs.Max(t => t.DesiredSize.Height);
        if (double.IsInfinity(available.Width)) return new Size(width, height);
        var rows = Rows(available.Width);
        double roomiest = fixedWidth + 2 * Math.Max(TightestPad, _widestPad) * tabs.Count;
        return new Size(Math.Min(Math.Max(width, roomiest), available.Width), height * rows.Count);
    }

    private List<List<UIElement>> Rows(double limit)
    {
        var rows = new List<List<UIElement>> { new() };
        double x = 0;
        foreach (UIElement child in InternalChildren)
        {
            double w = child.DesiredSize.Width;
            if (rows[^1].Count > 0 && x + w > limit + 0.5)
            {
                rows.Add(new());
                x = 0;
            }
            rows[^1].Add(child);
            x += w;
        }
        return rows;
    }

    protected override Size ArrangeOverride(Size final)
    {
        var rows = Rows(final.Width);
        double rowHeight = rows.Count == 0 ? 0 : final.Height / rows.Count;
        for (int r = 0; r < rows.Count; r++)
        {
            double used = rows[r].Sum(c => c.DesiredSize.Width);
            double x = HorizontalAlignment == HorizontalAlignment.Stretch ? Math.Max(0, Math.Floor((final.Width - used) / 2)) : 0;
            foreach (var child in rows[r])
            {
                child.Arrange(new Rect(x, r * rowHeight, child.DesiredSize.Width, rowHeight));
                x += child.DesiredSize.Width;
            }
        }
        return final;
    }
}
