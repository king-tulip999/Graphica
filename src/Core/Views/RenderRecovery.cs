using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace Core.Views;

internal static class RenderRecovery
{
    private const int RenderThreadFailure = unchecked((int)0x88980406);
    private static long _lastFailure = long.MinValue / 2;
    private static DispatcherTimer? _backToHardware;

    internal static readonly TimeSpan BurstWindow = TimeSpan.FromSeconds(60);
    internal static readonly TimeSpan SoftwareFor = TimeSpan.FromMinutes(10);

    internal static bool InSoftware { get; private set; }

    internal static bool IsRenderFailure(Exception ex)
    {
        for (var e = ex; e is not null; e = e.InnerException)
            if (e is COMException { HResult: RenderThreadFailure }) return true;
        return false;
    }

    internal static bool StaysInSoftware(long now, long lastFailure) => now - lastFailure < (long)BurstWindow.TotalMilliseconds;

    internal static void Recover()
    {
        long now = Environment.TickCount64;
        bool stayInSoftware = StaysInSoftware(now, _lastFailure);
        _lastFailure = now;
        if (stayInSoftware)
        {
            if (!InSoftware) App.LogNote($"Drawing switched to software for {SoftwareFor.TotalMinutes:0} minutes after repeated graphics driver failures");
            InSoftware = true;
            RenderOptions.ProcessRenderMode = RenderMode.SoftwareOnly;
            BackToHardwareLater();
        }
        foreach (Window window in Application.Current.Windows)
        {
            if (PresentationSource.FromVisual(window) is not HwndSource { CompositionTarget: { } target }) continue;
            try
            {
                target.RenderMode = RenderMode.SoftwareOnly;
                if (!stayInSoftware)
                    window.Dispatcher.BeginInvoke(() =>
                    {
                        try { target.RenderMode = RenderMode.Default; } catch { }
                    }, DispatcherPriority.Background);
            }
            catch
            {
            }
            window.InvalidateVisual();
        }
    }

    internal static void Redraw()
    {
        foreach (Window window in Application.Current.Windows)
        {
            if (PresentationSource.FromVisual(window) is not HwndSource { CompositionTarget: { } target }) continue;
            try
            {
                target.RenderMode = RenderMode.SoftwareOnly;
                window.Dispatcher.BeginInvoke(() =>
                {
                    try { if (!InSoftware) target.RenderMode = RenderMode.Default; } catch { }
                }, DispatcherPriority.Background);
            }
            catch
            {
            }
            window.InvalidateVisual();
        }
    }

    private static void BackToHardwareLater()
    {
        _backToHardware ??= NewHardwareTimer();
        _backToHardware.Stop();
        _backToHardware.Start();
    }

    private static DispatcherTimer NewHardwareTimer()
    {
        var timer = new DispatcherTimer { Interval = SoftwareFor };
        timer.Tick += (_, _) =>
        {
            timer.Stop();
            InSoftware = false;
            RenderOptions.ProcessRenderMode = RenderMode.Default;
            foreach (Window window in Application.Current.Windows)
            {
                if (PresentationSource.FromVisual(window) is not HwndSource { CompositionTarget: { } target }) continue;
                try { target.RenderMode = RenderMode.Default; } catch { }
                window.InvalidateVisual();
            }
        };
        return timer;
    }
}

internal static class RenderStall
{
    internal const double GraceMs = 500;
    internal const int StallsBeforeOff = 3;
    private static int _stalls;

    internal static bool AnimationsOff { get; private set; }

    internal static void Guard(UIElement element, double durationMs)
    {
        var check = new DispatcherTimer(DispatcherPriority.Background, element.Dispatcher) { Interval = TimeSpan.FromMilliseconds(durationMs + GraceMs) };
        check.Tick += (_, _) =>
        {
            check.Stop();
            if (!Stuck(element)) return;
            element.BeginAnimation(UIElement.OpacityProperty, null);
            if (element.IsVisible && Window.GetWindow(element) is { WindowState: not WindowState.Minimized }) Detected();
        };
        check.Start();
    }

    internal static bool Stuck(UIElement element) =>
        DependencyPropertyHelper.GetValueSource(element, UIElement.OpacityProperty).IsAnimated
        && element.GetAnimationBaseValue(UIElement.OpacityProperty) is double target && element.Opacity < target - 0.01;

    internal static void Detected()
    {
        if (++_stalls == 1) App.LogNote("Animations stopped moving (the window stopped redrawing); content shown without them and drawing restarted");
        else if (_stalls >= StallsBeforeOff && !AnimationsOff)
        {
            AnimationsOff = true;
            App.LogNote("Animations stopped moving again; animations are off until restart");
        }
        RenderRecovery.Redraw();
    }
}
