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

    public enum WidgetCardSize
    {
        Small = 0,
        Medium = 1,
        Large = 2
    }

    public enum WidgetCardStyle
    {
        Glass = 0,
        Minimal = 1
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
        public bool? ShowDesktopCard { get; set; }
        public WidgetCardSize DesktopCardSize { get; set; }
        public WidgetCardStyle DesktopCardStyle { get; set; }
        public bool DesktopCardTopMost { get; set; }
        public bool DesktopCardLocked { get; set; }
        public int? DesktopCardX { get; set; }
        public int? DesktopCardY { get; set; }

        public AppConfig()
        {
            SavedCities = new List<CityInfo>();
            TrayStyle = "badge";
            GlassMode = "win11";
            ThemeMode = "system";
            UseFahrenheit = false;
            AutoStart = false;
            ShowDesktopCard = true;
            DesktopCardSize = WidgetCardSize.Medium;
            DesktopCardStyle = WidgetCardStyle.Glass;
            DesktopCardTopMost = false;
            DesktopCardLocked = false;
            DesktopCardX = null;
            DesktopCardY = null;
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

        public static WeatherPayload CreateMockSample()
        {
            WeatherPayload p = new WeatherPayload();
            p.City = new CityInfo("北京", "北京市", "中国", 39.9042, 116.4074);
            p.UpdatedAt = "13:20";
            p.UseFahrenheit = false;

            CurrentWeather cur = new CurrentWeather();
            cur.Temperature = -4.2;
            cur.ApparentTemperature = -7.5;
            cur.Humidity = 38;
            cur.DewPoint = -15.4;
            cur.Pressure = 1026.0;
            cur.VisibilityKm = 18.0;
            cur.WindSpeed = 14.0;
            cur.WindDirection = 315;
            cur.UvIndex = 2.6;
            cur.Precipitation = 0.0;
            cur.WeatherCode = 0;
            cur.IsDay = true;
            cur.ConditionText = "晴朗";
            cur.SceneKey = "clear-day";
            cur.IconKey = "clear-day";
            cur.Aqi = 42;
            cur.Pm25 = 16.5;
            cur.AqiLabel = "优";
            cur.ObservedTime = "13:20";
            cur.LocalHour = 13;
            p.Current = cur;

            string[] hLabels = new string[] { "现在", "14时", "15时", "16时", "17时", "18时", "19时", "20时", "21时", "22时", "23时", "00时" };
            double[] hTemps = new double[] { -4.2, -1.8, 0.5, 2.0, -0.3, -2.4, -3.8, -4.6, -5.2, -6.0, -6.5, -7.1 };
            string[] hIcons = new string[]
            {
                "clear-day", "clear-day", "partly-cloudy-day", "partly-cloudy-day",
                "clear-day", "clear-night", "clear-night", "clear-night",
                "partly-cloudy-night", "clear-night", "clear-night", "clear-night"
            };
            bool[] hDay = new bool[] { true, true, true, true, true, false, false, false, false, false, false, false };
            int[] hRain = new int[] { 0, 0, 5, 10, 5, 0, 0, 0, 15, 5, 0, 0 };
            for (int i = 0; i < hLabels.Length; i++)
            {
                HourlyItem hi = new HourlyItem();
                hi.HourLabel = hLabels[i];
                hi.Temperature = hTemps[i];
                hi.IconKey = hIcons[i];
                hi.IsDay = hDay[i];
                hi.PrecipProb = hRain[i];
                hi.WeatherCode = (hIcons[i].IndexOf("partly", StringComparison.Ordinal) >= 0) ? 2 : 0;
                p.Hourly.Add(hi);
            }

            string[] dLabels = new string[] { "今天", "周一", "周二", "周三", "周四", "周五", "周六" };
            string[] dDates = new string[] { "12/21", "12/22", "12/23", "12/24", "12/25", "12/26", "12/27" };
            string[] dIcons = new string[] { "clear-day", "partly-cloudy-day", "cloudy", "snow", "partly-cloudy-day", "rain", "clear-day" };
            string[] dConds = new string[] { "晴朗", "多云", "阴", "小雪", "多云", "小雨", "晴朗" };
            double[] dMins = new double[] { -8.0, -7.0, -6.0, -10.0, -9.0, -4.0, -7.0 };
            double[] dMaxs = new double[] { 2.0, 3.0, 1.0, -2.0, 0.0, 5.0, 4.0 };
            int[] dProb = new int[] { 5, 10, 20, 65, 15, 55, 0 };
            double[] dPrecip = new double[] { 0.0, 0.0, 0.2, 3.4, 0.0, 4.8, 0.0 };
            double[] dWind = new double[] { 14.0, 16.5, 12.0, 24.0, 18.0, 21.0, 11.0 };
            double[] dUv = new double[] { 2.6, 2.4, 1.8, 1.2, 2.5, 1.5, 2.8 };
            for (int i = 0; i < dLabels.Length; i++)
            {
                DailyItem di = new DailyItem();
                di.DayLabel = dLabels[i];
                di.DateShort = dDates[i];
                di.IconKey = dIcons[i];
                di.ConditionText = dConds[i];
                di.TempMin = dMins[i];
                di.TempMax = dMaxs[i];
                di.PrecipProbMax = dProb[i];
                di.PrecipSum = dPrecip[i];
                di.WindSpeedMax = dWind[i];
                di.UvMax = dUv[i];
                di.Sunrise = "07:32";
                di.Sunset = "16:54";
                p.Daily.Add(di);
            }
            return p;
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
