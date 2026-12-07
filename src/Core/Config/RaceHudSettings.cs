namespace Core.Config;

public enum HudNightMode
{
    Off,
    Auto,
    On,
}

public enum HudNightColor
{
    Red,
    Blue,
    Purple,
    Orange,
}

public enum HudShowWhen
{
    Driving,
    Connected,
    Always,
}

public enum HudUnits { Metric, Imperial }

public enum HudDensity { Compact, Standard, Expanded }

public enum HudAnchor { TopLeft, Top, TopRight, Left, Center, Right, BottomLeft, Bottom, BottomRight }

public enum HudVrPlacement { Off, Cockpit, Head }


public sealed class RaceHudSettings
{
    public bool ShowPage { get; set; } = true;

    public const int CurrentVersion = 13;

    public int Version { get; set; }

    public bool Enabled { get; set; }

    public HudShowWhen ShowWhen { get; set; } = HudShowWhen.Driving;

    public bool Interactive { get; set; }

    public string ActiveLayout { get; set; } = SimRacing.Hud.HudPresets.DefaultName;

    [System.Text.Json.Serialization.JsonPropertyName("autoSwitch")]
    public bool? OldAutoSwitch { get; set; }

    public string? DefaultLayout { get; set; }

    public List<HudLayout> Layouts { get; set; } = new();

    [System.Text.Json.Serialization.JsonPropertyName("rules")]
    public List<HudLayoutRule>? OldRules { get; set; }

    public HudAppearance Appearance { get; set; } = new();

    public HudUnits Units { get; set; } = HudUnits.Metric;

    public bool SpeedInMph { get; set; }

    [System.Text.Json.Serialization.JsonIgnore]
    public HudUnits SpeedUnits => SpeedInMph ? HudUnits.Imperial : Units;

    public bool Clock24h { get; set; }

    public bool HideAppOnConnect { get; set; }

    public bool WebRemote { get; set; }

    public const int DefaultWebPort = 8642, MinWebPort = 1024, MaxWebPort = 65535;

    public bool WebOverlays { get; set; }

    public bool VrOverlays { get; set; }

    public bool VrEditButton { get; set; }

    public bool VrEditorIntroDone { get; set; }

    public HudNightMode NightMode { get; set; } = HudNightMode.Off;

    public HudNightColor NightColor { get; set; } = HudNightColor.Red;

    public string? NightHotkey { get; set; }

    public const int MinVrBrightness = 20;

    public int VrBrightness { get; set; } = 100;

    public const double MaxVrShiftDistance = 1;

    public double VrShiftX { get; set; }

    public double VrShiftY { get; set; }

    public double VrShiftDistance { get; set; }

    public void ClampVrShift()
    {
        VrShiftX = double.IsFinite(VrShiftX) ? Math.Clamp(VrShiftX, -HudWidgetConfig.VrReach, HudWidgetConfig.VrReach) : 0;
        VrShiftY = double.IsFinite(VrShiftY) ? Math.Clamp(VrShiftY, -HudWidgetConfig.VrReach, HudWidgetConfig.VrReach) : 0;
        VrShiftDistance = double.IsFinite(VrShiftDistance) ? Math.Clamp(VrShiftDistance, -MaxVrShiftDistance, MaxVrShiftDistance) : 0;
    }

    public const double VrPanelDistance = 0.55, VrPanelReach = 0.4, DefaultVrPanelY = -0.2, DefaultVrPanelWidth = 0.28, MinVrPanelWidth = 0.16, MaxVrPanelWidth = 0.5;

    public double VrPanelX { get; set; }

    public double VrPanelY { get; set; } = DefaultVrPanelY;

    public double VrPanelWidth { get; set; } = DefaultVrPanelWidth;

    public void ClampVrPanel()
    {
        VrPanelX = double.IsFinite(VrPanelX) ? Math.Clamp(VrPanelX, -VrPanelReach, VrPanelReach) : 0;
        VrPanelY = double.IsFinite(VrPanelY) ? Math.Clamp(VrPanelY, -VrPanelReach, VrPanelReach) : DefaultVrPanelY;
        VrPanelWidth = double.IsFinite(VrPanelWidth) ? Math.Clamp(VrPanelWidth, MinVrPanelWidth, MaxVrPanelWidth) : DefaultVrPanelWidth;
    }

    public int WebPort { get; set; } = DefaultWebPort;

    public const int MinGrid = 2, MaxGrid = 64, GridStep = 2;

    public int GridSize { get; set; } = 12;

    public bool Snap { get; set; } = true;

    public const int MaxSnapGap = 40;

    public int SnapGap { get; set; }

    public bool GridShown { get; set; }

    public int CreatorGrid { get; set; } = 4;

    public bool CreatorGridShown { get; set; }

    public HudFuelSettings Fuel { get; set; } = new();

