namespace TuitionManagement.Services;

/// <summary>One selectable colour theme. <see cref="Colors"/> holds a value for every key in Colors.xaml.</summary>
public sealed record ThemeOption(string Key, string Name, string Pack, bool IsDark, IReadOnlyDictionary<string, Color> Colors)
{
    // Swatches for the picker preview.
    public Color Sidebar => Colors["SidebarBackground"];
    public Color Primary => Colors["Primary"];
    public Color Background => Colors["AppBackground"];
    public Color Surface => Colors["Surface"];
    public Color Text => Colors["TextPrimary"];
    public Color Accent => Colors["Accent"];
}

/// <summary>
/// Switches the app's colour palette at runtime. Every colour in XAML is a DynamicResource, so
/// overriding the keys on Application.Resources recolours open screens immediately.
/// </summary>
public static class ThemeService
{
    private const string PreferenceKey = "app_theme";
    public const string DefaultKey = "ocean";

    public static event EventHandler<ThemeOption>? ThemeChanged;

    public static ThemeOption Current { get; private set; } = null!;

    public const string ClassicPack = "Classic";
    public const string SignaturePack = "Signature";

    // Base palettes must be declared before All: static fields initialise in declaration order.


    private static readonly Dictionary<string, string> LightBase = new()
    {
        ["Accent"] = "#F5B301", ["AccentDeep"] = "#B7791F", ["AccentText"] = "#0F172A",
        ["Surface"] = "#FFFFFF", ["SurfaceAlt"] = "#F8FAFC",
        ["TextPrimary"] = "#0F172A", ["TextSecondary"] = "#64748B", ["TextMuted"] = "#94A3B8",
        ["Border"] = "#E4E8EF", ["BorderStrong"] = "#CBD5E1",
        ["Success"] = "#16A34A", ["Warning"] = "#D97706", ["Danger"] = "#DC2626", ["DangerHover"] = "#B91C1C",
        ["SuccessSoft"] = "#EAF8EF", ["WarningSoft"] = "#FFF6E5", ["DangerSoft"] = "#FDEDED",
        ["AccentSoft"] = "#FEF5D7", ["AccentBorder"] = "#F3DE9C",
    };

    private static readonly Dictionary<string, string> DarkBase = new()
    {
        ["Accent"] = "#F5B301", ["AccentDeep"] = "#FACC15", ["AccentText"] = "#0F172A",
        ["TextPrimary"] = "#E5E9F0", ["TextSecondary"] = "#9AA6B8", ["TextMuted"] = "#64748B",
        ["Success"] = "#22C55E", ["Warning"] = "#F59E0B", ["Danger"] = "#F87171", ["DangerHover"] = "#EF4444",
        ["SuccessSoft"] = "#0F2E1E", ["WarningSoft"] = "#33240A", ["DangerSoft"] = "#3A1418",
        ["AccentSoft"] = "#2E260A", ["AccentBorder"] = "#5C4A12",
    };

