using System.Windows;
using Core.Config;
using Core.Hotkeys;
using Core.Services;
using Core.SimRacing.Hud;
using Core.Views.HudSettings;

namespace Core.Views.Pages;

internal sealed partial class RaceHudWidgets
{
    private List<FrameworkElement> PitOpacityRows(HudWidgetConfig w)
    {
        var rows = new List<FrameworkElement>();
        int? pits = PitOpacity.Of(w);
        var slider = Row("Opacity in the garage and pits", Ui.SliderWithValue(PitOpacity.Min, PitOpacity.Max, pits ?? PitOpacity.DefaultValue, "{0:0}%",
            v => SetStyle(w, PitOpacity.Key, PitOpacity.Text((int)v)), ComboWidth - 42, 5));
        rows.Add(SettingRows.Row("Own opacity in the pits", "The whole widget, while you're in the garage or on pit road. On track it's back to normal.", true, Ui.Switch(pits is not null, on =>
        {
            SetStyle(w, PitOpacity.Key, on ? PitOpacity.Text(PitOpacity.DefaultValue) : null);
            RebuildTab();
        })));
        rows.Add(Shown(slider, pits is not null));
        return rows;
    }

    private List<FrameworkElement> ScreenGroupRows(HudWidgetConfig w)
    {
        var rows = new List<FrameworkElement>();
        var groups = Enumerable.Range(0, ScreenGroups.Count + 1).Select(g => new Choice(g.ToString(), g == 0 ? "None" : "Group " + ScreenGroups.Name(g))).ToList();
        var members = Ui.Text("", "Caption");
        members.TextWrapping = TextWrapping.Wrap;
        members.Margin = new Thickness(0, 0, 0, 4);
        void Note()
        {
            members.Text = Layout is { } layout ? ScreenGroups.Members(w, layout.Widgets, NameOf) : "";
            members.Visibility = members.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        }
        rows.Add(SettingRows.Row("Group", "Widgets in the same group move and scale together when you drag one while positioning widgets.", true,
            Ui.Combo(groups, w.ScreenGroup.ToString(), c => { w.ScreenGroup = int.Parse(c.Id!); Changed(); Note(); }, ComboWidth)));
        Note();
        rows.Add(members);
        return rows;
    }

    private List<FrameworkElement> FocusRows(HudWidgetConfig w)
    {
        var rows = new List<FrameworkElement>();
        rows.Add(SettingRows.Row("Stays during focus", "The focus keybind hides every widget without this for a few seconds.", true,
            Ui.Switch(w.KeepInFocus, v => { w.KeepInFocus = v; Changed(); })));
        string key = Hotkey.Display(S.FocusHotkey);
        var note = Ui.Text(string.IsNullOrWhiteSpace(S.FocusHotkey) ? "No focus keybind yet: set one in Overlay settings." : $"Focus keybind: {key}, for {S.FocusSeconds} {Units.S}.", "Caption");
        note.TextWrapping = TextWrapping.Wrap;
        note.Margin = new Thickness(0, 0, 0, 4);
        rows.Add(note);
        return rows;
    }
}
