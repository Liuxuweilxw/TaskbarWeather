using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace TaskbarWeather
{
    public class WeatherPopupForm : Form
    {
        [DllImport("dwmapi.dll", PreserveSig = true)]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        private static extern bool IsChild(IntPtr hWndParent, IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern uint GetDpiForWindow(IntPtr hwnd);

        [DllImport("user32.dll")]
        private static extern IntPtr MonitorFromPoint(POINT pt, uint dwFlags);

        [DllImport("shcore.dll")]
        private static extern int GetDpiForMonitor(IntPtr hmonitor, int dpiType, out uint dpiX, out uint dpiY);

        [DllImport("user32.dll")]
        private static extern int GetWindowLong(IntPtr hWnd, int nIndex);

        [DllImport("user32.dll")]
        private static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);

        [DllImport("user32.dll")]
        private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr hWnd);

        [DllImport("kernel32.dll")]
        private static extern bool SetProcessWorkingSetSize(IntPtr hProcess, IntPtr dwMinimumWorkingSetSize, IntPtr dwMaximumWorkingSetSize);

        [StructLayout(LayoutKind.Sequential)]
        private struct POINT
        {
            public int X;
            public int Y;
        }

        private const int WS_EX_TOOLWINDOW = 0x00000080;
        private const int WS_EX_TRANSPARENT = 0x00000020;
        private const int WS_EX_NOACTIVATE = 0x08000000;
        private const int GWL_EXSTYLE = -20;
        private const uint MONITOR_DEFAULTTONEAREST = 2;
        private const int MDT_EFFECTIVE_DPI = 0;
        private static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);
        private const uint SWP_NOSIZE = 0x0001;
        private const uint SWP_NOMOVE = 0x0002;
        private const uint SWP_NOZORDER = 0x0004;
        private const uint SWP_NOACTIVATE = 0x0010;
        private const uint SWP_FRAMECHANGED = 0x0020;
        private const uint SWP_SHOWWINDOW = 0x0040;
        private const int DWMWA_NCRENDERING_POLICY = 2;
        private const int DWMNCRP_ENABLED = 2;
        private const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;
        private const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;
        private const int DWMWCP_ROUND = 2;
        private const int DWMWA_BORDER_COLOR = 34;

        private const int LogicalWidth = 400;
        private const int LogicalHeight = 640;
        private const int PopupGap = 10;
        private const int CloseDelayAfterEnterMs = 260;
        private const int CloseDelayBeforeEnterMs = 450;

        private static readonly FieldInfo ControllerField =
            typeof(WebView2).GetField("_coreWebView2Controller", BindingFlags.Instance | BindingFlags.NonPublic);

        private readonly bool _debugMode;
        private readonly WebView2 _webView;
        private readonly Timer _mouseTimer;
        private readonly Timer _hideFailsafeTimer;
        private readonly Timer _suspendTimer;

        private CoreWebView2Environment _env;
        private Point _pendingShowPos;
        private Size _pendingShowSize;
        private double _pendingShowScale = 1.0;

        private bool _isWebViewReady;
        private bool _isPreloading;
        private bool _isInitializing;
        private bool _isSuspended;
        private bool _showAfterPreload;
        private Point _pendingAnchorPoint;
        private Rectangle _pendingAnchorRect;
        private Point _pendingAnchorClickPoint;
        private Point _anchorPoint;
        private Rectangle _anchorGraceRect;
        private bool _isPopupShown;
        private bool _isFadingOut;
        private bool _hasEnteredPopup;
        private bool _isPinned;
        private bool _waitForEnterOrDeactivate;
        private bool _pendingWaitForEnter;
        private bool _showWithoutActivateOnce;
        private bool _pendingActivate = true;
        private DateTime? _outsideSinceUtc;
        private string _initialPreviewScene;

        private WeatherPayload _pendingWeather;
        private AppConfig _pendingConfig;
        private bool _weatherDirty;
        private bool _configDirty;
        private string _themeMode = "system";

        public DateTime LastDeactivateHideUtc { get; private set; }

        public event Action RefreshRequested;
        public event Action<CityInfo> SelectCityRequested;
        public event Action<CityInfo> AddCityRequested;
        public event Action<CityInfo> RemoveCityRequested;
        public event Action<string> SearchCityRequested;
        public event Action AutoLocateRequested;
        public event Action ToggleUnitRequested;
        public event Action<string, string> PreviewSceneChanged;
        public event Action UiReady;

        public bool IsPopupShown
        {
            get { return _isPopupShown && !_isFadingOut && Visible; }
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= WS_EX_TOOLWINDOW;
                return cp;
            }
        }

        protected override bool ShowWithoutActivation
        {
            get { return _isPreloading || _showWithoutActivateOnce; }
        }

        public WeatherPopupForm(bool debugMode)
        {
            _debugMode = debugMode;
            LastDeactivateHideUtc = DateTime.MinValue;

            Text = "TaskbarWeather";
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            DoubleBuffered = true;
            StartPosition = FormStartPosition.Manual;
            bool useLight = IsEffectiveLightTheme();
            Color initBg = useLight ? Color.FromArgb(255, 243, 244, 248) : Color.FromArgb(255, 28, 30, 36);
            BackColor = initBg;
            Size = new Size(LogicalWidth, LogicalHeight);
            Opacity = 0.0;

            _webView = new WebView2();
            _webView.Dock = DockStyle.Fill;
            _webView.DefaultBackgroundColor = initBg;
            Controls.Add(_webView);

            _mouseTimer = new Timer();
            _mouseTimer.Interval = 40;
            _mouseTimer.Tick += OnMousePollTick;

            _hideFailsafeTimer = new Timer();
            _hideFailsafeTimer.Interval = 180;
            _hideFailsafeTimer.Tick += (s, e) =>
            {
                _hideFailsafeTimer.Stop();
                if (_isFadingOut)
                {
                    FinishHidePopup();
                }
            };

            _suspendTimer = new Timer();
            _suspendTimer.Interval = 3500;
            _suspendTimer.Tick += OnSuspendTimerTick;

            Deactivate += OnFormDeactivate;
        }

        public void SetInitialPreviewScene(string sceneKey)
        {
            _initialPreviewScene = sceneKey;
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            ApplyWin11Chrome();
        }

        private bool IsEffectiveLightTheme()
        {
            if (_themeMode == "light") return true;
            if (_themeMode == "dark") return false;
            return ConfigManager.IsTaskbarLightTheme();
        }

        private void ApplyWin11Chrome()
        {
            bool light = IsEffectiveLightTheme();
            Color surface = light ? Color.FromArgb(255, 243, 244, 248) : Color.FromArgb(255, 28, 30, 36);
            BackColor = surface;
            if (_webView != null)
            {
                _webView.DefaultBackgroundColor = surface;
            }

            try
            {
                int ncrp = DWMNCRP_ENABLED;
                DwmSetWindowAttribute(Handle, DWMWA_NCRENDERING_POLICY, ref ncrp, sizeof(int));
            }
            catch
            {
                // Ignore if unsupported
            }
            try
            {
                int darkMode = light ? 0 : 1;
                DwmSetWindowAttribute(Handle, DWMWA_USE_IMMERSIVE_DARK_MODE, ref darkMode, sizeof(int));
            }
            catch
            {
                // Ignore on older Windows
            }
            try
            {
                int cornerPref = DWMWCP_ROUND;
                DwmSetWindowAttribute(Handle, DWMWA_WINDOW_CORNER_PREFERENCE, ref cornerPref, sizeof(int));
            }
            catch
            {
                // Ignore on Windows 10
            }
            try
            {
                // Native subtle 1px Fluent stroke (COLORREF: 0x00BBGGRR)
                int borderColor = light
                    ? (208 | (213 << 8) | (222 << 16))
                    : (62 | (67 << 8) | (78 << 16));
                DwmSetWindowAttribute(Handle, DWMWA_BORDER_COLOR, ref borderColor, sizeof(int));
            }
            catch
            {
                // Ignore on Windows 10
            }
        }

        public void BeginSilentPreload()
        {
            if (_isInitializing || _isWebViewReady) return;
            _isPreloading = true;
            Rectangle wa = Screen.PrimaryScreen.WorkingArea;
            double scale = GetDpiScaleForPoint(new Point(wa.Left + wa.Width / 2, wa.Top + wa.Height / 2));
            _pendingShowScale = scale;
            int pw = (int)Math.Round(LogicalWidth * scale);
            int ph = (int)Math.Round(LogicalHeight * scale);
            Size = new Size(pw, ph);
            Location = new Point(wa.Right - pw - PopupGap, wa.Bottom - ph - PopupGap);
            Opacity = 0.0;
            Show();
            SetPreloadClickThrough(true);
            Task ignored = InitializeWebViewAsync();
        }

        private async Task InitializeWebViewAsync()
        {
            if (_isInitializing) return;
            _isInitializing = true;

            try
            {
                string userDataDir = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "TaskbarWeather",
                    "WebView2");
                if (!Directory.Exists(userDataDir))
                {
                    Directory.CreateDirectory(userDataDir);
                }

                string browserArgs =
                    "--disable-extensions " +
                    "--disable-background-networking " +
                    "--disable-component-update " +
                    "--disable-sync " +
                    "--disable-default-apps " +
                    "--disable-domain-reliability " +
                    "--disable-features=msWebOOUI,msPdfOOUI,msSmartScreenProtection,Translate,OptimizationHints " +
                    "--renderer-process-limit=1 " +
                    "--disk-cache-size=1048576 " +
                    "--media-cache-size=1048576 " +
                    "--js-flags=--max-old-space-size=64";
                CoreWebView2EnvironmentOptions envOptions =
                    new CoreWebView2EnvironmentOptions(browserArgs, null, null, false, null);
                _env = await CoreWebView2Environment.CreateAsync(null, userDataDir, envOptions);
                await _webView.EnsureCoreWebView2Async(_env);
                SyncWebViewScale(_pendingShowScale > 0 ? _pendingShowScale : GetDpiScale());

                CoreWebView2 core = _webView.CoreWebView2;
                core.Settings.AreDefaultContextMenusEnabled = _debugMode;
                core.Settings.AreDevToolsEnabled = _debugMode;
                core.Settings.IsStatusBarEnabled = false;
                core.Settings.IsZoomControlEnabled = false;
                core.Settings.AreBrowserAcceleratorKeysEnabled = _debugMode;
                core.Settings.IsPinchZoomEnabled = false;

                string uiDir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "ui");
                core.SetVirtualHostNameToFolderMapping(
                    "weather.local",
                    uiDir,
                    CoreWebView2HostResourceAccessKind.Allow);

                core.WebMessageReceived += OnWebMessageReceived;
                core.NavigationCompleted += OnNavigationCompleted;
                core.ProcessFailed += OnWebViewProcessFailed;

                core.Navigate("https://weather.local/index.html");
            }
            catch (Exception ex)
            {
                _isPreloading = false;
                MessageBox.Show(
                    "无法初始化 Edge WebView2 组件：\n" + ex.Message,
                    "任务栏天气",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
            }
            finally
            {
                _isInitializing = false;
            }
        }

        private void OnWebViewProcessFailed(object sender, CoreWebView2ProcessFailedEventArgs e)
        {
            if (e.ProcessFailedKind == CoreWebView2ProcessFailedKind.BrowserProcessExited ||
                e.ProcessFailedKind == CoreWebView2ProcessFailedKind.RenderProcessExited ||
                e.ProcessFailedKind == CoreWebView2ProcessFailedKind.RenderProcessUnresponsive)
            {
                _isWebViewReady = false;
                _isInitializing = false;
                _isSuspended = false;
                _weatherDirty = (_pendingWeather != null);
                _configDirty = (_pendingConfig != null);
            }
        }

        private void OnNavigationCompleted(object sender, CoreWebView2NavigationCompletedEventArgs e)
        {
            if (!_isWebViewReady && e.IsSuccess)
            {
                Timer fallback = new Timer();
                fallback.Interval = 350;
                fallback.Tick += (s, args) =>
                {
                    fallback.Stop();
                    fallback.Dispose();
                    if (!_isWebViewReady)
                    {
                        MarkUiReady();
                    }
                };
                fallback.Start();
            }
        }

        private void MarkUiReady()
        {
            if (_isWebViewReady) return;
            _isWebViewReady = true;

            if (_pendingConfig != null)
            {
                PushConfig(_pendingConfig);
            }
            if (_pendingWeather != null)
            {
                PushWeather(_pendingWeather);
            }
            if (!string.IsNullOrEmpty(_initialPreviewScene))
            {
                Dictionary<string, object> sceneMsg = new Dictionary<string, object>();
                sceneMsg["type"] = "setPreviewScene";
                sceneMsg["scene"] = _initialPreviewScene;
                PostJson(sceneMsg);
            }

            if (UiReady != null)
            {
                UiReady();
            }

            if (_showAfterPreload)
            {
                _showAfterPreload = false;
                _isPreloading = false;
                Hide();
                Rectangle targetRect = _pendingAnchorRect.IsEmpty
                    ? new Rectangle(_pendingAnchorPoint.X - 38, _pendingAnchorPoint.Y - 38, 76, 76)
                    : _pendingAnchorRect;
                Point clickPt = _pendingAnchorRect.IsEmpty ? _pendingAnchorPoint : _pendingAnchorClickPoint;
                ShowNearRect(targetRect, clickPt, _pendingActivate, _pendingWaitForEnter);
            }
            else if (_isPreloading)
            {
                _isPreloading = false;
                Hide();
                PushVisibility(false, false);
                _suspendTimer.Stop();
                _suspendTimer.Start();
            }
        }

        private void OnWebMessageReceived(object sender, CoreWebView2WebMessageReceivedEventArgs e)
        {
            try
            {
                JavaScriptSerializer serializer = CreateSerializer();
                string rawJson = e.WebMessageAsJson;
                Dictionary<string, object> msg = null;

                object parsed = serializer.DeserializeObject(rawJson);
                if (parsed is string)
                {
                    msg = serializer.Deserialize<Dictionary<string, object>>((string)parsed);
                }
                else
                {
                    msg = parsed as Dictionary<string, object>;
                }

                if (msg == null || !msg.ContainsKey("type")) return;
                string type = (msg["type"] ?? "").ToString();

                if (type == "ready")
                {
                    MarkUiReady();
                }
                else if (type == "hideComplete")
                {
                    if (_isFadingOut)
                    {
                        _hideFailsafeTimer.Stop();
                        FinishHidePopup();
                    }
                }
                else if (type == "refresh")
                {
                    if (RefreshRequested != null) RefreshRequested();
                }
                else if (type == "selectCity")
                {
                    CityInfo city = ParseCityMessage(msg);
                    if (city != null && SelectCityRequested != null) SelectCityRequested(city);
                }
                else if (type == "addCity")
                {
                    CityInfo city = ParseCityMessage(msg);
                    if (city != null && AddCityRequested != null) AddCityRequested(city);
                }
                else if (type == "removeCity")
                {
                    CityInfo city = ParseCityMessage(msg);
                    if (city != null && RemoveCityRequested != null) RemoveCityRequested(city);
                }
                else if (type == "searchCity")
                {
                    string q = msg.ContainsKey("query") && msg["query"] != null ? msg["query"].ToString() : "";
                    if (SearchCityRequested != null) SearchCityRequested(q);
                }
                else if (type == "autoLocate")
                {
                    if (AutoLocateRequested != null) AutoLocateRequested();
                }
                else if (type == "toggleUnit")
                {
                    if (ToggleUnitRequested != null) ToggleUnitRequested();
                }
                else if (type == "previewSceneChanged")
                {
                    string scene = msg.ContainsKey("scene") && msg["scene"] != null ? msg["scene"].ToString() : "";
                    string label = msg.ContainsKey("label") && msg["label"] != null ? msg["label"].ToString() : "";
                    if (PreviewSceneChanged != null) PreviewSceneChanged(scene, label);
                }
                else if (type == "setPinned")
                {
                    bool pinned = false;
                    if (msg.ContainsKey("pinned") && msg["pinned"] is bool)
                    {
                        pinned = (bool)msg["pinned"];
                    }
                    _isPinned = pinned;
                    if (_isPinned)
                    {
                        _outsideSinceUtc = null;
                    }
                }
                else if (type == "close")
                {
                    HideWithFade(false);
                }
            }
            catch
            {
                // Ignore malformed messages
            }
        }

        private CityInfo ParseCityMessage(Dictionary<string, object> msg)
        {
            if (!msg.ContainsKey("city")) return null;
            Dictionary<string, object> c = msg["city"] as Dictionary<string, object>;
            if (c == null) return null;
            string name = GetStr(c, "Name");
            if (string.IsNullOrEmpty(name)) name = GetStr(c, "name");
            if (string.IsNullOrEmpty(name)) return null;
            string admin = GetStr(c, "Admin");
            if (string.IsNullOrEmpty(admin)) admin = GetStr(c, "admin");
            string country = GetStr(c, "Country");
            if (string.IsNullOrEmpty(country)) country = GetStr(c, "country");

            double lat = GetDbl(c, "Latitude", GetDbl(c, "latitude", 0));
            double lon = GetDbl(c, "Longitude", GetDbl(c, "longitude", 0));
            return new CityInfo(name, admin, country, lat, lon);
        }

        public void ShowNearPoint(Point anchorPoint)
        {
            ShowNearPoint(anchorPoint, true, false);
        }

        public void ShowNearPoint(Point anchorPoint, bool activate)
        {
            ShowNearPoint(anchorPoint, activate, false);
        }

        public void ShowNearPoint(Point anchorPoint, bool activate, bool waitForEnterOrDeactivate)
        {
            ShowNearRect(new Rectangle(anchorPoint.X - 38, anchorPoint.Y - 38, 76, 76), anchorPoint, activate, waitForEnterOrDeactivate);
        }

        public void ShowNearRect(Rectangle anchorRect, Point clickPoint)
        {
            ShowNearRect(anchorRect, clickPoint, true, false);
        }

        public void ShowNearRect(Rectangle anchorRect, Point clickPoint, bool activate)
        {
            ShowNearRect(anchorRect, clickPoint, activate, false);
        }

        public void ShowNearRect(Rectangle anchorRect, Point clickPoint, bool activate, bool waitForEnterOrDeactivate)
        {
            Point anchorPoint = new Point(anchorRect.Left + anchorRect.Width / 2, anchorRect.Top + anchorRect.Height / 2);
            _anchorPoint = clickPoint;
            _anchorGraceRect = Rectangle.Inflate(anchorRect, 8, 8);
            _pendingActivate = activate;
            _pendingWaitForEnter = waitForEnterOrDeactivate;
            _suspendTimer.Stop();
            if (!_isWebViewReady)
            {
                _showAfterPreload = true;
                _pendingAnchorPoint = anchorPoint;
                _pendingAnchorRect = anchorRect;
                _pendingAnchorClickPoint = clickPoint;
                if (!_isInitializing)
                {
                    BeginSilentPreload();
                }
                return;
            }

            // If currently mid-hide, cancel hide and smoothly re-reveal
            if (_isFadingOut && Visible)
            {
                _hideFailsafeTimer.Stop();
                _isFadingOut = false;
                _isPopupShown = true;
                _outsideSinceUtc = null;
                ResumeWebViewIfNeeded();
                if (_configDirty && _pendingConfig != null)
                {
                    PushConfig(_pendingConfig);
                }
                if (_weatherDirty && _pendingWeather != null)
                {
                    PushWeather(_pendingWeather);
                }
                _hasEnteredPopup = Rectangle.Inflate(Bounds, 4, 4).Contains(Cursor.Position);
                _waitForEnterOrDeactivate = waitForEnterOrDeactivate && !_hasEnteredPopup;
                SetWindowPos(Handle, HWND_TOPMOST, 0, 0, 0, 0,
                    SWP_NOMOVE | SWP_NOSIZE | (activate ? SWP_SHOWWINDOW : SWP_NOACTIVATE));
                if (activate)
                {
                    BringToFront();
                    SetForegroundWindow(Handle);
                    Activate();
                }
                PushVisibility(true, true);
                _mouseTimer.Start();
                return;
            }

            if (_isPopupShown && Visible)
            {
                if (waitForEnterOrDeactivate)
                {
                    _waitForEnterOrDeactivate = !_hasEnteredPopup;
                    _outsideSinceUtc = null;
                }
                SetWindowPos(Handle, HWND_TOPMOST, 0, 0, 0, 0,
                    SWP_NOMOVE | SWP_NOSIZE | (activate ? SWP_SHOWWINDOW : SWP_NOACTIVATE));
                BringToFront();
                if (activate)
                {
                    SetForegroundWindow(Handle);
                    Activate();
                }
                return;
            }

            _isPreloading = false;
            Screen screen = Screen.FromPoint(anchorPoint);
            Rectangle wa = screen.WorkingArea;
            Rectangle full = screen.Bounds;

            double scale = GetDpiScaleForPoint(anchorPoint);
            _pendingShowScale = scale;
            int w = (int)Math.Round(LogicalWidth * scale);
            int h = (int)Math.Round(LogicalHeight * scale);
            if (w > wa.Width - 20) w = Math.Max(320, wa.Width - 20);
            if (h > wa.Height - 24) h = Math.Max(420, wa.Height - 24);

            int x = anchorPoint.X - w / 2;
            int y = wa.Bottom - h - PopupGap;

            if (wa.Top > full.Top && anchorPoint.Y <= wa.Top + 10)
            {
                y = wa.Top + PopupGap;
            }
            else if (wa.Left > full.Left && anchorPoint.X <= wa.Left + 10)
            {
                x = wa.Left + PopupGap;
                y = anchorPoint.Y - h / 2;
            }
            else if (wa.Right < full.Right && anchorPoint.X >= wa.Right - 10)
            {
                x = wa.Right - w - PopupGap;
                y = anchorPoint.Y - h / 2;
            }

            if (x < wa.Left + PopupGap) x = wa.Left + PopupGap;
            if (x + w > wa.Right - PopupGap) x = wa.Right - w - PopupGap;
            if (y < wa.Top + PopupGap) y = wa.Top + PopupGap;
            if (y + h > wa.Bottom - PopupGap) y = wa.Bottom - h - PopupGap;

            _pendingShowPos = new Point(x, y);
            _pendingShowSize = new Size(w, h);
            FinishShowPopup();
        }

        private void FinishShowPopup()
        {
            _isFadingOut = false;
            ResumeWebViewIfNeeded();

            SetPreloadClickThrough(false);
            Bounds = new Rectangle(_pendingShowPos, _pendingShowSize);
            Opacity = 1.0;

            _hasEnteredPopup = Rectangle.Inflate(Bounds, 4, 4).Contains(Cursor.Position);
            _waitForEnterOrDeactivate = _pendingWaitForEnter && !_hasEnteredPopup;
            _outsideSinceUtc = null;
            _isPopupShown = true;

            if (_configDirty && _pendingConfig != null)
            {
                PushConfig(_pendingConfig);
            }
            if (_weatherDirty && _pendingWeather != null)
            {
                PushWeather(_pendingWeather);
            }

            if (!Visible)
            {
                _showWithoutActivateOnce = !_pendingActivate;
                try
                {
                    Show();
                }
                finally
                {
                    _showWithoutActivateOnce = false;
                }
            }
            ApplyWin11Chrome();
            SyncWebViewScale(_pendingShowScale);
            SetWindowPos(Handle, HWND_TOPMOST, 0, 0, 0, 0,
                SWP_NOMOVE | SWP_NOSIZE | (_pendingActivate ? SWP_SHOWWINDOW : SWP_NOACTIVATE));
            BringToFront();
            if (_pendingActivate)
            {
                SetForegroundWindow(Handle);
                Activate();
            }

            PushVisibility(true, true);
            _mouseTimer.Start();
        }

        public void HideWithFade(bool fromDeactivate)
        {
            if (!_isPopupShown && !Visible) return;
            if (_isFadingOut) return;

            if (fromDeactivate)
            {
                LastDeactivateHideUtc = DateTime.UtcNow;
            }

            _mouseTimer.Stop();
            _outsideSinceUtc = null;

            if (!Visible)
            {
                FinishHidePopup();
                return;
            }

            _isFadingOut = true;
            Dictionary<string, object> msg = new Dictionary<string, object>();
            msg["type"] = "beginHide";
            PostJson(msg);

            _hideFailsafeTimer.Stop();
            _hideFailsafeTimer.Start();
        }

        private void FinishHidePopup()
        {
            _hideFailsafeTimer.Stop();
            _mouseTimer.Stop();
            _isFadingOut = false;
            _isPopupShown = false;
            _waitForEnterOrDeactivate = false;
            Hide();
            PushVisibility(false, false);
            _suspendTimer.Stop();
            _suspendTimer.Start();
        }

        private void OnSuspendTimerTick(object sender, EventArgs e)
        {
            _suspendTimer.Stop();
            Task ignored = SuspendWebViewAsync();
        }

        private async Task SuspendWebViewAsync()
        {
            if (_isPopupShown || Visible || _isPreloading || !_isWebViewReady ||
                _webView == null || _webView.CoreWebView2 == null)
            {
                return;
            }

            try
            {
                CoreWebView2Controller ctrl = GetController();
                if (ctrl != null)
                {
                    ctrl.IsVisible = false;
                }

                CoreWebView2 core = _webView.CoreWebView2;
                core.MemoryUsageTargetLevel = CoreWebView2MemoryUsageTargetLevel.Low;
                bool ok = await core.TrySuspendAsync();

                if (_isPopupShown || Visible)
                {
                    ResumeWebViewIfNeeded();
                    return;
                }

                _isSuspended = ok || core.IsSuspended;
                try
                {
                    SetProcessWorkingSetSize(
                        System.Diagnostics.Process.GetCurrentProcess().Handle,
                        new IntPtr(-1),
                        new IntPtr(-1));
                }
                catch
                {
                    // Best-effort working set trim
                }
            }
            catch
            {
                // Ignore if WebView2 does not support or is shutting down
            }
        }

        private void ResumeWebViewIfNeeded()
        {
            _suspendTimer.Stop();
            try
            {
                CoreWebView2Controller ctrl = GetController();
                if (ctrl != null && !ctrl.IsVisible)
                {
                    ctrl.IsVisible = true;
                }

                CoreWebView2 core = _webView != null ? _webView.CoreWebView2 : null;
                if (core != null)
                {
                    core.MemoryUsageTargetLevel = CoreWebView2MemoryUsageTargetLevel.Normal;
                    if (core.IsSuspended || _isSuspended)
                    {
                        core.Resume();
                    }
                }
            }
            catch
            {
                // Best-effort resume
            }
            _isSuspended = false;
        }

        private void OnMousePollTick(object sender, EventArgs e)
        {
            if (!_isPopupShown || _isFadingOut || !Visible)
            {
                _mouseTimer.Stop();
                return;
            }

            if (_isPinned)
            {
                _outsideSinceUtc = null;
                return;
            }

            Point cursor = Cursor.Position;
            Rectangle inflated = Rectangle.Inflate(Bounds, 4, 4);

            if (inflated.Contains(cursor))
            {
                _hasEnteredPopup = true;
                _waitForEnterOrDeactivate = false;
                _outsideSinceUtc = null;
                return;
            }

            Rectangle trayGrace = _anchorGraceRect.IsEmpty
                ? new Rectangle(_anchorPoint.X - 38, _anchorPoint.Y - 38, 76, 76)
                : _anchorGraceRect;
            Rectangle bridge = ComputeBridgeRect(trayGrace, inflated);

            if (trayGrace.Contains(cursor) || bridge.Contains(cursor))
            {
                _outsideSinceUtc = null;
                return;
            }

            if (_waitForEnterOrDeactivate && !_hasEnteredPopup)
            {
                _outsideSinceUtc = null;
                return;
            }

            if (!_outsideSinceUtc.HasValue)
            {
                _outsideSinceUtc = DateTime.UtcNow;
                return;
            }

            double outsideMs = (DateTime.UtcNow - _outsideSinceUtc.Value).TotalMilliseconds;
            int threshold = _hasEnteredPopup ? CloseDelayAfterEnterMs : CloseDelayBeforeEnterMs;
            if (outsideMs >= threshold)
            {
                HideWithFade(false);
            }
        }

        private static Rectangle ComputeBridgeRect(Rectangle tray, Rectangle popup)
        {
            if (popup.Bottom <= tray.Top)
            {
                int left = Math.Max(popup.Left, tray.Left - 24);
                int right = Math.Min(popup.Right, tray.Right + 24);
                if (right < left)
                {
                    left = Math.Min(popup.Left, tray.Left);
                    right = Math.Max(popup.Right, tray.Right);
                }
                int top = popup.Bottom - 8;
                int bottom = tray.Top + 8;
                return Rectangle.FromLTRB(left, top, right, bottom);
            }
            if (popup.Top >= tray.Bottom)
            {
                int left = Math.Max(popup.Left, tray.Left - 24);
                int right = Math.Min(popup.Right, tray.Right + 24);
                if (right < left)
                {
                    left = Math.Min(popup.Left, tray.Left);
                    right = Math.Max(popup.Right, tray.Right);
                }
                return Rectangle.FromLTRB(left, tray.Bottom - 8, right, popup.Top + 8);
            }
            if (popup.Right <= tray.Left)
            {
                int top = Math.Max(popup.Top, tray.Top - 24);
                int bottom = Math.Min(popup.Bottom, tray.Bottom + 24);
                if (bottom < top)
                {
                    top = Math.Min(popup.Top, tray.Top);
                    bottom = Math.Max(popup.Bottom, tray.Bottom);
                }
                return Rectangle.FromLTRB(popup.Right - 8, top, tray.Left + 8, bottom);
            }
            if (popup.Left >= tray.Right)
            {
                int top = Math.Max(popup.Top, tray.Top - 24);
                int bottom = Math.Min(popup.Bottom, tray.Bottom + 24);
                if (bottom < top)
                {
                    top = Math.Min(popup.Top, tray.Top);
                    bottom = Math.Max(popup.Bottom, tray.Bottom);
                }
                return Rectangle.FromLTRB(tray.Right - 8, top, popup.Left + 8, bottom);
            }
            return Rectangle.Empty;
        }

        private void OnFormDeactivate(object sender, EventArgs e)
        {
            if (_isPreloading || !_isPopupShown || _isFadingOut || _isPinned) return;

            IntPtr fg = GetForegroundWindow();
            if (fg == Handle || (fg != IntPtr.Zero && IsChild(Handle, fg)))
            {
                return;
            }

            HideWithFade(true);
        }

        private double GetDpiScaleForPoint(Point pt)
        {
            try
            {
                POINT winPt;
                winPt.X = pt.X;
                winPt.Y = pt.Y;
                IntPtr hMon = MonitorFromPoint(winPt, MONITOR_DEFAULTTONEAREST);
                if (hMon != IntPtr.Zero)
                {
                    uint dpiX = 0;
                    uint dpiY = 0;
                    if (GetDpiForMonitor(hMon, MDT_EFFECTIVE_DPI, out dpiX, out dpiY) == 0 && dpiX >= 72 && dpiX <= 480)
                    {
                        return dpiX / 96.0;
                    }
                }
            }
            catch
            {
                // Fallback to window DPI
            }
            return GetDpiScale();
        }

        private void SetPreloadClickThrough(bool enabled)
        {
            try
            {
                if (!IsHandleCreated) return;
                int ex = GetWindowLong(Handle, GWL_EXSTYLE);
                int mask = WS_EX_TRANSPARENT | WS_EX_NOACTIVATE;
                int next = enabled ? (ex | mask) : (ex & ~mask);
                if (next != ex)
                {
                    SetWindowLong(Handle, GWL_EXSTYLE, next);
                    SetWindowPos(Handle, IntPtr.Zero, 0, 0, 0, 0,
                        SWP_NOMOVE | SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE | SWP_FRAMECHANGED);
                }
            }
            catch
            {
                // Best-effort style toggle
            }
        }

        private CoreWebView2Controller GetController()
        {
            if (_webView == null || ControllerField == null) return null;
            return ControllerField.GetValue(_webView) as CoreWebView2Controller;
        }

        private void SyncWebViewScale(double targetScale)
        {
            try
            {
                if (_webView == null || _webView.CoreWebView2 == null) return;
                if (targetScale < 1.0) targetScale = 1.0;
                if (targetScale > 4.0) targetScale = 4.0;

                if (Math.Abs(_webView.ZoomFactor - 1.0) > 0.001)
                {
                    _webView.ZoomFactor = 1.0;
                }

                CoreWebView2Controller ctrl = GetController();
                if (ctrl == null) return;

                ctrl.BoundsMode = CoreWebView2BoundsMode.UseRawPixels;
                ctrl.ShouldDetectMonitorScaleChanges = false;
                if (Math.Abs(ctrl.RasterizationScale - targetScale) > 0.01)
                {
                    ctrl.RasterizationScale = targetScale;
                }
                ctrl.Bounds = new Rectangle(0, 0, _webView.Width, _webView.Height);
                ctrl.NotifyParentWindowPositionChanged();
            }
            catch
            {
                // Best-effort WebView2 DPI synchronization
            }
        }

        private double GetDpiScale()
        {
            try
            {
                uint dpi = GetDpiForWindow(Handle);
                if (dpi >= 72 && dpi <= 480)
                {
                    return dpi / 96.0;
                }
            }
            catch
            {
                // Fallback below
            }
            try
            {
                using (Graphics g = Graphics.FromHwnd(IntPtr.Zero))
                {
                    if (g.DpiX >= 72)
                    {
                        return g.DpiX / 96.0;
                    }
                }
            }
            catch
            {
                // Default 1.0
            }
            return 1.0;
        }

        public void PushWeather(WeatherPayload payload)
        {
            _pendingWeather = payload;
            _weatherDirty = true;
            if (!_isWebViewReady || _webView.CoreWebView2 == null || _isSuspended || (!_isPopupShown && !_isPreloading)) return;
            Dictionary<string, object> msg = new Dictionary<string, object>();
            msg["type"] = "weatherData";
            msg["data"] = payload;
            PostJson(msg);
            _weatherDirty = false;
        }

        public void PushConfig(AppConfig config)
        {
            _pendingConfig = config;
            _configDirty = true;
            if (config != null && !string.IsNullOrEmpty(config.ThemeMode))
            {
                _themeMode = config.ThemeMode;
            }
            if (IsHandleCreated)
            {
                ApplyWin11Chrome();
            }
            if (!_isWebViewReady || _webView.CoreWebView2 == null || _isSuspended || (!_isPopupShown && !_isPreloading)) return;
            Dictionary<string, object> msg = new Dictionary<string, object>();
            msg["type"] = "configUpdate";
            msg["config"] = config;
            msg["systemLightTheme"] = ConfigManager.IsTaskbarLightTheme();
            PostJson(msg);
            _configDirty = false;
        }

        public void PushSearchResults(string query, List<CityInfo> results)
        {
            if (!_isWebViewReady || _webView.CoreWebView2 == null) return;
            Dictionary<string, object> msg = new Dictionary<string, object>();
            msg["type"] = "searchResults";
            msg["query"] = query;
            msg["results"] = results;
            PostJson(msg);
        }

        public void PushStatus(string text, bool isError)
        {
            if (!_isWebViewReady || _webView.CoreWebView2 == null || _isSuspended || !_isPopupShown) return;
            Dictionary<string, object> msg = new Dictionary<string, object>();
            msg["type"] = "statusMessage";
            msg["text"] = text;
            msg["isError"] = isError;
            PostJson(msg);
        }

        public void PushVisibility(bool visible, bool animate)
        {
            if (!_isWebViewReady || _webView.CoreWebView2 == null) return;
            Dictionary<string, object> msg = new Dictionary<string, object>();
            msg["type"] = "visibility";
            msg["visible"] = visible;
            msg["animate"] = animate;
            PostJson(msg);
        }

        private void PostJson(object payload)
        {
            try
            {
                if (_webView != null && _webView.CoreWebView2 != null && !IsDisposed)
                {
                    string json = CreateSerializer().Serialize(payload);
                    _webView.CoreWebView2.PostWebMessageAsJson(json);
                }
            }
            catch
            {
                // Ignore if shutting down
            }
        }

        private static JavaScriptSerializer CreateSerializer()
        {
            JavaScriptSerializer s = new JavaScriptSerializer();
            s.MaxJsonLength = 4 * 1024 * 1024;
            return s;
        }

        private static string GetStr(Dictionary<string, object> d, string key)
        {
            if (d.ContainsKey(key) && d[key] != null) return d[key].ToString();
            return "";
        }

        private static int GetInt(Dictionary<string, object> d, string key, int fallback)
        {
            if (!d.ContainsKey(key) || d[key] == null) return fallback;
            object v = d[key];
            if (v is int) return (int)v;
            if (v is long) return (int)(long)v;
            int parsed;
            if (int.TryParse(v.ToString(), out parsed)) return parsed;
            return fallback;
        }

        private static double GetDbl(Dictionary<string, object> d, string key, double fallback)
        {
            if (!d.ContainsKey(key) || d[key] == null) return fallback;
            object v = d[key];
            if (v is double) return (double)v;
            if (v is int) return (double)(int)v;
            if (v is long) return (double)(long)v;
            if (v is decimal) return (double)(decimal)v;
            double parsed;
            if (double.TryParse(v.ToString(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out parsed))
            {
                return parsed;
            }
            return fallback;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _mouseTimer.Stop();
                _mouseTimer.Dispose();
                _hideFailsafeTimer.Stop();
                _hideFailsafeTimer.Dispose();
                _suspendTimer.Stop();
                _suspendTimer.Dispose();
                if (_webView != null)
                {
                    _webView.Dispose();
                }
            }
            base.Dispose(disposing);
        }
    }
}
