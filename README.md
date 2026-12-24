# 任务栏天气 (TaskbarWeather)

轻量级 Windows 10/11 原生系统托盘天气应用，采用 **100% 原生 .NET Framework 4.x + WPF (DirectX GPU 硬件加速)** 构建，**零外部运行时依赖**，编译为单一独立可执行文件 `dist\TaskbarWeather.exe`（无需 Node.js、Python、Electron 或 NuGet SDK）。同时提供 **macOS / Deskset 风格桌面天气卡片** 与 **Windows 11 Fluent 2 动态天气详情弹窗**。

> 更新说明见 [CHANGELOG.md](CHANGELOG.md)。

## 主要功能

- **macOS / Deskset 风格桌面天气卡片（默认开启，可独立开关）**：
  - **3 种卡片尺寸**：
    - `小号 (1×1)`：城市 + 天气图标、居中大字温度、天气状况与高低温、湿度 / AQI（或风力）双徽章。
    - `中号 (2×1)`：左半居中展示城市 / 大字温度 / 图标与天气状况 / 高低温 / 体感温度；右半为 2×2 关键指标块（湿度、空气质量、风力、紫外线）与可点击切换的 **未来 4 小时 / 未来 4 天** 迷你预报条。
    - `大号 (2×2)`：顶部 Hero + 4 格进度条指标（湿度、空气质量、风力、紫外线）+ **6 小时逐时预报**（含日出日落）+ **未来 5 天温差彩条预报**（含今日当前温度圆点）。
  - **2 种卡片风格**：`磨砂玻璃 (Glass)`（零锁裁剪真实桌面壁纸并实时高斯模糊 + 天气氛围微光 + 高光玻璃边缘）与 `极简纯色 (Minimal)`，支持 **跟随系统 / 浅色 / 深色** 主题联动。
  - **桌面壁纸层贴附**：默认贴附在桌面壁纸层（`GWLP_HWNDPARENT = Progman` + `HWND_BOTTOM`，不遮挡普通窗口、不抢焦点、不占任务栏、`Win+D` 保留）；启动时自动避让 `CpuTempTray Desktop Widget` 卡片位置并整齐堆叠。
  - **交互与管理**：跨屏拖动并自动吸附 `16px` 网格（松手刷新对应区域壁纸模糊）；双击卡片打开完整详情弹窗；悬停右上角显示快捷 `S / M / L` 尺寸与锁定胶囊；右键菜单支持快速切换城市、尺寸、风格、主题、层级、锁定与重置位置。
- **Windows 11 Fluent 2 原生悬浮窗（DirectX GPU）**：
  - 原生 Win11 圆角与边框（`DWMWCP_ROUND`、`DWMNCRP_ENABLED`、`DWMWA_USE_IMMERSIVE_DARK_MODE`、`DWMWA_BORDER_COLOR`），自动适配多显示器混合 DPI 缩放。
  - 顶部栏提供城市搜索与 IP 定位、**`✨` 天气动画预览**、**`⚙` 设置与桌面卡片控制抽屉**、`°C/°F` 切换、刷新与固定按钮。
  - 首屏约 `70%` 区域展示全窗实时动态天气动画（晴天、晴夜、多云、阴天、小雨、暴雨、雷暴、大雪、浓雾），向下滑动查看 **未来 7 天预报**（可点击展开）、**AQI 空气质量** 与 **8 张 Bento 详情卡片**。
- **高对比系统托盘图标**：
  - 默认样式 **温度 + 天气图形**（可切换为 **仅天气图形**），自动适配浅色/深色任务栏。
  - 鼠标悬停托盘图标显示当前城市、天气与温度提示；左键点击弹出实时天气动画悬浮窗，移出自动关闭，点击 `📌` 可固定。
- **城市管理与实用特性**：
  - 内置 60 个国内外常用城市离线索引，结合 Open-Meteo / Nominatim 实时搜索及 IP 自动定位。
  - 每 15 分钟自动刷新、本地离线缓存、可选开机自动启动。

## 启动与性能设计

- **单进程单文件**：无外部运行时或 DLL 依赖，启动迅速且后台占用极低。
- **单实例激活 IPC**：运行中再次双击 `TaskbarWeather.exe` 会通过隐藏消息窗口（`TaskbarWeather_IPC_v1`）唤醒现有实例并显示详情弹窗。
- **极低后台占用**：悬浮窗隐藏时立即解绑 `CompositionTarget.Rendering` 并清空可视化层，关闭 `3.5s` 后自动回收工作集；桌面壁纸仅在启动、拖放结束或壁纸变更时零锁读取裁剪一次。

## 构建与运行

```powershell
# 构建单一可执行文件 dist\TaskbarWeather.exe
powershell -ExecutionPolicy Bypass -File .\build.ps1

# 启动或强制重建后启动
powershell -ExecutionPolicy Bypass -File .\run.ps1
powershell -ExecutionPolicy Bypass -File .\run.ps1 -Rebuild
```

## 命令行参数

- `--silent` / `--autostart`：静默启动（托盘与桌面卡片按配置显示，不强制弹出详情窗）
- `--show-on-start`：启动后立即显示详情悬浮窗
- `--scene <key>`：启动时预览指定天气动画（如 `clear-day`、`clear-night`、`rain-heavy`、`thunderstorm`、`snow`、`fog`）
- `--test-fetch [--test-out <file>]`：自检 Open-Meteo 天气接口与城市搜索
- `--test-ui <dir>`：导出浅/深色桌面卡片预览图（`widget_showcase_dark.png`、`widget_showcase_light.png`）与设置抽屉预览图（`popup_dark_settings.png`）
- `--smoke-widget <reportPath>`：实时验证桌面壁纸层贴附、工具窗口/免激活属性、置顶切换及真实壁纸裁剪

## 数据来源与本地目录

- 天气与空气质量数据：[Open-Meteo](https://open-meteo.com/)（免费免 Key）
- 配置文件与缓存：`%APPDATA%\TaskbarWeather\config.json`、`cache.json`
