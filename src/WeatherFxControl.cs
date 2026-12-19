using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace TaskbarWeather
{
    public class WeatherFxLayerHost : FrameworkElement
    {
        private readonly DrawingVisual _visual;

        public WeatherFxLayerHost()
        {
            _visual = new DrawingVisual();
            IsHitTestVisible = false;
            AddVisualChild(_visual);
        }

        public DrawingContext Open()
        {
            return _visual.RenderOpen();
        }

        protected override int VisualChildrenCount
        {
            get { return 1; }
        }

        protected override Visual GetVisualChild(int index)
        {
            if (index != 0) throw new ArgumentOutOfRangeException("index");
            return _visual;
        }
    }

    public class WeatherFxEngine
    {
        private struct StarP
        {
            public double X, Y, R, Phase, Speed;
            public bool Warm;
        }

        private struct CloudP
        {
            public double X, Y, Scale, Speed, Alpha;
            public int Depth;
        }

        private struct RainP
        {
            public double X, Y, Len, Speed;
            public int Layer;
        }

        private struct SplashP
        {
            public bool IsRipple;
            public double X, Y, Vx, Vy, Age, Life, MaxR;
        }

        private struct SnowP
        {
            public double X, Y, R, Vy, SwayAmp, SwayFreq, Phase, Alpha;
        }

        private struct MoteP
        {
            public double X, Y, R, Vx, Vy, Phase, Alpha;
        }

        private struct FogP
        {
            public double X, Y, H, Speed, Alpha;
        }

        private struct ShootingStarP
        {
            public double X, Y, Vx, Vy, Age, Life;
        }

        private class LightningBoltData
        {
            public Point[] Main;
            public List<Point[]> Branches;
        }

        private struct FlickerEvent
        {
            public double Delay, Intensity, Cloud;
            public bool ShowBolt;
        }

        private class SunSpriteSet
        {
            public ImageSource OuterGlow;
            public ImageSource Rays;
            public ImageSource Disc;
            public Color CoreColor;
        }

        public WeatherFxLayerHost BgHost { get; private set; }
        public WeatherFxLayerHost OverlayHost { get; private set; }

        private readonly Random _rng = new Random();
        private readonly Stopwatch _clock = new Stopwatch();
        private double _lastRenderSec;
        private bool _isRunning;
        private bool _overlayWasDrawn = true;

        private double _width = 400.0;
        private double _height = 640.0;
        private bool _isLightUi = true;
        private string _sceneKey = "clear-day";
        private int _localHour = 12;
        private double _time;

        private Color[] _currentPalette;
        private Color[] _fromPalette;
        private Color[] _targetPalette;
        private double _paletteT = 1.0;
        private LinearGradientBrush _cachedSkyBrush;
        private bool _skyBrushDirty = true;

        private List<Rect> _cardRects = new List<Rect>();
        private double _heroBottomY = 470.0;

        private readonly ImageSource _cloudLight;
        private readonly ImageSource _cloudSoft;
        private readonly ImageSource _cloudDark;
        private readonly ImageSource _cloudStorm;
        private readonly ImageSource _moonSprite;
        private readonly ImageSource _moonGlowSprite;
        private readonly ImageSource _snowSpriteWhite;
        private readonly ImageSource _snowSpriteLightCard;
        private readonly ImageSource _fogSprite;
        private readonly SunSpriteSet _sunNormal;
        private readonly SunSpriteSet _sunGolden;

        private readonly SolidColorBrush[] _starBrushes = new SolidColorBrush[8];
        private readonly Pen[] _rainPens = new Pen[6];
        private readonly SolidColorBrush _flareNormalBrush;
        private readonly SolidColorBrush _flareGoldenBrush;
        private readonly SolidColorBrush _moteLightBrush;
        private readonly SolidColorBrush _moteDarkBrush;
        private readonly Pen _rippleLightPen;
        private readonly Pen _rippleDarkPen;
        private readonly SolidColorBrush _dropLightBrush;
        private readonly SolidColorBrush _dropDarkBrush;
        private readonly LinearGradientBrush _frostLightBrush;
        private readonly LinearGradientBrush _frostDarkBrush;
        private readonly RadialGradientBrush _fogTopMistBrush;
        private readonly RadialGradientBrush _lightningCloudBrush;

        private readonly List<StarP> _stars = new List<StarP>(95);
        private readonly List<CloudP> _clouds = new List<CloudP>(9);
        private readonly List<RainP> _raindrops = new List<RainP>(165);
        private readonly List<SplashP> _splashes = new List<SplashP>(48);
        private readonly List<SnowP> _snowflakes = new List<SnowP>(92);
        private readonly List<MoteP> _motes = new List<MoteP>(22);
        private readonly List<FogP> _fogBands = new List<FogP>(5);

        private readonly List<StarP>[] _starBuckets = new List<StarP>[8];
        private readonly List<RainP>[] _rainBuckets = new List<RainP>[6];

        private bool _hasShootingStar;
        private ShootingStarP _shootingStar;
        private double _shootingTimer = 3.2;

        private double _lightningTimer = 2.6;
        private double _lightningFlash;
        private double _lightningCloudGlow;
        private LightningBoltData _lightningBolt;
        private double _lightningBoltLife;
        private readonly List<FlickerEvent> _flickerQueue = new List<FlickerEvent>();

        public WeatherFxEngine(double width, double height)
        {
            _width = width;
            _height = height;

            BgHost = new WeatherFxLayerHost();
            BgHost.Width = width;
            BgHost.Height = height;

            OverlayHost = new WeatherFxLayerHost();
            OverlayHost.Width = width;
            OverlayHost.Height = height;

            _currentPalette = GetSkyPalette("clear-day", 12);
            _fromPalette = (Color[])_currentPalette.Clone();
            _targetPalette = (Color[])_currentPalette.Clone();

            _cloudLight = CreateCloudSprite(320, 140,
                Color.FromArgb(128, 255, 255, 255), Color.FromArgb(62, 235, 244, 255), Color.FromArgb(0, 220, 235, 255));
            _cloudSoft = CreateCloudSprite(320, 140,
                Color.FromArgb(108, 230, 238, 248), Color.FromArgb(56, 182, 198, 218), Color.FromArgb(0, 160, 178, 202));
            _cloudDark = CreateCloudSprite(340, 150,
                Color.FromArgb(132, 104, 120, 144), Color.FromArgb(88, 56, 68, 90), Color.FromArgb(0, 40, 48, 68));
            _cloudStorm = CreateCloudSprite(360, 160,
                Color.FromArgb(158, 78, 86, 118), Color.FromArgb(108, 36, 40, 66), Color.FromArgb(0, 24, 26, 48));

            _moonSprite = CreateMoonSprite(128);
            _moonGlowSprite = CreateMoonGlowSprite(256);
            _snowSpriteWhite = CreateSnowSprite(32, false);
            _snowSpriteLightCard = CreateSnowSprite(32, true);
            _fogSprite = CreateFogBandSprite(128);
            _sunNormal = CreateSunSprites(false);
            _sunGolden = CreateSunSprites(true);

            for (int i = 0; i < 8; i++)
            {
                _starBuckets[i] = new List<StarP>(32);
                bool warm = i >= 4;
                int aIdx = i & 3;
                double a = 0.43 + aIdx * 0.165;
                SolidColorBrush sb = new SolidColorBrush(warm
                    ? Color.FromArgb(ToByte(a), 255, 244, 218)
                    : Color.FromArgb(ToByte(a), 220, 236, 255));
                sb.Freeze();
                _starBrushes[i] = sb;
            }

            double[] layerWidths = new double[] { 0.8, 1.15, 1.55 };
            double[] layerAlphas = new double[] { 0.18, 0.36, 0.54 };
            for (int i = 0; i < 6; i++)
            {
                _rainBuckets[i] = new List<RainP>(80);
                bool lightCard = i >= 3;
                int layer = i % 3;
                double alpha = lightCard ? layerAlphas[layer] * 0.92 : layerAlphas[layer];
                SolidColorBrush rb = new SolidColorBrush(lightCard
                    ? Color.FromArgb(ToByte(alpha), 20, 118, 204)
                    : Color.FromArgb(ToByte(alpha), 218, 236, 255));
                rb.Freeze();
                Pen rp = new Pen(rb, layerWidths[layer]);
                rp.StartLineCap = PenLineCap.Round;
                rp.EndLineCap = PenLineCap.Round;
                rp.Freeze();
                _rainPens[i] = rp;
            }

            _flareNormalBrush = FreezeSolid(255, 255, 248, 220);
            _flareGoldenBrush = FreezeSolid(255, 255, 226, 178);
            _moteLightBrush = FreezeSolid(255, 255, 212, 110);
            _moteDarkBrush = FreezeSolid(255, 255, 250, 232);

            _rippleLightPen = FreezePen(Color.FromArgb(184, 0, 120, 212), 1.25);
            _rippleDarkPen = FreezePen(Color.FromArgb(166, 235, 246, 255), 1.25);
            _dropLightBrush = FreezeSolid(225, 0, 120, 212);
            _dropDarkBrush = FreezeSolid(225, 240, 248, 255);

            _frostLightBrush = CreateFrostBrush(true);
            _frostDarkBrush = CreateFrostBrush(false);

            _fogTopMistBrush = new RadialGradientBrush(
                Color.FromArgb(77, 244, 248, 252),
                Color.FromArgb(0, 244, 248, 252));
            _fogTopMistBrush.Freeze();

            _lightningCloudBrush = new RadialGradientBrush(
                Color.FromArgb(140, 182, 204, 255),
                Color.FromArgb(0, 120, 150, 255));
            _lightningCloudBrush.Freeze();

            InitParticles();
        }

        private static byte ToByte(double alpha01)
        {
            if (alpha01 <= 0.0) return 0;
            if (alpha01 >= 1.0) return 255;
            return (byte)Math.Round(alpha01 * 255.0);
        }

        private static SolidColorBrush FreezeSolid(byte a, byte r, byte g, byte b)
        {
            SolidColorBrush s = new SolidColorBrush(Color.FromArgb(a, r, g, b));
            s.Freeze();
            return s;
        }

        private static Pen FreezePen(Color c, double w)
        {
            SolidColorBrush b = new SolidColorBrush(c);
            b.Freeze();
            Pen p = new Pen(b, w);
            p.StartLineCap = PenLineCap.Round;
            p.EndLineCap = PenLineCap.Round;
            p.LineJoin = PenLineJoin.Round;
            p.Freeze();
            return p;
        }

        private static LinearGradientBrush CreateFrostBrush(bool lightUi)
        {
            LinearGradientBrush g = new LinearGradientBrush();
            g.StartPoint = new Point(0, 0.5);
            g.EndPoint = new Point(1, 0.5);
            if (lightUi)
            {
                g.GradientStops.Add(new GradientStop(Color.FromArgb(0, 110, 182, 244), 0.00));
                g.GradientStops.Add(new GradientStop(Color.FromArgb(166, 110, 182, 244), 0.18));
                g.GradientStops.Add(new GradientStop(Color.FromArgb(235, 255, 255, 255), 0.50));
                g.GradientStops.Add(new GradientStop(Color.FromArgb(166, 110, 182, 244), 0.82));
                g.GradientStops.Add(new GradientStop(Color.FromArgb(0, 110, 182, 244), 1.00));
            }
            else
            {
                g.GradientStops.Add(new GradientStop(Color.FromArgb(0, 255, 255, 255), 0.00));
                g.GradientStops.Add(new GradientStop(Color.FromArgb(132, 220, 242, 255), 0.20));
                g.GradientStops.Add(new GradientStop(Color.FromArgb(200, 255, 255, 255), 0.50));
                g.GradientStops.Add(new GradientStop(Color.FromArgb(132, 220, 242, 255), 0.80));
                g.GradientStops.Add(new GradientStop(Color.FromArgb(0, 255, 255, 255), 1.00));
            }
            g.Freeze();
            return g;
        }

        private static BitmapSource RenderVisualToBitmap(int w, int h, Action<DrawingContext> draw)
        {
            DrawingVisual dv = new DrawingVisual();
            using (DrawingContext dc = dv.RenderOpen())
            {
                draw(dc);
            }
            RenderTargetBitmap rtb = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(dv);
            rtb.Freeze();
            return rtb;
        }

        private static ImageSource CreateCloudSprite(int width, int height, Color topC, Color midC, Color botC)
        {
            double[,] puffs = new double[,]
            {
                { 0.22, 0.62, 0.28 },
                { 0.38, 0.48, 0.33 },
                { 0.56, 0.42, 0.36 },
                { 0.72, 0.55, 0.30 },
                { 0.48, 0.64, 0.32 },
                { 0.82, 0.64, 0.22 },
                { 0.14, 0.68, 0.20 }
            };
            return RenderVisualToBitmap(width, height, delegate(DrawingContext dc)
            {
                for (int i = 0; i < puffs.GetLength(0); i++)
                {
                    double px = puffs[i, 0] * width;
                    double py = puffs[i, 1] * height;
                    double pr = puffs[i, 2] * height * 1.15;
                    RadialGradientBrush rg = new RadialGradientBrush();
                    rg.Center = new Point(0.5, 0.5);
                    rg.GradientOrigin = new Point(0.5, 0.39);
                    rg.RadiusX = 0.5;
                    rg.RadiusY = 0.5;
                    rg.GradientStops.Add(new GradientStop(topC, 0.0));
                    rg.GradientStops.Add(new GradientStop(midC, 0.55));
                    rg.GradientStops.Add(new GradientStop(botC, 1.0));
                    rg.Freeze();
                    dc.DrawEllipse(rg, null, new Point(px, py), pr, pr);
                }
            });
        }

        private static ImageSource CreateMoonSprite(int size)
        {
            return RenderVisualToBitmap(size, size, delegate(DrawingContext dc)
            {
                double cx = size * 0.5;
                double cy = size * 0.5;
                double r = size * 0.34;
                EllipseGeometry full = new EllipseGeometry(new Point(cx, cy), r, r);
                EllipseGeometry cut = new EllipseGeometry(new Point(cx + r * 0.42, cy - r * 0.22), r * 0.86, r * 0.86);
                CombinedGeometry crescent = new CombinedGeometry(GeometryCombineMode.Exclude, full, cut);
                crescent.Freeze();

                RadialGradientBrush mg = new RadialGradientBrush();
                mg.GradientOrigin = new Point(0.38, 0.38);
                mg.GradientStops.Add(new GradientStop(Color.FromArgb(250, 255, 252, 235), 0.0));
                mg.GradientStops.Add(new GradientStop(Color.FromArgb(228, 210, 224, 250), 1.0));
                mg.Freeze();
                dc.DrawGeometry(mg, null, crescent);
            });
        }

        private static ImageSource CreateMoonGlowSprite(int size)
        {
            return RenderVisualToBitmap(size, size, delegate(DrawingContext dc)
            {
                double half = size * 0.5;
                RadialGradientBrush rg = new RadialGradientBrush();
                rg.GradientStops.Add(new GradientStop(Color.FromArgb(90, 205, 224, 255), 0.09));
                rg.GradientStops.Add(new GradientStop(Color.FromArgb(32, 130, 168, 232), 0.50));
                rg.GradientStops.Add(new GradientStop(Color.FromArgb(0, 100, 140, 220), 1.0));
                rg.Freeze();
                dc.DrawRectangle(rg, null, new Rect(0, 0, size, size));
            });
        }

        private static ImageSource CreateSnowSprite(int size, bool icyBlue)
        {
            return RenderVisualToBitmap(size, size, delegate(DrawingContext dc)
            {
                RadialGradientBrush rg = new RadialGradientBrush();
                if (icyBlue)
                {
                    rg.GradientStops.Add(new GradientStop(Color.FromArgb(245, 255, 255, 255), 0.0));
                    rg.GradientStops.Add(new GradientStop(Color.FromArgb(156, 96, 168, 232), 0.55));
                    rg.GradientStops.Add(new GradientStop(Color.FromArgb(0, 96, 168, 232), 1.0));
                }
                else
                {
                    rg.GradientStops.Add(new GradientStop(Color.FromArgb(255, 255, 255, 255), 0.0));
                    rg.GradientStops.Add(new GradientStop(Color.FromArgb(145, 236, 246, 255), 0.55));
                    rg.GradientStops.Add(new GradientStop(Color.FromArgb(0, 230, 242, 255), 1.0));
                }
                rg.Freeze();
                dc.DrawRectangle(rg, null, new Rect(0, 0, size, size));
            });
        }

        private static ImageSource CreateFogBandSprite(int height)
        {
            return RenderVisualToBitmap(4, height, delegate(DrawingContext dc)
            {
                LinearGradientBrush lg = new LinearGradientBrush();
                lg.StartPoint = new Point(0.5, 0.0);
                lg.EndPoint = new Point(0.5, 1.0);
                lg.GradientStops.Add(new GradientStop(Color.FromArgb(0, 220, 228, 236), 0.0));
                lg.GradientStops.Add(new GradientStop(Color.FromArgb(255, 225, 233, 240), 0.5));
                lg.GradientStops.Add(new GradientStop(Color.FromArgb(0, 220, 228, 236), 1.0));
                lg.Freeze();
                dc.DrawRectangle(lg, null, new Rect(0, 0, 4, height));
            });
        }

        private static SunSpriteSet CreateSunSprites(bool isGolden)
        {
            Color core = isGolden ? Color.FromRgb(255, 226, 178) : Color.FromRgb(255, 248, 220);
            Color halo = isGolden ? Color.FromRgb(255, 196, 120) : Color.FromRgb(255, 236, 168);

            ImageSource outer = RenderVisualToBitmap(256, 256, delegate(DrawingContext dc)
            {
                RadialGradientBrush rg = new RadialGradientBrush();
                rg.GradientStops.Add(new GradientStop(Color.FromArgb(148, core.R, core.G, core.B), 0.02));
                rg.GradientStops.Add(new GradientStop(Color.FromArgb(72, halo.R, halo.G, halo.B), 0.24));
                rg.GradientStops.Add(new GradientStop(Color.FromArgb(18, halo.R, halo.G, halo.B), 0.62));
                rg.GradientStops.Add(new GradientStop(Color.FromArgb(0, halo.R, halo.G, halo.B), 1.0));
                rg.Freeze();
                dc.DrawRectangle(rg, null, new Rect(0, 0, 256, 256));
            });

            ImageSource rays = RenderVisualToBitmap(512, 512, delegate(DrawingContext dc)
            {
                int rayCount = 9;
                double rayLen = 256.0;
                for (int i = 0; i < rayCount; i++)
                {
                    double angle = ((double)i / rayCount) * Math.PI * 2.0;
                    double spread = 0.11 + (i % 2) * 0.045;
                    Point tip = new Point(256.0, 256.0);
                    Point p1 = new Point(256.0 + Math.Cos(angle - spread) * rayLen, 256.0 + Math.Sin(angle - spread) * rayLen);
                    Point p2 = new Point(256.0 + Math.Cos(angle + spread) * rayLen, 256.0 + Math.Sin(angle + spread) * rayLen);

                    StreamGeometry sg = new StreamGeometry();
                    using (StreamGeometryContext sgc = sg.Open())
                    {
                        sgc.BeginFigure(tip, true, true);
                        sgc.LineTo(p1, false, false);
                        sgc.LineTo(p2, false, false);
                    }
                    sg.Freeze();

                    LinearGradientBrush lg = new LinearGradientBrush();
                    lg.MappingMode = BrushMappingMode.Absolute;
                    lg.StartPoint = tip;
                    lg.EndPoint = new Point(256.0 + Math.Cos(angle) * rayLen, 256.0 + Math.Sin(angle) * rayLen);
                    lg.GradientStops.Add(new GradientStop(Color.FromArgb(36, core.R, core.G, core.B), 0.0));
                    lg.GradientStops.Add(new GradientStop(Color.FromArgb(14, halo.R, halo.G, halo.B), 0.45));
                    lg.GradientStops.Add(new GradientStop(Color.FromArgb(0, halo.R, halo.G, halo.B), 1.0));
                    lg.Freeze();
                    dc.DrawGeometry(lg, null, sg);
                }
            });

            ImageSource disc = RenderVisualToBitmap(96, 96, delegate(DrawingContext dc)
            {
                RadialGradientBrush rg = new RadialGradientBrush();
                rg.GradientStops.Add(new GradientStop(Color.FromArgb(245, 255, 255, 252), 0.06));
                rg.GradientStops.Add(new GradientStop(Color.FromArgb(128, core.R, core.G, core.B), 0.55));
                rg.GradientStops.Add(new GradientStop(Color.FromArgb(0, halo.R, halo.G, halo.B), 1.0));
                rg.Freeze();
                dc.DrawRectangle(rg, null, new Rect(0, 0, 96, 96));
            });

            SunSpriteSet set = new SunSpriteSet();
            set.OuterGlow = outer;
            set.Rays = rays;
            set.Disc = disc;
            set.CoreColor = core;
            return set;
        }

        private static Color[] GetSkyPalette(string sceneKey, int localHour)
        {
            if (sceneKey == "clear-day")
            {
                if (localHour >= 5 && localHour < 8)
                    return new Color[] { Color.FromRgb(38, 86, 158), Color.FromRgb(108, 134, 188), Color.FromRgb(238, 178, 134) };
                if (localHour >= 17 && localHour < 20)
                    return new Color[] { Color.FromRgb(34, 72, 142), Color.FromRgb(112, 108, 158), Color.FromRgb(234, 148, 108) };
                return new Color[] { Color.FromRgb(22, 106, 206), Color.FromRgb(62, 148, 232), Color.FromRgb(132, 194, 244) };
            }
            if (sceneKey == "clear-night")
                return new Color[] { Color.FromRgb(6, 14, 34), Color.FromRgb(15, 30, 66), Color.FromRgb(28, 52, 98) };
            if (sceneKey == "partly-cloudy-day")
                return new Color[] { Color.FromRgb(40, 104, 168), Color.FromRgb(84, 144, 200), Color.FromRgb(142, 184, 218) };
            if (sceneKey == "partly-cloudy-night")
                return new Color[] { Color.FromRgb(12, 22, 46), Color.FromRgb(26, 42, 76), Color.FromRgb(46, 68, 104) };
            if (sceneKey == "cloudy")
                return new Color[] { Color.FromRgb(68, 82, 100), Color.FromRgb(102, 118, 136), Color.FromRgb(138, 152, 168) };
            if (sceneKey == "fog")
                return new Color[] { Color.FromRgb(90, 104, 118), Color.FromRgb(128, 142, 152), Color.FromRgb(166, 176, 184) };
            if (sceneKey == "rain-light")
                return new Color[] { Color.FromRgb(44, 62, 84), Color.FromRgb(68, 92, 118), Color.FromRgb(98, 122, 146) };
            if (sceneKey == "rain-heavy")
                return new Color[] { Color.FromRgb(26, 38, 56), Color.FromRgb(44, 64, 88), Color.FromRgb(68, 90, 114) };
            if (sceneKey == "thunderstorm")
                return new Color[] { Color.FromRgb(18, 22, 40), Color.FromRgb(32, 38, 64), Color.FromRgb(52, 58, 92) };
            if (sceneKey == "snow")
                return new Color[] { Color.FromRgb(64, 98, 132), Color.FromRgb(104, 140, 174), Color.FromRgb(162, 190, 212) };
            return new Color[] { Color.FromRgb(32, 106, 192), Color.FromRgb(72, 146, 222), Color.FromRgb(132, 186, 236) };
        }

        private void InitParticles()
        {
            _stars.Clear();
            for (int i = 0; i < 95; i++)
            {
                StarP s = new StarP();
                s.X = _rng.NextDouble();
                s.Y = _rng.NextDouble() * 0.78;
                s.R = _rng.NextDouble() < 0.16 ? (1.4 + _rng.NextDouble() * 1.1) : (0.55 + _rng.NextDouble() * 0.9);
                s.Phase = _rng.NextDouble() * Math.PI * 2.0;
                s.Speed = 1.2 + _rng.NextDouble() * 2.4;
                s.Warm = _rng.NextDouble() < 0.25;
                _stars.Add(s);
            }

            _clouds.Clear();
            for (int i = 0; i < 9; i++)
            {
                int depth = i < 3 ? 0 : (i < 6 ? 1 : 2);
                CloudP c = new CloudP();
                c.X = _rng.NextDouble() * 1.5 - 0.25;
                c.Y = 0.02 + depth * 0.09 + _rng.NextDouble() * 0.18;
                c.Scale = 0.65 + depth * 0.24 + _rng.NextDouble() * 0.35;
                c.Speed = (0.008 + depth * 0.008) * (0.75 + _rng.NextDouble() * 0.55);
                c.Depth = depth;
                c.Alpha = 0.45 + _rng.NextDouble() * 0.45;
                _clouds.Add(c);
            }

            _motes.Clear();
            for (int i = 0; i < 22; i++)
            {
                MoteP m = new MoteP();
                m.X = _rng.NextDouble();
                m.Y = _rng.NextDouble();
                m.R = 1.0 + _rng.NextDouble() * 2.4;
                m.Vx = (_rng.NextDouble() - 0.4) * 0.012;
                m.Vy = -0.006 - _rng.NextDouble() * 0.012;
                m.Phase = _rng.NextDouble() * Math.PI * 2.0;
                m.Alpha = 0.14 + _rng.NextDouble() * 0.28;
                _motes.Add(m);
            }

            _fogBands.Clear();
            for (int i = 0; i < 5; i++)
            {
                FogP fb = new FogP();
                fb.X = _rng.NextDouble() * 1.2 - 0.1;
                fb.Y = 0.08 + i * 0.19;
                fb.H = 0.24 + _rng.NextDouble() * 0.16;
                fb.Speed = (i % 2 == 0 ? 1.0 : -1.0) * (0.012 + _rng.NextDouble() * 0.012);
                fb.Alpha = 0.16 + _rng.NextDouble() * 0.14;
                _fogBands.Add(fb);
            }

            EnsureRainSnowCounts();
        }

        private void EnsureRainSnowCounts()
        {
            int desiredRain = 0;
            if (_sceneKey == "rain-light") desiredRain = 65;
            else if (_sceneKey == "rain-heavy") desiredRain = 135;
            else if (_sceneKey == "thunderstorm") desiredRain = 165;

            while (_raindrops.Count < desiredRain)
            {
                double rv = _rng.NextDouble();
                int layer = rv < 0.45 ? 0 : (_rng.NextDouble() < 0.7 ? 1 : 2);
                RainP d = new RainP();
                d.X = _rng.NextDouble() * (_width + 120) - 60;
                d.Y = _rng.NextDouble() * (_height + 100) - 100;
                d.Len = 10 + layer * 8 + _rng.NextDouble() * 8;
                d.Speed = 420 + layer * 210 + _rng.NextDouble() * 120;
                d.Layer = layer;
                _raindrops.Add(d);
            }
            if (_raindrops.Count > desiredRain)
            {
                _raindrops.RemoveRange(desiredRain, _raindrops.Count - desiredRain);
            }

            int desiredSnow = (_sceneKey == "snow") ? 92 : 0;
            while (_snowflakes.Count < desiredSnow)
            {
                double sv = _rng.NextDouble();
                int layer = sv < 0.42 ? 0 : (_rng.NextDouble() < 0.75 ? 1 : 2);
                SnowP sf = new SnowP();
                sf.X = _rng.NextDouble() * _width;
                sf.Y = _rng.NextDouble() * _height;
                sf.R = 1.2 + layer * 1.4 + _rng.NextDouble() * 1.3;
                sf.Vy = 22 + layer * 22 + _rng.NextDouble() * 16;
                sf.SwayAmp = 12 + layer * 10 + _rng.NextDouble() * 8;
                sf.SwayFreq = 0.7 + _rng.NextDouble() * 1.1;
                sf.Phase = _rng.NextDouble() * Math.PI * 2.0;
                sf.Alpha = 0.35 + layer * 0.22 + _rng.NextDouble() * 0.14;
                _snowflakes.Add(sf);
            }
            if (_snowflakes.Count > desiredSnow)
            {
                _snowflakes.RemoveRange(desiredSnow, _snowflakes.Count - desiredSnow);
            }
        }

        public void SetLightTheme(bool isLight)
        {
            _isLightUi = isLight;
        }

        public void SetScene(string sceneKey, int localHour, bool instant)
        {
            string nextKey = string.IsNullOrEmpty(sceneKey) ? "clear-day" : sceneKey;
            if (nextKey == _sceneKey && localHour == _localHour && !instant) return;

            _sceneKey = nextKey;
            _localHour = localHour;
            _targetPalette = GetSkyPalette(nextKey, localHour);

            if (instant)
            {
                _fromPalette = (Color[])_targetPalette.Clone();
                _currentPalette = (Color[])_targetPalette.Clone();
                _paletteT = 1.0;
            }
            else
            {
                _fromPalette = (Color[])_currentPalette.Clone();
                _paletteT = 0.0;
            }

            _skyBrushDirty = true;
            _lightningFlash = 0;
            _lightningCloudGlow = 0;
            _lightningBolt = null;
            _flickerQueue.Clear();
            _splashes.Clear();
            EnsureRainSnowCounts();
        }

        public void UpdateCardRects(List<Rect> rects, double heroBottomY)
        {
            _cardRects = rects ?? new List<Rect>();
            _heroBottomY = Math.Max(48.0, heroBottomY);
        }

        public bool IsHighMotionScene()
        {
            return _sceneKey == "rain-light" || _sceneKey == "rain-heavy" ||
                   _sceneKey == "thunderstorm" || _sceneKey == "snow";
        }

        public bool NeedsCardRects()
        {
            return IsHighMotionScene();
        }

        private bool NeedsOverlay()
        {
            return _sceneKey == "clear-day" || _sceneKey == "fog" ||
                   _sceneKey == "rain-light" || _sceneKey == "rain-heavy" ||
                   _sceneKey == "thunderstorm" || _sceneKey == "snow" ||
                   _splashes.Count > 0 || _lightningFlash > 0.01;
        }

        public void Start()
        {
            if (_isRunning) return;
            _isRunning = true;
            _clock.Restart();
            _lastRenderSec = 0.0;
            RenderImmediate();
            CompositionTarget.Rendering += OnCompositionRendering;
        }

        public void Stop()
        {
            if (!_isRunning) return;
            _isRunning = false;
            CompositionTarget.Rendering -= OnCompositionRendering;
            _clock.Stop();
            ClearVisuals();
        }

        public void RenderImmediate()
        {
            RenderBg();
            RenderOverlay();
        }

        private void ClearVisuals()
        {
            using (DrawingContext dc = BgHost.Open()) { }
            using (DrawingContext dc = OverlayHost.Open()) { }
            _overlayWasDrawn = false;
        }

        private void OnCompositionRendering(object sender, EventArgs e)
        {
            if (!_isRunning) return;
            double nowSec = _clock.Elapsed.TotalSeconds;
            bool highFps = IsHighMotionScene() || _paletteT < 1.0;
            double minInterval = highFps ? 0.015 : 0.031;
            if (_lastRenderSec > 0.0 && (nowSec - _lastRenderSec) < minInterval)
            {
                return;
            }

            double dt = _lastRenderSec > 0.0 ? (nowSec - _lastRenderSec) : 0.016;
            _lastRenderSec = nowSec;
            if (dt > 0.05) dt = 0.05;
            if (dt < 0.0) dt = 0.0;

            _time += dt;
            Update(dt);
            RenderBg();
            RenderOverlay();
        }

        private static Color LerpColor(Color a, Color b, double t)
        {
            return Color.FromRgb(
                (byte)Math.Round(a.R + (b.R - a.R) * t),
                (byte)Math.Round(a.G + (b.G - a.G) * t),
                (byte)Math.Round(a.B + (b.B - a.B) * t));
        }

        private void Update(double dt)
        {
            if (_paletteT < 1.0)
            {
                _paletteT = Math.Min(1.0, _paletteT + dt / 0.7);
                double ease = 1.0 - Math.Pow(1.0 - _paletteT, 3.0);
                _currentPalette[0] = LerpColor(_fromPalette[0], _targetPalette[0], ease);
                _currentPalette[1] = LerpColor(_fromPalette[1], _targetPalette[1], ease);
                _currentPalette[2] = LerpColor(_fromPalette[2], _targetPalette[2], ease);
                _skyBrushDirty = true;
            }

            string sk = _sceneKey;
            if (sk == "partly-cloudy-day" || sk == "partly-cloudy-night" ||
                sk == "cloudy" || sk == "rain-light" || sk == "rain-heavy" || sk == "thunderstorm")
            {
                double speedMult = sk == "thunderstorm" ? 1.9 : (sk == "rain-heavy" ? 1.45 : 1.0);
                for (int i = 0; i < _clouds.Count; i++)
                {
                    CloudP c = _clouds[i];
                    c.X += c.Speed * speedMult * dt;
                    if (c.X > 1.38)
                    {
                        c.X = -0.58;
                        c.Y = 0.01 + c.Depth * 0.09 + _rng.NextDouble() * 0.16;
                    }
                    _clouds[i] = c;
                }
            }

            if (sk == "clear-day")
            {
                for (int i = 0; i < _motes.Count; i++)
                {
                    MoteP m = _motes[i];
                    m.X += m.Vx * dt;
                    m.Y += m.Vy * dt;
                    if (m.Y < -0.05) { m.Y = 1.05; m.X = _rng.NextDouble(); }
                    if (m.X < -0.05) m.X = 1.05;
                    if (m.X > 1.05) m.X = -0.05;
                    _motes[i] = m;
                }
            }

            if (sk == "clear-night")
            {
                if (_hasShootingStar)
                {
                    _shootingStar.Age += dt;
                    _shootingStar.X += _shootingStar.Vx * dt;
                    _shootingStar.Y += _shootingStar.Vy * dt;
                    if (_shootingStar.Age >= _shootingStar.Life)
                    {
                        _hasShootingStar = false;
                        _shootingTimer = 4.2 + _rng.NextDouble() * 3.8;
                    }
                }
                else
                {
                    _shootingTimer -= dt;
                    if (_shootingTimer <= 0.0)
                    {
                        _hasShootingStar = true;
                        _shootingStar.X = _width * (0.2 + _rng.NextDouble() * 0.65);
                        _shootingStar.Y = _height * (0.06 + _rng.NextDouble() * 0.24);
                        _shootingStar.Vx = -(240.0 + _rng.NextDouble() * 140.0);
                        _shootingStar.Vy = 120.0 + _rng.NextDouble() * 90.0;
                        _shootingStar.Age = 0.0;
                        _shootingStar.Life = 0.72 + _rng.NextDouble() * 0.35;
                    }
                }
            }
            else
            {
                _hasShootingStar = false;
            }

            if (sk == "fog")
            {
                for (int i = 0; i < _fogBands.Count; i++)
                {
                    FogP fb = _fogBands[i];
                    fb.X += fb.Speed * dt;
                    if (fb.X > 0.45) fb.X = -0.45;
                    if (fb.X < -0.45) fb.X = 0.45;
                    _fogBands[i] = fb;
                }
            }

            if (_raindrops.Count > 0)
            {
                double windSlope = sk == "thunderstorm" ? -0.22 : (sk == "rain-heavy" ? -0.14 : -0.08);
                double hitProb = sk == "rain-light" ? 0.55 : 0.72;
                for (int i = 0; i < _raindrops.Count; i++)
                {
                    RainP d = _raindrops[i];
                    double prevY = d.Y;
                    d.X += d.Speed * windSlope * dt;
                    d.Y += d.Speed * dt;

                    if (d.Layer >= 1 && _cardRects.Count > 0 && _rng.NextDouble() < hitProb)
                    {
                        for (int rIdx = 0; rIdx < _cardRects.Count; rIdx++)
                        {
                            Rect rect = _cardRects[rIdx];
                            if (prevY <= rect.Top && d.Y >= rect.Top &&
                                d.X >= rect.Left + 12 && d.X <= rect.Right - 12)
                            {
                                if (_splashes.Count < 48)
                                {
                                    SpawnSplash(d.X, rect.Top);
                                }
                                d.Y = -20.0 - _rng.NextDouble() * 80.0;
                                d.X = _rng.NextDouble() * (_width + 120.0) - 40.0;
                                break;
                            }
                        }
                    }

                    if (d.Y > _height + 30.0 || d.X < -80.0)
                    {
                        d.Y = -20.0 - _rng.NextDouble() * 140.0;
                        d.X = _rng.NextDouble() * (_width + 160.0) - 20.0;
                    }
                    _raindrops[i] = d;
                }
            }

            for (int i = _splashes.Count - 1; i >= 0; i--)
            {
                SplashP sp = _splashes[i];
                sp.Age += dt;
                if (sp.Age >= sp.Life)
                {
                    _splashes.RemoveAt(i);
                    continue;
                }
                if (!sp.IsRipple)
                {
                    sp.X += sp.Vx * dt;
                    sp.Y += sp.Vy * dt;
                    sp.Vy += 260.0 * dt;
                }
                _splashes[i] = sp;
            }

            if (_snowflakes.Count > 0)
            {
                for (int i = 0; i < _snowflakes.Count; i++)
                {
                    SnowP sf = _snowflakes[i];
                    sf.Y += sf.Vy * dt;
                    sf.X += Math.Sin(_time * sf.SwayFreq + sf.Phase) * sf.SwayAmp * dt;
                    if (sf.Y > _height + 12.0)
                    {
                        sf.Y = -12.0;
                        sf.X = _rng.NextDouble() * _width;
                    }
                    if (sf.X < -12.0) sf.X = _width + 12.0;
                    if (sf.X > _width + 12.0) sf.X = -12.0;
                    _snowflakes[i] = sf;
                }
            }

            if (sk == "thunderstorm")
            {
                _lightningFlash = Math.Max(0.0, _lightningFlash - dt * 3.8);
                _lightningCloudGlow = Math.Max(0.0, _lightningCloudGlow - dt * 2.4);
                if (_lightningBoltLife > 0.0)
                {
                    _lightningBoltLife -= dt;
                    if (_lightningBoltLife <= 0.0) _lightningBolt = null;
                }
                _lightningTimer -= dt;
                if (_lightningTimer <= 0.0)
                {
                    TriggerLightning();
                    _lightningTimer = 3.2 + _rng.NextDouble() * 4.5;
                }
                for (int i = _flickerQueue.Count - 1; i >= 0; i--)
                {
                    FlickerEvent fq = _flickerQueue[i];
                    fq.Delay -= dt;
                    if (fq.Delay <= 0.0)
                    {
                        _lightningFlash = Math.Max(_lightningFlash, fq.Intensity);
                        _lightningCloudGlow = Math.Max(_lightningCloudGlow, fq.Cloud);
                        if (fq.ShowBolt)
                        {
                            _lightningBolt = BuildBolt();
                            _lightningBoltLife = 0.20;
                        }
                        _flickerQueue.RemoveAt(i);
                    }
                    else
                    {
                        _flickerQueue[i] = fq;
                    }
                }
            }
            else
            {
                _lightningFlash = 0.0;
                _lightningCloudGlow = 0.0;
                _lightningBolt = null;
                _flickerQueue.Clear();
            }
        }

        private void SpawnSplash(double x, double y)
        {
            SplashP ripple = new SplashP();
            ripple.IsRipple = true;
            ripple.X = x;
            ripple.Y = y;
            ripple.Life = 0.34;
            ripple.MaxR = 6.0 + _rng.NextDouble() * 6.0;
            _splashes.Add(ripple);

            int count = 2 + (_rng.NextDouble() < 0.4 ? 1 : 0);
            for (int i = 0; i < count; i++)
            {
                SplashP d = new SplashP();
                d.IsRipple = false;
                d.X = x;
                d.Y = y;
                d.Vx = (_rng.NextDouble() - 0.5) * 68.0;
                d.Vy = -(48.0 + _rng.NextDouble() * 58.0);
                d.Life = 0.32 + _rng.NextDouble() * 0.14;
                _splashes.Add(d);
            }
        }

        private void TriggerLightning()
        {
            _lightningCloudGlow = 0.85;
            _lightningFlash = 0.32;
            if (_rng.NextDouble() < 0.72)
            {
                _lightningBolt = BuildBolt();
                _lightningBoltLife = 0.22;
            }
            if (_rng.NextDouble() < 0.65)
            {
                FlickerEvent ev = new FlickerEvent();
                ev.Delay = 0.11 + _rng.NextDouble() * 0.08;
                ev.Intensity = 0.24;
                ev.Cloud = 0.68;
                ev.ShowBolt = true;
                _flickerQueue.Add(ev);
            }
        }

        private LightningBoltData BuildBolt()
        {
            double startX = _width * (0.20 + _rng.NextDouble() * 0.60);
            double startY = _height * 0.04;
            double endY = _height * (0.34 + _rng.NextDouble() * 0.22);
            int segs = 10;
            Point[] main = new Point[segs + 1];
            main[0] = new Point(startX, startY);
            double x = startX;
            List<Point[]> branches = new List<Point[]>();

            for (int i = 1; i <= segs; i++)
            {
                x += (_rng.NextDouble() - 0.5) * 44.0;
                double y = startY + (endY - startY) * ((double)i / segs);
                main[i] = new Point(x, y);

                if (i >= 2 && i <= segs - 2 && _rng.NextDouble() < 0.42)
                {
                    Point[] bp = new Point[4];
                    bp[0] = new Point(x, y);
                    double bx = x;
                    double by = y;
                    double dir = _rng.NextDouble() < 0.5 ? -1.0 : 1.0;
                    for (int b = 1; b <= 3; b++)
                    {
                        bx += dir * (10.0 + _rng.NextDouble() * 20.0);
                        by += 16.0 + _rng.NextDouble() * 18.0;
                        bp[b] = new Point(bx, by);
                    }
                    branches.Add(bp);
                }
            }

            LightningBoltData data = new LightningBoltData();
            data.Main = main;
            data.Branches = branches;
            return data;
        }

        private void RenderBg()
        {
            double w = _width;
            double h = _height;
            string sk = _sceneKey;

            using (DrawingContext dc = BgHost.Open())
            {
                if (_skyBrushDirty || _cachedSkyBrush == null)
                {
                    LinearGradientBrush lg = new LinearGradientBrush();
                    lg.StartPoint = new Point(0.5, 0.0);
                    lg.EndPoint = new Point(0.5, 1.0);
                    lg.GradientStops.Add(new GradientStop(_currentPalette[0], 0.00));
                    lg.GradientStops.Add(new GradientStop(_currentPalette[1], 0.52));
                    lg.GradientStops.Add(new GradientStop(_currentPalette[2], 1.00));
                    lg.Freeze();
                    _cachedSkyBrush = lg;
                    _skyBrushDirty = false;
                }
                dc.DrawRectangle(_cachedSkyBrush, null, new Rect(0, 0, w, h));

                if (sk == "clear-night" || sk == "partly-cloudy-night")
                {
                    DrawStars(dc, w, h, sk == "clear-night" ? 1.0 : 0.55);
                    DrawMoon(dc, w, h, sk == "clear-night" ? 1.0 : 0.72);
                    if (_hasShootingStar) DrawShootingStar(dc);
                }

                if (sk == "clear-day" || sk == "partly-cloudy-day")
                {
                    DrawSunAndRays(dc, w, h, sk == "clear-day" ? 1.0 : 0.58);
                }

                if (sk == "fog")
                {
                    dc.DrawEllipse(_fogTopMistBrush, null, new Point(w * 0.78, h * 0.14), w * 0.65, w * 0.65);
                }

                if (sk == "partly-cloudy-day" || sk == "partly-cloudy-night" ||
                    sk == "cloudy" || sk == "rain-light" || sk == "rain-heavy" || sk == "thunderstorm")
                {
                    DrawClouds(dc, w, h, sk);
                }

                if (sk == "thunderstorm")
                {
                    if (_lightningCloudGlow > 0.01)
                    {
                        dc.PushOpacity(_lightningCloudGlow);
                        dc.DrawEllipse(_lightningCloudBrush, null, new Point(w * 0.45, h * 0.12), w * 0.85, w * 0.85);
                        dc.Pop();
                    }
                    if (_lightningBolt != null)
                    {
                        DrawLightningBolt(dc);
                    }
                }

                if (sk == "fog")
                {
                    DrawFog(dc, w, h, 0.72);
                }
            }
        }

        private void RenderOverlay()
        {
            if (!NeedsOverlay())
            {
                if (_overlayWasDrawn)
                {
                    using (DrawingContext dc = OverlayHost.Open()) { }
                    _overlayWasDrawn = false;
                }
                return;
            }

            double w = _width;
            double h = _height;
            string sk = _sceneKey;

            using (DrawingContext dc = OverlayHost.Open())
            {
                if (sk == "clear-day")
                {
                    DrawMotes(dc, w, h, _isLightUi);
                }
                if (sk == "fog")
                {
                    DrawFog(dc, w, h, _isLightUi ? 0.36 : 0.48);
                }
                if (_raindrops.Count > 0)
                {
                    DrawRain(dc, sk, _isLightUi);
                }
                if (_snowflakes.Count > 0)
                {
                    DrawSnow(dc, _isLightUi);
                }
                if (_lightningFlash > 0.01)
                {
                    double flashAlpha = _lightningFlash * (_isLightUi ? 0.24 : 0.32);
                    dc.DrawRectangle(FreezeSolid(ToByte(flashAlpha), 218, 234, 255), null, new Rect(0, 0, w, h));
                }
                if (_splashes.Count > 0)
                {
                    DrawSplashes(dc, _isLightUi);
                }
                if (_snowflakes.Count > 0)
                {
                    DrawFrostRim(dc, _isLightUi);
                }
            }
            _overlayWasDrawn = true;
        }

        private void DrawSunAndRays(DrawingContext dc, double w, double h, double intensity)
        {
            double sx = w * 0.82;
            double sy = Math.Min(h * 0.21, 134.0);
            bool isGolden = (_localHour >= 5 && _localHour < 8) || (_localHour >= 17 && _localHour < 20);
            SunSpriteSet sprites = isGolden ? _sunGolden : _sunNormal;
            SolidColorBrush flareBrush = isGolden ? _flareGoldenBrush : _flareNormalBrush;

            dc.PushOpacity(intensity);
            double outerR = w * 0.90;
            dc.DrawImage(sprites.OuterGlow, new Rect(sx - outerR, sy - outerR, outerR * 2.0, outerR * 2.0));

            dc.PushTransform(new RotateTransform(_time * 2.0, sx, sy));
            double rayR = w * 1.1;
            dc.DrawImage(sprites.Rays, new Rect(sx - rayR, sy - rayR, rayR * 2.0, rayR * 2.0));
            dc.Pop();

            double[] ft = new double[] { 0.28, 0.44, 0.62, 0.82 };
            double[] fr = new double[] { 22.0, 10.0, 34.0, 15.0 };
            double[] fa = new double[] { 0.08, 0.11, 0.05, 0.07 };
            for (int f = 0; f < 4; f++)
            {
                double fx = sx + (w * 0.12 - sx) * ft[f] + Math.Sin(_time * 0.35 + f) * 4.0;
                double fy = sy + (h * 0.68 - sy) * ft[f];
                dc.PushOpacity(fa[f]);
                dc.DrawEllipse(flareBrush, null, new Point(fx, fy), fr[f], fr[f]);
                dc.Pop();
            }

            dc.DrawImage(sprites.Disc, new Rect(sx - 32.0, sy - 32.0, 64.0, 64.0));
            dc.Pop();
        }

        private void DrawMotes(DrawingContext dc, double w, double h, bool lightUi)
        {
            SolidColorBrush brush = lightUi ? _moteLightBrush : _moteDarkBrush;
            for (int i = 0; i < _motes.Count; i++)
            {
                MoteP m = _motes[i];
                double pulse = 0.65 + 0.35 * Math.Sin(_time * 1.4 + m.Phase);
                double a = m.Alpha * pulse * (lightUi ? 1.05 : 1.0);
                if (lightUi && a > 0.55) a = 0.55;
                dc.PushOpacity(a);
                dc.DrawEllipse(brush, null, new Point(m.X * w, m.Y * h), m.R, m.R);
                dc.Pop();
            }
        }

        private void DrawStars(DrawingContext dc, double w, double h, double alphaMult)
        {
            for (int b = 0; b < 8; b++) _starBuckets[b].Clear();
            for (int i = 0; i < _stars.Count; i++)
            {
                StarP s = _stars[i];
                double tw = 0.35 + 0.65 * (0.5 + 0.5 * Math.Sin(_time * s.Speed + s.Phase));
                int ab = (int)Math.Floor(((tw - 0.35) / 0.65) * 4.0);
                if (ab < 0) ab = 0;
                if (ab > 3) ab = 3;
                _starBuckets[(s.Warm ? 4 : 0) + ab].Add(s);
            }

            if (alphaMult < 0.999) dc.PushOpacity(alphaMult);
            for (int b = 0; b < 8; b++)
            {
                List<StarP> list = _starBuckets[b];
                if (list.Count == 0) continue;
                StreamGeometry sg = new StreamGeometry();
                using (StreamGeometryContext sgc = sg.Open())
                {
                    for (int j = 0; j < list.Count; j++)
                    {
                        StarP st = list[j];
                        double sx = st.X * w;
                        double sy = st.Y * h;
                        double r = st.R;
                        sgc.BeginFigure(new Point(sx - r, sy), true, true);
                        sgc.ArcTo(new Point(sx + r, sy), new Size(r, r), 0, false, SweepDirection.Clockwise, false, false);
                        sgc.ArcTo(new Point(sx - r, sy), new Size(r, r), 0, false, SweepDirection.Clockwise, false, false);
                    }
                }
                sg.Freeze();
                dc.DrawGeometry(_starBrushes[b], null, sg);
            }
            if (alphaMult < 0.999) dc.Pop();
        }

        private void DrawMoon(DrawingContext dc, double w, double h, double alphaMult)
        {
            double mx = w * 0.79;
            double my = Math.Min(h * 0.22, 140.0);
            if (alphaMult < 0.999) dc.PushOpacity(alphaMult);
            dc.DrawImage(_moonGlowSprite, new Rect(mx - 145.0, my - 145.0, 290.0, 290.0));
            dc.DrawImage(_moonSprite, new Rect(mx - 48.0, my - 48.0, 96.0, 96.0));
            if (alphaMult < 0.999) dc.Pop();
        }

        private void DrawShootingStar(DrawingContext dc)
        {
            double p = _shootingStar.Age / _shootingStar.Life;
            double fade = Math.Sin(p * Math.PI);
            Point head = new Point(_shootingStar.X, _shootingStar.Y);
            Point tail = new Point(_shootingStar.X - _shootingStar.Vx * 0.24, _shootingStar.Y - _shootingStar.Vy * 0.24);
            LinearGradientBrush lg = new LinearGradientBrush();
            lg.MappingMode = BrushMappingMode.Absolute;
            lg.StartPoint = head;
            lg.EndPoint = tail;
            lg.GradientStops.Add(new GradientStop(Color.FromArgb(ToByte(0.92 * fade), 255, 255, 255), 0.0));
            lg.GradientStops.Add(new GradientStop(Color.FromArgb(0, 180, 210, 255), 1.0));
            lg.Freeze();
            Pen pen = new Pen(lg, 2.0);
            pen.StartLineCap = PenLineCap.Round;
            pen.EndLineCap = PenLineCap.Round;
            pen.Freeze();
            dc.DrawLine(pen, head, tail);
        }

        private void DrawClouds(DrawingContext dc, double w, double h, string sk)
        {
            ImageSource sprite;
            int maxCount;
            double alphaScale;
            double baseW, baseH;

            if (sk == "partly-cloudy-day") { sprite = _cloudLight; maxCount = 5; alphaScale = 0.85; baseW = 320; baseH = 140; }
            else if (sk == "partly-cloudy-night") { sprite = _cloudDark; maxCount = 5; alphaScale = 0.65; baseW = 340; baseH = 150; }
            else if (sk == "cloudy") { sprite = _cloudSoft; maxCount = 9; alphaScale = 0.95; baseW = 320; baseH = 140; }
            else if (sk == "rain-light") { sprite = _cloudDark; maxCount = 8; alphaScale = 0.82; baseW = 340; baseH = 150; }
            else if (sk == "rain-heavy") { sprite = _cloudDark; maxCount = 9; alphaScale = 1.0; baseW = 340; baseH = 150; }
            else { sprite = _cloudStorm; maxCount = 9; alphaScale = 1.0; baseW = 360; baseH = 160; }

            double wf = w / 400.0;
            for (int i = 0; i < maxCount; i++)
            {
                CloudP c = _clouds[i];
                double cw = baseW * c.Scale * wf;
                double ch = baseH * c.Scale * wf;
                dc.PushOpacity(Math.Min(1.0, c.Alpha * alphaScale));
                dc.DrawImage(sprite, new Rect(c.X * w - cw * 0.2, c.Y * h - ch * 0.2, cw, ch));
                dc.Pop();
            }
        }

        private void DrawFog(DrawingContext dc, double w, double h, double alphaMult)
        {
            for (int i = 0; i < _fogBands.Count; i++)
            {
                FogP fb = _fogBands[i];
                double cy = fb.Y * h;
                double bh = fb.H * h;
                dc.PushOpacity(Math.Min(1.0, fb.Alpha * alphaMult));
                dc.DrawImage(_fogSprite, new Rect(fb.X * w - w * 0.3, cy - bh * 0.5, w * 1.6, bh));
                dc.Pop();
            }
        }

        private void DrawRain(DrawingContext dc, string sk, bool lightUi)
        {
            double slope = sk == "thunderstorm" ? -0.22 : (sk == "rain-heavy" ? -0.14 : -0.08);
            for (int b = 0; b < 6; b++) _rainBuckets[b].Clear();
            for (int i = 0; i < _raindrops.Count; i++)
            {
                RainP d = _raindrops[i];
                int zone = (lightUi && d.Y >= _heroBottomY) ? 1 : 0;
                _rainBuckets[zone * 3 + d.Layer].Add(d);
            }

            for (int b = 0; b < 6; b++)
            {
                List<RainP> list = _rainBuckets[b];
                if (list.Count == 0) continue;
                StreamGeometry sg = new StreamGeometry();
                using (StreamGeometryContext sgc = sg.Open())
                {
                    for (int j = 0; j < list.Count; j++)
                    {
                        RainP rd = list[j];
                        sgc.BeginFigure(new Point(rd.X, rd.Y), false, false);
                        sgc.LineTo(new Point(rd.X + rd.Len * slope, rd.Y + rd.Len), true, false);
                    }
                }
                sg.Freeze();
                dc.DrawGeometry(null, _rainPens[b], sg);
            }
        }

        private void DrawSplashes(DrawingContext dc, bool lightUi)
        {
            Pen rp = lightUi ? _rippleLightPen : _rippleDarkPen;
            Brush db = lightUi ? _dropLightBrush : _dropDarkBrush;
            for (int i = 0; i < _splashes.Count; i++)
            {
                SplashP sp = _splashes[i];
                double t = sp.Age / sp.Life;
                double alpha = 1.0 - t;
                dc.PushOpacity(alpha);
                if (sp.IsRipple)
                {
                    dc.DrawEllipse(null, rp, new Point(sp.X, sp.Y + 1.0), sp.MaxR * t, Math.Max(1.0, 2.3 * t));
                }
                else
                {
                    double r = 1.55 * (1.0 - t * 0.35);
                    dc.DrawEllipse(db, null, new Point(sp.X, sp.Y), r, r);
                }
                dc.Pop();
            }
        }

        private void DrawSnow(DrawingContext dc, bool lightUi)
        {
            for (int i = 0; i < _snowflakes.Count; i++)
            {
                SnowP sf = _snowflakes[i];
                bool belowHero = lightUi && sf.Y >= _heroBottomY;
                ImageSource sprite = belowHero ? _snowSpriteLightCard : _snowSpriteWhite;
                double rad = sf.R * 1.6;
                double alpha = belowHero ? Math.Min(1.0, sf.Alpha * 1.05) : sf.Alpha;
                dc.PushOpacity(alpha);
                dc.DrawImage(sprite, new Rect(sf.X - rad, sf.Y - rad, rad * 2.0, rad * 2.0));
                dc.Pop();
            }
        }

        private void DrawFrostRim(DrawingContext dc, bool lightUi)
        {
            if (_cardRects.Count == 0) return;
            Brush brush = lightUi ? _frostLightBrush : _frostDarkBrush;
            for (int i = 0; i < _cardRects.Count; i++)
            {
                Rect r = _cardRects[i];
                if (r.Top < 46.0 || r.Top > _height - 20.0) continue;
                double rw = Math.Max(0.0, r.Right - r.Left - 24.0);
                if (rw <= 0.0) continue;
                dc.DrawRectangle(brush, null, new Rect(r.Left + 12.0, r.Top - 1.0, rw, 2.5));
            }
        }

        private void DrawLightningBolt(DrawingContext dc)
        {
            LightningBoltData bolt = _lightningBolt;
            if (bolt == null || bolt.Main == null || bolt.Main.Length < 2) return;
            double alpha = Math.Max(0.0, Math.Min(1.0, _lightningBoltLife / 0.16));

            StreamGeometry mainGeo = BuildPolylineGeometry(bolt.Main);
            dc.DrawGeometry(null, FreezePen(Color.FromArgb(ToByte(0.45 * alpha), 130, 182, 255), 10.0), mainGeo);
            dc.DrawGeometry(null, FreezePen(Color.FromArgb(ToByte(0.72 * alpha), 200, 224, 255), 4.5), mainGeo);
            dc.DrawGeometry(null, FreezePen(Color.FromArgb(ToByte(0.96 * alpha), 255, 255, 255), 1.8), mainGeo);

            for (int i = 0; i < bolt.Branches.Count; i++)
            {
                StreamGeometry bg = BuildPolylineGeometry(bolt.Branches[i]);
                dc.DrawGeometry(null, FreezePen(Color.FromArgb(ToByte(0.35 * alpha), 155, 200, 255), 4.5), bg);
                dc.DrawGeometry(null, FreezePen(Color.FromArgb(ToByte(0.82 * alpha), 245, 250, 255), 1.2), bg);
            }
        }

        private static StreamGeometry BuildPolylineGeometry(Point[] pts)
        {
            StreamGeometry sg = new StreamGeometry();
            using (StreamGeometryContext sgc = sg.Open())
            {
                sgc.BeginFigure(pts[0], false, false);
                for (int i = 1; i < pts.Length; i++)
                {
                    sgc.LineTo(pts[i], true, false);
                }
            }
            sg.Freeze();
            return sg;
        }
    }
}
