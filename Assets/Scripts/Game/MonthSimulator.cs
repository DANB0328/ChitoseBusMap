using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace ChitoseGame
{
    /// <summary>
    /// 1か月分の計算。GameState は読むだけで変えない。
    /// random が null のときは平均的な結果（予想）を返す。
    /// </summary>
    public static class MonthSimulator
    {
        public static TurnResult Run(CityDefinition city, GameState state, System.Random random)
        {
            var rule = city.simulation;
            var result = new TurnResult { turn = state.turn };

            // 運転手がそろわず動かせないバスがあると、全エリアが同じ割合で減便になる。
            int needed = state.areas.Sum(a => city.Area(a.areaId).BusesNeeded(a.busesPerHour));
            int operable = state.bus.Operable(city.driversPerVehicle);
            float running = needed == 0 ? 1 : Mathf.Min(1, (float)operable / needed);
            var events = city.EventsAt(state.turn);
            foreach (var e in events) running *= 1 - e.busCut;

            foreach (var service in state.areas)
                result.areas.Add(BusDay(city, state, service, running, Arrivals(city, service.areaId, events, random), events));
            result.arrivals = result.areas.Sum(a => a.arrivals);
            ShareTaxis(city, state, result.areas, events);
            foreach (var a in result.areas) Satisfaction(city, state, a);

            Money(city, state, result, running);
            result.busDriverChange = DriverChange(rule, city.driversPerVehicle, state.bus, random);
            result.taxiDriverChange = DriverChange(rule, city.driversPerVehicle, state.taxi, random);
            Scores(city, state, result);
            return result;
        }

        /// <summary>1日に駅で降りる市外からの人数。電車1本ごとに、降りるかどうかを確率で決める。</summary>
        static float Arrivals(CityDefinition city, string areaId, List<EventDefinition> events, System.Random random)
        {
            float total = 0, open = 1;
            foreach (var e in events) open *= 1 - e.trainCut;
            foreach (var s in city.stations)
            {
                if (city.facilities.Find(f => f.id == s.facilityId).areaId != areaId) continue;
                int trains = Mathf.RoundToInt(s.trainsPerDay * city.simulation.daysPerMonth * open);
                if (random == null) { total += trains * s.arrivalChance * (s.minArrivals + s.maxArrivals) / 2f; continue; }
                for (int i = 0; i < trains; i++)
                    if (random.NextDouble() < s.arrivalChance) total += random.Next(s.minArrivals, s.maxArrivals + 1);
            }
            return total / city.simulation.daysPerMonth;
        }

        static AreaResult BusDay(CityDefinition city, GameState state, AreaService service, float running, float arrivals, List<EventDefinition> events)
        {
            var rule = city.simulation;
            var area = city.Area(service.areaId);
            float perHour = service.busesPerHour * running;
            float demand = area.dailyTrips * service.demandRate + arrivals * rule.arrivalShare;
            foreach (var e in events) if (string.IsNullOrEmpty(e.areaId) || e.areaId == area.id) demand *= 1 + e.demandRise;
            float frequency = Mathf.Clamp01(perHour / area.idealBusesPerHour);

            float wanted = perHour <= 0 ? 0 : demand * rule.busShare * (.35f + .65f * frequency) * FareAppeal(city.busFare, state.busFareYen);
            float seats = perHour * city.ServiceHours * rule.busCapacity / rule.peakFactor;
            float riders = Mathf.Min(wanted, seats);
            return new AreaResult
            {
                areaId = area.id,
                arrivals = arrivals,
                demand = demand,
                busRiders = riders,
                busesPerHour = perHour,
                // 満員で乗れない人がいるほど、次のバスを待つ時間が延びる。
                waitMinutes = perHour <= 0 ? city.ServiceHours * 60 : 30 / perHour * (riders > 0 ? wanted / riders : 1),
                crowding = seats <= 0 ? 0 : wanted / seats
            };
        }

        static void ShareTaxis(CityDefinition city, GameState state, List<AreaResult> areas, List<EventDefinition> events)
        {
            var rule = city.simulation;
            float share = rule.taxiShare * FareAppeal(city.taxiFare, state.taxiFareYen);
            foreach (var e in events) share *= 1 + e.taxiRise;
            share = Mathf.Clamp01(share);
            float wanted = areas.Sum(a => (a.demand - a.busRiders) * share);
            float capacity = state.taxi.Operable(city.driversPerVehicle) * rule.taxiTripsPerDay;
            float served = wanted <= 0 ? 0 : Mathf.Min(1, capacity / wanted);
            foreach (var a in areas)
            {
                a.taxiRiders = (a.demand - a.busRiders) * share * served;
                a.gaveUp = Mathf.Max(0, a.demand - a.busRiders - a.taxiRiders);
            }
        }

        /// <summary>満足度＝本数・待ち時間・混みぐあい・運賃の平均。</summary>
        static void Satisfaction(CityDefinition city, GameState state, AreaResult a)
        {
            var rule = city.simulation;
            a.frequencyScore = 100 * Mathf.Clamp01(a.busesPerHour / city.Area(a.areaId).idealBusesPerHour);
            a.waitScore = 100 * Mathf.InverseLerp(rule.badWaitMinutes, rule.goodWaitMinutes, a.waitMinutes);
            a.crowdScore = a.busesPerHour <= 0 ? 0 : 100 * Mathf.InverseLerp(1.2f, .5f, a.crowding);
            a.fareScore = .7f * FareScore(city.busFare, state.busFareYen) + .3f * FareScore(city.taxiFare, state.taxiFareYen);
            a.satisfaction = (a.frequencyScore + a.waitScore + a.crowdScore + a.fareScore) / 4;
        }

        static void Money(CityDefinition city, GameState state, TurnResult r, float running)
        {
            var rule = city.simulation;
            r.busIncomeYen = Yen(r.areas.Sum(a => a.busRiders) * rule.daysPerMonth * state.busFareYen * rule.busFareYield);
            r.taxiIncomeYen = Yen(r.areas.Sum(a => a.taxiRiders) * rule.daysPerMonth * (state.taxiFareYen + rule.taxiExtraYen));
            r.wageYen = (long)rule.driverHoursPerMonth * (state.bus.drivers * state.bus.wagePerHour + state.taxi.drivers * state.taxi.wagePerHour);
            r.vehicleYen = Yen(state.areas.Sum(a => a.busesPerHour) * running * city.ServiceHours * rule.daysPerMonth * rule.busCostPerTrip)
                + (long)state.bus.vehicles * rule.busCostPerMonth + (long)state.taxi.vehicles * rule.taxiCostPerMonth;
            r.incomeYen = r.busIncomeYen + r.taxiIncomeYen;
            r.expenseYen = r.wageYen + r.vehicleYen;
        }

        static int DriverChange(SimulationSettings rule, int perVehicle, Fleet fleet, System.Random random)
        {
            float change = fleet.drivers * (fleet.wagePerHour - rule.marketWage) / 100f * rule.leaveRatePer100Yen;
            int people = random == null ? Mathf.RoundToInt(change) : Mathf.FloorToInt(change + (float)random.NextDouble());
            return Mathf.Clamp(people, -fleet.drivers, Mathf.Max(0, fleet.vehicles * perVehicle - fleet.drivers));
        }

        static void Scores(CityDefinition city, GameState state, TurnResult r)
        {
            float demand = r.areas.Sum(a => a.demand);
            r.satisfaction = demand <= 0 ? 0 : r.areas.Sum(a => a.satisfaction * a.demand) / demand;
            // 公平性＝一番不便なエリアの満足度。
            r.fairness = r.areas.Min(a => a.satisfaction);
            r.hasFairness = true;
            r.continuity = (Continuity(city, state.bus, r.busDriverChange) + Continuity(city, state.taxi, r.taxiDriverChange)) / 2;

            // 今の赤字（黒字）が続いたとき、年末に残るお金。0円ちょうどで合格点になる。
            long end = state.fundsYen + r.incomeYen - r.expenseYen;
            r.projectedFundsYen = end + (r.incomeYen - r.expenseYen) * (city.turnCount - state.turn);
            float pass = city.simulation.passScore, ratio = (float)r.projectedFundsYen / Mathf.Max(1, city.Stage(state.stageId).initialFundsYen);
            r.finance = Mathf.Clamp(ratio >= 0 ? pass + (100 - pass) * ratio : pass * (1 + ratio), 0, 100);
        }

        /// <summary>継続性＝時給と、1台あたりの運転手の人数。</summary>
        static float Continuity(CityDefinition city, Fleet fleet, int change)
        {
            if (fleet.vehicles == 0) return 100;
            float wage = Mathf.InverseLerp(city.minWagePerHour, city.maxWagePerHour, fleet.wagePerHour);
            float staff = Mathf.InverseLerp(.5f, 1, (float)(fleet.drivers + change) / (fleet.vehicles * city.driversPerVehicle));
            return 100 * (wage + staff) / 2;
        }

        static float FareAppeal(FareSetting fare, int yen) => Mathf.Clamp(1 - .6f * (yen - fare.initialYen) / fare.initialYen, .3f, 1.3f);
        static float FareScore(FareSetting fare, int yen) => 100 * Mathf.InverseLerp(fare.maxYen, fare.minYen, yen);
        static long Yen(float value) => (long)Math.Round(value / 1000d) * 1000;
    }
}
