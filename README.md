# 任务栏天气 (TaskbarWeather)

轻量级 Windows 10/11 原生系统托盘天气应用，采用 **.NET Framework 4.x + Edge WebView2** 构建，无需安装 Node.js、Python 或 Electron。界面遵循 **Windows 11 Fluent 2** 设计风格，悬浮窗提供类似 iPhone 天气 App 的全屏动态大气动画。

> 当前分支保存的是 **WebView2 版本**。

## 主要功能

- **Windows 11 Fluent 2 原生悬浮窗**：
  - 使用原生 Win11 圆角与边框（`DWMWCP_ROUND`、`DWMNCRP_ENABLED`、`DWMWA_USE_IMMERSIVE_DARK_MODE`、`DWMWA_BORDER_COLOR`），自动适配多显示器混合 DPI 缩放。
  - 右键菜单 **外观主题** 支持 **跟随系统 / 浅色 / 深色** 一键切换。
- **高对比系统托盘图标**：
  - 默认样式 **温度 + 天气图形**：铺满画布的天气图形与居中加粗描边温度数字，自动适配浅色/深色任务栏。
  - 右键菜单可切换为 **仅天气图形**。
  - 鼠标悬停或点击托盘图标即可打开实时天气动画悬浮窗；移入后离开自动关闭（默认延迟 260ms），点击右上角 `📌` 可固定窗口。
- **大气布局与滑动详情**：
  - 顶部约 `70%` 区域放大展示城市、当前温度与实时全窗天气动画；`24 小时预报`（支持滚轮横向滚动）贴合首屏底部。
  - 向下滑动查看 **未来 7 天预报**（彩色温差条与今日温度圆点，点击任意一天原地展开降水量、风速、紫外线、日出/日落）、**空气质量（AQI / PM2.5）** 及 **8 张 Bento 详情卡片**（体感温度、紫外线指数、湿度与露点、风力风向罗盘、日出日落弧线、气压表盘、能见度、降水量）。
- **实时动态天气动画**（Canvas 2D，支持精灵图缓存与分桶合批绘制）：
  - `晴天`：随昼夜/日出日落变化的渐变天空、旋转光束、光晕与飘尘。
  - `晴夜`：深邃星空、闪烁星群、月牙光晕与流星。
  - `多云 / 阴天`：多层视差云层缓缓漂浮。
  - `小雨 / 暴雨`：多层斜雨丝，前景雨滴落在卡片顶部时触发弹跳水花与涟漪。
  - `雷暴`：乌云、急促斜雨、分叉闪电与云层闪光。
  - `大雪`：多层景深柔和雪花飘落，卡片上沿呈现霜光边缘。
  - `浓雾`：多层半透明雾带交错流动。
  - 点击右上角 `✨` 按钮可随时预览全部 9 种天气动画，点击 `实时` 恢复真实天气。
- **可选任务栏天气挂件**（右键菜单开启/隐藏，默认可关闭）：
  - 停靠任务栏托盘左侧的 Win11 Fluent 2 半透明胶囊，支持左键拖动并记忆位置、悬停/点击弹出悬浮窗，并与动画预览条实时联动。
- **城市管理与实用特性**：
  - 内置 60 个国内外常用城市离线索引，结合 Open-Meteo / Nominatim 实时搜索及 IP 自动定位（`ipwho.is`）。
  - 摄氏/华氏一键切换、每 15 分钟自动刷新、本地离线缓存、可选开机自动启动。

## 启动与性能设计

- **单实例激活 IPC**：运行中再次双击 `TaskbarWeather.exe` 会通过隐藏消息窗口（`TaskbarWeather_IPC_v1`）唤醒现有实例并保持显示（直到移入再移出或失焦关闭），避免静默退出或闪退感。
- **静默自启动按需加载**：`--autostart` / `--silent` 启动时不拉起 WebView2 进程，仅驻留托盘（0 个 `msedgewebview2.exe` 进程）。
- **低开销后台与挂起回收**：
  - 弹窗关闭 `3.5s` 后执行 `IsVisible = false`、`MemoryUsageTargetLevel.Low`、`TrySuspendAsync()` 与工作集回收，后台刷新仅置脏标记不唤醒渲染进程。
  - 托盘悬停轮询先做静止与任务栏边界过滤（区外 `350ms` 零 Win32/Shell 调用，区内 `80ms`），使用 `SystemEvents.UserPreferenceChanged` 替代高频注册表轮询，空闲 CPU 接近 `0%`。
  - 前端移除实时 `backdrop-filter` 模糊与常驻 `will-change`，分离背景/前景 DPR 上限（`1.5` / `2.0`），预渲染雪花/雾带/月晕/日光精灵图，平静天气限约 `30fps`，隐藏时收缩画布释放显存。

## 构建与运行

### 一键构建并运行
```powershell
powershell -ExecutionPolicy Bypass -File .\run.ps1
```
强制重新编译：
```powershell
powershell -ExecutionPolicy Bypass -File .\run.ps1 -Rebuild
```

### 手动构建
```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
```
`build.ps1` 会自动从 NuGet 下载 `Microsoft.Web.WebView2` SDK 至 `lib\webview2\`，调用系统自带 `.NET Framework 4.x csc.exe`（C# 5.0）编译至 `dist\TaskbarWeather.exe`。

## 托盘右键菜单

- **显示天气详情**：打开并置顶悬浮窗
- **立即刷新**：强制更新当前城市天气
- **显示任务栏天气挂件 / 重置挂件位置**：控制任务栏动画胶囊显示与位置复位
- **托盘图标样式**：切换 `温度 + 天气图形` 或 `仅天气图形`
- **外观主题**：切换 `跟随系统`、`浅色` 或 `深色`
- **开机自动启动**：写入/移除 `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`（附带 `--autostart`）
- **退出**：释放托盘图标与资源并退出

## 命令行参数

- `--silent` / `--autostart`：静默启动到系统托盘（不立即弹出窗口与初始化 WebView2）
- `--show-on-start`：启动后立即显示悬浮窗
- `--scene <key>`：启动时预览指定天气动画（如 `clear-day`、`clear-night`、`rain-heavy`、`thunderstorm`、`snow`、`fog`）
- `--debug`：开启 WebView2 右键菜单与 DevTools
- `--test-fetch [--test-out <file>]`：自检 Open-Meteo 天气接口与城市搜索
- `--test-pill <dir>`：导出浅/深色任务栏挂件与托盘图标预览图并校验动画帧差异

## 数据来源与本地目录

- 天气与空气质量数据：[Open-Meteo](https://open-meteo.com/)（免费免 Key）
- 配置文件与缓存：`%APPDATA%\TaskbarWeather\config.json`、`cache.json`
- WebView2 用户数据目录：`%LOCALAPPDATA%\TaskbarWeather\WebView2`
