using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;

namespace TaskbarWeather
{
    public class TrayIconHandle : IDisposable
    {
        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool DestroyIcon(IntPtr hIcon);

        public Icon Icon { get; private set; }
        private IntPtr _hIcon;
        private bool _disposed;

        public TrayIconHandle(IntPtr hIcon)
        {
            _hIcon = hIcon;
            Icon = Icon.FromHandle(hIcon);
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            if (Icon != null)
            {
                Icon.Dispose();
                Icon = null;
            }
            if (_hIcon != IntPtr.Zero)
            {
                DestroyIcon(_hIcon);
                _hIcon = IntPtr.Zero;
            }
        }
    }

    public static class TrayIconRenderer
    {
        [DllImport("user32.dll")]
        private static extern int GetSystemMetrics(int nIndex);

        private const int SM_CXSMICON = 49;

        public static TrayIconHandle RenderTrayIcon(WeatherPayload weather, bool useFahrenheit, string style)
        {
            return RenderTrayIcon(weather, useFahrenheit, style, ConfigManager.IsTaskbarLightTheme());
        }

        public static TrayIconHandle RenderTrayIcon(WeatherPayload weather, bool useFahrenheit, string style, bool isLightTaskbar)
        {
            int size = 32;
            try
            {
                int metric = GetSystemMetrics(SM_CXSMICON);
                if (metric > 0)
                {
                    size = Math.Max(32, Math.Min(48, metric));
                }
            }
            catch
            {
                size = 32;
            }

            using (Bitmap bmp = new Bitmap(size, size, System.Drawing.Imaging.PixelFormat.Format32bppArgb))
            {
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                    g.Clear(Color.Transparent);

                    string sceneKey = (weather != null && weather.Current != null) ? weather.Current.SceneKey : "cloudy";
                    bool hasTemp = (weather != null && weather.Current != null);
                    int tempVal = hasTemp
                        ? (int)Math.Round(TempHelper.ToDisplay(weather.Current.Temperature, useFahrenheit), MidpointRounding.AwayFromZero)
                        : 0;

                    if (style == "icon" && hasTemp)
                    {
                        DrawWeatherGlyph(g, size, sceneKey);
                    }
                    else
                    {
                        DrawComboTempIcon(g, size, sceneKey, hasTemp, tempVal, isLightTaskbar);
                    }
                }

                IntPtr hIcon = bmp.GetHicon();
                return new TrayIconHandle(hIcon);
            }
        }

        private static void DrawComboTempIcon(Graphics g, int size, string sceneKey, bool hasTemp, int tempVal, bool isLight)
        {
            // Full-bleed vivid weather graphic filling ~90-96% of the icon canvas
            DrawFullWeatherGraphic(g, size, sceneKey, isLight);

            string text;
            if (!hasTemp)
            {
                text = "--";
            }
            else if (Math.Abs(tempVal) >= 100 || tempVal <= -10)
            {
                text = tempVal.ToString();
            }
            else
            {
                text = tempVal.ToString() + "°";
            }

            float emSize;
            if (text.Length <= 2) emSize = size * 0.56f;
            else if (text.Length == 3) emSize = size * 0.49f;
            else emSize = size * 0.40f;

            Color haloColor = isLight
                ? Color.FromArgb(240, 255, 255, 255)
                : Color.FromArgb(230, 12, 18, 30);
            Color fillColor = isLight
                ? Color.FromArgb(255, 15, 23, 42)
                : Color.FromArgb(255, 255, 255, 255);

            using (GraphicsPath textPath = new GraphicsPath())
            using (FontFamily ff = new FontFamily("Segoe UI"))
            using (StringFormat sf = StringFormat.GenericTypographic)
            {
                textPath.AddString(text, ff, (int)FontStyle.Bold, emSize, new PointF(0f, 0f), sf);
                RectangleF tb = textPath.GetBounds();
                if (tb.Width > 0.1f && tb.Height > 0.1f)
                {
                    float maxW = size * 0.88f;
                    float sx = (tb.Width > maxW) ? (maxW / tb.Width) : 1.0f;
                    float cx = tb.Left + tb.Width * 0.5f;
                    float cy = tb.Top + tb.Height * 0.5f;
                    using (Matrix m = new Matrix())
                    {
                        m.Translate(size * 0.5f, size * 0.5f);
                        if (sx < 1.0f)
                        {
                            m.Scale(sx, 1.0f);
                        }
                        m.Translate(-cx, -cy);
                        textPath.Transform(m);
                    }
                }

                float strokeW = Math.Max(2.6f, size * 0.13f);
                using (Pen haloPen = new Pen(haloColor, strokeW))
                {
                    haloPen.LineJoin = LineJoin.Round;
                    haloPen.StartCap = LineCap.Round;
                    haloPen.EndCap = LineCap.Round;
                    g.DrawPath(haloPen, textPath);
                }
                using (SolidBrush fillBrush = new SolidBrush(fillColor))
                {
                    g.FillPath(fillBrush, textPath);
                }
            }
        }

