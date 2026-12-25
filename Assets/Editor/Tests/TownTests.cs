using System;
using System.Linq;
using ChitoseGame.UI;
using ChitoseMap;
using UnityEditor;
using UnityEngine;

namespace ChitoseGame.Editor
{
    /// <summary>地図を走る乗り物と、混みぐあいの5段階のテスト。</summary>
    public static class TownTests
    {
        [MenuItem("Chitose Game/テスト/町の動き")]
        public static void Run()
        {
            int checks = 0;
            void Check(bool ok, string what) { if (!ok) throw new Exception("町の動きのテスト失敗：" + what); checks++; }

            var city = AssetDatabase.LoadAssetAtPath<CityDefinition>(CityDataBuilder.AssetPath);
            var paths = TownPaths.Load();
            var roads = new RoadNetwork(JsonUtility.FromJson<RoadGraphData>(Resources.Load<TextAsset>("RoadGraph").text));

            foreach (var a in city.areas) Check(paths.buses.Count(b => b.areaId == a.id) == 1, a.displayName + "のバスの道");
            foreach (var path in paths.buses.Select(b => b.Path).Concat(paths.taxis.Select(t => t.Path)))
                for (float d = 0; d < path.Length; d += path.Length / 12)
                    Check(roads.Snap(path.Position(d), .2f, false, out _), "道路から20m以内");
            foreach (var t in paths.taxis) Check(paths.taxis.Any(n => n.from == t.to), "タクシーの次の行き先");
            foreach (var rail in paths.rails)
                for (int i = 0; i < rail.stations.Length; i++)
                    Check(Vector2.Distance(rail.Path.Position(rail.stations[i]), city.facilities.Find(f => f.id == city.stations[i].facilityId).MapPosition) < 2, "駅と線路が200m以内");

            foreach (var t in paths.trains)
            {
                var rail = paths.Rail(t.line);
                for (int i = 0; i < t.minutes.Length; i++)
                    Check(t.Position(rail, t.minutes[i], out float at) && Mathf.Abs(at - rail.stations[t.stations[i]]) < .01f, "時刻どおり駅にいる");
                float last = -1;
                for (float m = t.minutes[0]; m < t.minutes.Last(); m += .25f)
                {
                    t.Position(rail, m, out float at);
                    if (last >= 0) Check(t.toSapporo ? at <= last + .01f : at >= last - .01f, "電車が逆に戻らない");
                    last = at;
                }
            }

            // バス停：公的データの位置から150m以内を通り、停留所で止まる。
            var official = System.IO.File.ReadAllText("Data/BusStops/chitose.json");
            foreach (var line in paths.buses)
            {
                Check(line.names.Length == line.stops.Length && line.lines > 0, "停留所の名前と距離の数");
                Check(Vector2.Distance(line.Path.Position(0), line.Path.Position(line.Path.Length)) < .01f, "一周してつながる");
                float round = city.Area(line.areaId).roundTripMinutes * line.lines;
                for (int i = 0; i < line.stops.Length; i++)
                {
                    var m = System.Text.RegularExpressions.Regex.Match(official, "\"" + line.names[i] + "\": \\{\\s*\"latitude\": ([\\d.]+),\\s*\"longitude\": ([\\d.]+)");
                    Check(m.Success && Vector2.Distance(line.Path.Position(line.stops[i]), MapView.Project(double.Parse(m.Groups[1].Value), double.Parse(m.Groups[2].Value))) < 1.5f, line.names[i] + "の位置");
                }
                int still = 0;
                float previous = 0;
                for (float m = 0; m < round; m += .1f)
                {
                    float at = TownTraffic.BusDistance(line, round, m);
                    Check(at >= previous - .01f && at <= line.Path.Length + .01f, "バスが逆に戻らない");
                    if (m > 0 && at - previous < .0001f) still++;
                    previous = at;
                }
                Check(still >= line.stops.Length * 3, "停留所ごとに止まる");
            }
            Check(paths.trains.All(t => t.crowding.Length == t.minutes.Length && t.crowding.All(c => c >= 1 && c <= 5)), "電車の混みぐあいは1〜5");

            // 同じ種なら同じ動き。表示はゲームの状態を変えない。
            var game = CityGame.StartNew(city, city.stages[0].id, 7);
            var result = game.Forecast();
            string before = JsonUtility.ToJson(game.State);
            TownTraffic one = new TownTraffic(city, paths, 7), two = new TownTraffic(city, paths, 7);
            int arrivals = 0;
            for (int i = 0; i < 1500; i++)
            {
                one.Advance(game.State, result, 1); two.Advance(game.State, result, 1);
                arrivals += one.arrivals.Count;
                Check(one.Minute >= city.serviceStartHour * 60 && one.Minute < city.serviceEndHour * 60, "運行時間の中");
                Check(one.taxis.Select(t => t.position).SequenceEqual(two.taxis.Select(t => t.position)), "同じ種で同じ動き");
            }
            Check(arrivals > 0, "駅で人が降りる");
            Check(JsonUtility.ToJson(game.State) == before, "ゲームの状態が変わらない");
            Check(one.taxis.Any(t => t.occupied) && one.taxis.Any(t => !t.occupied), "乗客ありと空車の両方");

            // 本数と運転手の数が、台数に出る。
            int needed = game.State.areas.Sum(a => city.Area(a.areaId).BusesNeeded(a.busesPerHour));
            Check(one.buses.Count == needed, "計画どおりのバスの台数");
            Check(one.taxis.Count == game.State.taxi.Operable(city.driversPerVehicle), "動かせるタクシーの台数");
            var plan = JsonUtility.FromJson<GameState>(before);
            plan.areas[0].busesPerHour++;
            one.Advance(plan, result, 1);
            Check(one.buses.Count == plan.areas.Sum(a => city.Area(a.areaId).BusesNeeded(a.busesPerHour)) && one.buses.Count > needed, "本数を増やすとバスが増える");

            // タクシー：だれも乗らなければ、駅に決めた台数が待ち、残りは空車で町中を走る。
            var idle = JsonUtility.FromJson<TurnResult>(JsonUtility.ToJson(result));
            foreach (var a in idle.areas) a.taxiRiders = 0;
            var stands = city.stations.Select(s => s.waitingTaxis).ToArray();
            int Out(TownTraffic t) => stands.Sum() - Enumerable.Range(0, stands.Length).Sum(t.TaxisWaitingAt);
            var calm = new TownTraffic(city, paths, 7);
            for (int i = 0; i < 300; i++)
            {
                calm.Advance(game.State, idle, 1);
                for (int s = 0; s < stands.Length; s++) Check(calm.TaxisWaitingAt(s) == stands[s], "だれも乗らないときの駅の台数");
                Check(calm.taxis.Count(t => !t.Waiting) == city.taxiCount - stands.Sum() && calm.taxis.All(t => !t.occupied), "残りは空車で町中を走る");
            }
            // 利用があれば駅から出て、利用がなくなれば全部の駅で元の台数に戻る。
            int most = 0;
            var went = new bool[stands.Length];
            for (int i = 0; i < 300; i++)
            {
                calm.Advance(game.State, result, 1);
                most = Mathf.Max(most, Out(calm));
                for (int s = 0; s < stands.Length; s++) went[s] |= calm.TaxisWaitingAt(s) < stands[s];
            }
            Check(went.All(w => w), "どの駅からもタクシーが出ていく");
            Debug.Log("駅を離れているタクシー：最大" + most + "台");
            for (int i = 0; i < 90; i++) calm.Advance(game.State, idle, 1);
            Check(Out(calm) == 0, "客を降ろすと駅へ戻る");
            for (int n = 0; n <= city.taxiCount; n++)
            {
                var share = TownTraffic.ShareTaxis(city, n);
                Check(share.Sum() == n && Enumerable.Range(0, stands.Length).All(s => Mathf.Abs(share[s] - stands[s] * n / (float)city.taxiCount) < 1), "同じ割合で減らす");
            }

            // 大雪の月は、電車の本数が減る。
            var snow = JsonUtility.FromJson<GameState>(before);
            int Trains(int turn) { snow.turn = turn; var t = new TownTraffic(city, paths, 7); int sum = 0; for (int i = 0; i < 900; i++) { t.Advance(snow, result, 1); sum += t.trains.Count; } return sum; }
            Check(Trains(2) < Trains(5) * .85f, "大雪の月は電車が一部運休する");

            // 本数が多いほど、停留所で待つ人が減る。
            float few = Waiting(game.State), many = Waiting(plan);
            Check(few > many && many > 0, "本数を増やすと待つ人が減る（" + few + "→" + many + "）");
            float Waiting(GameState s)
            {
                var traffic = new TownTraffic(city, paths, 7);
                var r = MonthSimulator.Run(city, s, null);
                int sum = 0;
                for (int i = 0; i < 600; i++) { traffic.Advance(s, r, 1); foreach (var n in paths.buses[0].names.Distinct()) sum += traffic.WaitingAt(n, plan.areas[0].areaId); }
                return sum / 600f;
            }
            plan.taxi.drivers /= 2; plan.bus.drivers = 0;
            one.Advance(plan, result, 1);
            Check(one.buses.Count == 0 && one.taxis.Count == plan.taxi.Operable(city.driversPerVehicle), "運転手が減ると台数も減る");

            float[] loads = { .4f, .6f, .8f, 1f, 1.01f };
            for (int i = 0; i < 5; i++) Check(Congestion.BusLevel(loads[i]) == i + 1, "乗車率の段階");
            int[] people = { 0, 1, 4, 5, 8, 9, 12, 13, 16, 17, 100 }, levels = { 0, 1, 1, 2, 2, 3, 3, 4, 4, 5, 5 };
            for (int i = 0; i < people.Length; i++) Check(Congestion.WaitingLevel(people[i]) == levels[i], people[i] + "人の段階");
            Check(AssetDatabase.LoadAssetAtPath<TownIcons>("Assets/Data/TownIcons.asset").crowding.Length == 5, "混みぐあいのアイコンは5枚");
            Debug.Log("町の動きのテスト：" + checks + "項目すべて成功");
        }
    }
}
