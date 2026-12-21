using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using DrawPoint = System.Drawing.Point;
using DrawRect = System.Drawing.Rectangle;
using WinForms = System.Windows.Forms;

namespace TaskbarWeather
{
    public class DesktopWidgetWindow : Window, IDisposable
    {
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr FindWindow(string lpClassName, string lpWindowName);

        [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW", SetLastError = true)]
        private static extern IntPtr GetWindowLongPtr64(IntPtr hWnd, int nIndex);

        [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW", SetLastError = true)]
        private static extern IntPtr SetWindowLongPtr64(IntPtr hWnd, int nIndex, IntPtr dwNewLong);

        [DllImport("user32.dll")]
        private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

        [DllImport("user32.dll")]
        private static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

        [DllImport("user32.dll")]
        private static extern IntPtr MonitorFromPoint(POINT pt, uint dwFlags);

        [DllImport("shcore.dll")]
        private static extern int GetDpiForMonitor(IntPtr hmonitor, int dpiType, out uint dpiX, out uint dpiY);

        [DllImport("user32.dll")]
        private static extern uint GetDpiForWindow(IntPtr hwnd);

        [DllImport("user32.dll")]
        private static extern bool IsWindowVisible(IntPtr hWnd);

        [StructLayout(LayoutKind.Sequential)]
        private struct POINT { public int X, Y; }

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT { public int Left, Top, Right, Bottom; }

        [StructLayout(LayoutKind.Sequential)]
        private struct WINDOWPOS
        {
            public IntPtr hwnd;
            public IntPtr hwndInsertAfter;
            public int x;
            public int y;
            public int cx;
            public int cy;
            public uint flags;
        }

        private static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);
        private static readonly IntPtr HWND_BOTTOM = new IntPtr(1);
        private const int GWLP_HWNDPARENT = -8;
        private const int GWL_EXSTYLE = -20;
        private const long WS_EX_TOOLWINDOW = 0x00000080L;
        private const long WS_EX_NOACTIVATE = 0x08000000L;
        private const uint SWP_NOSIZE = 0x0001;
        private const uint SWP_NOMOVE = 0x0002;
        private const uint SWP_NOZORDER = 0x0004;
        private const uint SWP_NOACTIVATE = 0x0010;
        private const uint MONITOR_DEFAULTTONEAREST = 2;
        private const int MDT_EFFECTIVE_DPI = 0;
        private const int WM_WINDOWPOSCHANGING = 0x0046;
        private const int WM_MOUSEACTIVATE = 0x0021;
        private const int MA_NOACTIVATE = 3;

        private const int ShadowPad = 18;
        private const double CardRadius = 24.0;
        private const int GridSnapPx = 16;

        private IntPtr _hwnd;
        private HwndSource _hwndSource;
        private bool _disposed;
        private bool _isShown;
        private bool _dragging;
        private DrawPoint _dragStartCursor;
        private int _dragStartWinX;
        private int _dragStartWinY;
        private int _mediumForecastMode; // 0 = 4-hour, 1 = 4-day
        private int _curWinX;
        private int _curWinY;
        private int _curWinW;
        private int _curWinH;
        private double _curScale = 1.0;

        private AppConfig _config = new AppConfig();
        private WeatherPayload _weather;
        private string _previewScene;
        private string _previewLabel = "";
        private WidgetCardSize _appliedSize = WidgetCardSize.Medium;
        private bool _appliedTopMost;
        private FluentThemePalette _pal = FluentThemePalette.Dark;
        private Style _miniBtnStyle;

        // Visual tree elements
        private Grid _rootGrid;
        private Border _shadowCaster;
        private DropShadowEffect _shadowEffect;
        private Grid _cardClipHost;
        private Image _wallpaperImage;
        private Border _surfaceOverlay;
        private Border _weatherTintOverlay;
        private Border _glossOverlay;
        private Border _rimBorder;
        private ContentPresenter _bodyHost;
        private Border _hoverPill;
        private Button _sizeCycleBtn;
        private Button _lockToggleBtn;

        private WinForms.ContextMenuStrip _ctxMenu;
        private WinForms.ToolStripMenuItem _miCityMenu;
        private WinForms.ToolStripMenuItem _miSmall;
        private WinForms.ToolStripMenuItem _miMedium;
        private WinForms.ToolStripMenuItem _miLarge;
        private WinForms.ToolStripMenuItem _miGlass;
        private WinForms.ToolStripMenuItem _miMinimal;
        private WinForms.ToolStripMenuItem _miThemeSys;
        private WinForms.ToolStripMenuItem _miThemeLight;
        private WinForms.ToolStripMenuItem _miThemeDark;
        private WinForms.ToolStripMenuItem _miLayerDesk;
        private WinForms.ToolStripMenuItem _miLayerTop;
        private WinForms.ToolStripMenuItem _miLock;

        public bool IsWidgetShown { get { return _isShown && IsVisible; } }

        public event Action<WidgetCardSize> SizeChangedByUser;
        public event Action<WidgetCardStyle> StyleChangedByUser;
        public event Action<string> ThemeChangedByUser;
        public event Action<bool> TopMostChangedByUser;
        public event Action<bool> LockedChangedByUser;
        public event Action<int, int> PositionChanged;
        public event Action<DrawRect> OpenDetailsRequested;
        public event Action RefreshRequested;
        public event Action<CityInfo> SelectCityRequested;
        public event Action HideRequested;

        public DesktopWidgetWindow()
        {
            Title = "TaskbarWeather Desktop Widget";
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ShowInTaskbar = false;
            ShowActivated = false;
            Topmost = false;
            WindowStartupLocation = WindowStartupLocation.Manual;
            UseLayoutRounding = true;
            SnapsToDevicePixels = true;
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Ideal);
            FontFamily = WeatherIconFactory.UiFont;

            BuildContextMenu();
            BuildShell();

            SourceInitialized += OnSourceInitialized;
            Closing += OnWindowClosing;
        }

        private static void GetCardDimensions(WidgetCardSize size, out int w, out int h)
        {
            if (size == WidgetCardSize.Small)
            {
                w = 176;
                h = 176;
            }
            else if (size == WidgetCardSize.Large)
            {
                w = 364;
                h = 364;
            }
            else
            {
                w = 364;
                h = 176;
            }
        }

        private bool IsEffectiveLightTheme()
        {
            string mode = (_config != null && !string.IsNullOrEmpty(_config.ThemeMode)) ? _config.ThemeMode : "system";
            if (mode == "light") return true;
            if (mode == "dark") return false;
            return ConfigManager.IsTaskbarLightTheme();
        }

        private static Style CreateMiniButtonStyle()
        {
            const string xaml =
                "<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' " +
                "xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='Button'>" +
                "<Setter Property='FocusVisualStyle' Value='{x:Null}'/>" +
                "<Setter Property='Template'><Setter.Value><ControlTemplate TargetType='Button'>" +
                "<Border Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}' " +
                "BorderThickness='{TemplateBinding BorderThickness}' CornerRadius='{TemplateBinding Tag}' " +
                "Padding='{TemplateBinding Padding}'>" +
                "<ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/>" +
                "</Border></ControlTemplate></Setter.Value></Setter></Style>";
            return (Style)XamlReader.Parse(xaml);
        }

        private void BuildContextMenu()
        {
            _ctxMenu = new WinForms.ContextMenuStrip();

            _miCityMenu = new WinForms.ToolStripMenuItem("切换城市");

            WinForms.ToolStripMenuItem sizeMenu = new WinForms.ToolStripMenuItem("卡片尺寸");
            _miSmall = new WinForms.ToolStripMenuItem("小号 (1×1)");
            _miSmall.Click += delegate { if (SizeChangedByUser != null) SizeChangedByUser(WidgetCardSize.Small); };
            _miMedium = new WinForms.ToolStripMenuItem("中号 (2×1)");
            _miMedium.Click += delegate { if (SizeChangedByUser != null) SizeChangedByUser(WidgetCardSize.Medium); };
            _miLarge = new WinForms.ToolStripMenuItem("大号 (2×2)");
            _miLarge.Click += delegate { if (SizeChangedByUser != null) SizeChangedByUser(WidgetCardSize.Large); };
            sizeMenu.DropDownItems.Add(_miSmall);
            sizeMenu.DropDownItems.Add(_miMedium);
            sizeMenu.DropDownItems.Add(_miLarge);

            WinForms.ToolStripMenuItem styleMenu = new WinForms.ToolStripMenuItem("卡片风格");
            _miGlass = new WinForms.ToolStripMenuItem("磨砂玻璃 (Glass)");
            _miGlass.Click += delegate { if (StyleChangedByUser != null) StyleChangedByUser(WidgetCardStyle.Glass); };
            _miMinimal = new WinForms.ToolStripMenuItem("极简纯色 (Minimal)");
            _miMinimal.Click += delegate { if (StyleChangedByUser != null) StyleChangedByUser(WidgetCardStyle.Minimal); };
            styleMenu.DropDownItems.Add(_miGlass);
            styleMenu.DropDownItems.Add(_miMinimal);

            WinForms.ToolStripMenuItem themeMenu = new WinForms.ToolStripMenuItem("外观主题");
            _miThemeSys = new WinForms.ToolStripMenuItem("跟随系统");
            _miThemeSys.Click += delegate { if (ThemeChangedByUser != null) ThemeChangedByUser("system"); };
            _miThemeLight = new WinForms.ToolStripMenuItem("浅色");
            _miThemeLight.Click += delegate { if (ThemeChangedByUser != null) ThemeChangedByUser("light"); };
            _miThemeDark = new WinForms.ToolStripMenuItem("深色");
            _miThemeDark.Click += delegate { if (ThemeChangedByUser != null) ThemeChangedByUser("dark"); };
            themeMenu.DropDownItems.Add(_miThemeSys);
            themeMenu.DropDownItems.Add(_miThemeLight);
            themeMenu.DropDownItems.Add(_miThemeDark);

            WinForms.ToolStripMenuItem layerMenu = new WinForms.ToolStripMenuItem("窗口层级");
            _miLayerDesk = new WinForms.ToolStripMenuItem("贴附桌面壁纸层");
            _miLayerDesk.Click += delegate { if (TopMostChangedByUser != null) TopMostChangedByUser(false); };
            _miLayerTop = new WinForms.ToolStripMenuItem("置顶悬浮");
            _miLayerTop.Click += delegate { if (TopMostChangedByUser != null) TopMostChangedByUser(true); };
            layerMenu.DropDownItems.Add(_miLayerDesk);
            layerMenu.DropDownItems.Add(_miLayerTop);

            _miLock = new WinForms.ToolStripMenuItem("锁定位置");
            _miLock.Click += delegate { if (LockedChangedByUser != null) LockedChangedByUser(!_config.DesktopCardLocked); };

            WinForms.ToolStripMenuItem resetPosItem = new WinForms.ToolStripMenuItem("重置到右上角");
            resetPosItem.Click += delegate { ResetPosition(); };

            WinForms.ToolStripMenuItem openDetailsItem = new WinForms.ToolStripMenuItem("打开天气详情");
            openDetailsItem.Click += delegate { RaiseOpenDetails(); };

            WinForms.ToolStripMenuItem refreshItem = new WinForms.ToolStripMenuItem("立即刷新");
            refreshItem.Click += delegate { if (RefreshRequested != null) RefreshRequested(); };

            WinForms.ToolStripMenuItem hideItem = new WinForms.ToolStripMenuItem("隐藏桌面卡片");
            hideItem.Click += delegate { if (HideRequested != null) HideRequested(); };

            _ctxMenu.Items.Add(_miCityMenu);
            _ctxMenu.Items.Add(new WinForms.ToolStripSeparator());
            _ctxMenu.Items.Add(sizeMenu);
            _ctxMenu.Items.Add(styleMenu);
            _ctxMenu.Items.Add(themeMenu);
            _ctxMenu.Items.Add(layerMenu);
            _ctxMenu.Items.Add(new WinForms.ToolStripSeparator());
            _ctxMenu.Items.Add(_miLock);
            _ctxMenu.Items.Add(resetPosItem);
            _ctxMenu.Items.Add(new WinForms.ToolStripSeparator());
            _ctxMenu.Items.Add(openDetailsItem);
            _ctxMenu.Items.Add(refreshItem);
            _ctxMenu.Items.Add(new WinForms.ToolStripSeparator());
            _ctxMenu.Items.Add(hideItem);
        }

