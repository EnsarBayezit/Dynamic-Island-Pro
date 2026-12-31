using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Media;
using System.Net.Http;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using Microsoft.Win32;
using Windows.Devices.Bluetooth;
using Windows.Devices.Enumeration;
using Smtc = Windows.Media.Control.GlobalSystemMediaTransportControlsSessionManager;
using Session = Windows.Media.Control.GlobalSystemMediaTransportControlsSession;
using Playback = Windows.Media.Control.GlobalSystemMediaTransportControlsSessionPlaybackStatus;

class Island : Window
{
    static Mutex singleInstanceMutex;

    [STAThread]
    static void Main()
    {
        singleInstanceMutex = new Mutex(true, "Local\\DynamicIslandPro_SingleInstance_v2", out bool isNew);
        if (!isNew) return;
        try
        {
            var app = new Application();
            app.DispatcherUnhandledException += (_, e) =>
            {
                LogError("DispatcherUnhandledException", e.Exception);
                e.Handled = true;
            };
            AppDomain.CurrentDomain.UnhandledException += (_, e) =>
            {
                if (e.ExceptionObject is Exception ex) LogError("UnhandledException", ex);
            };
            app.Run(new Island());
        }
        catch (Exception ex)
        {
            LogError("StartupException", ex);
            MessageBox.Show("Dynamic Island başlatılırken hata oluştu:\n" + ex.Message, "Dynamic Island", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally { singleInstanceMutex.ReleaseMutex(); singleInstanceMutex.Dispose(); }
    }

    static void LogError(string tag, Exception ex)
    {
        try
        {
            var dir = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DynamicIsland");
            Directory.CreateDirectory(dir);
            File.AppendAllText(System.IO.Path.Combine(dir, "crash.log"), $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {tag}: {ex}\n\n");
        }
        catch { }
    }

    static readonly CultureInfo Tr = new("tr-TR");
    readonly IslandSettings settings = IslandSettings.Load();
    ResolvedPalette palette;
    Color? albumAccentColor;

    // Ana konteynerler
    readonly Border pill = new() { VerticalAlignment = VerticalAlignment.Top, HorizontalAlignment = HorizontalAlignment.Center, ClipToBounds = true, AllowDrop = true };
    readonly Grid pillRoot = new();
    readonly Grid idleSceneLayer = new() { IsHitTestVisible = false, Opacity = 0 };
    readonly TextBlock compact = Text(13);
    readonly Grid full = new() { Margin = new(16, 12, 26, 12), Opacity = 0, IsHitTestVisible = false };
    readonly StackPanel pageDots = new() { HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center, Margin = new(0, 0, 7, 0), Opacity = 0 };
    Border gearBtn;
    TextBlock gearIcon;
    readonly Border[] pages = new Border[7];
    int pageIndex;

    // Sayfa 0: Boşta Saat/Tema & Aktif Medya
    readonly Grid idleView = new(), mediaView = new();
    readonly TextBlock clockTxt = Text(38), dateTxt = Text(12.5, .85);
    RotateTransform idleOrbit;

    // Medya bileşenleri
    readonly Image art = new() { Stretch = Stretch.UniformToFill };
    Border coverFrame, appBadgeFrame, barBg, progFill, progThumb, sourceCapsule, lyricToggleBtn, playBtnBorder, prevBtnBorder, nextBtnBorder;
    TextBlock appBadgeIcon, lyricToggleIcon, playIcon, prevIcon, nextIcon;
    readonly TextBlock title = Text(14), artist = Text(11.5, .72), sourceTxt = Text(10.5, .52), lyric = Text(11.5, .92);
    readonly TextBlock posTxt = Text(10.5, .72), remTxt = Text(10.5, .72);
    readonly StackPanel sourceSwitcher = new() { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
    readonly StackPanel visualizerPanel = new() { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Right };
    readonly Border[] vizBars = new Border[6];
    readonly Random rng = new();
    TranslateTransform titleMarqueeTransform = new();
    Border titleClipBox;
    double lastTrackDurationSec;
    bool isPlaying;

    // Sayfa 1: Ağ Trafiği
    readonly TextBlock netStateTxt = Text(20), netRateTxt = Text(11.5, .7), netTodayTxt = Text(12, .88);
    long lastRx, lastTx, todayRx, todayTx;
    DateTime lastNetCheck = DateTime.Now, todayDate = DateTime.Today;

    // Sayfa 2: Donanım İzleme
    readonly TextBlock[] hwVal = new TextBlock[6];
    readonly TextBlock[] hwLbl = new TextBlock[6];
    readonly TextBlock[] hwIco = new TextBlock[6];
    readonly Border[] hwCard = new Border[6];
    readonly Border[] hwTrack = new Border[4];
    readonly Border[] hwBar = new Border[4];
    TextBlock hwHead, btHead, clHead, trHead;
    ulong prevIdle, prevKernel, prevUser;
    double lastUpMbps, lastDownMbps;

    // Sayfa 3: Bluetooth
    readonly StackPanel btList = new() { VerticalAlignment = VerticalAlignment.Center };

    // Sayfa 4: Pano Geçmişi
    readonly StackPanel clipPanel = new();
    readonly List<string> clips = new();

    // Sayfa 5: Dosya Tepsisi
    readonly StackPanel trayPanel = new();
    readonly List<string> trayFiles = new();

    // Sayfa 6: Odak Zamanlayıcı
    readonly TextBlock focusBigTxt = Text(32), focusSubTxt = Text(11.5, .7);
    readonly List<Border> themedButtons = new();
    DateTime focusEnd;

    // Sistem, Ağ, Önbellek & Durum
    readonly HttpClient http = new() { Timeout = TimeSpan.FromSeconds(8) };
    readonly Dictionary<string, List<(TimeSpan At, string Line)>> lyricsCache = new();
    readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromMilliseconds(350) };
    readonly Ellipse camDot = Dot(Color.FromRgb(48, 209, 88)), micDot = Dot(Color.FromRgb(255, 159, 10));
    StackPanel privacyDotsPanel;
    Smtc smtc; Session session;
    string manualSessionId;
    List<(TimeSpan At, string Line)> lines = new();
    string track = "", alert = "", privacy = "";
    DateTime alertUntil, forceIdleUntil;
    bool hasArt, busy, expanded, previewPinned, userHidden;
    bool caps = Lock(0x14), num = Lock(0x90), plugged = OnAc();
    IntPtr previousWindow;
    int ticks;
    double currentCornerRadius = 17;
    SettingsWindow settingsWindow;
    IslandMenuWindow menuWindow;
    NativeTrayIcon trayIcon;

    Island()
    {
        http.DefaultRequestHeaders.UserAgent.ParseAdd("DynamicIslandPro/2.0 (Windows)");

        WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent;
        Topmost = true; ShowInTaskbar = false; ShowActivated = false; ResizeMode = ResizeMode.NoResize;
        Title = "Dynamic Island Pro";
        Icon = StartupHelper.GetAppIconSource();
        FontFamily = new("Segoe UI Variable Text, Segoe UI");

        palette = ThemeEngine.ResolvePalette(settings, null, false);

        pill.Width = settings.CollapsedWidth;
        pill.Height = settings.CollapsedHeight;
        pill.CornerRadius = new(settings.CollapsedHeight / 2.0);
        pill.BorderThickness = new(1);
        pill.SizeChanged += (_, _) => UpdatePillClip();
        pillRoot.SizeChanged += (_, _) => UpdatePillClip();

        compact.HorizontalAlignment = HorizontalAlignment.Center;
        compact.VerticalAlignment = VerticalAlignment.Center;
        compact.Margin = new(22, 0, 22, 0);

        BuildPages();

        privacyDotsPanel = new StackPanel
        {
            Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Top, Margin = new(0, 11, 12, 0),
            Children = { camDot, micDot }
        };

        gearIcon = new TextBlock
        {
            Text = "\uE713", FontFamily = new("Segoe Fluent Icons, Segoe MDL2 Assets"),
            FontSize = 11, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
        };
        gearBtn = new Border
        {
            Width = 20, Height = 20, CornerRadius = new(10),
            HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom,
            Margin = new(0, 0, 4, 6), Cursor = Cursors.Hand, Opacity = 0, IsHitTestVisible = false,
            Background = Brushes.Transparent, ToolTip = "Tema & Ayar Stüdyosu",
            Child = gearIcon
        };
        gearBtn.MouseEnter += (_, _) => gearBtn.Background = palette.ControlBackground;
        gearBtn.MouseLeave += (_, _) => gearBtn.Background = Brushes.Transparent;
        gearBtn.MouseLeftButtonDown += (_, e) => { e.Handled = true; OpenSettingsWindow(); };

        pillRoot.Children.Add(idleSceneLayer);
        pillRoot.Children.Add(compact);
        pillRoot.Children.Add(full);
        pillRoot.Children.Add(pageDots);
        pillRoot.Children.Add(gearBtn);
        pillRoot.Children.Add(privacyDotsPanel);
        pill.Child = pillRoot;
        Content = pill;

        pill.MouseEnter += (_, _) => { if (settings.Trigger == ExpandTrigger.Hover) Expand(true); };
        pill.MouseLeave += (_, _) =>
        {
            if (settings.Trigger == ExpandTrigger.Hover && !previewPinned && menuWindow == null)
                Expand(false);
        };
        pill.PreviewMouseRightButtonUp += (_, e) =>
        {
            e.Handled = true;
            var devPt = pill.PointToScreen(e.GetPosition(pill));
            var src = PresentationSource.FromVisual(this);
            var dipPt = src?.CompositionTarget != null ? src.CompositionTarget.TransformFromDevice.Transform(devPt) : devPt;
            OpenCustomMenu(dipPt);
        };
        pill.MouseLeftButtonDown += (_, e) =>
        {
            if (settings.Trigger == ExpandTrigger.Click && !e.Handled)
                Expand(!expanded);
        };
        pill.PreviewMouseWheel += (_, e) =>
        {
            if (!expanded) return;
            var activePages = GetActivePages();
            if (activePages.Count <= 1) return;
            int pos = activePages.IndexOf(pageIndex);
            if (pos < 0) pos = 0;
            int next = activePages[(pos + (e.Delta < 0 ? 1 : activePages.Count - 1)) % activePages.Count];
            SwitchPage(next);
        };
        pill.DragEnter += (_, e) =>
        {
            if (e.Data.GetDataPresent(DataFormats.FileDrop))
            {
                Expand(true);
                SwitchPage(5);
            }
        };
        pill.Drop += (_, e) =>
        {
            if (e.Data.GetData(DataFormats.FileDrop) is string[] files)
            {
                foreach (var f in files)
                    if (!trayFiles.Contains(f)) { trayFiles.Insert(0, f); if (trayFiles.Count > 8) trayFiles.RemoveAt(8); }
                RenderTray();
            }
        };

        ApplySettings(rebuildLayout: false);

        SystemEvents.DisplaySettingsChanged += OnDisplayChanged;

        SourceInitialized += (_, _) =>
        {
            var h = new WindowInteropHelper(this).Handle;
            SetWindowLong(h, -20, GetWindowLong(h, -20) | 0x08000000 | 0x80);
            HwndSource.FromHwnd(h).AddHook(Hook);
            AddClipboardFormatListener(h);
            trayIcon = new NativeTrayIcon(h, "Dynamic Island Pro (Sağ tık: Menü | Çift tık: Ayarlar)");
        };
        Loaded += async (_, _) =>
        {
            GetSystemTimes(out prevIdle, out prevKernel, out prevUser);
            try { smtc = await Smtc.RequestAsync(); } catch { }
            timer.Tick += async (_, _) => await Tick();
            timer.Start();
        };
        Closed += (_, _) =>
        {
            timer.Stop();
            SystemEvents.DisplaySettingsChanged -= OnDisplayChanged;
            try { RemoveClipboardFormatListener(new WindowInteropHelper(this).Handle); } catch { }
            try { http.Dispose(); } catch { }
            try { settingsWindow?.Close(); } catch { }
            try { menuWindow?.Close(); } catch { }
            try { trayIcon?.Dispose(); } catch { }
        };
    }

    void OnDisplayChanged(object sender, EventArgs e) => Dispatcher.Invoke(ApplyWindowGeometry);

    void UpdatePillClip()
    {
        if (pillRoot.ActualWidth <= 0 || pillRoot.ActualHeight <= 0) return;
        double r = Math.Min(currentCornerRadius, Math.Min(pillRoot.ActualWidth, pillRoot.ActualHeight) / 2.0);
        pillRoot.Clip = new RectangleGeometry(new Rect(0, 0, pillRoot.ActualWidth, pillRoot.ActualHeight), r, r);
    }

    static void Detach(FrameworkElement el)
    {
        if (el == null) return;
        if (el.Parent is System.Windows.Controls.Panel p) p.Children.Remove(el);
        else if (el.Parent is Decorator d) d.Child = null;
        else if (el.Parent is ContentControl cc) cc.Content = null;
    }

    List<int> GetActivePages()
    {
        var list = new List<int> { 0 };
        for (int i = 1; i < pages.Length; i++)
            if (settings.EnabledPages[i]) list.Add(i);
        return list;
    }

    void OpenSettingsWindow()
    {
        if (settingsWindow != null && settingsWindow.IsVisible)
        {
            settingsWindow.Activate();
            return;
        }
        settingsWindow = new SettingsWindow(
            settings,
            onChanged: () => ApplySettings(rebuildLayout: true),
            onPinPreview: pin =>
            {
                previewPinned = pin;
                Expand(pin);
            },
            onPreviewIdle: () =>
            {
                forceIdleUntil = DateTime.Now.AddSeconds(5);
                SwitchPage(0);
                Expand(true);
                RefreshIdleOrMediaVisibility();
            });
        settingsWindow.Closed += (_, _) => settingsWindow = null;
        settingsWindow.Show();
        settingsWindow.Activate();
    }

    void ApplyWindowGeometry()
    {
        Width = Math.Max(settings.ExpandedWidth + 72, 460);
        Height = settings.ExpandedHeight + settings.TopMargin + 48;
        Top = 0;
        Left = (SystemParameters.PrimaryScreenWidth - Width) / 2.0 + settings.HorizontalOffset;
        pill.Margin = new Thickness(0, settings.TopMargin, 0, 0);
    }

    void ApplySettings(bool rebuildLayout)
    {
        settings.Clamp();
        ApplyWindowGeometry();

        bool mediaShowing = IsMediaShown();
        palette = ThemeEngine.ResolvePalette(settings, albumAccentColor, mediaShowing);

        pill.Background = palette.PillBackground;
        pill.BorderBrush = palette.PillBorder;
        pill.Effect = settings.ShowShadow
            ? new DropShadowEffect { BlurRadius = 22, ShadowDepth = 4, Opacity = palette.IsLight ? 0.22 : 0.48, Color = Colors.Black }
            : null;

        if (rebuildLayout)
        {
            BuildMediaView();
            RebuildPageDots();
        }

        // Boşta sahnesini yeniden çiz
        ThemeEngine.PopulateIdleScene(idleSceneLayer, settings, palette, settings.ExpandedWidth, settings.ExpandedHeight, out idleOrbit);
        UpdateIdleClockText();

        // Metin ve kart renklerini uygula
        bool darkSceneBackdrop = settings.IdleTheme is IdleThemeStyle.NightCat or IdleThemeStyle.SunsetPeaks or IdleThemeStyle.Aurora
            || (settings.IdleTheme == IdleThemeStyle.CustomImage && !string.IsNullOrWhiteSpace(settings.CustomIdleImagePath) && File.Exists(settings.CustomIdleImagePath));
        compact.Foreground = palette.PrimaryText;
        clockTxt.Foreground = darkSceneBackdrop ? Brushes.White : palette.PrimaryText;
        dateTxt.Foreground = darkSceneBackdrop ? new SolidColorBrush(Color.FromArgb(225, 255, 255, 255)) : palette.SecondaryText;
        dateTxt.Visibility = settings.IdleShowDate ? Visibility.Visible : Visibility.Collapsed;

        ApplyThemeToControls();
        RefreshIdleOrMediaVisibility();
        RebuildSourceSwitcher();
        RenderClips();
        RenderTray();

        // Mevcut açık/kapalı boyutları anında güncelle
        if (expanded)
        {
            currentCornerRadius = settings.ExpandedCornerRadius;
            pill.CornerRadius = new CornerRadius(currentCornerRadius);
            if (IsLoaded) { Animate(WidthProperty, settings.ExpandedWidth); Animate(HeightProperty, settings.ExpandedHeight); }
            else { pill.Width = settings.ExpandedWidth; pill.Height = settings.ExpandedHeight; }
        }
        else
        {
            currentCornerRadius = settings.CollapsedHeight / 2.0;
            pill.CornerRadius = new CornerRadius(currentCornerRadius);
            double w = TargetCollapsedWidth();
            if (IsLoaded) { Animate(WidthProperty, w); Animate(HeightProperty, settings.CollapsedHeight); }
            else { pill.Width = w; pill.Height = settings.CollapsedHeight; }
        }
        UpdatePillClip();
    }

    void ApplyThemeToControls()
    {
        // Medya renkleri
        title.Foreground = palette.PrimaryText;
        artist.Foreground = palette.SecondaryText;
        sourceTxt.Foreground = palette.MutedText;
        lyric.Foreground = palette.PrimaryText;
        posTxt.Foreground = palette.SecondaryText;
        remTxt.Foreground = palette.SecondaryText;

        if (barBg != null) barBg.Background = palette.TrackBackground;
        if (progFill != null) progFill.Background = palette.AccentBrush;
        if (progThumb != null) progThumb.Background = palette.AccentBrush;
        if (sourceCapsule != null) sourceCapsule.Background = palette.ControlBackground;
        if (playBtnBorder != null) playBtnBorder.Background = palette.ControlBackground;
        if (prevBtnBorder != null) prevBtnBorder.Background = palette.ControlBackground;
        if (nextBtnBorder != null) nextBtnBorder.Background = palette.ControlBackground;
        if (playIcon != null) playIcon.Foreground = palette.AccentBrush;
        if (prevIcon != null) prevIcon.Foreground = palette.AccentBrush;
        if (nextIcon != null) nextIcon.Foreground = palette.AccentBrush;
        if (lyricToggleBtn != null)
        {
            lyricToggleBtn.Background = palette.ControlBackground;
            lyricToggleBtn.BorderBrush = settings.MediaShowLyrics ? palette.AccentBrush : Brushes.Transparent;
        }
        if (lyricToggleIcon != null)
            lyricToggleIcon.Foreground = settings.MediaShowLyrics ? palette.AccentBrush : palette.MutedText;
        foreach (var vb in vizBars)
            if (vb != null) vb.Background = palette.AccentBrush;

        // Diğer sayfalar
        netStateTxt.Foreground = palette.PrimaryText;
        netRateTxt.Foreground = palette.SecondaryText;
        netTodayTxt.Foreground = palette.PrimaryText;
        if (hwHead != null) hwHead.Foreground = palette.PrimaryText;
        if (btHead != null) btHead.Foreground = palette.PrimaryText;
        if (clHead != null) clHead.Foreground = palette.PrimaryText;
        if (trHead != null) trHead.Foreground = palette.PrimaryText;
        focusBigTxt.Foreground = palette.PrimaryText;
        focusSubTxt.Foreground = palette.SecondaryText;

        for (int i = 0; i < 6; i++)
        {
            if (hwCard[i] != null) hwCard[i].Background = palette.CardBackground;
            if (hwVal[i] != null) hwVal[i].Foreground = palette.PrimaryText;
            if (hwLbl[i] != null) hwLbl[i].Foreground = palette.MutedText;
            if (hwIco[i] != null) hwIco[i].Foreground = palette.AccentBrush;
        }
        for (int i = 0; i < 4; i++)
        {
            if (hwTrack[i] != null) hwTrack[i].Background = palette.TrackBackground;
            if (hwBar[i] != null) hwBar[i].Background = palette.AccentBrush;
        }
        foreach (var b in themedButtons)
        {
            b.Background = palette.ControlBackground;
            if (b.Child is TextBlock tb) tb.Foreground = palette.PrimaryText;
        }

        // Sayfa noktaları ve ayar ikonu
        if (gearIcon != null) gearIcon.Foreground = palette.MutedText;
        UpdatePageDotStyles();
    }

    bool IsMediaShown() => session != null && DateTime.Now >= forceIdleUntil;

    void RefreshIdleOrMediaVisibility()
    {
        bool media = IsMediaShown();
        idleView.Visibility = media ? Visibility.Collapsed : Visibility.Visible;
        mediaView.Visibility = media ? Visibility.Visible : Visibility.Collapsed;
        bool showScene = expanded && pageIndex == 0 && !media;
        idleSceneLayer.BeginAnimation(OpacityProperty, new DoubleAnimation(showScene ? 1 : 0, TimeSpan.FromMilliseconds(180)));
    }

    void BuildPages()
    {
        for (int i = 0; i < pages.Length; i++)
        {
            pages[i] = new Border { Visibility = i == 0 ? Visibility.Visible : Visibility.Collapsed };
            full.Children.Add(pages[i]);
        }
        RebuildPageDots();

        // SAYFA 0: BOŞTA SAAT/TEMA & AKTİF MEDYA
        BuildIdleView();
        BuildMediaView();
        pages[0].Child = new Grid { Children = { idleView, mediaView } };

        // SAYFA 1: AĞ TRAFİĞİ
        netStateTxt.FontWeight = FontWeights.SemiBold;
        netStateTxt.Text = "Boşta";
        netRateTxt.Text = "Anlık: ↓ 0 B/s   ↑ 0 B/s";
        netRateTxt.Margin = new(0, 4, 0, 10);
        netTodayTxt.FontWeight = FontWeights.SemiBold;
        netTodayTxt.Text = "Bugün   ↓ 0 B   ↑ 0 B";
        pages[1].Child = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { netStateTxt, netRateTxt, netTodayTxt } };

        // SAYFA 2: DONANIM İZLEME (2x3 IZGARA)
        var hwRoot = new DockPanel();
        hwHead = Text(12, .9); hwHead.Text = "Donanım İzleme"; hwHead.FontWeight = FontWeights.SemiBold; hwHead.Margin = new(0, 0, 0, 6);
        DockPanel.SetDock(hwHead, Dock.Top);
        hwRoot.Children.Add(hwHead);

        var grid = new Grid();
        grid.ColumnDefinitions.Add(new()); grid.ColumnDefinitions.Add(new());
        for (int r = 0; r < 3; r++) grid.RowDefinitions.Add(new());

        string[] labels = { "CPU", "NET UP", "RAM", "NET DOWN", "PİL / GÜÇ", "DISK (C:)" };
        string[] glyphs = { "\uE950", "\uE74A", "\uE964", "\uE74B", "\uE83F", "\uEDA2" };
        int[] valMap = { 0, 4, 1, 5, 2, 3 };
        int[] barMap = { 0, -1, 1, -1, 2, 3 };

        for (int i = 0; i < 6; i++)
        {
            int vi = valMap[i], bi = barMap[i];
            hwCard[i] = new Border
            {
                Background = palette.CardBackground,
                CornerRadius = new(8), Margin = new(i % 2 == 0 ? 0 : 4, 2, i % 2 == 0 ? 4 : 0, 2), Padding = new(8, 4, 8, 4)
            };
            var dp = new DockPanel();
            hwIco[i] = new TextBlock
            {
                Text = glyphs[i], FontFamily = new("Segoe Fluent Icons, Segoe MDL2 Assets"), FontSize = 13,
                Foreground = palette.AccentBrush, VerticalAlignment = VerticalAlignment.Center, Margin = new(0, 0, 8, 0)
            };
            DockPanel.SetDock(hwIco[i], Dock.Left);
            dp.Children.Add(hwIco[i]);

            var sp = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            hwLbl[i] = Text(9, .6); hwLbl[i].Text = labels[i];
            hwVal[vi] = Text(12); hwVal[vi].FontWeight = FontWeights.SemiBold; hwVal[vi].Text = "0%";
            sp.Children.Add(hwLbl[i]); sp.Children.Add(hwVal[vi]);

            if (bi >= 0)
            {
                hwTrack[bi] = new Border { Height = 2.5, CornerRadius = new(1.2), Background = palette.TrackBackground, Margin = new(0, 2, 0, 0) };
                hwBar[bi] = new Border { Height = 2.5, CornerRadius = new(1.2), Background = palette.AccentBrush, HorizontalAlignment = HorizontalAlignment.Left, Width = 0 };
                hwTrack[bi].Child = hwBar[bi];
                sp.Children.Add(hwTrack[bi]);
            }
            dp.Children.Add(sp);
            hwCard[i].Child = dp;
            Grid.SetRow(hwCard[i], i / 2); Grid.SetColumn(hwCard[i], i % 2);
            grid.Children.Add(hwCard[i]);
        }
        hwRoot.Children.Add(grid);
        pages[2].Child = hwRoot;

        // SAYFA 3: BLUETOOTH
        var btRoot = new DockPanel();
        btHead = Text(12, .9); btHead.Text = "Bluetooth"; btHead.FontWeight = FontWeights.SemiBold;
        DockPanel.SetDock(btHead, Dock.Top);
        btRoot.Children.Add(btHead);
        btRoot.Children.Add(new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Hidden, Content = btList });
        pages[3].Child = btRoot;

        // SAYFA 4: PANO GEÇMİŞİ
        var clRoot = new DockPanel();
        var clTop = new DockPanel { Margin = new(0, 0, 0, 6) };
        clHead = Text(12, .9); clHead.Text = "Pano Geçmişi"; clHead.FontWeight = FontWeights.SemiBold;
        var clClear = SmallBtn("Temizle", () => { clips.Clear(); RenderClips(); });
        DockPanel.SetDock(clClear, Dock.Right);
        clTop.Children.Add(clHead); clTop.Children.Add(clClear);
        DockPanel.SetDock(clTop, Dock.Top);
        clRoot.Children.Add(clTop);
        clRoot.Children.Add(new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Hidden, Content = clipPanel });
        pages[4].Child = clRoot;

        // SAYFA 5: DOSYA TEPSİSİ
        var trRoot = new DockPanel();
        var trTop = new DockPanel { Margin = new(0, 0, 0, 6) };
        trHead = Text(12, .9); trHead.Text = "Dosya Tepsisi"; trHead.FontWeight = FontWeights.SemiBold;
        var trClear = SmallBtn("Boşalt", () => { trayFiles.Clear(); RenderTray(); });
        DockPanel.SetDock(trClear, Dock.Right);
        trTop.Children.Add(trHead); trTop.Children.Add(trClear);
        DockPanel.SetDock(trTop, Dock.Top);
        trRoot.Children.Add(trTop);
        trRoot.Children.Add(new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Hidden, Content = trayPanel });
        pages[5].Child = trRoot;

