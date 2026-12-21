using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace TaskbarWeather
{
    static class Program
    {
        public const string ShowPopupMessageName = "TaskbarWeather_ShowPopup_v1";
        public const string IpcWindowTitle = "TaskbarWeather_IPC_v1";

        private const int ASFW_ANY = -1;
        private const uint SMTO_ABORTIFHUNG = 0x0002;
        private static readonly IntPtr HWND_BROADCAST = new IntPtr(0xFFFF);

        [DllImport("kernel32.dll")]
        private static extern bool AttachConsole(int dwProcessId);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern uint RegisterWindowMessage(string lpString);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr FindWindow(string lpClassName, string lpWindowName);

        [DllImport("user32.dll")]
        private static extern bool PostMessage(IntPtr hWnd, uint Msg, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr SendMessageTimeout(IntPtr hWnd, uint Msg, IntPtr wParam, IntPtr lParam, uint fuFlags, uint uTimeout, out IntPtr lpdwResult);

        [DllImport("user32.dll")]
        private static extern bool AllowSetForegroundWindow(int dwProcessId);

        [STAThread]
        static int Main(string[] args)
        {
            try
            {
                ServicePointManager.SecurityProtocol =
                    SecurityProtocolType.Tls12 | SecurityProtocolType.Tls11 | SecurityProtocolType.Tls;
            }
            catch
            {
                // Ignore on older OS
            }

            bool testFetch = false;
            bool explicitShow = false;
            bool silentStart = false;
            bool debugMode = false;
            string testOutPath = null;
            string initialScene = null;
            string testUiDir = null;
            string smokeWidgetPath = null;

            for (int i = 0; i < args.Length; i++)
            {
                string arg = args[i];
                if (arg == "--test-fetch") testFetch = true;
                else if (arg == "--show-on-start") explicitShow = true;
                else if (arg == "--silent" || arg == "--autostart") silentStart = true;
                else if (arg == "--debug") debugMode = true;
                else if (arg == "--test-out" && i + 1 < args.Length)
                {
                    testOutPath = args[++i];
                }
                else if (arg == "--scene" && i + 1 < args.Length)
                {
                    initialScene = args[++i];
                }
                else if (arg == "--test-ui" && i + 1 < args.Length)
                {
                    testUiDir = args[++i];
                }
                else if (arg == "--smoke-widget" && i + 1 < args.Length)
                {
                    smokeWidgetPath = args[++i];
                }
            }

            if (testFetch)
            {
                return RunSelfTest(testOutPath);
            }

            if (!string.IsNullOrEmpty(testUiDir))
            {
                return RunUiSelfTest(testUiDir);
            }

            if (!string.IsNullOrEmpty(smokeWidgetPath))
            {
                return RunWidgetSmokeTest(smokeWidgetPath);
            }

            bool createdNew;
            using (Mutex mutex = new Mutex(true, @"Local\TaskbarWeather_SingleInstance_v1", out createdNew))
            {
                if (!createdNew)
                {
                    if (!silentStart)
                    {
                        uint showMsg = RegisterWindowMessage(ShowPopupMessageName);
                        if (showMsg != 0)
                        {
                            IntPtr ipcHwnd = FindWindow(null, IpcWindowTitle);
                            if (ipcHwnd != IntPtr.Zero)
                            {
                                uint targetPid = 0;
                                GetWindowThreadProcessId(ipcHwnd, out targetPid);
                                AllowSetForegroundWindow(targetPid != 0 ? (int)targetPid : ASFW_ANY);
                                IntPtr res;
                                SendMessageTimeout(ipcHwnd, showMsg, IntPtr.Zero, IntPtr.Zero, SMTO_ABORTIFHUNG, 1500, out res);
                            }
                            else
                            {
                                AllowSetForegroundWindow(ASFW_ANY);
                                PostMessage(HWND_BROADCAST, showMsg, IntPtr.Zero, IntPtr.Zero);
                            }
                        }
                    }
                    return 0;
                }

                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                try { AppContext.SetSwitch("Switch.System.Windows.DoNotScaleForDpiChanges", false); } catch { }
                if (System.Windows.Application.Current == null)
                {
                    System.Windows.Application wpfApp = new System.Windows.Application();
                    wpfApp.ShutdownMode = System.Windows.ShutdownMode.OnExplicitShutdown;
                }
                Application.Run(new TrayAppContext(explicitShow, silentStart, debugMode, initialScene));
            }
            return 0;
        }

        private static int RunSelfTest(string outPath)
        {
            StringBuilder sb = new StringBuilder();
            int exitCode = 0;
            try
            {
                WeatherService service = new WeatherService();
                CityInfo beijing = ConfigManager.DefaultCity();
                WeatherPayload payload = service.FetchWeatherAsync(beijing, false).GetAwaiter().GetResult();

                sb.AppendLine("=== TaskbarWeather Self-Test ===");
                sb.AppendLine(string.Format("City: {0} ({1}, {2})", payload.City.Name, payload.City.Latitude, payload.City.Longitude));
                sb.AppendLine(string.Format("Temp: {0:0.0}°C  Feels: {1:0.0}°C  Condition: {2} (WMO {3}, Scene={4})",
                    payload.Current.Temperature,
                    payload.Current.ApparentTemperature,
                    payload.Current.ConditionText,
                    payload.Current.WeatherCode,
                    payload.Current.SceneKey));
                sb.AppendLine(string.Format("Humidity: {0}%  Wind: {1:0.0} km/h ({2}°)  Pressure: {3:0.0} hPa  Vis: {4:0.0} km  UV: {5:0.0}",
                    payload.Current.Humidity,
                    payload.Current.WindSpeed,
                    payload.Current.WindDirection,
                    payload.Current.Pressure,
                    payload.Current.VisibilityKm,
                    payload.Current.UvIndex));
                sb.AppendLine(string.Format("AQI: {0} ({1})  PM2.5: {2}",
                    payload.Current.Aqi.HasValue ? payload.Current.Aqi.Value.ToString() : "N/A",
                    payload.Current.AqiLabel,
                    payload.Current.Pm25.HasValue ? payload.Current.Pm25.Value.ToString("0.0") : "N/A"));
                sb.AppendLine(string.Format("Hourly count: {0}", payload.Hourly.Count));
                sb.AppendLine(string.Format("Daily count: {0}", payload.Daily.Count));
                for (int i = 0; i < payload.Daily.Count; i++)
                {
                    DailyItem d = payload.Daily[i];
                    sb.AppendLine(string.Format("  {0} ({1}): {2}  {3:0.#}° / {4:0.#}°  Rain {5}%",
                        d.DayLabel, d.DateShort, d.ConditionText, d.TempMin, d.TempMax, d.PrecipProbMax));
                }

                List<CityInfo> cities = service.SearchCitiesAsync("上海").GetAwaiter().GetResult();
                sb.AppendLine(string.Format("Search '上海' count: {0}", cities.Count));
                for (int i = 0; i < Math.Min(3, cities.Count); i++)
                {
                    sb.AppendLine(string.Format("  - {0} ({1}, {2}) [{3:0.00}, {4:0.00}]",
                        cities[i].Name, cities[i].Admin, cities[i].Country, cities[i].Latitude, cities[i].Longitude));
                }
            }
            catch (Exception ex)
            {
                sb.AppendLine("TEST FAILED: " + ex.ToString());
                exitCode = 1;
            }

            string output = sb.ToString();
            if (!string.IsNullOrEmpty(outPath))
            {
                File.WriteAllText(outPath, output, Encoding.UTF8);
            }
            else
            {
                AttachConsole(-1);
                Console.Write(output);
            }
            return exitCode;
        }

        private static int RunUiSelfTest(string outDir)
        {
            try
            {
                if (!Directory.Exists(outDir)) Directory.CreateDirectory(outDir);
                if (System.Windows.Application.Current == null)
                {
                    System.Windows.Application wpfApp = new System.Windows.Application();
                    wpfApp.ShutdownMode = System.Windows.ShutdownMode.OnExplicitShutdown;
                }
                DesktopWidgetWindow.RenderVerificationSheets(outDir);
                WeatherPopupWindow.RenderSettingsVerificationSnapshot(Path.Combine(outDir, "popup_dark_settings.png"));
                return 0;
            }
            catch (Exception ex)
            {
                try
                {
                    File.WriteAllText(Path.Combine(outDir, "test_ui_error.txt"), ex.ToString(), Encoding.UTF8);
                }
                catch { }
                return 1;
            }
        }

        private static int RunWidgetSmokeTest(string reportPath)
        {
            try
            {
                if (System.Windows.Application.Current == null)
                {
                    System.Windows.Application wpfApp = new System.Windows.Application();
                    wpfApp.ShutdownMode = System.Windows.ShutdownMode.OnExplicitShutdown;
                }
                bool ok = DesktopWidgetWindow.RunLiveSmokeCheck(reportPath);
                return ok ? 0 : 1;
            }
            catch (Exception ex)
            {
                try
                {
                    string dir = Path.GetDirectoryName(reportPath);
                    if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);
                    File.WriteAllText(reportPath, "Exception=" + ex.ToString() + "\r\nResult=FAIL", Encoding.UTF8);
                }
                catch { }
                return 1;
            }
        }
    }
}