    public static IReadOnlyList<ThemeOption> All { get; } = new[]
    {
        Light(ClassicPack, "ocean", "Ocean", new()
        {
            ["Primary"] = "#2563EB", ["PrimaryDark"] = "#1D4ED8",
            ["AppBackground"] = "#F4F6FA",
            ["SidebarBackground"] = "#0F1E3D", ["SidebarText"] = "#B9C6DD", ["SidebarHover"] = "#1E3160",
            ["SidebarSelected"] = "#233A70", ["MenuIcon"] = "#8EA2C6",
            ["PrimarySoft"] = "#EEF3FF", ["PrimaryBorder"] = "#D6E2FF",
            ["BrandGradientStart"] = "#0F1E3D", ["BrandGradientEnd"] = "#1E3A8A",
        }),
        Light(ClassicPack, "emerald", "Emerald", new()
        {
            ["Primary"] = "#059669", ["PrimaryDark"] = "#047857",
            ["AppBackground"] = "#F3F7F5",
            ["SidebarBackground"] = "#06302B", ["SidebarText"] = "#A9CBC2", ["SidebarHover"] = "#0B4540",
            ["SidebarSelected"] = "#0F554D", ["MenuIcon"] = "#7FB5A8",
            ["PrimarySoft"] = "#E7F7F1", ["PrimaryBorder"] = "#BFE8D9",
            ["BrandGradientStart"] = "#06302B", ["BrandGradientEnd"] = "#065F46",
        }),
        Light(ClassicPack, "royal", "Royal Violet", new()
        {
            ["Primary"] = "#7C3AED", ["PrimaryDark"] = "#6D28D9",
            ["AppBackground"] = "#F6F4FA",
            ["SidebarBackground"] = "#1E1240", ["SidebarText"] = "#C4B8E3", ["SidebarHover"] = "#2E1D5C",
            ["SidebarSelected"] = "#3B2675", ["MenuIcon"] = "#A797D1",
            ["PrimarySoft"] = "#F3EEFF", ["PrimaryBorder"] = "#DDD0FB",
            ["BrandGradientStart"] = "#1E1240", ["BrandGradientEnd"] = "#4C1D95",
        }),
        Light(ClassicPack, "rose", "Rose", new()
        {
            ["Primary"] = "#E11D48", ["PrimaryDark"] = "#BE123C",
            ["AppBackground"] = "#FAF5F6",
            ["SidebarBackground"] = "#3B0A1A", ["SidebarText"] = "#E3BAC6", ["SidebarHover"] = "#561229",
            ["SidebarSelected"] = "#6B1733", ["MenuIcon"] = "#C98FA2",
            ["PrimarySoft"] = "#FFEEF2", ["PrimaryBorder"] = "#FBCFDA",
            ["BrandGradientStart"] = "#3B0A1A", ["BrandGradientEnd"] = "#9F1239",
        }),
        Dark(ClassicPack, "midnight", "Midnight", new()
        {
            ["Primary"] = "#3B82F6", ["PrimaryDark"] = "#2563EB",
            ["AppBackground"] = "#0B1120", ["Surface"] = "#141C2F", ["SurfaceAlt"] = "#18223A",
            ["SidebarBackground"] = "#070C18", ["SidebarText"] = "#94A3B8", ["SidebarHover"] = "#151F36",
            ["SidebarSelected"] = "#1E2A47", ["MenuIcon"] = "#64748B",
            ["Border"] = "#24304A", ["BorderStrong"] = "#334155",
            ["PrimarySoft"] = "#172554", ["PrimaryBorder"] = "#1E3A8A",
            ["BrandGradientStart"] = "#070C18", ["BrandGradientEnd"] = "#1E3A8A",
        }),
        Dark(ClassicPack, "graphite", "Graphite", new()
        {
            ["Primary"] = "#0D9488", ["PrimaryDark"] = "#0F766E",
            ["AppBackground"] = "#111214", ["Surface"] = "#1A1C1F", ["SurfaceAlt"] = "#202327",
            ["SidebarBackground"] = "#0A0B0C", ["SidebarText"] = "#A1A1AA", ["SidebarHover"] = "#1C1E22",
            ["SidebarSelected"] = "#26292E", ["MenuIcon"] = "#71717A",
            ["Border"] = "#2A2D31", ["BorderStrong"] = "#3F3F46",
            ["PrimarySoft"] = "#0F2F2C", ["PrimaryBorder"] = "#134E4A",
            ["BrandGradientStart"] = "#0A0B0C", ["BrandGradientEnd"] = "#134E4A",
        }),

        // ================= Signature pack =================
        Light(SignaturePack, "sunset", "Sunset", new()
        {
            ["Primary"] = "#EA580C", ["PrimaryDark"] = "#C2410C",
            ["Accent"] = "#FBBF24", ["AccentDeep"] = "#B45309",
            ["AppBackground"] = "#FBF6F1", ["SurfaceAlt"] = "#FDF9F5", ["Border"] = "#F0E4D8", ["BorderStrong"] = "#E2CDB8",
            ["SidebarBackground"] = "#2A1306", ["SidebarText"] = "#E7C6AE", ["SidebarHover"] = "#43200C",
            ["SidebarSelected"] = "#562A10", ["MenuIcon"] = "#C99A78",
            ["PrimarySoft"] = "#FFF1E8", ["PrimaryBorder"] = "#FDD5BC",
            ["BrandGradientStart"] = "#2A1306", ["BrandGradientEnd"] = "#C2410C",
        }),
        Light(SignaturePack, "sky", "Sky", new()
        {
            ["Primary"] = "#0284C7", ["PrimaryDark"] = "#0369A1",
            ["Accent"] = "#38BDF8", ["AccentDeep"] = "#0369A1",
            ["AppBackground"] = "#EFF6FB", ["SurfaceAlt"] = "#F5FAFD", ["Border"] = "#DCE9F2", ["BorderStrong"] = "#BFD5E4",
            ["SidebarBackground"] = "#082F49", ["SidebarText"] = "#B3D4EA", ["SidebarHover"] = "#0C4064",
            ["SidebarSelected"] = "#0E4D78", ["MenuIcon"] = "#7FB2D4",
            ["PrimarySoft"] = "#E6F4FC", ["PrimaryBorder"] = "#BAE0F5",
            ["BrandGradientStart"] = "#082F49", ["BrandGradientEnd"] = "#0369A1",
        }),
        Light(SignaturePack, "mocha", "Mocha", new()
        {
            ["Primary"] = "#92400E", ["PrimaryDark"] = "#78350F",
            ["Accent"] = "#D6A15A", ["AccentDeep"] = "#92400E",
            ["AppBackground"] = "#F6F1EC", ["Surface"] = "#FFFDFB", ["SurfaceAlt"] = "#FAF5F0",
            ["TextPrimary"] = "#1F1611", ["TextSecondary"] = "#6E5D51", ["TextMuted"] = "#A3917F",
            ["Border"] = "#EADFD4", ["BorderStrong"] = "#D8C6B4",
            ["SidebarBackground"] = "#2B1D16", ["SidebarText"] = "#D9C4B2", ["SidebarHover"] = "#3D2A20",
            ["SidebarSelected"] = "#4E3628", ["MenuIcon"] = "#B39881",
            ["PrimarySoft"] = "#F8ECE2", ["PrimaryBorder"] = "#EBD2BD",
            ["BrandGradientStart"] = "#2B1D16", ["BrandGradientEnd"] = "#78350F",
        }),
        Light(SignaturePack, "saffron", "Saffron", new()
        {
            ["Primary"] = "#B45309", ["PrimaryDark"] = "#92400E",
            ["Accent"] = "#F59E0B", ["AccentDeep"] = "#B45309",
            ["AppBackground"] = "#FAF8F3", ["SurfaceAlt"] = "#FCFBF7", ["Border"] = "#ECE6D8", ["BorderStrong"] = "#DCD2BC",
            ["SidebarBackground"] = "#1C1917", ["SidebarText"] = "#D6D3D1", ["SidebarHover"] = "#2C2724",
            ["SidebarSelected"] = "#3A332E", ["MenuIcon"] = "#A8A29E",
            ["PrimarySoft"] = "#FEF3E2", ["PrimaryBorder"] = "#FBD9A8",
            ["BrandGradientStart"] = "#1C1917", ["BrandGradientEnd"] = "#92400E",
        }),
        Dark(SignaturePack, "forest", "Forest Night", new()
        {
            ["Primary"] = "#16A34A", ["PrimaryDark"] = "#15803D",
            ["Accent"] = "#A3E635",
            ["AppBackground"] = "#0B1410", ["Surface"] = "#122019", ["SurfaceAlt"] = "#16271F",
            ["SidebarBackground"] = "#07100C", ["SidebarText"] = "#9DB8AA", ["SidebarHover"] = "#12221A",
            ["SidebarSelected"] = "#183024", ["MenuIcon"] = "#6B8A7A",
            ["TextPrimary"] = "#E3EEE8", ["TextSecondary"] = "#97AFA2", ["TextMuted"] = "#62786C",
            ["Border"] = "#1F3529", ["BorderStrong"] = "#2C4A3A",
            ["PrimarySoft"] = "#0F2F1D", ["PrimaryBorder"] = "#166534",
            ["BrandGradientStart"] = "#07100C", ["BrandGradientEnd"] = "#166534",
        }),
        Dark(SignaturePack, "plum", "Plum Night", new()
        {
            ["Primary"] = "#9333EA", ["PrimaryDark"] = "#7E22CE",
            ["Accent"] = "#F0ABFC",
            ["AppBackground"] = "#130E1B", ["Surface"] = "#1C1628", ["SurfaceAlt"] = "#221B31",
            ["SidebarBackground"] = "#0C0812", ["SidebarText"] = "#B9A9CF", ["SidebarHover"] = "#1C1429",
            ["SidebarSelected"] = "#281C3B", ["MenuIcon"] = "#8A7BA3",
            ["TextPrimary"] = "#EDE7F6", ["TextSecondary"] = "#A99CBE", ["TextMuted"] = "#716489",
            ["Border"] = "#2D2340", ["BorderStrong"] = "#3E3157",
            ["PrimarySoft"] = "#2A1745", ["PrimaryBorder"] = "#581C87",
            ["BrandGradientStart"] = "#0C0812", ["BrandGradientEnd"] = "#581C87",
        }),
        Dark(SignaturePack, "crimson", "Crimson Night", new()
        {
            ["Primary"] = "#E11D48", ["PrimaryDark"] = "#BE123C",
            ["Accent"] = "#FB7185",
            ["AppBackground"] = "#140C0E", ["Surface"] = "#1E1316", ["SurfaceAlt"] = "#25181C",
            ["SidebarBackground"] = "#0C0608", ["SidebarText"] = "#C9A9B1", ["SidebarHover"] = "#1E1014",
            ["SidebarSelected"] = "#2E161D", ["MenuIcon"] = "#97727C",
            ["TextPrimary"] = "#F3E8EA", ["TextSecondary"] = "#B79CA3", ["TextMuted"] = "#7D646A",
            ["Border"] = "#33202A", ["BorderStrong"] = "#4A2E38",
            ["PrimarySoft"] = "#3A1220", ["PrimaryBorder"] = "#881337",
            ["BrandGradientStart"] = "#0C0608", ["BrandGradientEnd"] = "#881337",
        }),
        Dark(SignaturePack, "arctic", "Arctic", new()
        {
            ["Primary"] = "#5E81AC", ["PrimaryDark"] = "#4C6A91",
            ["Accent"] = "#88C0D0",
            ["AppBackground"] = "#2E3440", ["Surface"] = "#3B4252", ["SurfaceAlt"] = "#434C5E",
            ["SidebarBackground"] = "#242933", ["SidebarText"] = "#C5CCD8", ["SidebarHover"] = "#2F3644",
            ["SidebarSelected"] = "#3A4353", ["MenuIcon"] = "#8F9BB0",
            ["TextPrimary"] = "#ECEFF4", ["TextSecondary"] = "#B4BCCB", ["TextMuted"] = "#8790A2",
            ["Border"] = "#4C566A", ["BorderStrong"] = "#5B6579",
            ["Success"] = "#A3BE8C", ["Warning"] = "#EBCB8B", ["Danger"] = "#BF616A", ["DangerHover"] = "#A8545C",
            ["SuccessSoft"] = "#3A4A3F", ["WarningSoft"] = "#4A4636", ["DangerSoft"] = "#4A3439",
            ["PrimarySoft"] = "#3B4B63", ["PrimaryBorder"] = "#5E81AC",
            ["BrandGradientStart"] = "#242933", ["BrandGradientEnd"] = "#4C6A91",
        }),
    };

