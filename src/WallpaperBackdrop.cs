using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Forms;
using System.Windows.Interop;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

namespace TaskbarWeather
{
    public static class WallpaperBackdrop
    {
        [DllImport("gdi32.dll")]
        private static extern bool DeleteObject(IntPtr hObject);

        private static readonly object SyncLock = new object();
        private static string _cachedPath;
        private static DateTime _cachedWriteUtc = DateTime.MinValue;
        private static long _cachedLength = -1;
        private static Bitmap _cachedBitmap;

        public static void InvalidateCache()
        {
            lock (SyncLock)
            {
                if (_cachedBitmap != null)
                {
                    _cachedBitmap.Dispose();
                    _cachedBitmap = null;
                }
                _cachedPath = null;
                _cachedWriteUtc = DateTime.MinValue;
                _cachedLength = -1;
            }
        }

        private static string ResolveWallpaperPath(out int style, out bool tile)
        {
            style = 10; // Fill (default on Win10/11)
            tile = false;
            string regPath = null;

            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(@"Control Panel\Desktop", false))
                {
                    if (key != null)
                    {
                        regPath = key.GetValue("WallPaper") as string;
                        object stObj = key.GetValue("WallpaperStyle");
                        if (stObj != null)
                        {
                            int parsed;
                            if (int.TryParse(stObj.ToString(), out parsed)) style = parsed;
                        }
                        object tlObj = key.GetValue("TileWallpaper");
                        if (tlObj != null)
                        {
                            tile = (tlObj.ToString().Trim() == "1");
                        }
                    }
                }
            }
            catch
            {
                // Keep defaults
            }

            try
            {
                string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
                if (!string.IsNullOrEmpty(appData))
                {
                    string transcoded = Path.Combine(appData, @"Microsoft\Windows\Themes\TranscodedWallpaper");
                    if (File.Exists(transcoded))
                    {
                        FileInfo fi = new FileInfo(transcoded);
                        if (fi.Length > 256) return transcoded;
                    }
                }
            }
            catch
            {
                // Fall back to registry path
            }

