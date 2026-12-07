using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Core.Views;

internal sealed class LivePixels
{
    private readonly Func<bool> _push;
    private bool _waiting;

    public LivePixels(Func<bool> push) => _push = push;

    public static bool TryWrite(WriteableBitmap target, Int32Rect rect, IntPtr buffer, int size, int stride)
    {
        if (!target.TryLock(new Duration(TimeSpan.Zero))) return false;
        try { target.WritePixels(rect, buffer, size, stride); }
        finally { target.Unlock(); }
        return true;
    }

    public void Push()
    {
        if (_push() || _waiting) return;
        _waiting = true;
        CompositionTarget.Rendering += Retry;
    }

    public void Cancel()
    {
        if (!_waiting) return;
        _waiting = false;
        CompositionTarget.Rendering -= Retry;
    }

    private void Retry(object? sender, EventArgs e)
    {
        if (!_push()) return;
        Cancel();
    }
}

internal sealed class LiveImage : System.Windows.Controls.Image
{
    protected override void OnPropertyChanged(DependencyPropertyChangedEventArgs e)
    {
        if (e.Property == SourceProperty && e.NewValue is not null && ReferenceEquals(e.OldValue, e.NewValue)) return;
        base.OnPropertyChanged(e);
    }
}
