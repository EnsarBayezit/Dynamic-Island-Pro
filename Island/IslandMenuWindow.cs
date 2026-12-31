using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Effects;

class IslandMenuWindow : Window
{
    readonly DateTime openedAt = DateTime.Now;
    bool closing, wasActivated;

    static readonly SolidColorBrush Bg = new(Color.FromArgb(244, 20, 22, 30));
    static readonly SolidColorBrush BorderCol = new(Color.FromArgb(55, 255, 255, 255));
    static readonly SolidColorBrush HoverBg = new(Color.FromArgb(36, 255, 255, 255));
    static readonly SolidColorBrush AccentBg = new(Color.FromArgb(58, 88, 166, 255));
    static readonly SolidColorBrush AccentHover = new(Color.FromArgb(95, 88, 166, 255));
    static readonly SolidColorBrush AccentBorder = new(Color.FromArgb(145, 88, 166, 255));
    static readonly SolidColorBrush TextMain = Brushes.White;
    static readonly SolidColorBrush TextMuted = new(Color.FromArgb(155, 255, 255, 255));
    static readonly SolidColorBrush DangerText = new(Color.FromRgb(255, 118, 118));

    public IslandMenuWindow(
        Point screenPos,
        IslandSettings settings,
        bool islandHidden,
        bool autostart,
        Action openSettings,
        Action toggleIslandVisibility,
        Action toggleAutostart,
        Action<BackgroundMode> pickBg,
        Action<IdleThemeStyle> pickIdle,
        Action toggleLyrics,
        Action toggleClips,
        Action toggleDots,
        Action toggleAlerts,
        Action googleClip,
        Action startFocus25,
        Action stopFocus,
        Action exitApp)
    {
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        Topmost = true;
        ShowInTaskbar = false;
        ResizeMode = ResizeMode.NoResize;
        SizeToContent = SizeToContent.WidthAndHeight;
        FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI");

        var root = new Border
        {
            Width = 258,
            Background = Bg,
            BorderBrush = BorderCol,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(14),
            Padding = new Thickness(8),
            Margin = new Thickness(12),
            Effect = new DropShadowEffect { BlurRadius = 20, ShadowDepth = 4, Opacity = 0.55, Color = Colors.Black }
        };

        var stack = new StackPanel();

        // En üstte belirgin Tema & Ayar Stüdyosu butonu
        stack.Children.Add(PrimaryItem("\uE790", "Tema & Özelleştirme Stüdyosu", () => RunAndClose(openSettings)));
        stack.Children.Add(MenuRow(islandHidden ? "\uE890" : "\uED1A", islandHidden ? "Dinamik Adayı Göster" : "Dinamik Adayı Gizle", TextMain, () => RunAndClose(toggleIslandVisibility)));
        stack.Children.Add(Divider());

        // Hızlı Arka Plan Modları (satır içi haplar)
        stack.Children.Add(SectionLabel("Hızlı Arka Plan Modu"));
        var bgWrap = new WrapPanel { Margin = new Thickness(4, 2, 4, 6) };
        (BackgroundMode Mode, string Short)[] quickModes =
        {
            (BackgroundMode.Transparent, "Şeffaf"),
            (BackgroundMode.FrostedGlass, "Cam"),
            (BackgroundMode.PureBlack, "Siyah"),
            (BackgroundMode.MatteBlack, "Mat Siyah"),
            (BackgroundMode.PureWhite, "Beyaz"),
            (BackgroundMode.SoftLight, "Soft Açık"),
            (BackgroundMode.SoftDark, "Soft Koyu"),
            (BackgroundMode.MidnightBlue, "Gece"),
            (BackgroundMode.AdaptiveAlbum, "Albüm")
        };
        foreach (var (mode, label) in quickModes)
        {
            var m = mode;
            bgWrap.Children.Add(Chip(label, settings.BackgroundMode == m, () => RunAndClose(() => pickBg(m))));
        }
        stack.Children.Add(bgWrap);

        // Hızlı Ana Ekran Temaları
        stack.Children.Add(SectionLabel("Ana Ekran Teması (Boşta)"));
        var idleWrap = new WrapPanel { Margin = new Thickness(4, 2, 4, 4) };
        (IdleThemeStyle Style, string Short)[] quickIdles =
        {
            (IdleThemeStyle.NightCat, "Gece Kedisi"),
            (IdleThemeStyle.SunsetPeaks, "Gün Batımı"),
            (IdleThemeStyle.Aurora, "Aurora"),
            (IdleThemeStyle.CyberGrid, "Siber"),
            (IdleThemeStyle.Minimal, "Minimal")
        };
        foreach (var (st, label) in quickIdles)
        {
            var s = st;
            idleWrap.Children.Add(Chip(label, settings.IdleTheme == s, () => RunAndClose(() => pickIdle(s))));
        }
        stack.Children.Add(idleWrap);

        stack.Children.Add(Divider());

        // Hızlı Aç / Kapa Anahtarları
        stack.Children.Add(CheckItem("Windows ile otomatik başlat", autostart, () => RunAndClose(toggleAutostart)));
        stack.Children.Add(CheckItem("Canlı şarkı sözleri", settings.MediaShowLyrics, () => RunAndClose(toggleLyrics)));
        stack.Children.Add(CheckItem("Pano geçmişini kaydet", settings.ShowClips, () => RunAndClose(toggleClips)));
        stack.Children.Add(CheckItem("Kamera / Mikrofon noktaları", settings.ShowDots, () => RunAndClose(toggleDots)));
        stack.Children.Add(CheckItem("Klavye / USB / Güç uyarıları", settings.ShowAlerts, () => RunAndClose(toggleAlerts)));

        stack.Children.Add(Divider());

        // Hızlı İşlemler
        stack.Children.Add(MenuRow("\uE721", "Panodakini Google'da ara", TextMain, () => RunAndClose(googleClip)));
        stack.Children.Add(MenuRow("\uE916", "25 dk odak başlat", TextMain, () => RunAndClose(startFocus25)));
        stack.Children.Add(MenuRow("\uE71A", "Odak sayacını durdur", TextMain, () => RunAndClose(stopFocus)));

        stack.Children.Add(Divider());
        stack.Children.Add(MenuRow("\uE7E8", "Çıkış", DangerText, () => RunAndClose(exitApp)));

        root.Child = stack;
        Content = root;

        Loaded += (_, _) =>
        {
            var work = SystemParameters.WorkArea;
            double x = screenPos.X - 18;
            double y = screenPos.Y + 4;
            if (x + ActualWidth > work.Right) x = work.Right - ActualWidth;
            if (x < work.Left) x = work.Left;
            if (y + ActualHeight > work.Bottom) y = work.Bottom - ActualHeight;
            if (y < work.Top) y = work.Top;
            Left = x;
            Top = y;
            var hwnd = new WindowInteropHelper(this).Handle;
            if (hwnd != IntPtr.Zero) SetForegroundWindow(hwnd);
            Activate();
        };

        Activated += (_, _) => wasActivated = true;
        KeyDown += (_, e) => { if (e.Key == Key.Escape) CloseSafe(); };
        Deactivated += (_, _) =>
        {
            if (wasActivated && (DateTime.Now - openedAt).TotalMilliseconds > 200)
                CloseSafe();
        };
    }

    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);

    void RunAndClose(Action action)
    {
        CloseSafe();
        action();
    }

    void CloseSafe()
    {
        if (closing) return;
        closing = true;
        try { Close(); } catch { }
    }

    static Border PrimaryItem(string glyph, string label, Action onClick)
    {
        var b = new Border
        {
            Background = AccentBg,
            BorderBrush = AccentBorder,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(9),
            Padding = new Thickness(10, 8, 10, 8),
            Margin = new Thickness(2, 2, 2, 4),
            Cursor = Cursors.Hand
        };
        var sp = new StackPanel { Orientation = Orientation.Horizontal };
        sp.Children.Add(new TextBlock
        {
            Text = glyph, FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"),
            FontSize = 14, Foreground = TextMain, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 9, 0)
        });
        sp.Children.Add(new TextBlock
        {
            Text = label, FontSize = 12.5, FontWeight = FontWeights.SemiBold, Foreground = TextMain, VerticalAlignment = VerticalAlignment.Center
        });
        b.Child = sp;
        b.MouseEnter += (_, _) => b.Background = AccentHover;
        b.MouseLeave += (_, _) => b.Background = AccentBg;
        b.MouseLeftButtonUp += (_, _) => onClick();
        return b;
    }

    static Border MenuRow(string glyph, string label, Brush textColor, Action onClick)
    {
        var b = new Border
        {
            Background = Brushes.Transparent,
            CornerRadius = new CornerRadius(7),
            Padding = new Thickness(9, 6, 9, 6),
            Margin = new Thickness(0, 1, 0, 1),
            Cursor = Cursors.Hand
        };
        var sp = new StackPanel { Orientation = Orientation.Horizontal };
        sp.Children.Add(new TextBlock
        {
            Text = glyph, FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"),
            FontSize = 12.5, Foreground = textColor, Opacity = 0.85, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 9, 0)
        });
        sp.Children.Add(new TextBlock { Text = label, FontSize = 12, Foreground = textColor, VerticalAlignment = VerticalAlignment.Center });
        b.Child = sp;
        b.MouseEnter += (_, _) => b.Background = HoverBg;
        b.MouseLeave += (_, _) => b.Background = Brushes.Transparent;
        b.MouseLeftButtonUp += (_, _) => onClick();
        return b;
    }

    static Border CheckItem(string label, bool isChecked, Action onClick)
    {
        var b = new Border
        {
            Background = Brushes.Transparent,
            CornerRadius = new CornerRadius(7),
            Padding = new Thickness(9, 5, 9, 5),
            Margin = new Thickness(0, 1, 0, 1),
            Cursor = Cursors.Hand
        };
        var dp = new DockPanel();
        var check = new TextBlock
        {
            Text = isChecked ? "✓" : "", FontSize = 12, FontWeight = FontWeights.Bold,
            Foreground = new SolidColorBrush(Color.FromRgb(88, 166, 255)),
            Width = 16, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center
        };
        DockPanel.SetDock(check, Dock.Right);
        dp.Children.Add(check);
        dp.Children.Add(new TextBlock { Text = label, FontSize = 12, Foreground = TextMain, VerticalAlignment = VerticalAlignment.Center });
        b.Child = dp;
        b.MouseEnter += (_, _) => b.Background = HoverBg;
        b.MouseLeave += (_, _) => b.Background = Brushes.Transparent;
        b.MouseLeftButtonUp += (_, _) => onClick();
        return b;
    }

    static Border Chip(string label, bool active, Action onClick)
    {
        var normalBg = active ? AccentBg : new SolidColorBrush(Color.FromArgb(24, 255, 255, 255));
        var b = new Border
        {
            Background = normalBg,
            BorderBrush = active ? AccentBorder : new SolidColorBrush(Color.FromArgb(28, 255, 255, 255)),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(7),
            Padding = new Thickness(7, 3, 7, 3),
            Margin = new Thickness(0, 0, 4, 4),
            Cursor = Cursors.Hand,
            Child = new TextBlock
            {
                Text = label, FontSize = 10.5,
                FontWeight = active ? FontWeights.SemiBold : FontWeights.Normal,
                Foreground = TextMain
            }
        };
        b.MouseEnter += (_, _) => b.Background = active ? AccentHover : HoverBg;
        b.MouseLeave += (_, _) => b.Background = normalBg;
        b.MouseLeftButtonUp += (_, _) => onClick();
        return b;
    }

    static TextBlock SectionLabel(string text) => new()
    {
        Text = text, FontSize = 10.5, FontWeight = FontWeights.SemiBold, Foreground = TextMuted,
        Margin = new Thickness(6, 3, 6, 3)
    };

    static Border Divider() => new()
    {
        Height = 1, Background = new SolidColorBrush(Color.FromArgb(28, 255, 255, 255)),
        Margin = new Thickness(4, 5, 4, 5)
    };
}
