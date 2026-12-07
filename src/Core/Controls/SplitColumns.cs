using System.Windows;
using System.Windows.Controls;

namespace Core.Controls;

internal sealed class SplitColumns : Panel
{
    public double ColumnGap { get; set; }

    private readonly List<UIElement> _shown = new();
    private int _left;

    protected override Size MeasureOverride(Size available)
    {
        _shown.Clear();
        foreach (UIElement child in InternalChildren)
            if (child.Visibility != Visibility.Collapsed) _shown.Add(child);
            else child.Measure(new Size(0, 0));
        double column = double.IsInfinity(available.Width) ? double.PositiveInfinity : Math.Max(0, (available.Width - ColumnGap) / 2);
        foreach (var child in _shown) child.Measure(new Size(column, double.PositiveInfinity));
        _left = (_shown.Count + 1) / 2;
        double left = 0, right = 0, widest = 0;
        for (int i = 0; i < _shown.Count; i++)
        {
            if (i < _left) left += _shown[i].DesiredSize.Height; else right += _shown[i].DesiredSize.Height;
            widest = Math.Max(widest, _shown[i].DesiredSize.Width);
        }
        double width = double.IsInfinity(available.Width) ? widest * 2 + ColumnGap : available.Width;
        return new Size(width, Math.Max(left, right));
    }

    protected override Size ArrangeOverride(Size final)
    {
        double column = Math.Max(0, (final.Width - ColumnGap) / 2);
        double y = 0;
        for (int i = 0; i < _shown.Count; i++)
        {
            if (i == _left) y = 0;
            double x = i < _left ? 0 : column + ColumnGap;
            _shown[i].Arrange(new Rect(x, y, column, _shown[i].DesiredSize.Height));
            y += _shown[i].DesiredSize.Height;
        }
        foreach (UIElement child in InternalChildren)
            if (child.Visibility == Visibility.Collapsed) child.Arrange(new Rect());
        return final;
    }
}
