using System;
using System.Collections.Generic;

namespace TaskbarWeather
{
    public class CityInfo
    {
        public string Name { get; set; }
        public string Admin { get; set; }
        public string Country { get; set; }
        public double Latitude { get; set; }
        public double Longitude { get; set; }

        public CityInfo()
        {
            Name = "";
            Admin = "";
            Country = "";
        }

        public CityInfo(string name, string admin, string country, double latitude, double longitude)
        {
            Name = name ?? "";
            Admin = admin ?? "";
            Country = country ?? "";
            Latitude = latitude;
            Longitude = longitude;
        }
    }

    public class AppConfig
    {
        public CityInfo CurrentCity { get; set; }
        public List<CityInfo> SavedCities { get; set; }
        public bool UseFahrenheit { get; set; }
        public string TrayStyle { get; set; }
        public string GlassMode { get; set; }
        public string ThemeMode { get; set; }
        public bool AutoStart { get; set; }
        public bool? ShowTaskbarWidget { get; set; }
        public int? WidgetX { get; set; }
        public int? WidgetY { get; set; }

        public AppConfig()
        {
            SavedCities = new List<CityInfo>();
            TrayStyle = "badge";
            GlassMode = "win11";
            ThemeMode = "system";
            UseFahrenheit = false;
            AutoStart = false;
            ShowTaskbarWidget = true;
            WidgetX = null;
            WidgetY = null;
        }
    }

    public class CurrentWeather
    {
        public double Temperature { get; set; }
        public double ApparentTemperature { get; set; }
        public int Humidity { get; set; }
        public double DewPoint { get; set; }
        public double Pressure { get; set; }
        public double VisibilityKm { get; set; }
        public double WindSpeed { get; set; }
        public int WindDirection { get; set; }
        public double UvIndex { get; set; }
        public double Precipitation { get; set; }
        public int WeatherCode { get; set; }
        public bool IsDay { get; set; }
        public string ConditionText { get; set; }
        public string SceneKey { get; set; }
        public string IconKey { get; set; }
        public int? Aqi { get; set; }
        public double? Pm25 { get; set; }
        public string AqiLabel { get; set; }
        public string ObservedTime { get; set; }
        public int LocalHour { get; set; }

        public CurrentWeather()
        {
            IsDay = true;
            ConditionText = "";
            SceneKey = "clear-day";
            IconKey = "clear-day";
            AqiLabel = "";
            ObservedTime = "";
            LocalHour = 12;
        }
    }

    public class HourlyItem
    {
        public string TimeIso { get; set; }
        public string HourLabel { get; set; }
        public double Temperature { get; set; }
        public int WeatherCode { get; set; }
        public bool IsDay { get; set; }
        public string IconKey { get; set; }
        public int PrecipProb { get; set; }

        public HourlyItem()
        {
            TimeIso = "";
            HourLabel = "";
            IconKey = "clear-day";
            IsDay = true;
        }
    }

    public class DailyItem
    {
        public string DateIso { get; set; }
        public string DayLabel { get; set; }
        public string DateShort { get; set; }
        public int WeatherCode { get; set; }
        public string IconKey { get; set; }
        public string ConditionText { get; set; }
        public double TempMax { get; set; }
        public double TempMin { get; set; }
        public int PrecipProbMax { get; set; }
        public double PrecipSum { get; set; }
        public double WindSpeedMax { get; set; }
        public double UvMax { get; set; }
        public string Sunrise { get; set; }
        public string Sunset { get; set; }

        public DailyItem()
        {
            DateIso = "";
            DayLabel = "";
            DateShort = "";
            IconKey = "clear-day";
            ConditionText = "";
            Sunrise = "";
            Sunset = "";
        }
    }

    public class WeatherPayload
    {
        public CityInfo City { get; set; }
        public CurrentWeather Current { get; set; }
        public List<HourlyItem> Hourly { get; set; }
        public List<DailyItem> Daily { get; set; }
        public string UpdatedAt { get; set; }
        public bool UseFahrenheit { get; set; }
        public bool IsCached { get; set; }
        public string Error { get; set; }

        public WeatherPayload()
        {
            Hourly = new List<HourlyItem>();
            Daily = new List<DailyItem>();
            UpdatedAt = "";
            Error = "";
        }
    }

