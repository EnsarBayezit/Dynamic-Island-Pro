using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

enum BackgroundMode
{
    Transparent,
    FrostedGlass,
    PureBlack,
    MatteBlack,
    PureWhite,
    SoftLight,
    SoftDark,
    MidnightBlue,
    OceanDepth,
    SunsetGlow,
    ForestDark,
    AdaptiveAlbum,
    CustomColor
}

enum IdleThemeStyle
{
    NightCat,
    SunsetPeaks,
    Aurora,
    CyberGrid,
    Minimal,
    CustomImage
}

enum MediaLayoutMode
{
    Standard,
    Compact,
    LargeCover
}

enum CoverShape
{
    Rounded,
    Circle,
    Sharp
}

enum ExpandTrigger
{
    Hover,
    Click
}

enum AnimationPreset
{
    Fast,
    Balanced,
    Smooth
}

class IslandSettings
{
    // Görünüm & Arka Plan
    public BackgroundMode BackgroundMode { get; set; } = BackgroundMode.FrostedGlass;
    public double BackgroundOpacity { get; set; } = 0.88;
    public string CustomBackgroundHex { get; set; } = "#1A1E2B";
    public string AccentHex { get; set; } = "#D97757";
    public bool UseDynamicAccent { get; set; } = true;
    public double BorderOpacity { get; set; } = 0.18;
    public bool ShowShadow { get; set; } = true;

    // Ana Ekran (Müzik Yokken / Idle)
    public IdleThemeStyle IdleTheme { get; set; } = IdleThemeStyle.NightCat;
    public string CustomIdleImagePath { get; set; } = "";
    public double CustomIdleImageDim { get; set; } = 0.35;
    public bool IdleShowMascot { get; set; } = true;
    public bool IdleShowDate { get; set; } = true;
    public bool IdleShowSeconds { get; set; } = false;
    public bool IdleUse12Hour { get; set; } = false;

    // Müzik / Medya Bölümü
    public MediaLayoutMode MediaLayout { get; set; } = MediaLayoutMode.Standard;
    public CoverShape MediaCoverShape { get; set; } = CoverShape.Rounded;
    public bool MediaUseAlbumTint { get; set; } = true;
    public bool MediaShowLyrics { get; set; } = true;
    public bool MediaShowVisualizer { get; set; } = true;
    public bool MediaShowProgress { get; set; } = true;
    public bool MediaShowSourceSwitcher { get; set; } = true;
    public bool MediaShowAppBadge { get; set; } = true;
    public bool MediaShowLyricToggle { get; set; } = true;
    public bool MediaMarqueeTitle { get; set; } = true;

    // Boyut, Konum & Davranış
    public double CollapsedWidth { get; set; } = 156;
    public double CollapsedActiveWidth { get; set; } = 248;
    public double CollapsedHeight { get; set; } = 34;
    public double ExpandedWidth { get; set; } = 436;
    public double ExpandedHeight { get; set; } = 168;
    public double ExpandedCornerRadius { get; set; } = 28;
    public double TopMargin { get; set; } = 8;
    public double HorizontalOffset { get; set; } = 0;
    public ExpandTrigger Trigger { get; set; } = ExpandTrigger.Hover;
    public AnimationPreset AnimationSpeed { get; set; } = AnimationPreset.Balanced;
    public bool BounceAnimation { get; set; } = true;
    public bool HideInFullscreen { get; set; } = true;

    // Sistem & Modüller
    public bool ShowAlerts { get; set; } = true;
    public bool ShowClips { get; set; } = true;
    public bool ShowDots { get; set; } = true;
    public bool[] EnabledPages { get; set; } = { true, true, true, true, true, true, true };

    static readonly string SettingsDir = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DynamicIsland");
    static readonly string SettingsPath = Path.Combine(SettingsDir, "settings.json");