    public Dictionary<string, HudAlertSetting> Alerts { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    public List<string> AlertGroupOrder { get; set; } = new();

    public List<string> AlertGroupsFolded { get; set; } = new();

    public List<string> FoldedPanels { get; set; } = new();

    public List<TrackNote> Notes { get; set; } = new();

    public const int MaxNotes = 500, NoteLength = 160;

    public IEnumerable<TrackNote> NotesFor(string track, string config, string car) =>
        Notes.Where(n => n.Matches(track, config, car));

    public List<string> KnownClasses { get; set; } = new();
    public List<string> KnownCars { get; set; } = new();
    public List<string> KnownTracks { get; set; } = new();

    public List<string> Friends { get; set; } = new();
    public Dictionary<int, string> ClassNames { get; set; } = new();
    public bool ClassNamesRead { get; set; }

    public const int MaxKnown = 200;

    public bool Remember(string? carClass, string? car, string? track)
    {
        static bool Add(List<string> list, string? name)
        {
            if (string.IsNullOrWhiteSpace(name) || list.Count >= MaxKnown || list.Contains(name.Trim(), StringComparer.OrdinalIgnoreCase)) return false;
            list.Add(name.Trim());
            list.Sort(StringComparer.OrdinalIgnoreCase);
            return true;
        }
        bool a = Add(KnownClasses, carClass), b = Add(KnownCars, car), c = Add(KnownTracks, track);
        return a || b || c;
    }

    public static string SessionKind(string session) => string.Equals(session, "Warmup", StringComparison.OrdinalIgnoreCase) ? "Practice" : session;

    public static readonly string[] RemovedKinds = { "blindspot", "spotter", "h2h", "pit", "flags", "dash", "trackmap", "radio", "spotterbox", "goals", "result" };
    public static readonly string[] RemovedAlerts = { "goal.done" };

    public string? ToggleHotkey { get; set; }
    public string? EditHotkey { get; set; }
    public string? NextLayoutHotkey { get; set; }
    public string? PreviousLayoutHotkey { get; set; }
    public string? DismissHotkey { get; set; }
    public string? ClassSwitchHotkey { get; set; }
    public string? StopwatchHotkey { get; set; }
    public string? StopwatchResetHotkey { get; set; }
    public string? FocusHotkey { get; set; }

    public const int MinFocusSeconds = 2, MaxFocusSeconds = 60, DefaultFocusSeconds = 10;

    public int FocusSeconds { get; set; } = DefaultFocusSeconds;

    public bool HideAllInReplay { get; set; }

    public bool HideAllInGarage { get; set; }

    public const int MinMonitorScale = 50, MaxMonitorScale = 200;

    public Dictionary<string, int> MonitorScales { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public string? QuickEditHotkey { get; set; } = QuickEditDefault;
    public const string QuickEditDefault = "Ctrl+Alt+E";
    public string? VrAdjustHotkey { get; set; } = VrAdjustDefault;
    public string? VrRecenterHotkey { get; set; } = VrRecenterDefault;
    public string? VrNextHotkey { get; set; } = VrNextDefault;
    public string? VrSettingHotkey { get; set; } = VrSettingDefault;
    public string? VrLeftHotkey { get; set; } = VrLeftDefault;
    public string? VrRightHotkey { get; set; } = VrRightDefault;
    public string? VrUpHotkey { get; set; } = VrUpDefault;
    public string? VrDownHotkey { get; set; } = VrDownDefault;
    public string? VrBrighterHotkey { get; set; }
    public string? VrDimmerHotkey { get; set; }
    public const string VrAdjustDefault = "Ctrl+Alt+V", VrRecenterDefault = "Ctrl+Alt+C", VrNextDefault = "Ctrl+Alt+N", VrSettingDefault = "Ctrl+Alt+M",
        VrLeftDefault = "Ctrl+Alt+Left", VrRightDefault = "Ctrl+Alt+Right", VrUpDefault = "Ctrl+Alt+Up", VrDownDefault = "Ctrl+Alt+Down";

    public HudLayout? Layout(string? name) => Layouts.FirstOrDefault(l => string.Equals(l.Name, name, StringComparison.OrdinalIgnoreCase));

    public HudLayout? Resolve(string car, string carClass) =>
        LayoutForCar(car) ?? LayoutForClass(car, carClass)?.Layout ?? Fallback;

    [System.Text.Json.Serialization.JsonIgnore]
    public HudLayout? Fallback => NoDefault ? null : Layout(DefaultLayout) ?? Layout(ActiveLayout) ?? Layouts.FirstOrDefault();

    [System.Text.Json.Serialization.JsonIgnore]
    public bool NoDefault => DefaultLayout is { Length: 0 };

    public HudLayout? LayoutForCar(string car)
    {
        car = car.Trim();
        if (car.Length == 0) return null;
        HudLayout? best = null;
        int bestScore = -1;
        foreach (var layout in Layouts)
            foreach (var want in layout.Cars)
            {
                if (string.IsNullOrWhiteSpace(want) || !car.Contains(want.Trim(), StringComparison.OrdinalIgnoreCase)) continue;
                int score = want.Trim().Length * 2 + (string.Equals(want.Trim(), car, StringComparison.OrdinalIgnoreCase) ? 1 : 0);
                if (score > bestScore) { best = layout; bestScore = score; }
            }
        return best;
    }

    public (HudLayout Layout, string Class)? LayoutForClass(string car, string carClass)
    {
        foreach (var layout in Layouts)
            foreach (var want in layout.Classes)
                if (carClass.Trim().Length > 0 && SimRacing.Race.SessionNames.ClassMatches(carClass.Trim(), want)) return (layout, want);
        if (car.Trim().Length == 0) return null;
        string guessed = SimRacing.Setups.SetupCars.ClassOfName(car);
        foreach (var layout in Layouts)
            foreach (var want in layout.Classes)
                if (string.Equals(want, guessed, StringComparison.OrdinalIgnoreCase)) return (layout, want);
        return null;
    }

    public HudLayout? ClassOwner(string carClass) =>
        Layouts.FirstOrDefault(l => l.Classes.Contains(carClass.Trim(), StringComparer.OrdinalIgnoreCase));

    public void AssignClass(string layoutName, string carClass)
    {
        carClass = carClass.Trim();
        if (carClass.Length == 0 || Layout(layoutName) is not { } layout) return;
        foreach (var l in Layouts) l.Classes.RemoveAll(c => string.Equals(c, carClass, StringComparison.OrdinalIgnoreCase));
        layout.Classes.Add(carClass);
        StopBeingDefault(layout);
    }

    public HudLayout? CarOwner(string car) =>
        Layouts.FirstOrDefault(l => l.Cars.Contains(car.Trim(), StringComparer.OrdinalIgnoreCase));

    public void AssignCar(string layoutName, string car)
    {
        car = car.Trim();
        if (car.Length == 0 || Layout(layoutName) is not { } layout) return;
        foreach (var l in Layouts) l.Cars.RemoveAll(c => string.Equals(c, car, StringComparison.OrdinalIgnoreCase));
        layout.Cars.Add(car);
        StopBeingDefault(layout);
    }

    private void StopBeingDefault(HudLayout layout)
    {
        if (string.Equals(DefaultLayout, layout.Name, StringComparison.OrdinalIgnoreCase)) DefaultLayout = "";
    }

    public bool RenameLayout(string from, string to)
    {
        to = to.Trim();
        var layout = Layout(from);
        if (layout is null || to.Length == 0 || IsDefaultName(layout.Name) || IsDefaultName(to)
            || Layouts.Any(l => l != layout && string.Equals(l.Name, to, StringComparison.OrdinalIgnoreCase))) return false;
        if (string.Equals(ActiveLayout, layout.Name, StringComparison.OrdinalIgnoreCase)) ActiveLayout = to;
        if (string.Equals(DefaultLayout, layout.Name, StringComparison.OrdinalIgnoreCase)) DefaultLayout = to;
        layout.Name = to;
        return true;
    }

    public bool DeleteLayout(string name)
    {
        var layout = Layout(name);
        if (layout is null || Layouts.Count <= 1 || IsDefaultName(layout.Name)) return false;
        Layouts.Remove(layout);
        if (string.Equals(ActiveLayout, layout.Name, StringComparison.OrdinalIgnoreCase)) ActiveLayout = Layouts[0].Name;
        if (string.Equals(DefaultLayout, layout.Name, StringComparison.OrdinalIgnoreCase)) DefaultLayout = ActiveLayout;
        return true;
    }

    public static bool IsDefaultName(string name) => string.Equals(name, SimRacing.Hud.HudPresets.DefaultName, StringComparison.OrdinalIgnoreCase);

    public string? MarkCustomized(Func<HudLayout, bool> isDefault, Func<HudLayout> preset)
    {
        var layout = Layouts.FirstOrDefault(l => IsDefaultName(l.Name));
        if (layout is null || isDefault(layout)) return null;
        var custom = new HudLayout { Name = UniqueName(SimRacing.Hud.HudPresets.CustomName), Widgets = layout.Widgets, Cars = layout.Cars, Classes = layout.Classes, Sessions = layout.Sessions, Hotkey = layout.Hotkey };
        layout.Hotkey = null;
        layout.Widgets = preset().Widgets.Select(w => w.Copy()).ToList();
        layout.Cars = new();
        layout.Classes = new();
        layout.Sessions = new();
        foreach (var w in layout.Widgets) w.Clamp();
        Layouts.Insert(Layouts.IndexOf(layout) + 1, custom);
        if (IsDefaultName(ActiveLayout)) ActiveLayout = custom.Name;
        if (DefaultLayout is not null && IsDefaultName(DefaultLayout)) DefaultLayout = custom.Name;
        return custom.Name;
    }

    public string ResetToDefault(string name, HudLayout preset)
    {
        var layout = Layout(name);
        if (layout is null) return name;
        layout.Widgets = preset.Widgets.Select(w => w.Copy()).ToList();
        foreach (var w in layout.Widgets) w.Clamp();
        return layout.Name;
    }

    public string UniqueName(string wanted)
    {
        wanted = string.IsNullOrWhiteSpace(wanted) ? "Layout" : wanted.Trim();
        string name = Fit(wanted, "");
        for (int n = 2; Layout(name) is not null; n++) name = Fit(wanted, $" {n}");
        return name;
    }

    private static string Fit(string name, string suffix) =>
        (name.Length + suffix.Length > Views.Ui.NameLength ? name[..(Views.Ui.NameLength - suffix.Length)].TrimEnd() : name) + suffix;

    public void Normalize(Func<List<HudLayout>> defaults)
    {
        Layouts ??= new();
        bool fresh = Version < 1 && Layouts.Count == 0;
        if (fresh) Layouts.AddRange(defaults());
        bool before10 = Version < 10, before11 = Version < 11, before12 = Version < 12, before13 = Version < 13;
        bool before2 = Version < 2, before3 = Version < 3, before4 = Version < 4, before5 = Version < 5, before6 = Version < 6, before7 = Version < 7, before8 = Version < 8;
        Version = CurrentVersion;
        Appearance ??= new();
        if (before4) { Appearance.Colors = HudAppearance.DefaultColors; Appearance.Custom = new(); }
        if (before5 && Appearance.Corner == 0) Appearance.Corner = HudAppearance.DefaultCorner;
        if (before10 && !fresh) Appearance.KeepClassic();
        if (WebPort is < MinWebPort or > MaxWebPort) WebPort = DefaultWebPort;
        ClampVrShift();
        ClampVrPanel();
        VrBrightness = Math.Clamp(VrBrightness, MinVrBrightness, 100);
        var builtIn = defaults();
        if (!Layouts.Any(l => l is not null && IsDefaultName(l.Name ?? ""))) Layouts.Add(builtIn[0]);
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var layout in Layouts.ToList())
        {
            layout.Name = string.IsNullOrWhiteSpace(layout.Name) ? "Layout" : layout.Name.Trim();
            if (!names.Add(layout.Name)) { layout.Name = UniqueNameAmong(names, layout.Name); names.Add(layout.Name); }
            layout.Widgets ??= new();
            if (string.IsNullOrWhiteSpace(layout.Hotkey)) layout.Hotkey = null;
            layout.Widgets.RemoveAll(w => w is null || RemovedKinds.Contains(w.Kind, StringComparer.OrdinalIgnoreCase));
            var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var w in layout.Widgets)
            {
                w.Kind ??= "";
                if (string.IsNullOrWhiteSpace(w.Id) || !ids.Add(w.Id)) { w.Id = HudWidgetConfig.NewId(w.Kind); ids.Add(w.Id); }
                SideBannerToTop(w);
                OldInputStyles(w);
                OldWeatherStrip(w);
                if (before6) InputsShowGear(w);
                if (before11) InputsRingWithBar(w);
                if (before12) InputsRingColorsFromBar(w);
                if (before7) SwitchToNewLooks(w);
                if (before13) InputsStylesToTicks(w);
                if (before2) ShowClassesInsteadOfHiding(w);
                if (before3 || before8 && string.Equals(w.Kind, "tyres", StringComparison.OrdinalIgnoreCase)) ScaleFromNaturalSize(w);
                w.Name = string.IsNullOrWhiteSpace(w.Name) ? null : w.Name.Trim();
                w.Font = null;
                w.Clamp();
            }
        }
        var assigned = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var assignedClasses = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var layout in Layouts)
        {
            layout.Cars = (layout.Cars ?? new()).Where(c => !string.IsNullOrWhiteSpace(c)).Select(c => c.Trim()).ToList();
            layout.Cars.RemoveAll(c => !assigned.Add(c));
            layout.Classes = (layout.Classes ?? new()).Where(c => !string.IsNullOrWhiteSpace(c)).Select(c => c.Trim()).ToList();
            layout.Classes.RemoveAll(c => !assignedClasses.Add(c));
            layout.Sessions = (layout.Sessions ?? new()).Where(x => !string.IsNullOrWhiteSpace(x)).Select(SessionKind).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            var widgetSessions = layout.Widgets.Where(w => w.Sessions.Count > 0).Select(w => w.Sessions.Select(SessionKind).Order(StringComparer.OrdinalIgnoreCase).ToList()).ToList();
            if (layout.Sessions.Count == 0 && widgetSessions.Count == layout.Widgets.Count && widgetSessions.Count > 0 && widgetSessions.All(x => x.SequenceEqual(widgetSessions[0], StringComparer.OrdinalIgnoreCase)))
                layout.Sessions = widgetSessions[0].Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            foreach (var w in layout.Widgets) w.Sessions.Clear();
        }
        if (OldAutoSwitch == true) CarRulesToLayouts(assigned, assignedClasses);
        OldRules = null;
        OldAutoSwitch = null;
        AlertGroupOrder = (AlertGroupOrder ?? new()).Where(x => !string.IsNullOrWhiteSpace(x)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        AlertGroupsFolded = (AlertGroupsFolded ?? new()).Where(x => !string.IsNullOrWhiteSpace(x)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        FoldedPanels = (FoldedPanels ?? new()).Where(x => !string.IsNullOrWhiteSpace(x)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (Layout(ActiveLayout) is null) ActiveLayout = Layouts[0].Name;
        if (!NoDefault && (Layout(DefaultLayout) ?? Layout(ActiveLayout)!) is { } fallback)
        {
            DefaultLayout = fallback.Name;
            fallback.Cars.Clear();
            fallback.Classes.Clear();
        }
        Appearance ??= new();
        Appearance.Clamp();
        Fuel ??= new();
        Fuel.Clamp();
        GridSize = Math.Clamp(GridSize, MinGrid, MaxGrid);
        FocusSeconds = Math.Clamp(FocusSeconds, MinFocusSeconds, MaxFocusSeconds);
        if (string.IsNullOrWhiteSpace(FocusHotkey)) FocusHotkey = null;
        MonitorScales = SimRacing.Hud.MonitorScales.Clean(MonitorScales);
        SnapGap = Math.Clamp(SnapGap, 0, MaxSnapGap);
        CreatorGrid = SimRacing.Hud.Widgets.CreatorGrid.Known(CreatorGrid);
        var alerts = new Dictionary<string, HudAlertSetting>(StringComparer.OrdinalIgnoreCase);
        foreach (var (id, a) in Alerts ?? new()) if (id is not null && a is not null && !RemovedAlerts.Contains(id, StringComparer.OrdinalIgnoreCase)) { a.Normalize(); alerts[id] = a; }
        Alerts = alerts;
        static List<string> Clean(List<string>? list) =>
            (list ?? new()).Where(x => !string.IsNullOrWhiteSpace(x)).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(x => x, StringComparer.OrdinalIgnoreCase).Take(MaxKnown).ToList();
        KnownClasses = Clean(KnownClasses);
        KnownCars = Clean(KnownCars);
        KnownTracks = Clean(KnownTracks);
        Friends = SimRacing.Hud.Widgets.RowLooks.Clean(Friends);
        ClassNames = (ClassNames ?? new()).Where(c => c.Key > 0 && !string.IsNullOrWhiteSpace(c.Value)).ToDictionary(c => c.Key, c => c.Value.Trim());
        var noteIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        Notes = (Notes ?? new()).Where(n => n is not null && !string.IsNullOrWhiteSpace(n.Track) && !string.IsNullOrWhiteSpace(n.Text)).Take(MaxNotes).ToList();
        foreach (var n in Notes)
        {
            n.Clean();
            if (string.IsNullOrWhiteSpace(n.Id) || !noteIds.Add(n.Id)) { n.Id = Guid.NewGuid().ToString("N"); noteIds.Add(n.Id); }
        }
    }

    private void CarRulesToLayouts(HashSet<string> assigned, HashSet<string> assignedClasses)
    {
        foreach (var rule in OldRules ?? new())
        {
            if (rule is null || Layout(rule.Layout) is not { } layout || !string.IsNullOrWhiteSpace(rule.Track) || !string.IsNullOrWhiteSpace(rule.Session)) continue;
            if (!string.IsNullOrWhiteSpace(rule.Car))
            {
                if (assigned.Add(rule.Car.Trim())) layout.Cars.Add(rule.Car.Trim());
            }
            else if (!string.IsNullOrWhiteSpace(rule.Class) && assignedClasses.Add(rule.Class.Trim())) layout.Classes.Add(rule.Class.Trim());
        }
    }

    internal void ShowClassesInsteadOfHiding(HudWidgetConfig w) =>
        SimRacing.Hud.Editors.HudClassFilter.Migrate(w, (KnownClasses ?? new()).Concat(SimRacing.Race.SessionNames.Classes));

    internal static void ScaleFromNaturalSize(HudWidgetConfig w)
    {
        if (SimRacing.Hud.HudCatalog.Find(w.Kind) is not { Natural: { } natural } def || w.Options is null) return;
        var size = natural(new SimRacing.Hud.HudOptions(def, w));
        if (size.Height > 0 && double.IsFinite(w.H)) w.Scale = w.H / size.Height;
    }

    internal static void InputsStylesToTicks(HudWidgetConfig w)
    {
        if (!string.Equals(w.Kind, "inputs", StringComparison.OrdinalIgnoreCase) || w.Options is null) return;
        string style = w.Options.TryGetValue("style", out var st) && st is not null ? st : SimRacing.Hud.Widgets.InputsWidget.Card;
        string tach = w.Options.TryGetValue("tach", out var tc) && tc is not null ? tc : "dial";
        var old = new HashSet<string>((w.Options.TryGetValue("show", out var sh) && sh is not null ? sh : "throttle,brake,clutch,steering,gear,speed,rpm,ring,trace,abs").Split(','));
        var on = new HashSet<string>();
        void Keep(params string[] ids) { foreach (var id in ids) if (old.Contains(id)) on.Add(id); }
        switch (style)
        {
            case SimRacing.Hud.Widgets.InputsWidget.Card:
                on.UnionWith(new[] { "trace", "bars", "throttle", "brake", "gear", "speed" });
                Keep("abs");
                break;
            case SimRacing.Hud.Widgets.InputsWidget.DialOnly:
                Keep("steering", "speed", "gear", "ring", "abs");
                on.Add("dial");
                break;
            case SimRacing.Hud.Widgets.InputsWidget.TraceRpm:
                Keep("throttle", "brake", "clutch", "abs");
                on.UnionWith(new[] { "trace", "bars", "rpm", "gear", "dial" });
                w.Options["tach"] = "dial";
                break;
            case SimRacing.Hud.Widgets.InputsWidget.Bare:
                Keep("throttle", "brake", "clutch", "steering", "abs");
                on.Add("trace");
                break;
            default:
                on.UnionWith(old);
                on.Add("bars");
                bool gauge = tach != "none" && (old.Contains("gear") || old.Contains("speed") || old.Contains("steering") || old.Contains("ring") || tach != "dial");
                if (gauge) on.Add("dial");
                if (tach == "none") { on.Remove("gear"); on.Remove("speed"); w.Options["tach"] = "dial"; }
                break;
        }
        w.Options.Remove("style");
        w.Options["show"] = string.Join(",", SimRacing.Hud.Widgets.InputsWidget.DefaultShows.Split(',').Where(on.Contains));
    }

    internal static void InputsShowGear(HudWidgetConfig w)
    {
        if (!string.Equals(w.Kind, "inputs", StringComparison.OrdinalIgnoreCase) || w.Options is null || !w.Options.TryGetValue("show", out var show) || show is null) return;
        if (!show.Split(',').Contains("gear")) w.Options["show"] = show.Length == 0 ? "gear" : show + ",gear";
    }

    internal static void InputsRingWithBar(HudWidgetConfig w)
    {
        if (!string.Equals(w.Kind, "inputs", StringComparison.OrdinalIgnoreCase) || w.Options is null || !w.Options.TryGetValue("show", out var show) || show is null) return;
        var on = show.Split(',');
        if (on.Contains("rpm") && !on.Contains("ring")) w.Options["show"] = show + ",ring";
    }

    internal static void InputsRingColorsFromBar(HudWidgetConfig w)
    {
        if (!string.Equals(w.Kind, "inputs", StringComparison.OrdinalIgnoreCase) || w.Options is null) return;
        foreach (var key in SimRacing.Hud.Widgets.RpmOptions.ColorKeys)
            if (w.Options.TryGetValue(key, out var value) && value is not null && !w.Options.ContainsKey(SimRacing.Hud.Widgets.RpmOptions.Ring + key))
                w.Options[SimRacing.Hud.Widgets.RpmOptions.Ring + key] = value;
    }

    internal static void OldWeatherStrip(HudWidgetConfig w)
    {
        if (!string.Equals(w.Kind, "weather", StringComparison.OrdinalIgnoreCase) || w.H >= w.W) return;
        if (w.Options is not null && w.Options.ContainsKey("look")) return;
        double factor = w.H / 124;
        w.W = Math.Max(1, Math.Round(SimRacing.Hud.Widgets.WeatherWidget.PanelW * factor));
        w.H = Math.Max(1, Math.Round(SimRacing.Hud.Widgets.WeatherWidget.PanelH * factor));
    }

    internal static void SwitchToNewLooks(HudWidgetConfig w)
    {
        if (w.Options is null) return;
        if (string.Equals(w.Kind, "weather", StringComparison.OrdinalIgnoreCase) && w.Options.TryGetValue("look", out var look) && look != SimRacing.Hud.Widgets.WeatherWidget.PanelLook)
        {
            w.Options.Remove("look");
            double factor = w.H / 124;
            w.W = Math.Max(1, Math.Round(SimRacing.Hud.Widgets.WeatherWidget.PanelW * factor));
            w.H = Math.Max(1, Math.Round(SimRacing.Hud.Widgets.WeatherWidget.PanelH * factor));
        }
        else if (string.Equals(w.Kind, "weather", StringComparison.OrdinalIgnoreCase) && w.W > 0 && Math.Abs(w.H / w.W - 400.0 / 230) < 0.02)
            w.H = Math.Max(1, Math.Round(w.W * SimRacing.Hud.Widgets.WeatherWidget.PanelH / SimRacing.Hud.Widgets.WeatherWidget.PanelW));
        if (string.Equals(w.Kind, "inputs", StringComparison.OrdinalIgnoreCase) && w.Options.TryGetValue("style", out var style) && style != SimRacing.Hud.Widgets.InputsWidget.Dial
            && SimRacing.Hud.HudCatalog.Find(w.Kind) is { } def)
        {
            var before = SimRacing.Hud.Widgets.InputsWidget.Natural(new SimRacing.Hud.HudOptions(def, w));
            w.Options["style"] = SimRacing.Hud.Widgets.InputsWidget.Dial;
            var after = SimRacing.Hud.Widgets.InputsWidget.Natural(new SimRacing.Hud.HudOptions(def, w));
            if (before.Height <= 0 || after.Height <= 0 || !double.IsFinite(w.H)) return;
            double factor = w.H / before.Height;
            w.W = Math.Max(1, Math.Round(after.Width * factor));
            w.H = Math.Max(1, Math.Round(after.Height * factor));
        }
    }

    internal static void OldInputStyles(HudWidgetConfig w)
    {
        if (!string.Equals(w.Kind, "inputs", StringComparison.OrdinalIgnoreCase) || w.Options is null || !w.Options.TryGetValue("style", out var style)) return;
        if (style == "tach")
        {
            w.Options["style"] = SimRacing.Hud.Widgets.InputsWidget.Dial;
            double factor = w.W / 188;
            w.W = Math.Max(1, Math.Round(420 * factor));
            w.H = Math.Max(1, Math.Round(110 * factor));
        }
        else if (style is "strip" or "lights" or "trace" && SimRacing.Hud.HudCatalog.Find(w.Kind) is { } def)
        {
            double oldH = style switch { "strip" => 50, "lights" => 66, _ => SimRacing.Hud.Widgets.InputsWidget.Parse(new SimRacing.Hud.HudOptions(def, w)).Rpm ? 110 : 100 };
            w.Options["style"] = SimRacing.Hud.Widgets.InputsWidget.Dial;
            var after = SimRacing.Hud.Widgets.InputsWidget.Natural(new SimRacing.Hud.HudOptions(def, w));
            if (!double.IsFinite(w.H) || w.H <= 0) return;
            double factor = w.H / oldH;
            w.W = Math.Max(1, Math.Round(after.Width * factor));
            w.H = Math.Max(1, Math.Round(after.Height * factor));
        }
    }

    internal static void SideBannerToTop(HudWidgetConfig w)
    {
        if (w.Options is null || !w.Options.TryGetValue(SimRacing.Hud.HudFlags.BannerOption.Key, out var where) || where != SimRacing.Hud.HudFlags.OldSide) return;
        var old = SimRacing.Hud.HudFlags.OldSideRoom;
        var (l, t, r, b) = SimRacing.Hud.HudFlags.Room("top");
        w.Options[SimRacing.Hud.HudFlags.BannerOption.Key] = "top";
        w.W = Math.Max(1, w.W + l + r - old.L - old.R);
        w.H = Math.Max(1, w.H + t + b - old.T - old.B);
    }

    private static string UniqueNameAmong(HashSet<string> taken, string wanted)
    {
        string name = wanted;
        for (int n = 2; taken.Contains(name); n++) name = $"{wanted} {n}";
        return name;
    }
}

public sealed class HudLayout
{
    public string Name { get; set; } = "Layout";
    public List<HudWidgetConfig> Widgets { get; set; } = new();
    public List<string> Cars { get; set; } = new();
    public List<string> Classes { get; set; } = new();
    public List<string> Sessions { get; set; } = new();
    public string? Hotkey { get; set; }

    public bool ShowsIn(string session)
    {
        if (Sessions.Count == 0) return true;
        foreach (var s in Sessions)
            if (string.Equals(s, session, StringComparison.OrdinalIgnoreCase)) return true;
        return false;
    }

    public HudLayout Copy(string name) => new()
    {
        Name = name,
        Widgets = Widgets.Select(w => w.Copy()).ToList(),
    };
}

public sealed class HudWidgetConfig
{
    public const double MinSize = 30, MaxSize = 4000;

    public string Id { get; set; } = "";

    public string Kind { get; set; } = "";

    public string? Name { get; set; }

    public bool Enabled { get; set; } = true;

    public string Monitor { get; set; } = "primary";

    public HudAnchor Anchor { get; set; } = HudAnchor.TopLeft;

    public double X { get; set; }
    public double Y { get; set; }

    public double W { get; set; } = 300;
    public double H { get; set; } = 200;

    public const double MinScale = 0.5, MaxScale = 3;

    public double Scale { get; set; } = 1;

    public double ScreenHeight { get; set; }

    public bool Locked { get; set; }

    public int Opacity { get; set; } = 100;

    public int UpdateHz { get; set; }

    public List<string> Sessions { get; set; } = new();

    public bool HideInReplay { get; set; } = true;

    public bool? OnlyWhenNeeded { get; set; }

    public bool OnlyOnTrack { get; set; }

    public int? Background { get; set; }

    public string? Font { get; set; }

    public string? Hotkey { get; set; }

    public const double VrReach = 2, MinVrDistance = 0.2, MaxVrDistance = 3, MinVrWidth = 0.05, MaxVrWidth = 2, MinVrHeight = 0.02, MaxVrHeight = 2, MaxVrAngle = 80;

    public HudVrPlacement Vr { get; set; }

    public double VrX { get; set; }

    public double VrY { get; set; }

    public double VrDistance { get; set; } = 1;

    public double VrWidth { get; set; }

    public double VrHeight { get; set; }

    public double VrTurn { get; set; }

    public double VrTilt { get; set; }

    public bool VrCurve { get; set; }

    public bool VrOnly { get; set; }

    public int VrGroup { get; set; }

    public int ScreenGroup { get; set; }

    public bool KeepInFocus { get; set; }

    public Dictionary<string, string> Options { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    public List<HudWidgetConfig>? Parts { get; set; }

    public bool Hidden { get; set; }

    public string? Group { get; set; }

    public string? ShowWhen { get; set; }

    public string? RuleSource { get; set; }

    public bool RuleAbove { get; set; }

    public double RuleValue { get; set; } = 3;

    public string? ResizeWith { get; set; }

    public string? Fill { get; set; }

    public string? Clip { get; set; }

    public string? ColorWhen { get; set; }

    public string? ColorSource { get; set; }

    public bool ColorAbove { get; set; } = true;

    public double ColorValue { get; set; } = 0.5;

    public string? ColorOn { get; set; }

    public string? ColorTone { get; set; }

    public string? Animate { get; set; }

    public string? AnimateOn { get; set; }

    public string? AnimateSource { get; set; }

    public string? Enter { get; set; }

    public string? Exit { get; set; }

    public const int MinMotionMs = 100, MaxMotionMs = 1000, DefaultMotionMs = 300;

    public int MotionMs { get; set; } = DefaultMotionMs;

    public bool Still { get; set; }

    public bool Roll { get; set; }

    public const int MaxIdleDim = 120, MinIdleTo = 10, MaxIdleTo = 80;

    public int IdleDim { get; set; }

    public int IdleTo { get; set; } = 40;

    public HudUnits? UnitsSpeed { get; set; }

    public HudUnits? UnitsTemp { get; set; }

    public HudUnits? UnitsFuel { get; set; }

    public HudUnits? UnitsPressure { get; set; }

    public const int MaxRules = 3;

    public List<HudValueRule>? Rules { get; set; }

    public const int MaxPages = 6;

    public int Page { get; set; }

    public List<HudWidgetPage>? Pages { get; set; }

    public string? PageHotkey { get; set; }

    public const int MaxPaintColors = 4;

    public List<string>? PaintColors { get; set; }

    public string? PaintName { get; set; }

    public double CropX { get; set; }
    public double CropY { get; set; }
    public double CropW { get; set; }
    public double CropH { get; set; }
    public double FullW { get; set; }
    public double FullH { get; set; }

    [System.Text.Json.Serialization.JsonIgnore]
    public bool Cropped => CropW > 0 && CropH > 0 && FullW > 0 && FullH > 0;

    public const int MaxParts = 24;
    public const double MinPart = 0.02;

    public static string NewId(string kind) => $"{(string.IsNullOrEmpty(kind) ? "widget" : kind)}-{Guid.NewGuid().ToString("N")[..6]}";

    public void Clamp()
    {
        W = double.IsFinite(W) ? Math.Clamp(W, MinSize, MaxSize) : 300;
        H = double.IsFinite(H) ? Math.Clamp(H, MinSize, MaxSize) : 200;
        X = double.IsFinite(X) ? Math.Clamp(X, -MaxSize, MaxSize) : 0;
        Y = double.IsFinite(Y) ? Math.Clamp(Y, -MaxSize, MaxSize) : 0;
        ScreenHeight = double.IsFinite(ScreenHeight) && ScreenHeight > 0 ? Math.Clamp(ScreenHeight, MinSize, MaxSize) : 0;
        Scale = double.IsFinite(Scale) && Scale > 0 ? Math.Round(Math.Clamp(Scale, MinScale, MaxScale), 3) : 1;
        Opacity = Math.Clamp(Opacity, 20, 100);
        if (Background is { } bg) Background = Math.Clamp(bg, 0, 100);
        Font = SimRacing.Hud.HudFonts.Known(Font);
        UpdateHz = Math.Clamp(UpdateHz, 0, 60);
        Monitor = string.IsNullOrWhiteSpace(Monitor) ? "primary" : Monitor;
        if (string.IsNullOrWhiteSpace(Hotkey)) Hotkey = null;
        if (!Enum.IsDefined(Vr)) Vr = HudVrPlacement.Off;
        VrX = double.IsFinite(VrX) ? Math.Clamp(VrX, -VrReach, VrReach) : 0;
        VrY = double.IsFinite(VrY) ? Math.Clamp(VrY, -VrReach, VrReach) : 0;
        VrDistance = double.IsFinite(VrDistance) ? Math.Clamp(VrDistance, MinVrDistance, MaxVrDistance) : 1;
        VrWidth = double.IsFinite(VrWidth) && VrWidth > 0 ? Math.Clamp(VrWidth, MinVrWidth, MaxVrWidth) : 0;
        VrHeight = double.IsFinite(VrHeight) && VrHeight > 0 ? Math.Clamp(VrHeight, MinVrHeight, MaxVrHeight) : 0;
        VrTurn = double.IsFinite(VrTurn) ? Math.Clamp(VrTurn, -MaxVrAngle, MaxVrAngle) : 0;
        VrTilt = double.IsFinite(VrTilt) ? Math.Clamp(VrTilt, -MaxVrAngle, MaxVrAngle) : 0;
        VrGroup = Math.Clamp(VrGroup, 0, SimRacing.Hud.Vr.VrGroups.Count);
        ScreenGroup = Math.Clamp(ScreenGroup, 0, SimRacing.Hud.ScreenGroups.Count);
        Sessions = (Sessions ?? new()).Where(s => !string.IsNullOrWhiteSpace(s)).Select(RaceHudSettings.SessionKind).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var options = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (k, v) in Options ?? new()) if (k is not null && v is not null) options[k] = v;
        Options = options;
        if (Parts is not null)
        {
            Parts = Parts.Where(p => p is not null && !string.IsNullOrWhiteSpace(p.Kind) && !string.Equals(p.Kind, Kind, StringComparison.OrdinalIgnoreCase)).Take(MaxParts).ToList();
            foreach (var part in Parts) part.ClampPart();
            SimRacing.Hud.Widgets.CreatorGroups.Tidy(Parts);
        }
        ClampLook();
        ClampMotion();
        if (string.IsNullOrWhiteSpace(PageHotkey)) PageHotkey = null;
        if (Pages is not null)
        {
            Pages = Pages.Where(p => p is not null).Take(MaxPages).ToList();
            foreach (var page in Pages) page.Clean();
            if (Pages.Count == 0) Pages = null;
        }
        if (PaintColors is not null)
        {
            PaintColors = PaintColors.Where(c => SimRacing.Hud.Widgets.PaintColors.Parse(c) is not null).Select(c => c.Trim()).Take(MaxPaintColors).ToList();
            if (PaintColors.Count == 0) PaintColors = null;
        }
        PaintName = PaintColors is null || string.IsNullOrWhiteSpace(PaintName) ? null : PaintName.Trim();
        Clip = null;
        Group = null;
        Page = 0;
        Animate = AnimateOn = AnimateSource = null;
        ColorWhen = ColorSource = ColorOn = ColorTone = null;
        CropX = CropY = CropW = CropH = FullW = FullH = 0;
    }

    private void ClampMotion()
    {
        Enter = SimRacing.Hud.HudMotion.KnownEnter(Enter);
        Exit = SimRacing.Hud.HudMotion.KnownExit(Exit);
        MotionMs = Math.Clamp(MotionMs, MinMotionMs, MaxMotionMs);
        IdleDim = IdleDim <= 0 ? 0 : Math.Clamp(IdleDim, 3, MaxIdleDim);
        IdleTo = Math.Clamp(IdleTo, MinIdleTo, MaxIdleTo);
        if (UnitsSpeed is { } speed && !Enum.IsDefined(speed)) UnitsSpeed = null;
        if (UnitsTemp is { } temp && !Enum.IsDefined(temp)) UnitsTemp = null;
        if (UnitsFuel is { } fuel && !Enum.IsDefined(fuel)) UnitsFuel = null;
        if (UnitsPressure is { } pressure && !Enum.IsDefined(pressure)) UnitsPressure = null;
        if (Rules is not null)
        {
            Rules = Rules.Where(r => r is not null).Take(MaxRules).ToList();
            foreach (var rule in Rules) rule.Clean();
            if (Rules.Count == 0) Rules = null;
        }
    }

    private void ClampLook()
    {
        Fill = SimRacing.Hud.Widgets.PartRules.Known(SimRacing.Hud.Widgets.PartRules.Fills, Fill);
    }

    public void ClampPart()
    {
        Parts = null;
        Hotkey = null;
        if (string.IsNullOrWhiteSpace(Id)) Id = NewId(Kind);
        W = double.IsFinite(W) ? Math.Clamp(W, MinPart, 1) : 0.5;
        H = double.IsFinite(H) ? Math.Clamp(H, MinPart, 1) : 0.5;
        X = double.IsFinite(X) ? Math.Clamp(X, 0, 1 - W) : 0;
        Y = double.IsFinite(Y) ? Math.Clamp(Y, 0, 1 - H) : 0;
        if (Background is { } bg) Background = Math.Clamp(bg, 0, 100);
        Font = SimRacing.Hud.HudFonts.Known(Font);
        var options = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (k, v) in Options ?? new()) if (k is not null && v is not null) options[k] = v;
        Options = options;
        ClampLook();
        Pages = null;
        PageHotkey = null;
        PaintColors = null;
        PaintName = null;
        Group = string.IsNullOrWhiteSpace(Group) ? null : Group.Trim();
        Page = Math.Clamp(Page, 0, MaxPages);
        Clip = SimRacing.Hud.Widgets.PartRules.Known(SimRacing.Hud.Widgets.PartRules.Clips, Clip);
        Animate = SimRacing.Hud.Widgets.PartRules.Known(SimRacing.Hud.Widgets.PartRules.Animations, Animate);
        AnimateOn = Animate is null ? null : SimRacing.Hud.Widgets.PartRules.Known(SimRacing.Hud.Widgets.PartRules.Triggers, AnimateOn);
        AnimateSource = AnimateOn == "change" && !string.IsNullOrWhiteSpace(AnimateSource) ? AnimateSource : null;
        ColorWhen = SimRacing.Hud.Widgets.PartRules.Known(SimRacing.Hud.Widgets.PartRules.ColorRules, ColorWhen);
        ColorOn = ColorWhen is null ? null : SimRacing.Hud.Widgets.PartRules.Known(SimRacing.Hud.Widgets.PartRules.ColorTargets, ColorOn);
        ColorTone = ColorWhen is null ? null : SimRacing.Hud.Widgets.PartRules.Known(SimRacing.Hud.Widgets.PartRules.ColorTones, ColorTone);
        ColorSource = ColorWhen == "value" && !string.IsNullOrWhiteSpace(ColorSource) ? ColorSource : null;
        if (!double.IsFinite(ColorValue)) ColorValue = 0.5;
        if (Cropped && double.IsFinite(CropX + CropY + CropW + CropH + FullW + FullH))
        {
            FullW = Math.Clamp(FullW, MinSize, MaxSize);
            FullH = Math.Clamp(FullH, MinSize, MaxSize);
            CropW = Math.Clamp(CropW, 0.01, 1);
            CropH = Math.Clamp(CropH, 0.01, 1);
            CropX = Math.Clamp(CropX, 0, 1 - CropW);
            CropY = Math.Clamp(CropY, 0, 1 - CropH);
        }
        else CropX = CropY = CropW = CropH = FullW = FullH = 0;
    }

    public HudWidgetConfig Copy()
    {
        var copy = (HudWidgetConfig)MemberwiseClone();
        copy.Hotkey = null;
        copy.Sessions = new List<string>(Sessions);
        copy.Options = new Dictionary<string, string>(Options, StringComparer.OrdinalIgnoreCase);
        copy.Parts = Parts?.Select(p => p.Copy()).ToList();
        copy.PageHotkey = null;
        copy.Pages = Pages?.Select(p => new HudWidgetPage { Name = p.Name, When = p.When }).ToList();
        copy.PaintColors = PaintColors is null ? null : new List<string>(PaintColors);
        copy.Rules = Rules?.Select(r => r.Copy()).ToList();
        return copy;
    }
}

public sealed class HudValueRule
{
    public string Source { get; set; } = "fuelLaps";

