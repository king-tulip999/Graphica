namespace Core.Config;

public enum HudMotionFeel { Smooth, Snappy, Bouncy }

public sealed class HudClassAccent
{
    public string Class { get; set; } = "";

    public string Color { get; set; } = "";
}

public sealed class HudStylePreset
{
    public const int NameLength = 32;

    public string Name { get; set; } = "";

    public Dictionary<string, string> Options { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    public int Opacity { get; set; } = 100;

    public int? Background { get; set; }

    public string? Font { get; set; }

    public string? Enter { get; set; }

    public string? Exit { get; set; }

    public int MotionMs { get; set; } = HudWidgetConfig.DefaultMotionMs;

    public bool Still { get; set; }

    public bool Roll { get; set; }

    public int IdleDim { get; set; }

    public int IdleTo { get; set; } = 40;

    public HudUnits? UnitsSpeed { get; set; }

    public HudUnits? UnitsTemp { get; set; }

    public HudUnits? UnitsFuel { get; set; }

    public HudUnits? UnitsPressure { get; set; }

    public List<HudValueRule>? Rules { get; set; }

    public static bool Carries(string key) =>
        SimRacing.Hud.HudStyle.IsKey(key) && !key.StartsWith(SimRacing.Hud.HudStyle.RenamePrefix, StringComparison.OrdinalIgnoreCase);

    public static HudStylePreset Of(HudWidgetConfig w, string name = "")
    {
        var p = new HudStylePreset
        {
            Name = name, Opacity = w.Opacity, Background = w.Background, Font = w.Font, Enter = w.Enter, Exit = w.Exit, MotionMs = w.MotionMs,
            Still = w.Still, Roll = w.Roll, IdleDim = w.IdleDim, IdleTo = w.IdleTo, UnitsSpeed = w.UnitsSpeed, UnitsTemp = w.UnitsTemp,
            UnitsFuel = w.UnitsFuel, UnitsPressure = w.UnitsPressure, Rules = w.Rules?.Select(r => r.Copy()).ToList(),
        };
        foreach (var (key, value) in w.Options)
            if (Carries(key)) p.Options[key] = value;
        return p;
    }

    public void ApplyTo(HudWidgetConfig w)
    {
        foreach (var key in w.Options.Keys.Where(Carries).ToList()) w.Options.Remove(key);
        foreach (var (key, value) in Options)
            if (Carries(key)) w.Options[key] = value;
        w.Opacity = Opacity;
        w.Background = Background;
        w.Font = Font;
        w.Enter = Enter;
        w.Exit = Exit;
        w.MotionMs = MotionMs;
        w.Still = Still;
        w.Roll = Roll;
        w.IdleDim = IdleDim;
        w.IdleTo = IdleTo;
        w.UnitsSpeed = UnitsSpeed;
        w.UnitsTemp = UnitsTemp;
        w.UnitsFuel = UnitsFuel;
        w.UnitsPressure = UnitsPressure;
        w.Rules = Rules is { Count: > 0 } ? Rules.Select(r => r.Copy()).ToList() : null;
    }

    public HudStylePreset Copy()
    {
        var c = (HudStylePreset)MemberwiseClone();
        c.Options = new Dictionary<string, string>(Options, StringComparer.OrdinalIgnoreCase);
        c.Rules = Rules?.Select(r => r.Copy()).ToList();
        return c;
    }

    public void Clean()
    {
        Name = CleanName(Name);
        var kept = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (key, value) in Options ?? new())
            if (key is not null && value is not null && Carries(key)) kept[key] = value;
        Options = kept;
        Opacity = Math.Clamp(Opacity, 20, 100);
        Background = Background is { } b ? Math.Clamp(b, 0, 100) : null;
        Font = SimRacing.Hud.HudFonts.Known(Font);
        Enter = SimRacing.Hud.HudMotion.KnownEnter(Enter);
        Exit = SimRacing.Hud.HudMotion.KnownExit(Exit);
        MotionMs = Math.Clamp(MotionMs, HudWidgetConfig.MinMotionMs, HudWidgetConfig.MaxMotionMs);
        IdleDim = Math.Clamp(IdleDim, 0, HudWidgetConfig.MaxIdleDim);
        IdleTo = Math.Clamp(IdleTo, HudWidgetConfig.MinIdleTo, HudWidgetConfig.MaxIdleTo);
        Rules = Rules?.Where(r => r is not null).Take(HudWidgetConfig.MaxRules).ToList();
        foreach (var r in Rules ?? new()) r.Clean();
        if (Rules is { Count: 0 }) Rules = null;
    }

    public static string CleanName(string? name)
    {
        name = (name ?? "").Trim();
        return name.Length > NameLength ? name[..NameLength].TrimEnd() : name;
    }
}

public sealed partial class HudAppearance
{
    public const int MaxClassAccents = 12, MaxStylePresets = 30;

    public bool Readable { get; set; }

    public bool ColorBlind { get; set; }

    public bool Calm { get; set; }

    public HudMotionFeel MotionFeel { get; set; }

    public List<HudClassAccent> ClassAccents { get; set; } = new();

    public List<HudStylePreset> StylePresets { get; set; } = new();

    public void CopyOverlayLooksTo(HudAppearance to)
    {
        to.Readable = Readable;
        to.ColorBlind = ColorBlind;
        to.Calm = Calm;
        to.MotionFeel = MotionFeel;
        to.ClassAccents = ClassAccents;
    }

    public HudStylePreset? StylePreset(string? name) =>
        StylePresets.FirstOrDefault(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase));

    private void CleanOverlayLooks()
    {
        if (!Enum.IsDefined(MotionFeel)) MotionFeel = HudMotionFeel.Smooth;
        var classes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        ClassAccents = (ClassAccents ?? new())
            .Where(a => a is not null && !string.IsNullOrWhiteSpace(a.Class) && SimRacing.Hud.HudOptions.ParseColor(a.Color?.Trim()) is not null)
            .Select(a => new HudClassAccent { Class = a.Class.Trim(), Color = "#" + SimRacing.Hud.HudOptions.ParseColor(a.Color.Trim())!.Value.ToString("X6", System.Globalization.CultureInfo.InvariantCulture) })
            .Where(a => classes.Add(a.Class)).Take(MaxClassAccents).ToList();
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var presets = new List<HudStylePreset>();
        foreach (var p in StylePresets ?? new())
        {
            if (p is null) continue;
            p.Clean();
            if (p.Name.Length == 0 || !names.Add(p.Name)) continue;
            presets.Add(p);
            if (presets.Count >= MaxStylePresets) break;
        }
        StylePresets = presets;
    }
}
