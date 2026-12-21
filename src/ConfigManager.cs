using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Win32;

namespace TaskbarWeather
{
    public static class ConfigManager
    {
        private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string RunValueName = "TaskbarWeather";

        private static readonly string AppDataDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "TaskbarWeather");

        private static readonly string ConfigPath = Path.Combine(AppDataDir, "config.json");
        private static readonly string CachePath = Path.Combine(AppDataDir, "cache.json");

        public static CityInfo DefaultCity()
        {
            return new CityInfo("北京", "北京市", "中国", 39.9042, 116.4074);
        }

        private static JavaScriptSerializer CreateSerializer()
        {
            JavaScriptSerializer serializer = new JavaScriptSerializer();
            serializer.MaxJsonLength = 4 * 1024 * 1024;
            return serializer;
        }

        private static void EnsureDir()
        {
            if (!Directory.Exists(AppDataDir))
            {
                Directory.CreateDirectory(AppDataDir);
            }
        }

        public static AppConfig LoadConfig()
        {
            AppConfig config = null;
            try
            {
                if (File.Exists(ConfigPath))
                {
                    string json = File.ReadAllText(ConfigPath, Encoding.UTF8);
                    config = CreateSerializer().Deserialize<AppConfig>(json);
                }
            }
            catch
            {
                config = null;
            }

            if (config == null)
            {
                config = new AppConfig();
            }

            if (config.SavedCities == null)
            {
                config.SavedCities = new List<CityInfo>();
            }

            if (config.CurrentCity == null || string.IsNullOrEmpty(config.CurrentCity.Name))
            {
                config.CurrentCity = DefaultCity();
            }

            if (config.SavedCities.Count == 0)
            {
                config.SavedCities.Add(config.CurrentCity);
                config.SavedCities.Add(new CityInfo("上海", "上海市", "中国", 31.2304, 121.4737));
                config.SavedCities.Add(new CityInfo("广州", "广东省", "中国", 23.1291, 113.2644));
            }

            if (config.TrayStyle != "badge" && config.TrayStyle != "icon")
            {
                config.TrayStyle = "badge";
            }

            if (config.ThemeMode != "system" && config.ThemeMode != "light" && config.ThemeMode != "dark")
            {
                config.ThemeMode = "system";
            }

            if (!config.ShowDesktopCard.HasValue)
            {
                config.ShowDesktopCard = true;
            }

            if (config.DesktopCardSize != WidgetCardSize.Small &&
                config.DesktopCardSize != WidgetCardSize.Medium &&
                config.DesktopCardSize != WidgetCardSize.Large)
            {
                config.DesktopCardSize = WidgetCardSize.Medium;
            }

            if (config.DesktopCardStyle != WidgetCardStyle.Glass &&
                config.DesktopCardStyle != WidgetCardStyle.Minimal)
            {
                config.DesktopCardStyle = WidgetCardStyle.Glass;
            }

            config.AutoStart = IsAutoStartEnabled();
            return config;
        }

        public static void SaveConfig(AppConfig config)
        {
            try
            {
                EnsureDir();
                string json = CreateSerializer().Serialize(config);
                File.WriteAllText(ConfigPath, json, Encoding.UTF8);
            }
            catch
            {
                // Best-effort persistence
            }
        }

        public static WeatherPayload LoadCache()
        {
            try
            {
                if (File.Exists(CachePath))
                {
                    string json = File.ReadAllText(CachePath, Encoding.UTF8);
                    WeatherPayload payload = CreateSerializer().Deserialize<WeatherPayload>(json);
                    if (payload != null && payload.Current != null && payload.City != null)
                    {
                        payload.IsCached = true;
                        return payload;
                    }
                }
            }
            catch
            {
                // Ignore corrupted cache
            }
            return null;
        }

        public static void SaveCache(WeatherPayload payload)
        {
            if (payload == null || payload.Current == null)
            {
                return;
            }
            try
            {
                EnsureDir();
                string json = CreateSerializer().Serialize(payload);
                File.WriteAllText(CachePath, json, Encoding.UTF8);
            }
            catch
            {
                // Best-effort persistence
            }
        }

        public static bool IsAutoStartEnabled()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKeyPath, false))
                {
                    if (key == null) return false;
                    object val = key.GetValue(RunValueName);
                    return val != null && !string.IsNullOrEmpty(val.ToString());
                }
            }
            catch
            {
                return false;
            }
        }

        public static bool IsTaskbarLightTheme()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(
                    @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", false))
                {
                    if (key == null) return false;
                    object val = key.GetValue("SystemUsesLightTheme");
                    if (val is int)
                    {
                        return ((int)val) == 1;
                    }
                    if (val != null)
                    {
                        int parsed;
                        if (int.TryParse(val.ToString(), out parsed))
                        {
                            return parsed == 1;
                        }
                    }
                }
            }
            catch
            {
                // Default dark
            }
            return false;
        }

        public static void SetAutoStart(bool enabled)
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKeyPath, true))
                {
                    if (key == null) return;
                    if (enabled)
                    {
                        string exePath = Application.ExecutablePath;
                        key.SetValue(RunValueName, "\"" + exePath + "\" --autostart");
                    }
                    else
                    {
                        key.DeleteValue(RunValueName, false);
                    }
                }
            }
            catch
            {
                // Ignore registry failures in restricted contexts
            }
        }
    }
}
