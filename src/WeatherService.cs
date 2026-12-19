using System;
using System.Collections.Generic;
using System.Globalization;
using System.Net;
using System.Net.Http;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace TaskbarWeather
{
    public class WeatherService
    {
        private class BuiltInCity
        {
            public string Name { get; set; }
            public string Admin { get; set; }
            public string Country { get; set; }
            public string Keywords { get; set; }
            public double Lat { get; set; }
            public double Lon { get; set; }

            public BuiltInCity(string name, string admin, string country, string keywords, double lat, double lon)
            {
                Name = name;
                Admin = admin;
                Country = country;
                Keywords = keywords;
                Lat = lat;
                Lon = lon;
            }
        }

        private static readonly HttpClient WeatherClient = CreateHttpClient(10);
        private static readonly HttpClient FastClient = CreateHttpClient(5);

        private static readonly BuiltInCity[] OfflineCities = new BuiltInCity[]
        {
            new BuiltInCity("北京", "北京市", "中国", "beijing bj peking", 39.9042, 116.4074),
            new BuiltInCity("上海", "上海市", "中国", "shanghai sh", 31.2304, 121.4737),
            new BuiltInCity("广州", "广东省", "中国", "guangzhou gz canton", 23.1291, 113.2644),
            new BuiltInCity("深圳", "广东省", "中国", "shenzhen sz", 22.5431, 114.0579),
            new BuiltInCity("杭州", "浙江省", "中国", "hangzhou hz", 30.2741, 120.1551),
            new BuiltInCity("南京", "江苏省", "中国", "nanjing nj", 32.0603, 118.7969),
            new BuiltInCity("苏州", "江苏省", "中国", "suzhou", 31.2989, 120.5853),
            new BuiltInCity("成都", "四川省", "中国", "chengdu cd", 30.5728, 104.0668),
            new BuiltInCity("重庆", "重庆市", "中国", "chongqing cq", 29.5630, 106.5516),
            new BuiltInCity("武汉", "湖北省", "中国", "wuhan wh", 30.5928, 114.3055),
            new BuiltInCity("西安", "陕西省", "中国", "xian xi'an xa", 34.3416, 108.9398),
            new BuiltInCity("天津", "天津市", "中国", "tianjin tj", 39.3434, 117.3616),
            new BuiltInCity("长沙", "湖南省", "中国", "changsha cs", 28.2282, 112.9388),
            new BuiltInCity("郑州", "河南省", "中国", "zhengzhou zz", 34.7466, 113.6253),
            new BuiltInCity("青岛", "山东省", "中国", "qingdao qd", 36.0671, 120.3826),
            new BuiltInCity("济南", "山东省", "中国", "jinan jn", 36.6512, 117.1201),
            new BuiltInCity("厦门", "福建省", "中国", "xiamen xm", 24.4798, 118.0894),
            new BuiltInCity("福州", "福建省", "中国", "fuzhou fz", 26.0745, 119.2965),
            new BuiltInCity("合肥", "安徽省", "中国", "hefei hf", 31.8206, 117.2272),
            new BuiltInCity("宁波", "浙江省", "中国", "ningbo nb", 29.8683, 121.5440),
            new BuiltInCity("无锡", "江苏省", "中国", "wuxi wx", 31.4912, 120.3119),
            new BuiltInCity("昆明", "云南省", "中国", "kunming km", 25.0389, 102.7183),
            new BuiltInCity("贵阳", "贵州省", "中国", "guiyang gy", 26.6470, 106.6302),
            new BuiltInCity("南宁", "广西", "中国", "nanning nn", 22.8170, 108.3665),
            new BuiltInCity("海口", "海南省", "中国", "haikou hk", 20.0440, 110.1999),
            new BuiltInCity("三亚", "海南省", "中国", "sanya sy", 18.2528, 109.5119),
            new BuiltInCity("沈阳", "辽宁省", "中国", "shenyang", 41.8057, 123.4315),
            new BuiltInCity("大连", "辽宁省", "中国", "dalian dl", 38.9140, 121.6147),
            new BuiltInCity("长春", "吉林省", "中国", "changchun cc", 43.8171, 125.3235),
            new BuiltInCity("哈尔滨", "黑龙江省", "中国", "harbin haerbin", 45.8038, 126.5350),
            new BuiltInCity("石家庄", "河北省", "中国", "shijiazhuang sjz", 38.0428, 114.5149),
            new BuiltInCity("太原", "山西省", "中国", "taiyuan ty", 37.8706, 112.5489),
            new BuiltInCity("呼和浩特", "内蒙古", "中国", "hohhot huhehaote", 40.8414, 111.7519),
            new BuiltInCity("兰州", "甘肃省", "中国", "lanzhou lz", 36.0611, 103.8343),
            new BuiltInCity("银川", "宁夏", "中国", "yinchuan yc", 38.4872, 106.2309),
            new BuiltInCity("西宁", "青海省", "中国", "xining xn", 36.6171, 101.7782),
            new BuiltInCity("乌鲁木齐", "新疆", "中国", "urumqi wulumuqi", 43.8256, 87.6168),
            new BuiltInCity("拉萨", "西藏", "中国", "lhasa lasa", 29.6500, 91.1000),
            new BuiltInCity("南昌", "江西省", "中国", "nanchang nc", 28.6820, 115.8579),
            new BuiltInCity("珠海", "广东省", "中国", "zhuhai zh", 22.2710, 113.5767),
            new BuiltInCity("佛山", "广东省", "中国", "foshan fs", 23.0215, 113.1214),
            new BuiltInCity("东莞", "广东省", "中国", "dongguan dg", 23.0207, 113.7518),
            new BuiltInCity("香港", "香港特别行政区", "中国", "hong kong hongkong hk", 22.3193, 114.1694),
            new BuiltInCity("澳门", "澳门特别行政区", "中国", "macau macao mo", 22.1987, 113.5439),
            new BuiltInCity("台北", "台湾", "中国", "taipei taibei", 25.0330, 121.5654),
            new BuiltInCity("东京", "东京都", "日本", "tokyo", 35.6762, 139.6503),
            new BuiltInCity("大阪", "大阪府", "日本", "osaka", 34.6937, 135.5023),
            new BuiltInCity("首尔", "首尔特别市", "韩国", "seoul", 37.5665, 126.9780),
            new BuiltInCity("新加坡", "新加坡", "新加坡", "singapore sg", 1.3521, 103.8198),
            new BuiltInCity("曼谷", "曼谷", "泰国", "bangkok", 13.7563, 100.5018),
            new BuiltInCity("伦敦", "英格兰", "英国", "london uk", 51.5072, -0.1276),
            new BuiltInCity("巴黎", "法兰西岛", "法国", "paris", 48.8566, 2.3522),
            new BuiltInCity("柏林", "柏林", "德国", "berlin", 52.5200, 13.4050),
            new BuiltInCity("苏黎世", "苏黎世州", "瑞士", "zurich", 47.3769, 8.5417),
            new BuiltInCity("纽约", "纽约州", "美国", "new york nyc", 40.7128, -74.0060),
            new BuiltInCity("旧金山", "加利福尼亚州", "美国", "san francisco sf", 37.7749, -122.4194),
            new BuiltInCity("洛杉矶", "加利福尼亚州", "美国", "los angeles la", 34.0522, -118.2437),
            new BuiltInCity("西雅图", "华盛顿州", "美国", "seattle", 47.6062, -122.3321),
            new BuiltInCity("悉尼", "新南威尔士州", "澳大利亚", "sydney", -33.8688, 151.2093),
            new BuiltInCity("多伦多", "安大略省", "加拿大", "toronto", 43.6532, -79.3832)
        };

        private static HttpClient CreateHttpClient(int timeoutSeconds)
        {
            HttpClientHandler handler = new HttpClientHandler();
            handler.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
            HttpClient client = new HttpClient(handler);
            client.Timeout = TimeSpan.FromSeconds(timeoutSeconds);
            client.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", "TaskbarWeather/1.0");
            return client;
        }

        private static JavaScriptSerializer CreateSerializer()
        {
            JavaScriptSerializer serializer = new JavaScriptSerializer();
            serializer.MaxJsonLength = 4 * 1024 * 1024;
            return serializer;
        }

        public async Task<WeatherPayload> FetchWeatherAsync(CityInfo city, bool useFahrenheit)
        {
            string latStr = city.Latitude.ToString("0.####", CultureInfo.InvariantCulture);
            string lonStr = city.Longitude.ToString("0.####", CultureInfo.InvariantCulture);

            string forecastUrl = string.Format(
                "https://api.open-meteo.com/v1/forecast?latitude={0}&longitude={1}" +
                "&current=temperature_2m,relative_humidity_2m,apparent_temperature,is_day,precipitation,weather_code,surface_pressure,wind_speed_10m,wind_direction_10m" +
                "&hourly=temperature_2m,precipitation_probability,weather_code,is_day,visibility,uv_index,dew_point_2m" +
                "&daily=weather_code,temperature_2m_max,temperature_2m_min,sunrise,sunset,uv_index_max,precipitation_sum,precipitation_probability_max,wind_speed_10m_max" +
                "&timezone=auto&forecast_days=7",
                latStr, lonStr);

            string aqiUrl = string.Format(
                "https://air-quality-api.open-meteo.com/v1/air-quality?latitude={0}&longitude={1}&current=us_aqi,pm2_5",
                latStr, lonStr);

            Task<string> forecastTask = WeatherClient.GetStringAsync(forecastUrl);
            Task<string> aqiTask = FetchOptionalStringAsync(aqiUrl);

            await Task.WhenAll(forecastTask, aqiTask);

            string forecastJson = forecastTask.Result;
            string aqiJson = aqiTask.Result;

            WeatherPayload payload = ParseForecast(forecastJson, city, useFahrenheit);

            if (!string.IsNullOrEmpty(aqiJson))
            {
                ApplyAqi(payload, aqiJson);
            }

            return payload;
        }

        private async Task<string> FetchOptionalStringAsync(string url)
        {
            try
            {
                return await FastClient.GetStringAsync(url);
            }
            catch
            {
                return null;
            }
        }

        private WeatherPayload ParseForecast(string json, CityInfo city, bool useFahrenheit)
        {
            JavaScriptSerializer serializer = CreateSerializer();
            Dictionary<string, object> root = serializer.Deserialize<Dictionary<string, object>>(json);
            if (root == null || !root.ContainsKey("current"))
            {
                throw new InvalidOperationException("Invalid weather API response.");
            }

            Dictionary<string, object> cur = AsDict(root["current"]);
            Dictionary<string, object> hourly = root.ContainsKey("hourly") ? AsDict(root["hourly"]) : null;
            Dictionary<string, object> daily = root.ContainsKey("daily") ? AsDict(root["daily"]) : null;

            string observedTime = GetString(cur, "time");
            bool isDay = GetInt(cur, "is_day", 1) == 1;
            int weatherCode = GetInt(cur, "weather_code", 0);
            WmoWeatherInfo info = WmoWeatherMapper.Map(weatherCode, isDay);

            CurrentWeather current = new CurrentWeather();
            current.Temperature = GetDouble(cur, "temperature_2m", 0);
            current.ApparentTemperature = GetDouble(cur, "apparent_temperature", current.Temperature);
            current.Humidity = GetInt(cur, "relative_humidity_2m", 0);
            current.Pressure = GetDouble(cur, "surface_pressure", 1013);
            current.WindSpeed = GetDouble(cur, "wind_speed_10m", 0);
            current.WindDirection = GetInt(cur, "wind_direction_10m", 0);
            current.Precipitation = GetDouble(cur, "precipitation", 0);
            current.WeatherCode = weatherCode;
            current.IsDay = isDay;
            current.ConditionText = info.ConditionText;
            current.SceneKey = info.SceneKey;
            current.IconKey = info.IconKey;
            current.ObservedTime = observedTime;
            current.LocalHour = ExtractHour(observedTime, 12);
            current.VisibilityKm = 10.0;
            current.UvIndex = 0.0;
            current.DewPoint = current.Temperature - 4.0;

            WeatherPayload payload = new WeatherPayload();
            payload.City = new CityInfo(city.Name, city.Admin, city.Country, city.Latitude, city.Longitude);
            payload.Current = current;
            payload.UseFahrenheit = useFahrenheit;
            payload.UpdatedAt = DateTime.Now.ToString("HH:mm");
            payload.IsCached = false;

            // Parse hourly array & find current hour index
            if (hourly != null)
            {
                List<object> hTimes = AsList(GetObj(hourly, "time"));
                List<object> hTemps = AsList(GetObj(hourly, "temperature_2m"));
                List<object> hProbs = AsList(GetObj(hourly, "precipitation_probability"));
                List<object> hCodes = AsList(GetObj(hourly, "weather_code"));
                List<object> hIsDay = AsList(GetObj(hourly, "is_day"));
                List<object> hVis = AsList(GetObj(hourly, "visibility"));
                List<object> hUv = AsList(GetObj(hourly, "uv_index"));
                List<object> hDew = AsList(GetObj(hourly, "dew_point_2m"));

                int startIdx = FindCurrentHourIndex(hTimes, observedTime);
                if (startIdx >= 0 && startIdx < hTimes.Count)
                {
                    if (hVis != null && startIdx < hVis.Count && hVis[startIdx] != null)
                    {
                        current.VisibilityKm = Math.Round(ToDouble(hVis[startIdx], 10000.0) / 1000.0, 1);
                    }
                    if (hUv != null && startIdx < hUv.Count && hUv[startIdx] != null)
                    {
                        current.UvIndex = Math.Round(ToDouble(hUv[startIdx], 0.0), 1);
                    }
                    if (hDew != null && startIdx < hDew.Count && hDew[startIdx] != null)
                    {
                        current.DewPoint = ToDouble(hDew[startIdx], current.DewPoint);
                    }
                }

                int maxCount = Math.Min(24, hTimes.Count - startIdx);
                for (int i = 0; i < maxCount; i++)
                {
                    int idx = startIdx + i;
                    string tIso = ToStringVal(hTimes[idx]);
                    int hCode = (hCodes != null && idx < hCodes.Count) ? ToInt(hCodes[idx], 0) : weatherCode;
                    bool hDay = (hIsDay != null && idx < hIsDay.Count) ? (ToInt(hIsDay[idx], 1) == 1) : true;
                    WmoWeatherInfo hInfo = WmoWeatherMapper.Map(hCode, hDay);

                    HourlyItem item = new HourlyItem();
                    item.TimeIso = tIso;
                    item.HourLabel = (i == 0) ? "现在" : string.Format("{0:00}时", ExtractHour(tIso, 0));
                    item.Temperature = (hTemps != null && idx < hTemps.Count) ? ToDouble(hTemps[idx], current.Temperature) : current.Temperature;
                    item.WeatherCode = hCode;
                    item.IsDay = hDay;
                    item.IconKey = hInfo.IconKey;
                    item.PrecipProb = (hProbs != null && idx < hProbs.Count) ? ToInt(hProbs[idx], 0) : 0;
                    payload.Hourly.Add(item);
                }
            }

            // Parse daily array (7 days)
            if (daily != null)
            {
                List<object> dDates = AsList(GetObj(daily, "time"));
                List<object> dCodes = AsList(GetObj(daily, "weather_code"));
                List<object> dMax = AsList(GetObj(daily, "temperature_2m_max"));
                List<object> dMin = AsList(GetObj(daily, "temperature_2m_min"));
                List<object> dProb = AsList(GetObj(daily, "precipitation_probability_max"));
                List<object> dSum = AsList(GetObj(daily, "precipitation_sum"));
                List<object> dWind = AsList(GetObj(daily, "wind_speed_10m_max"));
                List<object> dUv = AsList(GetObj(daily, "uv_index_max"));
                List<object> dRise = AsList(GetObj(daily, "sunrise"));
                List<object> dSet = AsList(GetObj(daily, "sunset"));

                string[] weekNames = new string[] { "周日", "周一", "周二", "周三", "周四", "周五", "周六" };

                int count = Math.Min(7, dDates.Count);
                for (int i = 0; i < count; i++)
                {
                    string dateIso = ToStringVal(dDates[i]);
                    DateTime dt;
                    string dayLabel = (i == 0) ? "今天" : "—";
                    string dateShort = "";
                    if (DateTime.TryParseExact(dateIso, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out dt))
                    {
                        if (i > 0)
                        {
                            dayLabel = weekNames[(int)dt.DayOfWeek];
                        }
                        dateShort = dt.ToString("M/d");
                    }

                    int dCode = (dCodes != null && i < dCodes.Count) ? ToInt(dCodes[i], 0) : 0;
                    WmoWeatherInfo dInfo = WmoWeatherMapper.Map(dCode, true);

                    DailyItem item = new DailyItem();
                    item.DateIso = dateIso;
                    item.DayLabel = dayLabel;
                    item.DateShort = dateShort;
                    item.WeatherCode = dCode;
                    item.IconKey = dInfo.IconKey;
                    item.ConditionText = dInfo.ConditionText;
                    item.TempMax = (dMax != null && i < dMax.Count) ? ToDouble(dMax[i], 0) : 0;
                    item.TempMin = (dMin != null && i < dMin.Count) ? ToDouble(dMin[i], 0) : 0;
                    item.PrecipProbMax = (dProb != null && i < dProb.Count) ? ToInt(dProb[i], 0) : 0;
                    item.PrecipSum = (dSum != null && i < dSum.Count) ? Math.Round(ToDouble(dSum[i], 0), 1) : 0;
                    item.WindSpeedMax = (dWind != null && i < dWind.Count) ? Math.Round(ToDouble(dWind[i], 0), 1) : 0;
                    item.UvMax = (dUv != null && i < dUv.Count) ? Math.Round(ToDouble(dUv[i], 0), 1) : 0;
                    item.Sunrise = ExtractTimePart((dRise != null && i < dRise.Count) ? ToStringVal(dRise[i]) : "");
                    item.Sunset = ExtractTimePart((dSet != null && i < dSet.Count) ? ToStringVal(dSet[i]) : "");
                    payload.Daily.Add(item);
                }
            }

            return payload;
        }

        private void ApplyAqi(WeatherPayload payload, string aqiJson)
        {
            try
            {
                JavaScriptSerializer serializer = CreateSerializer();
                Dictionary<string, object> root = serializer.Deserialize<Dictionary<string, object>>(aqiJson);
                if (root == null || !root.ContainsKey("current")) return;

                Dictionary<string, object> cur = AsDict(root["current"]);
                if (cur.ContainsKey("us_aqi") && cur["us_aqi"] != null)
                {
                    int aqi = ToInt(cur["us_aqi"], 0);
                    payload.Current.Aqi = aqi;
                    payload.Current.AqiLabel = WmoWeatherMapper.GetAqiLabel(aqi);
                }
                if (cur.ContainsKey("pm2_5") && cur["pm2_5"] != null)
                {
                    payload.Current.Pm25 = Math.Round(ToDouble(cur["pm2_5"], 0), 1);
                }
            }
            catch
            {
                // Ignore AQI parsing failure
            }
        }

        public async Task<List<CityInfo>> SearchCitiesAsync(string query)
        {
            List<CityInfo> results = new List<CityInfo>();
            string trimmed = (query ?? "").Trim();
            if (trimmed.Length == 0)
            {
                return results;
            }

            string lower = trimmed.ToLowerInvariant();
            for (int i = 0; i < OfflineCities.Length; i++)
            {
                BuiltInCity c = OfflineCities[i];
                if (c.Name.ToLowerInvariant().Contains(lower) ||
                    c.Admin.ToLowerInvariant().Contains(lower) ||
                    c.Keywords.Contains(lower))
                {
                    results.Add(new CityInfo(c.Name, c.Admin, c.Country, c.Lat, c.Lon));
                }
            }

            // Merge live Open-Meteo geocoding results
            string encoded = Uri.EscapeDataString(trimmed);
            bool gotRemote = false;
            try
            {
                string geoUrl = string.Format(
                    "https://geocoding-api.open-meteo.com/v1/search?name={0}&count=8&language=zh",
                    encoded);
                string geoJson = await FastClient.GetStringAsync(geoUrl);
                List<CityInfo> remote = ParseOpenMeteoGeocoding(geoJson);
                if (remote.Count > 0)
                {
                    gotRemote = true;
                    MergeUniqueCities(results, remote);
                }
            }
            catch
            {
                // Fallback to Nominatim
            }

            if (!gotRemote && results.Count < 4)
            {
                try
                {
                    string nomUrl = string.Format(
                        "https://nominatim.openstreetmap.org/search?q={0}&format=json&limit=6&accept-language=zh-CN",
                        encoded);
                    string nomJson = await FastClient.GetStringAsync(nomUrl);
                    List<CityInfo> nomResults = ParseNominatim(nomJson);
                    MergeUniqueCities(results, nomResults);
                }
                catch
                {
                    // Return offline matches only
                }
            }

            if (results.Count > 10)
            {
                results.RemoveRange(10, results.Count - 10);
            }
            return results;
        }

        private List<CityInfo> ParseOpenMeteoGeocoding(string json)
        {
            List<CityInfo> list = new List<CityInfo>();
            JavaScriptSerializer serializer = CreateSerializer();
            Dictionary<string, object> root = serializer.Deserialize<Dictionary<string, object>>(json);
            if (root == null || !root.ContainsKey("results")) return list;

            List<object> items = AsList(root["results"]);
            for (int i = 0; i < items.Count; i++)
            {
                Dictionary<string, object> item = AsDict(items[i]);
                if (item == null) continue;
                string name = GetString(item, "name");
                if (string.IsNullOrEmpty(name)) continue;
                string admin = GetString(item, "admin1");
                string country = GetString(item, "country");
                double lat = GetDouble(item, "latitude", 0);
                double lon = GetDouble(item, "longitude", 0);
                list.Add(new CityInfo(name, admin, country, lat, lon));
            }
            return list;
        }

        private List<CityInfo> ParseNominatim(string json)
        {
            List<CityInfo> list = new List<CityInfo>();
            JavaScriptSerializer serializer = CreateSerializer();
            List<object> items = serializer.Deserialize<List<object>>(json);
            if (items == null) return list;

            for (int i = 0; i < items.Count; i++)
            {
                Dictionary<string, object> item = AsDict(items[i]);
                if (item == null) continue;
                string displayName = GetString(item, "display_name");
                string name = GetString(item, "name");
                if (string.IsNullOrEmpty(name) && !string.IsNullOrEmpty(displayName))
                {
                    string[] parts = displayName.Split(',');
                    name = parts[0].Trim();
                }
                if (string.IsNullOrEmpty(name)) continue;

                string admin = "";
                string country = "";
                if (!string.IsNullOrEmpty(displayName))
                {
                    string[] parts = displayName.Split(',');
                    if (parts.Length >= 2) admin = parts[1].Trim();
                    if (parts.Length >= 3) country = parts[parts.Length - 1].Trim();
                }

                double lat = GetDouble(item, "lat", 0);
                double lon = GetDouble(item, "lon", 0);
                list.Add(new CityInfo(name, admin, country, lat, lon));
            }
            return list;
        }

        private void MergeUniqueCities(List<CityInfo> target, List<CityInfo> incoming)
        {
            for (int i = 0; i < incoming.Count; i++)
            {
                CityInfo cand = incoming[i];
                bool exists = false;
                for (int j = 0; j < target.Count; j++)
                {
                    CityInfo existing = target[j];
                    if (Math.Abs(existing.Latitude - cand.Latitude) < 0.15 &&
                        Math.Abs(existing.Longitude - cand.Longitude) < 0.15)
                    {
                        exists = true;
                        break;
                    }
                }
                if (!exists)
                {
                    target.Add(cand);
                }
            }
        }

        public async Task<CityInfo> DetectCityByIpAsync()
        {
            try
            {
                string json = await FastClient.GetStringAsync("https://ipwho.is/");
                JavaScriptSerializer serializer = CreateSerializer();
                Dictionary<string, object> root = serializer.Deserialize<Dictionary<string, object>>(json);
                if (root == null) return null;

                bool ok = true;
                if (root.ContainsKey("success") && root["success"] is bool)
                {
                    ok = (bool)root["success"];
                }
                if (!ok) return null;

                string city = GetString(root, "city");
                string region = GetString(root, "region");
                string country = GetString(root, "country");
                double lat = GetDouble(root, "latitude", double.NaN);
                double lon = GetDouble(root, "longitude", double.NaN);
                if (double.IsNaN(lat) || double.IsNaN(lon) || string.IsNullOrEmpty(city))
                {
                    return null;
                }
                return new CityInfo(city, region, country, lat, lon);
            }
            catch
            {
                return null;
            }
        }

        private static int FindCurrentHourIndex(List<object> hTimes, string observedTime)
        {
            if (hTimes == null || hTimes.Count == 0) return 0;
            if (string.IsNullOrEmpty(observedTime) || observedTime.Length < 13) return 0;

            string prefix = observedTime.Substring(0, 13);
            for (int i = 0; i < hTimes.Count; i++)
            {
                string t = ToStringVal(hTimes[i]);
                if (t.StartsWith(prefix))
                {
                    return i;
                }
            }
            return 0;
        }

        private static int ExtractHour(string isoTime, int fallback)
        {
            if (string.IsNullOrEmpty(isoTime)) return fallback;
            int tPos = isoTime.IndexOf('T');
            if (tPos >= 0 && tPos + 3 <= isoTime.Length)
            {
                int hour;
                if (int.TryParse(isoTime.Substring(tPos + 1, 2), out hour))
                {
                    return hour;
                }
            }
            return fallback;
        }

        private static string ExtractTimePart(string isoTime)
        {
            if (string.IsNullOrEmpty(isoTime)) return "";
            int tPos = isoTime.IndexOf('T');
            if (tPos >= 0 && tPos + 6 <= isoTime.Length)
            {
                return isoTime.Substring(tPos + 1, 5);
            }
            return isoTime;
        }

        private static Dictionary<string, object> AsDict(object obj)
        {
            return obj as Dictionary<string, object>;
        }

        private static List<object> AsList(object obj)
        {
            List<object> list = obj as List<object>;
            if (list != null) return list;
            object[] arr = obj as object[];
            if (arr != null) return new List<object>(arr);
            System.Collections.IList ilist = obj as System.Collections.IList;
            if (ilist != null)
            {
                List<object> result = new List<object>(ilist.Count);
                for (int i = 0; i < ilist.Count; i++)
                {
                    result.Add(ilist[i]);
                }
                return result;
            }
            return new List<object>();
        }

        private static object GetObj(Dictionary<string, object> dict, string key)
        {
            if (dict == null || !dict.ContainsKey(key)) return null;
            return dict[key];
        }

        private static string GetString(Dictionary<string, object> dict, string key)
        {
            object obj = GetObj(dict, key);
            return ToStringVal(obj);
        }

        private static double GetDouble(Dictionary<string, object> dict, string key, double fallback)
        {
            return ToDouble(GetObj(dict, key), fallback);
        }

        private static int GetInt(Dictionary<string, object> dict, string key, int fallback)
        {
            return ToInt(GetObj(dict, key), fallback);
        }

        private static string ToStringVal(object obj)
        {
            return obj == null ? "" : obj.ToString();
        }

        private static double ToDouble(object obj, double fallback)
        {
            if (obj == null) return fallback;
            if (obj is double) return (double)obj;
            if (obj is float) return (double)(float)obj;
            if (obj is int) return (double)(int)obj;
            if (obj is long) return (double)(long)obj;
            if (obj is decimal) return (double)(decimal)obj;
            double parsed;
            if (double.TryParse(obj.ToString(), NumberStyles.Float, CultureInfo.InvariantCulture, out parsed))
            {
                return parsed;
            }
            return fallback;
        }

        private static int ToInt(object obj, int fallback)
        {
            if (obj == null) return fallback;
            if (obj is int) return (int)obj;
            if (obj is long) return (int)(long)obj;
            if (obj is double) return (int)Math.Round((double)obj);
            if (obj is decimal) return (int)Math.Round((decimal)obj);
            double d = ToDouble(obj, double.NaN);
            if (!double.IsNaN(d)) return (int)Math.Round(d);
            return fallback;
        }
    }
}
