using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace ChitoseGame.Editor
{
    /// <summary>データの土台が、決まったルールどおりかを確かめる。シーンや通常のセーブには触らない。</summary>
    public static class CityDataTests
    {
        static int passed;
        static void Check(bool ok, string label) { if (!ok) throw new Exception("データの検証に失敗：" + label); passed++; }

        [MenuItem("Chitose Game/データの自動検証")]
        public static void Run()
        {
            passed = 0;
            var city = AssetDatabase.LoadAssetAtPath<CityDefinition>(CityDataBuilder.AssetPath);
            Check(city, "設定ファイルがある");
            var before = EditorJsonUtility.ToJson(city);
            Definition(city);
            Timetable(city);
            Stages(city);
            Buses(city);
            Fares(city);
            Turns(city);
            SaveLoad(city);
            Check(EditorJsonUtility.ToJson(city) == before, "遊んでも設定ファイルは変わらない");
            Debug.Log("CHITOSE_CITY_DATA_OK " + passed + "項目");
        }

        static CityGame New(CityDefinition city) => CityGame.StartNew(city, city.stages[1].id); // すべて操作できるステージ

        static void Definition(CityDefinition city)
        {
            Check(city.Validate().Count == 0, "設定に間違いがない");
            Check(city.turnCount == 12, "12ターン");
            Check(city.taxiCount == 50, "タクシー50台");
            Check(city.driversPerVehicle == 2, "1台につき2人");
            Check(city.stations.Count == 4, "電車は4駅");
            int Count(FacilityType t) => city.facilities.Count(f => f.type == t);
            Check(Count(FacilityType.Airport) == 1 && Count(FacilityType.Station) == 4 && Count(FacilityType.Hotel) >= 1 && Count(FacilityType.Hospital) == 2
                && Count(FacilityType.Shop) == 2 && Count(FacilityType.Factory) == 1 && Count(FacilityType.Base) == 3 && Count(FacilityType.Park) == 1, "決まった施設がそろっている");

            var roads = ChitoseMap.Editor.RouteTests.RealRoads();
            foreach (var f in city.facilities) Check(roads.Snap(f.MapPosition, 15, true, out _), f.displayName + "の1.5km以内にバスが通れる道がある");

            var broken = UnityEngine.Object.Instantiate(city);
            broken.facilities[0].areaId = "missing";
            broken.areas[1].id = broken.areas[0].id;
            Check(broken.Validate().Count >= 2, "設定の間違いを見つけられる");
            UnityEngine.Object.DestroyImmediate(broken);
        }

        [Serializable] sealed class Summary { public Line[] stations = null, areas = null; }
        [Serializable] sealed class Line { public string id = ""; public int trains_per_day = 0, round_trip_minutes = 0; public float per_hour = 0; }

        static void Timetable(CityDefinition city)
        {
            var data = JsonUtility.FromJson<Summary>(File.ReadAllText("Data/Timetable/summary.json"));
            Check(data.stations.Length == 4 && data.areas.Length == city.areas.Count, "時刻データの集計がそろっている");
            foreach (var s in data.stations) Check(city.stations.Find(x => x.id == s.id).trainsPerDay == s.trains_per_day, s.id + "の電車の本数が時刻データと同じ");
            foreach (var a in data.areas)
            {
                var area = city.Area(a.id);
                Check(area.roundTripMinutes == a.round_trip_minutes && area.initialBusesPerHour == Mathf.Max(1, Mathf.RoundToInt(a.per_hour)), area.displayName + "の最初の本数と1周の時間が時刻データと同じ");
            }
        }

        static void Stages(CityDefinition city)
        {
            Check(city.stages.Select(s => s.busOnly).SequenceEqual(new[] { true, false, false }), "ステージ1だけがバスのみの操作");
            Check(city.stages.Select(s => s.hints).SequenceEqual(new[] { true, true, false }), "ステージ3だけ、おすすめと予想が出ない");
            foreach (var s in city.stages) Check(CityGame.StartNew(city, s.id).State.fundsYen == s.initialFundsYen, s.displayName + "の最初のお金");

            var g = CityGame.StartNew(city, city.stages[0].id);
            string before = JsonUtility.ToJson(g.State);
            Check(!g.SetBusFare(200, out var error) && error.Contains("変えられません") && !g.SetTaxiFare(600, out _) && !g.SetBusWage(1700, out _) && !g.SetTaxiWage(1700, out _), "ステージ1では運賃と時給を変えられない");
            Check(JsonUtility.ToJson(g.State) == before && g.State.busFareYen == city.stages[0].busFareYen && g.State.bus.wagePerHour == city.stages[0].wagePerHour, "ステージ1の運賃と時給は固定");
            Check(g.SetBusesPerHour(city.areas[0].id, 3, out _), "ステージ1でもバスの本数は変えられる");
        }

        static void Buses(CityDefinition city)
        {
            var g = New(city);
            Check(g.State.bus.drivers == city.initialBusCount * 2 && g.State.taxi.drivers == 100, "最初の運転手は1台につき2人");
            Check(g.BusesFree >= 0, "最初の本数は手持ちのバスで走れる");
            Check(new AreaDefinition { roundTripMinutes = 40 }.BusesNeeded(4) == 3, "必要な台数は切り上げ（40分で毎時4本なら3台）");

            var area = city.areas[0];
            Check(!g.SetBusesPerHour(area.id, -1, out _) && !g.SetBusesPerHour(area.id, area.maxBusesPerHour + 1, out _) && !g.SetBusesPerHour("missing", 1, out _), "範囲外の本数は選べない");
            Check(g.SetBusesPerHour(area.id, 0, out _) && g.BusesPerHour(area.id) == 0, "本数を0にできる");

            g = New(city);
            g.State.bus.drivers = 2 * g.BusesInUse;
            int old = g.BusesPerHour(area.id);
            Check(!g.SetBusesPerHour(area.id, area.maxBusesPerHour, out var error) && error.Contains("足りません") && g.BusesPerHour(area.id) == old, "運転手が足りないと増やせず、本数は元のまま");
            g.State.bus.drivers = 1;
            Check(g.SetBusesPerHour(area.id, old - 1, out _), "運転手が足りなくても減らせる");
            Check(new Fleet { vehicles = 10, drivers = 19 }.Operable(2) == 9, "2人そろわないバスは動かせない");
        }

        static void Fares(CityDefinition city)
        {
            var g = New(city);
            Check(g.SetBusFare(city.busFare.minYen, out _) && g.State.busFareYen == city.busFare.minYen, "バス運賃を変えられる");
            Check(g.SetTaxiFare(city.taxiFare.maxYen, out _) && g.State.taxiFareYen == city.taxiFare.maxYen, "タクシー運賃を変えられる");
            Check(!g.SetBusFare(city.busFare.maxYen + 1, out _) && !g.SetTaxiFare(city.taxiFare.minYen - 1, out _), "範囲外の運賃は選べない");
        }

        static void Turns(CityDefinition city)
        {
            var g = New(city);
            long funds = g.State.fundsYen;
            Check(g.Month == city.firstMonth, "最初の月");
            for (int i = 1; i <= city.turnCount; i++)
            {
                Check(!g.State.finished && g.State.turn == i, i + "ターン目");
                g.EndTurn(new TurnResult { incomeYen = 300, expenseYen = 100 });
            }
            Check(g.State.finished && g.State.history.Count == city.turnCount && g.State.fundsYen == funds + 200 * city.turnCount, "12ターンで終わり、収支が残る");
            Check(g.State.history.All(r => !r.hasFairness), "点数を入れていない月は、公平性なしのまま記録される");
            Check(!g.SetBusFare(city.busFare.initialYen, out _), "終わったあとは変えられない");
            bool stopped = false;
            try { g.EndTurn(new TurnResult()); } catch (InvalidOperationException) { stopped = true; }
            Check(stopped, "13ターン目には進めない");
            Check(CityGame.TryResume(city, g.State, out _, out _), "終わったゲームも読み込める");
        }

        static void SaveLoad(CityDefinition city)
        {
            string folder = Path.Combine(Path.GetTempPath(), "chitose-" + Guid.NewGuid().ToString("N")), path = Path.Combine(folder, "save.json");
            try
            {
                Check(!GameSave.TryLoad(path, city, out _, out _), "セーブがなければ読み込まない");
                var g = New(city);
                g.SetBusesPerHour(city.areas[0].id, 1, out _);
                g.SetBusFare(300, out _);
                g.EndTurn(new TurnResult { incomeYen = 500, satisfaction = 60 });
                GameSave.Save(path, g.State);
                GameSave.Save(path, g.State);
                Check(GameSave.TryLoad(path, city, out var loaded, out _) && JsonUtility.ToJson(loaded.State) == JsonUtility.ToJson(g.State), "保存して同じ状態に戻る");

                foreach (var bad in new Action<GameState>[] { s => s.version = 99, s => s.turn = 13, s => s.busFareYen = 99999, s => s.areas.RemoveAt(0), s => s.areas[0].busesPerHour = -1, s => s.history.Clear(), s => s.stageId = "x" })
                {
                    var copy = JsonUtility.FromJson<GameState>(JsonUtility.ToJson(g.State));
                    bad(copy);
                    GameSave.Save(path, copy);
                    Check(!GameSave.TryLoad(path, city, out _, out var reason) && !string.IsNullOrEmpty(reason), "壊れたデータは理由を出して読み込まない");
                }
                foreach (var text in new[] { "", "not json" })
                {
                    File.WriteAllText(path, text);
                    Check(!GameSave.TryLoad(path, city, out _, out _), "JSONでないファイルは読み込まない");
                }
            }
            finally { if (Directory.Exists(folder)) Directory.Delete(folder, true); }
        }
    }
}