    public bool Above { get; set; }

    public double Limit { get; set; } = 3;

    public string Target { get; set; } = "text";

    public string Tone { get; set; } = "warn";

    public string? Color { get; set; }

    public void Clean()
    {
        Source = SimRacing.Hud.Widgets.PartRules.SourceOf(Source).Id;
        if (!double.IsFinite(Limit)) Limit = 0;
        Limit = Math.Round(Math.Clamp(Limit, -100000, 100000), 3);
        Target = SimRacing.Hud.Widgets.ValueRules.KnownTarget(Target);
        Tone = SimRacing.Hud.Widgets.ValueRules.KnownTone(Tone);
        Color = SimRacing.Hud.HudOptions.ParseColor(Color?.Trim()) is { } rgb ? "#" + rgb.ToString("X6", System.Globalization.CultureInfo.InvariantCulture) : null;
    }

    public HudValueRule Copy() => (HudValueRule)MemberwiseClone();
}

public sealed class HudWidgetPage
{
    public const int NameLength = 24;

    public string Name { get; set; } = "";

    public string? When { get; set; }

    public void Clean()
    {
        Name = (Name ?? "").Trim();
        if (Name.Length > NameLength) Name = Name[..NameLength].TrimEnd();
        When = SimRacing.Hud.Widgets.PartRules.Known(SimRacing.Hud.Widgets.CustomPages.Situations, When);
    }
}

public sealed class TrackNote
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Track { get; set; } = "";
    public string Config { get; set; } = "";
    public string? Car { get; set; }
    public double? Pct { get; set; }
    public string? Turn { get; set; }
    public string Text { get; set; } = "";
    public string? Tag { get; set; }

