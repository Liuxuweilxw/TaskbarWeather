using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Forms.Integration;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using DrawPoint = System.Drawing.Point;
using DrawRect = System.Drawing.Rectangle;
using WinForms = System.Windows.Forms;

namespace TaskbarWeather
{
    public class WeatherPopupWindow : Window, IDisposable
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
        private static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr hWnd);

        [DllImport("kernel32.dll")]
        private static extern bool SetProcessWorkingSetSize(IntPtr hProcess, IntPtr dwMinimumWorkingSetSize, IntPtr dwMaximumWorkingSetSize);

        [StructLayout(LayoutKind.Sequential)]
        private struct POINT { public int X, Y; }

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT { public int Left, Top, Right, Bottom; }

        private static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);
        private const int GWL_EXSTYLE = -20;
        private const int WS_EX_TOOLWINDOW = 0x00000080;
        private const uint MONITOR_DEFAULTTONEAREST = 2;
        private const int MDT_EFFECTIVE_DPI = 0;
        private const uint SWP_NOSIZE = 0x0001;
        private const uint SWP_NOMOVE = 0x0002;
        private const uint SWP_NOACTIVATE = 0x0010;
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

        private static readonly string[] SceneKeys = new string[]
        {
            null, "clear-day", "clear-night", "partly-cloudy-day", "cloudy",
            "rain-light", "rain-heavy", "thunderstorm", "snow", "fog"
        };
        private static readonly string[] SceneLabels = new string[]
        {
            "实时", "晴天", "晴夜", "多云", "阴天", "小雨", "暴雨", "雷暴", "大雪", "浓雾"
        };
        private static readonly int[] SceneHours = new int[] { 12, 13, 22, 14, 12, 15, 16, 20, 11, 7 };

        private readonly bool _debugMode;
        private readonly WeatherFxEngine _fxEngine;
        private readonly DispatcherTimer _mouseTimer;
        private readonly DispatcherTimer _hideFailsafeTimer;
        private readonly DispatcherTimer _trimTimer;
        private readonly DispatcherTimer _toastTimer;
        private readonly DispatcherTimer _searchTimer;
        private readonly DispatcherTimer _refreshSpinStopTimer;

        private IntPtr _hwnd;
        private bool _disposed;
        private bool _isPopupShown;
        private bool _isFadingOut;
        private bool _hasEnteredPopup;
        private bool _isPinned;
        private bool _waitForEnterOrDeactivate;
        private bool _isTopbarScrolled;
        private bool _isPreviewOpen;
        private bool _isSettingsOpen;
        private bool _isCityDrawerOpen;
        private bool _scrollSyncPending;
        private bool _uiReadyRaised;
        private int _expandedDayIndex = -1;
        private DateTime? _outsideSinceUtc;
        private DrawPoint _anchorPoint;
        private DrawRect _anchorGraceRect;
        private DrawPoint _pendingShowPos;
        private System.Drawing.Size _pendingShowSize;
        private double _pendingShowScale = 1.0;

        private AppConfig _config;
        private WeatherPayload _weather;
        private string _themeMode = "system";
        private string _previewScene;
        private FluentThemePalette _pal = FluentThemePalette.Dark;

        // UI Elements
        private Grid _rootGrid;
        private Border _surfaceVeil;
        private Border _scrollVeil;
        private Grid _appShell;
        private TranslateTransform _shellTranslate;
        private Border _topbar;
        private Button _cityTrigger;
        private TextBlock _topbarCityText;
        private StackPanel _cityTriggerContent;
        private Button _previewBtn;
        private Button _settingsBtn;
        private Button _unitBtn;
        private Button _refreshBtn;
        private RotateTransform _refreshSpin;
        private Button _pinBtn;

        private Border _previewDrawer;
        private WrapPanel _previewStrip;
        private Border _settingsDrawer;
        private StackPanel _settingsContent;
        private Style _flatBtnStyle;
        private Border _cityDrawer;
        private ScrollViewer _cityScroll;
        private TextBox _citySearchBox;
        private TextBlock _citySearchPlaceholder;
        private Button _autoLocateBtn;
        private StackPanel _searchResultsSection;
        private StackPanel _searchResultsList;
        private StackPanel _savedCitiesList;

        private ScrollViewer _mainScroll;
        private TextBlock _heroCity;
        private TextBlock _heroTemp;
        private TextBlock _heroCond;
        private TextBlock _heroHiLow;
        private StackPanel _heroMeta;

        private Border _hourlyCard;
        private ScrollViewer _hourlyScroll;
        private StackPanel _hourlyStrip;
        private Border _dailyCard;
        private StackPanel _dailyList;
        private Border _aqiCard;
        private TextBlock _aqiValue;
        private TextBlock _aqiLevel;
        private TextBlock _aqiPm;
        private Border _aqiDot;
        private TextBlock _aqiDesc;
        private Grid _bentoGrid;
        private TextBlock _footerText;

        private Border _toastBorder;
        private TextBlock _toastText;
        private TranslateTransform _toastTranslate;

        private readonly List<Border> _trackedCards = new List<Border>();
        private readonly List<Border> _dailyItemBorders = new List<Border>();
        private readonly List<Grid> _dailyDetailPanels = new List<Grid>();
        private SolidColorBrush _scrollThumbBrush = new SolidColorBrush(Color.FromArgb(62, 255, 255, 255));

        public DateTime LastDeactivateHideUtc { get; private set; }

        public event Action RefreshRequested;
        public event Action<CityInfo> SelectCityRequested;
        public event Action<CityInfo> AddCityRequested;
        public event Action<CityInfo> RemoveCityRequested;
        public event Action<string> SearchCityRequested;
        public event Action AutoLocateRequested;
        public event Action ToggleUnitRequested;
        public event Action<string, string> PreviewSceneChanged;
        public event Action<string> ThemeChanged;
        public event Action<string> TrayStyleChanged;
        public event Action AutoStartToggled;
        public event Action ShowDesktopCardToggled;
        public event Action<WidgetCardSize> DesktopCardSizeChanged;
        public event Action<WidgetCardStyle> DesktopCardStyleChanged;
        public event Action DesktopCardTopMostToggled;
        public event Action DesktopCardLockedToggled;
        public event Action DesktopCardResetPositionRequested;
        public event Action UiReady;

        public bool IsPopupShown
        {
            get { return _isPopupShown && !_isFadingOut && IsVisible; }
        }

        public WeatherPopupWindow(bool debugMode)
        {
            _debugMode = debugMode;
            LastDeactivateHideUtc = DateTime.MinValue;

            Title = "TaskbarWeather";
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            Topmost = true;
            AllowsTransparency = false;
            UseLayoutRounding = true;
            SnapsToDevicePixels = true;
            Width = LogicalWidth;
            Height = LogicalHeight;
            WindowStartupLocation = WindowStartupLocation.Manual;
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Ideal);
            FontFamily = WeatherIconFactory.UiFont;

            ElementHost.EnableModelessKeyboardInterop(this);

            _pal = IsEffectiveLightTheme() ? FluentThemePalette.Light : FluentThemePalette.Dark;
            Background = _pal.SurfaceBase;
            _scrollThumbBrush.Color = _pal.ScrollbarThumb.Color;

            _fxEngine = new WeatherFxEngine(LogicalWidth, LogicalHeight);
            _fxEngine.SetLightTheme(_pal.IsLight);

            BuildVisualTree();

            SourceInitialized += OnSourceInitialized;
            Deactivated += OnWindowDeactivated;
            Closing += OnWindowClosing;

            _mouseTimer = new DispatcherTimer();
            _mouseTimer.Interval = TimeSpan.FromMilliseconds(40);
            _mouseTimer.Tick += OnMousePollTick;

            _hideFailsafeTimer = new DispatcherTimer();
            _hideFailsafeTimer.Interval = TimeSpan.FromMilliseconds(180);
            _hideFailsafeTimer.Tick += delegate
            {
                _hideFailsafeTimer.Stop();
                if (_isFadingOut) FinishHidePopup();
            };

            _trimTimer = new DispatcherTimer();
            _trimTimer.Interval = TimeSpan.FromMilliseconds(3500);
            _trimTimer.Tick += delegate
            {
                _trimTimer.Stop();
                if (!_isPopupShown && !IsVisible)
                {
                    try
                    {
                        SetProcessWorkingSetSize(Process.GetCurrentProcess().Handle, new IntPtr(-1), new IntPtr(-1));
                    }
                    catch { }
                }
            };

            _toastTimer = new DispatcherTimer();
            _toastTimer.Interval = TimeSpan.FromMilliseconds(2400);
            _toastTimer.Tick += delegate
            {
                _toastTimer.Stop();
                AnimateToast(false);
            };

            _searchTimer = new DispatcherTimer();
            _searchTimer.Interval = TimeSpan.FromMilliseconds(220);
            _searchTimer.Tick += delegate
            {
                _searchTimer.Stop();
                string q = (_citySearchBox.Text ?? "").Trim();
                if (q.Length == 0)
                {
                    _searchResultsSection.Visibility = Visibility.Collapsed;
                    return;
                }
                if (SearchCityRequested != null) SearchCityRequested(q);
            };

            _refreshSpinStopTimer = new DispatcherTimer();
            _refreshSpinStopTimer.Interval = TimeSpan.FromMilliseconds(1100);
            _refreshSpinStopTimer.Tick += delegate
            {
                _refreshSpinStopTimer.Stop();
                StopRefreshSpin();
            };

            RenderPreviewStrip();
            SyncSceneAndTheme(true);
        }

        public void SetInitialPreviewScene(string sceneKey)
        {
            _previewScene = string.IsNullOrEmpty(sceneKey) ? null : sceneKey;
            RenderPreviewStrip();
            SyncSceneAndTheme(true);
            UpdateTopbarButtonStyles();
        }

        private void OnSourceInitialized(object sender, EventArgs e)
        {
            _hwnd = new WindowInteropHelper(this).Handle;
            if (_hwnd != IntPtr.Zero)
            {
                int ex = GetWindowLong(_hwnd, GWL_EXSTYLE);
                SetWindowLong(_hwnd, GWL_EXSTYLE, ex | WS_EX_TOOLWINDOW);
                ApplyWin11Chrome();
            }
            if (!_uiReadyRaised)
            {
                _uiReadyRaised = true;
                if (UiReady != null) UiReady();
            }
        }

        private void OnWindowClosing(object sender, System.ComponentModel.CancelEventArgs e)
        {
            if (!_disposed)
            {
                e.Cancel = true;
                HideWithFade(false);
            }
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
            _pal = light ? FluentThemePalette.Light : FluentThemePalette.Dark;
            Background = _pal.SurfaceBase;
            _scrollThumbBrush.Color = _pal.ScrollbarThumb.Color;

            if (_hwnd == IntPtr.Zero) return;
            try
            {
                int ncrp = DWMNCRP_ENABLED;
                DwmSetWindowAttribute(_hwnd, DWMWA_NCRENDERING_POLICY, ref ncrp, sizeof(int));
            }
            catch { }
            try
            {
                int darkMode = light ? 0 : 1;
                DwmSetWindowAttribute(_hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE, ref darkMode, sizeof(int));
            }
            catch { }
            try
            {
                int cornerPref = DWMWCP_ROUND;
                DwmSetWindowAttribute(_hwnd, DWMWA_WINDOW_CORNER_PREFERENCE, ref cornerPref, sizeof(int));
            }
            catch { }
            try
            {
                int borderColor = light
                    ? (208 | (213 << 8) | (222 << 16))
                    : (62 | (67 << 8) | (78 << 16));
                DwmSetWindowAttribute(_hwnd, DWMWA_BORDER_COLOR, ref borderColor, sizeof(int));
            }
            catch { }
        }

        private Style CreateFlatButtonStyle()
        {
            const string xaml =
                "<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' " +
                "xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='Button'>" +
                "<Setter Property='FocusVisualStyle' Value='{x:Null}'/>" +
                "<Setter Property='Template'><Setter.Value><ControlTemplate TargetType='Button'>" +
                "<Border Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}' " +
                "BorderThickness='{TemplateBinding BorderThickness}' CornerRadius='{TemplateBinding Tag}' " +
                "Padding='{TemplateBinding Padding}'>" +
                "<ContentPresenter HorizontalAlignment='{TemplateBinding HorizontalContentAlignment}' " +
                "VerticalAlignment='{TemplateBinding VerticalContentAlignment}'/>" +
                "</Border></ControlTemplate></Setter.Value></Setter></Style>";
            return (Style)XamlReader.Parse(xaml);
        }

        private Style CreateThinScrollViewerStyle()
        {
            const string xaml =
                "<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' " +
                "xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='ScrollBar'>" +
                "<Setter Property='Width' Value='5'/>" +
                "<Setter Property='MinWidth' Value='5'/>" +
                "<Setter Property='Background' Value='Transparent'/>" +
                "<Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ScrollBar'>" +
                "<Track x:Name='PART_Track' IsDirectionReversed='true' Margin='0,4,1,4'>" +
                "<Track.Thumb><Thumb><Thumb.Template><ControlTemplate TargetType='Thumb'>" +
                "<Border Background='{Binding Tag, RelativeSource={RelativeSource AncestorType=ScrollBar}}' CornerRadius='3'/>" +
                "</ControlTemplate></Thumb.Template></Thumb></Track.Thumb>" +
                "</Track></ControlTemplate></Setter.Value></Setter></Style>";
            return (Style)XamlReader.Parse(xaml);
        }

        private void BuildVisualTree()
        {
            Style flatBtnStyle = CreateFlatButtonStyle();
            _flatBtnStyle = flatBtnStyle;
            Style thinSbStyle = CreateThinScrollViewerStyle();

            _rootGrid = new Grid();
            _rootGrid.Width = LogicalWidth;
            _rootGrid.Height = LogicalHeight;
            _rootGrid.ClipToBounds = true;

            // Layer 0: DirectX GPU Weather Backdrop
            _rootGrid.Children.Add(_fxEngine.BgHost);

            // Layer 0.5: Win11 Surface & Scroll Veils
            _surfaceVeil = new Border();
            _surfaceVeil.Background = _pal.SurfaceVeil;
            _surfaceVeil.IsHitTestVisible = false;
            _rootGrid.Children.Add(_surfaceVeil);

            _scrollVeil = new Border();
            _scrollVeil.Background = _pal.SurfaceBase;
            _scrollVeil.Opacity = 0.0;
            _scrollVeil.IsHitTestVisible = false;
            _rootGrid.Children.Add(_scrollVeil);

            // Layer 1: App Shell (Topbar + Drawers + Scroll Area)
            _appShell = new Grid();
            _shellTranslate = new TranslateTransform(0, 0);
            _appShell.RenderTransform = _shellTranslate;
            _appShell.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            _appShell.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            _appShell.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            _appShell.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            _appShell.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            // Topbar
            _topbar = new Border();
            _topbar.Padding = new Thickness(12, 10, 12, 8);
            _topbar.BorderThickness = new Thickness(0, 0, 0, 1);
            _topbar.BorderBrush = Brushes.Transparent;
            _topbar.Background = Brushes.Transparent;

            Grid topGrid = new Grid();
            topGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            topGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _cityTrigger = new Button();
            _cityTrigger.Style = flatBtnStyle;
            _cityTrigger.Tag = new CornerRadius(6);
            _cityTrigger.Height = 30;
            _cityTrigger.MaxWidth = 175;
            _cityTrigger.HorizontalAlignment = HorizontalAlignment.Left;
            _cityTrigger.Padding = new Thickness(8, 0, 10, 0);
            _cityTrigger.BorderThickness = new Thickness(1);
            _cityTrigger.Cursor = Cursors.Hand;
            _cityTrigger.ToolTip = "切换或搜索城市";

            _cityTriggerContent = new StackPanel();
            _cityTriggerContent.Orientation = Orientation.Horizontal;
            _cityTriggerContent.VerticalAlignment = VerticalAlignment.Center;
            _topbarCityText = new TextBlock();
            _topbarCityText.Text = "北京";
            _topbarCityText.FontSize = 13;
            _topbarCityText.FontWeight = FontWeights.SemiBold;
            _topbarCityText.VerticalAlignment = VerticalAlignment.Center;
            _topbarCityText.TextTrimming = TextTrimming.CharacterEllipsis;
            _topbarCityText.MaxWidth = 120;
            _cityTrigger.Content = _cityTriggerContent;
            _cityTrigger.Click += delegate
            {
                _isPreviewOpen = false;
                _previewDrawer.Visibility = Visibility.Collapsed;
                _isSettingsOpen = false;
                _settingsDrawer.Visibility = Visibility.Collapsed;
                _isCityDrawerOpen = !_isCityDrawerOpen;
                _cityDrawer.Visibility = _isCityDrawerOpen ? Visibility.Visible : Visibility.Collapsed;
                UpdateTopbarButtonStyles();
                if (_isCityDrawerOpen)
                {
                    Dispatcher.BeginInvoke(DispatcherPriority.Input, (Action)delegate
                    {
                        _citySearchBox.Focus();
                        Keyboard.Focus(_citySearchBox);
                    });
                }
            };
            AttachButtonHover(_cityTrigger, delegate { return _isTopbarScrolled ? _pal.ControlHover : _pal.HeroTopBtnHover; },
                delegate { return _isTopbarScrolled ? _pal.ControlBg : _pal.HeroTopBtnBg; });
            topGrid.Children.Add(_cityTrigger);

            StackPanel actions = new StackPanel();
            actions.Orientation = Orientation.Horizontal;
            Grid.SetColumn(actions, 1);

            _previewBtn = MakeIconButton(flatBtnStyle, "预览天气动画效果");
            _previewBtn.Margin = new Thickness(0, 0, 4, 0);
            _previewBtn.Click += delegate
            {
                _isCityDrawerOpen = false;
                _cityDrawer.Visibility = Visibility.Collapsed;
                _isSettingsOpen = false;
                _settingsDrawer.Visibility = Visibility.Collapsed;
                _isPreviewOpen = !_isPreviewOpen;
                _previewDrawer.Visibility = _isPreviewOpen ? Visibility.Visible : Visibility.Collapsed;
                UpdateTopbarButtonStyles();
            };

            _settingsBtn = MakeIconButton(flatBtnStyle, "设置与桌面卡片");
            _settingsBtn.Margin = new Thickness(0, 0, 4, 0);
            _settingsBtn.Click += delegate
            {
                _isCityDrawerOpen = false;
                _cityDrawer.Visibility = Visibility.Collapsed;
                _isPreviewOpen = false;
                _previewDrawer.Visibility = Visibility.Collapsed;
                _isSettingsOpen = !_isSettingsOpen;
                _settingsDrawer.Visibility = _isSettingsOpen ? Visibility.Visible : Visibility.Collapsed;
                if (_isSettingsOpen) RenderSettingsDrawer();
                UpdateTopbarButtonStyles();
            };

            _unitBtn = MakeIconButton(flatBtnStyle, "切换摄氏/华氏");
            _unitBtn.Margin = new Thickness(0, 0, 4, 0);
            _unitBtn.FontSize = 11;
            _unitBtn.FontWeight = FontWeights.SemiBold;
            _unitBtn.Content = "°C";
            _unitBtn.Click += delegate
            {
                if (ToggleUnitRequested != null) ToggleUnitRequested();
            };

            _refreshBtn = MakeIconButton(flatBtnStyle, "立即刷新");
            _refreshBtn.Margin = new Thickness(0, 0, 4, 0);
            _refreshSpin = new RotateTransform(0);
            _refreshBtn.Click += delegate
            {
                StartRefreshSpin();
                if (RefreshRequested != null) RefreshRequested();
            };

            _pinBtn = MakeIconButton(flatBtnStyle, "固定悬浮窗（鼠标离开不自动关闭）");
            _pinBtn.Click += delegate
            {
                _isPinned = !_isPinned;
                if (_isPinned) _outsideSinceUtc = null;
                UpdateTopbarButtonStyles();
                ShowToast(_isPinned ? "已固定悬浮窗" : "已恢复鼠标离开自动关闭", false);
            };

            actions.Children.Add(_previewBtn);
            actions.Children.Add(_settingsBtn);
            actions.Children.Add(_unitBtn);
            actions.Children.Add(_refreshBtn);
            actions.Children.Add(_pinBtn);
            topGrid.Children.Add(actions);

            _topbar.Child = topGrid;
            Grid.SetRow(_topbar, 0);
            Panel.SetZIndex(_topbar, 20);
            _appShell.Children.Add(_topbar);

            // Preview Drawer
            _previewDrawer = new Border();
            _previewDrawer.Margin = new Thickness(12, 0, 12, 8);
            _previewDrawer.CornerRadius = new CornerRadius(8);
            _previewDrawer.BorderThickness = new Thickness(1);
            _previewDrawer.Visibility = Visibility.Collapsed;
            _previewDrawer.Padding = new Thickness(10, 9, 10, 4);
            _previewStrip = new WrapPanel();
            _previewDrawer.Child = _previewStrip;
            Grid.SetRow(_previewDrawer, 1);
            Panel.SetZIndex(_previewDrawer, 18);
            _appShell.Children.Add(_previewDrawer);

            // City Drawer
            _cityDrawer = new Border();
            _cityDrawer.Margin = new Thickness(12, 0, 12, 8);
            _cityDrawer.CornerRadius = new CornerRadius(8);
            _cityDrawer.BorderThickness = new Thickness(1);
            _cityDrawer.Visibility = Visibility.Collapsed;
            _cityDrawer.MaxHeight = 320;

            _cityScroll = new ScrollViewer();
            _cityScroll.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
            _cityScroll.HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
            _cityScroll.Resources.Add(typeof(System.Windows.Controls.Primitives.ScrollBar), thinSbStyle);
            _cityScroll.Loaded += delegate { BindScrollbarThumbBrush(_cityScroll); };

            StackPanel cityInner = new StackPanel();
            cityInner.Margin = new Thickness(10);

            Grid searchRow = new Grid();
            searchRow.Margin = new Thickness(0, 0, 0, 8);
            searchRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            searchRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            Grid searchBoxWrap = new Grid();
            _citySearchBox = new TextBox();
            _citySearchBox.Height = 32;
            _citySearchBox.FontSize = 12.5;
            _citySearchBox.Padding = new Thickness(8, 0, 8, 0);
            _citySearchBox.VerticalContentAlignment = VerticalAlignment.Center;
            _citySearchBox.BorderThickness = new Thickness(1, 1, 1, 1.5);
            _citySearchBox.TextChanged += delegate
            {
                _citySearchPlaceholder.Visibility = string.IsNullOrEmpty(_citySearchBox.Text) ? Visibility.Visible : Visibility.Collapsed;
                _searchTimer.Stop();
                if (string.IsNullOrEmpty((_citySearchBox.Text ?? "").Trim()))
                {
                    _searchResultsSection.Visibility = Visibility.Collapsed;
                    return;
                }
                _searchTimer.Start();
            };

            _citySearchPlaceholder = new TextBlock();
            _citySearchPlaceholder.Text = "搜索城市（支持中文或拼音）...";
            _citySearchPlaceholder.FontSize = 12.0;
            _citySearchPlaceholder.Margin = new Thickness(10, 0, 0, 0);
            _citySearchPlaceholder.VerticalAlignment = VerticalAlignment.Center;
            _citySearchPlaceholder.IsHitTestVisible = false;

            searchBoxWrap.Children.Add(_citySearchBox);
            searchBoxWrap.Children.Add(_citySearchPlaceholder);
            searchRow.Children.Add(searchBoxWrap);

            _autoLocateBtn = new Button();
            _autoLocateBtn.Style = flatBtnStyle;
            _autoLocateBtn.Tag = new CornerRadius(6);
            _autoLocateBtn.Height = 32;
            _autoLocateBtn.Margin = new Thickness(6, 0, 0, 0);
            _autoLocateBtn.Padding = new Thickness(10, 0, 10, 0);
            _autoLocateBtn.BorderThickness = new Thickness(1);
            _autoLocateBtn.Cursor = Cursors.Hand;
            _autoLocateBtn.ToolTip = "通过 IP 自动定位";
            _autoLocateBtn.Click += delegate
            {
                _isCityDrawerOpen = false;
                _cityDrawer.Visibility = Visibility.Collapsed;
                if (AutoLocateRequested != null) AutoLocateRequested();
            };
            AttachButtonHover(_autoLocateBtn, delegate { return _pal.ControlHover; }, delegate { return _pal.ControlBg; });
            Grid.SetColumn(_autoLocateBtn, 1);
            searchRow.Children.Add(_autoLocateBtn);
            cityInner.Children.Add(searchRow);

            _searchResultsSection = new StackPanel();
            _searchResultsSection.Visibility = Visibility.Collapsed;
            TextBlock searchTitle = new TextBlock { Text = "搜索结果", FontSize = 11, FontWeight = FontWeights.SemiBold, Margin = new Thickness(2, 4, 2, 4) };
            _searchResultsSection.Children.Add(searchTitle);
            _searchResultsList = new StackPanel();
            _searchResultsSection.Children.Add(_searchResultsList);
            cityInner.Children.Add(_searchResultsSection);

            TextBlock savedTitle = new TextBlock { Text = "已保存的城市", FontSize = 11, FontWeight = FontWeights.SemiBold, Margin = new Thickness(2, 4, 2, 4) };
            cityInner.Children.Add(savedTitle);
            _savedCitiesList = new StackPanel();
            cityInner.Children.Add(_savedCitiesList);

            _cityScroll.Content = cityInner;
            _cityDrawer.Child = _cityScroll;
            Grid.SetRow(_cityDrawer, 2);
            Panel.SetZIndex(_cityDrawer, 18);
            _appShell.Children.Add(_cityDrawer);

            // Settings Drawer
            _settingsDrawer = new Border();
            _settingsDrawer.Margin = new Thickness(12, 0, 12, 8);
            _settingsDrawer.CornerRadius = new CornerRadius(8);
            _settingsDrawer.BorderThickness = new Thickness(1);
            _settingsDrawer.Padding = new Thickness(11, 10, 11, 8);
            _settingsDrawer.Visibility = Visibility.Collapsed;
            _settingsContent = new StackPanel();
            _settingsDrawer.Child = _settingsContent;
            Grid.SetRow(_settingsDrawer, 3);
            Panel.SetZIndex(_settingsDrawer, 18);
            _appShell.Children.Add(_settingsDrawer);

            // Main Scroll Content
            _mainScroll = new ScrollViewer();
            _mainScroll.Background = Brushes.Transparent;
            _mainScroll.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
            _mainScroll.HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
            _mainScroll.Padding = new Thickness(12, 0, 12, 16);
            _mainScroll.Resources.Add(typeof(System.Windows.Controls.Primitives.ScrollBar), thinSbStyle);
            _mainScroll.Loaded += delegate { BindScrollbarThumbBrush(_mainScroll); };
            _mainScroll.ScrollChanged += OnMainScrollChanged;

            StackPanel contentStack = new StackPanel();
            contentStack.Margin = new Thickness(0, 0, 0, 4);

            // Enlarged Hero Section (~70% initial view above hourly forecast)
            Border heroWrap = new Border();
            heroWrap.MinHeight = 426;
            heroWrap.Padding = new Thickness(10, 12, 10, 26);

            StackPanel heroStack = new StackPanel();
            heroStack.VerticalAlignment = VerticalAlignment.Center;
            heroStack.HorizontalAlignment = HorizontalAlignment.Center;
            DropShadowEffect heroShadow = new DropShadowEffect();
            heroShadow.Color = Colors.Black;
            heroShadow.BlurRadius = 14;
            heroShadow.ShadowDepth = 2;
            heroShadow.Direction = 270;
            heroShadow.Opacity = 0.30;
            heroShadow.Freeze();
            heroStack.Effect = heroShadow;

            _heroCity = new TextBlock();
            _heroCity.Text = "北京";
            _heroCity.FontSize = 28;
            _heroCity.FontWeight = FontWeights.SemiBold;
            _heroCity.Foreground = Brushes.White;
            _heroCity.HorizontalAlignment = HorizontalAlignment.Center;

            _heroTemp = new TextBlock();
            _heroTemp.Text = "--°";
            _heroTemp.FontFamily = WeatherIconFactory.DisplayFont;
            _heroTemp.FontSize = 92;
            _heroTemp.FontWeight = FontWeights.ExtraLight;
            _heroTemp.Foreground = Brushes.White;
            _heroTemp.Margin = new Thickness(16, -2, 0, 2);
            _heroTemp.LineHeight = 96;
            _heroTemp.LineStackingStrategy = LineStackingStrategy.BlockLineHeight;
            _heroTemp.HorizontalAlignment = HorizontalAlignment.Center;

            _heroCond = new TextBlock();
            _heroCond.Text = "正在获取天气...";
            _heroCond.FontSize = 18;
            _heroCond.FontWeight = FontWeights.SemiBold;
            _heroCond.Foreground = new SolidColorBrush(Color.FromArgb(245, 255, 255, 255));
            _heroCond.HorizontalAlignment = HorizontalAlignment.Center;

            _heroHiLow = new TextBlock();
            _heroHiLow.Text = "最高 --°   最低 --°";
            _heroHiLow.FontSize = 15;
            _heroHiLow.FontWeight = FontWeights.Medium;
            _heroHiLow.Foreground = new SolidColorBrush(Color.FromArgb(235, 255, 255, 255));
            _heroHiLow.Margin = new Thickness(0, 4, 0, 0);
            _heroHiLow.HorizontalAlignment = HorizontalAlignment.Center;

            _heroMeta = new StackPanel();
            _heroMeta.Orientation = Orientation.Horizontal;
            _heroMeta.HorizontalAlignment = HorizontalAlignment.Center;
            _heroMeta.Margin = new Thickness(0, 10, 0, 0);

            heroStack.Children.Add(_heroCity);
            heroStack.Children.Add(_heroTemp);
            heroStack.Children.Add(_heroCond);
            heroStack.Children.Add(_heroHiLow);
            heroStack.Children.Add(_heroMeta);
            heroWrap.Child = heroStack;
            contentStack.Children.Add(heroWrap);

            // 24-Hour Forecast Card
            _hourlyCard = CreateFluentCard();
            _hourlyCard.Margin = new Thickness(0, 0, 0, 14);
            StackPanel hourlyInner = new StackPanel();
            hourlyInner.Children.Add(CreateCardHeader("clock", "24 小时预报", true));
            _hourlyScroll = new ScrollViewer();
            _hourlyScroll.HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden;
            _hourlyScroll.VerticalScrollBarVisibility = ScrollBarVisibility.Disabled;
            _hourlyScroll.PreviewMouseWheel += OnHourlyWheel;
            _hourlyStrip = new StackPanel { Orientation = Orientation.Horizontal };
            _hourlyScroll.Content = _hourlyStrip;
            hourlyInner.Children.Add(_hourlyScroll);
            _hourlyCard.Child = hourlyInner;
            contentStack.Children.Add(_hourlyCard);

            // 7-Day Forecast Card
            _dailyCard = CreateFluentCard();
            StackPanel dailyInner = new StackPanel();
            dailyInner.Children.Add(CreateCardHeader("calendar", "未来 7 天预报", true));
            _dailyList = new StackPanel();
            dailyInner.Children.Add(_dailyList);
            _dailyCard.Child = dailyInner;
            contentStack.Children.Add(_dailyCard);

            // AQI Card
            _aqiCard = CreateFluentCard();
            _aqiCard.Visibility = Visibility.Collapsed;
            StackPanel aqiInner = new StackPanel();
            aqiInner.Children.Add(CreateCardHeader("wind", "空气质量", true));

            Grid aqiMain = new Grid { Margin = new Thickness(0, 0, 0, 4) };
            aqiMain.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            aqiMain.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            aqiMain.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            _aqiValue = new TextBlock { FontSize = 26, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Bottom };
            _aqiLevel = new TextBlock { FontSize = 14, FontWeight = FontWeights.SemiBold, Margin = new Thickness(8, 0, 0, 3), VerticalAlignment = VerticalAlignment.Bottom };
            _aqiPm = new TextBlock { FontSize = 11.5, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 0, 3) };
            Grid.SetColumn(_aqiLevel, 1);
            Grid.SetColumn(_aqiPm, 2);
            aqiMain.Children.Add(_aqiValue);
            aqiMain.Children.Add(_aqiLevel);
            aqiMain.Children.Add(_aqiPm);
            aqiInner.Children.Add(aqiMain);

            Grid aqiTrack = BuildGradientBar(WeatherIconFactory.AqiGradientBrush, out _aqiDot);
            aqiInner.Children.Add(aqiTrack);

            _aqiDesc = new TextBlock { FontSize = 11.5, TextWrapping = TextWrapping.Wrap, LineHeight = 16 };
            aqiInner.Children.Add(_aqiDesc);
            _aqiCard.Child = aqiInner;
            contentStack.Children.Add(_aqiCard);

            // Bento Grid (2 columns, 8 cards)
            _bentoGrid = new Grid();
            _bentoGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            _bentoGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
            _bentoGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            contentStack.Children.Add(_bentoGrid);

            _footerText = new TextBlock();
            _footerText.Text = "数据来源：Open-Meteo";
            _footerText.FontSize = 10.5;
            _footerText.HorizontalAlignment = HorizontalAlignment.Center;
            _footerText.Margin = new Thickness(0, 12, 0, 4);
            contentStack.Children.Add(_footerText);

            _mainScroll.Content = contentStack;
            Grid.SetRow(_mainScroll, 4);
            _appShell.Children.Add(_mainScroll);

            _rootGrid.Children.Add(_appShell);

            // Layer 2: DirectX GPU Foreground Weather Effects Overlay
            _rootGrid.Children.Add(_fxEngine.OverlayHost);

            // Layer 3: Toast Notification
            _toastBorder = new Border();
            _toastBorder.CornerRadius = new CornerRadius(6);
            _toastBorder.Padding = new Thickness(14, 6, 14, 6);
            _toastBorder.HorizontalAlignment = HorizontalAlignment.Center;
            _toastBorder.VerticalAlignment = VerticalAlignment.Bottom;
            _toastBorder.Margin = new Thickness(0, 0, 0, 14);
            _toastBorder.Opacity = 0.0;
            _toastBorder.IsHitTestVisible = false;
            _toastTranslate = new TranslateTransform(0, 18);
            _toastBorder.RenderTransform = _toastTranslate;
            _toastText = new TextBlock { FontSize = 12, Foreground = Brushes.White };
            _toastBorder.Child = _toastText;
            _rootGrid.Children.Add(_toastBorder);

            Viewbox vb = new Viewbox();
            vb.Stretch = Stretch.Fill;
            vb.Child = _rootGrid;
            Content = vb;

            ApplyThemeToStaticChrome();
            UpdateTopbarButtonStyles();
        }

        private void BindScrollbarThumbBrush(ScrollViewer sv)
        {
            sv.ApplyTemplate();
            System.Windows.Controls.Primitives.ScrollBar sb = sv.Template.FindName("PART_VerticalScrollBar", sv) as System.Windows.Controls.Primitives.ScrollBar;
            if (sb != null)
            {
                sb.Tag = _scrollThumbBrush;
            }
        }

        private Button MakeIconButton(Style flatStyle, string toolTip)
        {
            Button btn = new Button();
            btn.Style = flatStyle;
            btn.Tag = new CornerRadius(6);
            btn.Width = 30;
            btn.Height = 30;
            btn.BorderThickness = new Thickness(1);
            btn.HorizontalContentAlignment = HorizontalAlignment.Center;
            btn.VerticalContentAlignment = VerticalAlignment.Center;
            btn.Cursor = Cursors.Hand;
            btn.ToolTip = toolTip;
            AttachButtonHover(btn, delegate
            {
                if (btn == _previewBtn && (_isPreviewOpen || !string.IsNullOrEmpty(_previewScene))) return _pal.Accent;
                if (btn == _settingsBtn && _isSettingsOpen) return _pal.Accent;
                if (btn == _pinBtn && _isPinned) return _pal.Accent;
                return _isTopbarScrolled ? _pal.ControlHover : _pal.HeroTopBtnHover;
            }, delegate
            {
                if (btn == _previewBtn && (_isPreviewOpen || !string.IsNullOrEmpty(_previewScene))) return _pal.Accent;
                if (btn == _settingsBtn && _isSettingsOpen) return _pal.Accent;
                if (btn == _pinBtn && _isPinned) return _pal.Accent;
                return _isTopbarScrolled ? _pal.ControlBg : _pal.HeroTopBtnBg;
            });
            return btn;
        }

        private static void AttachButtonHover(Button btn, Func<Brush> hoverBg, Func<Brush> normalBg)
        {
            btn.MouseEnter += delegate { btn.Background = hoverBg(); };
            btn.MouseLeave += delegate { btn.Background = normalBg(); };
        }

        private Border CreateFluentCard()
        {
            Border b = new Border();
            b.CornerRadius = new CornerRadius(8);
            b.BorderThickness = new Thickness(1);
            b.Padding = new Thickness(12, 11, 12, 11);
            b.Margin = new Thickness(0, 0, 0, 8);
            b.Background = _pal.CardBg;
            b.BorderBrush = _pal.CardStroke;
            return b;
        }

        private UIElement CreateCardHeader(string glyphName, string title, bool withDivider)
        {
            Border wrap = new Border();
            wrap.Padding = new Thickness(0, 0, 0, withDivider ? 7 : 5);
            wrap.Margin = new Thickness(0, 0, 0, withDivider ? 8 : 5);
            wrap.BorderThickness = new Thickness(0, 0, 0, withDivider ? 1 : 0);
            wrap.BorderBrush = _pal.Divider;

            StackPanel sp = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            UIElement icon = WeatherIconFactory.CreateUiGlyph(glyphName, 12, _pal.TextMuted);
            icon.Opacity = 0.86;
            sp.Children.Add(icon);
            sp.Children.Add(new TextBlock
            {
                Text = title,
                FontSize = 11.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = _pal.TextMuted,
                Margin = new Thickness(6, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center
            });
            wrap.Child = sp;
            return wrap;
        }

        private Grid BuildGradientBar(LinearGradientBrush grad, out Border dotOut)
        {
            Grid g = new Grid { Height = 12, Margin = new Thickness(0, 6, 0, 6) };
            Border track = new Border { Height = 5, CornerRadius = new CornerRadius(2.5), Background = grad, VerticalAlignment = VerticalAlignment.Center };
            g.Children.Add(track);
            Border dot = new Border
            {
                Width = 10,
                Height = 10,
                CornerRadius = new CornerRadius(5),
                Background = _pal.DotBg,
                BorderBrush = _pal.DotStroke,
                BorderThickness = new Thickness(2),
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Center
            };
            dotOut = dot;
            g.Children.Add(dot);
            return g;
        }

        private void ApplyThemeToStaticChrome()
        {
            Background = _pal.SurfaceBase;
            _surfaceVeil.Background = _pal.SurfaceVeil;
            _scrollVeil.Background = _pal.SurfaceBase;
            _scrollThumbBrush.Color = _pal.ScrollbarThumb.Color;

            _previewDrawer.Background = _pal.DrawerBg;
            _previewDrawer.BorderBrush = _pal.CardStroke;
            _settingsDrawer.Background = _pal.DrawerBg;
            _settingsDrawer.BorderBrush = _pal.CardStroke;
            _cityDrawer.Background = _pal.DrawerBg;
            _cityDrawer.BorderBrush = _pal.CardStroke;
            _citySearchBox.Background = _pal.ControlBg;
            _citySearchBox.BorderBrush = _pal.ControlStroke;
            _citySearchBox.Foreground = _pal.TextPrimary;
            _citySearchPlaceholder.Foreground = _pal.TextMuted;

            _autoLocateBtn.Background = _pal.ControlBg;
            _autoLocateBtn.BorderBrush = _pal.ControlStroke;
            StackPanel locSp = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            locSp.Children.Add(WeatherIconFactory.CreateUiGlyph("locate", 12, _pal.TextPrimary));
            locSp.Children.Add(new TextBlock { Text = "定位", FontSize = 12, Foreground = _pal.TextPrimary, Margin = new Thickness(4, 0, 0, 0) });
            _autoLocateBtn.Content = locSp;

            _footerText.Foreground = _pal.TextMuted;
            UpdateTopbarButtonStyles();
        }

        private void UpdateTopbarButtonStyles()
        {
            Brush bg = _isTopbarScrolled ? _pal.ControlBg : _pal.HeroTopBtnBg;
            Brush stroke = _isTopbarScrolled ? _pal.ControlStroke : _pal.HeroTopBtnStroke;
            Brush ink = _isTopbarScrolled ? _pal.TextPrimary : _pal.HeroTopInk;

            _topbar.Background = _isTopbarScrolled ? (Brush)_pal.TopbarScrolledBg : Brushes.Transparent;
            _topbar.BorderBrush = _isTopbarScrolled ? (Brush)_pal.Divider : Brushes.Transparent;

            _cityTrigger.Background = bg;
            _cityTrigger.BorderBrush = stroke;
            _cityTriggerContent.Children.Clear();
            _cityTriggerContent.Children.Add(WeatherIconFactory.CreateUiGlyph("pin-loc", 13, ink));
            _topbarCityText.Foreground = ink;
            _topbarCityText.Margin = new Thickness(5, 0, 4, 0);
            _cityTriggerContent.Children.Add(_topbarCityText);
            _cityTriggerContent.Children.Add(WeatherIconFactory.CreateUiGlyph("chevron-down", 12, ink));

            bool previewActive = _isPreviewOpen || !string.IsNullOrEmpty(_previewScene);
            StyleSingleAction(_previewBtn, "sparkle", previewActive, bg, stroke, ink);
            StyleSingleAction(_settingsBtn, "settings", _isSettingsOpen, bg, stroke, ink);
            _unitBtn.Background = bg;
            _unitBtn.BorderBrush = stroke;
            _unitBtn.Foreground = ink;
            _unitBtn.Content = (_config != null && _config.UseFahrenheit) ? "°F" : "°C";

            UIElement refreshGlyph = WeatherIconFactory.CreateUiGlyph("refresh", 14, ink);
            refreshGlyph.RenderTransformOrigin = new Point(0.5, 0.5);
            refreshGlyph.RenderTransform = _refreshSpin;
            _refreshBtn.Background = bg;
            _refreshBtn.BorderBrush = stroke;
            _refreshBtn.Content = refreshGlyph;

            StyleSingleAction(_pinBtn, "pushpin", _isPinned, bg, stroke, ink);
        }

        private void StyleSingleAction(Button btn, string glyph, bool active, Brush bg, Brush stroke, Brush ink)
        {
            btn.Background = active ? (Brush)_pal.Accent : bg;
            btn.BorderBrush = active ? (Brush)_pal.Accent : stroke;
            btn.Content = WeatherIconFactory.CreateUiGlyph(glyph, 14, active ? _pal.AccentText : ink);
        }

        private void StartRefreshSpin()
        {
            DoubleAnimation anim = new DoubleAnimation(0, 360, TimeSpan.FromMilliseconds(800));
            anim.RepeatBehavior = RepeatBehavior.Forever;
            _refreshSpin.BeginAnimation(RotateTransform.AngleProperty, anim);
            _refreshSpinStopTimer.Stop();
            _refreshSpinStopTimer.Start();
        }

        private void StopRefreshSpin()
        {
            _refreshSpin.BeginAnimation(RotateTransform.AngleProperty, null);
            _refreshSpin.Angle = 0;
        }

        private void OnHourlyWheel(object sender, MouseWheelEventArgs e)
        {
            if (Math.Abs(e.Delta) > 0)
            {
                _hourlyScroll.ScrollToHorizontalOffset(_hourlyScroll.HorizontalOffset - e.Delta * 0.65);
                e.Handled = true;
            }
        }

        private void OnMainScrollChanged(object sender, ScrollChangedEventArgs e)
        {
            double st = _mainScroll.VerticalOffset;
            bool nextScrolled = st > 240.0;
            if (nextScrolled != _isTopbarScrolled)
            {
                _isTopbarScrolled = nextScrolled;
                UpdateTopbarButtonStyles();
            }
            double veilOp = Math.Min(0.88, Math.Max(0.0, (st - 30.0) / 240.0) * 0.88);
            _scrollVeil.Opacity = veilOp;

            ScheduleCardRectSync();
        }

        private void ScheduleCardRectSync()
        {
            if (_scrollSyncPending) return;
            _scrollSyncPending = true;
            Dispatcher.BeginInvoke(DispatcherPriority.Render, (Action)delegate
            {
                _scrollSyncPending = false;
                SyncCardGeometry();
            });
        }

        private void SyncCardGeometry()
        {
            if (!_fxEngine.NeedsCardRects())
            {
                _fxEngine.UpdateCardRects(null, 470.0);
                return;
            }

            List<Rect> rects = new List<Rect>();
            double clipTop = 48.0;
            try
            {
                if (_topbar.ActualHeight > 0)
                {
                    Rect tr = _topbar.TransformToAncestor(_rootGrid).TransformBounds(new Rect(0, 0, _topbar.ActualWidth, _topbar.ActualHeight));
                    clipTop = Math.Max(40.0, tr.Bottom);
                }
            }
            catch { }

            for (int i = 0; i < _trackedCards.Count; i++)
            {
                Border c = _trackedCards[i];
                if (c.Visibility != Visibility.Visible || c.ActualWidth <= 0 || c.ActualHeight <= 0) continue;
                try
                {
                    Rect r = c.TransformToAncestor(_rootGrid).TransformBounds(new Rect(0, 0, c.ActualWidth, c.ActualHeight));
                    if (r.Bottom <= clipTop || r.Top >= LogicalHeight) continue;
                    if (r.Top > clipTop && r.Top < LogicalHeight)
                    {
                        rects.Add(r);
                    }
                }
                catch { }
            }

            double heroBottom = LogicalHeight * 0.72;
            try
            {
                if (_hourlyCard.ActualHeight > 0)
                {
                    Rect hr = _hourlyCard.TransformToAncestor(_rootGrid).TransformBounds(new Rect(0, 0, _hourlyCard.ActualWidth, _hourlyCard.ActualHeight));
                    heroBottom = Math.Max(48.0, hr.Top);
                }
            }
            catch { }

            _fxEngine.UpdateCardRects(rects, heroBottom);
        }

        private void RenderPreviewStrip()
        {
            _previewStrip.Children.Clear();
            Style flatBtn = CreateFlatButtonStyle();
            for (int i = 0; i < SceneKeys.Length; i++)
            {
                string key = SceneKeys[i];
                string label = SceneLabels[i];
                bool active = (string.IsNullOrEmpty(_previewScene) && key == null) || (_previewScene == key);

                Button pill = new Button();
                pill.Style = flatBtn;
                pill.Tag = new CornerRadius(6);
                pill.Content = label;
                pill.FontSize = 11.5;
                pill.FontWeight = active ? FontWeights.SemiBold : FontWeights.Normal;
                pill.Padding = new Thickness(10, 4, 10, 4);
                pill.Margin = new Thickness(0, 0, 5, 5);
                pill.BorderThickness = new Thickness(1);
                pill.Background = active ? (Brush)_pal.Accent : _pal.ControlBg;
                pill.BorderBrush = active ? (Brush)_pal.Accent : _pal.ControlStroke;
                pill.Foreground = active ? _pal.AccentText : _pal.TextPrimary;
                pill.Cursor = Cursors.Hand;
                string capturedKey = key;
                string capturedLabel = label;
                pill.Click += delegate
                {
                    _previewScene = capturedKey;
                    RenderPreviewStrip();
                    SyncSceneAndTheme(false);
                    UpdateTopbarButtonStyles();
                    if (PreviewSceneChanged != null)
                    {
                        PreviewSceneChanged(_previewScene ?? "", _previewScene != null ? capturedLabel : "");
                    }
                };
                _previewStrip.Children.Add(pill);
            }
        }

        private string ActiveSceneKey()
        {
            if (!string.IsNullOrEmpty(_previewScene)) return _previewScene;
            if (_weather != null && _weather.Current != null && !string.IsNullOrEmpty(_weather.Current.SceneKey))
                return _weather.Current.SceneKey;
            return "clear-day";
        }

        private void SyncSceneAndTheme(bool instant)
        {
            bool light = IsEffectiveLightTheme();
            _pal = light ? FluentThemePalette.Light : FluentThemePalette.Dark;
            _fxEngine.SetLightTheme(light);

            string sk = ActiveSceneKey();
            int h = 12;
            if (!string.IsNullOrEmpty(_previewScene))
            {
                for (int i = 0; i < SceneKeys.Length; i++)
                {
                    if (SceneKeys[i] == _previewScene) { h = SceneHours[i]; break; }
                }
            }
            else if (_weather != null && _weather.Current != null)
            {
                h = _weather.Current.LocalHour;
            }
            _fxEngine.SetScene(sk, h, instant);
            ApplyThemeToStaticChrome();
            ScheduleCardRectSync();
        }

        private void RenderSavedCities()
        {
            _savedCitiesList.Children.Clear();
            List<CityInfo> list = (_config != null && _config.SavedCities != null) ? _config.SavedCities : new List<CityInfo>();
            CityInfo cur = (_config != null) ? _config.CurrentCity : null;
            if (list.Count == 0)
            {
                _savedCitiesList.Children.Add(new TextBlock { Text = "暂无保存的城市", FontSize = 12, Foreground = _pal.TextMuted, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 8, 0, 8) });
                return;
            }
            for (int i = 0; i < list.Count; i++)
            {
                CityInfo c = list[i];
                bool isCur = cur != null && Math.Abs(cur.Latitude - c.Latitude) < 0.08 && Math.Abs(cur.Longitude - c.Longitude) < 0.08;
                Border row = BuildCityRow(c, isCur, list.Count > 1, delegate
                {
                    _isCityDrawerOpen = false;
                    _cityDrawer.Visibility = Visibility.Collapsed;
                    if (SelectCityRequested != null) SelectCityRequested(c);
                }, delegate
                {
                    if (RemoveCityRequested != null) RemoveCityRequested(c);
                });
                _savedCitiesList.Children.Add(row);
            }
        }

        private Border BuildCityRow(CityInfo c, bool isCur, bool canDelete, Action onSelect, Action onDelete)
        {
            Border row = new Border();
            row.CornerRadius = new CornerRadius(6);
            row.Padding = new Thickness(10, 7, 8, 7);
            row.Margin = new Thickness(0, 0, 0, 3);
            row.Background = isCur ? (Brush)_pal.NowItemBg : Brushes.Transparent;
            row.BorderBrush = isCur ? (Brush)_pal.Accent : Brushes.Transparent;
            row.BorderThickness = isCur ? new Thickness(3, 0, 0, 0) : new Thickness(0);
            row.Cursor = Cursors.Hand;
            row.MouseEnter += delegate { if (!isCur) row.Background = _pal.ControlSubtleHover; };
            row.MouseLeave += delegate { if (!isCur) row.Background = Brushes.Transparent; };

            Grid g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            StackPanel main = new StackPanel();
            main.Children.Add(new TextBlock
            {
                Text = c.Name + (isCur ? " ✓" : ""),
                FontSize = 13,
                FontWeight = FontWeights.SemiBold,
                Foreground = _pal.TextPrimary
            });
            string sub = JoinNonEmpty(" · ", c.Admin, c.Country);
            if (!string.IsNullOrEmpty(sub))
            {
                main.Children.Add(new TextBlock { Text = sub, FontSize = 11, Foreground = _pal.TextMuted, TextTrimming = TextTrimming.CharacterEllipsis });
            }
            g.Children.Add(main);

            if (canDelete && onDelete != null)
            {
                Button del = new Button();
                del.Style = CreateFlatButtonStyle();
                del.Tag = new CornerRadius(6);
                del.Width = 24; del.Height = 24;
                del.Content = "×";
                del.FontSize = 15;
                del.Foreground = _pal.TextMuted;
                del.Background = Brushes.Transparent;
                del.BorderThickness = new Thickness(0);
                del.Cursor = Cursors.Hand;
                del.Click += delegate(object s, RoutedEventArgs ev) { ev.Handled = true; onDelete(); };
                Grid.SetColumn(del, 1);
                g.Children.Add(del);
            }

            row.Child = g;
            row.MouseLeftButtonUp += delegate { if (onSelect != null) onSelect(); };
            return row;
        }

        private static string JoinNonEmpty(string sep, string a, string b)
        {
            if (!string.IsNullOrEmpty(a) && !string.IsNullOrEmpty(b)) return a + sep + b;
            return !string.IsNullOrEmpty(a) ? a : (b ?? "");
        }

        private string FmtTemp(double tempC)
        {
            bool useF = _config != null && _config.UseFahrenheit;
            return TempHelper.FormatShort(tempC, useF);
        }

        private void RenderAll()
        {
            RenderSavedCities();
            ApplyThemeToStaticChrome();
            RenderPreviewStrip();

            if (_weather == null || _weather.Current == null) return;
            CurrentWeather cur = _weather.Current;

            string cityName = _weather.City != null ? _weather.City.Name : "--";
            _topbarCityText.Text = cityName;
            _heroCity.Text = cityName;
            _heroTemp.Text = FmtTemp(cur.Temperature);
            _heroCond.Text = cur.ConditionText;

            double todayMax = (_weather.Daily != null && _weather.Daily.Count > 0) ? _weather.Daily[0].TempMax : cur.Temperature;
            double todayMin = (_weather.Daily != null && _weather.Daily.Count > 0) ? _weather.Daily[0].TempMin : cur.Temperature;
            _heroHiLow.Text = string.Format("最高 {0}   最低 {1}", FmtTemp(todayMax), FmtTemp(todayMin));

            _heroMeta.Children.Clear();
            if (!string.IsNullOrEmpty(_weather.UpdatedAt))
            {
                _heroMeta.Children.Add(new TextBlock
                {
                    Text = "更新于 " + _weather.UpdatedAt,
                    FontSize = 12,
                    Foreground = new SolidColorBrush(Color.FromArgb(204, 255, 255, 255)),
                    VerticalAlignment = VerticalAlignment.Center
                });
            }
            if (_weather.IsCached)
            {
                Border chip = new Border
                {
                    Background = new SolidColorBrush(Color.FromArgb(56, 0, 0, 0)),
                    BorderBrush = new SolidColorBrush(Color.FromArgb(51, 255, 255, 255)),
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(4),
                    Padding = new Thickness(6, 1, 6, 1),
                    Margin = new Thickness(6, 0, 0, 0)
                };
                chip.Child = new TextBlock { Text = "缓存", FontSize = 10, Foreground = Brushes.White };
                _heroMeta.Children.Add(chip);
            }

            _trackedCards.Clear();
            UpdateCardChrome(_hourlyCard, _dailyCard, _aqiCard);

            RenderHourly(_weather.Hourly ?? new List<HourlyItem>());
            RenderDaily(_weather.Daily ?? new List<DailyItem>(), cur.Temperature);
            RenderAqi(cur);
            RenderBento(cur, (_weather.Daily != null && _weather.Daily.Count > 0) ? _weather.Daily[0] : null);

            _trackedCards.Add(_hourlyCard);
            _trackedCards.Add(_dailyCard);
            if (_aqiCard.Visibility == Visibility.Visible) _trackedCards.Add(_aqiCard);

            SyncSceneAndTheme(false);
        }

        private void UpdateCardChrome(params Border[] cards)
        {
            for (int i = 0; i < cards.Length; i++)
            {
                Border c = cards[i];
                c.Background = _pal.CardBg;
                c.BorderBrush = _pal.CardStroke;
                StackPanel sp = c.Child as StackPanel;
                if (sp != null && sp.Children.Count > 0)
                {
                    Border hdr = sp.Children[0] as Border;
                    if (hdr != null)
                    {
                        hdr.BorderBrush = _pal.Divider;
                        StackPanel hsp = hdr.Child as StackPanel;
                        if (hsp != null && hsp.Children.Count > 1)
                        {
                            TextBlock tb = hsp.Children[1] as TextBlock;
                            if (tb != null) tb.Foreground = _pal.TextMuted;
                        }
                    }
                }
            }
        }

        private void RenderHourly(List<HourlyItem> hourly)
        {
            _hourlyStrip.Children.Clear();
            for (int i = 0; i < hourly.Count; i++)
            {
                HourlyItem item = hourly[i];
                bool isNow = (i == 0);
                Border cell = new Border();
                cell.Width = 54;
                cell.CornerRadius = new CornerRadius(6);
                cell.Padding = new Thickness(2, 6, 2, 6);
                cell.Margin = new Thickness(0, 0, 4, 0);
                cell.Background = isNow ? (Brush)_pal.NowItemBg : Brushes.Transparent;
                cell.BorderBrush = isNow ? (Brush)_pal.NowItemStroke : Brushes.Transparent;
                cell.BorderThickness = new Thickness(1);
                cell.MouseEnter += delegate { if (!isNow) cell.Background = _pal.ControlSubtleHover; };
                cell.MouseLeave += delegate { if (!isNow) cell.Background = Brushes.Transparent; };

                StackPanel sp = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };
                sp.Children.Add(new TextBlock
                {
                    Text = item.HourLabel,
                    FontSize = 11.5,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = isNow ? _pal.Accent : _pal.TextSecondary,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    Margin = new Thickness(0, 0, 0, 5)
                });
                Image icon = new Image
                {
                    Source = WeatherIconFactory.GetWeatherIconImage(item.IconKey, _pal.IsLight),
                    Width = 22,
                    Height = 22,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    Margin = new Thickness(0, 0, 0, 3)
                };
                sp.Children.Add(icon);
                sp.Children.Add(new TextBlock
                {
                    Text = item.PrecipProb >= 15 ? (item.PrecipProb.ToString() + "%") : "",
                    FontSize = 10,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = _pal.AccentRain,
                    Height = 13,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    Margin = new Thickness(0, 0, 0, 2)
                });
                sp.Children.Add(new TextBlock
                {
                    Text = FmtTemp(item.Temperature),
                    FontSize = 13.5,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = _pal.TextPrimary,
                    HorizontalAlignment = HorizontalAlignment.Center
                });
                cell.Child = sp;
                _hourlyStrip.Children.Add(cell);
            }
        }

        private void RenderDaily(List<DailyItem> daily, double currentTempC)
        {
            _dailyList.Children.Clear();
            _dailyItemBorders.Clear();
            _dailyDetailPanels.Clear();
            if (daily.Count == 0) return;

            double weekMin = double.MaxValue;
            double weekMax = double.MinValue;
            for (int i = 0; i < daily.Count; i++)
            {
                if (daily[i].TempMin < weekMin) weekMin = daily[i].TempMin;
                if (daily[i].TempMax > weekMax) weekMax = daily[i].TempMax;
            }
            double span = Math.Max(1.0, weekMax - weekMin);

            for (int i = 0; i < daily.Count; i++)
            {
                DailyItem d = daily[i];
                Border itemWrap = new Border();
                itemWrap.BorderBrush = _pal.Divider;
                itemWrap.BorderThickness = new Thickness(0, 0, 0, i < daily.Count - 1 ? 1 : 0);

                StackPanel itemStack = new StackPanel();
                Border rowBtn = new Border { CornerRadius = new CornerRadius(6), Padding = new Thickness(4, 8, 4, 8), Cursor = Cursors.Hand, Background = Brushes.Transparent };
                rowBtn.MouseEnter += delegate { rowBtn.Background = _pal.ControlSubtleHover; };
                rowBtn.MouseLeave += delegate { rowBtn.Background = Brushes.Transparent; };

                Grid rg = new Grid();
                rg.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(48) });
                rg.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(40) });
                rg.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(34) });
                rg.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                rg.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(34) });

                StackPanel dayCol = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
                dayCol.Children.Add(new TextBlock { Text = d.DayLabel, FontSize = 13, FontWeight = FontWeights.SemiBold, Foreground = _pal.TextPrimary });
                dayCol.Children.Add(new TextBlock { Text = d.DateShort, FontSize = 10, Foreground = _pal.TextMuted });
                rg.Children.Add(dayCol);

                StackPanel iconCol = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
                iconCol.Children.Add(new Image { Source = WeatherIconFactory.GetWeatherIconImage(d.IconKey, _pal.IsLight), Width = 20, Height = 20 });
                if (d.PrecipProbMax >= 20)
                {
                    iconCol.Children.Add(new TextBlock { Text = d.PrecipProbMax.ToString() + "%", FontSize = 9.5, FontWeight = FontWeights.SemiBold, Foreground = _pal.AccentRain, HorizontalAlignment = HorizontalAlignment.Center });
                }
                Grid.SetColumn(iconCol, 1);
                rg.Children.Add(iconCol);

                TextBlock minTb = new TextBlock { Text = FmtTemp(d.TempMin), FontSize = 12.5, Foreground = _pal.TextMuted, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 0) };
                Grid.SetColumn(minTb, 2);
                rg.Children.Add(minTb);

                bool isToday = (i == 0);
                Canvas barCanvas = new Canvas { MinWidth = 80, Height = 12, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Stretch };
                barCanvas.SizeChanged += delegate(object s, SizeChangedEventArgs ev)
                {
                    RebuildTempBar((Canvas)s, d, weekMin, span, currentTempC, isToday);
                };
                RebuildTempBar(barCanvas, d, weekMin, span, currentTempC, isToday);
                Grid.SetColumn(barCanvas, 3);
                rg.Children.Add(barCanvas);

                TextBlock maxTb = new TextBlock { Text = FmtTemp(d.TempMax), FontSize = 12.5, FontWeight = FontWeights.SemiBold, Foreground = _pal.TextPrimary, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 0, 0) };
                Grid.SetColumn(maxTb, 4);
                rg.Children.Add(maxTb);

                rowBtn.Child = rg;
                itemStack.Children.Add(rowBtn);

                Grid detail = new Grid { Margin = new Thickness(8, 2, 8, 10) };
                detail.Visibility = (_expandedDayIndex == i) ? Visibility.Visible : Visibility.Collapsed;
                detail.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                detail.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(14) });
                detail.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                detail.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                detail.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                detail.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

                AddDetailPair(detail, 0, 0, "天气", d.ConditionText);
                AddDetailPair(detail, 0, 2, "降水量", d.PrecipSum.ToString("0.0", CultureInfo.InvariantCulture) + " mm");
                AddDetailPair(detail, 1, 0, "最大风速", d.WindSpeedMax.ToString("0.0", CultureInfo.InvariantCulture) + " km/h");
                AddDetailPair(detail, 1, 2, "最高紫外线", d.UvMax.ToString("0.0", CultureInfo.InvariantCulture));
                AddDetailPair(detail, 2, 0, "日出", string.IsNullOrEmpty(d.Sunrise) ? "--:--" : d.Sunrise);
                AddDetailPair(detail, 2, 2, "日落", string.IsNullOrEmpty(d.Sunset) ? "--:--" : d.Sunset);

                itemStack.Children.Add(detail);
                itemWrap.Child = itemStack;

                int idx = i;
                rowBtn.MouseLeftButtonUp += delegate
                {
                    if (_expandedDayIndex >= 0 && _expandedDayIndex != idx && _expandedDayIndex < _dailyDetailPanels.Count)
                    {
                        _dailyDetailPanels[_expandedDayIndex].Visibility = Visibility.Collapsed;
                    }
                    if (_expandedDayIndex == idx)
                    {
                        _expandedDayIndex = -1;
                        detail.Visibility = Visibility.Collapsed;
                    }
                    else
                    {
                        _expandedDayIndex = idx;
                        detail.Visibility = Visibility.Visible;
                    }
                    ScheduleCardRectSync();
                };

                _dailyItemBorders.Add(itemWrap);
                _dailyDetailPanels.Add(detail);
                _dailyList.Children.Add(itemWrap);
            }
        }

        private void RebuildTempBar(Canvas canvas, DailyItem d, double weekMin, double span, double currentTempC, bool isToday)
        {
            double w = canvas.ActualWidth > 10 ? canvas.ActualWidth : canvas.Width;
            if (double.IsNaN(w) || w <= 0) w = 148.0;
            canvas.Children.Clear();

            Border track = new Border { Width = w, Height = 4, CornerRadius = new CornerRadius(2), Background = _pal.TrackBg };
            Canvas.SetTop(track, 4);
            canvas.Children.Add(track);

            double left = ((d.TempMin - weekMin) / span) * w;
            double barW = Math.Max(w * 0.06, ((d.TempMax - d.TempMin) / span) * w);
            if (left + barW > w) barW = w - left;
            LinearGradientBrush barGrad = new LinearGradientBrush(
                WeatherIconFactory.TempToColor(d.TempMin),
                WeatherIconFactory.TempToColor(d.TempMax),
                new Point(0, 0.5), new Point(1, 0.5));
            barGrad.Freeze();
            Border fill = new Border { Width = Math.Max(4, barW), Height = 4, CornerRadius = new CornerRadius(2), Background = barGrad };
            Canvas.SetLeft(fill, left);
            Canvas.SetTop(fill, 4);
            canvas.Children.Add(fill);

            if (isToday)
            {
                double dotNorm = Math.Max(0.0, Math.Min(1.0, (currentTempC - weekMin) / span));
                Border dot = new Border
                {
                    Width = 9,
                    Height = 9,
                    CornerRadius = new CornerRadius(4.5),
                    Background = _pal.DotBg,
                    BorderBrush = _pal.Accent,
                    BorderThickness = new Thickness(2)
                };
                Canvas.SetLeft(dot, dotNorm * w - 4.5);
                Canvas.SetTop(dot, 1.5);
                canvas.Children.Add(dot);
            }
        }

        private void AddDetailPair(Grid grid, int row, int col, string label, string value)
        {
            Grid pair = new Grid { Margin = new Thickness(0, 2, 0, 2) };
            pair.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            pair.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            pair.Children.Add(new TextBlock { Text = label, FontSize = 11.5, Foreground = _pal.TextMuted });
            TextBlock vt = new TextBlock { Text = value, FontSize = 11.5, Foreground = _pal.TextSecondary, HorizontalAlignment = HorizontalAlignment.Right };
            Grid.SetColumn(vt, 1);
            pair.Children.Add(vt);
            Grid.SetRow(pair, row);
            Grid.SetColumn(pair, col);
            grid.Children.Add(pair);
        }

        private void RenderAqi(CurrentWeather cur)
        {
            if (!cur.Aqi.HasValue)
            {
                _aqiCard.Visibility = Visibility.Collapsed;
                return;
            }
            _aqiCard.Visibility = Visibility.Visible;
            _aqiValue.Text = cur.Aqi.Value.ToString();
            _aqiValue.Foreground = _pal.TextPrimary;
            _aqiLevel.Text = cur.AqiLabel ?? "";
            _aqiLevel.Foreground = _pal.TextPrimary;
            _aqiPm.Text = cur.Pm25.HasValue ? ("PM2.5 " + cur.Pm25.Value.ToString("0.0", CultureInfo.InvariantCulture) + " μg/m³") : "";
            _aqiPm.Foreground = _pal.TextSecondary;
            double pct = Math.Max(0.02, Math.Min(0.98, cur.Aqi.Value / 300.0));
            _aqiDot.Margin = new Thickness(pct * 336.0, 0, 0, 0);
            _aqiDot.Background = _pal.DotBg;
            _aqiDot.BorderBrush = _pal.DotStroke;
            _aqiDesc.Text = GetAqiTip(cur.Aqi.Value);
            _aqiDesc.Foreground = _pal.TextSecondary;
        }

        private void RenderBento(CurrentWeather cur, DailyItem today)
        {
            _bentoGrid.Children.Clear();
            _bentoGrid.RowDefinitions.Clear();
            for (int r = 0; r < 4; r++)
            {
                _bentoGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            }

            double feelsDiff = cur.ApparentTemperature - cur.Temperature;
            string feelsTip = Math.Abs(feelsDiff) < 1.2 ? "与实际温度基本一致"
                : (feelsDiff > 0 ? "湿度或阳光使体感更暖" : "风力使体感略凉");

            string uvLabel; string uvTip;
            GetUvInfo(cur.UvIndex, out uvLabel, out uvTip);
            double uvPct = Math.Max(0.03, Math.Min(0.97, cur.UvIndex / 11.0));

            string visTip = cur.VisibilityKm >= 10 ? "视野非常清晰"
                : (cur.VisibilityKm >= 5 ? "能见度较好" : "能见度较低，出行注意安全");
            string pressureTip = cur.Pressure > 1020 ? "高气压，天气趋于稳定"
                : (cur.Pressure < 1005 ? "低气压，注意天气变化" : "气压处于正常范围");
            string sunrise = (today != null && !string.IsNullOrEmpty(today.Sunrise)) ? today.Sunrise : "--:--";
            string sunset = (today != null && !string.IsNullOrEmpty(today.Sunset)) ? today.Sunset : "--:--";
            string precipTip = cur.Precipitation > 0 ? "当前有降水活动"
                : (today != null && today.PrecipSum > 0 ? ("今日预计 " + today.PrecipSum.ToString("0.0", CultureInfo.InvariantCulture) + " mm") : "今日无明显降水");

            // Row 0
            PlaceBentoCard(BuildMetricCard("thermometer", "体感温度", FmtTemp(cur.ApparentTemperature), null, null, feelsTip), 0, 0);

            Border uvCard = CreateBentoBase("sun", "紫外线指数");
            DockPanel uvBody = (DockPanel)uvCard.Child;
            StackPanel uvTop = new StackPanel();
            uvTop.Children.Add(MakeMetricValue(cur.UvIndex.ToString("0.0", CultureInfo.InvariantCulture), null, 25));
            uvTop.Children.Add(new TextBlock { Text = uvLabel, FontSize = 12, FontWeight = FontWeights.SemiBold, Foreground = _pal.TextPrimary, Margin = new Thickness(0, 1, 0, 0) });
            Border uvDot;
            uvTop.Children.Add(BuildGradientBar(WeatherIconFactory.UvGradientBrush, out uvDot));
            uvDot.Margin = new Thickness(uvPct * 150.0, 0, 0, 0);
            DockPanel.SetDock(uvTop, Dock.Top);
            uvBody.Children.Add(uvTop);
            uvBody.Children.Add(new TextBlock { Text = uvTip, FontSize = 11, Foreground = _pal.TextSecondary, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Bottom });
            PlaceBentoCard(uvCard, 0, 2);

            // Row 1
            PlaceBentoCard(BuildMetricCard("droplet", "湿度", cur.Humidity.ToString(), "%", null, "当前露点温度约 " + FmtTemp(cur.DewPoint)), 1, 0);

            Border windCard = CreateBentoBase("wind", "风力风向");
            DockPanel windBody = (DockPanel)windCard.Child;
            Grid wg = new Grid { VerticalAlignment = VerticalAlignment.Bottom };
            wg.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            wg.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            StackPanel wLeft = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            wLeft.Children.Add(MakeMetricValue(cur.WindSpeed.ToString("0", CultureInfo.InvariantCulture), "km/h", 21));
            wLeft.Children.Add(new TextBlock { Text = GetWindDirectionText(cur.WindDirection) + " " + GetBeaufortScale(cur.WindSpeed), FontSize = 11.5, FontWeight = FontWeights.SemiBold, Foreground = _pal.TextPrimary, Margin = new Thickness(0, 2, 0, 0) });
            wg.Children.Add(wLeft);
            UIElement compass = WeatherIconFactory.CreateWindCompass(cur.WindDirection, _pal);
            Grid.SetColumn(compass, 1);
            wg.Children.Add(compass);
            windBody.Children.Add(wg);
            PlaceBentoCard(windCard, 1, 2);

            // Row 2
            Border sunCard = CreateBentoBase("sunrise", "日出 / 日落");
            DockPanel sunBody = (DockPanel)sunCard.Child;
            TextBlock riseTb = MakeMetricValue(sunrise, null, 22);
            DockPanel.SetDock(riseTb, Dock.Top);
            sunBody.Children.Add(riseTb);
            TextBlock setTb = new TextBlock { Text = "日落：" + sunset, FontSize = 11, Foreground = _pal.TextSecondary };
            DockPanel.SetDock(setTb, Dock.Bottom);
            sunBody.Children.Add(setTb);
            UIElement arc = WeatherIconFactory.CreateSolarArc(sunrise, sunset, cur.LocalHour, _pal);
            sunBody.Children.Add(arc);
            PlaceBentoCard(sunCard, 2, 0);

            Border pressCard = CreateBentoBase("gauge", "气压");
            DockPanel pressBody = (DockPanel)pressCard.Child;
            Grid pg = new Grid { VerticalAlignment = VerticalAlignment.Bottom };
            pg.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            pg.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            StackPanel pLeft = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            pLeft.Children.Add(MakeMetricValue(Math.Round(cur.Pressure).ToString(CultureInfo.InvariantCulture), "hPa", 20));
            pLeft.Children.Add(new TextBlock { Text = pressureTip, FontSize = 10.8, Foreground = _pal.TextSecondary, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 0) });
            pg.Children.Add(pLeft);
            UIElement pGauge = WeatherIconFactory.CreatePressureGauge(cur.Pressure, _pal);
            Grid.SetColumn(pGauge, 1);
            pg.Children.Add(pGauge);
            pressBody.Children.Add(pg);
            PlaceBentoCard(pressCard, 2, 2);

            // Row 3
            PlaceBentoCard(BuildMetricCard("eye", "能见度", cur.VisibilityKm.ToString("0.0", CultureInfo.InvariantCulture), "km", null, visTip), 3, 0);
            PlaceBentoCard(BuildMetricCard("cloud-rain", "降水量", cur.Precipitation.ToString("0.0", CultureInfo.InvariantCulture), "mm", null, precipTip), 3, 2);
        }

        private void PlaceBentoCard(Border card, int row, int col)
        {
            card.Margin = new Thickness(0, 0, 0, row < 3 ? 8 : 0);
            Grid.SetRow(card, row);
            Grid.SetColumn(card, col);
            _bentoGrid.Children.Add(card);
            _trackedCards.Add(card);
        }

        private Border CreateBentoBase(string glyph, string title)
        {
            Border b = CreateFluentCard();
            b.MinHeight = 122;
            DockPanel dp = new DockPanel { LastChildFill = true };
            UIElement hdr = CreateCardHeader(glyph, title, false);
            DockPanel.SetDock(hdr, Dock.Top);
            dp.Children.Add(hdr);
            b.Child = dp;
            return b;
        }

        private Border BuildMetricCard(string glyph, string title, string value, string unit, string sub, string footer)
        {
            Border b = CreateBentoBase(glyph, title);
            DockPanel dp = (DockPanel)b.Child;
            TextBlock val = MakeMetricValue(value, unit, 25);
            DockPanel.SetDock(val, Dock.Top);
            dp.Children.Add(val);
            if (!string.IsNullOrEmpty(sub))
            {
                TextBlock st = new TextBlock { Text = sub, FontSize = 12, FontWeight = FontWeights.SemiBold, Foreground = _pal.TextPrimary, Margin = new Thickness(0, 2, 0, 0) };
                DockPanel.SetDock(st, Dock.Top);
                dp.Children.Add(st);
            }
            TextBlock ft = new TextBlock { Text = footer, FontSize = 11, Foreground = _pal.TextSecondary, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Bottom };
            dp.Children.Add(ft);
            return b;
        }

        private TextBlock MakeMetricValue(string value, string unit, double fontSize)
        {
            TextBlock tb = new TextBlock();
            tb.Foreground = _pal.TextPrimary;
            tb.FontSize = fontSize;
            tb.FontWeight = FontWeights.SemiBold;
            tb.Inlines.Add(new Run(value));
            if (!string.IsNullOrEmpty(unit))
            {
                Run ur = new Run(" " + unit);
                ur.FontSize = 12;
                ur.FontWeight = FontWeights.Normal;
                ur.Foreground = _pal.TextSecondary;
                tb.Inlines.Add(ur);
            }
            return tb;
        }

        private void ShowToast(string text, bool isError)
        {
            if (string.IsNullOrEmpty(text)) return;
            _toastText.Text = text;
            _toastBorder.Background = isError ? _pal.ToastErrorBg : _pal.ToastBg;
            AnimateToast(true);
            _toastTimer.Stop();
            _toastTimer.Start();
        }

        private void AnimateToast(bool show)
        {
            Duration dur = new Duration(TimeSpan.FromMilliseconds(180));
            _toastBorder.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(show ? 1.0 : 0.0, dur));
            _toastTranslate.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(show ? 0.0 : 18.0, dur));
        }

        public void PushWeather(WeatherPayload payload)
        {
            _weather = payload;
            StopRefreshSpin();
            RenderAll();
        }

        private void RenderSettingsDrawer()
        {
            if (_settingsContent == null) return;
            _settingsContent.Children.Clear();

            AddSettingSection("桌面卡片");
            WrapPanel cardRow = new WrapPanel { Margin = new Thickness(0, 0, 0, 6) };
            bool showCard = (_config == null || _config.ShowDesktopCard != false);
            WidgetCardSize cSize = (_config != null) ? _config.DesktopCardSize : WidgetCardSize.Medium;
            WidgetCardStyle cStyle = (_config != null) ? _config.DesktopCardStyle : WidgetCardStyle.Glass;
            bool cTop = (_config != null && _config.DesktopCardTopMost);
            bool cLock = (_config != null && _config.DesktopCardLocked);

            cardRow.Children.Add(MakeOptionPill(showCard ? "✓ 显示卡片" : "显示卡片", showCard, delegate { if (ShowDesktopCardToggled != null) ShowDesktopCardToggled(); }));
            cardRow.Children.Add(MakeOptionPill("小 1×1", cSize == WidgetCardSize.Small, delegate { if (DesktopCardSizeChanged != null) DesktopCardSizeChanged(WidgetCardSize.Small); }));
            cardRow.Children.Add(MakeOptionPill("中 2×1", cSize == WidgetCardSize.Medium, delegate { if (DesktopCardSizeChanged != null) DesktopCardSizeChanged(WidgetCardSize.Medium); }));
            cardRow.Children.Add(MakeOptionPill("大 2×2", cSize == WidgetCardSize.Large, delegate { if (DesktopCardSizeChanged != null) DesktopCardSizeChanged(WidgetCardSize.Large); }));
            cardRow.Children.Add(MakeOptionPill("磨砂玻璃", cStyle == WidgetCardStyle.Glass, delegate { if (DesktopCardStyleChanged != null) DesktopCardStyleChanged(WidgetCardStyle.Glass); }));
            cardRow.Children.Add(MakeOptionPill("极简纯色", cStyle == WidgetCardStyle.Minimal, delegate { if (DesktopCardStyleChanged != null) DesktopCardStyleChanged(WidgetCardStyle.Minimal); }));
            cardRow.Children.Add(MakeOptionPill("贴附桌面", !cTop, delegate { if (cTop && DesktopCardTopMostToggled != null) DesktopCardTopMostToggled(); }));
            cardRow.Children.Add(MakeOptionPill("置顶悬浮", cTop, delegate { if (!cTop && DesktopCardTopMostToggled != null) DesktopCardTopMostToggled(); }));
            cardRow.Children.Add(MakeOptionPill(cLock ? "🔒 已锁定" : "锁定位置", cLock, delegate { if (DesktopCardLockedToggled != null) DesktopCardLockedToggled(); }));
            cardRow.Children.Add(MakeOptionPill("重置位置", false, delegate { if (DesktopCardResetPositionRequested != null) DesktopCardResetPositionRequested(); }));
            _settingsContent.Children.Add(cardRow);

            string curTheme = (_config != null && !string.IsNullOrEmpty(_config.ThemeMode)) ? _config.ThemeMode : "system";
            AddSettingSection("外观主题");
            WrapPanel themeRow = new WrapPanel { Margin = new Thickness(0, 0, 0, 6) };
            themeRow.Children.Add(MakeOptionPill("跟随系统", curTheme == "system", delegate { if (ThemeChanged != null) ThemeChanged("system"); }));
            themeRow.Children.Add(MakeOptionPill("浅色", curTheme == "light", delegate { if (ThemeChanged != null) ThemeChanged("light"); }));
            themeRow.Children.Add(MakeOptionPill("深色", curTheme == "dark", delegate { if (ThemeChanged != null) ThemeChanged("dark"); }));
            _settingsContent.Children.Add(themeRow);

            string curTray = (_config != null && !string.IsNullOrEmpty(_config.TrayStyle)) ? _config.TrayStyle : "badge";
            AddSettingSection("托盘样式");
            WrapPanel trayRow = new WrapPanel { Margin = new Thickness(0, 0, 0, 6) };
            trayRow.Children.Add(MakeOptionPill("温度 + 图形", curTray == "badge", delegate { if (TrayStyleChanged != null) TrayStyleChanged("badge"); }));
            trayRow.Children.Add(MakeOptionPill("仅天气图形", curTray == "icon", delegate { if (TrayStyleChanged != null) TrayStyleChanged("icon"); }));
            _settingsContent.Children.Add(trayRow);

            AddSettingSection("快捷操作");
            WrapPanel actionRow = new WrapPanel { Margin = new Thickness(0, 0, 0, 0) };
            bool autoOn = (_config != null && _config.AutoStart);
            actionRow.Children.Add(MakeOptionPill(autoOn ? "✓ 开机自动启动" : "开机自动启动", autoOn, delegate { if (AutoStartToggled != null) AutoStartToggled(); }));
            _settingsContent.Children.Add(actionRow);
        }

        private void AddSettingSection(string title)
        {
            _settingsContent.Children.Add(new TextBlock
            {
                Text = title,
                FontSize = 11,
                FontWeight = FontWeights.SemiBold,
                Foreground = _pal.TextMuted,
                Margin = new Thickness(1, 2, 0, 5)
            });
        }

        private Button MakeOptionPill(string label, bool active, Action onClick)
        {
            Button pill = new Button();
            pill.Style = _flatBtnStyle;
            pill.Tag = new CornerRadius(6);
            pill.Content = label;
            pill.FontSize = 11.2;
            pill.FontWeight = active ? FontWeights.SemiBold : FontWeights.Normal;
            pill.Padding = new Thickness(9, 4, 9, 4);
            pill.Margin = new Thickness(0, 0, 5, 5);
            pill.BorderThickness = new Thickness(1);
            pill.Background = active ? (Brush)_pal.Accent : _pal.ControlBg;
            pill.BorderBrush = active ? (Brush)_pal.Accent : _pal.ControlStroke;
            pill.Foreground = active ? _pal.AccentText : _pal.TextPrimary;
            pill.Cursor = Cursors.Hand;
            pill.Click += delegate(object s, RoutedEventArgs ev)
            {
                ev.Handled = true;
                if (onClick != null) onClick();
            };
            return pill;
        }

        public void PushConfig(AppConfig config)
        {
            _config = config;
            if (config != null && !string.IsNullOrEmpty(config.ThemeMode))
            {
                _themeMode = config.ThemeMode;
            }
            if (_hwnd != IntPtr.Zero) ApplyWin11Chrome();
            RenderAll();
            if (_isSettingsOpen) RenderSettingsDrawer();
        }

        public void PushSearchResults(string query, List<CityInfo> results)
        {
            if ((_citySearchBox.Text ?? "").Trim() != (query ?? "").Trim()) return;
            _searchResultsSection.Visibility = Visibility.Visible;
            _searchResultsList.Children.Clear();
            if (results == null || results.Count == 0)
            {
                _searchResultsList.Children.Add(new TextBlock { Text = "未找到匹配城市", FontSize = 12, Foreground = _pal.TextMuted, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 8, 0, 8) });
                return;
            }
            for (int i = 0; i < results.Count; i++)
            {
                CityInfo c = results[i];
                Border row = BuildCityRow(c, false, false, delegate
                {
                    _citySearchBox.Text = "";
                    _searchResultsSection.Visibility = Visibility.Collapsed;
                    _isCityDrawerOpen = false;
                    _cityDrawer.Visibility = Visibility.Collapsed;
                    if (AddCityRequested != null) AddCityRequested(c);
                }, null);
                _searchResultsList.Children.Add(row);
            }
        }

        public void PushStatus(string text, bool isError)
        {
            StopRefreshSpin();
            if (!IsPopupShown) return;
            ShowToast(text, isError);
        }

        public void ShowNearPoint(DrawPoint anchorPoint)
        {
            ShowNearPoint(anchorPoint, true, false);
        }

        public void ShowNearPoint(DrawPoint anchorPoint, bool activate)
        {
            ShowNearPoint(anchorPoint, activate, false);
        }

        public void ShowNearPoint(DrawPoint anchorPoint, bool activate, bool waitForEnterOrDeactivate)
        {
            ShowNearRect(new DrawRect(anchorPoint.X - 38, anchorPoint.Y - 38, 76, 76), anchorPoint, activate, waitForEnterOrDeactivate);
        }

        public void ShowNearRect(DrawRect anchorRect, DrawPoint clickPoint)
        {
            ShowNearRect(anchorRect, clickPoint, true, false);
        }

        public void ShowNearRect(DrawRect anchorRect, DrawPoint clickPoint, bool activate)
        {
            ShowNearRect(anchorRect, clickPoint, activate, false);
        }

        public void ShowNearRect(DrawRect anchorRect, DrawPoint clickPoint, bool activate, bool waitForEnterOrDeactivate)
        {
            DrawPoint anchorPoint = new DrawPoint(anchorRect.Left + anchorRect.Width / 2, anchorRect.Top + anchorRect.Height / 2);
            _anchorPoint = clickPoint;
            _anchorGraceRect = DrawRect.Inflate(anchorRect, 8, 8);
            _trimTimer.Stop();

            if (_isFadingOut && IsVisible)
            {
                _hideFailsafeTimer.Stop();
                _isFadingOut = false;
                _isPopupShown = true;
                _outsideSinceUtc = null;
                _hasEnteredPopup = IsCursorInsidePopup();
                _waitForEnterOrDeactivate = waitForEnterOrDeactivate && !_hasEnteredPopup;
                _fxEngine.Start();
                AnimateShell(true);
                RaiseAndMaybeActivate(activate);
                _mouseTimer.Start();
                return;
            }

            if (_isPopupShown && IsVisible)
            {
                if (waitForEnterOrDeactivate)
                {
                    _waitForEnterOrDeactivate = !_hasEnteredPopup;
                    _outsideSinceUtc = null;
                }
                RaiseAndMaybeActivate(activate);
                return;
            }

            WinForms.Screen screen = WinForms.Screen.FromPoint(anchorPoint);
            DrawRect wa = screen.WorkingArea;
            DrawRect full = screen.Bounds;

            double scale = GetDpiScaleForPoint(anchorPoint);
            _pendingShowScale = scale;
            int w = (int)Math.Round(LogicalWidth * scale);
            int h = (int)Math.Round(LogicalHeight * scale);
            if (w > wa.Width - 20) w = Math.Max(320, wa.Width - 20);
            if (h > wa.Height - 24) h = Math.Max(420, wa.Height - 24);

            int x = anchorPoint.X - w / 2;
            int y = wa.Bottom - h - PopupGap;

            if (wa.Top > full.Top && anchorPoint.Y <= wa.Top + 10) y = wa.Top + PopupGap;
            else if (wa.Left > full.Left && anchorPoint.X <= wa.Left + 10) { x = wa.Left + PopupGap; y = anchorPoint.Y - h / 2; }
            else if (wa.Right < full.Right && anchorPoint.X >= wa.Right - 10) { x = wa.Right - w - PopupGap; y = anchorPoint.Y - h / 2; }

            if (x < wa.Left + PopupGap) x = wa.Left + PopupGap;
            if (x + w > wa.Right - PopupGap) x = wa.Right - w - PopupGap;
            if (y < wa.Top + PopupGap) y = wa.Top + PopupGap;
            if (y + h > wa.Bottom - PopupGap) y = wa.Bottom - h - PopupGap;

            _pendingShowPos = new DrawPoint(x, y);
            _pendingShowSize = new System.Drawing.Size(w, h);
            FinishShowPopup(activate, waitForEnterOrDeactivate);
        }

        private void FinishShowPopup(bool activate, bool waitForEnterOrDeactivate)
        {
            _isFadingOut = false;
            _isPopupShown = true;
            _outsideSinceUtc = null;

            ShowActivated = activate;
            _appShell.Opacity = 0.05;
            _shellTranslate.Y = 6.0;

            if (!IsVisible)
            {
                Show();
            }
            if (_hwnd == IntPtr.Zero) _hwnd = new WindowInteropHelper(this).Handle;

            ApplyWin11Chrome();
            SetWindowPos(_hwnd, HWND_TOPMOST, _pendingShowPos.X, _pendingShowPos.Y, _pendingShowSize.Width, _pendingShowSize.Height,
                activate ? SWP_SHOWWINDOW : SWP_NOACTIVATE);

            _hasEnteredPopup = IsCursorInsidePopup();
            _waitForEnterOrDeactivate = waitForEnterOrDeactivate && !_hasEnteredPopup;

            _fxEngine.Start();
            AnimateShell(true);
            ScheduleCardRectSync();

            if (activate)
            {
                SetForegroundWindow(_hwnd);
                Activate();
            }
            _mouseTimer.Start();
        }

        private void RaiseAndMaybeActivate(bool activate)
        {
            if (_hwnd == IntPtr.Zero) return;
            SetWindowPos(_hwnd, HWND_TOPMOST, 0, 0, 0, 0,
                SWP_NOMOVE | SWP_NOSIZE | (activate ? SWP_SHOWWINDOW : SWP_NOACTIVATE));
            if (activate)
            {
                SetForegroundWindow(_hwnd);
                Activate();
            }
        }

        private void AnimateShell(bool show)
        {
            Duration dur = new Duration(TimeSpan.FromMilliseconds(show ? 140 : 115));
            DoubleAnimation opAnim = new DoubleAnimation(show ? 1.0 : 0.0, dur);
            DoubleAnimation yAnim = new DoubleAnimation(show ? 0.0 : 6.0, dur);
            if (show)
            {
                CubicEase ease = new CubicEase { EasingMode = EasingMode.EaseOut };
                opAnim.EasingFunction = ease;
                yAnim.EasingFunction = ease;
            }
            else
            {
                opAnim.Completed += delegate
                {
                    if (_isFadingOut)
                    {
                        _hideFailsafeTimer.Stop();
                        FinishHidePopup();
                    }
                };
            }
            _appShell.BeginAnimation(UIElement.OpacityProperty, opAnim);
            _shellTranslate.BeginAnimation(TranslateTransform.YProperty, yAnim);
        }

        public void HideWithFade(bool fromDeactivate)
        {
            if (!_isPopupShown && !IsVisible) return;
            if (_isFadingOut) return;

            if (fromDeactivate) LastDeactivateHideUtc = DateTime.UtcNow;
            _mouseTimer.Stop();
            _outsideSinceUtc = null;

            if (!IsVisible)
            {
                FinishHidePopup();
                return;
            }

            _isFadingOut = true;
            AnimateShell(false);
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
            _fxEngine.Stop();
            Hide();

            _mainScroll.ScrollToVerticalOffset(0);
            _scrollVeil.Opacity = 0;
            _isTopbarScrolled = false;
            _isCityDrawerOpen = false;
            _cityDrawer.Visibility = Visibility.Collapsed;
            UpdateTopbarButtonStyles();

            _trimTimer.Stop();
            _trimTimer.Start();
        }

        private bool IsCursorInsidePopup()
        {
            if (_hwnd == IntPtr.Zero) return false;
            RECT r;
            if (!GetWindowRect(_hwnd, out r)) return false;
            DrawRect inflated = DrawRect.Inflate(DrawRect.FromLTRB(r.Left, r.Top, r.Right, r.Bottom), 4, 4);
            return inflated.Contains(WinForms.Cursor.Position);
        }

        private void OnMousePollTick(object sender, EventArgs e)
        {
            if (!_isPopupShown || _isFadingOut || !IsVisible)
            {
                _mouseTimer.Stop();
                return;
            }
            if (_isPinned)
            {
                _outsideSinceUtc = null;
                return;
            }

            DrawPoint cursor = WinForms.Cursor.Position;
            RECT r;
            if (_hwnd == IntPtr.Zero || !GetWindowRect(_hwnd, out r)) return;
            DrawRect inflated = DrawRect.Inflate(DrawRect.FromLTRB(r.Left, r.Top, r.Right, r.Bottom), 4, 4);

            if (inflated.Contains(cursor))
            {
                _hasEnteredPopup = true;
                _waitForEnterOrDeactivate = false;
                _outsideSinceUtc = null;
                return;
            }

            DrawRect trayGrace = _anchorGraceRect.IsEmpty
                ? new DrawRect(_anchorPoint.X - 38, _anchorPoint.Y - 38, 76, 76)
                : _anchorGraceRect;
            DrawRect bridge = ComputeBridgeRect(trayGrace, inflated);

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
            if (outsideMs >= threshold) HideWithFade(false);
        }

        private static DrawRect ComputeBridgeRect(DrawRect tray, DrawRect popup)
        {
            if (popup.Bottom <= tray.Top)
            {
                int left = Math.Max(popup.Left, tray.Left - 24);
                int right = Math.Min(popup.Right, tray.Right + 24);
                if (right < left) { left = Math.Min(popup.Left, tray.Left); right = Math.Max(popup.Right, tray.Right); }
                return DrawRect.FromLTRB(left, popup.Bottom - 8, right, tray.Top + 8);
            }
            if (popup.Top >= tray.Bottom)
            {
                int left = Math.Max(popup.Left, tray.Left - 24);
                int right = Math.Min(popup.Right, tray.Right + 24);
                if (right < left) { left = Math.Min(popup.Left, tray.Left); right = Math.Max(popup.Right, tray.Right); }
                return DrawRect.FromLTRB(left, tray.Bottom - 8, right, popup.Top + 8);
            }
            if (popup.Right <= tray.Left)
            {
                int top = Math.Max(popup.Top, tray.Top - 24);
                int bottom = Math.Min(popup.Bottom, tray.Bottom + 24);
                if (bottom < top) { top = Math.Min(popup.Top, tray.Top); bottom = Math.Max(popup.Bottom, tray.Bottom); }
                return DrawRect.FromLTRB(popup.Right - 8, top, tray.Left + 8, bottom);
            }
            if (popup.Left >= tray.Right)
            {
                int top = Math.Max(popup.Top, tray.Top - 24);
                int bottom = Math.Min(popup.Bottom, tray.Bottom + 24);
                if (bottom < top) { top = Math.Min(popup.Top, tray.Top); bottom = Math.Max(popup.Bottom, tray.Bottom); }
                return DrawRect.FromLTRB(tray.Right - 8, top, popup.Left + 8, bottom);
            }
            return DrawRect.Empty;
        }

        private void OnWindowDeactivated(object sender, EventArgs e)
        {
            if (!_isPopupShown || _isFadingOut || _isPinned) return;
            IntPtr fg = GetForegroundWindow();
            if (fg == _hwnd || (fg != IntPtr.Zero && IsChild(_hwnd, fg))) return;
            HideWithFade(true);
        }

        private double GetDpiScaleForPoint(DrawPoint pt)
        {
            try
            {
                POINT winPt;
                winPt.X = pt.X;
                winPt.Y = pt.Y;
                IntPtr hMon = MonitorFromPoint(winPt, MONITOR_DEFAULTTONEAREST);
                if (hMon != IntPtr.Zero)
                {
                    uint dpiX = 0, dpiY = 0;
                    if (GetDpiForMonitor(hMon, MDT_EFFECTIVE_DPI, out dpiX, out dpiY) == 0 && dpiX >= 72 && dpiX <= 480)
                    {
                        return dpiX / 96.0;
                    }
                }
            }
            catch { }
            try
            {
                if (_hwnd != IntPtr.Zero)
                {
                    uint dpi = GetDpiForWindow(_hwnd);
                    if (dpi >= 72 && dpi <= 480) return dpi / 96.0;
                }
            }
            catch { }
            return 1.0;
        }

        private static string GetWindDirectionText(int deg)
        {
            string[] dirs = new string[] { "北风", "东北风", "东风", "东南风", "南风", "西南风", "西风", "西北风" };
            int idx = (int)Math.Round((((deg % 360) + 360) % 360) / 45.0) % 8;
            return dirs[idx];
        }

        private static string GetBeaufortScale(double kmh)
        {
            double ms = kmh / 3.6;
            double[] th = new double[] { 0.2, 1.5, 3.3, 5.4, 7.9, 10.7, 13.8, 17.1, 20.7, 24.4, 28.4, 32.6 };
            for (int i = 0; i < th.Length; i++)
            {
                if (ms <= th[i]) return i.ToString() + "级";
            }
            return "12级+";
        }

        private static void GetUvInfo(double uv, out string label, out string tip)
        {
            if (uv < 3) { label = "弱"; tip = "无需特别防晒，可放心户外活动。"; }
            else if (uv < 6) { label = "中等"; tip = "建议涂抹防晒霜并佩戴太阳镜。"; }
            else if (uv < 8) { label = "强"; tip = "正午时段注意遮阳，加强防晒。"; }
            else if (uv < 11) { label = "很强"; tip = "尽量减少暴晒，外出需全面防护。"; }
            else { label = "极强"; tip = "避免长时间户外暴露。"; }
        }

        private static string GetAqiTip(int aqi)
        {
            if (aqi <= 50) return "空气清新，适合户外运动与通风。";
            if (aqi <= 100) return "空气质量良好，敏感人群注意适当防护。";
            if (aqi <= 150) return "轻度污染，建议减少长时间高强度户外活动。";
            if (aqi <= 200) return "中度污染，外出建议佩戴防护口罩。";
            if (aqi <= 300) return "重度污染，尽量减少外出并开启空气净化。";
            return "严重污染，建议避免户外活动并紧闭门窗。";
        }

        public static void RenderSettingsVerificationSnapshot(string outPath)
        {
            WeatherPopupWindow win = new WeatherPopupWindow(false);
            try
            {
                AppConfig cfg = new AppConfig();
                cfg.ThemeMode = "dark";
                cfg.CurrentCity = ConfigManager.DefaultCity();
                cfg.SavedCities.Add(cfg.CurrentCity);
                cfg.ShowDesktopCard = true;
                cfg.DesktopCardSize = WidgetCardSize.Medium;
                cfg.DesktopCardStyle = WidgetCardStyle.Glass;

                win._config = cfg;
                win._themeMode = "dark";
                win._weather = WeatherPayload.CreateMockSample();
                win._isSettingsOpen = true;
                win._settingsDrawer.Visibility = Visibility.Visible;
                win.RenderAll();
                win.RenderSettingsDrawer();
                win.UpdateTopbarButtonStyles();

                win._rootGrid.Measure(new Size(LogicalWidth, LogicalHeight));
                win._rootGrid.Arrange(new Rect(0, 0, LogicalWidth, LogicalHeight));
                win._rootGrid.UpdateLayout();

                RenderTargetBitmap rtb = new RenderTargetBitmap(LogicalWidth * 2, LogicalHeight * 2, 192, 192, PixelFormats.Pbgra32);
                rtb.Render(win._rootGrid);

                PngBitmapEncoder encoder = new PngBitmapEncoder();
                encoder.Frames.Add(BitmapFrame.Create(rtb));
                using (FileStream fs = new FileStream(outPath, FileMode.Create, FileAccess.Write))
                {
                    encoder.Save(fs);
                }
            }
            finally
            {
                win.Dispose();
            }
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _mouseTimer.Stop();
            _hideFailsafeTimer.Stop();
            _trimTimer.Stop();
            _toastTimer.Stop();
            _searchTimer.Stop();
            _refreshSpinStopTimer.Stop();
            _fxEngine.Stop();
            Close();
        }
    }
}