    static readonly JsonSerializerOptions JsonOpts = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }
    };

    public static IslandSettings Load()
    {
        try
        {
            if (File.Exists(SettingsPath))
            {
                var loaded = JsonSerializer.Deserialize<IslandSettings>(File.ReadAllText(SettingsPath), JsonOpts);
                if (loaded != null) { loaded.Clamp(); return loaded; }
            }
        }
        catch { }
        var def = new IslandSettings();
        def.Clamp();
        return def;
    }

    public void Save()
    {
        try
        {
            Clamp();
            Directory.CreateDirectory(SettingsDir);
            File.WriteAllText(SettingsPath, JsonSerializer.Serialize(this, JsonOpts));
        }
        catch { }
    }

    public void Clamp()
    {
        BackgroundOpacity = Math.Clamp(BackgroundOpacity, 0.18, 1.0);
        BorderOpacity = Math.Clamp(BorderOpacity, 0.0, 0.65);
        CustomIdleImageDim = Math.Clamp(CustomIdleImageDim, 0.0, 0.85);
        CollapsedWidth = Math.Clamp(CollapsedWidth, 110, 260);
        CollapsedActiveWidth = Math.Clamp(CollapsedActiveWidth, Math.Max(CollapsedWidth + 20, 170), 350);
        CollapsedHeight = Math.Clamp(CollapsedHeight, 26, 48);
        ExpandedWidth = Math.Clamp(ExpandedWidth, 340, 580);
        ExpandedHeight = Math.Clamp(ExpandedHeight, 138, 240);
        ExpandedCornerRadius = Math.Clamp(ExpandedCornerRadius, 10, 38);
        TopMargin = Math.Clamp(TopMargin, 0, 48);
        HorizontalOffset = Math.Clamp(HorizontalOffset, -600, 600);
        if (EnabledPages == null || EnabledPages.Length != 7)
            EnabledPages = new[] { true, true, true, true, true, true, true };
        EnabledPages[0] = true; // Ana ekran / Medya her zaman aktif
        if (string.IsNullOrWhiteSpace(CustomBackgroundHex)) CustomBackgroundHex = "#1A1E2B";
        if (string.IsNullOrWhiteSpace(AccentHex)) AccentHex = "#D97757";
    }

    public int AnimationMs => AnimationSpeed switch
    {
        AnimationPreset.Fast => 180,
        AnimationPreset.Smooth => 380,
        _ => 270
    };

    public static string ModeLabel(BackgroundMode mode) => mode switch
    {
        BackgroundMode.Transparent => "Şeffaf (Cam)",
        BackgroundMode.FrostedGlass => "Buzlu Cam (Akrilik)",
        BackgroundMode.PureBlack => "Saf Siyah (AMOLED)",
        BackgroundMode.MatteBlack => "Mat Siyah",
        BackgroundMode.PureWhite => "Saf Beyaz",
        BackgroundMode.SoftLight => "Soft (Açık Pastel)",
        BackgroundMode.SoftDark => "Soft (Koyu Pastel)",
        BackgroundMode.MidnightBlue => "Gece Yarısı",
        BackgroundMode.OceanDepth => "Okyanus Derinliği",
        BackgroundMode.SunsetGlow => "Gün Batımı",
        BackgroundMode.ForestDark => "Orman Yeşili",
        BackgroundMode.AdaptiveAlbum => "Dinamik Albüm Rengi",
        BackgroundMode.CustomColor => "Özel Renk",
        _ => mode.ToString()
    };

    public static string IdleLabel(IdleThemeStyle style) => style switch
    {
        IdleThemeStyle.NightCat => "Gece Kedisi (Maskot & Tepeler)",
        IdleThemeStyle.SunsetPeaks => "Gün Batımı Dağları",
        IdleThemeStyle.Aurora => "Kuzey Işıkları (Aurora)",
        IdleThemeStyle.CyberGrid => "Siber Neon Izgara",
        IdleThemeStyle.Minimal => "Minimal Dijital",
        IdleThemeStyle.CustomImage => "Özel Arka Plan Görseli",
        _ => style.ToString()
    };

    public static string LayoutLabel(MediaLayoutMode mode) => mode switch
    {
        MediaLayoutMode.Standard => "Klasik Kart (Tam Özellikli)",
        MediaLayoutMode.Compact => "Kompakt Şerit",
        MediaLayoutMode.LargeCover => "Büyük Kapak Odaklı",
        _ => mode.ToString()
    };

    public static string CoverShapeLabel(CoverShape shape) => shape switch
    {
        CoverShape.Rounded => "Yuvarlatılmış Kare",
        CoverShape.Circle => "Daire (Plak)",
        CoverShape.Sharp => "Keskin Kare",
        _ => shape.ToString()
    };
}