    public const string Brake = "brake", Lift = "lift", Kerb = "kerb", Bump = "bump", Gear = "gear";
    public static readonly string[] Tags = { Brake, Lift, Kerb, Bump, Gear };

    public bool Matches(string track, string config, string car) =>
        string.Equals(Track, track.Trim(), StringComparison.OrdinalIgnoreCase) && string.Equals(Config, config.Trim(), StringComparison.OrdinalIgnoreCase)
        && (Car is null || string.Equals(Car, car.Trim(), StringComparison.OrdinalIgnoreCase));

    public void Clean()
    {
        Track = (Track ?? "").Trim();
        Config = (Config ?? "").Trim();
        Car = string.IsNullOrWhiteSpace(Car) ? null : Car.Trim();
        Text = (Text ?? "").Trim();
        if (Text.Length > RaceHudSettings.NoteLength) Text = Text[..RaceHudSettings.NoteLength].TrimEnd();
        Pct = Pct is { } p && double.IsFinite(p) ? p - Math.Floor(p) : null;
        Turn = Pct is null || string.IsNullOrWhiteSpace(Turn) ? null : Turn.Trim();
        Tag = Tag is { } tag && Array.IndexOf(Tags, tag.Trim().ToLowerInvariant()) is >= 0 and var at ? Tags[at] : null;
    }
}

