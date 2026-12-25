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
        const float ShortestTrip = 3; // 300m以内の場所へは、タクシーに乗らない
        const float DepartMinutes = .4f; // 続けて出るタクシーの間隔
        const float StopMinutes = .5f; // バスが停留所に止まる時間
        const int HubWeight = 3; // 駅と空港の停留所は、ほかの停留所の3倍の人が使う
        public sealed class Bus { public string areaId; public Vector2 position; public int level; }
        /// <summary>station は待機する駅の番号。駅の数と同じなら、町中を走り続ける車。</summary>
        public sealed class Taxi { public int station; public Vector2 position; public bool occupied; internal TownPaths.TaxiRoad road; internal float distance; public bool Waiting => road == null; }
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
        int eventTurn;
        List<EventDefinition> events;
        readonly CityDefinition city;
        readonly System.Random random;
        readonly Dictionary<string, List<TownPaths.TaxiRoad>> roadsFrom;
        readonly Dictionary<(string, string), TownPaths.TaxiRoad> ways = new Dictionary<(string, string), TownPaths.TaxiRoad>();
        /// <summary>タクシーに乗りたい人。駅ごとと、最後に町中。</summary>
        readonly float[] customers;

        public TownTraffic(CityDefinition city, TownPaths paths, int seed, float startMinute = 8 * 60)
        {
            this.city = city;
            this.paths = paths;
            random = new System.Random(seed);
            roadsFrom = paths.taxis.GroupBy(r => r.from).ToDictionary(g => g.Key, g => g.ToList());
            waiting = paths.buses.ToDictionary(b => b.areaId, b => new float[b.stops.Length]);
            customers = new float[city.stations.Count + 1];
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
            MoveTrains(state, before);
            MoveTaxis(state, plan, minutes);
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
            float slow = 1;
            foreach (var e in Events(state)) slow /= 1 - e.busCut;
            foreach (var service in state.areas)
            {
                var area = city.Area(service.areaId);
                var line = paths.buses.First(b => b.areaId == area.id);
                var result = plan.areas.Find(a => a.areaId == area.id);
                float load = result.crowding * Rush / city.simulation.peakFactor;
                Arrive(line, result, minutes);
                int count = Mathf.RoundToInt(area.BusesNeeded(service.busesPerHour) * running);
                float round = area.roundTripMinutes * line.lines * slow; // 雪の日は、1周に時間がかかる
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

        /// <summary>動かせる台数を、駅の待機と町中に同じ割合で分ける。端数は、あまりの大きい所から1台ずつ足す。</summary>
        public static int[] ShareTaxis(CityDefinition city, int count)
        {
            var full = city.stations.Select(s => s.waitingTaxis).ToList();
            if (city.taxiCount == 0) return new int[full.Count + 1];
            full.Add(city.taxiCount - full.Sum()); // 最後は町中を走るタクシー
            var share = full.Select(n => n * count / city.taxiCount).ToArray();
            foreach (int i in Enumerable.Range(0, full.Count).OrderByDescending(i => full[i] * count % city.taxiCount).Take(count - share.Sum()).ToList()) share[i]++;
            return share;
        }

        /// <summary>駅で客を待っているタクシーの数。</summary>
        public int TaxisWaitingAt(int station) => taxis.Count(t => t.station == station && t.Waiting);

        void MoveTaxis(GameState state, TurnResult plan, float minutes)
        {
            var share = ShareTaxis(city, state.taxi.Operable(city.driversPerVehicle));
            float perMinute = plan.areas.Sum(a => a.taxiRiders) / city.ServiceHours / 60 * Rush;
            for (int group = 0; group < share.Length; group++)
            {
                Resize(group, share[group]);
                // 客は、タクシーの多い場所ほど多い。つかまらない客は、その場所の台数分までしか待たない。
                customers[group] = Mathf.Min(share[group], customers[group] + perMinute * minutes * share[group] / Mathf.Max(1, share.Sum()));
            }
            foreach (var t in taxis) Drive(t, minutes);
            foreach (var a in arrivals) Depart(a);
        }

        void Resize(int group, int count)
        {
            var mine = taxis.Where(t => t.station == group).ToList();
            // 減らすときは、待っている車、空車の順に選ぶ。
            foreach (var t in mine.OrderBy(t => t.Waiting ? 0 : t.occupied ? 2 : 1).Take(Mathf.Max(0, mine.Count - count)).ToList()) taxis.Remove(t);
            for (int i = mine.Count; i < count; i++)
            {
                var taxi = new Taxi { station = group };
                if (group < city.stations.Count) taxi.position = StandPosition(group);
                else
                {
                    taxi.road = paths.taxis[random.Next(paths.taxis.Length)];
                    taxi.distance = (float)random.NextDouble() * taxi.road.Path.Length;
                    taxi.position = taxi.road.Path.Position(taxi.distance);
                }
                taxis.Add(taxi);
            }
        }

        public Vector2 StandPosition(int station) => roadsFrom[city.stations[station].facilityId][0].Path.Position(0);

        void Drive(Taxi t, float minutes)
        {
            if (t.Waiting) return;
            t.distance += minutes * TaxiSpeed;
            if (t.distance >= t.road.Path.Length)
            {
                string here = t.road.to;
                t.distance = 0;
                t.occupied = false;
                if (t.station < city.stations.Count) t.road = WayTo(here, city.stations[t.station].facilityId); // 駅のタクシーは、客を降ろすと駅へ戻る
                else
                {
                    var next = roadsFrom[here];
                    t.road = next[random.Next(next.Count)];
                    if (customers[t.station] >= 1) { customers[t.station]--; t.occupied = true; }
                }
            }
            t.position = t.Waiting ? StandPosition(t.station) : t.road.Path.Position(t.distance);
        }

        /// <summary>電車から降りた人が、待っているタクシーに乗って町へ出る。1組で1台。</summary>
        void Depart(Arrival arrival)
        {
            var roads = roadsFrom[city.stations[arrival.station].facilityId].Where(r => r.Path.Length > ShortestTrip).ToList();
            int count = Mathf.Min(arrival.people, (int)customers[arrival.station]), order = 0;
            foreach (var t in taxis.Where(t => t.station == arrival.station && t.Waiting).Take(count).ToList())
            {
                customers[arrival.station]--;
                t.road = roads[random.Next(roads.Count)];
                t.distance = -order++ * TaxiSpeed * DepartMinutes; // 1台ずつ順に出る
                t.occupied = true;
            }
        }

        /// <summary>目的地までの一番短い行き方の、最初の道。着いていれば null。</summary>
        TownPaths.TaxiRoad WayTo(string from, string to)
        {
            if (from == to) return null;
            if (ways.TryGetValue((from, to), out var way)) return way;
            var length = new Dictionary<string, float> { [from] = 0 };
            var first = new Dictionary<string, TownPaths.TaxiRoad>();
            var open = new List<string> { from };
            while (open.Count > 0)
            {
                string at = open.OrderBy(n => length[n]).First();
                open.Remove(at);
                if (at == to) return ways[(from, to)] = first[at];
                foreach (var r in roadsFrom[at])
                {
                    float total = length[at] + r.Path.Length;
                    if (length.TryGetValue(r.to, out float known) && known <= total) continue;
                    length[r.to] = total;
                    first[r.to] = at == from ? r : first[at];
                    if (!open.Contains(r.to)) open.Add(r.to);
                }
            }
            throw new InvalidOperationException("タクシーの道がつながっていません：" + from + "→" + to);
        }

        List<EventDefinition> Events(GameState state)
        {
            if (eventTurn != state.turn) { eventTurn = state.turn; events = city.EventsAt(eventTurn); }
            return events;
        }

        void MoveTrains(GameState state, float before)
        {
            trains.Clear();
            arrivals.Clear();
            float delay = 0, open = 1;
            foreach (var e in Events(state)) { delay += e.trainDelayMinutes; open *= 1 - e.trainCut; }
            for (int n = 0; n < paths.trains.Length; n++)
            {
                var t = paths.trains[n];
                if (n * 37 % 100 >= open * 100) continue; // 運休。毎日同じ便
                if (t.Position(paths.Rail(t.line), Minute - delay, out float distance)) trains.Add(new Train { type = t.Type, position = paths.Rail(t.line).Path.Position(distance), level = t.Crowding(Minute - delay) });
                for (int i = 0; i < t.minutes.Length; i++)
                {
                    // 新千歳空港から出る電車では、だれも降りない。
                    if (t.minutes[i] + delay <= before || t.minutes[i] + delay > Minute || t.toSapporo && t.stations[i] == 3) continue;
                    var station = city.stations[t.stations[i]];
                    if (random.NextDouble() < station.arrivalChance) arrivals.Add(new Arrival { station = t.stations[i], people = random.Next(station.minArrivals, station.maxArrivals + 1) });
                }
            }
        }
    }
}
