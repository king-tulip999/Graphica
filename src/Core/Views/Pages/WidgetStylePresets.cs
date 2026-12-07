using System.Windows;
using System.Windows.Controls;
using Core.Config;
using Core.Services;
using Core.Views.HudSettings;

namespace Core.Views.Pages;

internal sealed partial class RaceHudWidgets
{
    private static HudStylePreset? _copiedStyle;
    private static string? _copiedFrom;
    private string? _pickedPreset;

    internal void ShowStyleTab(string kind) => Open(kind, new PanelTarget(null, null, null, StyleTab));

    private List<FrameworkElement> PresetRows(HudWidgetConfig w)
    {
        var rows = new List<FrameworkElement>();
        var copy = Ui.LabeledButton("I.Copy", "Copy style", () =>
        {
            _copiedStyle = HudStylePreset.Of(w);
            _copiedFrom = NameOf(w);
            _app.Notify("Style copied", "Open another widget's Style tab and paste it there.", NoticeKind.Success);
            RebuildTab();
        });
        copy.ToolTip = "Copies everything on this Style tab except label names";
        var paste = Ui.LabeledButton("I.Layers", "Paste style", () =>
        {
            if (_copiedStyle is { } style) UseStyle(w, style, $"Style from “{_copiedFrom}” used");
        });
        paste.Margin = new Thickness(Ui.ButtonGap, 0, 0, 0);
        paste.IsEnabled = _copiedStyle is not null;
        paste.ToolTip = _copiedStyle is null ? "Copy a widget's style first" : $"Style from “{_copiedFrom}”";
        ToolTipService.SetShowOnDisabled(paste, true);
        rows.Add(SettingRows.Row("Copy between widgets", null, true, new StackPanel { Orientation = Orientation.Horizontal, Children = { copy, paste } }));

        var presets = S.Appearance.StylePresets;
        if (presets.Count > 0)
        {
            if (S.Appearance.StylePreset(_pickedPreset) is null) _pickedPreset = presets[0].Name;
            var combo = Ui.Combo(presets.Select(p => new Choice(p.Name, p.Name)), _pickedPreset, c => _pickedPreset = c.Id, ComboWidth);
            var use = Ui.LabeledButton("I.Check", "Use", () =>
            {
                if (S.Appearance.StylePreset(_pickedPreset) is { } preset) UseStyle(w, preset, $"Saved look “{preset.Name}” used");
            });
            use.Margin = new Thickness(Ui.ButtonGap, 0, 0, 0);
            var delete = Ui.IconButton("I.Trash", "Delete this saved look", () =>
            {
                if (S.Appearance.StylePreset(_pickedPreset) is not { } preset) return;
                int at = presets.IndexOf(preset);
                presets.Remove(preset);
                Changed();
                RebuildTab();
                _app.Notify("Saved look deleted", $"“{preset.Name}”", NoticeKind.Success, action: new NoticeAction("Undo", () =>
                {
                    if (S.Appearance.StylePreset(preset.Name) is null) presets.Insert(Math.Min(at, presets.Count), preset);
                    Changed();
                    RebuildTab();
                }));
            }, "QuietIconButton");
            delete.Margin = new Thickness(Ui.InlineGap, 0, 0, 0);
            rows.Add(SettingRows.Row("Saved looks", "Use one to give this widget that look. Saved looks work on every widget.", true,
                new StackPanel { Orientation = Orientation.Horizontal, Children = { combo, use, delete } }));
        }
        Button? save = null;
        save = Ui.LabeledButton("I.Save", "Save this look", () => _ = SavePreset(save!, w));
        save.IsEnabled = presets.Count < HudAppearance.MaxStylePresets;
        rows.Add(SettingRows.Row(presets.Count == 0 ? "Saved looks" : "New saved look", presets.Count == 0 ? "Keep this widget's style under a name, then use it on any widget." : null, true,
            new StackPanel { Orientation = Orientation.Horizontal, Children = { save } }));
        return rows;
    }

    private async Task SavePreset(FrameworkElement from, HudWidgetConfig w)
    {
        if (Window.GetWindow(from) is not MainWindow window) return;
        var presets = S.Appearance.StylePresets;
        var name = await window.Prompt("Save this look", "Saving under a name that's taken replaces that look.", NameOf(w),
            n => HudStylePreset.CleanName(n).Length == 0 ? "Type a name." : null, HudStylePreset.NameLength);
        if (name is null) return;
        name = HudStylePreset.CleanName(name);
        var preset = HudStylePreset.Of(w, name);
        preset.Clean();
        var old = S.Appearance.StylePreset(name);
        if (old is not null) presets[presets.IndexOf(old)] = preset;
        else if (presets.Count < HudAppearance.MaxStylePresets) presets.Add(preset);
        else return;
        _pickedPreset = name;
        Changed();
        RebuildTab();
        _app.Notify(old is null ? "Look saved" : "Saved look replaced", $"“{name}” is in Saved looks on every widget's Style tab.", NoticeKind.Success,
            action: old is null ? null : new NoticeAction("Undo", () =>
            {
                int at = presets.IndexOf(preset);
                if (at >= 0) presets[at] = old;
                Changed();
                RebuildTab();
            }));
    }

    private void UseStyle(HudWidgetConfig w, HudStylePreset style, string done)
    {
        var before = HudStylePreset.Of(w);
        style.ApplyTo(w);
        Changed();
        RebuildTab();
        if (_preview is not null) DrawPreview(w);
        _app.Notify(done, "Undo puts the old style back.", NoticeKind.Success, action: new NoticeAction("Undo", () =>
        {
            before.ApplyTo(w);
            Changed();
            RebuildTab();
            if (_preview is not null) DrawPreview(w);
        }));
    }
}