public sealed class HudLayoutRule
{
    public string Layout { get; set; } = "";
    public string? Session { get; set; }
    public string? Car { get; set; }
    public string? Track { get; set; }
    public string? Class { get; set; }
}

public sealed partial class HudAppearance
{
    public const string DefaultColors = "Default", ClassicColors = "Classic", AppColors = "App", CustomColors = "Custom";

    public ThemeColors? Classic { get; set; }

    public string Colors { get; set; } = DefaultColors;

    public ThemeColors Custom { get; set; } = new();

    public int Background { get; set; } = 100;

    public int FontScale { get; set; } = 100;

    public HudDensity Density { get; set; } = HudDensity.Compact;

    public const int DefaultCorner = 0;

    public int Corner { get; set; } = DefaultCorner;

    public bool ReducedMotion { get; set; }

    public bool Outline { get; set; } = false;

    public string Font { get; set; } = SimRacing.Hud.HudFonts.Saira;

    public static string? KnownColors(string? colors) => colors?.Trim() switch
    {
        null or "" => null,
        var c when string.Equals(c, DefaultColors, StringComparison.OrdinalIgnoreCase) => DefaultColors,
        var c when string.Equals(c, ClassicColors, StringComparison.OrdinalIgnoreCase) => ClassicColors,
        var c when string.Equals(c, AppColors, StringComparison.OrdinalIgnoreCase) => AppColors,
        var c when string.Equals(c, CustomColors, StringComparison.OrdinalIgnoreCase) => CustomColors,
        var c => SimRacing.Hud.HudThemes.Known(c),
    };

