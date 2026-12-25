using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace ChitoseGame
{
    /// <summary>
    /// 町を走る乗り物と、停留所で待つ人。今の計画の予想を見せるための表示で、点数やお金には影響しない。
    /// </summary>
    public sealed class TownTraffic
    {
        const float TaxiSpeed = 5; // 1分に500m
        const float MaxOccupied = .7f;
        const float StopMinutes = .5f; // バスが停留所に止まる時間
        const int HubWeight = 3; // 駅と空港の停留所は、ほかの停留所の3倍の人が使う
        public sealed class Bus { public string areaId; public Vector2 position; public int level; }
        public sealed class Taxi { public Vector2 position; public bool occupied; internal TownPaths.TaxiRoad road; internal float distance; }
        public sealed class Train { public TrainType type; public Vector2 position; public int level; }
        public sealed class Arrival { public int station; public int people; }

        public readonly TownPaths paths;
        public readonly List<Bus> buses = new List<Bus>();
        public readonly List<Taxi> taxis = new List<Taxi>();
        public readonly List<Train> trains = new List<Train>();
        /// <summary>前の更新のあとに駅へ着いて、人が降りた電車。</summary>
        public readonly List<Arrival> arrivals = new List<Arrival>();
        public float Minute { get; private set; }

        /// <summary>エリアの一周の、停留所ごとに待っている人数。</summary>
        readonly Dictionary<string, float[]> waiting;
        bool warm;
        readonly CityDefinition city;
        readonly System.Random random;
        readonly Dictionary<string, List<TownPaths.TaxiRoad>> roadsFrom;

        public TownTraffic(CityDefinition city, TownPaths paths, int seed, float startMinute = 8 * 60)
        {
            this.city = city;
            this.paths = paths;
            random = new System.Random(seed);
            roadsFrom = paths.taxis.GroupBy(r => r.from).ToDictionary(g => g.Key, g => g.ToList());
            waiting = paths.buses.ToDictionary(b => b.areaId, b => new float[b.stops.Length]);
            Minute = startMinute;
        }

        /// <summary>時刻を進める。plan は今の計画の予想（CityGame.Forecast）。</summary>
        public void Advance(GameState state, TurnResult plan, float minutes)
        {
            if (!warm)
            {
                // 始まってすぐ、だれも待っていない町にならないように、2時間前から人を並ばせる。
                warm = true;
                float now = Minute;
                for (Minute = now - 120; Minute < now;) { Minute++; MoveBuses(state, plan, 1); }
            }
            float before = Minute, start = city.serviceStartHour * 60, end = city.serviceEndHour * 60;
            Minute += minutes;
            if (Minute >= end)
            {
                Minute = start + (Minute - end) % (end - start);
                before = start;
                foreach (var w in waiting.Values) Array.Clear(w, 0, w.Length);
            }
            MoveBuses(state, plan, minutes);
            MoveTaxis(state, plan, minutes);
            MoveTrains(before);
        }

        /// <summary>1日の平均を1とした、今の時間帯の混み方。朝夕の2時間ずつが混む。</summary>
        public float Rush
        {
            get
            {
                float peak = city.simulation.peakFactor, hour = Minute / 60;
                return hour >= 7 && hour < 9 || hour >= 17 && hour < 19 ? peak : (city.ServiceHours - 4 * peak) / (city.ServiceHours - 4);
            }
        }

        /// <summary>同じ名前の停留所で待っている人の合計。areaId を渡すと、そのエリアのバスを待つ人だけ。</summary>
        public int WaitingAt(string stop, string areaId = null)
        {
            float people = 0;
            foreach (var line in paths.buses)
                if (areaId == null || line.areaId == areaId)
                    for (int i = 0; i < line.names.Length; i++)
                        if (line.names[i] == stop) people += waiting[line.areaId][i];
            return (int)people;
        }

        public int BusiestStop(string areaId) => paths.buses.First(b => b.areaId == areaId).names.Distinct().Max(n => WaitingAt(n, areaId));
        public int BusLevel(string areaId) { var bus = buses.Find(b => b.areaId == areaId); return bus == null ? 0 : bus.level; }

        void MoveBuses(GameState state, TurnResult plan, float minutes)
        {
            buses.Clear();
            int needed = state.areas.Sum(a => city.Area(a.areaId).BusesNeeded(a.busesPerHour)), operable = state.bus.Operable(city.driversPerVehicle);
            float running = needed == 0 ? 0 : Mathf.Min(1, (float)operable / needed);
            foreach (var service in state.areas)
            {
                var area = city.Area(service.areaId);
                var line = paths.buses.First(b => b.areaId == area.id);
                var result = plan.areas.Find(a => a.areaId == area.id);
                float load = result.crowding * Rush / city.simulation.peakFactor;
                Arrive(line, result, minutes);
                int count = Mathf.RoundToInt(area.BusesNeeded(service.busesPerHour) * running);
                float round = area.roundTripMinutes * line.lines;
                for (int i = 0; i < count; i++)
                {
                    float at = Mathf.Repeat(Minute + round * i / count, round);
                    PickUp(line, round, at, minutes, load);
                    buses.Add(new Bus { areaId = area.id, position = line.Path.Position(BusDistance(line, round, at)), level = Congestion.BusLevel(load) });
                }
            }
        }

        /// <summary>停留所に人が来る。バスをあきらめる人も、しばらくは待っている。</summary>
        void Arrive(TownPaths.BusLine line, AreaResult result, float minutes)
        {
            float perMinute = (result.busRiders + result.gaveUp) / city.ServiceHours / 60 * Rush, total = line.names.Sum(Weight);
            var people = waiting[line.areaId];
            for (int i = 0; i < people.Length; i++) people[i] += perMinute * minutes * Weight(line.names[i]) / total;
        }

        static int Weight(string stop) => stop.Contains("駅") && !stop.Contains("駐屯") || stop.Contains("空港") ? HubWeight : 1;

        /// <summary>一周の中で、その停留所に着く時刻。</summary>
        static float ArrivalMinute(TownPaths.BusLine line, float round, int stop) => line.stops[stop] / line.Path.Length * (round - line.stops.Length * StopMinutes) + stop * StopMinutes;

        void PickUp(TownPaths.BusLine line, float round, float at, float minutes, float load)
        {
            for (int i = 0; i < line.stops.Length; i++)
            {
                if (Mathf.Repeat(at - ArrivalMinute(line, round, i), round) >= minutes) continue;
                // 満員なら、乗れない人が残る。
                waiting[line.areaId][i] *= load <= 1 ? 0 : 1 - 1 / load;
            }
        }

        /// <summary>バスは停留所ごとに止まる。それ以外は一定の速さで走る。</summary>
        public static float BusDistance(TownPaths.BusLine line, float round, float at)
        {
            float speed = line.Path.Length / (round - line.stops.Length * StopMinutes);
            for (int i = line.stops.Length - 1; i >= 0; i--)
            {
                float since = at - ArrivalMinute(line, round, i);
                if (since >= 0) return line.stops[i] + Mathf.Max(0, since - StopMinutes) * speed;
            }
            return 0;
        }

        void MoveTaxis(GameState state, TurnResult plan, float minutes)
        {
            int count = state.taxi.Operable(city.driversPerVehicle);
            if (taxis.Count > count) taxis.RemoveRange(count, taxis.Count - count);
            while (taxis.Count < count)
            {
                var taxi = new Taxi { road = paths.taxis[random.Next(paths.taxis.Length)] };
                taxi.distance = (float)random.NextDouble() * taxi.road.Path.Length;
                taxi.occupied = random.NextDouble() < Occupancy(state, plan);
                taxis.Add(taxi);
            }
            foreach (var t in taxis)
            {
                t.distance += minutes * TaxiSpeed;
                if (t.distance >= t.road.Path.Length)
                {
                    var next = roadsFrom[t.road.to];
                    t.road = next[random.Next(next.Count)];
                    t.distance = 0;
                    t.occupied = random.NextDouble() < Occupancy(state, plan);
                }
                t.position = t.road.Path.Position(t.distance);
            }
        }

        /// <summary>乗客を乗せている割合。運ぶ人数 ÷ 運べる人数で決まる。迎えに行く間は空車なので、忙しくても7割まで。</summary>
        float Occupancy(GameState state, TurnResult plan)
        {
            float capacity = state.taxi.Operable(city.driversPerVehicle) * city.simulation.taxiTripsPerDay;
            return capacity <= 0 ? 0 : MaxOccupied * Mathf.Clamp01(plan.areas.Sum(a => a.taxiRiders) / capacity);
        }

        void MoveTrains(float before)
        {
            trains.Clear();
            arrivals.Clear();
            foreach (var t in paths.trains)
            {
                if (t.Position(paths.Rail(t.line), Minute, out float distance)) trains.Add(new Train { type = t.Type, position = paths.Rail(t.line).Path.Position(distance), level = t.Crowding(Minute) });
                for (int i = 0; i < t.minutes.Length; i++)
                {
                    // 新千歳空港から出る電車では、だれも降りない。
                    if (t.minutes[i] <= before || t.minutes[i] > Minute || t.toSapporo && t.stations[i] == 3) continue;
                    var station = city.stations[t.stations[i]];
                    if (random.NextDouble() < station.arrivalChance) arrivals.Add(new Arrival { station = t.stations[i], people = random.Next(station.minArrivals, station.maxArrivals + 1) });
                }
            }
        }
    }
}