    /// <summary>Theme packs in display order, each with its themes.</summary>
    public static IReadOnlyList<IGrouping<string, ThemeOption>> Packs { get; } =
        All.GroupBy(t => t.Pack).ToList();

    /// <summary>Applies the saved theme (or the default). Call once at startup.</summary>
    public static void ApplySaved() => Apply(Preferences.Default.Get(PreferenceKey, DefaultKey), save: false);

    public static void Apply(string key, bool save = true)
    {
        var theme = All.FirstOrDefault(t => t.Key == key) ?? All[0];
        var app = Application.Current;
        if (app is null) return;

        foreach (var (name, color) in theme.Colors)
            app.Resources[name] = color;

        // Native pieces (date picker popups, scrollbars, context menus) follow the OS-level theme.
        app.UserAppTheme = theme.IsDark ? AppTheme.Dark : AppTheme.Light;

        Current = theme;
        if (save) Preferences.Default.Set(PreferenceKey, theme.Key);
        ThemeChanged?.Invoke(null, theme);
    }

    private static ThemeOption Light(string pack, string key, string name, Dictionary<string, string> overrides) =>
        Build(pack, key, name, false, LightBase, overrides);

    private static ThemeOption Dark(string pack, string key, string name, Dictionary<string, string> overrides) =>
        Build(pack, key, name, true, DarkBase, overrides);

    private static ThemeOption Build(string pack, string key, string name, bool dark,
        Dictionary<string, string> baseColors, Dictionary<string, string> overrides)
    {
        var merged = new Dictionary<string, Color>();
        foreach (var (k, v) in baseColors) merged[k] = Color.FromArgb(v);
        foreach (var (k, v) in overrides) merged[k] = Color.FromArgb(v);
        return new ThemeOption(key, name, pack, dark, merged);
    }
}