        private void SyncContextMenu()
        {
            _miSmall.Checked = (_config.DesktopCardSize == WidgetCardSize.Small);
            _miMedium.Checked = (_config.DesktopCardSize == WidgetCardSize.Medium);
            _miLarge.Checked = (_config.DesktopCardSize == WidgetCardSize.Large);
            _miGlass.Checked = (_config.DesktopCardStyle == WidgetCardStyle.Glass);
            _miMinimal.Checked = (_config.DesktopCardStyle == WidgetCardStyle.Minimal);
            string tm = string.IsNullOrEmpty(_config.ThemeMode) ? "system" : _config.ThemeMode;
            _miThemeSys.Checked = (tm == "system");
            _miThemeLight.Checked = (tm == "light");
            _miThemeDark.Checked = (tm == "dark");
            _miLayerDesk.Checked = !_config.DesktopCardTopMost;
            _miLayerTop.Checked = _config.DesktopCardTopMost;
            _miLock.Checked = _config.DesktopCardLocked;

            _miCityMenu.DropDownItems.Clear();
            List<CityInfo> cities = (_config.SavedCities != null) ? _config.SavedCities : new List<CityInfo>();
            if (cities.Count == 0)
            {
                WinForms.ToolStripMenuItem emptyItem = new WinForms.ToolStripMenuItem("暂无城市");
                emptyItem.Enabled = false;
                _miCityMenu.DropDownItems.Add(emptyItem);
                return;
            }
            for (int i = 0; i < cities.Count; i++)
            {
                CityInfo city = cities[i];
                bool isCur = _config.CurrentCity != null &&
                             Math.Abs(_config.CurrentCity.Latitude - city.Latitude) < 0.08 &&
                             Math.Abs(_config.CurrentCity.Longitude - city.Longitude) < 0.08;
                string label = string.IsNullOrEmpty(city.Admin) || city.Admin == city.Name
                    ? city.Name
                    : (city.Name + " · " + city.Admin);
                WinForms.ToolStripMenuItem ci = new WinForms.ToolStripMenuItem(label);
                ci.Checked = isCur;
                CityInfo captured = city;
                ci.Click += delegate { if (SelectCityRequested != null) SelectCityRequested(captured); };
                _miCityMenu.DropDownItems.Add(ci);
            }
        }

        private void BuildShell()
        {
            _miniBtnStyle = CreateMiniButtonStyle();

            _rootGrid = new Grid();
            _rootGrid.Background = Brushes.Transparent;

            // Sibling shadow caster behind clipped card so text and icons stay razor sharp
            _shadowCaster = new Border();
            _shadowCaster.CornerRadius = new CornerRadius(CardRadius);
            _shadowCaster.Margin = new Thickness(ShadowPad);
            _shadowCaster.Background = FreezeSolid(255, 22, 25, 32);
            _shadowEffect = new DropShadowEffect();
            _shadowEffect.Color = Colors.Black;
            _shadowEffect.BlurRadius = 22;
            _shadowEffect.ShadowDepth = 5;
            _shadowEffect.Direction = 270;
            _shadowEffect.Opacity = 0.32;
            _shadowCaster.Effect = _shadowEffect;
            _rootGrid.Children.Add(_shadowCaster);

            // Clipped card container
            _cardClipHost = new Grid();
            _cardClipHost.Margin = new Thickness(ShadowPad);
            _cardClipHost.ClipToBounds = true;

            _wallpaperImage = new Image();
            _wallpaperImage.Stretch = Stretch.UniformToFill;
            _wallpaperImage.Margin = new Thickness(-14);
            BlurEffect blur = new BlurEffect();
            blur.Radius = 30;
            blur.KernelType = KernelType.Gaussian;
            blur.RenderingBias = RenderingBias.Performance;
            _wallpaperImage.Effect = blur;
            _wallpaperImage.IsHitTestVisible = false;
            _cardClipHost.Children.Add(_wallpaperImage);

            _surfaceOverlay = new Border();
            _surfaceOverlay.CornerRadius = new CornerRadius(CardRadius);
            _surfaceOverlay.IsHitTestVisible = false;
            _cardClipHost.Children.Add(_surfaceOverlay);

            _weatherTintOverlay = new Border();
            _weatherTintOverlay.CornerRadius = new CornerRadius(CardRadius);
            _weatherTintOverlay.IsHitTestVisible = false;
            _cardClipHost.Children.Add(_weatherTintOverlay);

            _glossOverlay = new Border();
            _glossOverlay.CornerRadius = new CornerRadius(CardRadius);
            _glossOverlay.IsHitTestVisible = false;
            _cardClipHost.Children.Add(_glossOverlay);

            _bodyHost = new ContentPresenter();
            _cardClipHost.Children.Add(_bodyHost);

            // Hover quick-action pill (size cycle + lock toggle)
            _hoverPill = new Border();
            _hoverPill.CornerRadius = new CornerRadius(11);
            _hoverPill.BorderThickness = new Thickness(1);
            _hoverPill.Padding = new Thickness(3, 2, 3, 2);
            _hoverPill.HorizontalAlignment = HorizontalAlignment.Right;
            _hoverPill.VerticalAlignment = VerticalAlignment.Top;
            _hoverPill.Margin = new Thickness(0, 10, 10, 0);
            _hoverPill.Opacity = 0.0;

            StackPanel hpSp = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            _sizeCycleBtn = new Button();
            _sizeCycleBtn.Style = _miniBtnStyle;
            _sizeCycleBtn.Tag = new CornerRadius(8);
            _sizeCycleBtn.Width = 22;
            _sizeCycleBtn.Height = 18;
            _sizeCycleBtn.FontSize = 9.5;
            _sizeCycleBtn.FontWeight = FontWeights.SemiBold;
            _sizeCycleBtn.Background = Brushes.Transparent;
            _sizeCycleBtn.BorderThickness = new Thickness(0);
            _sizeCycleBtn.Cursor = Cursors.Hand;
            _sizeCycleBtn.ToolTip = "切换卡片尺寸 (小 / 中 / 大)";
            _sizeCycleBtn.Click += delegate(object s, RoutedEventArgs ev)
            {
                ev.Handled = true;
                WidgetCardSize next = (_config.DesktopCardSize == WidgetCardSize.Small) ? WidgetCardSize.Medium
                    : (_config.DesktopCardSize == WidgetCardSize.Medium ? WidgetCardSize.Large : WidgetCardSize.Small);
                if (SizeChangedByUser != null) SizeChangedByUser(next);
            };
            hpSp.Children.Add(_sizeCycleBtn);

            _lockToggleBtn = new Button();
            _lockToggleBtn.Style = _miniBtnStyle;
            _lockToggleBtn.Tag = new CornerRadius(8);
            _lockToggleBtn.Width = 20;
            _lockToggleBtn.Height = 18;
            _lockToggleBtn.FontSize = 9.5;
            _lockToggleBtn.Background = Brushes.Transparent;
            _lockToggleBtn.BorderThickness = new Thickness(0);
            _lockToggleBtn.Cursor = Cursors.Hand;
            _lockToggleBtn.ToolTip = "锁定/解锁拖动位置";
            _lockToggleBtn.Click += delegate(object s, RoutedEventArgs ev)
            {
                ev.Handled = true;
                if (LockedChangedByUser != null) LockedChangedByUser(!_config.DesktopCardLocked);
            };
            hpSp.Children.Add(_lockToggleBtn);
            _hoverPill.Child = hpSp;
            _cardClipHost.Children.Add(_hoverPill);

            _rimBorder = new Border();
            _rimBorder.CornerRadius = new CornerRadius(CardRadius);
            _rimBorder.BorderThickness = new Thickness(1);
            _rimBorder.IsHitTestVisible = false;
            _cardClipHost.Children.Add(_rimBorder);

            _cardClipHost.MouseEnter += delegate { AnimateHoverPill(true); };
            _cardClipHost.MouseLeave += delegate { AnimateHoverPill(false); };
            _cardClipHost.MouseLeftButtonDown += OnCardMouseDown;
            _cardClipHost.MouseMove += OnCardMouseMove;
            _cardClipHost.MouseLeftButtonUp += OnCardMouseUp;
            _cardClipHost.MouseRightButtonUp += OnCardRightClick;

            _rootGrid.Children.Add(_cardClipHost);

            Viewbox vb = new Viewbox();
            vb.Stretch = Stretch.Fill;
            vb.Child = _rootGrid;
            Content = vb;
        }

        private void AnimateHoverPill(bool show)
        {
            DoubleAnimation anim = new DoubleAnimation(show ? 1.0 : 0.0, new Duration(TimeSpan.FromMilliseconds(150)));
            _hoverPill.BeginAnimation(UIElement.OpacityProperty, anim);
        }

        private void OnSourceInitialized(object sender, EventArgs e)
        {
            _hwnd = new WindowInteropHelper(this).Handle;
            if (_hwnd != IntPtr.Zero)
            {
                _hwndSource = HwndSource.FromHwnd(_hwnd);
                if (_hwndSource != null)
                {
                    _hwndSource.AddHook(WndProc);
                }
                long ex = GetWindowLongPtr64(_hwnd, GWL_EXSTYLE).ToInt64();
                ex |= WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE;
                SetWindowLongPtr64(_hwnd, GWL_EXSTYLE, new IntPtr(ex));
                ApplyWindowLayer();
            }
        }

