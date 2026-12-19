using System;
using System.Collections.Generic;
using System.Drawing;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Win32;

namespace TaskbarWeather
{
    public class TrayAppContext : ApplicationContext
    {
        private class SingleInstanceWindow : NativeWindow
        {
            private readonly uint _showPopupMsg;
            private readonly Action _onShow;

            public SingleInstanceWindow(uint showPopupMsg, Action onShow)
            {
                _showPopupMsg = showPopupMsg;
                _onShow = onShow;

                CreateParams cp = new CreateParams();
                cp.Caption = Program.IpcWindowTitle;
                cp.Parent = IntPtr.Zero;
                CreateHandle(cp);
            }

            protected override void WndProc(ref Message m)
            {
                if (_showPopupMsg != 0 && m.Msg == (int)_showPopupMsg)
                {
                    if (_onShow != null)
                    {
                        _onShow();
                    }
                    m.Result = IntPtr.Zero;
                    return;
                }
                base.WndProc(ref m);
            }
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct WIN32_RECT
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct NOTIFYICONIDENTIFIER
        {
            public uint cbSize;
            public IntPtr hWnd;
            public uint uID;
            public Guid guidItem;
        }

        [DllImport("shell32.dll", SetLastError = true)]
        private static extern int Shell_NotifyIconGetRect(ref NOTIFYICONIDENTIFIER identifier, out WIN32_RECT iconLocation);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr FindWindow(string lpClassName, string lpWindowName);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr FindWindowEx(IntPtr hwndParent, IntPtr hwndChildAfter, string lpszClass, string lpszWindow);

        [DllImport("user32.dll")]
        private static extern bool GetWindowRect(IntPtr hWnd, out WIN32_RECT lpRect);

        [DllImport("user32.dll")]
        private static extern uint GetDpiForWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern int GetSystemMetrics(int nIndex);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern uint RegisterWindowMessage(string lpString);

        private const int SM_CXSMICON = 49;
        private const int RefreshIntervalMs = 15 * 60 * 1000;

