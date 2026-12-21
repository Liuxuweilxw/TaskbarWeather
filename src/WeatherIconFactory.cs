using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace TaskbarWeather
{
    public class FluentThemePalette
    {
        public bool IsLight { get; private set; }
        public Color SurfaceColor { get; private set; }
        public Color CardBgColor { get; private set; }
        public Color CardBgHoverColor { get; private set; }
        public Color AccentColor { get; private set; }
        public Color FadeRgb { get; private set; }

        public SolidColorBrush SurfaceBase { get; private set; }
        public SolidColorBrush CardBg { get; private set; }
        public SolidColorBrush CardBgHover { get; private set; }
        public SolidColorBrush CardStroke { get; private set; }
        public SolidColorBrush DrawerBg { get; private set; }
        public SolidColorBrush ControlBg { get; private set; }
        public SolidColorBrush ControlHover { get; private set; }
        public SolidColorBrush ControlStroke { get; private set; }
        public SolidColorBrush ControlSubtleHover { get; private set; }
        public SolidColorBrush TextPrimary { get; private set; }
        public SolidColorBrush TextSecondary { get; private set; }
        public SolidColorBrush TextMuted { get; private set; }
        public SolidColorBrush Divider { get; private set; }
        public SolidColorBrush Accent { get; private set; }
        public SolidColorBrush AccentText { get; private set; }
        public SolidColorBrush AccentRain { get; private set; }
        public SolidColorBrush TrackBg { get; private set; }
        public SolidColorBrush NowItemBg { get; private set; }
        public SolidColorBrush NowItemStroke { get; private set; }
        public SolidColorBrush TopbarScrolledBg { get; private set; }
        public SolidColorBrush ScrollbarThumb { get; private set; }
        public SolidColorBrush DotBg { get; private set; }
        public SolidColorBrush DotStroke { get; private set; }
        public SolidColorBrush ToastBg { get; private set; }
        public SolidColorBrush ToastErrorBg { get; private set; }
        public SolidColorBrush ToastText { get; private set; }
        public SolidColorBrush SvgInk { get; private set; }
        public SolidColorBrush SvgTrack { get; private set; }
        public SolidColorBrush IconSun { get; private set; }
        public SolidColorBrush IconMoon { get; private set; }
        public SolidColorBrush IconCloud { get; private set; }
        public SolidColorBrush IconCloudDark { get; private set; }
        public SolidColorBrush IconRain { get; private set; }
        public SolidColorBrush IconSnow { get; private set; }
        public SolidColorBrush HeroTopInk { get; private set; }
        public SolidColorBrush HeroTopBtnBg { get; private set; }
        public SolidColorBrush HeroTopBtnHover { get; private set; }
        public SolidColorBrush HeroTopBtnStroke { get; private set; }
        public LinearGradientBrush SurfaceVeil { get; private set; }

        public static readonly FluentThemePalette Light = BuildLight();
        public static readonly FluentThemePalette Dark = BuildDark();

        private static SolidColorBrush FreezeBrush(byte a, byte r, byte g, byte b)
        {
            SolidColorBrush brush = new SolidColorBrush(Color.FromArgb(a, r, g, b));
            brush.Freeze();
            return brush;
        }

        private static LinearGradientBrush BuildVeil(Color rgb, double bottomAlpha)
        {
            LinearGradientBrush lgb = new LinearGradientBrush();
            lgb.StartPoint = new Point(0.5, 0.0);
            lgb.EndPoint = new Point(0.5, 1.0);
            lgb.GradientStops.Add(new GradientStop(Color.FromArgb(0, rgb.R, rgb.G, rgb.B), 0.00));
            lgb.GradientStops.Add(new GradientStop(Color.FromArgb((byte)Math.Round(0.06 * 255), rgb.R, rgb.G, rgb.B), 0.56));
            lgb.GradientStops.Add(new GradientStop(Color.FromArgb((byte)Math.Round(bottomAlpha * 255), rgb.R, rgb.G, rgb.B), 0.72));
            lgb.GradientStops.Add(new GradientStop(Color.FromArgb((byte)Math.Round(bottomAlpha * 255), rgb.R, rgb.G, rgb.B), 1.00));
            lgb.Freeze();
            return lgb;
        }

        private static FluentThemePalette BuildLight()
        {
            FluentThemePalette p = new FluentThemePalette();
            p.IsLight = true;
            p.SurfaceColor = Color.FromRgb(243, 244, 248);
            p.CardBgColor = Color.FromArgb(224, 255, 255, 255);
            p.CardBgHoverColor = Color.FromArgb(245, 255, 255, 255);
            p.AccentColor = Color.FromRgb(0, 103, 192);
            p.FadeRgb = Color.FromRgb(243, 244, 248);

            p.SurfaceBase = FreezeBrush(255, 243, 244, 248);
            p.CardBg = FreezeBrush(224, 255, 255, 255);
            p.CardBgHover = FreezeBrush(245, 255, 255, 255);
            p.CardStroke = FreezeBrush(19, 0, 0, 0);
            p.DrawerBg = FreezeBrush(245, 249, 250, 252);
            p.ControlBg = FreezeBrush(199, 255, 255, 255);
            p.ControlHover = FreezeBrush(242, 243, 245, 249);
            p.ControlStroke = FreezeBrush(23, 0, 0, 0);
            p.ControlSubtleHover = FreezeBrush(11, 0, 0, 0);
            p.TextPrimary = FreezeBrush(255, 26, 29, 33);
            p.TextSecondary = FreezeBrush(255, 78, 86, 98);
            p.TextMuted = FreezeBrush(255, 104, 112, 125);
            p.Divider = FreezeBrush(17, 0, 0, 0);
            p.Accent = FreezeBrush(255, 0, 103, 192);
            p.AccentText = FreezeBrush(255, 255, 255, 255);
            p.AccentRain = FreezeBrush(255, 0, 120, 212);
            p.TrackBg = FreezeBrush(26, 0, 0, 0);
            p.NowItemBg = FreezeBrush(20, 0, 103, 192);
            p.NowItemStroke = FreezeBrush(56, 0, 103, 192);
            p.TopbarScrolledBg = FreezeBrush(240, 243, 244, 248);
            p.ScrollbarThumb = FreezeBrush(56, 0, 0, 0);
            p.DotBg = FreezeBrush(255, 255, 255, 255);
            p.DotStroke = FreezeBrush(115, 0, 0, 0);
            p.ToastBg = FreezeBrush(255, 32, 36, 44);
            p.ToastErrorBg = FreezeBrush(255, 196, 43, 28);
            p.ToastText = FreezeBrush(255, 255, 255, 255);
            p.SvgInk = FreezeBrush(255, 44, 51, 64);
            p.SvgTrack = FreezeBrush(36, 0, 0, 0);
            p.IconSun = FreezeBrush(255, 245, 158, 11);
            p.IconMoon = FreezeBrush(255, 92, 112, 153);
            p.IconCloud = FreezeBrush(255, 143, 163, 189);
            p.IconCloudDark = FreezeBrush(255, 107, 128, 156);
            p.IconRain = FreezeBrush(255, 0, 120, 212);
            p.IconSnow = FreezeBrush(255, 90, 169, 230);
            p.HeroTopInk = FreezeBrush(255, 255, 255, 255);
            p.HeroTopBtnBg = FreezeBrush(61, 16, 28, 48);
            p.HeroTopBtnHover = FreezeBrush(92, 16, 28, 48);
            p.HeroTopBtnStroke = FreezeBrush(56, 255, 255, 255);
            p.SurfaceVeil = BuildVeil(p.FadeRgb, 0.78);
            return p;
        }

        private static FluentThemePalette BuildDark()
        {
            FluentThemePalette p = new FluentThemePalette();
            p.IsLight = false;
            p.SurfaceColor = Color.FromRgb(28, 30, 36);
            p.CardBgColor = Color.FromArgb(209, 36, 40, 48);
            p.CardBgHoverColor = Color.FromArgb(230, 46, 51, 60);
            p.AccentColor = Color.FromRgb(96, 205, 255);
            p.FadeRgb = Color.FromRgb(28, 30, 36);

            p.SurfaceBase = FreezeBrush(255, 28, 30, 36);
            p.CardBg = FreezeBrush(209, 36, 40, 48);
            p.CardBgHover = FreezeBrush(230, 46, 51, 60);
            p.CardStroke = FreezeBrush(19, 255, 255, 255);
            p.DrawerBg = FreezeBrush(245, 38, 41, 49);
            p.ControlBg = FreezeBrush(17, 255, 255, 255);
            p.ControlHover = FreezeBrush(28, 255, 255, 255);
            p.ControlStroke = FreezeBrush(23, 255, 255, 255);
            p.ControlSubtleHover = FreezeBrush(16, 255, 255, 255);
            p.TextPrimary = FreezeBrush(245, 255, 255, 255);
            p.TextSecondary = FreezeBrush(189, 255, 255, 255);
            p.TextMuted = FreezeBrush(138, 255, 255, 255);
            p.Divider = FreezeBrush(18, 255, 255, 255);
            p.Accent = FreezeBrush(255, 96, 205, 255);
            p.AccentText = FreezeBrush(255, 15, 23, 36);
            p.AccentRain = FreezeBrush(255, 96, 205, 255);
            p.TrackBg = FreezeBrush(31, 255, 255, 255);
            p.NowItemBg = FreezeBrush(31, 96, 205, 255);
            p.NowItemStroke = FreezeBrush(77, 96, 205, 255);
            p.TopbarScrolledBg = FreezeBrush(240, 28, 30, 36);
            p.ScrollbarThumb = FreezeBrush(62, 255, 255, 255);
            p.DotBg = FreezeBrush(255, 255, 255, 255);
            p.DotStroke = FreezeBrush(191, 15, 23, 36);
            p.ToastBg = FreezeBrush(255, 50, 54, 64);
            p.ToastErrorBg = FreezeBrush(255, 196, 43, 28);
            p.ToastText = FreezeBrush(255, 255, 255, 255);
            p.SvgInk = FreezeBrush(255, 232, 238, 247);
            p.SvgTrack = FreezeBrush(51, 255, 255, 255);
            p.IconSun = FreezeBrush(255, 255, 214, 10);
            p.IconMoon = FreezeBrush(255, 230, 238, 255);
            p.IconCloud = FreezeBrush(255, 216, 227, 240);
            p.IconCloudDark = FreezeBrush(255, 166, 183, 206);
            p.IconRain = FreezeBrush(255, 96, 205, 255);
            p.IconSnow = FreezeBrush(255, 223, 242, 255);
            p.HeroTopInk = FreezeBrush(255, 255, 255, 255);
            p.HeroTopBtnBg = FreezeBrush(77, 16, 22, 34);
            p.HeroTopBtnHover = FreezeBrush(112, 16, 22, 34);
            p.HeroTopBtnStroke = FreezeBrush(46, 255, 255, 255);
            p.SurfaceVeil = BuildVeil(p.FadeRgb, 0.72);
            return p;
        }
    }

    public static class WeatherIconFactory
    {
        private static readonly Dictionary<string, DrawingImage> IconCache = new Dictionary<string, DrawingImage>();

        public static readonly FontFamily UiFont = new FontFamily("Segoe UI Variable Text, Segoe UI Variable Display, Segoe UI, Microsoft YaHei UI");
        public static readonly FontFamily DisplayFont = new FontFamily("Segoe UI Variable Display, Segoe UI, Microsoft YaHei UI");

        public static readonly LinearGradientBrush AqiGradientBrush = CreateAqiGradient();
        public static readonly LinearGradientBrush UvGradientBrush = CreateUvGradient();

        private static LinearGradientBrush CreateAqiGradient()
        {
            LinearGradientBrush g = new LinearGradientBrush();
            g.StartPoint = new Point(0, 0.5);
            g.EndPoint = new Point(1, 0.5);
            g.GradientStops.Add(new GradientStop(Color.FromRgb(16, 185, 129), 0.00));
            g.GradientStops.Add(new GradientStop(Color.FromRgb(245, 158, 11), 0.28));
            g.GradientStops.Add(new GradientStop(Color.FromRgb(249, 115, 22), 0.48));
            g.GradientStops.Add(new GradientStop(Color.FromRgb(239, 68, 68), 0.68));
            g.GradientStops.Add(new GradientStop(Color.FromRgb(168, 85, 247), 0.86));
            g.GradientStops.Add(new GradientStop(Color.FromRgb(127, 29, 29), 1.00));
            g.Freeze();
            return g;
        }

        private static LinearGradientBrush CreateUvGradient()
        {
            LinearGradientBrush g = new LinearGradientBrush();
            g.StartPoint = new Point(0, 0.5);
            g.EndPoint = new Point(1, 0.5);
            g.GradientStops.Add(new GradientStop(Color.FromRgb(16, 185, 129), 0.00));
            g.GradientStops.Add(new GradientStop(Color.FromRgb(245, 158, 11), 0.32));
            g.GradientStops.Add(new GradientStop(Color.FromRgb(249, 115, 22), 0.58));
            g.GradientStops.Add(new GradientStop(Color.FromRgb(239, 68, 68), 0.80));
            g.GradientStops.Add(new GradientStop(Color.FromRgb(168, 85, 247), 1.00));
            g.Freeze();
            return g;
        }

        public static Color TempToColor(double tempC)
        {
            if (tempC <= -5) return Color.FromRgb(77, 142, 247);
            if (tempC <= 5) return Color.FromRgb(90, 200, 250);
            if (tempC <= 14) return Color.FromRgb(101, 214, 166);
            if (tempC <= 22) return Color.FromRgb(246, 213, 92);
            if (tempC <= 30) return Color.FromRgb(255, 159, 10);
            return Color.FromRgb(255, 69, 58);
        }

        public static Color GetAqiColor(int aqi, bool isLight)
        {
            if (aqi <= 50) return isLight ? Color.FromRgb(5, 150, 105) : Color.FromRgb(52, 211, 153);
            if (aqi <= 100) return isLight ? Color.FromRgb(217, 119, 6) : Color.FromRgb(251, 191, 36);
            if (aqi <= 150) return isLight ? Color.FromRgb(234, 88, 12) : Color.FromRgb(251, 146, 60);
            if (aqi <= 200) return isLight ? Color.FromRgb(220, 38, 38) : Color.FromRgb(248, 113, 113);
            return isLight ? Color.FromRgb(147, 51, 234) : Color.FromRgb(192, 132, 252);
        }

        public static string GetBeaufortShort(double windKmh)
        {
            if (windKmh < 1.0) return "0级";
            if (windKmh < 6.0) return "1级";
            if (windKmh < 12.0) return "2级";
            if (windKmh < 20.0) return "3级";
            if (windKmh < 29.0) return "4级";
            if (windKmh < 39.0) return "5级";
            if (windKmh < 50.0) return "6级";
            if (windKmh < 62.0) return "7级";
            return "8级+";
        }

        private static Pen MakeRoundPen(Brush brush, double thickness)
        {
            Pen pen = new Pen(brush, thickness);
            pen.StartLineCap = PenLineCap.Round;
            pen.EndLineCap = PenLineCap.Round;
            pen.LineJoin = PenLineJoin.Round;
            pen.Freeze();
            return pen;
        }

        private static Geometry ParseFrozen(string data)
        {
            Geometry g = Geometry.Parse(data);
            g.Freeze();
            return g;
        }

        public static DrawingImage GetWeatherIconImage(string iconKey, bool isLight)
        {
            string normKey = string.IsNullOrEmpty(iconKey) ? "partly-cloudy-day" : iconKey;
            if (normKey == "drizzle") normKey = "rain";
            string cacheKey = normKey + (isLight ? "|L" : "|D");
            DrawingImage cached;
            if (IconCache.TryGetValue(cacheKey, out cached))
            {
                return cached;
            }

            FluentThemePalette pal = isLight ? FluentThemePalette.Light : FluentThemePalette.Dark;
            DrawingGroup group = new DrawingGroup();

            // Invisible 24x24 viewbox anchor
            group.Children.Add(new GeometryDrawing(Brushes.Transparent, null, new RectangleGeometry(new Rect(0, 0, 24, 24))));

            switch (normKey)
            {
                case "clear-day":
                    group.Children.Add(new GeometryDrawing(pal.IconSun, null, new EllipseGeometry(new Point(12, 12), 5, 5)));
                    Pen rayPen = MakeRoundPen(pal.IconSun, 2.0);
                    group.Children.Add(new GeometryDrawing(null, rayPen, ParseFrozen(
                        "M12,2.2 L12,4.6 M12,19.4 L12,21.8 M2.2,12 L4.6,12 M19.4,12 L21.8,12 " +
                        "M5.1,5.1 L6.8,6.8 M17.2,17.2 L18.9,18.9 M18.9,5.1 L17.2,6.8 M6.8,17.2 L5.1,18.9")));
                    break;

                case "clear-night":
                    group.Children.Add(new GeometryDrawing(pal.IconMoon, null, ParseFrozen(
                        "M19,14.5 A7.5,7.5 0 0 1 9.5,5 A7.5,7.5 0 1 0 19,14.5 Z")));
                    group.Children.Add(new GeometryDrawing(pal.IconSun, null, new EllipseGeometry(new Point(17.5, 6.2), 1.25, 1.25)));
                    break;

                case "partly-cloudy-day":
                    group.Children.Add(new GeometryDrawing(pal.IconSun, null, new EllipseGeometry(new Point(15, 8.5), 4.2, 4.2)));
                    group.Children.Add(new GeometryDrawing(pal.IconCloud, null, ParseFrozen(
                        "M7.5,19 H16.5 A3.5,3.5 0 0 0 16.9,12 A5,5 0 0 0 7.3,11 A3.6,3.6 0 0 0 7.5,19 Z")));
                    break;

                case "partly-cloudy-night":
                    group.Children.Add(new GeometryDrawing(pal.IconMoon, null, ParseFrozen(
                        "M19,10.5 A4.6,4.6 0 0 1 13.5,5 A4.6,4.6 0 1 0 19,10.5 Z")));
                    group.Children.Add(new GeometryDrawing(pal.IconCloudDark, null, ParseFrozen(
                        "M7,19 H16.2 A3.3,3.3 0 0 0 16.5,12.4 A4.7,4.7 0 0 0 7.5,11.4 A3.4,3.4 0 0 0 7,19 Z")));
                    break;

                case "cloudy":
                    group.Children.Add(new GeometryDrawing(pal.IconCloud, null, ParseFrozen(
                        "M6.8,18 H17.3 A3.7,3.7 0 0 0 17.7,10.6 A5.2,5.2 0 0 0 7.7,9.5 A3.8,3.8 0 0 0 6.8,18 Z")));
                    break;

                case "fog":
                    group.Children.Add(new GeometryDrawing(pal.IconCloud, null, ParseFrozen(
                        "M7,13 H17.5 A3.2,3.2 0 0 0 17.8,6.6 A4.5,4.5 0 0 0 9.2,5.7 A3.3,3.3 0 0 0 7,13 Z")));
                    group.Children.Add(new GeometryDrawing(null, MakeRoundPen(pal.IconCloud, 1.9), ParseFrozen("M4,16.2 L20,16.2")));
                    group.Children.Add(new GeometryDrawing(null, MakeRoundPen(pal.IconCloudDark, 1.9), ParseFrozen("M6,19.6 L18,19.6")));
                    break;

                case "rain":
                    group.Children.Add(new GeometryDrawing(pal.IconCloud, null, ParseFrozen(
                        "M6.8,14.5 H17.3 A3.4,3.4 0 0 0 17.6,7.7 A4.8,4.8 0 0 0 8.4,6.7 A3.5,3.5 0 0 0 6.8,14.5 Z")));
                    group.Children.Add(new GeometryDrawing(null, MakeRoundPen(pal.IconRain, 1.9), ParseFrozen(
                        "M8.5,17 L7.5,20.2 M12.5,17 L11.5,20.8 M16.5,17 L15.5,20.2")));
                    break;

                case "heavy-rain":
                    group.Children.Add(new GeometryDrawing(pal.IconCloudDark, null, ParseFrozen(
                        "M6.6,13.8 H17.4 A3.4,3.4 0 0 0 17.7,7.0 A4.8,4.8 0 0 0 8.5,6.0 A3.5,3.5 0 0 0 6.6,13.8 Z")));
                    group.Children.Add(new GeometryDrawing(null, MakeRoundPen(pal.IconRain, 2.0), ParseFrozen(
                        "M7.5,16.2 L6,21 M11.8,16.2 L10.3,21.5 M16.2,16.2 L14.7,21")));
                    break;

                case "thunderstorm":
                    group.Children.Add(new GeometryDrawing(pal.IconCloudDark, null, ParseFrozen(
                        "M6.6,13.6 H17.4 A3.3,3.3 0 0 0 17.7,7.0 A4.7,4.7 0 0 0 8.7,6.0 A3.4,3.4 0 0 0 6.6,13.6 Z")));
                    group.Children.Add(new GeometryDrawing(pal.IconSun, null, ParseFrozen(
                        "M12.6,12.5 L9.2,17.2 L12.1,17.2 L10.8,21.8 L15.8,16 L12.7,16 Z")));
                    break;

                case "snow":
                    group.Children.Add(new GeometryDrawing(pal.IconCloud, null, ParseFrozen(
                        "M6.8,14.2 H17.3 A3.3,3.3 0 0 0 17.6,7.6 A4.7,4.7 0 0 0 8.6,6.6 A3.4,3.4 0 0 0 6.8,14.2 Z")));
                    group.Children.Add(new GeometryDrawing(pal.IconSnow, null, new EllipseGeometry(new Point(8.4, 17.8), 1.4, 1.4)));
                    group.Children.Add(new GeometryDrawing(pal.IconRain, null, new EllipseGeometry(new Point(12.2, 19.6), 1.5, 1.5)));
                    group.Children.Add(new GeometryDrawing(pal.IconSnow, null, new EllipseGeometry(new Point(16.1, 17.8), 1.4, 1.4)));
                    break;

                default:
                    return GetWeatherIconImage("partly-cloudy-day", isLight);
            }

            group.Freeze();
            DrawingImage img = new DrawingImage(group);
            img.Freeze();
            IconCache[cacheKey] = img;
            return img;
        }

        public static UIElement CreateUiGlyph(string name, double size, Brush brush)
        {
            DrawingGroup group = new DrawingGroup();
            group.Children.Add(new GeometryDrawing(Brushes.Transparent, null, new RectangleGeometry(new Rect(0, 0, 24, 24))));

            switch (name)
            {
                case "pin-loc":
                    group.Children.Add(new GeometryDrawing(brush, null, ParseFrozen(
                        "M12,2 A7,7 0 0 0 5,9 C5,14.25 12,22 12,22 C12,22 19,14.25 19,9 A7,7 0 0 0 12,2 Z " +
                        "M12,11.5 A2.5,2.5 0 1 1 12,6.5 A2.5,2.5 0 0 1 12,11.5 Z")));
                    break;
                case "chevron-down":
                    group.Children.Add(new GeometryDrawing(null, MakeRoundPen(brush, 2.2), ParseFrozen("M6,9 L12,15 L18,9")));
                    break;
                case "sparkle":
                    group.Children.Add(new GeometryDrawing(null, MakeRoundPen(brush, 1.9), ParseFrozen(
                        "M12,3 L13.9,8.8 L20,11 L13.9,13.2 L12,19 L10.1,13.2 L4,11 L10.1,8.8 Z")));
                    break;
                case "refresh":
                    group.Children.Add(new GeometryDrawing(null, MakeRoundPen(brush, 2.0), ParseFrozen(
                        "M21,12 A9,9 0 1 1 18.36,5.64 L21,8 M21,3 L21,8 L16,8")));
                    break;
                case "pushpin":
                    group.Children.Add(new GeometryDrawing(null, MakeRoundPen(brush, 1.9), ParseFrozen(
                        "M12,17 L12,22 M9,10.76 A2,2 0 0 1 7.89,12.55 L6.11,13.45 A2,2 0 0 0 5,15.24 L5,16 " +
                        "A1,1 0 0 0 6,17 L18,17 A1,1 0 0 0 19,16 L19,15.24 A2,2 0 0 0 17.89,13.45 " +
                        "L16.11,12.55 A2,2 0 0 1 15,10.76 L15,7 A1,1 0 0 1 16,6 A2,2 0 0 0 16,2 L8,2 A2,2 0 0 0 8,6 A1,1 0 0 1 9,7 Z")));
                    break;
                case "locate":
                    group.Children.Add(new GeometryDrawing(null, MakeRoundPen(brush, 2.1), new EllipseGeometry(new Point(12, 12), 3, 3)));
                    group.Children.Add(new GeometryDrawing(null, MakeRoundPen(brush, 2.1), ParseFrozen(
                        "M12,2 L12,5 M12,19 L12,22 M2,12 L5,12 M19,12 L22,12")));
                    break;
                case "clock":
                    group.Children.Add(new GeometryDrawing(null, MakeRoundPen(brush, 2.0), new EllipseGeometry(new Point(12, 12), 9, 9)));
                    group.Children.Add(new GeometryDrawing(null, MakeRoundPen(brush, 2.0), ParseFrozen("M12,7 L12,12 L15,15")));
                    break;
                case "calendar":
                    group.Children.Add(new GeometryDrawing(null, MakeRoundPen(brush, 2.0), new RectangleGeometry(new Rect(3, 4, 18, 18), 2, 2)));
                    group.Children.Add(new GeometryDrawing(null, MakeRoundPen(brush, 2.0), ParseFrozen("M16,2 L16,6 M8,2 L8,6 M3,10 L21,10")));
                    break;
                case "wind":
                    group.Children.Add(new GeometryDrawing(null, MakeRoundPen(brush, 2.0), ParseFrozen(
                        "M9.59,4.59 A2,2 0 1 1 11,8 L2,8 M10.59,19.41 A2,2 0 1 0 14,16 L2,16 M17.73,7.73 A2.5,2.5 0 1 1 19.5,12 L2,12")));
                    break;
                case "thermometer":
                    group.Children.Add(new GeometryDrawing(null, MakeRoundPen(brush, 2.0), ParseFrozen(
                        "M14,14.76 L14,3.5 A2.5,2.5 0 0 0 9,3.5 L9,14.76 A4.5,4.5 0 1 0 14,14.76 Z")));
                    break;
                case "sun":
                    group.Children.Add(new GeometryDrawing(null, MakeRoundPen(brush, 2.0), new EllipseGeometry(new Point(12, 12), 4, 4)));
                    group.Children.Add(new GeometryDrawing(null, MakeRoundPen(brush, 2.0), ParseFrozen(
                        "M12,2 L12,4 M12,20 L12,22 M4.93,4.93 L6.34,6.34 M17.66,17.66 L19.07,19.07 M2,12 L4,12 M20,12 L22,12")));
                    break;
                case "droplet":
                    group.Children.Add(new GeometryDrawing(null, MakeRoundPen(brush, 2.0), ParseFrozen(
                        "M12,2.69 L17.66,8.35 A8,8 0 1 1 6.34,8.35 Z")));
                    break;
                case "sunrise":
                    group.Children.Add(new GeometryDrawing(null, MakeRoundPen(brush, 2.0), ParseFrozen(
                        "M17,18 A5,5 0 0 0 7,18 M12,2 L12,9 M1,18 L23,18")));
                    break;
                case "gauge":
                    group.Children.Add(new GeometryDrawing(null, MakeRoundPen(brush, 2.0), new EllipseGeometry(new Point(12, 12), 9, 9)));
                    group.Children.Add(new GeometryDrawing(null, MakeRoundPen(brush, 2.0), ParseFrozen("M12,12 L16,9")));
                    break;
                case "eye":
                    group.Children.Add(new GeometryDrawing(null, MakeRoundPen(brush, 2.0), ParseFrozen(
                        "M1,12 C5,4 19,4 23,12 C19,20 5,20 1,12 Z")));
                    group.Children.Add(new GeometryDrawing(null, MakeRoundPen(brush, 2.0), new EllipseGeometry(new Point(12, 12), 3, 3)));
                    break;
                case "cloud-rain":
                    group.Children.Add(new GeometryDrawing(null, MakeRoundPen(brush, 2.0), ParseFrozen(
                        "M20,16.58 A5,5 0 0 0 18,7 L16.74,7 A8,8 0 1 0 4,15.25 M8,16 L8,20 M12,18 L12,22 M16,16 L16,20")));
                    break;
                case "settings":
                    group.Children.Add(new GeometryDrawing(null, MakeRoundPen(brush, 1.9), new EllipseGeometry(new Point(12, 12), 3.1, 3.1)));
                    group.Children.Add(new GeometryDrawing(null, MakeRoundPen(brush, 1.9), ParseFrozen(
                        "M19.4,15 A1.65,1.65 0 0 0 19.73,16.82 L19.79,16.88 A2,2 0 0 1 16.96,19.71 L16.9,19.65 " +
                        "A1.65,1.65 0 0 0 15.08,19.32 A1.65,1.65 0 0 0 14,20.83 L14,21 A2,2 0 0 1 10,21 L10,20.91 " +
                        "A1.65,1.65 0 0 0 8.92,19.4 A1.65,1.65 0 0 0 7.1,19.73 L7.04,19.79 A2,2 0 0 1 4.21,16.96 " +
                        "L4.27,16.9 A1.65,1.65 0 0 0 4.6,15.08 A1.65,1.65 0 0 0 3.09,14 L3,14 A2,2 0 0 1 3,10 " +
                        "L3.09,10 A1.65,1.65 0 0 0 4.6,8.92 A1.65,1.65 0 0 0 4.27,7.1 L4.21,7.04 A2,2 0 0 1 7.04,4.21 " +
                        "L7.1,4.27 A1.65,1.65 0 0 0 8.92,4.6 A1.65,1.65 0 0 0 10,3.09 L10,3 A2,2 0 0 1 14,3 " +
                        "L14,3.09 A1.65,1.65 0 0 0 15.08,4.6 A1.65,1.65 0 0 0 16.9,4.27 L16.96,4.21 " +
                        "A2,2 0 0 1 19.79,7.04 L19.73,7.1 A1.65,1.65 0 0 0 19.4,8.92 A1.65,1.65 0 0 0 20.91,10 " +
                        "L21,10 A2,2 0 0 1 21,14 L20.91,14 A1.65,1.65 0 0 0 19.4,15 Z")));
                    break;
            }

            group.Freeze();
            DrawingImage di = new DrawingImage(group);
            di.Freeze();
            Image img = new Image();
            img.Source = di;
            img.Width = size;
            img.Height = size;
            img.SnapsToDevicePixels = true;
            return img;
        }

        private static int ParseMinutes(string hhmm)
        {
            if (string.IsNullOrEmpty(hhmm)) return -1;
            int idx = hhmm.IndexOf(':');
            if (idx <= 0 || idx >= hhmm.Length - 1) return -1;
            int h, m;
            if (int.TryParse(hhmm.Substring(0, idx), NumberStyles.Integer, CultureInfo.InvariantCulture, out h) &&
                int.TryParse(hhmm.Substring(idx + 1), NumberStyles.Integer, CultureInfo.InvariantCulture, out m))
            {
                return h * 60 + m;
            }
            return -1;
        }

        public static UIElement CreateSolarArc(string sunrise, string sunset, int localHour, FluentThemePalette pal)
        {
            int riseMin = ParseMinutes(sunrise);
            int setMin = ParseMinutes(sunset);
            int nowMin = localHour * 60 + DateTime.Now.Minute;
            double progress = 0.5;
            bool isDay = true;
            if (riseMin >= 0 && setMin > riseMin)
            {
                if (nowMin < riseMin) { progress = 0.0; isDay = false; }
                else if (nowMin > setMin) { progress = 1.0; isDay = false; }
                else { progress = (double)(nowMin - riseMin) / (double)(setMin - riseMin); }
            }

            double theta = Math.PI - progress * Math.PI;
            double cx = 66.0, cy = 44.0, rx = 50.0, ry = 32.0;
            double sunX = cx + Math.Cos(theta) * rx;
            double sunY = cy - Math.Sin(theta) * ry;

            Canvas canvas = new Canvas();
            canvas.Width = 132;
            canvas.Height = 52;

            Line horizon = new Line();
            horizon.X1 = 8; horizon.Y1 = 44; horizon.X2 = 124; horizon.Y2 = 44;
            horizon.Stroke = pal.SvgTrack;
            horizon.StrokeThickness = 1.2;
            canvas.Children.Add(horizon);

            Path arc = new Path();
            arc.Data = ParseFrozen("M 16,44 A 50,32 0 0 1 116,44");
            arc.Stroke = pal.SvgTrack;
            arc.StrokeThickness = 2.0;
            arc.StrokeDashArray = new DoubleCollection(new double[] { 1.5, 1.5 });
            canvas.Children.Add(arc);

            if (isDay)
            {
                Ellipse halo = new Ellipse();
                halo.Width = 16; halo.Height = 16;
                SolidColorBrush hb = new SolidColorBrush(Color.FromArgb(62, 245, 158, 11));
                hb.Freeze();
                halo.Fill = hb;
                Canvas.SetLeft(halo, sunX - 8);
                Canvas.SetTop(halo, sunY - 8);
                canvas.Children.Add(halo);

                Ellipse sun = new Ellipse();
                sun.Width = 8.4; sun.Height = 8.4;
                sun.Fill = pal.IconSun;
                Canvas.SetLeft(sun, sunX - 4.2);
                Canvas.SetTop(sun, sunY - 4.2);
                canvas.Children.Add(sun);
            }
            else
            {
                Ellipse moon = new Ellipse();
                moon.Width = 7.0; moon.Height = 7.0;
                moon.Fill = pal.IconMoon;
                Canvas.SetLeft(moon, sunX - 3.5);
                Canvas.SetTop(moon, sunY - 3.5);
                canvas.Children.Add(moon);
            }

            return canvas;
        }

        public static UIElement CreateWindCompass(int deg, FluentThemePalette pal)
        {
            Canvas canvas = new Canvas();
            canvas.Width = 56;
            canvas.Height = 56;

            Ellipse ring = new Ellipse();
            ring.Width = 44.8;
            ring.Height = 44.8;
            ring.Stroke = pal.SvgTrack;
            ring.StrokeThickness = 1.4;
            Canvas.SetLeft(ring, 5.6);
            Canvas.SetTop(ring, 5.6);
            canvas.Children.Add(ring);

            AddCompassLabel(canvas, "北", 28, 10, 7.6, FontWeights.SemiBold, pal.TextSecondary);
            AddCompassLabel(canvas, "南", 28, 46, 7.2, FontWeights.Normal, pal.TextMuted);
            AddCompassLabel(canvas, "西", 10.5, 28, 7.2, FontWeights.Normal, pal.TextMuted);
            AddCompassLabel(canvas, "东", 45.5, 28, 7.2, FontWeights.Normal, pal.TextMuted);

            Canvas needle = new Canvas();
            needle.Width = 56;
            needle.Height = 56;
            needle.RenderTransform = new RotateTransform(deg % 360, 28, 28);

            Polygon head = new Polygon();
            head.Points = new PointCollection(new Point[]
            {
                new Point(28, 12.2),
                new Point(31.0, 28),
                new Point(28, 25.2),
                new Point(25.0, 28)
            });
            head.Fill = pal.Accent;
            needle.Children.Add(head);

            Line tail = new Line();
            tail.X1 = 28; tail.Y1 = 25.2; tail.X2 = 28; tail.Y2 = 39.2;
            tail.Stroke = pal.SvgInk;
            tail.Opacity = 0.45;
            tail.StrokeThickness = 1.9;
            tail.StrokeStartLineCap = PenLineCap.Round;
            tail.StrokeEndLineCap = PenLineCap.Round;
            needle.Children.Add(tail);

            canvas.Children.Add(needle);
            return canvas;
        }

        private static void AddCompassLabel(Canvas canvas, string text, double cx, double cy, double fontSize, FontWeight weight, Brush fg)
        {
            TextBlock tb = new TextBlock();
            tb.Text = text;
            tb.FontFamily = UiFont;
            tb.FontSize = fontSize;
            tb.FontWeight = weight;
            tb.Foreground = fg;
            tb.Measure(new Size(40, 40));
            Canvas.SetLeft(tb, cx - tb.DesiredSize.Width * 0.5);
            Canvas.SetTop(tb, cy - tb.DesiredSize.Height * 0.5);
            canvas.Children.Add(tb);
        }

        public static UIElement CreatePressureGauge(double hpa, FluentThemePalette pal)
        {
            double norm = Math.Max(0.0, Math.Min(1.0, (hpa - 965.0) / 85.0));
            double startA = -215.0 * Math.PI / 180.0;
            double endA = 35.0 * Math.PI / 180.0;
            double angle = startA + norm * (endA - startA);
            double cx = 28.0, cy = 28.0, r = 19.6;
            double px = cx + Math.Cos(angle) * r;
            double py = cy + Math.Sin(angle) * r;

            Canvas canvas = new Canvas();
            canvas.Width = 56;
            canvas.Height = 52;

            Path track = new Path();
            double sx = cx + Math.Cos(startA) * r;
            double sy = cy + Math.Sin(startA) * r;
            double ex = cx + Math.Cos(endA) * r;
            double ey = cy + Math.Sin(endA) * r;
            string arcData = string.Format(CultureInfo.InvariantCulture,
                "M {0:0.##},{1:0.##} A {2:0.##},{2:0.##} 0 1 1 {3:0.##},{4:0.##}", sx, sy, r, ex, ey);
            track.Data = ParseFrozen(arcData);
            track.Stroke = pal.SvgTrack;
            track.StrokeThickness = 3.8;
            track.StrokeStartLineCap = PenLineCap.Round;
            track.StrokeEndLineCap = PenLineCap.Round;
            canvas.Children.Add(track);

            Ellipse dot = new Ellipse();
            dot.Width = 7.4;
            dot.Height = 7.4;
            dot.Fill = pal.Accent;
            Canvas.SetLeft(dot, px - 3.7);
            Canvas.SetTop(dot, py - 3.7);
            canvas.Children.Add(dot);

            return canvas;
        }
    }
}