        private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == WM_MOUSEACTIVATE && !_config.DesktopCardTopMost)
            {
                handled = true;
                return new IntPtr(MA_NOACTIVATE);
            }
            if (msg == WM_WINDOWPOSCHANGING && !_config.DesktopCardTopMost && lParam != IntPtr.Zero)
            {
                WINDOWPOS wp = (WINDOWPOS)Marshal.PtrToStructure(lParam, typeof(WINDOWPOS));
                if ((wp.flags & SWP_NOZORDER) == 0 && wp.hwndInsertAfter != HWND_BOTTOM)
                {
                    wp.hwndInsertAfter = HWND_BOTTOM;
                    Marshal.StructureToPtr(wp, lParam, false);
                }
            }
            return IntPtr.Zero;
        }

        private void ApplyWindowLayer()
        {
            if (_hwnd == IntPtr.Zero) return;
            _appliedTopMost = _config.DesktopCardTopMost;
            if (_config.DesktopCardTopMost)
            {
                SetWindowLongPtr64(_hwnd, GWLP_HWNDPARENT, IntPtr.Zero);
                Topmost = true;
                SetWindowPos(_hwnd, HWND_TOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
            }
            else
            {
                Topmost = false;
                IntPtr hProgman = FindWindow("Progman", null);
                if (hProgman != IntPtr.Zero)
                {
                    SetWindowLongPtr64(_hwnd, GWLP_HWNDPARENT, hProgman);
                }
                SetWindowPos(_hwnd, HWND_BOTTOM, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
            }
        }

        private void OnWindowClosing(object sender, System.ComponentModel.CancelEventArgs e)
        {
            if (!_disposed)
            {
                e.Cancel = true;
                HideWidget();
            }
        }

        public DrawRect GetVisibleCardRect()
        {
            int padPx = (int)Math.Round(ShadowPad * _curScale);
            return new DrawRect(
                _curWinX + padPx,
                _curWinY + padPx,
                Math.Max(16, _curWinW - padPx * 2),
                Math.Max(16, _curWinH - padPx * 2));
        }

        private void RaiseOpenDetails()
        {
            if (OpenDetailsRequested != null) OpenDetailsRequested(GetVisibleCardRect());
        }

        public void ShowWidget(AppConfig cfg, WeatherPayload weather, string previewScene, string previewLabel)
        {
            _config = cfg ?? new AppConfig();
            _weather = weather;
            _previewScene = string.IsNullOrEmpty(previewScene) ? null : previewScene;
            _previewLabel = previewLabel ?? "";
            _isShown = true;

            ApplyGeometryAndPosition(false);
            if (!IsVisible) Show();
            if (_hwnd == IntPtr.Zero) _hwnd = new WindowInteropHelper(this).Handle;
            ApplyWindowLayer();
            SetWindowPos(_hwnd, _config.DesktopCardTopMost ? HWND_TOPMOST : HWND_BOTTOM,
                _curWinX, _curWinY, _curWinW, _curWinH, SWP_NOACTIVATE);
            RefreshWallpaperBackdrop();
            SyncContextMenu();
            RenderCard();
        }

        public void HideWidget()
        {
            _isShown = false;
            Hide();
        }

        public void PushConfig(AppConfig cfg)
        {
            _config = cfg ?? new AppConfig();
            SyncContextMenu();

            if (!_isShown) return;
            if (_appliedSize != _config.DesktopCardSize)
            {
                ApplyGeometryAndPosition(true);
            }
            if (_appliedTopMost != _config.DesktopCardTopMost)
            {
                ApplyWindowLayer();
            }
            RefreshWallpaperBackdrop();
            RenderCard();
        }

        public void PushWeather(WeatherPayload weather, string previewScene, string previewLabel)
        {
            _weather = weather;
            _previewScene = string.IsNullOrEmpty(previewScene) ? null : previewScene;
            _previewLabel = previewLabel ?? "";
            if (_isShown && IsVisible) RenderCard();
        }

        public void RefreshWallpaperBackdrop()
        {
            if (_config.DesktopCardStyle != WidgetCardStyle.Glass)
            {
                _wallpaperImage.Source = null;
                _wallpaperImage.Visibility = Visibility.Collapsed;
                return;
            }

            _wallpaperImage.Visibility = Visibility.Visible;
            BitmapSource crop = WallpaperBackdrop.CropForRect(GetVisibleCardRect());
            _wallpaperImage.Source = crop;
        }

        public void ResetPosition()
        {
            _config.DesktopCardX = null;
            _config.DesktopCardY = null;
            ApplyGeometryAndPosition(false);
            if (_hwnd != IntPtr.Zero)
            {
                SetWindowPos(_hwnd, _config.DesktopCardTopMost ? HWND_TOPMOST : HWND_BOTTOM,
                    _curWinX, _curWinY, _curWinW, _curWinH, SWP_NOACTIVATE);
            }
            RefreshWallpaperBackdrop();
            if (PositionChanged != null) PositionChanged(_curWinX, _curWinY);
        }

        private void ApplyGeometryAndPosition(bool keepRightEdge)
        {
            _appliedSize = _config.DesktopCardSize;
            int cardW, cardH;
            GetCardDimensions(_config.DesktopCardSize, out cardW, out cardH);
            int logW = cardW + ShadowPad * 2;
            int logH = cardH + ShadowPad * 2;

            _rootGrid.Width = logW;
            _rootGrid.Height = logH;
            RectangleGeometry clip = new RectangleGeometry(new Rect(0, 0, cardW, cardH), CardRadius, CardRadius);
            clip.Freeze();
            _cardClipHost.Clip = clip;

            WinForms.Screen targetScr = WinForms.Screen.PrimaryScreen;
            DrawPoint refPt;
            if (_config.DesktopCardX.HasValue && _config.DesktopCardY.HasValue)
            {
                refPt = new DrawPoint(_config.DesktopCardX.Value + 40, _config.DesktopCardY.Value + 40);
                targetScr = WinForms.Screen.FromPoint(refPt);
            }
            else
            {
                DrawRect wa0 = targetScr.WorkingArea;
                refPt = new DrawPoint(wa0.Right - 40, wa0.Top + 40);
            }

            double scale = GetDpiScaleForPoint(refPt);
            _curScale = scale;
            int newW = (int)Math.Round(logW * scale);
            int newH = (int)Math.Round(logH * scale);
            int padPx = (int)Math.Round(ShadowPad * scale);
            int visW = newW - padPx * 2;
            int visH = newH - padPx * 2;

            DrawRect wa = targetScr.WorkingArea;
            int x, y;
            if (!_config.DesktopCardX.HasValue || !_config.DesktopCardY.HasValue)
            {
                int visX = wa.Right - visW - 20;
                int visY = wa.Top + 20;
                visX = (int)(Math.Round(visX / (double)GridSnapPx) * GridSnapPx);
                visY = (int)(Math.Round(visY / (double)GridSnapPx) * GridSnapPx);

                // Stack cleanly beneath CpuTempTray desktop card if visible at top-right
                try
                {
                    IntPtr hCpuCard = FindWindow(null, "CpuTempTray Desktop Widget");
                    if (hCpuCard != IntPtr.Zero && IsWindowVisible(hCpuCard))
                    {
                        RECT cpuRc = new RECT();
                        if (GetWindowRect(hCpuCard, out cpuRc) && cpuRc.Right > cpuRc.Left && cpuRc.Bottom > cpuRc.Top)
                        {
                            int cpuPad = (int)Math.Round(ShadowPad * scale);
                            DrawRect cpuVis = DrawRect.FromLTRB(
                                cpuRc.Left + cpuPad,
                                cpuRc.Top + cpuPad,
                                cpuRc.Right - cpuPad,
                                cpuRc.Bottom - cpuPad);
                            DrawRect myVis = new DrawRect(visX, visY, visW, visH);
                            if (cpuVis.IntersectsWith(myVis))
                            {
                                int gap = (int)Math.Round(16.0 * scale);
                                int shiftedY = cpuVis.Bottom + gap;
                                shiftedY = (int)(Math.Round(shiftedY / (double)GridSnapPx) * GridSnapPx);
                                if (shiftedY + visH <= wa.Bottom - 4)
                                {
                                    visY = shiftedY;
                                }
                            }
                        }
                    }
                }
                catch { }

                x = visX - padPx;
                y = visY - padPx;
            }
            else if (keepRightEdge && _curWinW > 0)
            {
                int oldRight = _curWinX + _curWinW;
                x = oldRight - newW;
                y = _curWinY;
            }
            else
            {
                x = _config.DesktopCardX.Value;
                y = _config.DesktopCardY.Value;
            }

            ClampToWorkingArea(ref x, ref y, newW, newH, padPx, wa);
            _curWinX = x;
            _curWinY = y;
            _curWinW = newW;
            _curWinH = newH;
            Width = logW;
            Height = logH;
            Left = x;
            Top = y;

            if (_hwnd != IntPtr.Zero && IsVisible)
            {
                SetWindowPos(_hwnd, _config.DesktopCardTopMost ? HWND_TOPMOST : HWND_BOTTOM,
                    _curWinX, _curWinY, _curWinW, _curWinH, SWP_NOACTIVATE);
            }
        }

        private static void ClampToWorkingArea(ref int x, ref int y, int w, int h, int padPx, DrawRect wa)
        {
            int visX = x + padPx;
            int visY = y + padPx;
            int visW = w - padPx * 2;
            int visH = h - padPx * 2;
            if (visX < wa.Left + 4) visX = wa.Left + 4;
            if (visY < wa.Top + 4) visY = wa.Top + 4;
            if (visX + visW > wa.Right - 4) visX = wa.Right - visW - 4;
            if (visY + visH > wa.Bottom - 4) visY = wa.Bottom - visH - 4;
            x = visX - padPx;
            y = visY - padPx;
        }

        private void OnCardMouseDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ClickCount == 2)
            {
                e.Handled = true;
                RaiseOpenDetails();
                return;
            }
            if (_config.DesktopCardLocked || _hwnd == IntPtr.Zero) return;

            RECT rc = new RECT();
            if (!GetWindowRect(_hwnd, out rc)) return;
            _dragging = true;
            _dragStartCursor = WinForms.Cursor.Position;
            _dragStartWinX = rc.Left;
            _dragStartWinY = rc.Top;
            _cardClipHost.CaptureMouse();
        }

        private void OnCardMouseMove(object sender, MouseEventArgs e)
        {
            if (!_dragging || _hwnd == IntPtr.Zero) return;
            DrawPoint cur = WinForms.Cursor.Position;
            int nx = _dragStartWinX + (cur.X - _dragStartCursor.X);
            int ny = _dragStartWinY + (cur.Y - _dragStartCursor.Y);
            _curWinX = nx;
            _curWinY = ny;
            SetWindowPos(_hwnd, IntPtr.Zero, nx, ny, 0, 0, SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE);
        }

        private void OnCardMouseUp(object sender, MouseButtonEventArgs e)
        {
            if (!_dragging) return;
            _dragging = false;
            _cardClipHost.ReleaseMouseCapture();

            int padPx = (int)Math.Round(ShadowPad * _curScale);
            DrawPoint center = new DrawPoint(_curWinX + _curWinW / 2, _curWinY + _curWinH / 2);
            WinForms.Screen scr = WinForms.Screen.FromPoint(center);
            double newScale = GetDpiScaleForPoint(center);
            if (Math.Abs(newScale - _curScale) > 0.01)
            {
                _curScale = newScale;
                int cw, ch;
                GetCardDimensions(_config.DesktopCardSize, out cw, out ch);
                _curWinW = (int)Math.Round((cw + ShadowPad * 2) * _curScale);
                _curWinH = (int)Math.Round((ch + ShadowPad * 2) * _curScale);
                padPx = (int)Math.Round(ShadowPad * _curScale);
            }

            // Snap visible card origin to 16px grid
            int visX = (int)(Math.Round((_curWinX + padPx) / (double)GridSnapPx) * GridSnapPx);
            int visY = (int)(Math.Round((_curWinY + padPx) / (double)GridSnapPx) * GridSnapPx);
            int x = visX - padPx;
            int y = visY - padPx;
            ClampToWorkingArea(ref x, ref y, _curWinW, _curWinH, padPx, scr.WorkingArea);
            _curWinX = x;
            _curWinY = y;
            _config.DesktopCardX = x;
            _config.DesktopCardY = y;

            if (_hwnd != IntPtr.Zero)
            {
                SetWindowPos(_hwnd, _config.DesktopCardTopMost ? HWND_TOPMOST : HWND_BOTTOM,
                    _curWinX, _curWinY, _curWinW, _curWinH, SWP_NOACTIVATE);
            }
            RefreshWallpaperBackdrop();
            if (PositionChanged != null) PositionChanged(_curWinX, _curWinY);
        }

        private void OnCardRightClick(object sender, MouseButtonEventArgs e)
        {
            e.Handled = true;
            SyncContextMenu();
            _ctxMenu.Show(WinForms.Cursor.Position);
        }

        private string GetActiveSceneKey()
        {
            if (!string.IsNullOrEmpty(_previewScene)) return _previewScene;
            if (_weather != null && _weather.Current != null && !string.IsNullOrEmpty(_weather.Current.SceneKey))
            {
                return _weather.Current.SceneKey;
            }
            return "clear-day";
        }

        private string GetActiveIconKey()
        {
            string scene = GetActiveSceneKey();
            if (!string.IsNullOrEmpty(_previewScene))
            {
                if (scene == "rain-heavy") return "heavy-rain";
                if (scene == "rain-light") return "rain";
                return scene;
            }
            if (_weather != null && _weather.Current != null && !string.IsNullOrEmpty(_weather.Current.IconKey))
            {
                return _weather.Current.IconKey;
            }
            return "clear-day";
        }

        private string GetActiveConditionText()
        {
            if (!string.IsNullOrEmpty(_previewScene) && !string.IsNullOrEmpty(_previewLabel))
            {
                return _previewLabel;
            }
            if (_weather != null && _weather.Current != null && !string.IsNullOrEmpty(_weather.Current.ConditionText))
            {
                return _weather.Current.ConditionText;
            }
            return "加载中";
        }

        private string GetCityName()
        {
            if (_weather != null && _weather.City != null && !string.IsNullOrEmpty(_weather.City.Name))
            {
                return _weather.City.Name;
            }
            if (_config != null && _config.CurrentCity != null && !string.IsNullOrEmpty(_config.CurrentCity.Name))
            {
                return _config.CurrentCity.Name;
            }
            return "北京";
        }

        private string FmtTemp(double tempC)
        {
            bool useF = _config != null && _config.UseFahrenheit;
            return TempHelper.FormatShort(tempC, useF);
        }

        private void RenderCard()
        {
            bool light = IsEffectiveLightTheme();
            bool isGlass = (_config.DesktopCardStyle == WidgetCardStyle.Glass);
            _pal = light ? FluentThemePalette.Light : FluentThemePalette.Dark;

            ApplyCardChrome(light, isGlass);
            UpdateHoverPill(light, isGlass);

            Brush tileBg = CreateTileBg(light, isGlass);
            Brush tileStroke = CreateTileStroke(light, isGlass);

            if (_config.DesktopCardSize == WidgetCardSize.Small)
            {
                _bodyHost.Content = BuildSmallLayout(tileBg, tileStroke);
            }
            else if (_config.DesktopCardSize == WidgetCardSize.Large)
            {
                _bodyHost.Content = BuildLargeLayout(tileBg, tileStroke);
            }
            else
            {
                _bodyHost.Content = BuildMediumLayout(tileBg, tileStroke);
            }
        }

        private void ApplyCardChrome(bool light, bool isGlass)
        {
            _shadowEffect.Opacity = light ? 0.18 : 0.34;
            _shadowCaster.Background = light
                ? FreezeSolid(255, 236, 240, 248)
                : FreezeSolid(255, 22, 25, 32);

            if (isGlass)
            {
                bool hasWall = (_wallpaperImage.Source != null);
                _wallpaperImage.Visibility = hasWall ? Visibility.Visible : Visibility.Collapsed;

                LinearGradientBrush tint = new LinearGradientBrush();
                tint.StartPoint = new Point(0, 0);
                tint.EndPoint = new Point(1, 1);
                if (light)
                {
                    byte a0 = hasWall ? (byte)168 : (byte)222;
                    byte a1 = hasWall ? (byte)184 : (byte)235;
                    tint.GradientStops.Add(new GradientStop(Color.FromArgb(a0, 252, 253, 255), 0.0));
                    tint.GradientStops.Add(new GradientStop(Color.FromArgb(a1, 236, 241, 248), 1.0));
                }
                else
                {
                    byte a0 = hasWall ? (byte)150 : (byte)220;
                    byte a1 = hasWall ? (byte)176 : (byte)234;
                    tint.GradientStops.Add(new GradientStop(Color.FromArgb(a0, 26, 31, 44), 0.0));
                    tint.GradientStops.Add(new GradientStop(Color.FromArgb(a1, 16, 19, 28), 1.0));
                }
                tint.Freeze();
                _surfaceOverlay.Background = tint;

                LinearGradientBrush gloss = new LinearGradientBrush();
                gloss.StartPoint = new Point(0.5, 0.0);
                gloss.EndPoint = new Point(0.5, 0.45);
                if (light)
                {
                    gloss.GradientStops.Add(new GradientStop(Color.FromArgb(108, 255, 255, 255), 0.0));
                    gloss.GradientStops.Add(new GradientStop(Color.FromArgb(10, 255, 255, 255), 1.0));
                }
                else
                {
                    gloss.GradientStops.Add(new GradientStop(Color.FromArgb(28, 255, 255, 255), 0.0));
                    gloss.GradientStops.Add(new GradientStop(Color.FromArgb(0, 255, 255, 255), 1.0));
                }
                gloss.Freeze();
                _glossOverlay.Background = gloss;
                _rimBorder.BorderBrush = light
                    ? FreezeSolid(195, 255, 255, 255)
                    : FreezeSolid(58, 255, 255, 255);
            }
            else
            {
                _wallpaperImage.Visibility = Visibility.Collapsed;
                _surfaceOverlay.Background = light
                    ? FreezeSolid(248, 255, 255, 255)
                    : FreezeSolid(244, 28, 31, 39);
                _glossOverlay.Background = Brushes.Transparent;
                _rimBorder.BorderBrush = light
                    ? FreezeSolid(22, 0, 0, 0)
                    : FreezeSolid(28, 255, 255, 255);
            }

            // Delicate atmosphere radial glow based on active weather scene
            Color sceneRgb = GetSceneAccentRgb(GetActiveSceneKey());
            byte glowAlpha = isGlass
                ? (light ? (byte)36 : (byte)46)
                : (light ? (byte)20 : (byte)22);
            RadialGradientBrush weatherGlow = new RadialGradientBrush();
            weatherGlow.Center = new Point(0.84, 0.14);
            weatherGlow.GradientOrigin = new Point(0.84, 0.14);
            weatherGlow.RadiusX = 0.78;
            weatherGlow.RadiusY = 0.80;
            weatherGlow.GradientStops.Add(new GradientStop(Color.FromArgb(glowAlpha, sceneRgb.R, sceneRgb.G, sceneRgb.B), 0.0));
            weatherGlow.GradientStops.Add(new GradientStop(Color.FromArgb(0, sceneRgb.R, sceneRgb.G, sceneRgb.B), 1.0));
            weatherGlow.Freeze();
            _weatherTintOverlay.Background = weatherGlow;
        }

        private static Color GetSceneAccentRgb(string sceneKey)
        {
            switch (sceneKey)
            {
                case "clear-day": return Color.FromRgb(255, 196, 61);
                case "clear-night": return Color.FromRgb(120, 148, 245);
                case "partly-cloudy-day": return Color.FromRgb(118, 184, 246);
                case "partly-cloudy-night": return Color.FromRgb(106, 134, 206);
                case "rain-light":
                case "rain-heavy": return Color.FromRgb(56, 162, 242);
                case "thunderstorm": return Color.FromRgb(138, 108, 244);
                case "snow": return Color.FromRgb(164, 224, 255);
                case "fog":
                case "cloudy":
                default: return Color.FromRgb(156, 174, 196);
            }
        }

        private void UpdateHoverPill(bool light, bool isGlass)
        {
            _hoverPill.Background = light
                ? FreezeSolid(isGlass ? (byte)195 : (byte)230, 244, 246, 250)
                : FreezeSolid(isGlass ? (byte)155 : (byte)220, 40, 44, 54);
            _hoverPill.BorderBrush = light
                ? FreezeSolid(28, 0, 0, 0)
                : FreezeSolid(42, 255, 255, 255);
            _sizeCycleBtn.Content = (_config.DesktopCardSize == WidgetCardSize.Small) ? "S"
                : (_config.DesktopCardSize == WidgetCardSize.Medium ? "M" : "L");
            _sizeCycleBtn.Foreground = _pal.TextPrimary;
            _lockToggleBtn.Content = _config.DesktopCardLocked ? "🔒" : "🔓";
            _lockToggleBtn.Foreground = _config.DesktopCardLocked ? _pal.Accent : _pal.TextSecondary;
        }

        private static SolidColorBrush FreezeSolid(byte a, byte r, byte g, byte b)
        {
            SolidColorBrush br = new SolidColorBrush(Color.FromArgb(a, r, g, b));
            br.Freeze();
            return br;
        }

        private static SolidColorBrush FreezeRgb(Color c)
        {
            SolidColorBrush br = new SolidColorBrush(c);
            br.Freeze();
            return br;
        }

        private static Brush CreateTileBg(bool light, bool isGlass)
        {
            if (isGlass)
            {
                return light
                    ? FreezeSolid(136, 255, 255, 255)
                    : FreezeSolid(24, 255, 255, 255);
            }
            return light
                ? FreezeSolid(255, 243, 245, 249)
                : FreezeSolid(20, 255, 255, 255);
        }

        private static Brush CreateTileStroke(bool light, bool isGlass)
        {
            if (isGlass)
            {
                return light
                    ? FreezeSolid(110, 255, 255, 255)
                    : FreezeSolid(32, 255, 255, 255);
            }
            return light
                ? FreezeSolid(14, 0, 0, 0)
                : FreezeSolid(18, 255, 255, 255);
        }

        private void GetTodayHiLo(out string hiStr, out string loStr)
        {
            if (_weather != null && _weather.Daily != null && _weather.Daily.Count > 0)
            {
                hiStr = FmtTemp(_weather.Daily[0].TempMax);
                loStr = FmtTemp(_weather.Daily[0].TempMin);
                return;
            }
            if (_weather != null && _weather.Current != null)
            {
                string t = FmtTemp(_weather.Current.Temperature);
                hiStr = t;
                loStr = t;
                return;
            }
            hiStr = "--°";
            loStr = "--°";
        }

        private UIElement BuildSmallLayout(Brush tileBg, Brush tileStroke)
        {
            CurrentWeather cur = (_weather != null) ? _weather.Current : null;
            bool hasCur = (cur != null);
            string hiStr, loStr;
            GetTodayHiLo(out hiStr, out loStr);

            Grid root = new Grid { Margin = new Thickness(14, 12, 14, 12) };
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            // Top row: city pin + name on left, weather icon on right
            Grid hdr = new Grid();
            hdr.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            hdr.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            StackPanel hsp = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            hsp.Children.Add(WeatherIconFactory.CreateUiGlyph("pin-loc", 11, _pal.TextSecondary));
            hsp.Children.Add(new TextBlock
            {
                Text = GetCityName(),
                FontSize = 11.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = _pal.TextSecondary,
                Margin = new Thickness(4, 0, 0, 0),
                TextTrimming = TextTrimming.CharacterEllipsis,
                MaxWidth = 96,
                VerticalAlignment = VerticalAlignment.Center
            });
            hdr.Children.Add(hsp);

            Image wIcon = new Image
            {
                Source = WeatherIconFactory.GetWeatherIconImage(GetActiveIconKey(), _pal.IsLight),
                Width = 22,
                Height = 22,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(wIcon, 1);
            hdr.Children.Add(wIcon);
            root.Children.Add(hdr);

            // Center: large optically centered temp + condition + hi/lo
            StackPanel center = new StackPanel
            {
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, -2, 0, 0)
            };
            center.Children.Add(new TextBlock
            {
                Text = hasCur ? FmtTemp(cur.Temperature) : "--°",
                FontFamily = WeatherIconFactory.DisplayFont,
                FontSize = 42,
                FontWeight = FontWeights.Light,
                Foreground = _pal.TextPrimary,
                LineHeight = 46,
                LineStackingStrategy = LineStackingStrategy.BlockLineHeight,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(8, 0, 0, 0)
            });
            center.Children.Add(new TextBlock
            {
                Text = GetActiveConditionText(),
                FontSize = 11.5,
                FontWeight = FontWeights.Medium,
                Foreground = _pal.TextSecondary,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 1, 0, 0)
            });
            center.Children.Add(new TextBlock
            {
                Text = string.Format("高 {0} · 低 {1}", hiStr, loStr),
                FontSize = 10,
                Foreground = _pal.TextMuted,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 2, 0, 0)
            });
            Grid.SetRow(center, 1);
            root.Children.Add(center);

            // Bottom: 2 mini badges (Humidity + AQI / Wind)
            Grid bot = new Grid();
            bot.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            bot.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(6) });
            bot.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            string humStr = hasCur ? ("湿度 " + cur.Humidity.ToString() + "%") : "--";
            Border p1 = BuildTinyBadge(tileBg, tileStroke, humStr, _pal.Accent);
            bot.Children.Add(p1);

            string rightText;
            Brush rightBrush;
            if (hasCur && cur.Aqi.HasValue)
            {
                int aqi = cur.Aqi.Value;
                string lbl = string.IsNullOrEmpty(cur.AqiLabel) ? WmoWeatherMapper.GetAqiLabel(aqi) : cur.AqiLabel;
                if (lbl.Length > 2) lbl = "AQI";
                rightText = lbl + " " + aqi.ToString();
                rightBrush = FreezeRgb(WeatherIconFactory.GetAqiColor(aqi, _pal.IsLight));
            }
            else if (hasCur)
            {
                rightText = WeatherIconFactory.GetBeaufortShort(cur.WindSpeed);
                rightBrush = _pal.TextSecondary;
            }
            else
            {
                rightText = "--";
                rightBrush = _pal.TextMuted;
            }
            Border p2 = BuildTinyBadge(tileBg, tileStroke, rightText, rightBrush);
            Grid.SetColumn(p2, 2);
            bot.Children.Add(p2);

            Grid.SetRow(bot, 2);
            root.Children.Add(bot);
            return root;
        }

        private static Border BuildTinyBadge(Brush bg, Brush stroke, string text, Brush accent)
        {
            Border b = new Border
            {
                Background = bg,
                BorderBrush = stroke,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(9),
                Padding = new Thickness(3, 3, 3, 3)
            };
            b.Child = new TextBlock
            {
                Text = text,
                FontSize = 10.2,
                FontWeight = FontWeights.SemiBold,
                Foreground = accent,
                HorizontalAlignment = HorizontalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            return b;
        }

        private UIElement BuildMediumLayout(Brush tileBg, Brush tileStroke)
        {
            CurrentWeather cur = (_weather != null) ? _weather.Current : null;
            bool hasCur = (cur != null);
            string hiStr, loStr;
            GetTodayHiLo(out hiStr, out loStr);

            Grid root = new Grid { Margin = new Thickness(16, 14, 16, 14) };
            root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(138) });
            root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) });
            root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            // Left column: ALL text & temp horizontally centered within the left half
            DockPanel left = new DockPanel { LastChildFill = true };

            StackPanel topHdr = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center
            };
            topHdr.Children.Add(WeatherIconFactory.CreateUiGlyph("pin-loc", 11, _pal.TextSecondary));
            topHdr.Children.Add(new TextBlock
            {
                Text = GetCityName(),
                FontSize = 12,
                FontWeight = FontWeights.SemiBold,
                Foreground = _pal.TextSecondary,
                Margin = new Thickness(4, 0, 0, 0),
                TextTrimming = TextTrimming.CharacterEllipsis,
                MaxWidth = 112
            });
            DockPanel.SetDock(topHdr, Dock.Top);
            left.Children.Add(topHdr);

            StackPanel botMeta = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };
            botMeta.Children.Add(new TextBlock
            {
                Text = string.Format("高 {0} · 低 {1}", hiStr, loStr),
                FontSize = 11,
                FontWeight = FontWeights.Medium,
                Foreground = _pal.TextSecondary,
                HorizontalAlignment = HorizontalAlignment.Center
            });
            botMeta.Children.Add(new TextBlock
            {
                Text = hasCur ? ("体感 " + FmtTemp(cur.ApparentTemperature)) : "体感 --°",
                FontSize = 10.5,
                Foreground = _pal.TextMuted,
                Margin = new Thickness(0, 1, 0, 0),
                HorizontalAlignment = HorizontalAlignment.Center
            });
            DockPanel.SetDock(botMeta, Dock.Bottom);
            left.Children.Add(botMeta);

            StackPanel heroMid = new StackPanel
            {
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center
            };
            heroMid.Children.Add(new TextBlock
            {
                Text = hasCur ? FmtTemp(cur.Temperature) : "--°",
                FontFamily = WeatherIconFactory.DisplayFont,
                FontSize = 46,
                FontWeight = FontWeights.Light,
                Foreground = _pal.TextPrimary,
                LineHeight = 48,
                LineStackingStrategy = LineStackingStrategy.BlockLineHeight,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(8, 0, 0, 0)
            });
            StackPanel condRow = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 2, 0, 0)
            };
            condRow.Children.Add(new Image
            {
                Source = WeatherIconFactory.GetWeatherIconImage(GetActiveIconKey(), _pal.IsLight),
                Width = 15,
                Height = 15,
                Margin = new Thickness(0, 0, 4, 0),
                VerticalAlignment = VerticalAlignment.Center
            });
            condRow.Children.Add(new TextBlock
            {
                Text = GetActiveConditionText(),
                FontSize = 11.5,
                FontWeight = FontWeights.Medium,
                Foreground = _pal.TextSecondary,
                VerticalAlignment = VerticalAlignment.Center
            });
            heroMid.Children.Add(condRow);
            left.Children.Add(heroMid);
            root.Children.Add(left);

            // Right column: 2x2 compact metrics + clickable 4h/4d forecast card
            Grid right = new Grid();
            right.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            right.RowDefinitions.Add(new RowDefinition { Height = new GridLength(8) });
            right.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            Grid tiles = new Grid();
            tiles.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            tiles.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(6) });
            tiles.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            tiles.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            tiles.RowDefinitions.Add(new RowDefinition { Height = new GridLength(6) });
            tiles.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            string humVal = hasCur ? (cur.Humidity.ToString() + "%") : "--";
            string aqiVal = "--";
            Brush aqiBrush = _pal.TextMuted;
            if (hasCur && cur.Aqi.HasValue)
            {
                int aqi = cur.Aqi.Value;
                string lbl = string.IsNullOrEmpty(cur.AqiLabel) ? WmoWeatherMapper.GetAqiLabel(aqi) : cur.AqiLabel;
                aqiVal = lbl.Length > 2 ? aqi.ToString() : (aqi.ToString() + " " + lbl);
                aqiBrush = FreezeRgb(WeatherIconFactory.GetAqiColor(aqi, _pal.IsLight));
            }
            string windVal = hasCur ? WeatherIconFactory.GetBeaufortShort(cur.WindSpeed) : "--";
            string uvVal = hasCur ? cur.UvIndex.ToString("0.0", CultureInfo.InvariantCulture) : "--";

            Brush skyAccent = _pal.Accent;
            Brush windAccent = _pal.IsLight ? FreezeSolid(255, 13, 148, 136) : FreezeSolid(255, 45, 212, 191);
            Brush uvAccent = _pal.IsLight ? FreezeSolid(255, 217, 119, 6) : FreezeSolid(255, 251, 191, 36);

            PlaceInGrid(tiles, BuildCompactTile(tileBg, tileStroke, "湿度", humVal, skyAccent), 0, 0);
            PlaceInGrid(tiles, BuildCompactTile(tileBg, tileStroke, "空气", aqiVal, aqiBrush), 0, 2);
            PlaceInGrid(tiles, BuildCompactTile(tileBg, tileStroke, "风力", windVal, windAccent), 2, 0);
            PlaceInGrid(tiles, BuildCompactTile(tileBg, tileStroke, "紫外", uvVal, uvAccent), 2, 2);
            right.Children.Add(tiles);

            Border forecastBox = BuildClickableMediumForecast(tileBg, tileStroke);
            Grid.SetRow(forecastBox, 2);
            right.Children.Add(forecastBox);

            Grid.SetColumn(right, 2);
            root.Children.Add(right);
            return root;
        }

        private static void PlaceInGrid(Grid g, UIElement child, int row, int col)
        {
            Grid.SetRow(child, row);
            Grid.SetColumn(child, col);
            g.Children.Add(child);
        }

        private Border BuildCompactTile(Brush bg, Brush stroke, string label, string value, Brush accent)
        {
            Border b = new Border
            {
                Background = bg,
                BorderBrush = stroke,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(7, 5, 7, 5)
            };
            Grid g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.Children.Add(new TextBlock
            {
                Text = label,
                FontSize = 10.2,
                Foreground = _pal.TextMuted,
                VerticalAlignment = VerticalAlignment.Center
            });
            TextBlock vt = new TextBlock
            {
                Text = value,
                FontSize = 11.2,
                FontWeight = FontWeights.SemiBold,
                Foreground = accent,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            Grid.SetColumn(vt, 1);
            g.Children.Add(vt);
            b.Child = g;
            return b;
        }

        private Border BuildClickableMediumForecast(Brush bg, Brush stroke)
        {
            Border card = new Border
            {
                Background = bg,
                BorderBrush = stroke,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(11),
                Padding = new Thickness(6, 4, 6, 4),
                Cursor = Cursors.Hand,
                ToolTip = "点击切换：未来 4 小时 / 未来 4 天"
            };
            card.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs ev)
            {
                ev.Handled = true;
            };
            card.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs ev)
            {
                if (_dragging) return;
                ev.Handled = true;
                _mediumForecastMode = (_mediumForecastMode == 0) ? 1 : 0;
                RenderCard();
            };

            Grid strip = new Grid();
            for (int c = 0; c < 4; c++)
            {
                strip.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            }

            if (_mediumForecastMode == 0 && _weather != null && _weather.Hourly != null && _weather.Hourly.Count > 0)
            {
                int count = Math.Min(4, _weather.Hourly.Count);
                for (int i = 0; i < count; i++)
                {
                    HourlyItem item = _weather.Hourly[i];
                    bool isNow = (i == 0);
                    Border cell = new Border
                    {
                        CornerRadius = new CornerRadius(7),
                        Background = isNow ? (Brush)_pal.NowItemBg : Brushes.Transparent,
                        Padding = new Thickness(1, 2, 1, 2),
                        Margin = new Thickness(1, 0, 1, 0)
                    };
                    StackPanel sp = new StackPanel
                    {
                        HorizontalAlignment = HorizontalAlignment.Center,
                        VerticalAlignment = VerticalAlignment.Center
                    };
                    sp.Children.Add(new TextBlock
                    {
                        Text = item.HourLabel,
                        FontSize = 9.2,
                        FontWeight = isNow ? FontWeights.SemiBold : FontWeights.Normal,
                        Foreground = isNow ? _pal.Accent : _pal.TextMuted,
                        HorizontalAlignment = HorizontalAlignment.Center
                    });
                    sp.Children.Add(new Image
                    {
                        Source = WeatherIconFactory.GetWeatherIconImage(item.IconKey, _pal.IsLight),
                        Width = 16,
                        Height = 16,
                        Margin = new Thickness(0, 3, 0, 2),
                        HorizontalAlignment = HorizontalAlignment.Center
                    });
                    sp.Children.Add(new TextBlock
                    {
                        Text = FmtTemp(item.Temperature),
                        FontSize = 10.5,
                        FontWeight = FontWeights.SemiBold,
                        Foreground = _pal.TextPrimary,
                        HorizontalAlignment = HorizontalAlignment.Center
                    });
                    cell.Child = sp;
                    Grid.SetColumn(cell, i);
                    strip.Children.Add(cell);
                }
            }
            else if (_weather != null && _weather.Daily != null && _weather.Daily.Count > 0)
            {
                int count = Math.Min(4, _weather.Daily.Count);
                for (int i = 0; i < count; i++)
                {
                    DailyItem item = _weather.Daily[i];
                    bool isToday = (i == 0);
                    Border cell = new Border
                    {
                        CornerRadius = new CornerRadius(7),
                        Background = isToday ? (Brush)_pal.NowItemBg : Brushes.Transparent,
                        Padding = new Thickness(1, 2, 1, 2),
                        Margin = new Thickness(1, 0, 1, 0)
                    };
                    StackPanel sp = new StackPanel
                    {
                        HorizontalAlignment = HorizontalAlignment.Center,
                        VerticalAlignment = VerticalAlignment.Center
                    };
                    sp.Children.Add(new TextBlock
                    {
                        Text = item.DayLabel,
                        FontSize = 9.2,
                        FontWeight = isToday ? FontWeights.SemiBold : FontWeights.Normal,
                        Foreground = isToday ? _pal.Accent : _pal.TextMuted,
                        HorizontalAlignment = HorizontalAlignment.Center
                    });
                    sp.Children.Add(new Image
                    {
                        Source = WeatherIconFactory.GetWeatherIconImage(item.IconKey, _pal.IsLight),
                        Width = 16,
                        Height = 16,
                        Margin = new Thickness(0, 3, 0, 2),
                        HorizontalAlignment = HorizontalAlignment.Center
                    });
                    sp.Children.Add(new TextBlock
                    {
                        Text = string.Format("{0}/{1}", FmtTemp(item.TempMax), FmtTemp(item.TempMin)),
                        FontSize = 9.2,
                        FontWeight = FontWeights.SemiBold,
                        Foreground = _pal.TextPrimary,
                        HorizontalAlignment = HorizontalAlignment.Center
                    });
                    cell.Child = sp;
                    Grid.SetColumn(cell, i);
                    strip.Children.Add(cell);
                }
            }
            else
            {
                TextBlock empty = new TextBlock
                {
                    Text = "正在获取预报...",
                    FontSize = 10.5,
                    Foreground = _pal.TextMuted,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                };
                Grid.SetColumnSpan(empty, 4);
                strip.Children.Add(empty);
            }

            card.Child = strip;
            return card;
        }

        private UIElement BuildLargeLayout(Brush tileBg, Brush tileStroke)
        {
            CurrentWeather cur = (_weather != null) ? _weather.Current : null;
            bool hasCur = (cur != null);
            string hiStr, loStr;
            GetTodayHiLo(out hiStr, out loStr);

            Grid root = new Grid { Margin = new Thickness(16, 14, 16, 14) };
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Hero
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // 4 telemetry tiles
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // 6-hour strip
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // 5-day forecast

            // Row 0: Hero
            Grid hero = new Grid { Margin = new Thickness(0, 0, 0, 8) };
            hero.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            hero.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            StackPanel hLeft = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            StackPanel nameRow = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            nameRow.Children.Add(WeatherIconFactory.CreateUiGlyph("pin-loc", 13, _pal.TextSecondary));
            nameRow.Children.Add(new TextBlock
            {
                Text = GetCityName(),
                FontSize = 14,
                FontWeight = FontWeights.SemiBold,
                Foreground = _pal.TextPrimary,
                Margin = new Thickness(5, 0, 0, 0),
                TextTrimming = TextTrimming.CharacterEllipsis,
                MaxWidth = 148
            });
            if (_weather != null && !string.IsNullOrEmpty(_weather.UpdatedAt))
            {
                nameRow.Children.Add(new TextBlock
                {
                    Text = "更新于 " + _weather.UpdatedAt,
                    FontSize = 10,
                    Foreground = _pal.TextMuted,
                    Margin = new Thickness(8, 2, 0, 0),
                    VerticalAlignment = VerticalAlignment.Center
                });
            }
            hLeft.Children.Add(nameRow);

            StackPanel metaRow = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 5, 0, 0)
            };
            metaRow.Children.Add(new Image
            {
                Source = WeatherIconFactory.GetWeatherIconImage(GetActiveIconKey(), _pal.IsLight),
                Width = 16,
                Height = 16,
                Margin = new Thickness(0, 0, 5, 0),
                VerticalAlignment = VerticalAlignment.Center
            });
            string feelsStr = hasCur ? FmtTemp(cur.ApparentTemperature) : "--°";
            metaRow.Children.Add(new TextBlock
            {
                Text = string.Format("{0} · 最高 {1}  最低 {2} · 体感 {3}",
                    GetActiveConditionText(), hiStr, loStr, feelsStr),
                FontSize = 10.8,
                Foreground = _pal.TextSecondary,
                TextTrimming = TextTrimming.CharacterEllipsis
            });
            hLeft.Children.Add(metaRow);
            hero.Children.Add(hLeft);

            TextBlock bigTemp = new TextBlock
            {
                Text = hasCur ? FmtTemp(cur.Temperature) : "--°",
                FontFamily = WeatherIconFactory.DisplayFont,
                FontSize = 48,
                FontWeight = FontWeights.Light,
                Foreground = _pal.TextPrimary,
                LineHeight = 50,
                LineStackingStrategy = LineStackingStrategy.BlockLineHeight,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(6, 0, 0, 0)
            };
            Grid.SetColumn(bigTemp, 1);
            hero.Children.Add(bigTemp);
            root.Children.Add(hero);

            // Row 1: 4 equal progress tiles
            Grid strip = new Grid { Margin = new Thickness(0, 0, 0, 8) };
            for (int i = 0; i < 4; i++)
            {
                if (i > 0) strip.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(6) });
                strip.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            }

            double humNorm = hasCur ? (cur.Humidity / 100.0) : 0.0;
            double aqiNorm = (hasCur && cur.Aqi.HasValue) ? (cur.Aqi.Value / 250.0) : 0.0;
            string aqiLabel = "--";
            Brush aqiAccent = _pal.TextMuted;
            if (hasCur && cur.Aqi.HasValue)
            {
                int aqi = cur.Aqi.Value;
                string lbl = string.IsNullOrEmpty(cur.AqiLabel) ? WmoWeatherMapper.GetAqiLabel(aqi) : cur.AqiLabel;
                aqiLabel = lbl.Length > 2 ? aqi.ToString() : (aqi.ToString() + " " + lbl);
                aqiAccent = FreezeRgb(WeatherIconFactory.GetAqiColor(aqi, _pal.IsLight));
            }
            double windNorm = hasCur ? (cur.WindSpeed / 45.0) : 0.0;
            double uvNorm = hasCur ? (cur.UvIndex / 11.0) : 0.0;

            Brush windAccent = _pal.IsLight ? FreezeSolid(255, 13, 148, 136) : FreezeSolid(255, 45, 212, 191);
            Brush uvAccent = _pal.IsLight ? FreezeSolid(255, 217, 119, 6) : FreezeSolid(255, 251, 191, 36);

            PlaceInGrid(strip, BuildProgressTile(tileBg, tileStroke, "湿度", hasCur ? (cur.Humidity.ToString() + "%") : "--", humNorm, _pal.Accent), 0, 0);
            PlaceInGrid(strip, BuildProgressTile(tileBg, tileStroke, "空气", aqiLabel, aqiNorm, aqiAccent), 0, 2);
            PlaceInGrid(strip, BuildProgressTile(tileBg, tileStroke, "风力", hasCur ? (Math.Round(cur.WindSpeed).ToString(CultureInfo.InvariantCulture) + "km/h") : "--", windNorm, windAccent), 0, 4);
            PlaceInGrid(strip, BuildProgressTile(tileBg, tileStroke, "紫外", hasCur ? cur.UvIndex.ToString("0.0", CultureInfo.InvariantCulture) : "--", uvNorm, uvAccent), 0, 6);
            Grid.SetRow(strip, 1);
            root.Children.Add(strip);

            // Row 2: 6-Hour Forecast Card
            Border hourlyBox = new Border
            {
                Background = tileBg,
                BorderBrush = tileStroke,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(10, 6, 10, 6),
                Margin = new Thickness(0, 0, 0, 7)
            };
            StackPanel hourlySp = new StackPanel();
            Grid hHdr = new Grid { Margin = new Thickness(0, 0, 0, 4) };
            hHdr.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            hHdr.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            hHdr.Children.Add(new TextBlock
            {
                Text = "逐时预报",
                FontSize = 10.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = _pal.TextMuted
            });
            string sunStr = "";
            if (_weather != null && _weather.Daily != null && _weather.Daily.Count > 0)
            {
                DailyItem t0 = _weather.Daily[0];
                if (!string.IsNullOrEmpty(t0.Sunrise) && !string.IsNullOrEmpty(t0.Sunset))
                {
                    sunStr = string.Format("日出 {0} · 日落 {1}", t0.Sunrise, t0.Sunset);
                }
            }
            TextBlock sunTb = new TextBlock { Text = sunStr, FontSize = 9.8, Foreground = _pal.TextMuted };
            Grid.SetColumn(sunTb, 1);
            hHdr.Children.Add(sunTb);
            hourlySp.Children.Add(hHdr);

            Grid hRow = new Grid();
            for (int c = 0; c < 6; c++)
            {
                hRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            }
            if (_weather != null && _weather.Hourly != null && _weather.Hourly.Count > 0)
            {
                int count = Math.Min(6, _weather.Hourly.Count);
                for (int i = 0; i < count; i++)
                {
                    HourlyItem item = _weather.Hourly[i];
                    bool isNow = (i == 0);
                    Border cell = new Border
                    {
                        CornerRadius = new CornerRadius(7),
                        Background = isNow ? (Brush)_pal.NowItemBg : Brushes.Transparent,
                        Padding = new Thickness(1, 3, 1, 3),
                        Margin = new Thickness(1, 0, 1, 0)
                    };
                    StackPanel csp = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };
                    csp.Children.Add(new TextBlock
                    {
                        Text = item.HourLabel,
                        FontSize = 9.5,
                        FontWeight = isNow ? FontWeights.SemiBold : FontWeights.Normal,
                        Foreground = isNow ? _pal.Accent : _pal.TextMuted,
                        HorizontalAlignment = HorizontalAlignment.Center
                    });
                    csp.Children.Add(new Image
                    {
                        Source = WeatherIconFactory.GetWeatherIconImage(item.IconKey, _pal.IsLight),
                        Width = 17,
                        Height = 17,
                        Margin = new Thickness(0, 3, 0, 2),
                        HorizontalAlignment = HorizontalAlignment.Center
                    });
                    csp.Children.Add(new TextBlock
                    {
                        Text = FmtTemp(item.Temperature),
                        FontSize = 11,
                        FontWeight = FontWeights.SemiBold,
                        Foreground = _pal.TextPrimary,
                        HorizontalAlignment = HorizontalAlignment.Center
                    });
                    cell.Child = csp;
                    Grid.SetColumn(cell, i);
                    hRow.Children.Add(cell);
                }
            }
            hourlySp.Children.Add(hRow);
            hourlyBox.Child = hourlySp;
            Grid.SetRow(hourlyBox, 2);
            root.Children.Add(hourlyBox);

            // Row 3: 5-Day Forecast Card
            Border dailyBox = new Border
            {
                Background = tileBg,
                BorderBrush = tileStroke,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(10, 7, 10, 6)
            };
            DockPanel dailyDp = new DockPanel { LastChildFill = true };
            List<DailyItem> days = (_weather != null && _weather.Daily != null) ? _weather.Daily : new List<DailyItem>();
            int dayCount = Math.Min(5, days.Count);

            double weekMin = double.MaxValue;
            double weekMax = double.MinValue;
            for (int i = 0; i < dayCount; i++)
            {
                if (days[i].TempMin < weekMin) weekMin = days[i].TempMin;
                if (days[i].TempMax > weekMax) weekMax = days[i].TempMax;
            }
            double span = (dayCount > 0) ? Math.Max(1.0, weekMax - weekMin) : 1.0;

            Grid dHdr = new Grid { Margin = new Thickness(0, 0, 0, 4) };
            dHdr.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            dHdr.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            dHdr.Children.Add(new TextBlock
            {
                Text = "未来 5 天",
                FontSize = 10.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = _pal.TextMuted
            });
            string spanLabel = dayCount > 0
                ? string.Format("周温 {0}~{1}", FmtTemp(weekMin), FmtTemp(weekMax))
                : "暂无数据";
            TextBlock spanTb = new TextBlock { Text = spanLabel, FontSize = 9.8, Foreground = _pal.TextMuted };
            Grid.SetColumn(spanTb, 1);
            dHdr.Children.Add(spanTb);
            DockPanel.SetDock(dHdr, Dock.Top);
            dailyDp.Children.Add(dHdr);

            if (dayCount == 0)
            {
                dailyDp.Children.Add(new TextBlock
                {
                    Text = "正在获取未来预报...",
                    FontSize = 11,
                    Foreground = _pal.TextMuted,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                });
            }
            else
            {
                Grid rowsGrid = new Grid();
                for (int i = 0; i < dayCount; i++)
                {
                    rowsGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
                }

                double curTemp = hasCur ? cur.Temperature : days[0].TempMin;
                for (int i = 0; i < dayCount; i++)
                {
                    DailyItem d = days[i];
                    bool isToday = (i == 0);
                    Grid row = new Grid();
                    row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(38) });
                    row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(28) });
                    row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(34) });
                    row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                    row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(34) });

                    row.Children.Add(new TextBlock
                    {
                        Text = d.DayLabel,
                        FontSize = 11.2,
                        FontWeight = isToday ? FontWeights.SemiBold : FontWeights.Medium,
                        Foreground = isToday ? _pal.TextPrimary : _pal.TextSecondary,
                        VerticalAlignment = VerticalAlignment.Center
                    });

                    Image di = new Image
                    {
                        Source = WeatherIconFactory.GetWeatherIconImage(d.IconKey, _pal.IsLight),
                        Width = 15,
                        Height = 15,
                        HorizontalAlignment = HorizontalAlignment.Center,
                        VerticalAlignment = VerticalAlignment.Center
                    };
                    Grid.SetColumn(di, 1);
                    row.Children.Add(di);

                    TextBlock loTb = new TextBlock
                    {
                        Text = FmtTemp(d.TempMin),
                        FontSize = 10.8,
                        Foreground = _pal.TextMuted,
                        HorizontalAlignment = HorizontalAlignment.Right,
                        VerticalAlignment = VerticalAlignment.Center,
                        Margin = new Thickness(0, 0, 6, 0)
                    };
                    Grid.SetColumn(loTb, 2);
                    row.Children.Add(loTb);

                    Canvas barCanvas = new Canvas
                    {
                        Height = 10,
                        VerticalAlignment = VerticalAlignment.Center,
                        HorizontalAlignment = HorizontalAlignment.Stretch
                    };
                    DailyItem capturedD = d;
                    bool capturedToday = isToday;
                    barCanvas.SizeChanged += delegate(object s, SizeChangedEventArgs ev)
                    {
                        DrawRangeBar((Canvas)s, capturedD, weekMin, span, curTemp, capturedToday);
                    };
                    DrawRangeBar(barCanvas, capturedD, weekMin, span, curTemp, capturedToday);
                    Grid.SetColumn(barCanvas, 3);
                    row.Children.Add(barCanvas);

                    TextBlock hiTb = new TextBlock
                    {
                        Text = FmtTemp(d.TempMax),
                        FontSize = 10.8,
                        FontWeight = FontWeights.SemiBold,
                        Foreground = _pal.TextPrimary,
                        HorizontalAlignment = HorizontalAlignment.Left,
                        VerticalAlignment = VerticalAlignment.Center,
                        Margin = new Thickness(6, 0, 0, 0)
                    };
                    Grid.SetColumn(hiTb, 4);
                    row.Children.Add(hiTb);

                    Grid.SetRow(row, i);
                    rowsGrid.Children.Add(row);
                }
                dailyDp.Children.Add(rowsGrid);
            }

            dailyBox.Child = dailyDp;
            Grid.SetRow(dailyBox, 3);
            root.Children.Add(dailyBox);
            return root;
        }

        private void DrawRangeBar(Canvas canvas, DailyItem d, double weekMin, double span, double currentTempC, bool isToday)
        {
            double w = canvas.ActualWidth > 10 ? canvas.ActualWidth : 176.0;
            canvas.Children.Clear();

            Border track = new Border
            {
                Width = w,
                Height = 4,
                CornerRadius = new CornerRadius(2),
                Background = _pal.TrackBg
            };
            Canvas.SetTop(track, 3);
            canvas.Children.Add(track);

            double left = ((d.TempMin - weekMin) / span) * w;
            double barW = Math.Max(w * 0.08, ((d.TempMax - d.TempMin) / span) * w);
            if (left + barW > w) barW = Math.Max(4, w - left);

            LinearGradientBrush grad = new LinearGradientBrush(
                WeatherIconFactory.TempToColor(d.TempMin),
                WeatherIconFactory.TempToColor(d.TempMax),
                new Point(0, 0.5),
                new Point(1, 0.5));
            grad.Freeze();

            Border fill = new Border
            {
                Width = Math.Max(4, barW),
                Height = 4,
                CornerRadius = new CornerRadius(2),
                Background = grad
            };
            Canvas.SetLeft(fill, Math.Max(0, left));
            Canvas.SetTop(fill, 3);
            canvas.Children.Add(fill);

            if (isToday)
            {
                double dotNorm = Math.Max(0.0, Math.Min(1.0, (currentTempC - weekMin) / span));
                Border dot = new Border
                {
                    Width = 8,
                    Height = 8,
                    CornerRadius = new CornerRadius(4),
                    Background = _pal.DotBg,
                    BorderBrush = _pal.Accent,
                    BorderThickness = new Thickness(1.6)
                };
                double dx = Math.Max(0, Math.Min(w - 8, dotNorm * w - 4));
                Canvas.SetLeft(dot, dx);
                Canvas.SetTop(dot, 1);
                canvas.Children.Add(dot);
            }
        }

        private Border BuildProgressTile(Brush bg, Brush stroke, string label, string value, double norm, Brush accent)
        {
            double clamped = Math.Max(0.04, Math.Min(1.0, norm));
            Border b = new Border
            {
                Background = bg,
                BorderBrush = stroke,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(11),
                Padding = new Thickness(8, 6, 8, 6)
            };
            StackPanel sp = new StackPanel();
            sp.Children.Add(new TextBlock { Text = label, FontSize = 9.8, Foreground = _pal.TextMuted });
            sp.Children.Add(new TextBlock
            {
                Text = value,
                FontSize = 12.2,
                FontWeight = FontWeights.SemiBold,
                Foreground = _pal.TextPrimary,
                Margin = new Thickness(0, 1, 0, 4),
                TextTrimming = TextTrimming.CharacterEllipsis
            });
            Grid track = new Grid { Height = 3 };
            track.Children.Add(new Border { CornerRadius = new CornerRadius(1.5), Background = _pal.TrackBg });
            Border fill = new Border
            {
                CornerRadius = new CornerRadius(1.5),
                Background = accent,
                HorizontalAlignment = HorizontalAlignment.Left,
                Width = Math.Max(4, 62.0 * clamped)
            };
            track.Children.Add(fill);
            track.SizeChanged += delegate(object s, SizeChangedEventArgs ev)
            {
                fill.Width = Math.Max(4, ev.NewSize.Width * clamped);
            };
            sp.Children.Add(track);
            b.Child = sp;
            return b;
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
                    uint dpiX, dpiY;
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

        public static void RenderVerificationSheets(string outDir)
        {
            if (!Directory.Exists(outDir)) Directory.CreateDirectory(outDir);
            WeatherPayload mock = WeatherPayload.CreateMockSample();
            RenderShowcase(System.IO.Path.Combine(outDir, "widget_showcase_dark.png"), false, mock);
            RenderShowcase(System.IO.Path.Combine(outDir, "widget_showcase_light.png"), true, mock);
        }

        private static void RenderShowcase(string outPath, bool isLight, WeatherPayload mock)
        {
            const int sheetW = 860;
            const int sheetH = 680;

            BitmapSource wallBg = WallpaperBackdrop.RenderSampleWallpaperRegion(sheetW, sheetH, isLight);

            Canvas stage = new Canvas { Width = sheetW, Height = sheetH, ClipToBounds = true };
            Image bgImg = new Image { Source = wallBg, Width = sheetW, Height = sheetH, Stretch = Stretch.UniformToFill };
            stage.Children.Add(bgImg);

            Border titlePill = new Border
            {
                CornerRadius = new CornerRadius(12),
                Background = isLight ? FreezeSolid(185, 255, 255, 255) : FreezeSolid(150, 20, 24, 34),
                BorderBrush = isLight ? FreezeSolid(150, 255, 255, 255) : FreezeSolid(55, 255, 255, 255),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(14, 5, 14, 5)
            };
            titlePill.Child = new TextBlock
            {
                Text = isLight ? "天气桌面卡片预览 · 浅色模式 (Glass & Minimal · 小 / 中 / 大)" : "天气桌面卡片预览 · 深色模式 (Glass & Minimal · 小 / 中 / 大)",
                FontFamily = WeatherIconFactory.UiFont,
                FontSize = 12.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = isLight ? FreezeSolid(255, 22, 26, 34) : FreezeSolid(245, 255, 255, 255)
            };
            Canvas.SetLeft(titlePill, 28);
            Canvas.SetTop(titlePill, 18);
            stage.Children.Add(titlePill);

            AddCardPreview(stage, wallBg, 28, 66, WidgetCardSize.Small, WidgetCardStyle.Glass, isLight, mock);
            AddCardPreview(stage, wallBg, 224, 66, WidgetCardSize.Medium, WidgetCardStyle.Glass, isLight, mock);
            AddCardPreview(stage, wallBg, 28, 264, WidgetCardSize.Large, WidgetCardStyle.Glass, isLight, mock);

            AddCardPreview(stage, wallBg, 622, 66, WidgetCardSize.Small, WidgetCardStyle.Minimal, isLight, mock);
            AddCardPreview(stage, wallBg, 468, 264, WidgetCardSize.Large, WidgetCardStyle.Minimal, isLight, mock);

            AddLabel(stage, "Small · Glass (1×1)", 28, 244, isLight);
            AddLabel(stage, "Medium · Glass (2×1)", 224, 244, isLight);
            AddLabel(stage, "Large · Glass (2×2)", 28, 636, isLight);
            AddLabel(stage, "Small · Minimal (1×1)", 622, 244, isLight);
            AddLabel(stage, "Large · Minimal (2×2)", 468, 636, isLight);

            stage.Measure(new Size(sheetW, sheetH));
            stage.Arrange(new Rect(0, 0, sheetW, sheetH));
            stage.UpdateLayout();

            RenderTargetBitmap rtb = new RenderTargetBitmap(sheetW * 2, sheetH * 2, 192, 192, PixelFormats.Pbgra32);
            rtb.Render(stage);

            PngBitmapEncoder encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(rtb));
            using (FileStream fs = new FileStream(outPath, FileMode.Create, FileAccess.Write))
            {
                encoder.Save(fs);
            }
        }

        private static void AddLabel(Canvas stage, string text, double x, double y, bool isLight)
        {
            Border pill = new Border
            {
                CornerRadius = new CornerRadius(6),
                Background = isLight ? FreezeSolid(170, 255, 255, 255) : FreezeSolid(140, 14, 18, 26),
                Padding = new Thickness(7, 2, 7, 2)
            };
            pill.Child = new TextBlock
            {
                Text = text,
                FontFamily = WeatherIconFactory.UiFont,
                FontSize = 10.5,
                FontWeight = FontWeights.Medium,
                Foreground = isLight ? FreezeSolid(255, 28, 32, 42) : FreezeSolid(235, 255, 255, 255)
            };
            Canvas.SetLeft(pill, x);
            Canvas.SetTop(pill, y);
            stage.Children.Add(pill);
        }

        private static void AddCardPreview(
            Canvas stage, BitmapSource wallBg,
            int cardX, int cardY, WidgetCardSize size, WidgetCardStyle style,
            bool isLight, WeatherPayload mock)
        {
            int cw, ch;
            GetCardDimensions(size, out cw, out ch);

            DesktopWidgetWindow temp = new DesktopWidgetWindow();
            temp._config = new AppConfig();
            temp._config.DesktopCardSize = size;
            temp._config.DesktopCardStyle = style;
            temp._config.ThemeMode = isLight ? "light" : "dark";
            temp._weather = mock;

            temp._rootGrid.Width = cw + ShadowPad * 2;
            temp._rootGrid.Height = ch + ShadowPad * 2;
            RectangleGeometry clip = new RectangleGeometry(new Rect(0, 0, cw, ch), CardRadius, CardRadius);
            clip.Freeze();
            temp._cardClipHost.Clip = clip;

            if (style == WidgetCardStyle.Glass && wallBg != null)
            {
                try
                {
                    int sx = Math.Max(0, cardX - 12);
                    int sy = Math.Max(0, cardY - 12);
                    int sw = Math.Min(wallBg.PixelWidth - sx, cw + 24);
                    int sh = Math.Min(wallBg.PixelHeight - sy, ch + 24);
                    if (sw > 0 && sh > 0)
                    {
                        CroppedBitmap cb = new CroppedBitmap(wallBg, new Int32Rect(sx, sy, sw, sh));
                        cb.Freeze();
                        temp._wallpaperImage.Source = cb;
                    }
                }
                catch { }
            }

            temp.RenderCard();
            UIElement visual = (UIElement)temp.Content;
            temp.Content = null;
            temp._rootGrid.Measure(new Size(cw + ShadowPad * 2, ch + ShadowPad * 2));
            temp._rootGrid.Arrange(new Rect(0, 0, cw + ShadowPad * 2, ch + ShadowPad * 2));
            temp._rootGrid.UpdateLayout();

            Canvas.SetLeft(visual, cardX - ShadowPad);
            Canvas.SetTop(visual, cardY - ShadowPad);
            stage.Children.Add(visual);
            temp._disposed = true;
            temp._ctxMenu.Dispose();
            temp.Close();
        }

        public static bool RunLiveSmokeCheck(string reportPath)
        {
            const long WS_EX_TOPMOST = 0x00000008L;
            System.Text.StringBuilder sb = new System.Text.StringBuilder();
            bool allOk = true;
            DesktopWidgetWindow win = null;

            try
            {
                win = new DesktopWidgetWindow();
                AppConfig cfg = new AppConfig();
                cfg.ShowDesktopCard = true;
                cfg.DesktopCardSize = WidgetCardSize.Medium;
                cfg.DesktopCardStyle = WidgetCardStyle.Glass;
                cfg.DesktopCardTopMost = false;
                cfg.DesktopCardLocked = false;
                cfg.ThemeMode = "dark";
                WeatherPayload mock = WeatherPayload.CreateMockSample();

                win.ShowWidget(cfg, mock, null, "");
                PumpDispatcher();
                System.Threading.Thread.Sleep(200);
                PumpDispatcher();

                IntPtr hwnd = win._hwnd;
                IntPtr hProgman = FindWindow("Progman", null);
                long exStyle = (hwnd != IntPtr.Zero) ? GetWindowLongPtr64(hwnd, GWL_EXSTYLE).ToInt64() : 0;
                IntPtr owner = (hwnd != IntPtr.Zero) ? GetWindowLongPtr64(hwnd, GWLP_HWNDPARENT) : IntPtr.Zero;
                bool vis = (hwnd != IntPtr.Zero) && IsWindowVisible(hwnd);
                bool hasTool = (exStyle & WS_EX_TOOLWINDOW) != 0;
                bool hasNoAct = (exStyle & WS_EX_NOACTIVATE) != 0;
                bool ownerProgman = (hProgman != IntPtr.Zero) && (owner == hProgman);
                RECT rc = new RECT();
                bool gotRect = (hwnd != IntPtr.Zero) && GetWindowRect(hwnd, out rc);
                int rw = gotRect ? (rc.Right - rc.Left) : 0;
                int rh = gotRect ? (rc.Bottom - rc.Top) : 0;
                bool hasWall = (win._wallpaperImage != null && win._wallpaperImage.Source != null);

                sb.AppendLine("Hwnd=0x" + hwnd.ToString("X"));
                sb.AppendLine("Progman=0x" + hProgman.ToString("X"));
                sb.AppendLine("Owner=0x" + owner.ToString("X"));
                sb.AppendLine("IsWindowVisible=" + vis);
                sb.AppendLine("HasToolWindow=" + hasTool);
                sb.AppendLine("HasNoActivate=" + hasNoAct);
                sb.AppendLine("OwnerMatchesProgman=" + ownerProgman);
                sb.AppendLine("Rect=" + rw + "x" + rh);
                sb.AppendLine("HasWallpaperBackdrop=" + hasWall);

                if (hwnd == IntPtr.Zero || !vis || !hasTool || !hasNoAct || !ownerProgman || rw <= 0 || rh <= 0)
                {
                    allOk = false;
                }

                // Toggle Always on Top
                cfg.DesktopCardTopMost = true;
                win.PushConfig(cfg);
                PumpDispatcher();
                IntPtr ownerTop = GetWindowLongPtr64(hwnd, GWLP_HWNDPARENT);
                long exTop = GetWindowLongPtr64(hwnd, GWL_EXSTYLE).ToInt64();
                bool topOwnerCleared = (ownerTop == IntPtr.Zero);
                bool hasExTopMost = (exTop & WS_EX_TOPMOST) != 0;
                sb.AppendLine("TopMostOwnerCleared=" + topOwnerCleared);
                sb.AppendLine("HasExTopMost=" + hasExTopMost);
                if (!topOwnerCleared || !hasExTopMost) allOk = false;

                // Restore Desktop Layer
                cfg.DesktopCardTopMost = false;
                win.PushConfig(cfg);
                PumpDispatcher();
                IntPtr ownerRestored = GetWindowLongPtr64(hwnd, GWLP_HWNDPARENT);
                bool restoredProgman = (hProgman != IntPtr.Zero) && (ownerRestored == hProgman);
                sb.AppendLine("RestoredProgmanOwner=" + restoredProgman);
                if (!restoredProgman) allOk = false;

                sb.AppendLine("Result=" + (allOk ? "PASS" : "FAIL"));
            }
            catch (Exception ex)
            {
                allOk = false;
                sb.AppendLine("Exception=" + ex.ToString());
                sb.AppendLine("Result=FAIL");
            }
            finally
            {
                if (win != null) win.Dispose();
                if (!string.IsNullOrEmpty(reportPath))
                {
                    string dir = System.IO.Path.GetDirectoryName(reportPath);
                    if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                    {
                        Directory.CreateDirectory(dir);
                    }
                    File.WriteAllText(reportPath, sb.ToString(), System.Text.Encoding.UTF8);
                }
            }
            return allOk;
        }

        private static void PumpDispatcher()
        {
            System.Windows.Threading.Dispatcher.CurrentDispatcher.Invoke(
                System.Windows.Threading.DispatcherPriority.ApplicationIdle,
                new Action(delegate { }));
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _isShown = false;
            if (_hwndSource != null)
            {
                _hwndSource.RemoveHook(WndProc);
                _hwndSource = null;
            }
            if (_ctxMenu != null)
            {
                _ctxMenu.Dispose();
                _ctxMenu = null;
            }
            Close();
        }
    }
}
