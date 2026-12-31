using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;

class ResolvedPalette
{
    public Brush PillBackground { get; init; }
    public Brush PillBorder { get; init; }
    public SolidColorBrush PrimaryText { get; init; }
    public SolidColorBrush SecondaryText { get; init; }
    public SolidColorBrush MutedText { get; init; }
    public SolidColorBrush CardBackground { get; init; }
    public SolidColorBrush ControlBackground { get; init; }
    public SolidColorBrush TrackBackground { get; init; }
    public SolidColorBrush DotInactive { get; init; }
    public Color AccentColor { get; init; }
    public SolidColorBrush AccentBrush { get; init; }
    public bool IsLight { get; init; }
}

static class ThemeEngine
{
    public static Color ParseHex(string hex, Color fallback)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(hex)) return fallback;
            var s = hex.Trim();
            if (!s.StartsWith('#')) s = "#" + s;
            if (ColorConverter.ConvertFromString(s) is Color c) return c;
        }
        catch { }
        return fallback;
    }

    public static string ToHex(Color c) => $"#{c.R:X2}{c.G:X2}{c.B:X2}";

    public static double Luminance(Color c) => (0.299 * c.R + 0.587 * c.G + 0.114 * c.B) / 255.0;

    public static Color Blend(Color a, Color b, double t)
    {
        t = Math.Clamp(t, 0, 1);
        return Color.FromRgb(
            (byte)Math.Round(a.R + (b.R - a.R) * t),
            (byte)Math.Round(a.G + (b.G - a.G) * t),
            (byte)Math.Round(a.B + (b.B - a.B) * t));
    }

    public static Color ShiftBrightness(Color c, double factor) => Color.FromRgb(
        (byte)Math.Clamp(c.R * factor, 0, 255),
        (byte)Math.Clamp(c.G * factor, 0, 255),
        (byte)Math.Clamp(c.B * factor, 0, 255));

    public static Color WithAlpha(Color c, double alpha01) =>
        Color.FromArgb((byte)Math.Clamp(Math.Round(alpha01 * 255), 0, 255), c.R, c.G, c.B);

    public static Color? ExtractDominantColor(BitmapSource bmp)
    {
        try
        {
            var scaled = new TransformedBitmap(bmp, new ScaleTransform(
                24.0 / Math.Max(1, bmp.PixelWidth),
                24.0 / Math.Max(1, bmp.PixelHeight)));
            var formatted = new FormatConvertedBitmap(scaled, PixelFormats.Bgra32, null, 0);
            int w = formatted.PixelWidth, h = formatted.PixelHeight;
            var pixels = new byte[w * h * 4];
            formatted.CopyPixels(pixels, w * 4, 0);

            double rSum = 0, gSum = 0, bSum = 0, weightSum = 0;
            for (int i = 0; i < pixels.Length; i += 4)
            {
                byte b = pixels[i], g = pixels[i + 1], r = pixels[i + 2], a = pixels[i + 3];
                if (a < 180) continue;
                int max = Math.Max(r, Math.Max(g, b));
                int min = Math.Min(r, Math.Min(g, b));
                double sat = max == 0 ? 0 : (double)(max - min) / max;
                double lum = (0.299 * r + 0.587 * g + 0.114 * b) / 255.0;
                if (lum < 0.14 || lum > 0.90) continue;
                double weight = 0.25 + sat * 2.4;
                rSum += r * weight; gSum += g * weight; bSum += b * weight; weightSum += weight;
            }
            if (weightSum <= 0) return null;
            var avg = Color.FromRgb(
                (byte)Math.Clamp(rSum / weightSum, 40, 245),
                (byte)Math.Clamp(gSum / weightSum, 40, 245),
                (byte)Math.Clamp(bSum / weightSum, 40, 245));
            // Çok koyu kalmaması için hafif canlandır
            if (Luminance(avg) < 0.36) avg = Blend(avg, Colors.White, 0.28);
            return avg;
        }
        catch { return null; }
    }

    public static ResolvedPalette ResolvePalette(IslandSettings s, Color? albumAccent, bool isMediaActive)
    {
        Color userAccent = ParseHex(s.AccentHex, Color.FromRgb(217, 119, 87));
        Color accent = (s.UseDynamicAccent && isMediaActive && albumAccent.HasValue)
            ? albumAccent.Value
            : userAccent;

        Color top, bottom;
        double alphaScale = s.BackgroundOpacity;
        bool isLight = false;

        switch (s.BackgroundMode)
        {
            case BackgroundMode.Transparent:
                top = Color.FromRgb(22, 26, 38);
                bottom = Color.FromRgb(10, 12, 18);
                break;
            case BackgroundMode.FrostedGlass:
                top = Color.FromRgb(28, 32, 42);
                bottom = Color.FromRgb(14, 16, 22);
                break;
            case BackgroundMode.PureBlack:
                top = Color.FromRgb(0, 0, 0);
                bottom = Color.FromRgb(0, 0, 0);
                break;
            case BackgroundMode.MatteBlack:
                top = Color.FromRgb(24, 25, 29);
                bottom = Color.FromRgb(18, 19, 22);
                break;
            case BackgroundMode.PureWhite:
                top = Color.FromRgb(255, 255, 255);
                bottom = Color.FromRgb(243, 245, 249);
                isLight = true;
                break;
            case BackgroundMode.SoftLight:
                top = Color.FromRgb(246, 241, 238);
                bottom = Color.FromRgb(233, 229, 243);
                isLight = true;
                break;
            case BackgroundMode.SoftDark:
                top = Color.FromRgb(42, 43, 58);
                bottom = Color.FromRgb(30, 31, 44);
                break;
            case BackgroundMode.MidnightBlue:
                top = Color.FromRgb(20, 31, 66);
                bottom = Color.FromRgb(10, 14, 32);
                break;
            case BackgroundMode.OceanDepth:
                top = Color.FromRgb(13, 44, 58);
                bottom = Color.FromRgb(7, 22, 32);
                break;
            case BackgroundMode.SunsetGlow:
                top = Color.FromRgb(56, 24, 42);
                bottom = Color.FromRgb(24, 13, 26);
                break;
            case BackgroundMode.ForestDark:
                top = Color.FromRgb(17, 42, 33);
                bottom = Color.FromRgb(9, 22, 18);
                break;
            case BackgroundMode.AdaptiveAlbum:
                if (albumAccent.HasValue)
                {
                    top = Blend(Color.FromRgb(16, 18, 24), albumAccent.Value, 0.34);
                    bottom = Blend(Color.FromRgb(8, 10, 14), albumAccent.Value, 0.16);
                }
                else
                {
                    top = Color.FromRgb(26, 30, 40);
                    bottom = Color.FromRgb(13, 15, 22);
                }
                break;
            case BackgroundMode.CustomColor:
                var c = ParseHex(s.CustomBackgroundHex, Color.FromRgb(26, 30, 43));
                isLight = Luminance(c) > 0.62;
                top = isLight ? Blend(c, Colors.White, 0.12) : ShiftBrightness(c, 1.12);
                bottom = isLight ? ShiftBrightness(c, 0.93) : ShiftBrightness(c, 0.72);
                break;
            default:
                top = Color.FromRgb(24, 26, 34);
                bottom = Color.FromRgb(12, 13, 18);
                break;
        }

        // Müzik çalarken hafif albüm rengi yansıması (Saf Beyaz & Saf Siyah hariç)
        if (isMediaActive && s.MediaUseAlbumTint && albumAccent.HasValue &&
            s.BackgroundMode != BackgroundMode.PureWhite &&
            s.BackgroundMode != BackgroundMode.PureBlack &&
            s.BackgroundMode != BackgroundMode.AdaptiveAlbum)
        {
            double tintAmount = isLight ? 0.10 : 0.18;
            top = Blend(top, albumAccent.Value, tintAmount);
            bottom = Blend(bottom, albumAccent.Value, tintAmount * 0.55);
        }

        // Açık temada vurgu rengi çok açıksa okunurluk için biraz koyulaştır
        if (isLight && Luminance(accent) > 0.68)
            accent = ShiftBrightness(accent, 0.68);

        var bgBrush = new LinearGradientBrush(WithAlpha(top, alphaScale), WithAlpha(bottom, alphaScale), 90);
        Color borderBase = isLight ? Color.FromRgb(20, 24, 34) : Colors.White;
        if (s.BackgroundMode == BackgroundMode.Transparent || s.BackgroundMode == BackgroundMode.FrostedGlass)
            borderBase = isLight ? Color.FromRgb(30, 35, 48) : Color.FromRgb(220, 232, 255);

        var borderBrush = new LinearGradientBrush(
            WithAlpha(borderBase, Math.Min(0.65, s.BorderOpacity * 1.35)),
            WithAlpha(borderBase, s.BorderOpacity * 0.45), 90);

        return new ResolvedPalette
        {
            PillBackground = bgBrush,
            PillBorder = borderBrush,
            PrimaryText = new SolidColorBrush(isLight ? Color.FromRgb(20, 22, 30) : Colors.White),
            SecondaryText = new SolidColorBrush(isLight ? Color.FromArgb(185, 30, 34, 46) : Color.FromArgb(190, 255, 255, 255)),
            MutedText = new SolidColorBrush(isLight ? Color.FromArgb(130, 30, 34, 46) : Color.FromArgb(135, 255, 255, 255)),
            CardBackground = new SolidColorBrush(isLight ? Color.FromArgb(20, 18, 22, 34) : Color.FromArgb(24, 255, 255, 255)),
            ControlBackground = new SolidColorBrush(isLight ? Color.FromArgb(28, 18, 22, 34) : Color.FromArgb(30, 255, 255, 255)),
            TrackBackground = new SolidColorBrush(isLight ? Color.FromArgb(40, 18, 22, 34) : Color.FromArgb(44, 255, 255, 255)),
            DotInactive = new SolidColorBrush(isLight ? Color.FromArgb(75, 20, 24, 34) : Color.FromArgb(75, 255, 255, 255)),
            AccentColor = accent,
            AccentBrush = new SolidColorBrush(accent),
            IsLight = isLight
        };
    }

    /// <summary>
    /// Ana ekran (müzik yokken) arka plan dekorasyonunu ve isteğe bağlı maskotu oluşturur.
    /// </summary>
    public static void PopulateIdleScene(
        Grid layer,
        IslandSettings s,
        ResolvedPalette pal,
        double width,
        double height,
        out RotateTransform orbitTransform)
    {
        layer.Children.Clear();
        orbitTransform = null;

        double w = Math.Max(320, width);
        double h = Math.Max(130, height);

        if (s.IdleTheme == IdleThemeStyle.CustomImage)
        {
            if (!string.IsNullOrWhiteSpace(s.CustomIdleImagePath) && File.Exists(s.CustomIdleImagePath))
            {
                try
                {
                    var bmp = new BitmapImage();
                    bmp.BeginInit();
                    bmp.CacheOption = BitmapCacheOption.OnLoad;
                    bmp.UriSource = new Uri(s.CustomIdleImagePath, UriKind.Absolute);
                    bmp.DecodePixelWidth = 640;
                    bmp.EndInit();
                    layer.Children.Add(new Image { Source = bmp, Stretch = Stretch.UniformToFill, IsHitTestVisible = false });
                }
                catch { }
            }
            if (s.CustomIdleImageDim > 0.01)
            {
                layer.Children.Add(new Border
                {
                    Background = new SolidColorBrush(WithAlpha(pal.IsLight ? Colors.White : Colors.Black, s.CustomIdleImageDim)),
                    IsHitTestVisible = false
                });
            }
            return;
        }

        var canvas = new Canvas { Width = w, Height = h, IsHitTestVisible = false, ClipToBounds = true };

        switch (s.IdleTheme)
        {
            case IdleThemeStyle.NightCat:
                BuildNightCatBackdrop(canvas, w, h, pal);
                if (s.IdleShowMascot)
                {
                    var mascot = BuildNightCatMascot(Math.Min(108, h * 0.68), out orbitTransform);
                    mascot.HorizontalAlignment = HorizontalAlignment.Right;
                    mascot.VerticalAlignment = VerticalAlignment.Center;
                    mascot.Margin = new Thickness(0, 0, 28, 4);
                    layer.Children.Add(canvas);
                    layer.Children.Add(mascot);
                    return;
                }
                break;

            case IdleThemeStyle.SunsetPeaks:
                BuildSunsetPeaks(canvas, w, h, s.IdleShowMascot, pal);
                break;

            case IdleThemeStyle.Aurora:
                BuildAurora(canvas, w, h, pal);
                break;

            case IdleThemeStyle.CyberGrid:
                BuildCyberGrid(canvas, w, h, pal);
                break;

            case IdleThemeStyle.Minimal:
                BuildMinimalAccent(canvas, w, h, pal);
                break;
        }

        layer.Children.Add(canvas);
    }

    static void BuildNightCatBackdrop(Canvas c, double w, double h, ResolvedPalette pal)
    {
        // Gece gökyüzü hafif parıltı katmanı
        var sky = new Rectangle
        {
            Width = w, Height = h,
            Fill = new LinearGradientBrush(
                Color.FromArgb(pal.IsLight ? (byte)38 : (byte)95, 42, 62, 128),
                Color.FromArgb(pal.IsLight ? (byte)28 : (byte)110, 18, 26, 62), 90)
        };
        c.Children.Add(sky);

        // Yumuşak yıldızlar
        (double x, double y, double sz, byte a)[] stars =
        {
            (0.46, 0.14, 2.2, 180), (0.60, 0.12, 2.6, 210), (0.64, 0.25, 1.8, 150),
            (0.86, 0.12, 4.0, 230), (0.91, 0.28, 3.0, 200), (0.76, 0.08, 2.0, 175),
            (0.54, 0.34, 1.8, 140), (0.69, 0.72, 2.5, 170), (0.35, 0.16, 1.6, 130)
        };
        foreach (var (sx, sy, sz, a) in stars)
        {
            if (sz >= 3.0)
            {
                var star = new TextBlock
                {
                    Text = "✦", FontSize = sz * 2.8,
                    Foreground = new SolidColorBrush(Color.FromArgb(a, 235, 244, 255))
                };
                Canvas.SetLeft(star, w * sx);
                Canvas.SetTop(star, h * sy);
                c.Children.Add(star);
            }
            else
            {
                var dot = new Ellipse
                {
                    Width = sz, Height = sz,
                    Fill = new SolidColorBrush(Color.FromArgb(a, 225, 238, 255))
                };
                Canvas.SetLeft(dot, w * sx);
                Canvas.SetTop(dot, h * sy);
                c.Children.Add(dot);
            }
        }

        // Çok katmanlı keskin dağ siluetleri (Ekran görüntüsü 1 tarzı)
        var backMountains = new Polygon
        {
            Fill = new LinearGradientBrush(Color.FromArgb(145, 76, 98, 178), Color.FromArgb(165, 42, 56, 118), 90),
            Points = new PointCollection
            {
                new(0, h), new(0, h * 0.78), new(w * 0.16, h * 0.86), new(w * 0.34, h * 0.74),
                new(w * 0.50, h * 0.82), new(w * 0.68, h * 0.66), new(w * 0.82, h * 0.72),
                new(w * 0.91, h * 0.60), new(w, h * 0.70), new(w, h)
            }
        };
        var midMountains = new Polygon
        {
            Fill = new LinearGradientBrush(Color.FromArgb(180, 48, 60, 122), Color.FromArgb(205, 26, 34, 74), 90),
            Points = new PointCollection
            {
                new(0, h), new(0, h * 0.86), new(w * 0.14, h * 0.78), new(w * 0.28, h * 0.90),
                new(w * 0.45, h * 0.80), new(w * 0.62, h * 0.73), new(w * 0.76, h * 0.84),
                new(w * 0.92, h * 0.74), new(w, h * 0.82), new(w, h)
            }
        };
        var frontMountains = new Polygon
        {
            Fill = new SolidColorBrush(Color.FromArgb(215, 22, 26, 54)),
            Points = new PointCollection
            {
                new(0, h), new(0, h * 0.92), new(w * 0.22, h * 0.84), new(w * 0.38, h * 0.95),
                new(w * 0.58, h * 0.86), new(w * 0.78, h * 0.92), new(w, h * 0.85), new(w, h)
            }
        };
        c.Children.Add(backMountains);
        c.Children.Add(midMountains);
        c.Children.Add(frontMountains);
    }

    static Grid BuildNightCatMascot(double size, out RotateTransform orbitTransform)
    {
        var root = new Grid { Width = size, Height = size, IsHitTestVisible = false };

        // Saat kadranı dairesi ve 12 çentiği
        var dial = new Canvas { Width = size, Height = size };
        double r = size / 2.0;
        dial.Children.Add(new Ellipse
        {
            Width = size - 2, Height = size - 2,
            Stroke = new SolidColorBrush(Color.FromArgb(95, 225, 238, 255)),
            StrokeThickness = 1.2,
            Margin = new Thickness(1)
        });
        for (int i = 0; i < 12; i++)
        {
            double ang = i * 30 * Math.PI / 180.0;
            bool major = i % 3 == 0;
            double inner = r - (major ? 9 : 6);
            double outer = r - 2.5;
            dial.Children.Add(new Line
            {
                X1 = r + Math.Cos(ang) * inner,
                Y1 = r + Math.Sin(ang) * inner,
                X2 = r + Math.Cos(ang) * outer,
                Y2 = r + Math.Sin(ang) * outer,
                Stroke = new SolidColorBrush(Color.FromArgb(major ? (byte)175 : (byte)105, 225, 238, 255)),
                StrokeThickness = major ? 1.5 : 1.0
            });
        }
        root.Children.Add(dial);

        // Yörüngede dönen altın gezegen / ay noktası
        orbitTransform = new RotateTransform(200, r, r);
        var orbitCanvas = new Canvas { Width = size, Height = size, RenderTransform = orbitTransform };
        var orb = new Ellipse
        {
            Width = 10, Height = 10,
            Fill = new RadialGradientBrush(Color.FromRgb(255, 235, 130), Color.FromRgb(225, 145, 35)),
            Stroke = new SolidColorBrush(Color.FromRgb(45, 32, 16)),
            StrokeThickness = 1.2
        };
        Canvas.SetLeft(orb, r - 5);
        Canvas.SetTop(orb, -3);
        orbitCanvas.Children.Add(orb);
        root.Children.Add(orbitCanvas);

        // Kedi yüzü ve kulakları (oransal çizim, 100x100 Viewbox içinde kusursuz ölçeklenir)
        var catCanvas = new Canvas { Width = 100, Height = 100 };

        // Sol ve sağ kulaklar
        var leftEar = new Polygon
        {
            Points = new PointCollection { new(22, 42), new(22, 16), new(42, 30) },
            Fill = new SolidColorBrush(Color.FromRgb(186, 238, 248)),
            Stroke = new SolidColorBrush(Color.FromRgb(150, 215, 232)), StrokeThickness = 1.5, StrokeLineJoin = PenLineJoin.Round
        };
        var leftEarInner = new Polygon
        {
            Points = new PointCollection { new(26, 38), new(26, 23), new(37, 32) },
            Fill = new SolidColorBrush(Color.FromRgb(245, 155, 175))
        };
        var rightEar = new Polygon
        {
            Points = new PointCollection { new(78, 42), new(78, 16), new(58, 30) },
            Fill = new SolidColorBrush(Color.FromRgb(186, 238, 248)),
            Stroke = new SolidColorBrush(Color.FromRgb(150, 215, 232)), StrokeThickness = 1.5, StrokeLineJoin = PenLineJoin.Round
        };
        var rightEarInner = new Polygon
        {
            Points = new PointCollection { new(74, 38), new(74, 23), new(63, 32) },
            Fill = new SolidColorBrush(Color.FromRgb(245, 155, 175))
        };
        catCanvas.Children.Add(leftEar); catCanvas.Children.Add(leftEarInner);
        catCanvas.Children.Add(rightEar); catCanvas.Children.Add(rightEarInner);

        // Kafa gövdesi
        var head = new Border
        {
            Width = 64, Height = 52,
            CornerRadius = new CornerRadius(28, 28, 24, 24),
            Background = new LinearGradientBrush(Color.FromRgb(208, 246, 252), Color.FromRgb(145, 224, 242), 90)
        };
        Canvas.SetLeft(head, 18); Canvas.SetTop(head, 26);
        catCanvas.Children.Add(head);

        // Alındaki hilal
        var moon = new TextBlock
        {
            Text = "☾", FontSize = 13, FontWeight = FontWeights.Bold,
            Foreground = new SolidColorBrush(Color.FromRgb(78, 108, 186)),
            RenderTransform = new RotateTransform(-25, 6, 8)
        };
        Canvas.SetLeft(moon, 44); Canvas.SetTop(moon, 30);
        catCanvas.Children.Add(moon);

        // Gözler + göz parıltısı
        void AddEye(double x)
        {
            var e = new Ellipse { Width = 8, Height = 12, Fill = ColorBrush(22, 32, 54) };
            Canvas.SetLeft(e, x); Canvas.SetTop(e, 47);
            catCanvas.Children.Add(e);
            var shine = new Ellipse { Width = 3, Height = 3, Fill = Brushes.White };
            Canvas.SetLeft(shine, x + 2); Canvas.SetTop(shine, 49);
            catCanvas.Children.Add(shine);
        }
        AddEye(34); AddEye(58);

        // Pembe yanaklar
        void AddBlush(double x)
        {
            var bl = new Ellipse { Width = 10, Height = 5.5, Fill = new SolidColorBrush(Color.FromArgb(200, 255, 140, 165)) };
            Canvas.SetLeft(bl, x); Canvas.SetTop(bl, 57);
            catCanvas.Children.Add(bl);
        }
        AddBlush(25); AddBlush(65);

        // Minik burun/ağız (w şekli)
        var mouth = new System.Windows.Shapes.Path
        {
            Data = Geometry.Parse("M 45,57 Q 47.5,61 50,57 Q 52.5,61 55,57"),
            Stroke = ColorBrush(32, 42, 68),
            StrokeThickness = 2,
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round
        };
        catCanvas.Children.Add(mouth);

        // İki minik pati
        void AddPaw(double x)
        {
            var paw = new Border
            {
                Width = 14, Height = 11, CornerRadius = new CornerRadius(7),
                Background = new SolidColorBrush(Color.FromRgb(236, 248, 252)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(165, 215, 230)),
                BorderThickness = new Thickness(1)
            };
            Canvas.SetLeft(paw, x); Canvas.SetTop(paw, 72);
            catCanvas.Children.Add(paw);
        }
        AddPaw(30); AddPaw(56);

        var viewbox = new Viewbox { Child = catCanvas, Margin = new Thickness(size * 0.11) };
        root.Children.Add(viewbox);
        return root;
    }

    static void BuildSunsetPeaks(Canvas c, double w, double h, bool showSun, ResolvedPalette pal)
    {
        c.Children.Add(new Rectangle
        {
            Width = w, Height = h,
            Fill = new LinearGradientBrush(
                Color.FromArgb(115, 168, 56, 82),
                Color.FromArgb(135, 36, 18, 46), 90)
        });

        if (showSun)
        {
            double sunSize = Math.Min(62, h * 0.38);
            var halo = new Ellipse
            {
                Width = sunSize * 1.45, Height = sunSize * 1.45,
                Fill = new RadialGradientBrush(Color.FromArgb(120, 255, 168, 88), Color.FromArgb(0, 255, 120, 60))
            };
            Canvas.SetLeft(halo, w - sunSize * 2.05); Canvas.SetTop(halo, h * 0.12);
            c.Children.Add(halo);

            var sun = new Ellipse
            {
                Width = sunSize, Height = sunSize,
                Fill = new LinearGradientBrush(Color.FromRgb(255, 224, 130), Color.FromRgb(245, 114, 72), 90)
            };
            Canvas.SetLeft(sun, w - sunSize * 1.82); Canvas.SetTop(sun, h * 0.21);
            c.Children.Add(sun);
        }

        c.Children.Add(new Polygon
        {
            Fill = new SolidColorBrush(Color.FromArgb(165, 92, 34, 62)),
            Points = new PointCollection
            {
                new(0, h), new(0, h * 0.78), new(w * 0.22, h * 0.68), new(w * 0.44, h * 0.80),
                new(w * 0.67, h * 0.62), new(w * 0.86, h * 0.74), new(w, h * 0.65), new(w, h)
            }
        });
        c.Children.Add(new Polygon
        {
            Fill = new SolidColorBrush(Color.FromArgb(215, 34, 16, 36)),
            Points = new PointCollection
            {
                new(0, h), new(0, h * 0.86), new(w * 0.18, h * 0.78), new(w * 0.40, h * 0.90),
                new(w * 0.60, h * 0.76), new(w * 0.84, h * 0.88), new(w, h * 0.78), new(w, h)
            }
        });
    }

    static void BuildAurora(Canvas c, double w, double h, ResolvedPalette pal)
    {
        var wave1 = new Ellipse
        {
            Width = w * 0.85, Height = h * 0.95,
            Fill = new RadialGradientBrush(Color.FromArgb(110, 42, 228, 168), Color.FromArgb(0, 42, 228, 168))
        };
        Canvas.SetLeft(wave1, w * 0.25); Canvas.SetTop(wave1, -h * 0.35);
        c.Children.Add(wave1);

        var wave2 = new Ellipse
        {
            Width = w * 0.65, Height = h * 0.95,
            Fill = new RadialGradientBrush(Color.FromArgb(95, 138, 92, 255), Color.FromArgb(0, 138, 92, 255))
        };
        Canvas.SetLeft(wave2, w * 0.48); Canvas.SetTop(wave2, -h * 0.22);
        c.Children.Add(wave2);

        var ribbon = new System.Windows.Shapes.Path
        {
            Data = Geometry.Parse($"M 0,{h * 0.72:0} Q {w * 0.35:0},{h * 0.35:0} {w * 0.68:0},{h * 0.56:0} T {w:0},{h * 0.32:0}"),
            Stroke = new LinearGradientBrush(Color.FromArgb(160, 64, 245, 185), Color.FromArgb(140, 165, 108, 255), 0),
            StrokeThickness = 14,
            Effect = new BlurEffect { Radius = 14 }
        };
        c.Children.Add(ribbon);
    }

    static void BuildCyberGrid(Canvas c, double w, double h, ResolvedPalette pal)
    {
        double horizon = h * 0.58;
        c.Children.Add(new Rectangle
        {
            Width = w, Height = h - horizon,
            Fill = new LinearGradientBrush(Color.FromArgb(55, pal.AccentColor.R, pal.AccentColor.G, pal.AccentColor.B), Color.FromArgb(12, 0, 0, 0), 90),
            Margin = new Thickness(0, horizon, 0, 0)
        });
        var gridBrush = new SolidColorBrush(Color.FromArgb(75, pal.AccentColor.R, pal.AccentColor.G, pal.AccentColor.B));
        for (int i = 0; i <= 4; i++)
        {
            double y = horizon + (h - horizon) * (i / 4.0) * (i / 4.0);
            c.Children.Add(new Line { X1 = 0, Y1 = y, X2 = w, Y2 = y, Stroke = gridBrush, StrokeThickness = 0.8 });
        }
        for (int i = -4; i <= 4; i++)
        {
            double xTop = w * 0.5 + i * (w * 0.08);
            double xBot = w * 0.5 + i * (w * 0.22);
            c.Children.Add(new Line { X1 = xTop, Y1 = horizon, X2 = xBot, Y2 = h, Stroke = gridBrush, StrokeThickness = 0.8 });
        }
        var ring = new Ellipse
        {
            Width = 58, Height = 58,
            Stroke = new SolidColorBrush(Color.FromArgb(135, pal.AccentColor.R, pal.AccentColor.G, pal.AccentColor.B)),
            StrokeThickness = 1.6,
            StrokeDashArray = new DoubleCollection { 4, 3 }
        };
        Canvas.SetLeft(ring, w - 92); Canvas.SetTop(ring, h * 0.20);
        c.Children.Add(ring);
    }

    static void BuildMinimalAccent(Canvas c, double w, double h, ResolvedPalette pal)
    {
        var glow = new Ellipse
        {
            Width = w * 0.55, Height = h * 1.1,
            Fill = new RadialGradientBrush(Color.FromArgb(35, pal.AccentColor.R, pal.AccentColor.G, pal.AccentColor.B), Colors.Transparent)
        };
        Canvas.SetLeft(glow, w * 0.55); Canvas.SetTop(glow, -h * 0.15);
        c.Children.Add(glow);

        var line = new Border
        {
            Width = 3, Height = h * 0.44, CornerRadius = new CornerRadius(1.5),
            Background = pal.AccentBrush
        };
        Canvas.SetLeft(line, 12); Canvas.SetTop(line, h * 0.28);
        c.Children.Add(line);
    }

    static SolidColorBrush ColorBrush(byte r, byte g, byte b) => new(Color.FromRgb(r, g, b));
}
