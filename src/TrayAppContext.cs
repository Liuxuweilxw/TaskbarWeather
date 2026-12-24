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
        private readonly DesktopWidgetWindow _desktopCard;
        private readonly SingleInstanceWindow _ipcWindow;
        private readonly NotifyIcon _notifyIcon;
        private readonly ContextMenuStrip _menu;
        private readonly Timer _refreshTimer;

        private readonly ToolStripMenuItem _cardShowItem;
        private readonly ToolStripMenuItem _cardSmallItem;
        private readonly ToolStripMenuItem _cardMediumItem;
        private readonly ToolStripMenuItem _cardLargeItem;
        private readonly ToolStripMenuItem _cardGlassItem;
        private readonly ToolStripMenuItem _cardMinimalItem;
        private readonly ToolStripMenuItem _cardDesktopLayerItem;
        private readonly ToolStripMenuItem _cardTopMostItem;
        private readonly ToolStripMenuItem _cardLockItem;

        private readonly ToolStripMenuItem _styleBadgeItem;
        private readonly ToolStripMenuItem _styleIconItem;
        private readonly ToolStripMenuItem _themeSystemItem;
        private readonly ToolStripMenuItem _themeLightItem;
        private readonly ToolStripMenuItem _themeDarkItem;
        private readonly ToolStripMenuItem _autoStartItem;

        private TrayIconHandle _currentIconHandle;
        private WeatherPayload _currentWeather;
        private string _previewScene;
        private string _previewLabel;
        private bool _isFetching;
        private int _searchSeq;
        private Point _lastAnchorPoint;
        private bool _lastTaskbarLightTheme;
        private DateTime _lastClickCloseUtc;
        private IntPtr _cachedTrayIconHwnd;
        private uint _cachedTrayIconId;
        private bool _hasCachedTrayIconInfo;
        private string _lastTrayRenderSig;
        private string _lastTrayTooltip;

        public TrayAppContext(bool explicitShow, bool silentStart, bool debugMode, string initialScene)
        {
            _previewScene = initialScene;
            _previewLabel = "";
            _weatherService = new WeatherService();
            _config = ConfigManager.LoadConfig();
            _currentWeather = ConfigManager.LoadCache();
            _lastTaskbarLightTheme = ConfigManager.IsTaskbarLightTheme();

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
            _popup.ThemeChanged += SetThemeMode;
            _popup.TrayStyleChanged += SetTrayStyle;
            _popup.AutoStartToggled += ToggleAutoStart;
            _popup.ShowDesktopCardToggled += ToggleDesktopCardVisible;
            _popup.DesktopCardSizeChanged += SetDesktopCardSize;
            _popup.DesktopCardStyleChanged += SetDesktopCardStyle;
            _popup.DesktopCardTopMostToggled += ToggleDesktopCardTopMost;
            _popup.DesktopCardLockedToggled += ToggleDesktopCardLocked;
            _popup.DesktopCardResetPositionRequested += ResetDesktopCardPosition;
            _popup.UiReady += OnUiReady;

            _desktopCard = new DesktopWidgetWindow();
            _desktopCard.SizeChangedByUser += SetDesktopCardSize;
            _desktopCard.StyleChangedByUser += SetDesktopCardStyle;
            _desktopCard.ThemeChangedByUser += SetThemeMode;
            _desktopCard.TopMostChangedByUser += SetDesktopCardTopMost;
            _desktopCard.LockedChangedByUser += SetDesktopCardLocked;
            _desktopCard.PositionChanged += OnDesktopCardPositionChanged;
            _desktopCard.OpenDetailsRequested += OnDesktopCardOpenDetails;
            _desktopCard.RefreshRequested += OnRefreshRequested;
            _desktopCard.SelectCityRequested += OnSelectCityRequested;
            _desktopCard.HideRequested += delegate { SetShowDesktopCard(false); };

            uint showPopupMsg = RegisterWindowMessage(Program.ShowPopupMessageName);
            _ipcWindow = new SingleInstanceWindow(showPopupMsg, delegate { ShowPopupAnchored(true, true); });

            ContextMenuStrip menu = new ContextMenuStrip();
            _menu = menu;

            ToolStripMenuItem showItem = new ToolStripMenuItem("显示天气详情");
            showItem.Click += delegate { ShowPopupAnchored(true, true); };

            ToolStripMenuItem refreshItem = new ToolStripMenuItem("立即刷新");
            refreshItem.Click += delegate { OnRefreshRequested(); };

            ToolStripMenuItem cardMenu = new ToolStripMenuItem("桌面卡片");
            _cardShowItem = new ToolStripMenuItem("显示桌面卡片");
            _cardShowItem.Click += delegate { ToggleDesktopCardVisible(); };
            _cardSmallItem = new ToolStripMenuItem("尺寸：小号 (1×1)");
            _cardSmallItem.Click += delegate { SetDesktopCardSize(WidgetCardSize.Small); };
            _cardMediumItem = new ToolStripMenuItem("尺寸：中号 (2×1)");
            _cardMediumItem.Click += delegate { SetDesktopCardSize(WidgetCardSize.Medium); };
            _cardLargeItem = new ToolStripMenuItem("尺寸：大号 (2×2)");
            _cardLargeItem.Click += delegate { SetDesktopCardSize(WidgetCardSize.Large); };
            _cardGlassItem = new ToolStripMenuItem("风格：磨砂玻璃 (Glass)");
            _cardGlassItem.Click += delegate { SetDesktopCardStyle(WidgetCardStyle.Glass); };
            _cardMinimalItem = new ToolStripMenuItem("风格：极简纯色 (Minimal)");
            _cardMinimalItem.Click += delegate { SetDesktopCardStyle(WidgetCardStyle.Minimal); };
            _cardDesktopLayerItem = new ToolStripMenuItem("层级：贴附桌面壁纸层");
            _cardDesktopLayerItem.Click += delegate { SetDesktopCardTopMost(false); };
            _cardTopMostItem = new ToolStripMenuItem("层级：置顶悬浮");
            _cardTopMostItem.Click += delegate { SetDesktopCardTopMost(true); };
            _cardLockItem = new ToolStripMenuItem("锁定位置");
            _cardLockItem.Click += delegate { ToggleDesktopCardLocked(); };
            ToolStripMenuItem cardResetPosItem = new ToolStripMenuItem("重置到右上角");
            cardResetPosItem.Click += delegate { ResetDesktopCardPosition(); };

            cardMenu.DropDownItems.Add(_cardShowItem);
            cardMenu.DropDownItems.Add(new ToolStripSeparator());
            cardMenu.DropDownItems.Add(_cardSmallItem);
            cardMenu.DropDownItems.Add(_cardMediumItem);
            cardMenu.DropDownItems.Add(_cardLargeItem);
            cardMenu.DropDownItems.Add(new ToolStripSeparator());
            cardMenu.DropDownItems.Add(_cardGlassItem);
            cardMenu.DropDownItems.Add(_cardMinimalItem);
            cardMenu.DropDownItems.Add(new ToolStripSeparator());
            cardMenu.DropDownItems.Add(_cardDesktopLayerItem);
            cardMenu.DropDownItems.Add(_cardTopMostItem);
            cardMenu.DropDownItems.Add(_cardLockItem);
            cardMenu.DropDownItems.Add(cardResetPosItem);

            ToolStripMenuItem styleMenu = new ToolStripMenuItem("托盘图标样式");
            _styleBadgeItem = new ToolStripMenuItem("温度 + 天气图形");
            _styleBadgeItem.Click += delegate { SetTrayStyle("badge"); };
            _styleIconItem = new ToolStripMenuItem("仅天气图形");
            _styleIconItem.Click += delegate { SetTrayStyle("icon"); };
            styleMenu.DropDownItems.Add(_styleBadgeItem);
            styleMenu.DropDownItems.Add(_styleIconItem);

            ToolStripMenuItem themeMenu = new ToolStripMenuItem("外观主题");
            _themeSystemItem = new ToolStripMenuItem("跟随系统");
            _themeSystemItem.Click += delegate { SetThemeMode("system"); };
            _themeLightItem = new ToolStripMenuItem("浅色");
            _themeLightItem.Click += delegate { SetThemeMode("light"); };
            _themeDarkItem = new ToolStripMenuItem("深色");
            _themeDarkItem.Click += delegate { SetThemeMode("dark"); };
            themeMenu.DropDownItems.Add(_themeSystemItem);
            themeMenu.DropDownItems.Add(_themeLightItem);
            themeMenu.DropDownItems.Add(_themeDarkItem);

            _autoStartItem = new ToolStripMenuItem("开机自动启动");
            _autoStartItem.Click += delegate { ToggleAutoStart(); };

            ToolStripMenuItem exitItem = new ToolStripMenuItem("退出");
            exitItem.Click += delegate { ExitThread(); };

            menu.Items.Add(showItem);
            menu.Items.Add(refreshItem);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(cardMenu);
            menu.Items.Add(styleMenu);
            menu.Items.Add(themeMenu);
            menu.Items.Add(_autoStartItem);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(exitItem);

            _notifyIcon = new NotifyIcon();
            _notifyIcon.ContextMenuStrip = menu;
            _notifyIcon.Visible = true;
            _notifyIcon.MouseClick += OnTrayMouseClick;

            SyncMenuChecks();
            UpdateTrayVisuals();

            bool showCard = (_config.ShowDesktopCard != false);
            if (showCard)
            {
                _desktopCard.ShowWidget(_config, _currentWeather, _previewScene, _previewLabel);
            }

            _popup.PushConfig(_config);
            if (_currentWeather != null)
            {
                _currentWeather.UseFahrenheit = _config.UseFahrenheit;
                _popup.PushWeather(_currentWeather);
            }

            if (explicitShow || (!showCard && !silentStart))
            {
                ShowPopupAnchored(true, true);
            }

            _refreshTimer = new Timer();
            _refreshTimer.Interval = RefreshIntervalMs;
            _refreshTimer.Tick += delegate
            {
                Task ignored = RefreshWeatherAsync(_config.CurrentCity, false);
            };
            _refreshTimer.Start();

            SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;

            _lastClickCloseUtc = DateTime.MinValue;

            Task startupFetch = RefreshWeatherAsync(_config.CurrentCity, true);
        }

        private void SyncMenuChecks()
        {
            bool showCard = (_config.ShowDesktopCard != false);
            _cardShowItem.Checked = showCard;
            _cardSmallItem.Checked = (_config.DesktopCardSize == WidgetCardSize.Small);
            _cardMediumItem.Checked = (_config.DesktopCardSize == WidgetCardSize.Medium);
            _cardLargeItem.Checked = (_config.DesktopCardSize == WidgetCardSize.Large);
            _cardGlassItem.Checked = (_config.DesktopCardStyle == WidgetCardStyle.Glass);
            _cardMinimalItem.Checked = (_config.DesktopCardStyle == WidgetCardStyle.Minimal);
            _cardDesktopLayerItem.Checked = !_config.DesktopCardTopMost;
            _cardTopMostItem.Checked = _config.DesktopCardTopMost;
            _cardLockItem.Checked = _config.DesktopCardLocked;

            _styleBadgeItem.Checked = (_config.TrayStyle == "badge");
            _styleIconItem.Checked = (_config.TrayStyle == "icon");

            string tm = string.IsNullOrEmpty(_config.ThemeMode) ? "system" : _config.ThemeMode;
            _themeSystemItem.Checked = (tm == "system");
            _themeLightItem.Checked = (tm == "light");
            _themeDarkItem.Checked = (tm == "dark");

            _autoStartItem.Checked = _config.AutoStart;
        }

        private void ShowPopupAnchored(bool activate, bool waitForEnter)
        {
            Rectangle iconRect;
            if (TryGetPromotedTrayIconRect(out iconRect))
            {
                Point center = new Point(iconRect.Left + iconRect.Width / 2, iconRect.Top + iconRect.Height / 2);
                _lastAnchorPoint = center;
                _popup.ShowNearRect(iconRect, center, activate, waitForEnter);
            }
            else if (_desktopCard != null && _desktopCard.IsWidgetShown)
            {
                Rectangle cb = _desktopCard.GetVisibleCardRect();
                _popup.ShowNearRect(cb, new Point(cb.Left + cb.Width / 2, cb.Top + cb.Height / 2), activate, waitForEnter);
            }
            else
            {
                _popup.ShowNearPoint(_lastAnchorPoint, activate, waitForEnter);
            }
        }

        private void OnDesktopCardOpenDetails(Rectangle cardBounds)
        {
            if (cardBounds.Width > 0 && cardBounds.Height > 0)
            {
                _popup.ShowNearRect(cardBounds, new Point(cardBounds.Left + cardBounds.Width / 2, cardBounds.Top + cardBounds.Height / 2), true, true);
            }
            else
            {
                ShowPopupAnchored(true, true);
            }
        }

        private void OnUserPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
        {
            if (_popup == null) return;
            try
            {
                _popup.Dispatcher.BeginInvoke((Action)delegate
                {
                    WallpaperBackdrop.InvalidateCache();
                    bool lightNow = ConfigManager.IsTaskbarLightTheme();
                    if (lightNow != _lastTaskbarLightTheme)
                    {
                        _lastTaskbarLightTheme = lightNow;
                        UpdateTrayVisuals();
                    }
                    _desktopCard.RefreshWallpaperBackdrop();
                    _desktopCard.PushConfig(_config);
                    _popup.PushConfig(_config);
                });
            }
            catch
            {
                // Ignore during shutdown
            }
        }

        private void OnDesktopCardPositionChanged(int x, int y)
        {
            _config.DesktopCardX = x;
            _config.DesktopCardY = y;
            ConfigManager.SaveConfig(_config);
        }

        private void OnPreviewSceneChanged(string scene, string label)
        {
            _previewScene = string.IsNullOrEmpty(scene) ? null : scene;
            _previewLabel = label ?? "";
            _desktopCard.PushWeather(_currentWeather, _previewScene, _previewLabel);
        }

        private void ToggleDesktopCardVisible()
        {
            SetShowDesktopCard(_config.ShowDesktopCard == false);
        }

        private void SetShowDesktopCard(bool show)
        {
            _config.ShowDesktopCard = show;
            ConfigManager.SaveConfig(_config);
            SyncMenuChecks();
            if (show)
            {
                _desktopCard.ShowWidget(_config, _currentWeather, _previewScene, _previewLabel);
            }
            else
            {
                _desktopCard.HideWidget();
            }
            _popup.PushConfig(_config);
        }

        private void SetDesktopCardSize(WidgetCardSize size)
        {
            _config.DesktopCardSize = size;
            ConfigManager.SaveConfig(_config);
            SyncMenuChecks();
            _desktopCard.PushConfig(_config);
            _popup.PushConfig(_config);
        }

        private void SetDesktopCardStyle(WidgetCardStyle style)
        {
            _config.DesktopCardStyle = style;
            ConfigManager.SaveConfig(_config);
            SyncMenuChecks();
            _desktopCard.PushConfig(_config);
            _popup.PushConfig(_config);
        }

        private void ToggleDesktopCardTopMost()
        {
            SetDesktopCardTopMost(!_config.DesktopCardTopMost);
        }

        private void SetDesktopCardTopMost(bool topMost)
        {
            _config.DesktopCardTopMost = topMost;
            ConfigManager.SaveConfig(_config);
            SyncMenuChecks();
            _desktopCard.PushConfig(_config);
            _popup.PushConfig(_config);
        }

        private void ToggleDesktopCardLocked()
        {
            SetDesktopCardLocked(!_config.DesktopCardLocked);
        }

        private void SetDesktopCardLocked(bool locked)
        {
            _config.DesktopCardLocked = locked;
            ConfigManager.SaveConfig(_config);
            SyncMenuChecks();
            _desktopCard.PushConfig(_config);
            _popup.PushConfig(_config);
        }

        private void ResetDesktopCardPosition()
        {
            _config.DesktopCardX = null;
            _config.DesktopCardY = null;
            _config.ShowDesktopCard = true;
            ConfigManager.SaveConfig(_config);
            SyncMenuChecks();
            if (!_desktopCard.IsWidgetShown)
            {
                _desktopCard.ShowWidget(_config, _currentWeather, _previewScene, _previewLabel);
            }
            else
            {
                _desktopCard.ResetPosition();
            }
            _popup.PushConfig(_config);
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

        private void OnTrayMouseClick(object sender, MouseEventArgs e)
        {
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
            _desktopCard.PushConfig(_config);
            Task ignored = RefreshWeatherAsync(city, false);
        }

        private void OnAddCityRequested(CityInfo city)
        {
            EnsureCitySaved(city);
            _config.CurrentCity = city;
            ConfigManager.SaveConfig(_config);
            _popup.PushConfig(_config);
            _desktopCard.PushConfig(_config);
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
            _desktopCard.PushConfig(_config);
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
            _desktopCard.PushConfig(_config);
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
            _desktopCard.PushConfig(_config);
            _desktopCard.PushWeather(_currentWeather, _previewScene, _previewLabel);
        }

        private void SetTrayStyle(string style)
        {
            _config.TrayStyle = (style == "icon") ? "icon" : "badge";
            ConfigManager.SaveConfig(_config);
            SyncMenuChecks();
            UpdateTrayVisuals();
            _popup.PushConfig(_config);
        }

        private void SetThemeMode(string mode)
        {
            if (mode != "light" && mode != "dark") mode = "system";
            _config.ThemeMode = mode;
            ConfigManager.SaveConfig(_config);
            SyncMenuChecks();
            _popup.PushConfig(_config);
            _desktopCard.PushConfig(_config);
        }

        private void ToggleAutoStart()
        {
            bool next = !_config.AutoStart;
            ConfigManager.SetAutoStart(next);
            _config.AutoStart = ConfigManager.IsAutoStartEnabled();
            ConfigManager.SaveConfig(_config);
            SyncMenuChecks();
            _popup.PushConfig(_config);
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
                _desktopCard.PushWeather(_currentWeather, _previewScene, _previewLabel);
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

        private string BuildTrayTooltip()
        {
            string cityName = "";
            if (_currentWeather != null && _currentWeather.City != null && !string.IsNullOrEmpty(_currentWeather.City.Name))
            {
                cityName = _currentWeather.City.Name;
            }
            else if (_config != null && _config.CurrentCity != null && !string.IsNullOrEmpty(_config.CurrentCity.Name))
            {
                cityName = _config.CurrentCity.Name;
            }

            if (_currentWeather == null || _currentWeather.Current == null)
            {
                string loadingTip = (string.IsNullOrEmpty(cityName) ? "任务栏天气" : cityName) + " · 正在获取天气...";
                if (loadingTip.Length > 63) loadingTip = loadingTip.Substring(0, 62) + "…";
                return loadingTip;
            }

            CurrentWeather cur = _currentWeather.Current;
            string unit = _config.UseFahrenheit ? "°F" : "°C";
            int temp = (int)Math.Round(TempHelper.ToDisplay(cur.Temperature, _config.UseFahrenheit), MidpointRounding.AwayFromZero);
            int feels = (int)Math.Round(TempHelper.ToDisplay(cur.ApparentTemperature, _config.UseFahrenheit), MidpointRounding.AwayFromZero);
            string cond = string.IsNullOrEmpty(cur.ConditionText) ? "天气" : cur.ConditionText;

            string line1 = string.IsNullOrEmpty(cityName)
                ? string.Format("{0} {1}{2}", cond, temp, unit)
                : string.Format("{0} · {1} {2}{3}", cityName, cond, temp, unit);

            string line2 = string.Format("体感 {0}{1}", feels, unit);
            if (_currentWeather.Daily != null && _currentWeather.Daily.Count > 0)
            {
                DailyItem today = _currentWeather.Daily[0];
                int hi = (int)Math.Round(TempHelper.ToDisplay(today.TempMax, _config.UseFahrenheit), MidpointRounding.AwayFromZero);
                int lo = (int)Math.Round(TempHelper.ToDisplay(today.TempMin, _config.UseFahrenheit), MidpointRounding.AwayFromZero);
                line2 = string.Format("{0} · 高 {1}° / 低 {2}°", line2, hi, lo);
            }

            string tip = line1 + "\n" + line2;
            if (tip.Length > 63)
            {
                tip = tip.Substring(0, 62) + "…";
            }
            return tip;
        }

        private void UpdateTrayVisuals()
        {
            string tooltip = BuildTrayTooltip();
            if (tooltip != _lastTrayTooltip)
            {
                _lastTrayTooltip = tooltip;
                _notifyIcon.Text = tooltip;
            }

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

            if (_ipcWindow != null)
            {
                _ipcWindow.DestroyHandle();
            }

            if (_desktopCard != null)
            {
                _desktopCard.Dispose();
            }

            _notifyIcon.Visible = false;
            _notifyIcon.Dispose();

            if (_currentIconHandle != null)
            {
                _currentIconHandle.Dispose();
                _currentIconHandle = null;
            }

            _popup.Dispose();
            _menu.Dispose();
            if (System.Windows.Application.Current != null)
            {
                try { System.Windows.Application.Current.Shutdown(); } catch { }
            }
            base.ExitThreadCore();
        }
    }
}
