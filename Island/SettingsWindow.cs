using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using Microsoft.Win32;

class SettingsWindow : Window
{
    readonly IslandSettings settings;
    readonly Action onChanged;
    readonly Action<bool> onPinPreview;
    readonly Action onPreviewIdle;
    readonly StackPanel navPanel = new();
    readonly ScrollViewer bodyScroll = new() { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Padding = new Thickness(20, 16, 20, 18) };
    readonly List<Border> navButtons = new();
    int activeTab;
    bool suppress;

    static readonly SolidColorBrush BgWindow = new(Color.FromRgb(17, 19, 25));
    static readonly SolidColorBrush BgSidebar = new(Color.FromRgb(13, 15, 20));
    static readonly SolidColorBrush BgCard = new(Color.FromRgb(26, 29, 38));
    static readonly SolidColorBrush BgCardHover = new(Color.FromRgb(35, 39, 52));
    static readonly SolidColorBrush BorderSubtle = new(Color.FromArgb(38, 255, 255, 255));
    static readonly SolidColorBrush TextPrimary = Brushes.White;
    static readonly SolidColorBrush TextMuted = new(Color.FromArgb(165, 255, 255, 255));
    static readonly SolidColorBrush AccentBlue = new(Color.FromRgb(88, 166, 255));

    public SettingsWindow(IslandSettings settings, Action onChanged, Action<bool> onPinPreview, Action onPreviewIdle)
    {
        this.settings = settings;
        this.onChanged = onChanged;
        this.onPinPreview = onPinPreview;
        this.onPreviewIdle = onPreviewIdle;

        Title = "Dynamic Island Pro — Tema & Özelleştirme Stüdyosu";
        Icon = StartupHelper.GetAppIconSource();
        Width = 760;
        Height = 590;
        MinWidth = 680;
        MinHeight = 520;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Background = BgWindow;
        Foreground = TextPrimary;
        FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI");

        var root = new DockPanel();

        // Alt çubuk (Canlı önizleme + Sıfırla + Kapat)
        var footer = new Border
        {
            Background = BgSidebar,
            BorderBrush = BorderSubtle,
            BorderThickness = new Thickness(0, 1, 0, 0),
            Padding = new Thickness(18, 12, 18, 12)
        };
        var footerRow = new DockPanel();

        var pinCheck = MakeCheck("Adayı açık tut (canlı önizle)", true, v => onPinPreview(v));
        pinCheck.VerticalAlignment = VerticalAlignment.Center;
        DockPanel.SetDock(pinCheck, Dock.Left);
        footerRow.Children.Add(pinCheck);

        var rightBtns = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        var resetBtn = ActionBtn("Varsayılana Sıfırla", false, () =>
        {
            var fresh = new IslandSettings();
            CopySettings(fresh, settings);
            settings.Save();
            onChanged();
            ShowTab(activeTab);
        });
        var closeBtn = ActionBtn("Kaydet ve Kapat", true, () => { settings.Save(); Close(); });
        closeBtn.Margin = new Thickness(10, 0, 0, 0);
        rightBtns.Children.Add(resetBtn);
        rightBtns.Children.Add(closeBtn);
        footerRow.Children.Add(rightBtns);
        footer.Child = footerRow;
        DockPanel.SetDock(footer, Dock.Bottom);
        root.Children.Add(footer);

        // Sol navigasyon
        var sidebar = new Border
        {
            Width = 186,
            Background = BgSidebar,
            BorderBrush = BorderSubtle,
            BorderThickness = new Thickness(0, 0, 1, 0),
            Padding = new Thickness(12, 18, 12, 12)
        };
        var sideStack = new StackPanel();
        sideStack.Children.Add(new TextBlock
        {
            Text = "Dynamic Island", FontSize = 15, FontWeight = FontWeights.Bold,
            Foreground = TextPrimary, Margin = new Thickness(8, 0, 0, 2)
        });
        sideStack.Children.Add(new TextBlock
        {
            Text = "Tema & Ayar Stüdyosu", FontSize = 11,
            Foreground = TextMuted, Margin = new Thickness(8, 0, 0, 18)
        });

        string[] tabNames = { "Görünüm & Tema", "Ana Ekran (Boşta)", "Müzik & Medya", "Boyut & Konum", "Modüller & Sistem" };
        string[] tabIcons = { "\uE790", "\uE706", "\uE8D6", "\uE740", "\uE713" };
        for (int i = 0; i < tabNames.Length; i++)
        {
            int idx = i;
            var item = new Border
            {
                CornerRadius = new CornerRadius(9),
                Padding = new Thickness(10, 9, 10, 9),
                Margin = new Thickness(0, 0, 0, 4),
                Cursor = Cursors.Hand
            };
            var sp = new StackPanel { Orientation = Orientation.Horizontal };
            sp.Children.Add(new TextBlock
            {
                Text = tabIcons[i], FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"),
                FontSize = 14, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 10, 0), Foreground = TextPrimary
            });
            sp.Children.Add(new TextBlock
            {
                Text = tabNames[i], FontSize = 12.5, FontWeight = FontWeights.Medium,
                VerticalAlignment = VerticalAlignment.Center, Foreground = TextPrimary
            });
            item.Child = sp;
            item.MouseLeftButtonDown += (_, _) => ShowTab(idx);
            navButtons.Add(item);
            navPanel.Children.Add(item);
        }
        sideStack.Children.Add(navPanel);
        sidebar.Child = sideStack;
        DockPanel.SetDock(sidebar, Dock.Left);
        root.Children.Add(sidebar);