        private static readonly FieldInfo NotifyIdField =
            typeof(NotifyIcon).GetField("id", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly FieldInfo NotifyWindowField =
            typeof(NotifyIcon).GetField("window", BindingFlags.Instance | BindingFlags.NonPublic);

        private readonly WeatherService _weatherService;
        private readonly AppConfig _config;
        private readonly WeatherPopupWindow _popup;
        private readonly TaskbarWidgetForm _widget;
        private readonly SingleInstanceWindow _ipcWindow;
        private readonly NotifyIcon _notifyIcon;
        private readonly ContextMenuStrip _menu;
        private readonly Timer _refreshTimer;
        private readonly Timer _topMostTimer;
        private readonly Timer _hoverOpenTimer;
        private readonly Timer _trayHoverPollTimer;
        private readonly ToolStripMenuItem _styleBadgeItem;
        private readonly ToolStripMenuItem _styleIconItem;
        private readonly ToolStripMenuItem _themeSystemItem;
        private readonly ToolStripMenuItem _themeLightItem;
        private readonly ToolStripMenuItem _themeDarkItem;
        private readonly ToolStripMenuItem _widgetVisibleItem;
        private readonly ToolStripMenuItem _autoStartItem;

        private TrayIconHandle _currentIconHandle;
        private WeatherPayload _currentWeather;
        private string _previewScene;
        private string _previewLabel;
        private bool _isFetching;
        private int _searchSeq;
        private Point _lastAnchorPoint;
        private readonly bool _showOnStart;
        private bool _lastTaskbarLightTheme;
        private Point _hoverStartCursor;
        private Rectangle _hoverAnchorRect;
        private bool _hoverFromWidget;
        private DateTime _lastClickCloseUtc;
        private DateTime? _trayHoverSinceUtc;
        private IntPtr _cachedTrayIconHwnd;
        private uint _cachedTrayIconId;
        private bool _hasCachedTrayIconInfo;
        private Point _lastPollCursor = new Point(int.MinValue, int.MinValue);
        private Rectangle _cachedTaskbarRect;
        private int _taskbarRectTick;
        private string _lastTrayRenderSig;

        public TrayAppContext(bool showOnStart, bool debugMode, string initialScene)
        {
            _showOnStart = showOnStart;
            _previewScene = initialScene;
            _previewLabel = "";
            _weatherService = new WeatherService();
            _config = ConfigManager.LoadConfig();
            _currentWeather = ConfigManager.LoadCache();

            Rectangle wa = Screen.PrimaryScreen.WorkingArea;
            _lastAnchorPoint = new Point(wa.Right - 96, wa.Bottom);

            _popup = new WeatherPopupWindow(debugMode);
            if (!string.IsNullOrEmpty(initialScene))
            {
                _popup.SetInitialPreviewScene(initialScene);
            }
            _popup.RefreshRequested += OnRefreshRequested;
            _popup.SelectCityRequested += OnSelectCityRequested;
            _popup.AddCityRequested += OnAddCityRequested;
            _popup.RemoveCityRequested += OnRemoveCityRequested;
            _popup.SearchCityRequested += OnSearchCityRequested;
            _popup.AutoLocateRequested += OnAutoLocateRequested;
            _popup.ToggleUnitRequested += OnToggleUnitRequested;
            _popup.PreviewSceneChanged += OnPreviewSceneChanged;
            _popup.UiReady += OnUiReady;

            uint showPopupMsg = RegisterWindowMessage(Program.ShowPopupMessageName);
            _ipcWindow = new SingleInstanceWindow(showPopupMsg, delegate { ShowPopupAnchored(true); });

            _widget = new TaskbarWidgetForm(_config.WidgetX, _config.WidgetY);
            _widget.WidgetClicked += OnWidgetClicked;
            _widget.WidgetHovered += OnWidgetHovered;
            _widget.PositionChanged += OnWidgetPositionChanged;
            _widget.ContextMenuRequested += OnWidgetContextMenuRequested;

            ContextMenuStrip menu = new ContextMenuStrip();
            _menu = menu;
            ToolStripMenuItem showItem = new ToolStripMenuItem("显示天气详情");
            showItem.Click += (s, e) => ShowPopupAnchored();

            ToolStripMenuItem refreshItem = new ToolStripMenuItem("立即刷新");
            refreshItem.Click += (s, e) => OnRefreshRequested();

            _widgetVisibleItem = new ToolStripMenuItem("显示任务栏天气挂件");
            _widgetVisibleItem.CheckOnClick = false;
            _widgetVisibleItem.Checked = (_config.ShowTaskbarWidget != false);
            _widgetVisibleItem.Click += (s, e) => ToggleWidgetVisible();

            ToolStripMenuItem resetWidgetPosItem = new ToolStripMenuItem("重置挂件位置");
            resetWidgetPosItem.Click += (s, e) => ResetWidgetPosition();

            ToolStripMenuItem styleMenu = new ToolStripMenuItem("托盘图标样式");
            _styleBadgeItem = new ToolStripMenuItem("温度 + 天气图形");
            _styleBadgeItem.CheckOnClick = false;
            _styleBadgeItem.Checked = (_config.TrayStyle == "badge");
            _styleBadgeItem.Click += (s, e) => SetTrayStyle("badge");

            _styleIconItem = new ToolStripMenuItem("仅天气图形");
            _styleIconItem.CheckOnClick = false;
            _styleIconItem.Checked = (_config.TrayStyle == "icon");
            _styleIconItem.Click += (s, e) => SetTrayStyle("icon");

            styleMenu.DropDownItems.Add(_styleBadgeItem);
            styleMenu.DropDownItems.Add(_styleIconItem);

            ToolStripMenuItem themeMenu = new ToolStripMenuItem("外观主题");
            _themeSystemItem = new ToolStripMenuItem("跟随系统");
            _themeSystemItem.CheckOnClick = false;
            _themeSystemItem.Checked = (_config.ThemeMode == "system" || string.IsNullOrEmpty(_config.ThemeMode));
            _themeSystemItem.Click += (s, e) => SetThemeMode("system");

            _themeLightItem = new ToolStripMenuItem("浅色");
            _themeLightItem.CheckOnClick = false;
            _themeLightItem.Checked = (_config.ThemeMode == "light");
            _themeLightItem.Click += (s, e) => SetThemeMode("light");

            _themeDarkItem = new ToolStripMenuItem("深色");
            _themeDarkItem.CheckOnClick = false;
            _themeDarkItem.Checked = (_config.ThemeMode == "dark");
            _themeDarkItem.Click += (s, e) => SetThemeMode("dark");

            themeMenu.DropDownItems.Add(_themeSystemItem);
            themeMenu.DropDownItems.Add(_themeLightItem);
            themeMenu.DropDownItems.Add(_themeDarkItem);

            _autoStartItem = new ToolStripMenuItem("开机自动启动");
            _autoStartItem.CheckOnClick = false;
            _autoStartItem.Checked = _config.AutoStart;
            _autoStartItem.Click += (s, e) => ToggleAutoStart();

            ToolStripMenuItem exitItem = new ToolStripMenuItem("退出");
            exitItem.Click += (s, e) => ExitThread();

            menu.Items.Add(showItem);
            menu.Items.Add(refreshItem);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(_widgetVisibleItem);
            menu.Items.Add(resetWidgetPosItem);
            menu.Items.Add(styleMenu);
            menu.Items.Add(themeMenu);
            menu.Items.Add(_autoStartItem);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(exitItem);

            _notifyIcon = new NotifyIcon();
            _notifyIcon.ContextMenuStrip = menu;
            _notifyIcon.Visible = true;
            _notifyIcon.MouseClick += OnTrayMouseClick;
            _notifyIcon.MouseMove += OnTrayMouseMove;

            UpdateTrayVisuals();
            if (_config.ShowTaskbarWidget != false)
            {
                _widget.ShowWidget();
                _widget.UpdateWeather(_currentWeather, _config.UseFahrenheit, _previewScene, _previewLabel);
            }

            _popup.PushConfig(_config);
            if (_currentWeather != null)
            {
                _currentWeather.UseFahrenheit = _config.UseFahrenheit;
                _popup.PushWeather(_currentWeather);
            }

            if (_showOnStart)
            {
                ShowPopupAnchored(true);
            }

            _refreshTimer = new Timer();
            _refreshTimer.Interval = RefreshIntervalMs;
            _refreshTimer.Tick += (s, e) =>
            {
                Task ignored = RefreshWeatherAsync(_config.CurrentCity, false);
            };
            _refreshTimer.Start();

            _topMostTimer = new Timer();
            _topMostTimer.Interval = 3000;
            _topMostTimer.Tick += (s, e) =>
            {
                _widget.KeepOnTop();
            };
            if (_config.ShowTaskbarWidget != false)
            {
                _topMostTimer.Start();
            }

            SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;

            _hoverOpenTimer = new Timer();
            _hoverOpenTimer.Interval = 240;
            _hoverOpenTimer.Tick += OnHoverOpenTick;

            _trayHoverPollTimer = new Timer();
            _trayHoverPollTimer.Interval = 350;
            _trayHoverPollTimer.Tick += OnTrayHoverPollTick;
            _trayHoverPollTimer.Start();

            _lastClickCloseUtc = DateTime.MinValue;

            Task startupFetch = RefreshWeatherAsync(_config.CurrentCity, true);
        }

        private void ShowPopupAnchored()
        {
            ShowPopupAnchored(true, true);
        }

        private void ShowPopupAnchored(bool activate)
        {
            ShowPopupAnchored(activate, activate);
        }

        private void ShowPopupAnchored(bool activate, bool waitForEnter)
        {
            if (_widget != null && _widget.Visible)
            {
                Rectangle wb = _widget.Bounds;
                _popup.ShowNearRect(wb, new Point(wb.Left + wb.Width / 2, wb.Top + wb.Height / 2), activate, waitForEnter);
            }
            else
            {
                Rectangle iconRect;
                if (TryGetPromotedTrayIconRect(out iconRect))
                {
                    Point center = new Point(iconRect.Left + iconRect.Width / 2, iconRect.Top + iconRect.Height / 2);
                    _lastAnchorPoint = center;
                    _popup.ShowNearRect(iconRect, center, activate, waitForEnter);
                }
                else
                {
                    _popup.ShowNearPoint(_lastAnchorPoint, activate, waitForEnter);
                }
            }
        }

        private void OnUserPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
        {
            if (_popup == null) return;
            try
            {
                _popup.Dispatcher.BeginInvoke((Action)delegate
                {
                    bool lightNow = ConfigManager.IsTaskbarLightTheme();
                    if (lightNow != _lastTaskbarLightTheme)
                    {
                        _lastTaskbarLightTheme = lightNow;
                        UpdateTrayVisuals();
                        _widget.SyncTaskbarTheme();
                        _popup.PushConfig(_config);
                    }
                });
            }
            catch
            {
                // Ignore during shutdown
            }
        }

        private void OnWidgetHovered(Rectangle bounds, Point cursorPos)
        {
            if (_popup.IsPopupShown) return;
            if ((DateTime.UtcNow - _lastClickCloseUtc).TotalMilliseconds < 650 ||
                (DateTime.UtcNow - _popup.LastDeactivateHideUtc).TotalMilliseconds < 400)
            {
                return;
            }
            if (!_hoverOpenTimer.Enabled)
            {
                _hoverFromWidget = true;
                _hoverAnchorRect = bounds;
                _hoverStartCursor = cursorPos;
                _hoverOpenTimer.Start();
            }
        }

        private void OnTrayMouseMove(object sender, MouseEventArgs e)
        {
            if (_popup.IsPopupShown) return;
            if ((DateTime.UtcNow - _lastClickCloseUtc).TotalMilliseconds < 650 ||
                (DateTime.UtcNow - _popup.LastDeactivateHideUtc).TotalMilliseconds < 400)
            {
                return;
            }
            if (!_hoverOpenTimer.Enabled)
            {
                _hoverFromWidget = false;
                _hoverAnchorRect = Rectangle.Empty;
                _hoverStartCursor = Cursor.Position;
                _hoverOpenTimer.Start();
            }
        }

        private void OnHoverOpenTick(object sender, EventArgs e)
        {
            _hoverOpenTimer.Stop();
            if (_popup.IsPopupShown) return;
            if ((DateTime.UtcNow - _lastClickCloseUtc).TotalMilliseconds < 650 ||
                (DateTime.UtcNow - _popup.LastDeactivateHideUtc).TotalMilliseconds < 400)
            {
                return;
            }

            Point cur = Cursor.Position;
            bool stillHovering;
            if (_hoverFromWidget && !_hoverAnchorRect.IsEmpty)
            {
                stillHovering = Rectangle.Inflate(_hoverAnchorRect, 6, 6).Contains(cur);
            }
            else
            {
                stillHovering = Math.Abs(cur.X - _hoverStartCursor.X) <= 36 &&
                                Math.Abs(cur.Y - _hoverStartCursor.Y) <= 36;
            }
            if (!stillHovering) return;

            _lastAnchorPoint = cur;
            if (_hoverFromWidget && !_hoverAnchorRect.IsEmpty)
            {
                _popup.ShowNearRect(_hoverAnchorRect, cur, false);
            }
            else
            {
                _popup.ShowNearPoint(cur, false);
            }
        }

        private void OnWidgetClicked(Rectangle bounds, Point clickPos)
        {
            _hoverOpenTimer.Stop();
            _lastAnchorPoint = new Point(bounds.Left + bounds.Width / 2, bounds.Top + bounds.Height / 2);

            if (_popup.IsPopupShown)
            {
                _lastClickCloseUtc = DateTime.UtcNow;
                _popup.HideWithFade(false);
                return;
            }

            double msSinceDeactivate = (DateTime.UtcNow - _popup.LastDeactivateHideUtc).TotalMilliseconds;
            if (msSinceDeactivate < 320)
            {
                return;
            }

            _popup.ShowNearRect(bounds, clickPos, true);
        }

        private void OnWidgetPositionChanged(Point newPos)
        {
            _config.WidgetX = newPos.X;
            _config.WidgetY = newPos.Y;
            ConfigManager.SaveConfig(_config);
        }

        private void OnWidgetContextMenuRequested(Point screenPos)
        {
            _menu.Show(screenPos);
        }

        private void OnPreviewSceneChanged(string scene, string label)
        {
            _previewScene = string.IsNullOrEmpty(scene) ? null : scene;
            _previewLabel = label ?? "";
            _widget.UpdateWeather(_currentWeather, _config.UseFahrenheit, _previewScene, _previewLabel);
        }

        private void ToggleWidgetVisible()
        {
            bool next = (_config.ShowTaskbarWidget == false);
            _config.ShowTaskbarWidget = next;
            _widgetVisibleItem.Checked = next;
            ConfigManager.SaveConfig(_config);
            if (next)
            {
                _widget.ShowWidget();
                _widget.UpdateWeather(_currentWeather, _config.UseFahrenheit, _previewScene, _previewLabel);
                _topMostTimer.Start();
            }
            else
            {
                _topMostTimer.Stop();
                _widget.HideWidget();
            }
        }

        private void ResetWidgetPosition()
        {
            _config.WidgetX = null;
            _config.WidgetY = null;
            ConfigManager.SaveConfig(_config);
            _widget.ResetPosition();
            if (_config.ShowTaskbarWidget == false)
            {
                _config.ShowTaskbarWidget = true;
                _widgetVisibleItem.Checked = true;
                ConfigManager.SaveConfig(_config);
                _widget.ShowWidget();
                _topMostTimer.Start();
            }
        }

        private void OnUiReady()
        {
            _popup.PushConfig(_config);
            if (_currentWeather != null)
            {
                _currentWeather.UseFahrenheit = _config.UseFahrenheit;
                _popup.PushWeather(_currentWeather);
            }
        }

        private bool IsNearTaskbarBand(Point cur)
        {
            int nowTick = Environment.TickCount;
            bool rectStale = _cachedTaskbarRect.IsEmpty || unchecked(nowTick - _taskbarRectTick) >= 5000;

            if (!_cachedTaskbarRect.IsEmpty && Rectangle.Inflate(_cachedTaskbarRect, 48, 48).Contains(cur))
            {
                if (rectStale)
                {
                    RefreshTaskbarRect(nowTick);
                }
                return true;
            }

            Rectangle sb = Screen.FromPoint(cur).Bounds;
            bool nearEdge = (cur.X <= sb.Left + 120) || (cur.X >= sb.Right - 120) ||
                            (cur.Y <= sb.Top + 120) || (cur.Y >= sb.Bottom - 120);
            if (nearEdge && rectStale)
            {
                RefreshTaskbarRect(nowTick);
                return !_cachedTaskbarRect.IsEmpty
                    ? Rectangle.Inflate(_cachedTaskbarRect, 48, 48).Contains(cur)
                    : true;
            }
            return false;
        }

        private void RefreshTaskbarRect(int nowTick)
        {
            _taskbarRectTick = nowTick;
            try
            {
                IntPtr hTaskbar = FindWindow("Shell_TrayWnd", null);
                if (hTaskbar != IntPtr.Zero)
                {
                    WIN32_RECT rc;
                    if (GetWindowRect(hTaskbar, out rc) && rc.Right > rc.Left && rc.Bottom > rc.Top)
                    {
                        _cachedTaskbarRect = Rectangle.FromLTRB(rc.Left, rc.Top, rc.Right, rc.Bottom);
                        return;
                    }
                }
            }
            catch
            {
                // Ignore
            }
            _cachedTaskbarRect = Rectangle.Empty;
        }

        private bool TryGetPromotedTrayIconRect(out Rectangle rect)
        {
            rect = Rectangle.Empty;
            try
            {
                if (_notifyIcon == null) return false;

                if (!_hasCachedTrayIconInfo || _cachedTrayIconHwnd == IntPtr.Zero)
                {
                    if (NotifyIdField == null || NotifyWindowField == null) return false;
                    object idObj = NotifyIdField.GetValue(_notifyIcon);
                    NativeWindow nw = NotifyWindowField.GetValue(_notifyIcon) as NativeWindow;
                    if (idObj == null || nw == null || nw.Handle == IntPtr.Zero) return false;

                    _cachedTrayIconHwnd = nw.Handle;
                    _cachedTrayIconId = (uint)(int)idObj;
                    _hasCachedTrayIconInfo = true;
                }

                NOTIFYICONIDENTIFIER nii = new NOTIFYICONIDENTIFIER();
                nii.cbSize = (uint)Marshal.SizeOf(typeof(NOTIFYICONIDENTIFIER));
                nii.hWnd = _cachedTrayIconHwnd;
                nii.uID = _cachedTrayIconId;
                nii.guidItem = Guid.Empty;

                WIN32_RECT rc;
                int hr = Shell_NotifyIconGetRect(ref nii, out rc);
                if (hr != 0 || rc.Right <= rc.Left || rc.Bottom <= rc.Top)
                {
                    if (hr != 0)
                    {
                        _hasCachedTrayIconInfo = false;
                    }
                    return false;
                }

                // Avoid mistaking the overflow chevron ('^') for the promoted icon rect
                IntPtr hTaskbar = FindWindow("Shell_TrayWnd", null);
                if (hTaskbar != IntPtr.Zero)
                {
                    IntPtr hTray = FindWindowEx(hTaskbar, IntPtr.Zero, "TrayNotifyWnd", null);
                    if (hTray != IntPtr.Zero)
                    {
                        uint dpi = 96;
                        try { dpi = GetDpiForWindow(hTray); } catch { dpi = 96; }
                        double scale = (dpi >= 72 && dpi <= 480) ? (dpi / 96.0) : 1.0;
                        int chevronWidth = (int)Math.Round(22.0 * scale);
                        WIN32_RECT trayRc;
                        if (GetWindowRect(hTray, out trayRc) && rc.Left < trayRc.Left + chevronWidth)
                        {
                            return false;
                        }
                    }
                }

                rect = Rectangle.FromLTRB(rc.Left, rc.Top, rc.Right, rc.Bottom);
                return true;
            }
            catch
            {
                return false;
            }
        }

        private void OnTrayHoverPollTick(object sender, EventArgs e)
        {
            if (_popup.IsPopupShown ||
                (DateTime.UtcNow - _lastClickCloseUtc).TotalMilliseconds < 650 ||
                (DateTime.UtcNow - _popup.LastDeactivateHideUtc).TotalMilliseconds < 400)
            {
                _trayHoverSinceUtc = null;
                if (_trayHoverPollTimer.Interval != 350) _trayHoverPollTimer.Interval = 350;
                return;
            }

            Point cur = Cursor.Position;
            if (!_trayHoverSinceUtc.HasValue && cur == _lastPollCursor)
            {
                return;
            }
            _lastPollCursor = cur;

            if (!IsNearTaskbarBand(cur))
            {
                _trayHoverSinceUtc = null;
                if (_trayHoverPollTimer.Interval != 350) _trayHoverPollTimer.Interval = 350;
                return;
            }

            if (_trayHoverPollTimer.Interval != 80) _trayHoverPollTimer.Interval = 80;

            Rectangle iconRect;
            if (TryGetPromotedTrayIconRect(out iconRect) &&
                Rectangle.Inflate(iconRect, 4, 4).Contains(cur))
            {
                if (!_trayHoverSinceUtc.HasValue)
                {
                    _trayHoverSinceUtc = DateTime.UtcNow;
                }
                else if ((DateTime.UtcNow - _trayHoverSinceUtc.Value).TotalMilliseconds >= 220)
                {
                    _trayHoverSinceUtc = null;
                    _hoverOpenTimer.Stop();
                    _lastAnchorPoint = new Point(
                        iconRect.Left + iconRect.Width / 2,
                        iconRect.Top + iconRect.Height / 2);
                    _popup.ShowNearRect(iconRect, cur, false);
                }
            }
            else
            {
                _trayHoverSinceUtc = null;
            }
        }

        private void OnTrayMouseClick(object sender, MouseEventArgs e)
        {
            _hoverOpenTimer.Stop();
            _trayHoverSinceUtc = null;
            if (e.Button != MouseButtons.Left) return;

            Point cursor = Cursor.Position;
            _lastAnchorPoint = cursor;

            if (_popup.IsPopupShown)
            {
                _lastClickCloseUtc = DateTime.UtcNow;
                _popup.HideWithFade(false);
                return;
            }

            double msSinceDeactivate = (DateTime.UtcNow - _popup.LastDeactivateHideUtc).TotalMilliseconds;
            if (msSinceDeactivate < 320)
            {
                return;
            }

            Rectangle iconRect;
            if (TryGetPromotedTrayIconRect(out iconRect))
            {
                _popup.ShowNearRect(iconRect, cursor, true);
            }
            else
            {
                _popup.ShowNearPoint(cursor, true);
            }
        }

        private void OnRefreshRequested()
        {
            Task ignored = RefreshWeatherAsync(_config.CurrentCity, false);
        }

        private void OnSelectCityRequested(CityInfo city)
        {
            _config.CurrentCity = city;
            EnsureCitySaved(city);
            ConfigManager.SaveConfig(_config);
            _popup.PushConfig(_config);
            Task ignored = RefreshWeatherAsync(city, false);
        }

        private void OnAddCityRequested(CityInfo city)
        {
            EnsureCitySaved(city);
            _config.CurrentCity = city;
            ConfigManager.SaveConfig(_config);
            _popup.PushConfig(_config);
            Task ignored = RefreshWeatherAsync(city, false);
        }

        private void OnRemoveCityRequested(CityInfo city)
        {
            if (_config.SavedCities.Count <= 1)
            {
                _popup.PushStatus("至少保留一个城市", false);
                return;
            }

            for (int i = _config.SavedCities.Count - 1; i >= 0; i--)
            {
                CityInfo existing = _config.SavedCities[i];
                if (IsSameCity(existing, city))
                {
                    _config.SavedCities.RemoveAt(i);
                }
            }

            if (_config.SavedCities.Count == 0)
            {
                _config.SavedCities.Add(ConfigManager.DefaultCity());
            }

            bool currentRemoved = IsSameCity(_config.CurrentCity, city);
            if (currentRemoved)
            {
                _config.CurrentCity = _config.SavedCities[0];
            }

            ConfigManager.SaveConfig(_config);
            _popup.PushConfig(_config);
            if (currentRemoved)
            {
                Task ignored = RefreshWeatherAsync(_config.CurrentCity, false);
            }
        }

        private void OnSearchCityRequested(string query)
        {
            _searchSeq++;
            int seq = _searchSeq;
            Task ignored = PerformSearchAsync(query, seq);
        }

        private async Task PerformSearchAsync(string query, int seq)
        {
            List<CityInfo> results = await _weatherService.SearchCitiesAsync(query);
            if (seq != _searchSeq) return;
            _popup.PushSearchResults(query, results);
        }

        private void OnAutoLocateRequested()
        {
            Task ignored = PerformAutoLocateAsync();
        }

        private async Task PerformAutoLocateAsync()
        {
            _popup.PushStatus("正在自动定位...", false);
            CityInfo detected = await _weatherService.DetectCityByIpAsync();
            if (detected == null)
            {
                _popup.PushStatus("自动定位失败，请手动搜索城市", true);
                return;
            }
            EnsureCitySaved(detected);
            _config.CurrentCity = detected;
            ConfigManager.SaveConfig(_config);
            _popup.PushConfig(_config);
            _popup.PushStatus("已定位到 " + detected.Name, false);
            await RefreshWeatherAsync(detected, false);
        }

        private void OnToggleUnitRequested()
        {
            _config.UseFahrenheit = !_config.UseFahrenheit;
            ConfigManager.SaveConfig(_config);
            _popup.PushConfig(_config);
            if (_currentWeather != null)
            {
                _currentWeather.UseFahrenheit = _config.UseFahrenheit;
                _popup.PushWeather(_currentWeather);
            }
            UpdateTrayVisuals();
            _widget.UpdateWeather(_currentWeather, _config.UseFahrenheit, _previewScene, _previewLabel);
        }

        private void SetTrayStyle(string style)
        {
            _config.TrayStyle = style;
            _styleBadgeItem.Checked = (style == "badge");
            _styleIconItem.Checked = (style == "icon");
            ConfigManager.SaveConfig(_config);
            UpdateTrayVisuals();
            _widget.UpdateWeather(_currentWeather, _config.UseFahrenheit, _previewScene, _previewLabel);
        }

        private void SetThemeMode(string mode)
        {
            if (mode != "light" && mode != "dark") mode = "system";
            _config.ThemeMode = mode;
            _themeSystemItem.Checked = (mode == "system");
            _themeLightItem.Checked = (mode == "light");
            _themeDarkItem.Checked = (mode == "dark");
            ConfigManager.SaveConfig(_config);
            _popup.PushConfig(_config);
        }

        private void ToggleAutoStart()
        {
            bool next = !_config.AutoStart;
            ConfigManager.SetAutoStart(next);
            _config.AutoStart = ConfigManager.IsAutoStartEnabled();
            _autoStartItem.Checked = _config.AutoStart;
            ConfigManager.SaveConfig(_config);
        }

        private async Task RefreshWeatherAsync(CityInfo city, bool silent)
        {
            if (_isFetching) return;
            _isFetching = true;

            if (!silent)
            {
                _popup.PushStatus("正在更新天气...", false);
            }

            try
            {
                WeatherPayload payload = await _weatherService.FetchWeatherAsync(city, _config.UseFahrenheit);
                _currentWeather = payload;
                ConfigManager.SaveCache(payload);
                UpdateTrayVisuals();
                _widget.UpdateWeather(_currentWeather, _config.UseFahrenheit, _previewScene, _previewLabel);
                _popup.PushWeather(payload);
                if (!silent)
                {
                    _popup.PushStatus("已更新", false);
                }
            }
            catch
            {
                if (_currentWeather != null)
                {
                    _currentWeather.IsCached = true;
                    _currentWeather.Error = "网络异常，显示缓存数据";
                    _popup.PushWeather(_currentWeather);
                }
                _popup.PushStatus("天气刷新失败，请检查网络连接", true);
            }
            finally
            {
                _isFetching = false;
            }
        }

        private void UpdateTrayVisuals()
        {
            bool lightNow = ConfigManager.IsTaskbarLightTheme();
            _lastTaskbarLightTheme = lightNow;

            bool hasTemp = (_currentWeather != null && _currentWeather.Current != null);
            int tempVal = hasTemp
                ? (int)Math.Round(TempHelper.ToDisplay(_currentWeather.Current.Temperature, _config.UseFahrenheit), MidpointRounding.AwayFromZero)
                : -9999;
            string sceneKey = hasTemp ? (_currentWeather.Current.SceneKey ?? "cloudy") : "cloudy";
            int smIcon = 32;
            try
            {
                smIcon = GetSystemMetrics(SM_CXSMICON);
            }
            catch
            {
                smIcon = 32;
            }
            string sig = string.Format("{0}|{1}|{2}|{3}|{4}", tempVal, sceneKey, _config.TrayStyle, lightNow ? "L" : "D", smIcon);
            if (sig == _lastTrayRenderSig && _currentIconHandle != null)
            {
                return;
            }
            _lastTrayRenderSig = sig;

            TrayIconHandle nextHandle = TrayIconRenderer.RenderTrayIcon(
                _currentWeather, _config.UseFahrenheit, _config.TrayStyle, _lastTaskbarLightTheme);
            TrayIconHandle oldHandle = _currentIconHandle;
            _currentIconHandle = nextHandle;
            _notifyIcon.Icon = nextHandle.Icon;
            if (oldHandle != null)
            {
                oldHandle.Dispose();
            }

            // Suppress plain-text tooltip so hover displays the live animated weather popup cleanly
            _notifyIcon.Text = "";
        }

        private void EnsureCitySaved(CityInfo city)
        {
            for (int i = 0; i < _config.SavedCities.Count; i++)
            {
                if (IsSameCity(_config.SavedCities[i], city))
                {
                    return;
                }
            }
            _config.SavedCities.Add(new CityInfo(city.Name, city.Admin, city.Country, city.Latitude, city.Longitude));
        }

        private static bool IsSameCity(CityInfo a, CityInfo b)
        {
            if (a == null || b == null) return false;
            return Math.Abs(a.Latitude - b.Latitude) < 0.08 &&
                   Math.Abs(a.Longitude - b.Longitude) < 0.08;
        }

        protected override void ExitThreadCore()
        {
            SystemEvents.UserPreferenceChanged -= OnUserPreferenceChanged;

            _refreshTimer.Stop();
            _refreshTimer.Dispose();

            _topMostTimer.Stop();
            _topMostTimer.Dispose();

            _hoverOpenTimer.Stop();
            _hoverOpenTimer.Dispose();

            _trayHoverPollTimer.Stop();
            _trayHoverPollTimer.Dispose();

            if (_ipcWindow != null)
            {
                _ipcWindow.DestroyHandle();
            }

            _widget.Dispose();

            _notifyIcon.Visible = false;
            _notifyIcon.Dispose();

            if (_currentIconHandle != null)
            {
                _currentIconHandle.Dispose();
                _currentIconHandle = null;
            }

            _popup.Dispose();
            if (System.Windows.Application.Current != null)
            {
                try { System.Windows.Application.Current.Shutdown(); } catch { }
            }
            base.ExitThreadCore();
        }
    }
}
