using System.Windows.Media;

namespace Core.Theme;

internal static class GlowPalettes
{
    private static Color Hex(string hex) => Palettes.Hex(hex);

    private static Dictionary<string, Color> Shared() => new()
    {
        ["Bg"] = Hex("#080808"), ["Panel"] = Hex("#0F0F0F"), ["Surface"] = Hex("#0F0F0F"), ["SurfaceAlt"] = Hex("#0C0C0C"),
        ["TileRaised"] = Hex("#181818"), ["TileEdge"] = Hex("#262626"),
        ["Line"] = Hex("#262626"), ["LineStrong"] = Hex("#3A3A3A"),
        ["Heading"] = Hex("#F6EEDF"), ["Text"] = Hex("#E2D9C9"), ["TextMuted"] = Hex("#ABA497"), ["TextFaint"] = Hex("#928B7F"),
        ["OnAccent"] = Hex("#0A0210"),
        ["Sage"] = Hex("#3DFF8A"), ["SageSoft"] = Hex("#152E28"), ["SageDeep"] = Hex("#3DFF8A"),
        ["Warn"] = Hex("#FF9F1C"), ["WarnSoft"] = Hex("#302119"), ["WarnDeep"] = Hex("#FF9F1C"),
        ["Danger"] = Hex("#FF4545"), ["DangerSoft"] = Hex("#30141E"), ["DangerDeep"] = Hex("#FF7A7A"),
        ["Gold"] = Hex("#FF9F1C"), ["GoldSoft"] = Hex("#302119"), ["GoldDeep"] = Hex("#FFB84F"), ["GoldEdge"] = Hex("#CC7F16"), ["OnGold"] = Hex("#1A1000"),
        ["Apricot"] = Hex("#D9865A"), ["ApricotSoft"] = Hex("#2A1D21"), ["ApricotDeep"] = Hex("#FFB088"),
        ["Coral"] = Hex("#FF6A3D"), ["CoralSoft"] = Hex("#30191D"), ["CoralDeep"] = Hex("#FF8C66"),
        ["Plum"] = Hex("#FF6A3D"), ["PlumSoft"] = Hex("#30191D"), ["PlumDeep"] = Hex("#FF8C66"),
        ["Violet"] = Hex("#B18CFF"), ["VioletSoft"] = Hex("#231C38"), ["Steel"] = Hex("#CACACA"), ["SteelSoft"] = Hex("#252525"),
        ["Knob"] = Hex("#676767"),
        ["MeterTrack"] = Hex("#1D1D1D"), ["GridLine"] = Hex("#191919"),
        ["Meter4"] = Hex("#FF9F1C"), ["Meter5"] = Hex("#FF4545"),
        ["ScrollThumbBrushHover"] = Hex("#4B4B4B"),
        ["TooltipBg"] = Hex("#181818"), ["TooltipText"] = Hex("#E2D9C9"), ["CloseHover"] = Hex("#E02E2E"),
        ["Dim"] = Hex("#CC000000"),
        ["InputEdge"] = Hex("#636363"), ["InputEdgeHover"] = Hex("#7B7B7B"),
        ["OnDanger"] = Hex("#1A0303"),
    };

    private static Dictionary<string, Color> With(Dictionary<string, Color> shared, params (string Key, string Hex)[] own)
    {
        foreach (var (key, hex) in own) shared[key] = Hex(hex);
        return shared;
    }

    public static readonly IReadOnlyDictionary<string, Color> Tecnica = With(Shared(),
        ("Surface", "#101010"), ("Panel", "#161616"), ("SurfaceAlt", "#0C0C0C"),
        ("TileRaised", "#1B1B1B"), ("TileEdge", "#262626"),
        ("Line", "#222222"), ("LineStrong", "#3B3B3B"), ("CardLine", "#292929"), ("InsetEdge", "#1F1F1F"),
        ("TextMuted", "#B8B1A5"), ("TextFaint", "#9C9589"), ("EyebrowText", "#9C9589"),
        ("SegmentBg", "#0C0C0C"), ("SegmentEdge", "#303030"),
        ("Accent", "#49C8F5"), ("AccentHover", "#64D0F6"), ("AccentPressed", "#399CBF"), ("AccentEdge", "#49C8F5"),
        ("AccentSoft", "#14293A"), ("AccentText", "#8ADCFA"),
        ("Hover", "#1D1D1D"), ("HoverRaised", "#292929"),
        ("Slate", "#A8E6FF"), ("SlateSoft", "#242B38"), ("SlateDeep", "#A8E6FF"), ("FocusEdge", "#A8E6FF"),
        ("Meter1", "#49C8F5"), ("Meter2", "#49C8F5"), ("Meter3", "#49C8F5"),
        ("GraphSoft", "#142D3B"), ("ScrollThumbBrushDrag", "#399CBF"),
        ("BgGlow", "#0A1A24"));

    public static readonly IReadOnlyDictionary<string, Color> Velocita = With(Shared(),
        ("Bg", "#070707"), ("Surface", "#131313"), ("Panel", "#131313"), ("SurfaceAlt", "#262626"),
        ("TileRaised", "#1D1D1D"), ("TileEdge", "#333333"),
        ("Line", "#262626"), ("LineStrong", "#454545"), ("CardLine", "#2A2A2A"), ("InsetEdge", "#333333"),
        ("Text", "#ECE4D6"), ("TextMuted", "#C2BBAF"), ("TextFaint", "#837D73"), ("EyebrowText", "#9C9589"),
        ("SegmentBg", "#262626"), ("SegmentEdge", "#454545"),
        ("Accent", "#DB156B"), ("AccentHover", "#E03881"), ("AccentPressed", "#AB1053"), ("AccentEdge", "#DB156B"),
        ("AccentSoft", "#2F0D25"), ("AccentText", "#F5559A"),
        ("Hover", "#2A2A2A"), ("HoverRaised", "#303030"),
        ("Slate", "#49C8F5"), ("SlateSoft", "#162637"), ("SlateDeep", "#8ADCFA"), ("FocusEdge", "#F5559A"),
        ("Meter1", "#DB156B"), ("Meter2", "#DB156B"), ("Meter3", "#DB156B"),
        ("GraphText", "#FF9CC4"), ("GraphSoft", "#310920"), ("ScrollThumbBrushDrag", "#AB1053"),
        ("BgGlow", "#150A10"));

    public static readonly IReadOnlyDictionary<string, Color> Graphica = With(Shared(),
        ("Accent", "#FF7A1A"), ("AccentHover", "#FF9147"), ("AccentPressed", "#CC6215"), ("AccentEdge", "#FF7A1A"),
        ("AccentSoft", "#33190A"), ("AccentText", "#FFAA6B"),
        ("Hover", "#1E1E1E"), ("HoverRaised", "#2B2B2B"),
        ("Slate", "#49C8F5"), ("SlateSoft", "#162637"), ("SlateDeep", "#8ADCFA"), ("FocusEdge", "#FFAA6B"),
        ("Meter1", "#FF7A1A"), ("Meter2", "#FF7A1A"), ("Meter3", "#FF7A1A"),
        ("GraphText", "#FFC59A"), ("GraphSoft", "#2B1608"), ("ScrollThumbBrushDrag", "#CC6215"),
        ("BgGlow", "#170D07"));
}