    public void KeepClassic()
    {
        string? was = KnownColors(Colors);
        Classic = was == CustomColors ? Custom?.Copy() : SimRacing.Hud.HudThemes.Seeds(was)?.Copy();
        Colors = ClassicColors;
    }

    public void Clamp()
    {
        Colors = KnownColors(Colors) ?? DefaultColors;
        Custom = SimRacing.Hud.HudThemes.Cleaned(Custom);
        Classic = Classic is null ? null : SimRacing.Hud.HudThemes.Cleaned(Classic);
        Font = SimRacing.Hud.HudFonts.Known(Font) ?? SimRacing.Hud.HudFonts.Saira;
        Background = Math.Clamp(Background, 0, 100);
        FontScale = 100;
        Density = HudDensity.Compact;
        ReducedMotion = false;
        Corner = Math.Clamp(Corner, 0, 24);
        CleanOverlayLooks();
    }
}

public enum FuelSafety { Aggressive, Balanced, Conservative }

public sealed class HudFuelSettings
{
    public int Window { get; set; } = 5;

    public FuelSafety Safety { get; set; } = FuelSafety.Balanced;

    public double MarginLaps { get; set; } = 0.5;

    public double ReserveLiters { get; set; }

    public double ExtraPercent { get; set; }

    public double ExtraKm { get; set; }