        private static void DrawFullWeatherGraphic(Graphics g, int size, string sceneKey, bool isLight)
        {
            float s = size;
            float cx = s * 0.5f;
            float cy = s * 0.5f;

            if (sceneKey == "clear-day")
            {
                using (Pen rayPen = new Pen(
                    isLight ? Color.FromArgb(255, 240, 152, 0) : Color.FromArgb(255, 255, 208, 60),
                    Math.Max(2.0f, s * 0.075f)))
                {
                    rayPen.StartCap = LineCap.Round;
                    rayPen.EndCap = LineCap.Round;
                    for (int i = 0; i < 8; i++)
                    {
                        double a = i * Math.PI / 4.0;
                        g.DrawLine(rayPen,
                            cx + (float)Math.Cos(a) * s * 0.31f,
                            cy + (float)Math.Sin(a) * s * 0.31f,
                            cx + (float)Math.Cos(a) * s * 0.45f,
                            cy + (float)Math.Sin(a) * s * 0.45f);
                    }
                }
                using (LinearGradientBrush sunBrush = new LinearGradientBrush(
                    new PointF(0f, s * 0.16f), new PointF(s, s * 0.84f),
                    Color.FromArgb(255, 255, 232, 92),
                    Color.FromArgb(255, 255, 158, 18)))
                {
                    g.FillEllipse(sunBrush, s * 0.22f, s * 0.22f, s * 0.56f, s * 0.56f);
                }
            }
            else if (sceneKey == "clear-night")
            {
                Color mTop = isLight ? Color.FromArgb(255, 76, 108, 208) : Color.FromArgb(255, 255, 250, 224);
                Color mBot = isLight ? Color.FromArgb(255, 44, 68, 158) : Color.FromArgb(255, 192, 214, 255);
                using (GraphicsPath moonPath = new GraphicsPath())
                {
                    moonPath.AddEllipse(s * 0.07f, s * 0.07f, s * 0.82f, s * 0.82f);
                    using (GraphicsPath cut = new GraphicsPath())
                    {
                        cut.AddEllipse(s * 0.30f, -s * 0.04f, s * 0.72f, s * 0.72f);
                        using (Region reg = new Region(moonPath))
                        {
                            reg.Exclude(cut);
                            using (LinearGradientBrush mb = new LinearGradientBrush(
                                new PointF(0f, 0f), new PointF(s, s), mTop, mBot))
                            {
                                g.FillRegion(mb, reg);
                            }
                        }
                    }
                }
                using (SolidBrush star = new SolidBrush(isLight ? Color.FromArgb(255, 238, 168, 16) : Color.FromArgb(255, 255, 236, 148)))
                {
                    float sd = s * 0.16f;
                    g.FillEllipse(star, s * 0.71f, s * 0.11f, sd, sd);
                }
            }
            else if (sceneKey == "partly-cloudy-day")
            {
                using (SolidBrush sun = new SolidBrush(Color.FromArgb(255, 255, 190, 24)))
                {
                    g.FillEllipse(sun, s * 0.42f, s * 0.05f, s * 0.51f, s * 0.51f);
                }
                Color cTop = isLight ? Color.FromArgb(255, 156, 174, 198) : Color.FromArgb(255, 250, 252, 255);
                Color cBot = isLight ? Color.FromArgb(255, 102, 124, 152) : Color.FromArgb(255, 186, 206, 228);
                DrawCloudShape(g, s * 0.03f, s * 0.30f, s * 0.90f, s * 0.56f, cTop, cBot);
            }
            else if (sceneKey == "partly-cloudy-night")
            {
                Color mc = isLight ? Color.FromArgb(255, 62, 92, 182) : Color.FromArgb(255, 232, 240, 255);
                using (GraphicsPath moonPath = new GraphicsPath())
                {
                    moonPath.AddEllipse(s * 0.42f, s * 0.04f, s * 0.48f, s * 0.48f);
                    using (GraphicsPath cut = new GraphicsPath())
                    {
                        cut.AddEllipse(s * 0.58f, -s * 0.04f, s * 0.42f, s * 0.42f);
                        using (Region reg = new Region(moonPath))
                        {
                            reg.Exclude(cut);
                            using (SolidBrush mb = new SolidBrush(mc))
                            {
                                g.FillRegion(mb, reg);
                            }
                        }
                    }
                }
                Color cTop = isLight ? Color.FromArgb(255, 138, 156, 182) : Color.FromArgb(255, 224, 236, 248);
                Color cBot = isLight ? Color.FromArgb(255, 86, 106, 136) : Color.FromArgb(255, 148, 168, 194);
                DrawCloudShape(g, s * 0.03f, s * 0.32f, s * 0.90f, s * 0.54f, cTop, cBot);
            }
            else if (sceneKey == "fog")
            {
                Color cTop = isLight ? Color.FromArgb(255, 136, 152, 174) : Color.FromArgb(255, 230, 240, 250);
                Color cBot = isLight ? Color.FromArgb(255, 88, 106, 130) : Color.FromArgb(255, 158, 176, 196);
                DrawCloudShape(g, s * 0.04f, s * 0.09f, s * 0.92f, s * 0.54f, cTop, cBot);
                using (Pen fp = new Pen(
                    isLight ? Color.FromArgb(255, 92, 110, 134) : Color.FromArgb(255, 200, 214, 232),
                    Math.Max(2.0f, s * 0.075f)))
                {
                    fp.StartCap = LineCap.Round;
                    fp.EndCap = LineCap.Round;
                    g.DrawLine(fp, s * 0.08f, s * 0.72f, s * 0.92f, s * 0.72f);
                    g.DrawLine(fp, s * 0.18f, s * 0.87f, s * 0.82f, s * 0.87f);
                }
            }
            else if (sceneKey == "rain-light" || sceneKey == "rain-heavy")
            {
                Color cTop = isLight ? Color.FromArgb(255, 116, 140, 172) : Color.FromArgb(255, 224, 236, 248);
                Color cBot = isLight ? Color.FromArgb(255, 68, 92, 126) : Color.FromArgb(255, 140, 166, 196);
                DrawCloudShape(g, s * 0.04f, s * 0.07f, s * 0.92f, s * 0.56f, cTop, cBot);
                Color dropCol = isLight ? Color.FromArgb(255, 0, 120, 212) : Color.FromArgb(255, 96, 205, 255);
                using (Pen dp = new Pen(dropCol, Math.Max(2.2f, s * 0.08f)))
                {
                    dp.StartCap = LineCap.Round;
                    dp.EndCap = LineCap.Round;
                    g.DrawLine(dp, s * 0.27f, s * 0.69f, s * 0.19f, s * 0.90f);
                    g.DrawLine(dp, s * 0.52f, s * 0.69f, s * 0.44f, s * 0.92f);
                    g.DrawLine(dp, s * 0.77f, s * 0.69f, s * 0.69f, s * 0.90f);
                }
            }
            else if (sceneKey == "thunderstorm")
            {
                Color cTop = isLight ? Color.FromArgb(255, 96, 108, 142) : Color.FromArgb(255, 184, 198, 226);
                Color cBot = isLight ? Color.FromArgb(255, 52, 60, 92) : Color.FromArgb(255, 98, 110, 146);
                DrawCloudShape(g, s * 0.04f, s * 0.06f, s * 0.92f, s * 0.54f, cTop, cBot);
                PointF[] bolt = new PointF[]
                {
                    new PointF(s * 0.56f, s * 0.48f),
                    new PointF(s * 0.30f, s * 0.73f),
                    new PointF(s * 0.50f, s * 0.73f),
                    new PointF(s * 0.39f, s * 0.96f),
                    new PointF(s * 0.73f, s * 0.64f),
                    new PointF(s * 0.53f, s * 0.64f)
                };
                using (SolidBrush b = new SolidBrush(Color.FromArgb(255, 255, 206, 24)))
                {
                    g.FillPolygon(b, bolt);
                }
            }
            else if (sceneKey == "snow")
            {
                Color cTop = isLight ? Color.FromArgb(255, 152, 174, 200) : Color.FromArgb(255, 246, 250, 255);
                Color cBot = isLight ? Color.FromArgb(255, 100, 124, 156) : Color.FromArgb(255, 184, 208, 232);
                DrawCloudShape(g, s * 0.04f, s * 0.08f, s * 0.92f, s * 0.54f, cTop, cBot);
                Color dotCol = isLight ? Color.FromArgb(255, 30, 136, 229) : Color.FromArgb(255, 222, 242, 255);
                using (SolidBrush flake = new SolidBrush(dotCol))
                {
                    float d = s * 0.16f;
                    g.FillEllipse(flake, s * 0.18f, s * 0.69f, d, d);
                    g.FillEllipse(flake, s * 0.42f, s * 0.78f, d, d);
                    g.FillEllipse(flake, s * 0.66f, s * 0.69f, d, d);
                }
            }
            else
            {
                Color cTop = isLight ? Color.FromArgb(255, 148, 166, 190) : Color.FromArgb(255, 244, 248, 254);
                Color cBot = isLight ? Color.FromArgb(255, 92, 110, 138) : Color.FromArgb(255, 164, 182, 204);
                DrawCloudShape(g, s * 0.03f, s * 0.20f, s * 0.94f, s * 0.62f, cTop, cBot);
            }
        }

