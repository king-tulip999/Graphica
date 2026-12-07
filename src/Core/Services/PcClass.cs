using System.Windows.Media;
using Core.Display;

namespace Core.Services;

internal static class PcClass
{
    public const int NormalFrameRate = 60;
    public const int MaxFrameRate = 500;
    public const int WeakFrameRate = 30;
    public const int FewCores = 4;
    public const long LittleMemory = 6L << 30;

    public static bool SoftwareRendering => (RenderCapability.Tier >> 16) < 2;

    private static bool? _weak;

    public static bool Weak => _weak ??= Classify(RenderCapability.Tier >> 16, Environment.ProcessorCount, GC.GetGCMemoryInfo().TotalAvailableMemoryBytes);

    public static bool Effects => !Weak && !SoftwareRendering;

    public static int FrameRate => Weak ? WeakFrameRate : ScreenRate;

    private static int? _screenRate;

    public static int ScreenRate => _screenRate ??= FastestScreen();

    private static int FastestScreen()
    {
        int best = NormalFrameRate;
        try
        {
            foreach (var screen in System.Windows.Forms.Screen.AllScreens)
            {
                var mode = Gdi.DEVMODE.Create();
                if (Gdi.EnumDisplaySettingsEx(screen.DeviceName, Gdi.ENUM_CURRENT_SETTINGS, ref mode, 0) && mode.dmDisplayFrequency is > 1 and <= MaxFrameRate)
                    best = Math.Max(best, (int)mode.dmDisplayFrequency);
            }
        }
        catch (Exception ex) { App.LogError(ex); }
        return best;
    }

    public static bool Classify(int renderTier, int cores, long memoryBytes) =>
        renderTier < 2 || cores <= FewCores || (memoryBytes > 0 && memoryBytes < LittleMemory);

    public static string Describe() =>
        $"render tier {RenderCapability.Tier >> 16}, {Environment.ProcessorCount} logical processors, {GC.GetGCMemoryInfo().TotalAvailableMemoryBytes / (1 << 20)} MB memory: " +
        (Weak ? "lighter drawing (30 fps animations, no blur)" : $"full drawing ({ScreenRate} fps animations)") +
        (Views.RenderRecovery.InSoftware ? ", software drawing after graphics driver failures" : "") +
        (Views.RenderStall.AnimationsOff ? ", animations off after the window stopped redrawing" : "");
}