        // SAYFA 6: ODAK ZAMANLAYICI
        focusBigTxt.FontWeight = FontWeights.Bold; focusBigTxt.HorizontalAlignment = HorizontalAlignment.Center; focusBigTxt.Text = "25:00";
        focusSubTxt.HorizontalAlignment = HorizontalAlignment.Center; focusSubTxt.Text = "Odak oturumu hazır"; focusSubTxt.Margin = new(0, 0, 0, 8);
        var fBtns = new StackPanel
        {
            Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center,
            Children =
            {
                SmallBtn("15 dk", () => StartFocus(15)),
                SmallBtn("25 dk", () => StartFocus(25)),
                SmallBtn("45 dk", () => StartFocus(45)),
                SmallBtn("Durdur", () => { focusEnd = default; focusBigTxt.Text = "25:00"; focusSubTxt.Text = "Durduruldu"; })
            }
        };
        pages[6].Child = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { focusBigTxt, focusSubTxt, fBtns } };
    }

    void RebuildPageDots()
    {
        pageDots.Children.Clear();
        var active = GetActivePages();
        if (!active.Contains(pageIndex)) pageIndex = 0;

        foreach (int idx in active)
        {
            int target = idx;
            var dot = new Border
            {
                Width = 5, Height = idx == pageIndex ? 14 : 5, CornerRadius = new(2.5), Margin = new(0, 2.5, 0, 2.5),
                Cursor = Cursors.Hand, Tag = idx
            };
            dot.MouseLeftButtonDown += (_, _) => SwitchPage(target);
            pageDots.Children.Add(dot);
        }
        UpdatePageDotStyles();
    }

    void UpdatePageDotStyles()
    {
        foreach (UIElement el in pageDots.Children)
        {
            if (el is Border d && d.Tag is int idx)
            {
                bool active = idx == pageIndex;
                d.Height = active ? 14 : 5;
                d.Background = active ? palette.PrimaryText : palette.DotInactive;
            }
        }
    }

    void BuildIdleView()
    {
        idleView.Children.Clear();
        clockTxt.FontWeight = FontWeights.Bold;
        clockTxt.Effect = new DropShadowEffect { BlurRadius = 10, ShadowDepth = 1, Opacity = 0.38, Color = Colors.Black };
        dateTxt.FontWeight = FontWeights.Medium;
        dateTxt.Effect = new DropShadowEffect { BlurRadius = 8, ShadowDepth = 1, Opacity = 0.32, Color = Colors.Black };
        dateTxt.Margin = new Thickness(2, 2, 0, 0);

        var leftStack = new StackPanel
        {
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Left,
            Margin = new(12, 0, 0, 4),
            Children = { clockTxt, dateTxt }
        };
        idleView.Children.Add(leftStack);
        UpdateIdleClockText();
    }

    void UpdateIdleClockText()
    {
        var now = DateTime.Now;
        string fmt = settings.IdleUse12Hour
            ? (settings.IdleShowSeconds ? "hh:mm:ss" : "hh:mm")
            : (settings.IdleShowSeconds ? "HH:mm:ss" : "HH:mm");
        clockTxt.Text = now.ToString(fmt);
        clockTxt.FontSize = settings.IdleShowSeconds ? 31 : 40;
        dateTxt.Text = now.ToString("dddd, MMMM d", Tr);
    }

    void BuildMediaView()
    {
        Detach(art);
        Detach(title);
        Detach(artist);
        Detach(sourceTxt);
        Detach(lyric);
        Detach(posTxt);
        Detach(remTxt);
        Detach(sourceSwitcher);
        Detach(visualizerPanel);

        mediaView.Children.Clear();
        mediaView.RowDefinitions.Clear();
        mediaView.ColumnDefinitions.Clear();

        double coverSize = settings.MediaLayout switch
        {
            MediaLayoutMode.LargeCover => 84,
            MediaLayoutMode.Compact => 48,
            _ => 56
        };
        double coverRadius = settings.MediaCoverShape switch
        {
            CoverShape.Circle => coverSize / 2.0,
            CoverShape.Sharp => 3,
            _ => 12
        };

        // Albüm kapağı + sağ alt köşe uygulama rozeti (Ekran Görüntüsü 2)
        var coverHost = new Grid { Width = coverSize, Height = coverSize, Margin = new(0, 0, 12, 0), VerticalAlignment = VerticalAlignment.Center };
        coverFrame = new Border
        {
            Width = coverSize, Height = coverSize, CornerRadius = new(coverRadius),
            Background = new SolidColorBrush(Color.FromRgb(42, 46, 58)), ClipToBounds = true
        };
        art.Clip = new RectangleGeometry(new Rect(0, 0, coverSize, coverSize), coverRadius, coverRadius);
        coverFrame.Child = art;
        coverHost.Children.Add(coverFrame);

        appBadgeIcon = new TextBlock { Text = "♪", FontSize = 9.5, FontWeight = FontWeights.Bold, Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        appBadgeFrame = new Border
        {
            Width = 20, Height = 20, CornerRadius = new(10),
            HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom,
            Margin = new(0, 0, -2, -2),
            BorderBrush = new SolidColorBrush(Color.FromArgb(200, 12, 14, 18)), BorderThickness = new(1.5),
            Background = new SolidColorBrush(Color.FromRgb(40, 140, 240)),
            Child = appBadgeIcon,
            Visibility = settings.MediaShowAppBadge ? Visibility.Visible : Visibility.Collapsed
        };
        coverHost.Children.Add(appBadgeFrame);

        // Ekolayzer / ritim noktaları (Ekran Görüntüsü 2 sağ üst)
        visualizerPanel.Children.Clear();
        visualizerPanel.Visibility = settings.MediaShowVisualizer ? Visibility.Visible : Visibility.Collapsed;
        for (int i = 0; i < vizBars.Length; i++)
        {
            vizBars[i] = new Border
            {
                Width = 3.2, Height = 4, CornerRadius = new(1.6),
                Margin = new(2, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center,
                Background = palette.AccentBrush, Opacity = 0.85
            };
            visualizerPanel.Children.Add(vizBars[i]);
        }

        // Başlık + Kayan Yazı konteyneri
        title.FontWeight = FontWeights.SemiBold;
        title.TextTrimming = settings.MediaMarqueeTitle ? TextTrimming.None : TextTrimming.CharacterEllipsis;
        title.RenderTransform = titleMarqueeTransform;
        titleClipBox = new Border { ClipToBounds = true, Child = title };

        var titleRow = new DockPanel();
        DockPanel.SetDock(visualizerPanel, Dock.Right);
        titleRow.Children.Add(visualizerPanel);
        titleRow.Children.Add(titleClipBox);

        var names = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { titleRow, artist, sourceTxt } };

        // Canlı şarkı sözü
        lyric.HorizontalAlignment = HorizontalAlignment.Center;
        lyric.VerticalAlignment = VerticalAlignment.Center;
        lyric.Visibility = settings.MediaShowLyrics ? Visibility.Visible : Visibility.Collapsed;

        // Tıklanabilir / sarılabilir İlerleme Çubuğu (Ekran Görüntüsü 2)
        var progRow = new DockPanel
        {
            VerticalAlignment = VerticalAlignment.Center,
            Visibility = settings.MediaShowProgress ? Visibility.Visible : Visibility.Collapsed
        };
        DockPanel.SetDock(posTxt, Dock.Left);
        DockPanel.SetDock(remTxt, Dock.Right);

        progFill = new Border { Height = 6, CornerRadius = new(3), Background = palette.AccentBrush, HorizontalAlignment = HorizontalAlignment.Left, Width = 0 };
        progThumb = new Border { Width = 3, Height = 13, CornerRadius = new(1.5), Background = palette.AccentBrush, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center, Margin = new(0) };

        var barGrid = new Grid { VerticalAlignment = VerticalAlignment.Center, Height = 14, Cursor = Cursors.Hand, Background = Brushes.Transparent };
        barBg = new Border { Height = 6, CornerRadius = new(3), Background = palette.TrackBackground, VerticalAlignment = VerticalAlignment.Center, ClipToBounds = true };
        barBg.Child = progFill;
        barGrid.Children.Add(barBg);
        barGrid.Children.Add(progThumb);
        barGrid.MouseLeftButtonDown += async (_, e) =>
        {
            if (session == null || lastTrackDurationSec <= 0 || barBg.ActualWidth <= 0) return;
            double ratio = Math.Clamp(e.GetPosition(barGrid).X / barBg.ActualWidth, 0, 1);
            var target = TimeSpan.FromSeconds(ratio * lastTrackDurationSec);
            try { await session.TryChangePlaybackPositionAsync(target.Ticks); } catch { }
        };

        var barWrap = new Border { Margin = new(9, 0, 9, 0), Child = barGrid };
        progRow.Children.Add(posTxt);
        progRow.Children.Add(remTxt);
        progRow.Children.Add(barWrap);

        // Alt Kontroller (Ekran Görüntüsü 2: Sol kaynak hapı, Orta dairesel butonlar, Sağ şarkı sözü butonu)
        sourceCapsule = new Border
        {
            CornerRadius = new(16), Padding = new(5, 4, 5, 4),
            Background = palette.ControlBackground,
            HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center,
            Child = sourceSwitcher,
            Visibility = settings.MediaShowSourceSwitcher ? Visibility.Visible : Visibility.Collapsed
        };

        (prevBtnBorder, prevIcon) = CircleMediaBtn("\uE892", 34, 14, () => { _ = session?.TrySkipPreviousAsync(); });
        (playBtnBorder, playIcon) = CircleMediaBtn(isPlaying ? "\uE769" : "\uE768", 42, 16, () => { _ = session?.TryTogglePlayPauseAsync(); });
        (nextBtnBorder, nextIcon) = CircleMediaBtn("\uE893", 34, 14, () => { _ = session?.TrySkipNextAsync(); });
        playBtnBorder.Margin = new Thickness(8, 0, 8, 0);

        var controls = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Children = { prevBtnBorder, playBtnBorder, nextBtnBorder }
        };

        lyricToggleIcon = new TextBlock
        {
            Text = "\uE8BD", FontFamily = new("Segoe Fluent Icons, Segoe MDL2 Assets"), FontSize = 13,
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
        };
        lyricToggleBtn = new Border
        {
            Width = 34, Height = 34, CornerRadius = new(17), Cursor = Cursors.Hand,
            HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center,
            BorderThickness = new(1.2), ToolTip = "Canlı şarkı sözlerini aç / kapat",
            Child = lyricToggleIcon,
            Visibility = settings.MediaShowLyricToggle ? Visibility.Visible : Visibility.Collapsed
        };
        lyricToggleBtn.MouseLeftButtonDown += (_, _) =>
        {
            settings.MediaShowLyrics = !settings.MediaShowLyrics;
            settings.Save();
            lyric.Visibility = settings.MediaShowLyrics ? Visibility.Visible : Visibility.Collapsed;
            ApplyThemeToControls();
            var parts = track.Split('\n', 3);
            if (settings.MediaShowLyrics && parts.Length == 3) _ = LoadLyrics(track, parts[1], parts[2]);
        };

        var bottomRow = new Grid();
        bottomRow.Children.Add(sourceCapsule);
        bottomRow.Children.Add(controls);
        bottomRow.Children.Add(lyricToggleBtn);

        if (settings.MediaLayout == MediaLayoutMode.LargeCover)
        {
            mediaView.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
            mediaView.ColumnDefinitions.Add(new() { Width = new GridLength(1, GridUnitType.Star) });
            var rightCol = new Grid();
            rightCol.RowDefinitions.Add(new() { Height = GridLength.Auto });
            rightCol.RowDefinitions.Add(new() { Height = new GridLength(1, GridUnitType.Star) });
            rightCol.RowDefinitions.Add(new() { Height = GridLength.Auto });
            rightCol.RowDefinitions.Add(new() { Height = GridLength.Auto });
            Grid.SetRow(names, 0); Grid.SetRow(lyric, 1); Grid.SetRow(progRow, 2); Grid.SetRow(bottomRow, 3);
            rightCol.Children.Add(names); rightCol.Children.Add(lyric); rightCol.Children.Add(progRow); rightCol.Children.Add(bottomRow);
            Grid.SetColumn(coverHost, 0); Grid.SetColumn(rightCol, 1);
            mediaView.Children.Add(coverHost);
            mediaView.Children.Add(rightCol);
        }
        else if (settings.MediaLayout == MediaLayoutMode.Compact)
        {
            mediaView.RowDefinitions.Add(new() { Height = new GridLength(1, GridUnitType.Star) });
            mediaView.RowDefinitions.Add(new() { Height = GridLength.Auto });
            var top = new DockPanel();
            DockPanel.SetDock(coverHost, Dock.Left);
            top.Children.Add(coverHost);
            top.Children.Add(names);
            var low = new StackPanel { Children = { progRow, new Border { Height = 6 }, bottomRow } };
            Grid.SetRow(top, 0); Grid.SetRow(low, 1);
            mediaView.Children.Add(top);
            mediaView.Children.Add(low);
        }
        else
        {
            // Standard — Ekran Görüntüsü 2 düzeni
            mediaView.RowDefinitions.Add(new() { Height = GridLength.Auto });
            mediaView.RowDefinitions.Add(new() { Height = new GridLength(1, GridUnitType.Star) });
            mediaView.RowDefinitions.Add(new() { Height = GridLength.Auto });
            mediaView.RowDefinitions.Add(new() { Height = GridLength.Auto });

            var top = new DockPanel();
            DockPanel.SetDock(coverHost, Dock.Left);
            top.Children.Add(coverHost);
            top.Children.Add(names);

            progRow.Margin = new Thickness(0, 4, 0, 6);
            Grid.SetRow(top, 0); Grid.SetRow(lyric, 1); Grid.SetRow(progRow, 2); Grid.SetRow(bottomRow, 3);
            mediaView.Children.Add(top);
            mediaView.Children.Add(lyric);
            mediaView.Children.Add(progRow);
            mediaView.Children.Add(bottomRow);
        }

        UpdateAppBadge(session?.SourceAppUserModelId ?? "");
        ApplyThemeToControls();
    }

    (Border, TextBlock) CircleMediaBtn(string glyph, double size, double fontSize, Action onClick)
    {
        var ic = new TextBlock
        {
            Text = glyph, FontFamily = new("Segoe Fluent Icons, Segoe MDL2 Assets"), FontSize = fontSize,
            Foreground = palette.AccentBrush, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
        };
        var b = new Border
        {
            Width = size, Height = size, CornerRadius = new(size / 2.0),
            Background = palette.ControlBackground, Cursor = Cursors.Hand, Child = ic
        };
        b.MouseLeftButtonDown += (_, e) => { e.Handled = true; onClick(); };
        return (b, ic);
    }

    void UpdateAppBadge(string appId)
    {
        if (appBadgeFrame == null || appBadgeIcon == null) return;
        var (tag, col) = AppVisual(appId);
        appBadgeIcon.Text = tag;
        appBadgeFrame.Background = new SolidColorBrush(col);
    }

    static (string Tag, Color Color) AppVisual(string appId)
    {
        if (appId.Contains("Spotify", StringComparison.OrdinalIgnoreCase)) return ("S", Color.FromRgb(30, 215, 96));
        if (appId.Contains("Edge", StringComparison.OrdinalIgnoreCase)) return ("E", Color.FromRgb(22, 138, 224));
        if (appId.Contains("Chrome", StringComparison.OrdinalIgnoreCase)) return ("C", Color.FromRgb(234, 67, 53));
        if (appId.Contains("Firefox", StringComparison.OrdinalIgnoreCase)) return ("F", Color.FromRgb(255, 113, 57));
        if (appId.Contains("Brave", StringComparison.OrdinalIgnoreCase)) return ("B", Color.FromRgb(251, 84, 43));
        if (appId.Contains("VLC", StringComparison.OrdinalIgnoreCase)) return ("V", Color.FromRgb(255, 136, 0));
        return ("♪", Color.FromRgb(98, 114, 164));
    }

    void SwitchPage(int idx)
    {
        pageIndex = idx;
        for (int i = 0; i < pages.Length; i++)
            pages[i].Visibility = i == idx ? Visibility.Visible : Visibility.Collapsed;

        UpdatePageDotStyles();
        RefreshIdleOrMediaVisibility();

        if (idx == 3) _ = UpdateBluetooth();
        if (idx == 4) RenderClips();
        if (idx == 5) RenderTray();
    }

    static TextBlock Text(double size, double opacity = 1) => new()
    { FontSize = size, Foreground = Brushes.White, Opacity = opacity, TextTrimming = TextTrimming.CharacterEllipsis };

    Border SmallBtn(string label, Action click)
    {
        var tb = new TextBlock { Text = label, FontSize = 11, Foreground = palette.PrimaryText, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        var b = new Border
        {
            Background = palette.ControlBackground, CornerRadius = new(7),
            Padding = new(9, 4, 9, 4), Margin = new(3, 0, 3, 0),
            Cursor = Cursors.Hand, Child = tb
        };
        b.MouseLeftButtonDown += (_, e) => { e.Handled = true; click(); };
        themedButtons.Add(b);
        return b;
    }

    double TargetCollapsedWidth() =>
        (alert != "" || track != "" || focusEnd != default) ? settings.CollapsedActiveWidth : settings.CollapsedWidth;

    void Expand(bool on)
    {
        expanded = on;
        currentCornerRadius = on ? settings.ExpandedCornerRadius : settings.CollapsedHeight / 2.0;
        pill.CornerRadius = new(currentCornerRadius);

        Animate(WidthProperty, on ? settings.ExpandedWidth : TargetCollapsedWidth());
        Animate(HeightProperty, on ? settings.ExpandedHeight : settings.CollapsedHeight);
        compact.BeginAnimation(OpacityProperty, new DoubleAnimation(on ? 0 : 1, TimeSpan.FromMilliseconds(120)));
        full.BeginAnimation(OpacityProperty, new DoubleAnimation(on ? 1 : 0, TimeSpan.FromMilliseconds(180)));
        pageDots.BeginAnimation(OpacityProperty, new DoubleAnimation(on ? 1 : 0, TimeSpan.FromMilliseconds(180)));
        gearBtn.BeginAnimation(OpacityProperty, new DoubleAnimation(on ? 0.85 : 0, TimeSpan.FromMilliseconds(180)));
        gearBtn.IsHitTestVisible = on;
        full.IsHitTestVisible = on;
        RefreshIdleOrMediaVisibility();
        UpdatePillClip();
    }

    void Animate(DependencyProperty p, double to)
    {
        var anim = new DoubleAnimation(to, TimeSpan.FromMilliseconds(settings.AnimationMs));
        if (settings.BounceAnimation)
            anim.EasingFunction = new BackEase { Amplitude = 0.22, EasingMode = EasingMode.EaseOut };
        else
            anim.EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut };
        pill.BeginAnimation(p, anim);
    }

    void StartFocus(int mins)
    {
        focusEnd = DateTime.Now.AddMinutes(mins);
        focusSubTxt.Text = $"{mins} dakikalık odak oturumu aktif";
    }

    void OpenCustomMenu(Point screenDipPos)
    {
        if (menuWindow != null)
        {
            try { menuWindow.Close(); } catch { }
            menuWindow = null;
        }
        previousWindow = GetForegroundWindow();

        menuWindow = new IslandMenuWindow(
            screenDipPos,
            settings,
            islandHidden: userHidden,
            autostart: StartupHelper.IsEnabled(),
            openSettings: OpenSettingsWindow,
            toggleIslandVisibility: () =>
            {
                userHidden = !userHidden;
                Visibility = userHidden ? Visibility.Hidden : Visibility.Visible;
            },
            toggleAutostart: () => StartupHelper.SetEnabled(!StartupHelper.IsEnabled()),
            pickBg: mode =>
            {
                settings.BackgroundMode = mode;
                settings.BackgroundOpacity = mode switch
                {
                    BackgroundMode.Transparent => 0.40,
                    BackgroundMode.FrostedGlass => 0.78,
                    BackgroundMode.PureBlack => 0.98,
                    BackgroundMode.PureWhite => 0.95,
                    BackgroundMode.SoftLight => 0.94,
                    _ => 0.90
                };
                settings.Save();
                ApplySettings(rebuildLayout: false);
            },
            pickIdle: style =>
            {
                settings.IdleTheme = style;
                settings.Save();
                ApplySettings(rebuildLayout: false);
            },
            toggleLyrics: () =>
            {
                settings.MediaShowLyrics = !settings.MediaShowLyrics;
                settings.Save();
                ApplySettings(rebuildLayout: false);
                var p = track.Split('\n', 3);
                if (settings.MediaShowLyrics && p.Length == 3) _ = LoadLyrics(track, p[1], p[2]);
            },
            toggleClips: () =>
            {
                settings.ShowClips = !settings.ShowClips;
                settings.Save();
                if (!settings.ShowClips) { clips.Clear(); RenderClips(); }
            },
            toggleDots: () =>
            {
                settings.ShowDots = !settings.ShowDots;
                settings.Save();
                CheckPrivacy();
            },
            toggleAlerts: () =>
            {
                settings.ShowAlerts = !settings.ShowAlerts;
                settings.Save();
            },
            googleClip: () =>
            {
                var q = clips.FirstOrDefault();
                if (!string.IsNullOrWhiteSpace(q))
                    Process.Start(new ProcessStartInfo($"https://www.google.com/search?q={Uri.EscapeDataString(q.Trim())}") { UseShellExecute = true });
            },
            startFocus25: () => StartFocus(25),
            stopFocus: () => { focusEnd = default; focusBigTxt.Text = "25:00"; focusSubTxt.Text = "Durduruldu"; },
            exitApp: Close);

        menuWindow.Closed += (_, _) =>
        {
            menuWindow = null;
            if (settingsWindow == null && previousWindow != IntPtr.Zero)
                SetForegroundWindow(previousWindow);
            if (!pill.IsMouseOver && !previewPinned && settings.Trigger == ExpandTrigger.Hover)
                Expand(false);
        };

        menuWindow.Show();
        menuWindow.Activate();
    }

    async Task Tick()
    {
        var hide = userHidden || (settings.HideInFullscreen && !previewPinned && Fullscreen());
        Visibility = hide ? Visibility.Hidden : Visibility.Visible;
        if (ticks++ % 5 == 0) CheckPrivacy();
        CheckSystem();

        UpdateIdleClockText();
        if (idleOrbit != null) idleOrbit.Angle = (DateTime.Now.Second * 6 + DateTime.Now.Millisecond * 0.006 + 180) % 360;
        if (DateTime.Now > alertUntil) alert = "";

        var left = focusEnd - DateTime.Now;
        if (focusEnd != default)
        {
            if (left <= TimeSpan.Zero)
            {
                focusEnd = default; focusBigTxt.Text = "00:00"; focusSubTxt.Text = "Tamamlandı!";
                SystemSounds.Exclamation.Play();
                Alert("Odak süresi doldu");
            }
            else focusBigTxt.Text = $"{left:mm\\:ss}";
        }

        // Günlük ağ sayacı arka planda da doğru toplansın (kapalıyken 2 sn'de bir, açıkken her tick)
        if (!hide && ((expanded && (pageIndex == 1 || pageIndex == 2)) || ticks % 6 == 0))
            UpdateNetwork();
        if (!hide && expanded && pageIndex == 2 && ticks % 2 == 0)
            UpdateHardware();

        // Ritim noktaları ve başlık kaydırma animasyonu
        if (!hide && expanded && pageIndex == 0 && IsMediaShown())
        {
            UpdateVisualizer();
            UpdateMarquee();
        }

        if (busy) return;
        busy = true;
        try { if (!hide) await UpdateMedia(); }
        catch { }
        finally { busy = false; }

        compact.Text = alert != "" ? alert
            : focusEnd != default ? $"⏱ {left:mm\\:ss}"
            : track != "" ? "♪ " + title.Text
            : DateTime.Now.ToString(settings.IdleUse12Hour ? "hh:mm" : "HH:mm");

        if (!expanded && !previewPinned && menuWindow == null)
        {
            double want = TargetCollapsedWidth();
            if (Math.Abs(pill.Width - want) > 1) Animate(WidthProperty, want);
        }
    }

    void UpdateVisualizer()
    {
        if (!settings.MediaShowVisualizer) return;
        for (int i = 0; i < vizBars.Length; i++)
        {
            if (vizBars[i] == null) continue;
            vizBars[i].Height = isPlaying ? rng.Next(4, 15) : 3.5;
        }
    }

    void UpdateMarquee()
    {
        if (!settings.MediaMarqueeTitle || titleClipBox == null)
        {
            titleMarqueeTransform.X = 0;
            return;
        }
        double overflow = title.ActualWidth - titleClipBox.ActualWidth;
        if (overflow <= 6) { titleMarqueeTransform.X = 0; return; }
        double cycle = (ticks * 0.35) % (overflow / 18.0 + 4.0);
        double offset = cycle < 1.5 ? 0 : Math.Min(overflow + 10, (cycle - 1.5) * 18.0);
        titleMarqueeTransform.X = -offset;
    }

    async Task UpdateMedia()
    {
        Session resolved = null;
        if (smtc != null)
        {
            var allSessions = smtc.GetSessions();
            if (!string.IsNullOrEmpty(manualSessionId))
                resolved = allSessions.FirstOrDefault(x => x.SourceAppUserModelId == manualSessionId);
            if (resolved == null)
            {
                manualSessionId = null;
                resolved = smtc.GetCurrentSession();
            }
        }
        session = resolved;

        if (session == null)
        {
            if (track != "")
            {
                track = ""; hasArt = false; art.Source = null; albumAccentColor = null; isPlaying = false;
                ApplySettings(rebuildLayout: false);
            }
            RefreshIdleOrMediaVisibility();
            return;
        }

        RefreshIdleOrMediaVisibility();

        var info = await session.TryGetMediaPropertiesAsync();
        var appId = session.SourceAppUserModelId ?? "";
        var key = appId + "\n" + info.Artist + "\n" + info.Title;
        if (key != track)
        {
            track = key; hasArt = false; art.Source = null; lines = new();
            titleMarqueeTransform.X = 0;
            title.Text = string.IsNullOrWhiteSpace(info.Title) ? "Bilinmeyen Parça" : info.Title;
            artist.Text = info.Artist ?? "";
            sourceTxt.Text = appId.Contains("Spotify", StringComparison.OrdinalIgnoreCase) ? "Spotify üzerinden oynatılıyor"
                : appId.Contains("Edge", StringComparison.OrdinalIgnoreCase) ? "Edge üzerinden oynatılıyor"
                : appId.Contains("Chrome", StringComparison.OrdinalIgnoreCase) ? "Chrome üzerinden oynatılıyor"
                : appId.Contains("Firefox", StringComparison.OrdinalIgnoreCase) ? "Firefox üzerinden oynatılıyor"
                : "Medya oynatılıyor";
            UpdateAppBadge(appId);
            _ = LoadLyrics(key, info.Artist ?? "", info.Title ?? "");
            RebuildSourceSwitcher();
        }

        if (!hasArt && info.Thumbnail != null)
        {
            using var stream = await info.Thumbnail.OpenReadAsync();
            var copy = new MemoryStream();
            await stream.AsStreamForRead().CopyToAsync(copy);
            copy.Position = 0;
            var bmp = new BitmapImage();
            bmp.BeginInit(); bmp.CacheOption = BitmapCacheOption.OnLoad; bmp.DecodePixelWidth = 140; bmp.StreamSource = copy; bmp.EndInit();
            bmp.Freeze();
            art.Source = bmp;
            hasArt = true;

            var dom = ThemeEngine.ExtractDominantColor(bmp);
            if (dom != albumAccentColor)
            {
                albumAccentColor = dom;
                if (settings.UseDynamicAccent || settings.MediaUseAlbumTint || settings.BackgroundMode == BackgroundMode.AdaptiveAlbum)
                    ApplySettings(rebuildLayout: false);
            }
        }

        isPlaying = session.GetPlaybackInfo().PlaybackStatus == Playback.Playing;
        if (playIcon != null) playIcon.Text = isPlaying ? "\uE769" : "\uE768";

        var tl = session.GetTimelineProperties();
        lastTrackDurationSec = tl.EndTime.TotalSeconds;
        var pos = tl.Position + (isPlaying ? DateTimeOffset.Now - tl.LastUpdatedTime : TimeSpan.Zero);
        if (pos < TimeSpan.Zero) pos = TimeSpan.Zero;
        if (tl.EndTime > TimeSpan.Zero && pos > tl.EndTime) pos = tl.EndTime;

        posTxt.Text = $"{(int)pos.TotalMinutes}:{pos.Seconds:D2}";
        var rem = tl.EndTime - pos;
        remTxt.Text = tl.EndTime > TimeSpan.Zero ? $"-{(int)rem.TotalMinutes}:{Math.Max(0, rem.Seconds):D2}" : "";

        if (barBg != null && progFill != null && progThumb != null && tl.EndTime.TotalSeconds > 0)
        {
            double trackW = barBg.ActualWidth > 10 ? barBg.ActualWidth : 230;
            double ratio = Math.Clamp(pos.TotalSeconds / tl.EndTime.TotalSeconds, 0, 1);
            double fillW = ratio * trackW;
            progFill.Width = fillW;
            progThumb.Margin = new Thickness(Math.Clamp(fillW - 1.5, 0, Math.Max(0, trackW - 3)), 0, 0, 0);
        }

        lyric.Text = settings.MediaShowLyrics ? lines.LastOrDefault(x => x.At <= pos).Line ?? "" : "";
    }

    void RebuildSourceSwitcher()
    {
        sourceSwitcher.Children.Clear();
        if (smtc == null) return;
        foreach (var s in smtc.GetSessions().Take(3))
        {
            var id = s.SourceAppUserModelId ?? "";
            var (tag, col) = AppVisual(id);
            bool active = id == session?.SourceAppUserModelId;
            bool playingNow = s.GetPlaybackInfo().PlaybackStatus == Playback.Playing;

            var wrap = new Grid { Width = 26, Height = 26, Margin = new(2, 0, 2, 0), Cursor = Cursors.Hand };
            var badge = new Border
            {
                Width = 24, Height = 24, CornerRadius = new(12),
                Background = new SolidColorBrush(col),
                BorderBrush = active ? palette.AccentBrush : Brushes.Transparent,
                BorderThickness = new(active ? 1.8 : 0),
                Child = new TextBlock { Text = tag, FontSize = 10, FontWeight = FontWeights.Bold, Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }
            };
            wrap.Children.Add(badge);

            if (playingNow || active)
            {
                wrap.Children.Add(new Ellipse
                {
                    Width = 7, Height = 7, Fill = new SolidColorBrush(Color.FromRgb(48, 209, 88)),
                    Stroke = new SolidColorBrush(Color.FromRgb(18, 20, 26)), StrokeThickness = 1,
                    HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom
                });
            }

            wrap.MouseLeftButtonDown += (_, e) =>
            {
                e.Handled = true;
                manualSessionId = id;
                session = s;
                track = "";
                RebuildSourceSwitcher();
            };
            sourceSwitcher.Children.Add(wrap);
        }
    }

    async Task LoadLyrics(string key, string who, string what)
    {
        if (!settings.MediaShowLyrics || string.IsNullOrWhiteSpace(what)) return;
        string cacheKey = (who + "|" + what).ToLowerInvariant();
        if (lyricsCache.TryGetValue(cacheKey, out var cached))
        {
            if (key == track) lines = cached;
            return;
        }

        try
        {
            string synced = await FetchSyncedLyricsAsync($"https://lrclib.net/api/get?artist_name={Uri.EscapeDataString(who)}&track_name={Uri.EscapeDataString(what)}");
            if (string.IsNullOrWhiteSpace(synced))
            {
                var q = string.IsNullOrWhiteSpace(who) ? what : $"{who} {what}";
                synced = await FetchSyncedLyricsFromSearchAsync($"https://lrclib.net/api/search?q={Uri.EscapeDataString(q)}");
            }
            if (string.IsNullOrWhiteSpace(synced)) return;

            var found = Regex.Matches(synced, @"\[(\d+):(\d+(?:\.\d+)?)\](.*)")
                .Select(m => (TimeSpan.FromSeconds(int.Parse(m.Groups[1].Value) * 60 +
                    double.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture)), m.Groups[3].Value.Trim()))
                .Where(x => !string.IsNullOrWhiteSpace(x.Item2))
                .ToList();
            lyricsCache[cacheKey] = found;
            if (key == track) lines = found;
        }
        catch { }
    }

    async Task<string> FetchSyncedLyricsAsync(string url)
    {
        try
        {
            using var doc = JsonDocument.Parse(await http.GetStringAsync(url));
            if (doc.RootElement.TryGetProperty("syncedLyrics", out var prop) && prop.ValueKind == JsonValueKind.String)
                return prop.GetString();
        }
        catch { }
        return null;
    }

    async Task<string> FetchSyncedLyricsFromSearchAsync(string url)
    {
        try
        {
            using var doc = JsonDocument.Parse(await http.GetStringAsync(url));
            if (doc.RootElement.ValueKind == JsonValueKind.Array)
            {
                foreach (var el in doc.RootElement.EnumerateArray())
                    if (el.TryGetProperty("syncedLyrics", out var prop) && prop.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(prop.GetString()))
                        return prop.GetString();
            }
        }
        catch { }
        return null;
    }

    void UpdateNetwork()
    {
        long rx = 0, tx = 0;
        foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
        {
            if (ni.OperationalStatus != OperationalStatus.Up || ni.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
            var st = ni.GetIPv4Statistics();
            rx += st.BytesReceived; tx += st.BytesSent;
        }
        var now = DateTime.Now;
        if (DateTime.Today != todayDate) { todayDate = DateTime.Today; todayRx = todayTx = 0; }
        if (lastRx > 0 && rx >= lastRx)
        {
            double dt = Math.Max(0.25, (now - lastNetCheck).TotalSeconds);
            long dRx = rx - lastRx, dTx = Math.Max(0, tx - lastTx);
            todayRx += dRx; todayTx += dTx;
            double downBps = dRx / dt, upBps = dTx / dt;
            lastDownMbps = (downBps * 8) / 1_000_000.0;
            lastUpMbps = (upBps * 8) / 1_000_000.0;

            netStateTxt.Text = (downBps + upBps) > 4096 ? "Aktif" : "Boşta";
            netRateTxt.Text = $"Anlık: ↓ {FmtBytes((long)downBps)}/s   ↑ {FmtBytes((long)upBps)}/s";
            netTodayTxt.Text = $"Bugün   ↓ {FmtBytes(todayRx)}   ↑ {FmtBytes(todayTx)}";
        }
        lastRx = rx; lastTx = tx; lastNetCheck = now;
    }

    double ReadCpuPercent()
    {
        if (!GetSystemTimes(out var idle, out var kernel, out var user)) return 0;
        ulong dIdle = idle - prevIdle, dKernel = kernel - prevKernel, dUser = user - prevUser;
        prevIdle = idle; prevKernel = kernel; prevUser = user;
        ulong total = dKernel + dUser;
        return total == 0 ? 0 : Math.Clamp((1.0 - (double)dIdle / total) * 100.0, 0, 100);
    }

    void UpdateHardware()
    {
        double cpu = ReadCpuPercent();
        double diskPct = 0;
        try
        {
            var drv = new DriveInfo("C");
            if (drv.IsReady && drv.TotalSize > 0)
                diskPct = Math.Clamp((1.0 - (double)drv.AvailableFreeSpace / drv.TotalSize) * 100.0, 0, 100);
        }
        catch { }

        GetGlobalMemoryStatusEx(out var mem);
        double totalGb = mem.ullTotalPhys / 1073741824.0;
        double usedGb = (mem.ullTotalPhys - mem.ullAvailPhys) / 1073741824.0;
        double ramPct = totalGb > 0 ? (usedGb / totalGb) * 100.0 : 0;

        bool hasBat = GetSystemPowerStatus(out var p) && p.Percent <= 100;
        double BarW(int i, double pct) => Math.Clamp(pct / 100.0, 0, 1) * (hwTrack[i]?.ActualWidth > 10 ? hwTrack[i].ActualWidth : 110);

        hwVal[0].Text = $"{cpu:0}%"; hwBar[0].Width = BarW(0, cpu);
        hwVal[1].Text = $"{usedGb:0.0} / {totalGb:0.0} GB"; hwBar[1].Width = BarW(1, ramPct);
        hwVal[2].Text = hasBat ? $"{p.Percent}% {(plugged ? "⚡" : "")}" : "AC Güç";
        hwBar[2].Width = BarW(2, hasBat ? p.Percent : 100);
        hwVal[3].Text = $"{diskPct:0}%"; hwBar[3].Width = BarW(3, diskPct);
        hwVal[4].Text = $"{lastUpMbps:0.0} Mbps";
        hwVal[5].Text = $"{lastDownMbps:0.0} Mbps";
    }

    async Task UpdateBluetooth()
    {
        btList.Children.Clear();
        try
        {
            var selector = BluetoothDevice.GetDeviceSelectorFromConnectionStatus(BluetoothConnectionStatus.Connected);
            var devices = await DeviceInformation.FindAllAsync(selector);
            if (devices.Count == 0)
            {
                var empty = new TextBlock { Text = "Bağlı cihaz yok", FontSize = 12, Foreground = palette.MutedText, HorizontalAlignment = HorizontalAlignment.Center, Margin = new(0, 28, 0, 0) };
                btList.Children.Add(empty);
                return;
            }
            foreach (var d in devices.Take(5))
            {
                var row = new Border { Background = palette.CardBackground, CornerRadius = new(8), Padding = new(10, 6, 10, 6), Margin = new(0, 4, 0, 0) };
                row.Child = new TextBlock { Text = "●  " + d.Name, FontSize = 12, Foreground = palette.PrimaryText, TextTrimming = TextTrimming.CharacterEllipsis };
                btList.Children.Add(row);
            }
        }
        catch
        {
            btList.Children.Add(new TextBlock { Text = "Cihaz yok", FontSize = 12, Foreground = palette.MutedText, HorizontalAlignment = HorizontalAlignment.Center, Margin = new(0, 28, 0, 0) });
        }
    }

    void RenderClips()
    {
        clipPanel.Children.Clear();
        if (clips.Count == 0)
        {
            clipPanel.Children.Add(new TextBlock { Text = "Henüz kopyalanan metin yok", FontSize = 12, Foreground = palette.MutedText, HorizontalAlignment = HorizontalAlignment.Center, Margin = new(0, 24, 0, 0) });
            return;
        }
        foreach (var c in clips)
        {
            var single = Regex.Replace(c.Trim(), @"\s+", " ");
            var row = new Border { Background = palette.CardBackground, CornerRadius = new(7), Padding = new(8, 5, 8, 5), Margin = new(0, 2, 0, 2), Cursor = Cursors.Hand };
            row.Child = new TextBlock { Text = single, FontSize = 11, Foreground = palette.PrimaryText, TextTrimming = TextTrimming.CharacterEllipsis };
            row.MouseLeftButtonDown += (_, _) =>
            {
                try { Clipboard.SetDataObject(c, true); Alert("Panoya kopyalandı"); } catch { }
            };
            clipPanel.Children.Add(row);
        }
    }

    void RenderTray()
    {
        trayPanel.Children.Clear();
        if (trayFiles.Count == 0)
        {
            trayPanel.Children.Add(new TextBlock { Text = "Dosyaları buraya sürükleyip bırakın", FontSize = 11.5, Foreground = palette.MutedText, HorizontalAlignment = HorizontalAlignment.Center, Margin = new(0, 26, 0, 0) });
            return;
        }
        foreach (var path in trayFiles)
        {
            string f = path;
            var row = new Border { Background = palette.CardBackground, CornerRadius = new(7), Padding = new(8, 5, 8, 5), Margin = new(0, 2, 0, 2), Cursor = Cursors.Hand };
            var dp = new DockPanel();
            var del = new TextBlock { Text = "✕", FontSize = 11, Foreground = palette.MutedText, Margin = new(8, 0, 0, 0), Cursor = Cursors.Hand };
            del.MouseLeftButtonDown += (_, e) => { e.Handled = true; trayFiles.Remove(f); RenderTray(); };
            DockPanel.SetDock(del, Dock.Right);
            var name = new TextBlock { Text = "📄 " + System.IO.Path.GetFileName(f), FontSize = 11, Foreground = palette.PrimaryText, TextTrimming = TextTrimming.CharacterEllipsis };
            dp.Children.Add(del); dp.Children.Add(name);
            row.Child = dp;
            row.MouseMove += (_, e) =>
            {
                if (e.LeftButton == MouseButtonState.Pressed && File.Exists(f))
                    DragDrop.DoDragDrop(row, new DataObject(DataFormats.FileDrop, new[] { f }), DragDropEffects.Copy);
            };
            row.MouseLeftButtonDown += (_, e) =>
            {
                if (e.ClickCount == 2 && File.Exists(f)) Process.Start(new ProcessStartInfo(f) { UseShellExecute = true });
            };
            trayPanel.Children.Add(row);
        }
    }

    static string FmtBytes(long b)
    {
        string[] u = { "B", "KB", "MB", "GB" };
        double v = b; int i = 0;
        while (v >= 1024 && i < u.Length - 1) { v /= 1024; i++; }
        return $"{v:0.#} {u[i]}";
    }

    void Alert(string text) { alert = text; alertUntil = DateTime.Now.AddSeconds(2.5); }

    void CheckSystem()
    {
        bool c = Lock(0x14), n = Lock(0x90), ac = OnAc();
        if (settings.ShowAlerts)
        {
            if (c != caps) Alert("Caps Lock " + (c ? "açık" : "kapalı"));
            if (n != num) Alert("Num Lock " + (n ? "açık" : "kapalı"));
            if (ac != plugged) Alert(ac ? "Şarja takıldı" : "Pil moduna geçildi");
        }
        caps = c; num = n; plugged = ac;
    }

    static Ellipse Dot(Color color) => new()
    { Width = 7, Height = 7, Margin = new(4, 0, 0, 0), Fill = new SolidColorBrush(color), Visibility = Visibility.Collapsed };

    void CheckPrivacy()
    {
        var cam = settings.ShowDots ? AppUsing("webcam") : null;
        var mic = settings.ShowDots ? AppUsing("microphone") : null;
        camDot.Visibility = cam != null ? Visibility.Visible : Visibility.Collapsed;
        micDot.Visibility = mic != null ? Visibility.Visible : Visibility.Collapsed;
        privacy = string.Join(" · ", new[] { cam != null ? "Kamera: " + cam : null, mic != null ? "Mikrofon: " + mic : null }.Where(x => x != null));
        privacyDotsPanel.ToolTip = string.IsNullOrEmpty(privacy) ? null : privacy;
    }

    static string AppUsing(string capability)
    {
        try
        {
            using var root = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\" + capability);
            return root == null ? null : Find(root, false);
        }
        catch { return null; }

        static string Find(RegistryKey parent, bool desktop)
        {
            foreach (var name in parent.GetSubKeyNames())
            {
                using var app = parent.OpenSubKey(name);
                if (app == null) continue;
                if (name == "NonPackaged") { if (Find(app, true) is string found) return found; continue; }
                if (app.GetValue("LastUsedTimeStart") is long start && start > 0 && app.GetValue("LastUsedTimeStop") is long stop && stop == 0)
                    return desktop ? System.IO.Path.GetFileNameWithoutExtension(name.Split('#').Last()) : name.Split('_')[0].Split('.').Last();
            }
            return null;
        }
    }

    IntPtr Hook(IntPtr h, int message, IntPtr w, IntPtr l, ref bool handled)
    {
        if (message == NativeTrayIcon.WM_TRAY)
        {
            long ev = l.ToInt64() & 0xFFFF;
            if (ev == 0x0205) // WM_RBUTTONUP
                OpenCustomMenu(NativeTrayIcon.GetCursorDipPosition(this));
            else if (ev == 0x0203) // WM_LBUTTONDBLCLK
                OpenSettingsWindow();
            else if (ev == 0x0202) // WM_LBUTTONUP
            {
                userHidden = false;
                Visibility = Visibility.Visible;
                Expand(!expanded);
            }
            handled = true;
            return IntPtr.Zero;
        }
        if (message == 0x031D && settings.ShowClips) _ = ReadClipboard();
        else if (message == 0x0219 && settings.ShowAlerts) // WM_DEVICECHANGE
        {
            long ev = w.ToInt64();
            if (ev == 0x8000) Alert("USB cihazı takıldı");
            else if (ev == 0x8004) Alert("USB cihazı çıkarıldı");
        }
        return IntPtr.Zero;
    }

    async Task ReadClipboard()
    {
        for (var attempt = 0; attempt < 4; attempt++)
        {
            await Task.Delay(80);
            try
            {
                var data = Clipboard.GetDataObject();
                if (data == null || IsPrivate(data)) return;
                if (data.GetData(DataFormats.UnicodeText) is not string text) return;
                if (!settings.ShowClips || string.IsNullOrWhiteSpace(text) || text.Length > 50_000) return;
                clips.Remove(text);
                clips.Insert(0, text);
                if (clips.Count > 10) clips.RemoveAt(10);
                if (pageIndex == 4) RenderClips();
                return;
            }
            catch (ExternalException) { }
        }
    }

    static bool IsPrivate(IDataObject data)
    {
        if (data.GetDataPresent("ExcludeClipboardContentFromMonitorProcessing")) return true;
        if (!data.GetDataPresent("CanIncludeInClipboardHistory")) return false;
        return data.GetData("CanIncludeInClipboardHistory") is not MemoryStream flag || flag.ReadByte() != 1;
    }

    static bool Lock(int key) => (GetKeyState(key) & 1) != 0;
    static bool OnAc() => !GetSystemPowerStatus(out var p) || p.AcLine != 0;

    bool Fullscreen()
    {
        var h = GetForegroundWindow();
        if (h == IntPtr.Zero || h == GetShellWindow()) return false;
        var name = new System.Text.StringBuilder(64);
        GetClassName(h, name, 64);
        if (name.ToString() is "WorkerW" or "Progman") return false;
        var mine = MonitorFromWindow(new WindowInteropHelper(this).Handle, 2);
        if (MonitorFromWindow(h, 2) != mine) return false;
        var mi = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
        return GetMonitorInfo(mine, ref mi) && GetWindowRect(h, out var r)
            && r.L <= mi.Monitor.L && r.T <= mi.Monitor.T && r.R >= mi.Monitor.R && r.B >= mi.Monitor.B;
    }

    [StructLayout(LayoutKind.Sequential)] struct RectI { public int L, T, R, B; }
    [StructLayout(LayoutKind.Sequential)] struct MonitorInfo { public int Size; public RectI Monitor, Work; public int Flags; }
    [StructLayout(LayoutKind.Sequential)] struct Power { public byte AcLine, Flag, Percent, Saver; public int Life, FullLife; }
    [StructLayout(LayoutKind.Sequential)] struct MemoryStatusEx { public uint dwLength, dwMemoryLoad; public ulong ullTotalPhys, ullAvailPhys, ullTotalPageFile, ullAvailPageFile, ullTotalVirtual, ullAvailVirtual, ullAvailExtendedVirtual; }
    static void GetGlobalMemoryStatusEx(out MemoryStatusEx m) { m = new MemoryStatusEx { dwLength = (uint)Marshal.SizeOf<MemoryStatusEx>() }; GlobalMemoryStatusEx(ref m); }

    [DllImport("kernel32.dll")] static extern bool GetSystemTimes(out ulong idle, out ulong kernel, out ulong user);
    [DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx(ref MemoryStatusEx m);
    [DllImport("user32.dll")] static extern bool AddClipboardFormatListener(IntPtr h);
    [DllImport("user32.dll")] static extern bool RemoveClipboardFormatListener(IntPtr h);
    [DllImport("user32.dll")] static extern short GetKeyState(int key);
    [DllImport("kernel32.dll")] static extern bool GetSystemPowerStatus(out Power p);
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern IntPtr GetShellWindow();
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, System.Text.StringBuilder s, int max);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out RectI r);
    [DllImport("user32.dll")] static extern IntPtr MonitorFromWindow(IntPtr h, int flags);
    [DllImport("user32.dll", EntryPoint = "GetMonitorInfoW")] static extern bool GetMonitorInfo(IntPtr m, ref MonitorInfo i);
    [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h, int index);
    [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr h, int index, int value);
}