        root.Children.Add(bodyScroll);
        Content = root;

        Loaded += (_, _) => { onPinPreview(true); ShowTab(0); };
        Closed += (_, _) => { settings.Save(); onPinPreview(false); };
    }

    void Notify()
    {
        if (suppress) return;
        settings.Clamp();
        settings.Save();
        onChanged();
    }

    void ShowTab(int index)
    {
        activeTab = index;
        for (int i = 0; i < navButtons.Count; i++)
            navButtons[i].Background = i == index ? new SolidColorBrush(Color.FromArgb(46, 88, 166, 255)) : Brushes.Transparent;

        suppress = true;
        bodyScroll.Content = index switch
        {
            0 => BuildAppearanceTab(),
            1 => BuildIdleTab(),
            2 => BuildMediaTab(),
            3 => BuildSizeTab(),
            _ => BuildModulesTab()
        };
        bodyScroll.ScrollToTop();
        suppress = false;
    }

    // ===================== SEKME 0: GÖRÜNÜM & TEMA =====================
    UIElement BuildAppearanceTab()
    {
        var panel = new StackPanel();
        panel.Children.Add(SectionTitle("Arka Plan Modu", "Adanın cam, mat, soft veya renkli görünümünü seçin."));

        var grid = new WrapPanel { Margin = new Thickness(0, 0, 0, 14) };
        foreach (BackgroundMode mode in Enum.GetValues<BackgroundMode>())
        {
            var m = mode;
            bool selected = settings.BackgroundMode == m;
            var card = new Border
            {
                Width = 152, Height = 56, CornerRadius = new CornerRadius(10),
                Margin = new Thickness(0, 0, 8, 8), Padding = new Thickness(10, 7, 10, 7),
                Cursor = Cursors.Hand,
                Background = selected ? new SolidColorBrush(Color.FromArgb(45, 88, 166, 255)) : BgCard,
                BorderBrush = selected ? AccentBlue : BorderSubtle,
                BorderThickness = new Thickness(selected ? 1.6 : 1)
            };

            var row = new DockPanel();
            var swatch = new Border
            {
                Width = 28, Height = 28, CornerRadius = new CornerRadius(8),
                Margin = new Thickness(0, 0, 9, 0), VerticalAlignment = VerticalAlignment.Center,
                BorderBrush = new SolidColorBrush(Color.FromArgb(90, 255, 255, 255)),
                BorderThickness = new Thickness(1),
                Background = PreviewBrushForMode(m)
            };
            DockPanel.SetDock(swatch, Dock.Left);
            row.Children.Add(swatch);

            var lbl = new TextBlock
            {
                Text = IslandSettings.ModeLabel(m), FontSize = 11.5, FontWeight = selected ? FontWeights.SemiBold : FontWeights.Normal,
                Foreground = TextPrimary, VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap
            };
            row.Children.Add(lbl);
            card.Child = row;
            card.MouseLeftButtonDown += (_, _) =>
            {
                settings.BackgroundMode = m;
                settings.BackgroundOpacity = m switch
                {
                    BackgroundMode.Transparent => 0.40,
                    BackgroundMode.FrostedGlass => 0.78,
                    BackgroundMode.PureBlack => 0.98,
                    BackgroundMode.PureWhite => 0.95,
                    BackgroundMode.SoftLight => 0.94,
                    _ => 0.90
                };
                Notify();
                ShowTab(0);
            };
            grid.Children.Add(card);
        }
        panel.Children.Add(grid);

        // Özel renk girişi (özellikle Özel Renk seçiliyse vurgulu)
        var customCard = CardPanel();
        var customRow = new StackPanel();
        customRow.Children.Add(SmallHeader("Özel Arka Plan Rengi (Özel Renk modu için)"));
        var bgPalette = new WrapPanel { Margin = new Thickness(0, 6, 0, 8) };
        string[] bgPresets = { "#1A1E2B", "#0F172A", "#1E1B4B", "#2D1B2E", "#1B2E26", "#2B2118", "#F8FAFC", "#F5ECE4", "#E8EEF5", "#27272A" };
        var bgHexBox = HexInput(settings.CustomBackgroundHex, hex =>
        {
            settings.CustomBackgroundHex = hex;
            settings.BackgroundMode = BackgroundMode.CustomColor;
            Notify();
        });
        foreach (var hex in bgPresets)
            bgPalette.Children.Add(ColorDot(hex, () =>
            {
                settings.CustomBackgroundHex = hex;
                settings.BackgroundMode = BackgroundMode.CustomColor;
                bgHexBox.Text = hex;
                Notify();
                ShowTab(0);
            }));
        bgPalette.Children.Add(bgHexBox);
        customRow.Children.Add(bgPalette);
        customCard.Child = customRow;
        panel.Children.Add(customCard);

        // Opaklık & Kenarlık
        var slidersCard = CardPanel();
        var slStack = new StackPanel();
        slStack.Children.Add(MakeSlider("Arka Plan Opaklığı", 18, 100, settings.BackgroundOpacity * 100, v => $"{v:0}%", v => { settings.BackgroundOpacity = v / 100.0; Notify(); }));
        slStack.Children.Add(MakeSlider("Kenarlık Parlaklığı", 0, 65, settings.BorderOpacity * 100, v => $"{v:0}%", v => { settings.BorderOpacity = v / 100.0; Notify(); }));
        slStack.Children.Add(MakeCheck("Ada çevresinde yumuşak gölge efekti", settings.ShowShadow, v => { settings.ShowShadow = v; Notify(); }));
        slidersCard.Child = slStack;
        panel.Children.Add(slidersCard);

        // Vurgu Rengi
        var accentCard = CardPanel();
        var acStack = new StackPanel();
        acStack.Children.Add(SmallHeader("Vurgu Rengi (İlerleme çubuğu, butonlar ve göstergeler)"));
        var acWrap = new WrapPanel { Margin = new Thickness(0, 8, 0, 8) };
        string[] accents = { "#D97757", "#4CC2FF", "#30D158", "#A78BFA", "#F472B6", "#FBBF24", "#FB7185", "#38BDF8", "#F97316", "#FFFFFF" };
        var acHexBox = HexInput(settings.AccentHex, hex => { settings.AccentHex = hex; Notify(); });
        foreach (var hex in accents)
            acWrap.Children.Add(ColorDot(hex, () => { settings.AccentHex = hex; acHexBox.Text = hex; Notify(); }));
        acWrap.Children.Add(acHexBox);
        acStack.Children.Add(acWrap);
        acStack.Children.Add(MakeCheck("Müzik çalarken albüm kapağından otomatik vurgu rengi al", settings.UseDynamicAccent, v => { settings.UseDynamicAccent = v; Notify(); }));
        accentCard.Child = acStack;
        panel.Children.Add(accentCard);

        return panel;
    }

    // ===================== SEKME 1: ANA EKRAN (BOŞTA) =====================
    UIElement BuildIdleTab()
    {
        var panel = new StackPanel();
        panel.Children.Add(SectionTitle("Ana Ekran Temaları (Müzik Yokken)", "Müzik çalmadığında dinamik adanın sahnesini ve saat görünümünü seçin."));

        var previewBtnRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 12) };
        previewBtnRow.Children.Add(ActionBtn("Ana Ekranı Adada Önizle (5 sn)", false, () => onPreviewIdle()));
        panel.Children.Add(previewBtnRow);

        var grid = new WrapPanel { Margin = new Thickness(0, 0, 0, 12) };
        foreach (IdleThemeStyle style in Enum.GetValues<IdleThemeStyle>())
        {
            var st = style;
            bool selected = settings.IdleTheme == st;
            var card = new Border
            {
                Width = 235, Height = 58, CornerRadius = new CornerRadius(10),
                Margin = new Thickness(0, 0, 10, 10), Padding = new Thickness(12, 8, 12, 8),
                Cursor = Cursors.Hand,
                Background = selected ? new SolidColorBrush(Color.FromArgb(45, 88, 166, 255)) : BgCard,
                BorderBrush = selected ? AccentBlue : BorderSubtle,
                BorderThickness = new Thickness(selected ? 1.6 : 1)
            };
            var row = new DockPanel();
            var thumb = new Border
            {
                Width = 34, Height = 34, CornerRadius = new CornerRadius(8), Margin = new Thickness(0, 0, 10, 0),
                Background = PreviewBrushForIdle(st),
                BorderBrush = BorderSubtle, BorderThickness = new Thickness(1)
            };
            DockPanel.SetDock(thumb, Dock.Left);
            row.Children.Add(thumb);
            row.Children.Add(new TextBlock
            {
                Text = IslandSettings.IdleLabel(st), FontSize = 12,
                FontWeight = selected ? FontWeights.SemiBold : FontWeights.Normal,
                Foreground = TextPrimary, VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap
            });
            card.Child = row;
            card.MouseLeftButtonDown += (_, _) =>
            {
                settings.IdleTheme = st;
                Notify();
                onPreviewIdle();
                ShowTab(1);
            };
            grid.Children.Add(card);
        }
        panel.Children.Add(grid);

        // Özel görsel kartı
        var imgCard = CardPanel();
        var imgStack = new StackPanel();
        imgStack.Children.Add(SmallHeader("Özel Arka Plan Görseli (PNG / JPG / WebP)"));
        var pathTxt = new TextBlock
        {
            Text = string.IsNullOrWhiteSpace(settings.CustomIdleImagePath) ? "Henüz görsel seçilmedi" : settings.CustomIdleImagePath,
            FontSize = 11, Foreground = TextMuted, Margin = new Thickness(0, 4, 0, 8), TextTrimming = TextTrimming.CharacterEllipsis
        };
        imgStack.Children.Add(pathTxt);

        var imgBtns = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 8) };
        imgBtns.Children.Add(ActionBtn("Görsel Seç...", true, () =>
        {
            var dlg = new OpenFileDialog
            {
                Title = "Ana Ekran Arka Plan Görseli Seç",
                Filter = "Görsel Dosyaları|*.png;*.jpg;*.jpeg;*.bmp;*.webp|Tüm Dosyalar|*.*"
            };
            if (dlg.ShowDialog() == true)
            {
                settings.CustomIdleImagePath = dlg.FileName;
                settings.IdleTheme = IdleThemeStyle.CustomImage;
                Notify();
                onPreviewIdle();
                ShowTab(1);
            }
        }));
        var clrImg = ActionBtn("Temizle", false, () =>
        {
            settings.CustomIdleImagePath = "";
            if (settings.IdleTheme == IdleThemeStyle.CustomImage) settings.IdleTheme = IdleThemeStyle.NightCat;
            Notify();
            ShowTab(1);
        });
        clrImg.Margin = new Thickness(8, 0, 0, 0);
        imgBtns.Children.Add(clrImg);
        imgStack.Children.Add(imgBtns);

        imgStack.Children.Add(MakeSlider("Görsel Karartma (Saat Okunurluğu)", 0, 85, settings.CustomIdleImageDim * 100, v => $"{v:0}%", v => { settings.CustomIdleImageDim = v / 100.0; Notify(); }));
        imgCard.Child = imgStack;
        panel.Children.Add(imgCard);

        // Saat & Maskot ayarları
        var optCard = CardPanel();
        var optStack = new StackPanel();
        optStack.Children.Add(SmallHeader("Saat ve Sahne Detayları"));
        optStack.Children.Add(MakeCheck("Maskot / İllüstrasyon göster (Gece Kedisi, Güneş vb.)", settings.IdleShowMascot, v => { settings.IdleShowMascot = v; Notify(); }));
        optStack.Children.Add(MakeCheck("Tarih bilgisini göster", settings.IdleShowDate, v => { settings.IdleShowDate = v; Notify(); }));
        optStack.Children.Add(MakeCheck("Saatte saniye göster (HH:mm:ss)", settings.IdleShowSeconds, v => { settings.IdleShowSeconds = v; Notify(); }));
        optStack.Children.Add(MakeCheck("12 saat formatı kullan", settings.IdleUse12Hour, v => { settings.IdleUse12Hour = v; Notify(); }));
        optCard.Child = optStack;
        panel.Children.Add(optCard);

        return panel;
    }

    // ===================== SEKME 2: MÜZİK & MEDYA =====================
    UIElement BuildMediaTab()
    {
        var panel = new StackPanel();
        panel.Children.Add(SectionTitle("Müzik & Medya Özelleştirme", "Müzik çalarken gösterilen kart düzenini, kapağı ve kontrolleri kişiselleştirin."));

        var layoutCard = CardPanel();
        var lStack = new StackPanel();
        lStack.Children.Add(SmallHeader("Müzik Kartı Düzeni"));
        lStack.Children.Add(ChoicePills(
            Enum.GetValues<MediaLayoutMode>(),
            settings.MediaLayout,
            IslandSettings.LayoutLabel,
            m => { settings.MediaLayout = m; Notify(); ShowTab(2); }));

        lStack.Children.Add(new Border { Height = 10 });
        lStack.Children.Add(SmallHeader("Albüm Kapağı Şekli"));
        lStack.Children.Add(ChoicePills(
            Enum.GetValues<CoverShape>(),
            settings.MediaCoverShape,
            IslandSettings.CoverShapeLabel,
            sh => { settings.MediaCoverShape = sh; Notify(); ShowTab(2); }));
        layoutCard.Child = lStack;
        panel.Children.Add(layoutCard);

        var featCard = CardPanel();
        var fStack = new StackPanel();
        fStack.Children.Add(SmallHeader("Görünür Bileşenler ve Efektler"));
        fStack.Children.Add(MakeCheck("Albüm kapağı tonunu arka plana hafifçe yansıt", settings.MediaUseAlbumTint, v => { settings.MediaUseAlbumTint = v; Notify(); }));
        fStack.Children.Add(MakeCheck("Canlı şarkı sözlerini göster (LRCLIB)", settings.MediaShowLyrics, v => { settings.MediaShowLyrics = v; Notify(); }));
        fStack.Children.Add(MakeCheck("Sağ üst ritim / ekolayzer noktalarını göster", settings.MediaShowVisualizer, v => { settings.MediaShowVisualizer = v; Notify(); }));
        fStack.Children.Add(MakeCheck("İlerleme çubuğunu ve süreleri göster (tıklayarak sarma)", settings.MediaShowProgress, v => { settings.MediaShowProgress = v; Notify(); }));
        fStack.Children.Add(MakeCheck("Alt kaynak değiştiriciyi göster (Spotify / Edge / Chrome)", settings.MediaShowSourceSwitcher, v => { settings.MediaShowSourceSwitcher = v; Notify(); }));
        fStack.Children.Add(MakeCheck("Albüm kapağı köşesinde uygulama rozetini göster", settings.MediaShowAppBadge, v => { settings.MediaShowAppBadge = v; Notify(); }));
        fStack.Children.Add(MakeCheck("Sağ alt şarkı sözü hızlı aç/kapa butonunu göster", settings.MediaShowLyricToggle, v => { settings.MediaShowLyricToggle = v; Notify(); }));
        fStack.Children.Add(MakeCheck("Uzun parça başlıklarında kayan yazı (Marquee) kullan", settings.MediaMarqueeTitle, v => { settings.MediaMarqueeTitle = v; Notify(); }));
        featCard.Child = fStack;
        panel.Children.Add(featCard);

        return panel;
    }

    // ===================== SEKME 3: BOYUT & KONUM =====================
    UIElement BuildSizeTab()
    {
        var panel = new StackPanel();
        panel.Children.Add(SectionTitle("Boyut, Konum ve Animasyon", "Dinamik adanın kapalı/açık boyutlarını ve ekrandaki konumunu ayarlayın."));

        var presetCard = CardPanel();
        var prStack = new StackPanel();
        prStack.Children.Add(SmallHeader("Hazır Boyut Profilleri"));
        var prRow = new WrapPanel { Margin = new Thickness(0, 8, 0, 2) };
        void AddSizePreset(string name, double cw, double caw, double ch, double ew, double eh, double cr)
        {
            var b = ActionBtn(name, false, () =>
            {
                settings.CollapsedWidth = cw; settings.CollapsedActiveWidth = caw; settings.CollapsedHeight = ch;
                settings.ExpandedWidth = ew; settings.ExpandedHeight = eh; settings.ExpandedCornerRadius = cr;
                Notify();
                ShowTab(3);
            });
            b.Margin = new Thickness(0, 0, 8, 6);
            prRow.Children.Add(b);
        }
        AddSizePreset("Kompakt", 132, 210, 30, 380, 148, 24);
        AddSizePreset("Standart", 156, 248, 34, 436, 168, 28);
        AddSizePreset("Geniş", 178, 276, 38, 492, 186, 30);
        AddSizePreset("Sinema (Büyük)", 200, 300, 40, 540, 206, 32);
        prStack.Children.Add(prRow);
        presetCard.Child = prStack;
        panel.Children.Add(presetCard);

        var dimCard = CardPanel();
        var dStack = new StackPanel();
        dStack.Children.Add(SmallHeader("Boyut İnce Ayarları"));
        dStack.Children.Add(MakeSlider("Kapalı Hap Genişliği", 110, 260, settings.CollapsedWidth, v => $"{v:0} px", v => { settings.CollapsedWidth = v; Notify(); }));
        dStack.Children.Add(MakeSlider("Aktif Kapalı Genişlik (Müzik/Sayaç)", 170, 350, settings.CollapsedActiveWidth, v => $"{v:0} px", v => { settings.CollapsedActiveWidth = v; Notify(); }));
        dStack.Children.Add(MakeSlider("Kapalı Hap Yüksekliği", 26, 48, settings.CollapsedHeight, v => $"{v:0} px", v => { settings.CollapsedHeight = v; Notify(); }));
        dStack.Children.Add(MakeSlider("Açık Ada Genişliği", 340, 580, settings.ExpandedWidth, v => $"{v:0} px", v => { settings.ExpandedWidth = v; Notify(); }));
        dStack.Children.Add(MakeSlider("Açık Ada Yüksekliği", 138, 240, settings.ExpandedHeight, v => $"{v:0} px", v => { settings.ExpandedHeight = v; Notify(); }));
        dStack.Children.Add(MakeSlider("Köşe Yuvarlaklığı", 10, 38, settings.ExpandedCornerRadius, v => $"{v:0} px", v => { settings.ExpandedCornerRadius = v; Notify(); }));
        dimCard.Child = dStack;
        panel.Children.Add(dimCard);

        var posCard = CardPanel();
        var pStack = new StackPanel();
        pStack.Children.Add(SmallHeader("Konum ve Davranış"));
        pStack.Children.Add(MakeSlider("Üst Kenar Boşluğu", 0, 48, settings.TopMargin, v => $"{v:0} px", v => { settings.TopMargin = v; Notify(); }));
        pStack.Children.Add(MakeSlider("Yatay Kaydırma (Sol / Sağ)", -600, 600, settings.HorizontalOffset, v => $"{v:+0;-0;0} px", v => { settings.HorizontalOffset = v; Notify(); }));
        var centerBtn = ActionBtn("Yatay Konumu Ortala (0 px)", false, () => { settings.HorizontalOffset = 0; Notify(); ShowTab(3); });
        centerBtn.HorizontalAlignment = HorizontalAlignment.Left;
        centerBtn.Margin = new Thickness(0, 4, 0, 12);
        pStack.Children.Add(centerBtn);

        pStack.Children.Add(SmallHeader("Genişleme Tetikleyicisi"));
        pStack.Children.Add(ChoicePills(
            Enum.GetValues<ExpandTrigger>(),
            settings.Trigger,
            t => t == ExpandTrigger.Hover ? "Üzerine Gelince (Hover)" : "Tıklayınca (Click)",
            t => { settings.Trigger = t; Notify(); ShowTab(3); }));

        pStack.Children.Add(new Border { Height = 10 });
        pStack.Children.Add(SmallHeader("Animasyon Hızı"));
        pStack.Children.Add(ChoicePills(
            Enum.GetValues<AnimationPreset>(),
            settings.AnimationSpeed,
            a => a switch { AnimationPreset.Fast => "Hızlı (180 ms)", AnimationPreset.Smooth => "Yumuşak (380 ms)", _ => "Dengeli (270 ms)" },
            a => { settings.AnimationSpeed = a; Notify(); ShowTab(3); }));

        pStack.Children.Add(new Border { Height = 8 });
        pStack.Children.Add(MakeCheck("Yaylanma (Bounce) animasyon efekti", settings.BounceAnimation, v => { settings.BounceAnimation = v; Notify(); }));
        pStack.Children.Add(MakeCheck("Tam ekran oyun / videolarda otomatik gizle", settings.HideInFullscreen, v => { settings.HideInFullscreen = v; Notify(); }));
        posCard.Child = pStack;
        panel.Children.Add(posCard);

        return panel;
    }

    // ===================== SEKME 4: MODÜLLER & SİSTEM =====================
    UIElement BuildModulesTab()
    {
        var panel = new StackPanel();
        panel.Children.Add(SectionTitle("Modüller ve Sistem Özellikleri", "Fare tekerleği ile gezilen sayfaları ve sistem bildirimlerini yönetin."));

        var pagesCard = CardPanel();
        var pgStack = new StackPanel();
        pgStack.Children.Add(SmallHeader("Aktif Ada Sayfaları"));
        string[] pageTitles =
        {
            "Ana Ekran (Saat & Medya) — Her zaman aktif",
            "Ağ Trafiği (Anlık hız ve günlük toplam)",
            "Donanım İzleme (CPU, RAM, Pil, Disk, Ağ)",
            "Bluetooth Cihazları",
            "Pano Geçmişi",
            "Dosya Tepsisi (Sürükle & Bırak)",
            "Odak Zamanlayıcı"
        };
        for (int i = 0; i < pageTitles.Length; i++)
        {
            int idx = i;
            var cb = MakeCheck(pageTitles[i], settings.EnabledPages[idx], v => { settings.EnabledPages[idx] = v; Notify(); });
            if (idx == 0) cb.IsEnabled = false;
            pgStack.Children.Add(cb);
        }
        pagesCard.Child = pgStack;
        panel.Children.Add(pagesCard);

        var sysCard = CardPanel();
        var syStack = new StackPanel();
        syStack.Children.Add(SmallHeader("Uygulama, Bildirimler ve Gizlilik"));
        syStack.Children.Add(MakeCheck("Windows açılışında otomatik başlat", StartupHelper.IsEnabled(), v => StartupHelper.SetEnabled(v)));
        syStack.Children.Add(MakeCheck("Pano geçmişini arka planda kaydet (şifre korumalı)", settings.ShowClips, v => { settings.ShowClips = v; Notify(); }));
        syStack.Children.Add(MakeCheck("Kamera ve mikrofon gizlilik noktalarını göster", settings.ShowDots, v => { settings.ShowDots = v; Notify(); }));
        syStack.Children.Add(MakeCheck("Caps Lock, Num Lock, USB ve güç uyarılarını göster", settings.ShowAlerts, v => { settings.ShowAlerts = v; Notify(); }));
        sysCard.Child = syStack;
        panel.Children.Add(sysCard);

        return panel;
    }

    // ===================== YARDIMCI UI BİLEŞENLERİ =====================
    static StackPanel SectionTitle(string title, string sub) => new()
    {
        Margin = new Thickness(0, 0, 0, 14),
        Children =
        {
            new TextBlock { Text = title, FontSize = 18, FontWeight = FontWeights.SemiBold, Foreground = TextPrimary },
            new TextBlock { Text = sub, FontSize = 12, Foreground = TextMuted, Margin = new Thickness(0, 3, 0, 0) }
        }
    };

    static TextBlock SmallHeader(string title) => new()
    {
        Text = title, FontSize = 12.5, FontWeight = FontWeights.SemiBold, Foreground = TextPrimary, Margin = new Thickness(0, 0, 0, 4)
    };

    static Border CardPanel() => new()
    {
        Background = BgCard,
        BorderBrush = BorderSubtle,
        BorderThickness = new Thickness(1),
        CornerRadius = new CornerRadius(12),
        Padding = new Thickness(14, 12, 14, 12),
        Margin = new Thickness(0, 0, 0, 12)
    };

    static CheckBox MakeCheck(string text, bool isChecked, Action<bool> onToggle)
    {
        var cb = new CheckBox
        {
            Content = new TextBlock { Text = text, Foreground = TextPrimary, FontSize = 12.5, TextWrapping = TextWrapping.Wrap },
            IsChecked = isChecked,
            Margin = new Thickness(0, 5, 0, 5),
            Cursor = Cursors.Hand
        };
        cb.Checked += (_, _) => onToggle(true);
        cb.Unchecked += (_, _) => onToggle(false);
        return cb;
    }

    static UIElement MakeSlider(string label, double min, double max, double value, Func<double, string> fmt, Action<double> onSlide)
    {
        var stack = new StackPanel { Margin = new Thickness(0, 4, 0, 8) };
        var top = new DockPanel { Margin = new Thickness(0, 0, 0, 4) };
        var valTxt = new TextBlock { Text = fmt(value), FontSize = 12, FontWeight = FontWeights.SemiBold, Foreground = AccentBlue };
        DockPanel.SetDock(valTxt, Dock.Right);
        top.Children.Add(valTxt);
        top.Children.Add(new TextBlock { Text = label, FontSize = 12, Foreground = TextPrimary });
        stack.Children.Add(top);

        var sl = new Slider
        {
            Minimum = min, Maximum = max, Value = Math.Clamp(value, min, max),
            IsSnapToTickEnabled = true, TickFrequency = 1
        };
        sl.ValueChanged += (_, e) =>
        {
            valTxt.Text = fmt(e.NewValue);
            onSlide(e.NewValue);
        };
        stack.Children.Add(sl);
        return stack;
    }

    static WrapPanel ChoicePills<T>(IEnumerable<T> items, T current, Func<T, string> label, Action<T> onPick)
    {
        var wrap = new WrapPanel { Margin = new Thickness(0, 6, 0, 2) };
        foreach (var it in items)
        {
            var val = it;
            bool sel = EqualityComparer<T>.Default.Equals(val, current);
            var b = new Border
            {
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(12, 6, 12, 6),
                Margin = new Thickness(0, 0, 8, 6),
                Cursor = Cursors.Hand,
                Background = sel ? new SolidColorBrush(Color.FromArgb(55, 88, 166, 255)) : BgCardHover,
                BorderBrush = sel ? AccentBlue : BorderSubtle,
                BorderThickness = new Thickness(sel ? 1.5 : 1),
                Child = new TextBlock
                {
                    Text = label(val), FontSize = 12, Foreground = TextPrimary,
                    FontWeight = sel ? FontWeights.SemiBold : FontWeights.Normal
                }
            };
            b.MouseLeftButtonDown += (_, _) => onPick(val);
            wrap.Children.Add(b);
        }
        return wrap;
    }

    static Border ColorDot(string hex, Action onPick)
    {
        var b = new Border
        {
            Width = 24, Height = 24, CornerRadius = new CornerRadius(12),
            Margin = new Thickness(0, 0, 7, 4), Cursor = Cursors.Hand,
            Background = new SolidColorBrush(ThemeEngine.ParseHex(hex, Colors.Gray)),
            BorderBrush = new SolidColorBrush(Color.FromArgb(140, 255, 255, 255)),
            BorderThickness = new Thickness(1.2),
            ToolTip = hex
        };
        b.MouseLeftButtonDown += (_, _) => onPick();
        return b;
    }

    static TextBox HexInput(string initial, Action<string> onValidHex)
    {
        var tb = new TextBox
        {
            Text = initial, Width = 86, Height = 25, FontSize = 11.5,
            VerticalContentAlignment = VerticalAlignment.Center,
            Background = BgSidebar, Foreground = TextPrimary, CaretBrush = TextPrimary,
            BorderBrush = BorderSubtle, BorderThickness = new Thickness(1),
            Padding = new Thickness(6, 0, 6, 0), Margin = new Thickness(4, 0, 0, 4)
        };
        tb.TextChanged += (_, _) =>
        {
            var raw = tb.Text.Trim();
            if (!raw.StartsWith('#')) raw = "#" + raw;
            if (raw.Length == 7)
            {
                try
                {
                    if (ColorConverter.ConvertFromString(raw) is Color)
                        onValidHex(raw.ToUpperInvariant());
                }
                catch { }
            }
        };
        return tb;
    }

    static Button ActionBtn(string label, bool primary, Action onClick)
    {
        var b = new Button
        {
            Content = label, FontSize = 12, Foreground = TextPrimary, Cursor = Cursors.Hand, Focusable = false
        };
        var face = new FrameworkElementFactory(typeof(Border));
        face.SetValue(Border.BackgroundProperty, primary ? AccentBlue : BgCardHover);
        face.SetValue(Border.BorderBrushProperty, primary ? AccentBlue : BorderSubtle);
        face.SetValue(Border.BorderThicknessProperty, new Thickness(1));
        face.SetValue(Border.CornerRadiusProperty, new CornerRadius(8));
        face.SetValue(Border.PaddingProperty, new Thickness(13, 6, 13, 6));
        var c = new FrameworkElementFactory(typeof(ContentPresenter));
        c.SetValue(HorizontalAlignmentProperty, HorizontalAlignment.Center);
        c.SetValue(VerticalAlignmentProperty, VerticalAlignment.Center);
        face.AppendChild(c);
        b.Template = new ControlTemplate(typeof(Button)) { VisualTree = face };
        b.Click += (_, _) => onClick();
        return b;
    }

    static Brush PreviewBrushForMode(BackgroundMode mode) => mode switch
    {
        BackgroundMode.Transparent => new LinearGradientBrush(Color.FromArgb(95, 160, 185, 235), Color.FromArgb(55, 25, 32, 48), 45),
        BackgroundMode.FrostedGlass => new LinearGradientBrush(Color.FromRgb(42, 48, 64), Color.FromRgb(18, 21, 30), 90),
        BackgroundMode.PureBlack => Brushes.Black,
        BackgroundMode.MatteBlack => new SolidColorBrush(Color.FromRgb(25, 26, 30)),
        BackgroundMode.PureWhite => Brushes.White,
        BackgroundMode.SoftLight => new LinearGradientBrush(Color.FromRgb(246, 241, 238), Color.FromRgb(233, 229, 243), 90),
        BackgroundMode.SoftDark => new LinearGradientBrush(Color.FromRgb(48, 50, 68), Color.FromRgb(32, 33, 48), 90),
        BackgroundMode.MidnightBlue => new LinearGradientBrush(Color.FromRgb(24, 42, 92), Color.FromRgb(11, 16, 38), 90),
        BackgroundMode.OceanDepth => new LinearGradientBrush(Color.FromRgb(14, 62, 82), Color.FromRgb(7, 26, 38), 90),
        BackgroundMode.SunsetGlow => new LinearGradientBrush(Color.FromRgb(92, 34, 58), Color.FromRgb(32, 16, 34), 90),
        BackgroundMode.ForestDark => new LinearGradientBrush(Color.FromRgb(22, 62, 46), Color.FromRgb(10, 26, 20), 90),
        BackgroundMode.AdaptiveAlbum => new LinearGradientBrush(Color.FromRgb(217, 119, 87), Color.FromRgb(64, 42, 98), 45),
        BackgroundMode.CustomColor => new LinearGradientBrush(Color.FromRgb(236, 72, 153), Color.FromRgb(59, 130, 246), 45),
        _ => Brushes.DimGray
    };

    static Brush PreviewBrushForIdle(IdleThemeStyle style) => style switch
    {
        IdleThemeStyle.NightCat => new LinearGradientBrush(Color.FromRgb(52, 74, 152), Color.FromRgb(20, 26, 56), 90),
        IdleThemeStyle.SunsetPeaks => new LinearGradientBrush(Color.FromRgb(235, 118, 78), Color.FromRgb(58, 24, 58), 90),
        IdleThemeStyle.Aurora => new LinearGradientBrush(Color.FromRgb(42, 215, 165), Color.FromRgb(86, 52, 165), 45),
        IdleThemeStyle.CyberGrid => new LinearGradientBrush(Color.FromRgb(18, 22, 44), Color.FromRgb(217, 119, 87), 90),
        IdleThemeStyle.Minimal => new SolidColorBrush(Color.FromRgb(36, 39, 48)),
        IdleThemeStyle.CustomImage => new LinearGradientBrush(Color.FromRgb(96, 165, 250), Color.FromRgb(168, 85, 247), 45),
        _ => Brushes.DimGray
    };

    static void CopySettings(IslandSettings src, IslandSettings dst)
    {
        dst.BackgroundMode = src.BackgroundMode;
        dst.BackgroundOpacity = src.BackgroundOpacity;
        dst.CustomBackgroundHex = src.CustomBackgroundHex;
        dst.AccentHex = src.AccentHex;
        dst.UseDynamicAccent = src.UseDynamicAccent;
        dst.BorderOpacity = src.BorderOpacity;
        dst.ShowShadow = src.ShowShadow;
        dst.IdleTheme = src.IdleTheme;
        dst.CustomIdleImagePath = src.CustomIdleImagePath;
        dst.CustomIdleImageDim = src.CustomIdleImageDim;
        dst.IdleShowMascot = src.IdleShowMascot;
        dst.IdleShowDate = src.IdleShowDate;
        dst.IdleShowSeconds = src.IdleShowSeconds;
        dst.IdleUse12Hour = src.IdleUse12Hour;
        dst.MediaLayout = src.MediaLayout;
        dst.MediaCoverShape = src.MediaCoverShape;
        dst.MediaUseAlbumTint = src.MediaUseAlbumTint;
        dst.MediaShowLyrics = src.MediaShowLyrics;
        dst.MediaShowVisualizer = src.MediaShowVisualizer;
        dst.MediaShowProgress = src.MediaShowProgress;
        dst.MediaShowSourceSwitcher = src.MediaShowSourceSwitcher;
        dst.MediaShowAppBadge = src.MediaShowAppBadge;
        dst.MediaShowLyricToggle = src.MediaShowLyricToggle;
        dst.MediaMarqueeTitle = src.MediaMarqueeTitle;
        dst.CollapsedWidth = src.CollapsedWidth;
        dst.CollapsedActiveWidth = src.CollapsedActiveWidth;
        dst.CollapsedHeight = src.CollapsedHeight;
        dst.ExpandedWidth = src.ExpandedWidth;
        dst.ExpandedHeight = src.ExpandedHeight;
        dst.ExpandedCornerRadius = src.ExpandedCornerRadius;
        dst.TopMargin = src.TopMargin;
        dst.HorizontalOffset = src.HorizontalOffset;
        dst.Trigger = src.Trigger;
        dst.AnimationSpeed = src.AnimationSpeed;
        dst.BounceAnimation = src.BounceAnimation;
        dst.HideInFullscreen = src.HideInFullscreen;
        dst.ShowAlerts = src.ShowAlerts;
        dst.ShowClips = src.ShowClips;
        dst.ShowDots = src.ShowDots;
        dst.EnabledPages = (bool[])src.EnabledPages.Clone();
    }
}
