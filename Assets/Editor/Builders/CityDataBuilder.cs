using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace ChitoseGame.Editor
{
    /// <summary>最初の設定ファイルを作る。すでにある場合は、調整した値を守るため何もしない。</summary>
    public static class CityDataBuilder
    {
        public const string AssetPath = "Assets/Data/ChitoseCity.asset";
        // 本数と1周の時間は Data/Timetable/summary.json（Tools/summarize_timetable.py で作る）と同じにする。
        const string AreaNote = "最初の本数と1周の時間は中央バスの平日ダイヤから（1本未満は切り上げ）。中心の位置・人数は仮の値";
        const string TrainNote = "本数はゲーム用簡略ダイヤから。確率と人数は仮の値";
        const string Osm = "OpenStreetMap", Gsi = "国土地理院 住所検索";

        [MenuItem("Chitose Game/初期データを作成")]
        public static void Create()
        {
            if (AssetDatabase.LoadAssetAtPath<CityDefinition>(AssetPath)) { Debug.Log("初期データはすでにあります：" + AssetPath); return; }

            var city = ScriptableObject.CreateInstance<CityDefinition>();
            // 仮の値（運賃の幅とバス運賃）。タクシーの740円は千歳地区の現行上限（初乗り1.4km）。
            city.busFare = new FareSetting { initialYen = 240, minYen = 100, maxYen = 500 };
            city.taxiFare = new FareSetting { initialYen = 740, minYen = 500, maxYen = 1000 };
            city.areas = new List<AreaDefinition>
            {
                Area("area-center", "市街地", 42.8265, 141.6510, 42, 2, 8, 2200, 5, 0),
                Area("area-northwest", "北西部（長都・北信濃）", 42.8450, 141.6330, 50, 1, 6, 1100, 3, 0),
                Area("area-airport", "空港・美々", 42.7920, 141.6850, 65, 1, 6, 750, 3, 0),
                Area("area-east", "東部・郊外（東千歳）", 42.8600, 141.7200, 35, 1, 3, 150, 2, 0),
            };
            city.facilities = new List<FacilityDefinition>
            {
                Facility("airport", "新千歳空港", FacilityType.Airport, "area-airport", 42.786787, 141.6829598, Osm),
                Facility("station-osatsu", "長都駅", FacilityType.Station, "area-northwest", 42.8523649, 141.6227162, Osm),
                Facility("station-chitose", "千歳駅", FacilityType.Station, "area-center", 42.8282573, 141.6518556, Osm),
                Facility("station-minami", "南千歳駅", FacilityType.Station, "area-airport", 42.8085307, 141.6749514, Osm),
                Facility("station-airport", "新千歳空港駅", FacilityType.Station, "area-airport", 42.7878079, 141.6808693, Osm),
                Facility("hotel", "ホテル", FacilityType.Hotel, "area-center", 42.82498, 141.64904, Osm),
                Facility("hospital-city", "市民病院", FacilityType.Hospital, "area-northwest", 42.84361, 141.63841, Gsi),
                Facility("hospital-first", "第一病院", FacilityType.Hospital, "area-center", 42.820576, 141.648682, Gsi),
                Facility("shop-aeon", "イオン", FacilityType.Shop, "area-center", 42.829, 141.64827, Gsi),
                Facility("shop-super", "スーパー", FacilityType.Shop, "area-northwest", 42.84539, 141.64216, Osm),
                Facility("rapidus", "ラピダス", FacilityType.Factory, "area-airport", 42.7866449, 141.7069727, Osm),
                Facility("base-air", "千歳基地", FacilityType.Base, "area-airport", 42.80363, 141.65067, Gsi),
                Facility("base-east", "東千歳駐屯地", FacilityType.Base, "area-east", 42.83422, 141.70647, Gsi),
                Facility("base-north", "北千歳駐屯地", FacilityType.Base, "area-northwest", 42.82701, 141.62194, Gsi),
                Facility("salmon-park", "サーモンパーク", FacilityType.Park, "area-center", 42.83281, 141.65919, Gsi),
            };
            city.stations = new List<StationDefinition>
            {
                Station("jr-osatsu", "station-osatsu", 51, .3f, 1, 5, 5, TrainNote),
                Station("jr-chitose", "station-chitose", 152, .8f, 2, 15, 10, TrainNote),
                Station("jr-minami", "station-minami", 168, .5f, 1, 8, 10, TrainNote),
                Station("jr-airport", "station-airport", 76, .9f, 5, 30, 18, TrainNote),
            };
            city.stages = new List<StageDefinition>
            {
                new StageDefinition { id = "stage-1", displayName = "ステージ1", initialFundsYen = 200000000, hints = true, busOnly = true, busFareYen = 280, taxiFareYen = 640, wagePerHour = 1600 },
                new StageDefinition { id = "stage-2", displayName = "ステージ2", initialFundsYen = 150000000, hints = true },
                new StageDefinition { id = "stage-3", displayName = "ステージ3", initialFundsYen = 100000000 },
            };
            // 効果の大きさは仮の値
            city.events = new List<EventDefinition>
            {
                new EventDefinition { id = "snow-january", displayName = "大雪", effect = "バスが遅れ、走れる本数が1割減る", months = new[] { 1 }, busCut = 0.1f },
                new EventDefinition { id = "snow", displayName = "大雪", effect = "バスが2割減り、電車も一部運休。タクシーの利用が増える", months = new[] { 2, 12 }, busCut = 0.2f, trainCut = 0.3f, taxiRise = 0.3f, trainDelayMinutes = 5 },
                new EventDefinition { id = "transfer", displayName = "転勤の季節", effect = "引っ越しや出張で、全エリアの利用者が2割増える", months = new[] { 3 }, demandRise = 0.2f },
                new EventDefinition { id = "factory", displayName = "工場の稼働", effect = "空港・美々の利用者が3割増える。来月からも続く", months = new[] { 4 }, lasting = true, areaId = "area-airport", demandRise = 0.3f },
            };

            var errors = city.Validate();
            if (errors.Count > 0) throw new InvalidOperationException(string.Join("\n", errors));
            AssetDatabase.CreateAsset(city, AssetPath);
            AssetDatabase.SaveAssets();
            Debug.Log("初期データを作りました：" + AssetPath);
        }

        static AreaDefinition Area(string id, string name, double lat, double lon, int roundTrip, int initial, int max, int trips, float ideal, float growth) =>
            new AreaDefinition { id = id, displayName = name, latitude = lat, longitude = lon, roundTripMinutes = roundTrip, initialBusesPerHour = initial, maxBusesPerHour = max, dailyTrips = trips, idealBusesPerHour = ideal, monthlyGrowth = growth, note = AreaNote };

        static FacilityDefinition Facility(string id, string name, FacilityType type, string area, double lat, double lon, string source) =>
            new FacilityDefinition { id = id, displayName = name, type = type, areaId = area, latitude = lat, longitude = lon, source = source };

        static StationDefinition Station(string id, string facility, int trains, float chance, int min, int max, int taxis, string note) =>
            new StationDefinition { id = id, facilityId = facility, trainsPerDay = trains, arrivalChance = chance, minArrivals = min, maxArrivals = max, waitingTaxis = taxis, note = note };
    }
}