    public double MaxStintMinutes { get; set; }

    public double PitLaneLossSeconds { get; set; } = 25;

    public bool PitExitByLeague { get; set; } = true;

    public void Clamp()
    {
        Window = Math.Clamp(Window, 1, 30);
        MarginLaps = double.IsFinite(MarginLaps) ? Math.Clamp(MarginLaps, 0, 10) : 0.5;
        ReserveLiters = double.IsFinite(ReserveLiters) ? Math.Clamp(ReserveLiters, 0, 50) : 0;
        ExtraPercent = double.IsFinite(ExtraPercent) ? Math.Clamp(ExtraPercent, 0, 25) : 0;
        ExtraKm = double.IsFinite(ExtraKm) ? Math.Clamp(ExtraKm, 0, 50) : 0;
        MaxStintMinutes = double.IsFinite(MaxStintMinutes) ? Math.Clamp(MaxStintMinutes, 0, 600) : 0;
        PitLaneLossSeconds = double.IsFinite(PitLaneLossSeconds) ? Math.Clamp(PitLaneLossSeconds, 0, 300) : 25;
    }
}

public sealed class HudAlertSetting
{
    public bool? Enabled { get; set; }
    public double? Cooldown { get; set; }
    public double? Threshold { get; set; }
    public double? Duration { get; set; }
    public string? Text { get; set; }
    public double? PressureMin { get; set; }
    public double? PressureMax { get; set; }
    public double? TempMin { get; set; }
    public double? TempMax { get; set; }

    public void Normalize()
    {
        Text = SimRacing.Race.AlertText.Clean(Text);
        PressureMin = Range(PressureMin, 1000);
        PressureMax = Range(PressureMax, 1000);
        TempMin = Range(TempMin, 300);
        TempMax = Range(TempMax, 300);
    }

    private static double? Range(double? v, double most) => v is { } x && double.IsFinite(x) && x > 0 ? Math.Min(x, most) : null;
}
