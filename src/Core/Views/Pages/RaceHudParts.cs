using System.Windows;
using System.Windows.Controls;
using Core.Config;
using Core.SimRacing.Hud;
using Core.SimRacing.Hud.Widgets;

namespace Core.Views.Pages;

internal sealed partial class RaceHudWidgets
{
    private const string PartsTab = "Parts";

    internal void OpenCreator()
    {
        if (Layout is not { } layout) return;
        var had = Selected() is { } picked && IsCustom(picked) ? picked : null;
        WidgetCreatorWindow.Open(_app, layout.Name, had, id =>
        {
            _selected = id;
            Changed();
            Fill();
        });
    }

    private static bool IsCustom(HudWidgetConfig w) => w.Kind == CustomWidget.Kind;

    private EditorTab PartsEditorTab(HudWidgetConfig w) =>
        new(PartsTab, new List<EditorGroup> { new("Parts", () => PartListRows(w), Array.Empty<string>()) });

    private List<FrameworkElement> PartListRows(HudWidgetConfig w)
    {
        var parts = CustomWidget.PartsOf(w);
        var names = parts.Select(p => HudCatalog.Find(p.Kind)?.Name ?? p.Kind).ToList();
        var text = new TextBlock
        {
            Text = names.Count == 0 ? "No parts yet." : string.Join(", ", names),
            Style = Ui.Res<Style>("Body"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 10),
        };
        var open = Ui.LabeledButton("I.Pencil", "Open widget creator", () =>
        {
            _selected = w.Id;
            OpenCreator();
        }, "PrimaryButton");
        open.HorizontalAlignment = HorizontalAlignment.Left;
        return new List<FrameworkElement> { text, open };
    }
}
