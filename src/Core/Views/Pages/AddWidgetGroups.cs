using Core.SimRacing.Hud;

namespace Core.Views.Pages;

internal sealed record AddWidgetCategory(string Name, string Colour, IReadOnlyList<HudWidgetDef> Widgets);

internal static class AddWidgetGroups
{
    private static readonly (string Name, string Colour, string[] Kinds)[] Categories =
    [
        ("Field", "Accent", ["standings", "relative", "hstandings", "traffic", "headtohead"]),
        ("Timing", "Slate", ["timing", "laps", "spread", "session"]),
        ("Car", "Gold", ["controls", "inputs", "tyres", "ers", "gforce", "ledboard"]),
        ("Track", "Sage", ["map", "flatmap", "radar", "weather", "wind"]),
        ("Strategy", "Violet", ["fuel", "burn", "pitbox"]),
        ("Alerts", "Danger", ["alerts", "overtake", "rejoin", "events", "incidents"]),
        ("Extras", "Steel", ["coach", "block", "notes", "cover"]),
    ];

    public static List<AddWidgetCategory> Build(IReadOnlyList<HudWidgetDef> widgets, string? search)
    {
        var groups = new List<AddWidgetCategory>();
        for (int i = 0; i < Categories.Length; i++)
        {
            var (name, colour, kinds) = Categories[i];
            var members = kinds.Select(k => widgets.FirstOrDefault(w => string.Equals(w.Kind, k, StringComparison.OrdinalIgnoreCase))).OfType<HudWidgetDef>().ToList();
            if (i == Categories.Length - 1)
                members.AddRange(widgets.Where(w => !Categories.Any(c => c.Kinds.Contains(w.Kind, StringComparer.OrdinalIgnoreCase))));
            groups.Add(new AddWidgetCategory(name, colour, members.Where(w => Matches(w, search)).ToList()));
        }
        return groups;
    }

    public static bool Matches(HudWidgetDef widget, string? search)
    {
        var words = (search ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return words.All(word => widget.Name.Contains(word, StringComparison.CurrentCultureIgnoreCase) || widget.Description.Contains(word, StringComparison.CurrentCultureIgnoreCase));
    }

    public static HudOption? StyleOf(HudWidgetDef def) =>
        new[] { def.Option("style"), def.Option("look") }.FirstOrDefault(o => o is { Kind: HudOptionKind.Choice, Label: "Style" } && o.Choices.Count > 1);

    public static HudOption? ShowsOf(HudWidgetDef def) => def.Kind switch
    {
        "block" => def.Option("source"),
        "ledboard" => def.Option("show"),
        _ => null,
    };

    public static int Wrap(int index, int count) => count <= 0 ? 0 : ((index % count) + count) % count;
}
