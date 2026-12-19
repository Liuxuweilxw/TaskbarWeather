using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace TaskbarWeather
{
    public class TaskbarWidgetForm : Form
    {
        [StructLayout(LayoutKind.Sequential)]
        private struct RECT
        {
            public int Left, Top, Right, Bottom;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct PAINTSTRUCT
        {
            public IntPtr hdc;
            public bool fErase;
            public RECT rcPaint;
            public bool fRestore;
            public bool fIncUpdate;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 32)]
            public byte[] rgbReserved;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct BITMAPINFOHEADER
        {
            public uint biSize;
            public int biWidth;
            public int biHeight;
            public ushort biPlanes;
            public ushort biBitCount;
            public uint biCompression;
            public uint biSizeImage;
            public int biXPelsPerMeter;
            public int biYPelsPerMeter;
            public uint biClrUsed;
            public uint biClrImportant;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct BITMAPINFO
        {
            public BITMAPINFOHEADER bmiHeader;
            public uint bmiColors;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct ACCENT_POLICY
        {
            public int AccentState;
            public int AccentFlags;
            public int GradientColor;
            public int AnimationId;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct WINDOWCOMPOSITIONATTRIBDATA
        {
            public int Attribute;
            public IntPtr Data;
            public int SizeOfData;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct TRACKMOUSEEVENT
        {
            public int cbSize;
            public uint dwFlags;
            public IntPtr hwndTrack;
            public uint dwHoverTime;
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr FindWindow(string lpClassName, string lpWindowName);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr FindWindowEx(IntPtr hwndParent, IntPtr hwndChildAfter, string lpszClass, string lpszWindow);

        [DllImport("user32.dll")]
        private static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

        [DllImport("user32.dll")]
        private static extern bool IsWindowVisible(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

        [DllImport("user32.dll")]
        private static extern bool InvalidateRect(IntPtr hWnd, IntPtr lpRect, bool bErase);

        [DllImport("user32.dll")]
        private static extern IntPtr BeginPaint(IntPtr hWnd, out PAINTSTRUCT lpPaint);

        [DllImport("user32.dll")]
        private static extern bool EndPaint(IntPtr hWnd, ref PAINTSTRUCT lpPaint);

        [DllImport("user32.dll")]
        private static extern uint GetDpiForWindow(IntPtr hwnd);

        [DllImport("user32.dll")]
        private static extern int SetWindowCompositionAttribute(IntPtr hwnd, ref WINDOWCOMPOSITIONATTRIBDATA data);

        [DllImport("user32.dll")]
        private static extern bool TrackMouseEvent(ref TRACKMOUSEEVENT lpEventTrack);

        [DllImport("dwmapi.dll", PreserveSig = true)]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        [DllImport("gdi32.dll")]
        private static extern IntPtr CreateCompatibleDC(IntPtr hDC);

        [DllImport("gdi32.dll")]
        private static extern bool DeleteDC(IntPtr hDC);

        [DllImport("gdi32.dll")]
        private static extern IntPtr SelectObject(IntPtr hDC, IntPtr hObject);

        [DllImport("gdi32.dll")]
        private static extern bool DeleteObject(IntPtr hObject);

        [DllImport("gdi32.dll")]
        private static extern IntPtr CreateDIBSection(IntPtr hDC, ref BITMAPINFO pbmi, uint usage, out IntPtr ppvBits, IntPtr hSection, uint offset);

        [DllImport("gdi32.dll")]
        private static extern bool BitBlt(IntPtr hdcDest, int xDest, int yDest, int width, int height, IntPtr hdcSrc, int xSrc, int ySrc, int rop);

        [DllImport("user32.dll")]
        private static extern IntPtr GetDC(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);

        private static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);
        private const uint SWP_NOSIZE = 0x0001;
        private const uint SWP_NOMOVE = 0x0002;
        private const uint SWP_NOACTIVATE = 0x0010;
        private const uint SWP_FRAMECHANGED = 0x0020;

        private const int WS_EX_TOOLWINDOW = 0x00000080;
        private const int WS_EX_TOPMOST = 0x00000008;
        private const int WS_EX_CONTROLPARENT = 0x00010000;
        private const int WS_EX_NOACTIVATE = 0x08000000;

        private const int WM_PAINT = 0x000F;
        private const int WM_ERASEBKGND = 0x0014;
        private const int WM_MOUSEACTIVATE = 0x0021;
        private const int WM_CONTEXTMENU = 0x007B;
        private const int WM_NCCALCSIZE = 0x0083;
        private const int WM_MOUSEMOVE = 0x0200;
        private const int WM_LBUTTONDOWN = 0x0201;
        private const int WM_LBUTTONUP = 0x0202;
        private const int WM_RBUTTONUP = 0x0205;
        private const int WM_MOUSELEAVE = 0x02A3;
        private const int MA_NOACTIVATE = 3;
        private const uint TME_LEAVE = 0x00000002;

        private const int WCA_ACCENT_POLICY = 19;
        private const int ACCENT_ENABLE_BLURBEHIND = 3;
        private const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;
        private const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;
        private const int DWMWCP_ROUND = 2;
        private const int DWMWA_BORDER_COLOR = 34;
        private const int SRCCOPY = 0x00CC0020;

        private const int LogicalHeightDip = 36;
        private const int MinWidthDip = 102;
        private const int MaxWidthDip = 166;

        private readonly Timer _animTimer;
        private float _animTime;
        private bool _isLightTaskbar;
        private bool _isHovered;
        private bool _trackingLeave;
        private bool _isDragging;
        private bool _didDrag;
        private Point _dragStartScreen;
        private Point _dragStartWinPos;
        private bool _hasCustomPos;
        private int _savedX;
        private int _savedY;

        private string _tempText;
        private string _condText;
        private string _sceneKey;
        private int _dpi;
        private int _pillW;
        private int _pillH;

        // Cached premultiplied 32-bit ARGB DIB surface
        private IntPtr _memDc;
        private IntPtr _dibBmp;
        private IntPtr _oldBmp;
        private IntPtr _dibBits;
        private int _bufW;
        private int _bufH;
        private Bitmap _gdipBmp;
        private StringFormat _textSf;
        private Font _fontTemp;
        private Font _fontCond;
        private int _cachedFontDpi;

        public event Action<Rectangle, Point> WidgetClicked;
        public event Action<Rectangle, Point> WidgetHovered;
        public event Action<Point> PositionChanged;
        public event Action<Point> ContextMenuRequested;

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= WS_EX_TOOLWINDOW | WS_EX_TOPMOST | WS_EX_NOACTIVATE;
                cp.ExStyle &= ~WS_EX_CONTROLPARENT;
                return cp;
            }
        }

        protected override bool ShowWithoutActivation
        {
            get { return true; }
        }

        public TaskbarWidgetForm(int? savedX, int? savedY)
        {
            Text = "TaskbarWeatherPill";
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            StartPosition = FormStartPosition.Manual;
            BackColor = Color.Black;
            Cursor = Cursors.Arrow;

            _tempText = "--°";
            _condText = "获取中";
            _sceneKey = "clear-day";
            _isLightTaskbar = ConfigManager.IsTaskbarLightTheme();
            _dpi = 96;

            if (savedX.HasValue && savedY.HasValue)
            {
                _hasCustomPos = true;
                _savedX = savedX.Value;
                _savedY = savedY.Value;
            }

            _pillW = MinWidthDip;
            _pillH = LogicalHeightDip;
            Size = new Size(_pillW, _pillH);

            _animTimer = new Timer();
            _animTimer.Interval = 80; // adaptive: 50ms precip, 80ms calm
            _animTimer.Tick += OnAnimTick;
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            _dpi = QueryDpi();
            _isLightTaskbar = ConfigManager.IsTaskbarLightTheme();
            ApplyGlassBackdrop(_isLightTaskbar);
            RecalcSizeAndPosition(true);
        }

        protected override void OnVisibleChanged(EventArgs e)
        {
            base.OnVisibleChanged(e);
            if (Visible)
            {
                _animTimer.Start();
            }
            else
            {
                _animTimer.Stop();
            }
        }

        public void ShowWidget()
        {
            if (!IsHandleCreated)
            {
                CreateHandle();
            }
            _isLightTaskbar = ConfigManager.IsTaskbarLightTheme();
            ApplyGlassBackdrop(_isLightTaskbar);
            RecalcSizeAndPosition(true);
            if (!Visible)
            {
                Show();
            }
            KeepOnTop();
            UpdateAnimInterval();
            _animTimer.Start();
            InvalidateRect(Handle, IntPtr.Zero, false);
        }

        public void HideWidget()
        {
            _animTimer.Stop();
            if (Visible)
            {
                Hide();
            }
            ReleaseDibBuffer();
        }

        public void SyncTaskbarTheme()
        {
            bool lightNow = ConfigManager.IsTaskbarLightTheme();
            if (lightNow != _isLightTaskbar)
            {
                _isLightTaskbar = lightNow;
                if (IsHandleCreated)
                {
                    ApplyGlassBackdrop(_isLightTaskbar);
                    if (Visible)
                    {
                        InvalidateRect(Handle, IntPtr.Zero, false);
                    }
                }
            }
        }

        private void UpdateAnimInterval()
        {
            bool highMotion = (_sceneKey == "rain-light" || _sceneKey == "rain-heavy" ||
                               _sceneKey == "thunderstorm" || _sceneKey == "snow");
            int targetInterval = highMotion ? 50 : 80;
            if (_animTimer.Interval != targetInterval)
            {
                _animTimer.Interval = targetInterval;
            }
        }

        public void ResetPosition()
        {
            _hasCustomPos = false;
            if (IsHandleCreated)
            {
                RecalcSizeAndPosition(true);
                InvalidateRect(Handle, IntPtr.Zero, false);
            }
        }

        public void KeepOnTop()
        {
            if (!IsHandleCreated || !Visible || _isDragging) return;
            SetWindowPos(Handle, HWND_TOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
        }

        public void UpdateWeather(WeatherPayload weather, bool useFahrenheit, string previewScene, string previewLabel)
        {
            string nextScene;
            string nextCond;
            string nextTemp;

            if (weather != null && weather.Current != null)
            {
                string unit = useFahrenheit ? "F" : "C";
                nextTemp = TempHelper.FormatShort(weather.Current.Temperature, useFahrenheit) + unit;
                nextScene = weather.Current.SceneKey;
                nextCond = weather.Current.ConditionText;
            }
            else
            {
                nextTemp = "--°";
                nextScene = "clear-day";
                nextCond = "获取中";
            }

            if (!string.IsNullOrEmpty(previewScene))
            {
                nextScene = previewScene;
                nextCond = !string.IsNullOrEmpty(previewLabel) ? previewLabel : GetSceneFallbackLabel(previewScene);
            }

            bool textChanged = (nextTemp != _tempText) || (nextCond != _condText);
            bool lightNow = ConfigManager.IsTaskbarLightTheme();
            bool themeChanged = (lightNow != _isLightTaskbar);

            _tempText = nextTemp;
            _condText = nextCond;
            _sceneKey = nextScene;
            _isLightTaskbar = lightNow;
            UpdateAnimInterval();

            if (IsHandleCreated)
            {
                if (themeChanged)
                {
                    ApplyGlassBackdrop(_isLightTaskbar);
                }
                if (textChanged)
                {
                    RecalcSizeAndPosition(false);
                }
                InvalidateRect(Handle, IntPtr.Zero, false);
            }
        }

        private void OnAnimTick(object sender, EventArgs e)
        {
            if (!Visible || !IsHandleCreated) return;
            _animTime += _animTimer.Interval * 0.001f;
            if (_animTime > 10000.0f) _animTime = 0.0f;

            InvalidateRect(Handle, IntPtr.Zero, false);
        }

        private int QueryDpi()
        {
            try
            {
                uint d = GetDpiForWindow(Handle);
                if (d >= 72 && d <= 480) return (int)d;
            }
            catch
            {
                // Fallback below
            }
            try
            {
                using (Graphics g = Graphics.FromHwnd(IntPtr.Zero))
                {
                    if (g.DpiX >= 72) return (int)Math.Round(g.DpiX);
                }
            }
            catch
            {
                // Default 96
            }
            return 96;
        }

        private int Spx(int dip)
        {
            return (dip * _dpi + 48) / 96;
        }

        private float SpxF(float dip)
        {
            return dip * (_dpi / 96.0f);
        }

        private void ApplyGlassBackdrop(bool light)
        {
            try
            {
                int darkMode = light ? 0 : 1;
                DwmSetWindowAttribute(Handle, DWMWA_USE_IMMERSIVE_DARK_MODE, ref darkMode, sizeof(int));
            }
            catch { }

            try
            {
                int corner = DWMWCP_ROUND;
                DwmSetWindowAttribute(Handle, DWMWA_WINDOW_CORNER_PREFERENCE, ref corner, sizeof(int));
            }
            catch { }

            try
            {
                int borderCol = light
                    ? (202 | (208 << 8) | (218 << 16))
                    : (66 | (71 << 8) | (82 << 16));
                DwmSetWindowAttribute(Handle, DWMWA_BORDER_COLOR, ref borderCol, sizeof(int));
            }
            catch { }

            try
            {
                ACCENT_POLICY ap = new ACCENT_POLICY();
                ap.AccentState = ACCENT_ENABLE_BLURBEHIND;
                ap.AccentFlags = 0;
                ap.GradientColor = 0;
                ap.AnimationId = 0;

                int size = Marshal.SizeOf(ap);
                IntPtr ptr = Marshal.AllocHGlobal(size);
                try
                {
                    Marshal.StructureToPtr(ap, ptr, false);
                    WINDOWCOMPOSITIONATTRIBDATA data = new WINDOWCOMPOSITIONATTRIBDATA();
                    data.Attribute = WCA_ACCENT_POLICY;
                    data.Data = ptr;
                    data.SizeOfData = size;
                    SetWindowCompositionAttribute(Handle, ref data);
                }
                finally
                {
                    Marshal.FreeHGlobal(ptr);
                }
            }
            catch { }
        }

        private void RecalcSizeAndPosition(bool applyFrameChanged)
        {
            _dpi = QueryDpi();
            int oldRight = Left + Width;

            float tempFontPx = SpxF(12.5f);
            float condFontPx = SpxF(10.2f);
            int textW = Spx(46);

            using (Bitmap tmp = new Bitmap(4, 4))
            using (Graphics g = Graphics.FromImage(tmp))
            {
                g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                using (Font fTemp = new Font("Segoe UI", tempFontPx, FontStyle.Bold, GraphicsUnit.Pixel))
                using (Font fCond = new Font("Microsoft YaHei UI", condFontPx, FontStyle.Bold, GraphicsUnit.Pixel))
                {
                    SizeF s1 = g.MeasureString(_tempText, fTemp, 400, StringFormat.GenericTypographic);
                    SizeF s2 = g.MeasureString(_condText, fCond, 400, StringFormat.GenericTypographic);
                    textW = (int)Math.Ceiling(Math.Max(s1.Width, s2.Width)) + Spx(6);
                }
            }

            int totalW = Spx(9) + Spx(26) + Spx(7) + textW + Spx(10);
            int minW = Spx(MinWidthDip);
            int maxW = Spx(MaxWidthDip);
            if (totalW < minW) totalW = minW;
            if (totalW > maxW) totalW = maxW;

            int totalH = Spx(LogicalHeightDip);
            int posX;
            int posY;

            if (_hasCustomPos)
            {
                // Keep right edge stable when text widens if dragged near right side
                posX = _savedX;
                posY = _savedY;
                if (oldRight > 0 && Width > 0 && Math.Abs(totalW - Width) > 0 && !applyFrameChanged)
                {
                    Rectangle vs = SystemInformation.VirtualScreen;
                    if (oldRight > vs.Left + vs.Width / 2)
                    {
                        posX = oldRight - totalW;
                    }
                }
                ClampToVirtualScreen(ref posX, ref posY, totalW, totalH);
            }
            else
            {
                ComputeDefaultPos(totalW, totalH, out posX, out posY);
            }

            _pillW = totalW;
            _pillH = totalH;
            uint flags = SWP_NOACTIVATE | (applyFrameChanged ? SWP_FRAMECHANGED : 0u);
            SetWindowPos(Handle, HWND_TOPMOST, posX, posY, totalW, totalH, flags);
            EnsureDibBuffer(totalW, totalH);
        }

        private void ComputeDefaultPos(int w, int h, out int outX, out int outY)
        {
            int gap = Spx(6);
            IntPtr hTaskbar = FindWindow("Shell_TrayWnd", null);
            if (hTaskbar != IntPtr.Zero)
            {
                RECT rcTask;
                if (GetWindowRect(hTaskbar, out rcTask))
                {
                    int taskH = rcTask.Bottom - rcTask.Top;
                    int y = rcTask.Top + (taskH - h) / 2;
                    int x = rcTask.Right - w - Spx(180);

                    IntPtr hTray = FindWindowEx(hTaskbar, IntPtr.Zero, "TrayNotifyWnd", null);
                    if (hTray != IntPtr.Zero)
                    {
                        RECT rcTray;
                        if (GetWindowRect(hTray, out rcTray) && rcTray.Left > w + gap * 2)
                        {
                            x = rcTray.Left - w - gap;
                        }
                    }

                    // Avoid overlapping CpuTempTray mini-bar if running
                    IntPtr hCpuBar = FindWindow("CpuTempTray_MiniBarWnd", null);
                    if (hCpuBar != IntPtr.Zero && IsWindowVisible(hCpuBar))
                    {
                        RECT rcMb;
                        if (GetWindowRect(hCpuBar, out rcMb))
                        {
                            bool overlapY = (y < rcMb.Bottom && y + h > rcMb.Top);
                            bool overlapX = (x < rcMb.Right + gap && x + w > rcMb.Left - gap);
                            if (overlapY && overlapX && rcMb.Left > w + gap * 2)
                            {
                                x = rcMb.Left - w - gap;
                            }
                        }
                    }

                    outX = x;
                    outY = y;
                    return;
                }
            }

            Rectangle wa = Screen.PrimaryScreen.WorkingArea;
            outX = wa.Right - w - Spx(20);
            outY = wa.Bottom - h - Spx(6);
        }

        private static void ClampToVirtualScreen(ref int x, ref int y, int w, int h)
        {
            Rectangle vs = SystemInformation.VirtualScreen;
            if (x < vs.Left) x = vs.Left;
            if (y < vs.Top) y = vs.Top;
            if (x + w > vs.Right) x = vs.Right - w;
            if (y + h > vs.Bottom) y = vs.Bottom - h;
        }

        private void EnsureDibBuffer(int w, int h)
        {
            if (w <= 0 || h <= 0) return;
            if (_memDc != IntPtr.Zero && _bufW == w && _bufH == h) return;

            ReleaseDibBuffer();

            IntPtr hScreen = GetDC(IntPtr.Zero);
            try
            {
                _memDc = CreateCompatibleDC(hScreen);
                BITMAPINFO bmi = new BITMAPINFO();
                bmi.bmiHeader.biSize = (uint)Marshal.SizeOf(typeof(BITMAPINFOHEADER));
                bmi.bmiHeader.biWidth = w;
                bmi.bmiHeader.biHeight = -h; // top-down
                bmi.bmiHeader.biPlanes = 1;
                bmi.bmiHeader.biBitCount = 32;
                bmi.bmiHeader.biCompression = 0; // BI_RGB

                _dibBmp = CreateDIBSection(hScreen, ref bmi, 0, out _dibBits, IntPtr.Zero, 0);
                if (_dibBmp != IntPtr.Zero && _dibBits != IntPtr.Zero)
                {
                    _oldBmp = SelectObject(_memDc, _dibBmp);
                    _gdipBmp = new Bitmap(w, h, w * 4, PixelFormat.Format32bppPArgb, _dibBits);
                    _bufW = w;
                    _bufH = h;
                }
            }
            finally
            {
                ReleaseDC(IntPtr.Zero, hScreen);
            }
        }

        private void ReleaseDibBuffer()
        {
            if (_gdipBmp != null)
            {
                _gdipBmp.Dispose();
                _gdipBmp = null;
            }
            if (_memDc != IntPtr.Zero && _oldBmp != IntPtr.Zero)
            {
                SelectObject(_memDc, _oldBmp);
                _oldBmp = IntPtr.Zero;
            }
            if (_dibBmp != IntPtr.Zero)
            {
                DeleteObject(_dibBmp);
                _dibBmp = IntPtr.Zero;
            }
            if (_memDc != IntPtr.Zero)
            {
                DeleteDC(_memDc);
                _memDc = IntPtr.Zero;
            }
            _dibBits = IntPtr.Zero;
            _bufW = 0;
            _bufH = 0;
        }

        private void PaintDirect()
        {
            PAINTSTRUCT ps;
            IntPtr hdc = BeginPaint(Handle, out ps);
            try
            {
                RECT rc;
                if (!GetWindowRect(Handle, out rc)) return;
                int w = rc.Right - rc.Left;
                int h = rc.Bottom - rc.Top;
                if (w <= 0 || h <= 0) return;

                EnsureDibBuffer(w, h);
                if (_gdipBmp == null || _memDc == IntPtr.Zero) return;

                RenderFrame(w, h);
                BitBlt(hdc, 0, 0, w, h, _memDc, 0, 0, SRCCOPY);
            }
            finally
            {
                EndPaint(Handle, ref ps);
            }
        }

        private void RenderFrame(int w, int h)
        {
            using (Graphics g = Graphics.FromImage(_gdipBmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                g.CompositingMode = CompositingMode.SourceCopy;
                g.Clear(Color.Transparent);
                g.CompositingMode = CompositingMode.SourceOver;

                DrawGlassSurface(g, w, h);
                DrawAmbientPillFx(g, w, h);

                // Left animated weather icon stage (26x26 DIP)
                float iconSize = SpxF(26.0f);
                float iconX = SpxF(8.0f);
                float iconY = (h - iconSize) * 0.5f;
                DrawAnimatedIcon(g, iconX, iconY, iconSize, _sceneKey, _animTime, _isLightTaskbar);

                // Right two-line readout: bold temperature + Chinese weather name
                float textX = iconX + iconSize + SpxF(7.0f);
                float textW = Math.Max(SpxF(36.0f), w - textX - SpxF(8.0f));
                DrawTextReadout(g, textX, textW, h);

                g.Flush();
            }
        }

        private void DrawGlassSurface(Graphics g, int w, int h)
        {
            Color cTop;
            Color cBot;
            GetPillTint(_sceneKey, _isLightTaskbar, _isHovered, out cTop, out cBot);

            RectangleF fullRect = new RectangleF(0, 0, w, h);
            using (LinearGradientBrush bg = new LinearGradientBrush(fullRect, cTop, cBot, LinearGradientMode.Vertical))
            {
                g.FillRectangle(bg, fullRect);
            }

            // Clean Windows 11 Fluent 2 hairline border (no Liquid Glass dome gloss or caustic glints)
            float rad = Math.Max(4.0f, SpxF(6.0f));
            float rimPenW = 1.0f;
            RectangleF inset = new RectangleF(0.5f, 0.5f, w - 1.0f, h - 1.0f);
            Color strokeColor = _isLightTaskbar
                ? Color.FromArgb(_isHovered ? 46 : 26, 0, 0, 0)
                : Color.FromArgb(_isHovered ? 44 : 26, 255, 255, 255);
            using (GraphicsPath rimPath = CreatePillRoundedRect(inset, rad))
            using (Pen rimPen = new Pen(strokeColor, rimPenW))
            {
                g.DrawPath(rimPen, rimPath);
            }
        }

        private static GraphicsPath CreatePillRoundedRect(RectangleF bounds, float radius)
        {
            float d = Math.Min(radius * 2f, Math.Min(bounds.Width, bounds.Height));
            GraphicsPath path = new GraphicsPath();
            path.AddArc(bounds.X, bounds.Y, d, d, 180, 90);
            path.AddArc(bounds.Right - d, bounds.Y, d, d, 270, 90);
            path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
            path.AddArc(bounds.X, bounds.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        private void DrawAmbientPillFx(Graphics g, int w, int h)
        {
            float t = _animTime;
            if (_sceneKey == "clear-day" || _sceneKey == "partly-cloudy-day")
            {
                float gx = SpxF(21.0f);
                float gy = h * 0.5f;
                float gr = h * 0.92f + (float)Math.Sin(t * 2.0f) * SpxF(3.0f);
                using (GraphicsPath gp = new GraphicsPath())
                {
                    gp.AddEllipse(gx - gr, gy - gr, gr * 2.0f, gr * 2.0f);
                    using (PathGradientBrush pgb = new PathGradientBrush(gp))
                    {
                        int a = _isLightTaskbar ? 52 : 66;
                        pgb.CenterColor = Color.FromArgb(a, 255, 224, 118);
                        pgb.SurroundColors = new Color[] { Color.FromArgb(0, 255, 200, 80) };
                        g.FillPath(pgb, gp);
                    }
                }
            }
            else if (_sceneKey == "clear-night" || _sceneKey == "partly-cloudy-night")
            {
                float[,] pts = new float[,] { { 0.14f, 0.24f, 0.0f }, { 0.34f, 0.72f, 1.4f }, { 0.58f, 0.22f, 2.7f }, { 0.82f, 0.30f, 4.1f }, { 0.90f, 0.74f, 5.2f } };
                for (int i = 0; i < pts.GetLength(0); i++)
                {
                    float tw = 0.3f + 0.7f * (0.5f + 0.5f * (float)Math.Sin(t * 2.6f + pts[i, 2]));
                    int a = (int)(tw * (_isLightTaskbar ? 95 : 145));
                    Color sc = _isLightTaskbar ? Color.FromArgb(a, 78, 102, 192) : Color.FromArgb(a, 232, 242, 255);
                    float r = SpxF(1.0f);
                    using (SolidBrush sb = new SolidBrush(sc))
                    {
                        g.FillEllipse(sb, w * pts[i, 0] - r, h * pts[i, 1] - r, r * 2, r * 2);
                    }
                }
            }
            else if (_sceneKey == "rain-light" || _sceneKey == "rain-heavy" || _sceneKey == "thunderstorm")
            {
                int count = (_sceneKey == "rain-light") ? 5 : 9;
                float speed = (_sceneKey == "thunderstorm") ? 1.85f : (_sceneKey == "rain-heavy" ? 1.45f : 1.0f);
                Color rc = _isLightTaskbar
                    ? Color.FromArgb(58, 34, 146, 224)
                    : Color.FromArgb(62, 118, 212, 255);
                using (Pen rp = new Pen(rc, Math.Max(1.0f, SpxF(0.9f))))
                {
                    rp.StartCap = LineCap.Round;
                    rp.EndCap = LineCap.Round;
                    for (int i = 0; i < count; i++)
                    {
                        float seed = i * 0.37f;
                        float prog = ((t * speed * 1.15f + seed) % 1.0f);
                        float x = w * (((i * 0.19f + 0.08f) % 0.92f) + 0.04f) - prog * SpxF(6.0f);
                        float y = -SpxF(6.0f) + prog * (h + SpxF(12.0f));
                        g.DrawLine(rp, x, y, x - SpxF(3.0f), y + SpxF(7.5f));
                    }
                }
                if (_sceneKey == "thunderstorm")
                {
                    float flashCycle = t % 3.4f;
                    if (flashCycle > 0.0f && flashCycle < 0.16f)
                    {
                        int fa = (int)((1.0f - flashCycle / 0.16f) * 65.0f);
                        using (SolidBrush fb = new SolidBrush(Color.FromArgb(fa, 228, 238, 255)))
                        {
                            g.FillRectangle(fb, 0, 0, w, h);
                        }
                    }
                }
            }
            else if (_sceneKey == "snow")
            {
                int count = 8;
                Color sc = _isLightTaskbar
                    ? Color.FromArgb(145, 255, 255, 255)
                    : Color.FromArgb(130, 235, 246, 255);
                using (SolidBrush sb = new SolidBrush(sc))
                {
                    for (int i = 0; i < count; i++)
                    {
                        float prog = ((t * 0.32f + i * 0.21f) % 1.0f);
                        float x = w * ((i * 0.13f + 0.06f) % 0.90f) + (float)Math.Sin(t * 2.1f + i * 1.3f) * SpxF(3.5f);
                        float y = -SpxF(3.0f) + prog * (h + SpxF(6.0f));
                        float r = SpxF(i % 2 == 0 ? 1.5f : 1.0f);
                        g.FillEllipse(sb, x - r, y - r, r * 2, r * 2);
                    }
                }
            }
            else if (_sceneKey == "fog")
            {
                float shift = (float)Math.Sin(t * 0.8f) * SpxF(12.0f);
                int fa = _isLightTaskbar ? 46 : 36;
                using (SolidBrush fb = new SolidBrush(Color.FromArgb(fa, 236, 242, 248)))
                {
                    g.FillRectangle(fb, shift - SpxF(10), h * 0.56f, w * 0.72f, SpxF(5.0f));
                }
            }
        }

        private static void DrawAnimatedIcon(Graphics g, float ox, float oy, float s, string sceneKey, float t, bool isLight)
        {
            float cx = ox + s * 0.5f;
            float cy = oy + s * 0.5f;

            if (sceneKey == "clear-day")
            {
                float pulse = 1.0f + 0.09f * (float)Math.Sin(t * 2.4f);
                using (SolidBrush glow = new SolidBrush(Color.FromArgb(80, 255, 198, 42)))
                {
                    float gr = s * 0.44f * pulse;
                    g.FillEllipse(glow, cx - gr, cy - gr, gr * 2, gr * 2);
                }
                using (Pen rp = new Pen(Color.FromArgb(245, 255, 186, 24), Math.Max(1.4f, s * 0.075f)))
                {
                    rp.StartCap = LineCap.Round;
                    rp.EndCap = LineCap.Round;
                    for (int i = 0; i < 8; i++)
                    {
                        double a = t * 0.85 + i * Math.PI / 4.0;
                        float r1 = s * 0.28f;
                        float r2 = s * (i % 2 == 0 ? 0.44f : 0.39f) * pulse;
                        g.DrawLine(rp,
                            cx + (float)Math.Cos(a) * r1, cy + (float)Math.Sin(a) * r1,
                            cx + (float)Math.Cos(a) * r2, cy + (float)Math.Sin(a) * r2);
                    }
                }
                float orb = s * 0.42f;
                using (LinearGradientBrush sb = new LinearGradientBrush(
                    new RectangleF(cx - orb * 0.5f, cy - orb * 0.5f, orb, orb),
                    Color.FromArgb(255, 255, 232, 92),
                    Color.FromArgb(255, 255, 162, 18),
                    LinearGradientMode.Vertical))
                {
                    g.FillEllipse(sb, cx - orb * 0.5f, cy - orb * 0.5f, orb, orb);
                }
            }
            else if (sceneKey == "clear-night")
            {
                float bob = (float)Math.Sin(t * 1.4f) * s * 0.04f;
                DrawCrescentMoon(g, cx - s * 0.05f, cy + bob, s * 0.32f, isLight);
                DrawSparkleStar(g, cx + s * 0.24f, cy - s * 0.22f, s * 0.10f, 0.35f + 0.65f * (0.5f + 0.5f * (float)Math.Sin(t * 3.1f)), isLight);
                DrawSparkleStar(g, cx + s * 0.30f, cy + s * 0.10f, s * 0.07f, 0.30f + 0.70f * (0.5f + 0.5f * (float)Math.Sin(t * 2.5f + 1.8f)), isLight);
                DrawSparkleStar(g, cx - s * 0.28f, cy - s * 0.24f, s * 0.06f, 0.30f + 0.70f * (0.5f + 0.5f * (float)Math.Sin(t * 2.9f + 3.6f)), isLight);
            }
            else if (sceneKey == "partly-cloudy-day")
            {
                float scx = cx + s * 0.16f;
                float scy = cy - s * 0.16f;
                using (Pen rp = new Pen(Color.FromArgb(230, 255, 190, 30), Math.Max(1.2f, s * 0.055f)))
                {
                    rp.StartCap = LineCap.Round;
                    rp.EndCap = LineCap.Round;
                    for (int i = 0; i < 6; i++)
                    {
                        double a = t * 0.7 + i * Math.PI / 3.0;
                        g.DrawLine(rp,
                            scx + (float)Math.Cos(a) * s * 0.18f, scy + (float)Math.Sin(a) * s * 0.18f,
                            scx + (float)Math.Cos(a) * s * 0.26f, scy + (float)Math.Sin(a) * s * 0.26f);
                    }
                }
                using (SolidBrush sb = new SolidBrush(Color.FromArgb(255, 255, 206, 46)))
                {
                    float d = s * 0.32f;
                    g.FillEllipse(sb, scx - d * 0.5f, scy - d * 0.5f, d, d);
                }
                float drift = (float)Math.Sin(t * 1.1f) * s * 0.06f;
                Color cTop = isLight ? Color.FromArgb(255, 252, 254, 255) : Color.FromArgb(255, 244, 248, 255);
                Color cBot = isLight ? Color.FromArgb(255, 184, 202, 224) : Color.FromArgb(255, 188, 206, 228);
                DrawCloud(g, ox + s * 0.04f + drift, oy + s * 0.36f, s * 0.80f, s * 0.44f, cTop, cBot);
            }
            else if (sceneKey == "partly-cloudy-night")
            {
                DrawCrescentMoon(g, cx + s * 0.14f, cy - s * 0.16f, s * 0.22f, isLight);
                float drift = (float)Math.Sin(t * 1.0f) * s * 0.055f;
                Color cTop = isLight ? Color.FromArgb(255, 178, 192, 218) : Color.FromArgb(255, 216, 228, 246);
                Color cBot = isLight ? Color.FromArgb(255, 122, 138, 168) : Color.FromArgb(255, 146, 162, 194);
                DrawCloud(g, ox + s * 0.04f + drift, oy + s * 0.38f, s * 0.80f, s * 0.42f, cTop, cBot);
            }
            else if (sceneKey == "cloudy")
            {
                float d1 = (float)Math.Sin(t * 0.9f) * s * 0.07f;
                float d2 = (float)Math.Cos(t * 0.7f) * s * 0.06f;
                DrawCloud(g, ox + s * 0.20f + d2, oy + s * 0.18f, s * 0.68f, s * 0.38f,
                    isLight ? Color.FromArgb(220, 178, 192, 212) : Color.FromArgb(220, 196, 210, 228),
                    isLight ? Color.FromArgb(220, 136, 152, 176) : Color.FromArgb(220, 136, 154, 178));
                DrawCloud(g, ox + s * 0.04f + d1, oy + s * 0.34f, s * 0.82f, s * 0.46f,
                    isLight ? Color.FromArgb(255, 246, 250, 255) : Color.FromArgb(255, 236, 244, 252),
                    isLight ? Color.FromArgb(255, 172, 188, 210) : Color.FromArgb(255, 164, 182, 204));
            }
            else if (sceneKey == "rain-light" || sceneKey == "rain-heavy")
            {
                bool heavy = (sceneKey == "rain-heavy");
                Color cTop = isLight
                    ? (heavy ? Color.FromArgb(255, 128, 148, 174) : Color.FromArgb(255, 196, 212, 232))
                    : (heavy ? Color.FromArgb(255, 186, 202, 224) : Color.FromArgb(255, 226, 238, 250));
                Color cBot = isLight
                    ? (heavy ? Color.FromArgb(255, 76, 98, 128) : Color.FromArgb(255, 126, 150, 178))
                    : (heavy ? Color.FromArgb(255, 110, 132, 162) : Color.FromArgb(255, 148, 172, 198));
                DrawCloud(g, ox + s * 0.06f, oy + s * 0.12f, s * 0.88f, s * 0.46f, cTop, cBot);

                int drops = heavy ? 5 : 3;
                float speed = heavy ? 2.1f : 1.45f;
                for (int i = 0; i < drops; i++)
                {
                    float prog = ((t * speed + i * (1.0f / drops)) % 1.0f);
                    float alpha = (float)Math.Sin(prog * Math.PI);
                    int a = Math.Max(0, Math.Min(255, (int)(alpha * 255.0f)));
                    float dx = ox + s * (0.24f + i * (0.54f / Math.Max(1, drops - 1))) - prog * s * 0.10f;
                    float dy = oy + s * 0.56f + prog * s * 0.30f;
                    Color dc = isLight ? Color.FromArgb(a, 24, 152, 238) : Color.FromArgb(a, 96, 208, 255);
                    using (Pen dp = new Pen(dc, Math.Max(1.4f, s * 0.065f)))
                    {
                        dp.StartCap = LineCap.Round;
                        dp.EndCap = LineCap.Round;
                        g.DrawLine(dp, dx, dy, dx - s * 0.06f, dy + s * 0.16f);
                    }
                }
            }
            else if (sceneKey == "thunderstorm")
            {
                DrawCloud(g, ox + s * 0.06f, oy + s * 0.10f, s * 0.88f, s * 0.44f,
                    isLight ? Color.FromArgb(255, 114, 124, 158) : Color.FromArgb(255, 174, 186, 218),
                    isLight ? Color.FromArgb(255, 62, 70, 102) : Color.FromArgb(255, 96, 108, 144));

                for (int i = 0; i < 3; i++)
                {
                    float prog = ((t * 2.3f + i * 0.33f) % 1.0f);
                    int a = Math.Max(0, Math.Min(255, (int)(Math.Sin(prog * Math.PI) * 235.0f)));
                    float dx = ox + s * (0.20f + i * 0.30f) - prog * s * 0.08f;
                    float dy = oy + s * 0.52f + prog * s * 0.32f;
                    using (Pen dp = new Pen(Color.FromArgb(a, 92, 198, 255), Math.Max(1.2f, s * 0.055f)))
                    {
                        dp.StartCap = LineCap.Round;
                        dp.EndCap = LineCap.Round;
                        g.DrawLine(dp, dx, dy, dx - s * 0.06f, dy + s * 0.14f);
                    }
                }

                float cyc = t % 1.8f;
                float boltAlpha = (cyc < 0.25f) ? 1.0f : (cyc < 0.42f ? 0.35f : 0.72f);
                int ba = (int)(boltAlpha * 255.0f);
                PointF[] bolt = new PointF[]
                {
                    new PointF(cx + s * 0.04f, oy + s * 0.42f),
                    new PointF(cx - s * 0.14f, oy + s * 0.68f),
                    new PointF(cx + s * 0.02f, oy + s * 0.68f),
                    new PointF(cx - s * 0.08f, oy + s * 0.94f),
                    new PointF(cx + s * 0.18f, oy + s * 0.60f),
                    new PointF(cx + s * 0.01f, oy + s * 0.60f)
                };
                using (SolidBrush bb = new SolidBrush(Color.FromArgb(ba, 255, 218, 42)))
                {
                    g.FillPolygon(bb, bolt);
                }
            }
            else if (sceneKey == "snow")
            {
                DrawCloud(g, ox + s * 0.06f, oy + s * 0.12f, s * 0.88f, s * 0.44f,
                    Color.FromArgb(255, 248, 252, 255),
                    isLight ? Color.FromArgb(255, 174, 198, 224) : Color.FromArgb(255, 188, 212, 236));
                for (int i = 0; i < 4; i++)
                {
                    float prog = ((t * 0.75f + i * 0.25f) % 1.0f);
                    int a = Math.Max(0, Math.Min(255, (int)(Math.Sin(prog * Math.PI) * 255.0f)));
                    float fx = ox + s * (0.20f + i * 0.20f) + (float)Math.Sin(t * 2.8f + i * 1.6f) * s * 0.07f;
                    float fy = oy + s * 0.56f + prog * s * 0.34f;
                    float fr = s * (i % 2 == 0 ? 0.075f : 0.06f);
                    Color fc = isLight ? Color.FromArgb(a, 66, 156, 232) : Color.FromArgb(a, 236, 248, 255);
                    using (SolidBrush fb = new SolidBrush(fc))
                    {
                        g.FillEllipse(fb, fx - fr, fy - fr, fr * 2, fr * 2);
                    }
                }
            }
            else // fog
            {
                DrawCloud(g, ox + s * 0.08f, oy + s * 0.12f, s * 0.84f, s * 0.40f,
                    isLight ? Color.FromArgb(230, 176, 190, 208) : Color.FromArgb(230, 224, 234, 246),
                    isLight ? Color.FromArgb(230, 134, 150, 170) : Color.FromArgb(230, 162, 178, 196));
                Color mc = isLight ? Color.FromArgb(215, 118, 136, 158) : Color.FromArgb(215, 214, 226, 238);
                using (Pen mp = new Pen(mc, Math.Max(1.6f, s * 0.07f)))
                {
                    mp.StartCap = LineCap.Round;
                    mp.EndCap = LineCap.Round;
                    float o1 = (float)Math.Sin(t * 1.1f) * s * 0.08f;
                    float o2 = (float)Math.Sin(t * 1.1f + 1.8f) * s * 0.08f;
                    float o3 = (float)Math.Sin(t * 1.1f + 3.4f) * s * 0.07f;
                    g.DrawLine(mp, ox + s * 0.14f + o1, oy + s * 0.60f, ox + s * 0.86f + o1, oy + s * 0.60f);
                    g.DrawLine(mp, ox + s * 0.22f + o2, oy + s * 0.74f, ox + s * 0.78f + o2, oy + s * 0.74f);
                    g.DrawLine(mp, ox + s * 0.18f + o3, oy + s * 0.87f, ox + s * 0.68f + o3, oy + s * 0.87f);
                }
            }
        }

        private static void DrawCrescentMoon(Graphics g, float cx, float cy, float r, bool isLight)
        {
            using (GraphicsPath moonPath = new GraphicsPath())
            {
                moonPath.AddEllipse(cx - r, cy - r, r * 2, r * 2);
                using (GraphicsPath cut = new GraphicsPath())
                {
                    cut.AddEllipse(cx - r * 0.2f, cy - r * 1.25f, r * 1.85f, r * 1.85f);
                    using (Region reg = new Region(moonPath))
                    {
                        reg.Exclude(cut);
                        Color mcTop = isLight ? Color.FromArgb(255, 92, 114, 198) : Color.FromArgb(255, 255, 250, 224);
                        Color mcBot = isLight ? Color.FromArgb(255, 62, 78, 152) : Color.FromArgb(255, 196, 218, 252);
                        using (LinearGradientBrush mb = new LinearGradientBrush(
                            new RectangleF(cx - r, cy - r, r * 2, r * 2), mcTop, mcBot, LinearGradientMode.Vertical))
                        {
                            g.FillRegion(mb, reg);
                        }
                    }
                }
            }
        }

        private static void DrawSparkleStar(Graphics g, float cx, float cy, float r, float intensity, bool isLight)
        {
            int a = Math.Max(0, Math.Min(255, (int)(intensity * 255.0f)));
            Color sc = isLight ? Color.FromArgb(a, 108, 128, 212) : Color.FromArgb(a, 255, 244, 186);
            using (Pen sp = new Pen(sc, Math.Max(1.0f, r * 0.35f)))
            {
                sp.StartCap = LineCap.Round;
                sp.EndCap = LineCap.Round;
                g.DrawLine(sp, cx - r, cy, cx + r, cy);
                g.DrawLine(sp, cx, cy - r, cx, cy + r);
            }
        }

        private static void DrawCloud(Graphics g, float x, float y, float w, float h, Color topColor, Color botColor)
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

        private void EnsureTextResources()
        {
            if (_textSf == null)
            {
                _textSf = new StringFormat();
                _textSf.Alignment = StringAlignment.Near;
                _textSf.LineAlignment = StringAlignment.Center;
                _textSf.FormatFlags = StringFormatFlags.NoWrap;
                _textSf.Trimming = StringTrimming.EllipsisCharacter;
            }
            if (_fontTemp == null || _fontCond == null || _cachedFontDpi != _dpi)
            {
                if (_fontTemp != null) _fontTemp.Dispose();
                if (_fontCond != null) _fontCond.Dispose();
                _fontTemp = new Font("Segoe UI", SpxF(12.5f), FontStyle.Bold, GraphicsUnit.Pixel);
                _fontCond = new Font("Microsoft YaHei UI", SpxF(10.2f), FontStyle.Bold, GraphicsUnit.Pixel);
                _cachedFontDpi = _dpi;
            }
        }

        private void ReleaseTextResources()
        {
            if (_fontTemp != null) { _fontTemp.Dispose(); _fontTemp = null; }
            if (_fontCond != null) { _fontCond.Dispose(); _fontCond = null; }
            if (_textSf != null) { _textSf.Dispose(); _textSf = null; }
            _cachedFontDpi = 0;
        }

        private void DrawTextReadout(Graphics g, float textX, float textW, int h)
        {
            EnsureTextResources();

            Color tempColor = _isLightTaskbar
                ? Color.FromArgb(255, 16, 24, 42)
                : Color.FromArgb(255, 248, 250, 255);
            Color condColor = _isLightTaskbar
                ? Color.FromArgb(255, 34, 50, 74)
                : Color.FromArgb(255, 220, 232, 248);

            RectangleF rcTemp = new RectangleF(textX, SpxF(2.5f), textW, h * 0.46f);
            RectangleF rcCond = new RectangleF(textX, h * 0.47f, textW, h * 0.46f);

            using (SolidBrush bTemp = new SolidBrush(tempColor))
            using (SolidBrush bCond = new SolidBrush(condColor))
            {
                if (!_isLightTaskbar)
                {
                    using (SolidBrush sh = new SolidBrush(Color.FromArgb(95, 0, 0, 0)))
                    {
                        g.DrawString(_tempText, _fontTemp, sh, new RectangleF(rcTemp.X, rcTemp.Y + 1, rcTemp.Width, rcTemp.Height), _textSf);
                        g.DrawString(_condText, _fontCond, sh, new RectangleF(rcCond.X, rcCond.Y + 1, rcCond.Width, rcCond.Height), _textSf);
                    }
                }
                g.DrawString(_tempText, _fontTemp, bTemp, rcTemp, _textSf);
                g.DrawString(_condText, _fontCond, bCond, rcCond, _textSf);
            }
        }

        private static void GetPillTint(string sceneKey, bool isLight, bool hovered, out Color top, out Color bot)
        {
            // Authentic Windows 11 Fluent 2 subtle neutral translucent pill fill
            if (isLight)
            {
                int a = hovered ? 216 : 178;
                top = Color.FromArgb(a, 255, 255, 255);
                bot = Color.FromArgb(a, 246, 248, 251);
            }
            else
            {
                int a = hovered ? 210 : 172;
                top = Color.FromArgb(a, 46, 49, 56);
                bot = Color.FromArgb(a, 38, 41, 48);
            }
        }

        private static string GetSceneFallbackLabel(string sceneKey)
        {
            switch (sceneKey)
            {
                case "clear-day": return "晴朗";
                case "clear-night": return "晴夜";
                case "partly-cloudy-day":
                case "partly-cloudy-night": return "多云";
                case "cloudy": return "阴";
                case "rain-light": return "小雨";
                case "rain-heavy": return "暴雨";
                case "thunderstorm": return "雷暴";
                case "snow": return "大雪";
                case "fog": return "浓雾";
                default: return "多云";
            }
        }

        protected override void WndProc(ref Message m)
        {
            switch (m.Msg)
            {
                case WM_NCCALCSIZE:
                    if (m.WParam != IntPtr.Zero)
                    {
                        m.Result = IntPtr.Zero;
                        return;
                    }
                    break;
                case WM_ERASEBKGND:
                    m.Result = new IntPtr(1);
                    return;
                case WM_MOUSEACTIVATE:
                    m.Result = new IntPtr(MA_NOACTIVATE);
                    return;
                case WM_PAINT:
                    PaintDirect();
                    return;
                case WM_MOUSEMOVE:
                    if (!_isHovered)
                    {
                        _isHovered = true;
                        InvalidateRect(Handle, IntPtr.Zero, false);
                        if (!_isDragging && WidgetHovered != null)
                        {
                            WidgetHovered(Bounds, Cursor.Position);
                        }
                    }
                    if (!_trackingLeave)
                    {
                        TRACKMOUSEEVENT tme = new TRACKMOUSEEVENT();
                        tme.cbSize = Marshal.SizeOf(tme);
                        tme.dwFlags = TME_LEAVE;
                        tme.hwndTrack = Handle;
                        tme.dwHoverTime = 0;
                        TrackMouseEvent(ref tme);
                        _trackingLeave = true;
                    }
                    if (_isDragging)
                    {
                        Point cur = Cursor.Position;
                        int dx = cur.X - _dragStartScreen.X;
                        int dy = cur.Y - _dragStartScreen.Y;
                        if (!_didDrag && (dx * dx + dy * dy > 16))
                        {
                            _didDrag = true;
                        }
                        if (_didDrag)
                        {
                            int nx = _dragStartWinPos.X + dx;
                            int ny = _dragStartWinPos.Y + dy;
                            ClampToVirtualScreen(ref nx, ref ny, Width, Height);
                            SetWindowPos(Handle, HWND_TOPMOST, nx, ny, 0, 0, SWP_NOSIZE | SWP_NOACTIVATE);
                        }
                    }
                    return;
                case WM_MOUSELEAVE:
                    _isHovered = false;
                    _trackingLeave = false;
                    InvalidateRect(Handle, IntPtr.Zero, false);
                    return;
                case WM_LBUTTONDOWN:
                    _isDragging = true;
                    _didDrag = false;
                    _dragStartScreen = Cursor.Position;
                    _dragStartWinPos = Location;
                    Capture = true;
                    return;
                case WM_LBUTTONUP:
                    if (_isDragging)
                    {
                        bool wasDrag = _didDrag;
                        _isDragging = false;
                        _didDrag = false;
                        Capture = false;
                        if (wasDrag)
                        {
                            _hasCustomPos = true;
                            _savedX = Left;
                            _savedY = Top;
                            if (PositionChanged != null)
                            {
                                PositionChanged(Location);
                            }
                        }
                        else
                        {
                            if (WidgetClicked != null)
                            {
                                WidgetClicked(Bounds, Cursor.Position);
                            }
                        }
                    }
                    return;
                case WM_RBUTTONUP:
                case WM_CONTEXTMENU:
                    if (ContextMenuRequested != null)
                    {
                        ContextMenuRequested(Cursor.Position);
                    }
                    return;
            }
            base.WndProc(ref m);
        }

        public static int RunPillSelfTest(string outDir)
        {
            if (string.IsNullOrEmpty(outDir))
            {
                outDir = Environment.CurrentDirectory;
            }
            if (!System.IO.Directory.Exists(outDir))
            {
                System.IO.Directory.CreateDirectory(outDir);
            }

            string[] scenes = new string[]
            {
                "clear-day",
                "clear-night",
                "partly-cloudy-day",
                "rain-heavy",
                "thunderstorm",
                "snow",
                "fog"
            };
            string[] labels = new string[]
            {
                "晴朗",
                "晴夜",
                "多云",
                "大雨",
                "雷阵雨",
                "大雪",
                "浓雾"
            };
            string[] temps = new string[]
            {
                "-5°C",
                "-8°C",
                "6°C",
                "14°C",
                "24°C",
                "-12°C",
                "3°C"
            };

            System.Text.StringBuilder report = new System.Text.StringBuilder();
            report.AppendLine("=== TaskbarWeather Pill & Tray Self-Test (192 DPI / 200%) ===");
            bool allPassed = true;

            using (TaskbarWidgetForm widget = new TaskbarWidgetForm(null, null))
            {
                widget._dpi = 192;
                int h = widget.Spx(LogicalHeightDip);

                int padX = 24;
                int padY = 12;
                int rowH = h + padY * 2;
                int sheetW = widget.Spx(MaxWidthDip) + padX * 2 + 120;

                for (int themeIdx = 0; themeIdx < 2; themeIdx++)
                {
                    bool isLight = (themeIdx == 0);
                    widget._isLightTaskbar = isLight;
                    string themeName = isLight ? "light" : "dark";

                    using (Bitmap sheet = new Bitmap(sheetW, rowH * scenes.Length, PixelFormat.Format32bppArgb))
                    {
                        using (Graphics gs = Graphics.FromImage(sheet))
                        {
                            gs.SmoothingMode = SmoothingMode.AntiAlias;
                            gs.PixelOffsetMode = PixelOffsetMode.HighQuality;
                            gs.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;

                            Color bg1 = isLight ? Color.FromArgb(255, 232, 240, 248) : Color.FromArgb(255, 26, 32, 42);
                            Color bg2 = isLight ? Color.FromArgb(255, 214, 226, 240) : Color.FromArgb(255, 18, 22, 30);
                            using (LinearGradientBrush bgBrush = new LinearGradientBrush(
                                new Rectangle(0, 0, sheetW, sheet.Height), bg1, bg2, LinearGradientMode.Horizontal))
                            {
                                gs.FillRectangle(bgBrush, 0, 0, sheetW, sheet.Height);
                            }

                            // Subtle colored backdrop dots behind pills to demonstrate real translucency
                            Color[] accents = new Color[]
                            {
                                Color.FromArgb(isLight ? 90 : 80, 96, 178, 255),
                                Color.FromArgb(isLight ? 75 : 70, 255, 138, 178),
                                Color.FromArgb(isLight ? 70 : 65, 92, 216, 168)
                            };
                            for (int a = 0; a < accents.Length; a++)
                            {
                                using (SolidBrush ab = new SolidBrush(accents[a]))
                                {
                                    gs.FillEllipse(ab, 30 + a * 110, (a % 2) * 160 - 40, 180, 180);
                                }
                            }

                            for (int i = 0; i < scenes.Length; i++)
                            {
                                widget._sceneKey = scenes[i];
                                widget._condText = labels[i];
                                widget._tempText = temps[i];

                                int w = widget.MeasureSelfTestWidth();
                                widget.EnsureDibBuffer(w, h);

                                widget._animTime = 0.20f;
                                widget.RenderFrame(w, h);
                                byte[] frame1 = new byte[w * h * 4];
                                Marshal.Copy(widget._dibBits, frame1, 0, frame1.Length);

                                widget._animTime = 0.65f;
                                widget.RenderFrame(w, h);
                                byte[] frame2 = new byte[w * h * 4];
                                Marshal.Copy(widget._dibBits, frame2, 0, frame2.Length);

                                int diffPx = 0;
                                for (int p = 0; p < frame1.Length; p += 4)
                                {
                                    int d = Math.Abs(frame1[p] - frame2[p]) +
                                            Math.Abs(frame1[p + 1] - frame2[p + 1]) +
                                            Math.Abs(frame1[p + 2] - frame2[p + 2]) +
                                            Math.Abs(frame1[p + 3] - frame2[p + 3]);
                                    if (d > 10) diffPx++;
                                }

                                if (diffPx <= 0) allPassed = false;
                                report.AppendLine(string.Format("[{0}] {1} ({2} {3}) size={4}x{5} animDiffPx={6}",
                                    themeName, scenes[i], labels[i], temps[i], w, h, diffPx));

                                int rowY = i * rowH;
                                // Subtle row divider
                                using (Pen divPen = new Pen(Color.FromArgb(isLight ? 45 : 35, isLight ? 0 : 255, isLight ? 0 : 255, isLight ? 0 : 255), 1f))
                                {
                                    gs.DrawLine(divPen, 0, rowY + rowH - 1, sheetW, rowY + rowH - 1);
                                }

                                // Clip to Windows 11 rounded pill corner matching DWMWCP_ROUND (8 DIP)
                                RectangleF pillDest = new RectangleF(padX, rowY + padY, w, h);
                                GraphicsState state = gs.Save();
                                using (GraphicsPath clipPath = CreatePillRoundedRect(pillDest, widget.SpxF(8.0f)))
                                {
                                    gs.SetClip(clipPath);
                                    gs.DrawImage(widget._gdipBmp, pillDest);
                                }
                                gs.Restore(state);

                                // Scene label on the right
                                Color lc = isLight ? Color.FromArgb(255, 42, 58, 82) : Color.FromArgb(255, 212, 224, 240);
                                using (Font lf = new Font("Segoe UI", 16f, FontStyle.Regular, GraphicsUnit.Pixel))
                                using (SolidBrush lb = new SolidBrush(lc))
                                {
                                    gs.DrawString(string.Format("{0}  ({1}px)", scenes[i], diffPx), lf, lb,
                                        padX + w + 18, rowY + padY + h * 0.35f);
                                }
                            }
                        }

                        string sheetPath = System.IO.Path.Combine(outDir, "pill_sheet_" + themeName + ".png");
                        sheet.Save(sheetPath, ImageFormat.Png);
                    }
                }
            }

            // Render semi-transparent tray icon badges across all 7 scenes
            int traySize = 64;
            int cellW = 84;
            using (Bitmap traySheet = new Bitmap(cellW * scenes.Length + 20, 180, PixelFormat.Format32bppArgb))
            {
                using (Graphics gt = Graphics.FromImage(traySheet))
                {
                    gt.SmoothingMode = SmoothingMode.AntiAlias;
                    gt.FillRectangle(new SolidBrush(Color.FromArgb(255, 230, 238, 248)), 0, 0, traySheet.Width, 90);
                    gt.FillRectangle(new SolidBrush(Color.FromArgb(255, 24, 30, 40)), 0, 90, traySheet.Width, 90);

                    for (int i = 0; i < scenes.Length; i++)
                    {
                        WeatherPayload wp = new WeatherPayload();
                        wp.Current = new CurrentWeather();
                        wp.Current.SceneKey = scenes[i];
                        wp.Current.Temperature = (i == 0 ? -5 : (i == 1 ? -8 : (i == 2 ? 6 : (i == 3 ? 14 : (i == 4 ? 24 : (i == 5 ? -12 : 3))))));

                        using (TrayIconHandle hLight = TrayIconRenderer.RenderTrayIcon(wp, false, "badge", true))
                        using (TrayIconHandle hDark = TrayIconRenderer.RenderTrayIcon(wp, false, "badge", false))
                        {
                            using (Bitmap ibLight = hLight.Icon.ToBitmap())
                            using (Bitmap ibDark = hDark.Icon.ToBitmap())
                            {
                                gt.DrawImage(ibLight, 14 + i * cellW, 13, traySize, traySize);
                                gt.DrawImage(ibDark, 14 + i * cellW, 103, traySize, traySize);
                            }
                        }
                    }
                }
                traySheet.Save(System.IO.Path.Combine(outDir, "tray_sheet.png"), ImageFormat.Png);
            }

            report.AppendLine(allPassed ? "RESULT: PASS" : "RESULT: FAIL");
            System.IO.File.WriteAllText(System.IO.Path.Combine(outDir, "pill_test_report.txt"), report.ToString(), System.Text.Encoding.UTF8);
            return allPassed ? 0 : 1;
        }

        private int MeasureSelfTestWidth()
        {
            float tempFontPx = SpxF(12.5f);
            float condFontPx = SpxF(10.2f);
            int textW = Spx(46);
            using (Bitmap tmp = new Bitmap(4, 4))
            using (Graphics g = Graphics.FromImage(tmp))
            {
                g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                using (Font fTemp = new Font("Segoe UI", tempFontPx, FontStyle.Bold, GraphicsUnit.Pixel))
                using (Font fCond = new Font("Microsoft YaHei UI", condFontPx, FontStyle.Bold, GraphicsUnit.Pixel))
                {
                    SizeF s1 = g.MeasureString(_tempText, fTemp, 400, StringFormat.GenericTypographic);
                    SizeF s2 = g.MeasureString(_condText, fCond, 400, StringFormat.GenericTypographic);
                    textW = (int)Math.Ceiling(Math.Max(s1.Width, s2.Width)) + Spx(6);
                }
            }
            int totalW = Spx(9) + Spx(26) + Spx(7) + textW + Spx(10);
            int minW = Spx(MinWidthDip);
            int maxW = Spx(MaxWidthDip);
            if (totalW < minW) totalW = minW;
            if (totalW > maxW) totalW = maxW;
            return totalW;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _animTimer.Stop();
                _animTimer.Dispose();
                ReleaseTextResources();
                ReleaseDibBuffer();
            }
            base.Dispose(disposing);
        }
    }
}