    public class WmoWeatherInfo
    {
        public string ConditionText { get; set; }
        public string SceneKey { get; set; }
        public string IconKey { get; set; }

        public WmoWeatherInfo(string conditionText, string sceneKey, string iconKey)
        {
            ConditionText = conditionText;
            SceneKey = sceneKey;
            IconKey = iconKey;
        }
    }

    public static class WmoWeatherMapper
    {
        public static WmoWeatherInfo Map(int code, bool isDay)
        {
            switch (code)
            {
                case 0:
                    return new WmoWeatherInfo(
                        isDay ? "晴朗" : "晴夜",
                        isDay ? "clear-day" : "clear-night",
                        isDay ? "clear-day" : "clear-night");
                case 1:
                    return new WmoWeatherInfo(
                        isDay ? "大部晴朗" : "大部晴夜",
                        isDay ? "clear-day" : "clear-night",
                        isDay ? "clear-day" : "clear-night");
                case 2:
                    return new WmoWeatherInfo(
                        "多云",
                        isDay ? "partly-cloudy-day" : "partly-cloudy-night",
                        isDay ? "partly-cloudy-day" : "partly-cloudy-night");
                case 3:
                    return new WmoWeatherInfo("阴", "cloudy", "cloudy");
                case 45:
                    return new WmoWeatherInfo("雾", "fog", "fog");
                case 48:
                    return new WmoWeatherInfo("冻雾", "fog", "fog");
                case 51:
                    return new WmoWeatherInfo("毛毛雨", "rain-light", "drizzle");
                case 53:
                    return new WmoWeatherInfo("小雨", "rain-light", "drizzle");
                case 55:
                    return new WmoWeatherInfo("细雨", "rain-light", "rain");
                case 56:
                case 57:
                    return new WmoWeatherInfo("冻毛毛雨", "rain-light", "drizzle");
                case 61:
                    return new WmoWeatherInfo("小雨", "rain-light", "rain");
                case 63:
                    return new WmoWeatherInfo("中雨", "rain-heavy", "rain");
                case 65:
                    return new WmoWeatherInfo("大雨", "rain-heavy", "heavy-rain");
                case 66:
                case 67:
                    return new WmoWeatherInfo("冻雨", "rain-heavy", "rain");
                case 71:
                    return new WmoWeatherInfo("小雪", "snow", "snow");
                case 73:
                    return new WmoWeatherInfo("中雪", "snow", "snow");
                case 75:
                    return new WmoWeatherInfo("大雪", "snow", "snow");
                case 77:
                    return new WmoWeatherInfo("雪粒", "snow", "snow");
                case 80:
                    return new WmoWeatherInfo("阵雨", "rain-light", "rain");
                case 81:
                    return new WmoWeatherInfo("中阵雨", "rain-heavy", "rain");
                case 82:
                    return new WmoWeatherInfo("强阵雨", "rain-heavy", "heavy-rain");
                case 85:
                    return new WmoWeatherInfo("阵雪", "snow", "snow");
                case 86:
                    return new WmoWeatherInfo("强阵雪", "snow", "snow");
                case 95:
                    return new WmoWeatherInfo("雷阵雨", "thunderstorm", "thunderstorm");
                case 96:
                case 99:
                    return new WmoWeatherInfo("雷暴伴冰雹", "thunderstorm", "thunderstorm");
                default:
                    return new WmoWeatherInfo(
                        isDay ? "多云" : "多云夜",
                        isDay ? "partly-cloudy-day" : "partly-cloudy-night",
                        isDay ? "partly-cloudy-day" : "partly-cloudy-night");
            }
        }

        public static string GetAqiLabel(int aqi)
        {
            if (aqi <= 50) return "优";
            if (aqi <= 100) return "良";
            if (aqi <= 150) return "轻度污染";
            if (aqi <= 200) return "中度污染";
            if (aqi <= 300) return "重度污染";
            return "严重污染";
        }
    }

    public static class TempHelper
    {
        public static double ToDisplay(double celsius, bool useFahrenheit)
        {
            if (useFahrenheit)
            {
                return celsius * 9.0 / 5.0 + 32.0;
            }
            return celsius;
        }

        public static string FormatShort(double celsius, bool useFahrenheit)
        {
            int rounded = (int)Math.Round(ToDisplay(celsius, useFahrenheit), MidpointRounding.AwayFromZero);
            return rounded.ToString() + "°";
        }
    }
}
