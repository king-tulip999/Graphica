using System.Windows;
using Core.Config;
using Core.Controls;
using Core.Plugins.BuiltIn;
using Core.Services;
using Core.SimRacing.Hud;

namespace Core.Views.Pages;

internal sealed partial class RaceHudSection
{
    internal static Tile HideEverywhereGroup(AppServices app, Action changed)
    {
        var S = app.Config.SimRacing.Hud;
        return Group("Hide every widget", "Only matters when Show the widgets isn't In the car. Arranging and previews still show them.",
            Ui.SettingRow("In replays", "Overrides each widget's own Hide in replays.", Ui.Switch(S.HideAllInReplay, on => { S.HideAllInReplay = on; changed(); })),
            Ui.SettingRow("In the garage", "While iRacing's garage screen is open.", Ui.Switch(S.HideAllInGarage, on => { S.HideAllInGarage = on; changed(); })));
    }

    internal static Tile FocusGroup(AppServices app, Action changed)
    {
        var S = app.Config.SimRacing.Hud;
        var layout = S.Layout(S.ActiveLayout) ?? S.Layouts.FirstOrDefault();
        var kept = layout?.Widgets.Where(w => w.KeepInFocus && w.Enabled).Select(w => w.Name ?? SimRacingPlugin.WidgetName(layout, w)).ToList() ?? new();
        string keptText = kept.Count == 0
            ? "No widget picked yet, so every widget hides. Tick Stays during focus on a widget's Visibility tab."
            : $"Stays on screen in “{layout!.Name}”: {string.Join(", ", kept)}. Pick others on a widget's Visibility tab.";
        return Group("Focus keybind", null,
            Ui.SettingRow("Focus keybind", "Hides every widget except the picked ones for a few seconds. Press again to bring them back early.",
                KeyBox(app, SimRacingPlugin.FocusHotkeyId, () => S.FocusHotkey, k => S.FocusHotkey = k, "Focus keybind")),
            Ui.SettingRow("Hide the rest for", null, Ui.SliderWithValue(RaceHudSettings.MinFocusSeconds, RaceHudSettings.MaxFocusSeconds, S.FocusSeconds,
                v => $"{v:0} {Units.S}", v => { S.FocusSeconds = (int)v; changed(); })),
            Caption(keptText, 2));
    }

    internal static Tile MonitorScaleGroup(AppServices app, Action changed)
    {
        var S = app.Config.SimRacing.Hud;
        var rows = new List<UIElement>();
        int n = 1;
        foreach (var m in HudHost.ReadMonitors())
        {
            string id = m.Id;
            string label = $"Monitor {n++}";
            var row = Ui.SettingRow(label, $"{m.Bounds.Width:0}×{m.Bounds.Height:0}{(m.Primary ? ", primary" : "")}",
                Ui.SliderWithValue(RaceHudSettings.MinMonitorScale, RaceHudSettings.MaxMonitorScale, MonitorScales.Of(S.MonitorScales, id), "{0:0}%", v =>
                {
                    MonitorScales.Set(S.MonitorScales, id, (int)v);
                    changed();
                }, step: 5));
            rows.Add(row);
        }
        if (rows.Count == 0) rows.Add(Caption("No monitors found.", 2));
        return Group("Scale per monitor", "Every widget on that monitor and its distance from the screen edges, on top of each widget's own scale.", rows.ToArray());
    }
}