            if (!string.IsNullOrEmpty(regPath) && File.Exists(regPath))
            {
                return regPath;
            }
            return null;
        }

        private static Bitmap GetCachedSource(out int style, out bool tile)
        {
            lock (SyncLock)
            {
                string path = ResolveWallpaperPath(out style, out tile);
                if (string.IsNullOrEmpty(path))
                {
                    if (_cachedBitmap != null)
                    {
                        _cachedBitmap.Dispose();
                        _cachedBitmap = null;
                    }
                    _cachedPath = null;
                    return null;
                }

                try
                {
                    FileInfo fi = new FileInfo(path);
                    if (_cachedBitmap != null &&
                        string.Equals(_cachedPath, path, StringComparison.OrdinalIgnoreCase) &&
                        _cachedWriteUtc == fi.LastWriteTimeUtc &&
                        _cachedLength == fi.Length)
                    {
                        return _cachedBitmap;
                    }

                    byte[] bytes = File.ReadAllBytes(path);
                    Bitmap detached = null;
                    using (MemoryStream ms = new MemoryStream(bytes))
                    using (Image decoded = Image.FromStream(ms, false, false))
                    {
                        int w = decoded.Width;
                        int h = decoded.Height;
                        if (w <= 0 || h <= 0) return null;
                        // Cap extremely large source wallpapers in memory to keep RAM low
                        const int maxDim = 2560;
                        if (w > maxDim || h > maxDim)
                        {
                            double scale = Math.Min((double)maxDim / w, (double)maxDim / h);
                            w = Math.Max(1, (int)Math.Round(w * scale));
                            h = Math.Max(1, (int)Math.Round(h * scale));
                        }
                        detached = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
                        using (Graphics g = Graphics.FromImage(detached))
                        {
                            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                            g.DrawImage(decoded, new Rectangle(0, 0, w, h));
                        }
                    }

                    if (_cachedBitmap != null) _cachedBitmap.Dispose();
                    _cachedBitmap = detached;
                    _cachedPath = path;
                    _cachedWriteUtc = fi.LastWriteTimeUtc;
                    _cachedLength = fi.Length;
                    return _cachedBitmap;
                }
                catch
                {
                    return null;
                }
            }
        }

        public static BitmapSource CropForRect(Rectangle screenRect)
        {
            const int bleed = 12;
            if (screenRect.Width <= 0 || screenRect.Height <= 0) return null;

            lock (SyncLock)
            {
                int style;
                bool tile;
                Bitmap src = GetCachedSource(out style, out tile);
                if (src == null) return null;

                try
                {
                    System.Drawing.Point center = new System.Drawing.Point(screenRect.Left + screenRect.Width / 2, screenRect.Top + screenRect.Height / 2);
                    Screen scr = Screen.FromPoint(center);
                    Rectangle targetBounds = (style == 22) ? SystemInformation.VirtualScreen : scr.Bounds;
                    if (targetBounds.Width <= 0 || targetBounds.Height <= 0) return null;

                    Rectangle cropScreen = Rectangle.Inflate(screenRect, bleed, bleed);
                    int outW = Math.Max(16, Math.Min(960, cropScreen.Width));
                    int outH = Math.Max(16, Math.Min(960, cropScreen.Height));

                    using (Bitmap outBmp = new Bitmap(outW, outH, PixelFormat.Format32bppPArgb))
                    using (Graphics g = Graphics.FromImage(outBmp))
                    {
                        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                        g.Clear(Color.FromArgb(255, 22, 26, 36));

                        // Transform drawing coordinates so targetBounds maps directly onto outBmp
                        float scaleX = (float)outW / (float)cropScreen.Width;
                        float scaleY = (float)outH / (float)cropScreen.Height;
                        g.ScaleTransform(scaleX, scaleY);
                        g.TranslateTransform(-cropScreen.Left, -cropScreen.Top);

                        if (tile)
                        {
                            using (TextureBrush tb = new TextureBrush(src, WrapMode.Tile))
                            {
                                g.FillRectangle(tb, cropScreen);
                            }
                        }
                        else if (style == 2) // Stretch
                        {
                            g.DrawImage(src, targetBounds);
                        }
                        else if (style == 6) // Fit
                        {
                            double ratio = Math.Min((double)targetBounds.Width / src.Width, (double)targetBounds.Height / src.Height);
                            int dw = (int)Math.Round(src.Width * ratio);
                            int dh = (int)Math.Round(src.Height * ratio);
                            int dx = targetBounds.Left + (targetBounds.Width - dw) / 2;
                            int dy = targetBounds.Top + (targetBounds.Height - dh) / 2;
                            g.DrawImage(src, new Rectangle(dx, dy, dw, dh));
                        }
                        else if (style == 0) // Center
                        {
                            int dx = targetBounds.Left + (targetBounds.Width - src.Width) / 2;
                            int dy = targetBounds.Top + (targetBounds.Height - src.Height) / 2;
                            g.DrawImage(src, new Rectangle(dx, dy, src.Width, src.Height));
                        }
                        else // Fill (10) or Span (22)
                        {
                            double ratio = Math.Max((double)targetBounds.Width / src.Width, (double)targetBounds.Height / src.Height);
                            int dw = (int)Math.Round(src.Width * ratio);
                            int dh = (int)Math.Round(src.Height * ratio);
                            int dx = targetBounds.Left + (targetBounds.Width - dw) / 2;
                            int dy = targetBounds.Top + (targetBounds.Height - dh) / 2;
                            g.DrawImage(src, new Rectangle(dx, dy, dw, dh));
                        }

                        return BitmapToFrozenSource(outBmp);
                    }
                }
                catch
                {
                    return null;
                }
            }
        }

        public static BitmapSource RenderSampleWallpaperRegion(int width, int height, bool isLight)
        {
            if (width <= 0 || height <= 0) return null;

            lock (SyncLock)
            {
                int style;
                bool tile;
                Bitmap src = GetCachedSource(out style, out tile);
                if (src != null)
                {
                    try
                    {
                        using (Bitmap outBmp = new Bitmap(width, height, PixelFormat.Format32bppPArgb))
                        using (Graphics g = Graphics.FromImage(outBmp))
                        {
                            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                            double ratio = Math.Max((double)width / src.Width, (double)height / src.Height);
                            int dw = (int)Math.Round(src.Width * ratio);
                            int dh = (int)Math.Round(src.Height * ratio);
                            int dx = (width - dw) / 2;
                            int dy = (height - dh) / 2;
                            g.DrawImage(src, new Rectangle(dx, dy, dw, dh));
                            return BitmapToFrozenSource(outBmp);
                        }
                    }
                    catch
                    {
                        // Fall through to scenic gradient
                    }
                }
            }

            // Scenic macOS-inspired fallback gradient when no wallpaper file is available
            using (Bitmap bmp = new Bitmap(width, height, PixelFormat.Format32bppPArgb))
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                Color c1 = isLight ? Color.FromArgb(255, 162, 206, 250) : Color.FromArgb(255, 22, 34, 68);
                Color c2 = isLight ? Color.FromArgb(255, 224, 198, 245) : Color.FromArgb(255, 52, 32, 86);
                using (LinearGradientBrush bg = new LinearGradientBrush(new System.Drawing.Point(0, 0), new System.Drawing.Point(width, height), c1, c2))
                {
                    g.FillRectangle(bg, 0, 0, width, height);
                }
                using (GraphicsPath orb1 = new GraphicsPath())
                {
                    orb1.AddEllipse((int)(width * 0.10), (int)(height * 0.08), (int)(width * 0.55), (int)(height * 0.72));
                    using (PathGradientBrush pgb = new PathGradientBrush(orb1))
                    {
                        pgb.CenterColor = isLight ? Color.FromArgb(140, 255, 232, 196) : Color.FromArgb(120, 56, 189, 248);
                        pgb.SurroundColors = new Color[] { Color.FromArgb(0, 0, 0, 0) };
                        g.FillPath(pgb, orb1);
                    }
                }
                using (GraphicsPath orb2 = new GraphicsPath())
                {
                    orb2.AddEllipse((int)(width * 0.45), (int)(height * 0.25), (int)(width * 0.58), (int)(height * 0.75));
                    using (PathGradientBrush pgb = new PathGradientBrush(orb2))
                    {
                        pgb.CenterColor = isLight ? Color.FromArgb(140, 255, 178, 214) : Color.FromArgb(130, 192, 108, 252);
                        pgb.SurroundColors = new Color[] { Color.FromArgb(0, 0, 0, 0) };
                        g.FillPath(pgb, orb2);
                    }
                }
                return BitmapToFrozenSource(bmp);
            }
        }

        private static BitmapSource BitmapToFrozenSource(Bitmap bmp)
        {
            IntPtr hBmp = bmp.GetHbitmap();
            try
            {
                BitmapSource src = Imaging.CreateBitmapSourceFromHBitmap(
                    hBmp,
                    IntPtr.Zero,
                    Int32Rect.Empty,
                    BitmapSizeOptions.FromEmptyOptions());
                src.Freeze();
                return src;
            }
            finally
            {
                DeleteObject(hBmp);
            }
        }
    }
}