        private static void DrawWeatherGlyph(Graphics g, int size, string sceneKey)
        {
            float s = size;
            if (sceneKey == "clear-day")
            {
                using (SolidBrush glow = new SolidBrush(Color.FromArgb(90, 255, 204, 51)))
                {
                    g.FillEllipse(glow, s * 0.12f, s * 0.12f, s * 0.76f, s * 0.76f);
                }
                using (LinearGradientBrush sunBrush = new LinearGradientBrush(
                    new PointF(0, s * 0.2f), new PointF(s, s * 0.8f),
                    Color.FromArgb(255, 255, 232, 102), Color.FromArgb(255, 255, 160, 20)))
                {
                    g.FillEllipse(sunBrush, s * 0.25f, s * 0.25f, s * 0.50f, s * 0.50f);
                }
                using (Pen rayPen = new Pen(Color.FromArgb(255, 255, 210, 70), Math.Max(2f, s * 0.065f)))
                {
                    rayPen.StartCap = LineCap.Round;
                    rayPen.EndCap = LineCap.Round;
                    float cx = s * 0.5f;
                    float cy = s * 0.5f;
                    for (int i = 0; i < 8; i++)
                    {
                        double angle = i * Math.PI / 4.0;
                        float x1 = cx + (float)Math.Cos(angle) * s * 0.33f;
                        float y1 = cy + (float)Math.Sin(angle) * s * 0.33f;
                        float x2 = cx + (float)Math.Cos(angle) * s * 0.44f;
                        float y2 = cy + (float)Math.Sin(angle) * s * 0.44f;
                        g.DrawLine(rayPen, x1, y1, x2, y2);
                    }
                }
            }
            else if (sceneKey == "clear-night")
            {
                using (GraphicsPath moonPath = new GraphicsPath())
                {
                    moonPath.AddEllipse(s * 0.20f, s * 0.16f, s * 0.62f, s * 0.62f);
                    using (GraphicsPath cut = new GraphicsPath())
                    {
                        cut.AddEllipse(s * 0.38f, s * 0.08f, s * 0.56f, s * 0.56f);
                        using (Region region = new Region(moonPath))
                        {
                            region.Exclude(cut);
                            using (SolidBrush moonGlow = new SolidBrush(Color.FromArgb(75, 180, 210, 255)))
                            {
                                g.FillEllipse(moonGlow, s * 0.14f, s * 0.12f, s * 0.72f, s * 0.72f);
                            }
                            using (LinearGradientBrush mb = new LinearGradientBrush(
                                new PointF(0, 0), new PointF(s, s),
                                Color.FromArgb(255, 255, 250, 220), Color.FromArgb(255, 190, 215, 255)))
                            {
                                g.FillRegion(mb, region);
                            }
                        }
                    }
                }
                using (SolidBrush star = new SolidBrush(Color.FromArgb(255, 255, 244, 175)))
                {
                    g.FillEllipse(star, s * 0.68f, s * 0.18f, s * 0.14f, s * 0.14f);
                }
            }
            else if (sceneKey == "partly-cloudy-day")
            {
                using (SolidBrush sun = new SolidBrush(Color.FromArgb(255, 255, 200, 50)))
                {
                    g.FillEllipse(sun, s * 0.42f, s * 0.12f, s * 0.42f, s * 0.42f);
                }
                DrawCloudShape(g, s * 0.10f, s * 0.34f, s * 0.78f, s * 0.48f, Color.White, Color.FromArgb(255, 208, 222, 238));
            }
            else if (sceneKey == "rain-light" || sceneKey == "rain-heavy")
            {
                DrawCloudShape(g, s * 0.10f, s * 0.14f, s * 0.80f, s * 0.48f,
                    Color.FromArgb(255, 228, 236, 246), Color.FromArgb(255, 130, 152, 180));
                using (Pen drop = new Pen(Color.FromArgb(255, 78, 196, 255), Math.Max(2f, s * 0.08f)))
                {
                    drop.StartCap = LineCap.Round;
                    drop.EndCap = LineCap.Round;
                    g.DrawLine(drop, s * 0.30f, s * 0.68f, s * 0.24f, s * 0.86f);
                    g.DrawLine(drop, s * 0.52f, s * 0.68f, s * 0.46f, s * 0.88f);
                    g.DrawLine(drop, s * 0.74f, s * 0.68f, s * 0.68f, s * 0.86f);
                }
            }
            else if (sceneKey == "thunderstorm")
            {
                DrawCloudShape(g, s * 0.10f, s * 0.12f, s * 0.80f, s * 0.46f,
                    Color.FromArgb(255, 165, 178, 202), Color.FromArgb(255, 78, 88, 118));
                PointF[] bolt = new PointF[]
                {
                    new PointF(s * 0.54f, s * 0.52f),
                    new PointF(s * 0.34f, s * 0.74f),
                    new PointF(s * 0.52f, s * 0.74f),
                    new PointF(s * 0.42f, s * 0.94f),
                    new PointF(s * 0.70f, s * 0.66f),
                    new PointF(s * 0.52f, s * 0.66f)
                };
                using (SolidBrush b = new SolidBrush(Color.FromArgb(255, 255, 224, 70)))
                {
                    g.FillPolygon(b, bolt);
                }
            }
            else if (sceneKey == "snow")
            {
                DrawCloudShape(g, s * 0.10f, s * 0.14f, s * 0.80f, s * 0.46f,
                    Color.White, Color.FromArgb(255, 198, 220, 240));
                using (SolidBrush flake = new SolidBrush(Color.FromArgb(255, 226, 244, 255)))
                {
                    float d = s * 0.14f;
                    g.FillEllipse(flake, s * 0.24f, s * 0.68f, d, d);
                    g.FillEllipse(flake, s * 0.46f, s * 0.76f, d, d);
                    g.FillEllipse(flake, s * 0.66f, s * 0.66f, d, d);
                }
            }
            else
            {
                DrawCloudShape(g, s * 0.08f, s * 0.26f, s * 0.84f, s * 0.52f,
                    Color.FromArgb(255, 240, 246, 252), Color.FromArgb(255, 166, 182, 202));
            }
        }

        private static void DrawCloudShape(Graphics g, float x, float y, float w, float h, Color topColor, Color botColor)
        {
            using (GraphicsPath path = new GraphicsPath(FillMode.Winding))
            {
                path.AddEllipse(x, y + h * 0.34f, w * 0.46f, h * 0.62f);
                path.AddEllipse(x + w * 0.22f, y, w * 0.50f, h * 0.80f);
                path.AddEllipse(x + w * 0.54f, y + h * 0.30f, w * 0.46f, h * 0.66f);
                path.AddRectangle(new RectangleF(x + w * 0.20f, y + h * 0.56f, w * 0.58f, h * 0.40f));

                using (LinearGradientBrush brush = new LinearGradientBrush(
                    new RectangleF(x, y, w, h), topColor, botColor, LinearGradientMode.Vertical))
                {
                    g.FillPath(brush, path);
                }
            }
        }
    }
}
