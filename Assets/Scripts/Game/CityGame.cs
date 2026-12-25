using System;
using System.Collections.Generic;
using System.Linq;

namespace ChitoseGame
{
    /// <summary>
    /// 決まったルールを守りながら GameState を変える入口。画面はここだけを呼ぶ。
    /// 電車の本数と路線は変えられないので、変えるメソッドは用意しない。
    /// </summary>
    public sealed class CityGame
    {
        public CityDefinition City { get; }
        public GameState State { get; }

        CityGame(CityDefinition city, GameState state) { City = city; State = state; }

        public static CityGame StartNew(CityDefinition city, string stageId, int seed = 0)
        {
            var errors = city.Validate();
            if (errors.Count > 0) throw new InvalidOperationException(string.Join("\n", errors));
            var stage = city.Stage(stageId);
            if (stage == null) throw new ArgumentException("ステージがありません：" + stageId);

            return new CityGame(city, new GameState
            {
                stageId = stageId,
                seed = seed,
                fundsYen = stage.initialFundsYen,
                busFareYen = stage.busOnly ? stage.busFareYen : city.busFare.initialYen,
                taxiFareYen = stage.busOnly ? stage.taxiFareYen : city.taxiFare.initialYen,
                bus = new Fleet { vehicles = city.initialBusCount, drivers = city.initialBusCount * city.driversPerVehicle, wagePerHour = stage.busOnly ? stage.wagePerHour : city.initialBusWagePerHour },
                taxi = new Fleet { vehicles = city.taxiCount, drivers = city.taxiCount * city.driversPerVehicle, wagePerHour = stage.busOnly ? stage.wagePerHour : city.initialTaxiWagePerHour },
                areas = city.areas.Select(a => new AreaService { areaId = a.id, busesPerHour = a.initialBusesPerHour }).ToList()
            });
        }

        /// <summary>保存した状態から再開する。壊れたデータは理由を返して読み込まない。</summary>
        public static bool TryResume(CityDefinition city, GameState state, out CityGame game, out string error)
        {
            game = null;
            error = Check(city, state);
            if (error != null) return false;
            game = new CityGame(city, state);
            return true;
        }

        public StageDefinition Stage => City.Stage(State.stageId);
        public int Month => City.MonthOf(State.turn);
        public int BusesPerHour(string areaId) => State.areas.Find(a => a.areaId == areaId).busesPerHour;
        public int BusesInUse => State.areas.Sum(a => City.Area(a.areaId).BusesNeeded(a.busesPerHour));
        public int BusesFree => State.bus.Operable(City.driversPerVehicle) - BusesInUse;

        public bool SetBusesPerHour(string areaId, int value, out string error)
        {
            if (!CanEdit(out error)) return false;
            var area = City.Area(areaId);
            if (area == null) { error = "エリアがありません：" + areaId; return false; }
            if (value < 0 || value > area.maxBusesPerHour) { error = "1時間の本数は0〜" + area.maxBusesPerHour + "本です"; return false; }

            var service = State.areas.Find(a => a.areaId == areaId);
            int extra = area.BusesNeeded(value) - area.BusesNeeded(service.busesPerHour);
            // 減らす操作は、台数や運転手が足りなくなっていても必ずできる。
            if (extra > 0 && extra > BusesFree) { error = "バスか運転手が足りません（あと" + (extra - Math.Max(0, BusesFree)) + "台分）"; return false; }
            service.busesPerHour = value;
            return true;
        }

        public bool SetBusFare(int yen, out string error)
        {
            if (!CanEditMoney(out error) || !CheckFare(City.busFare, yen, out error)) return false;
            State.busFareYen = yen;
            return true;
        }

        public bool SetTaxiFare(int yen, out string error)
        {
            if (!CanEditMoney(out error) || !CheckFare(City.taxiFare, yen, out error)) return false;
            State.taxiFareYen = yen;
            return true;
        }

        public bool SetBusWage(int yen, out string error) => SetWage(State.bus, yen, out error);
        public bool SetTaxiWage(int yen, out string error) => SetWage(State.taxi, yen, out error);

        bool SetWage(Fleet fleet, int yen, out string error)
        {
            if (!CanEditMoney(out error)) return false;
            if (!City.playerCanChangeWage) { error = "時給は変えられません"; return false; }
            if (!City.IsWage(yen)) { error = "時給は" + City.minWagePerHour + "〜" + City.maxWagePerHour + "円です"; return false; }
            fleet.wagePerHour = yen;
            return true;
        }

        /// <summary>今の計画で1か月進めたときの予想。状態は変えない。</summary>
        public TurnResult Forecast() => MonthSimulator.Run(City, State, null);

        /// <summary>今の計画で1か月進め、運転手と移動する人の増減を反映する。</summary>
        public TurnResult AdvanceMonth()
        {
            if (State.finished) throw new InvalidOperationException("ゲームは終わっています");
            var result = MonthSimulator.Run(City, State, new Random(unchecked(State.seed * 397 + State.turn)));
            State.bus.drivers += result.busDriverChange;
            State.taxi.drivers += result.taxiDriverChange;
            foreach (var area in result.areas)
            {
                // 満足度が高いと利用者が増え、低いと減る。減便が利用者を減らす悪循環になる。
                var service = State.areas.Find(a => a.areaId == area.areaId);
                float mood = Math.Max(-1, Math.Min(1, (area.satisfaction - City.simulation.passScore) / 40));
                float rate = service.demandRate * (1 + City.Area(area.areaId).monthlyGrowth + City.simulation.loyaltyChange * mood);
                service.demandRate = Math.Max(.4f, Math.Min(2, rate));
            }
            EndTurn(result);
            return result;
        }

        /// <summary>今月の結果を記録して次の月へ進む。最後のターンならゲームを終える。</summary>
        public void EndTurn(TurnResult result)
        {
            if (State.finished) throw new InvalidOperationException("ゲームは終わっています");
            result.turn = State.turn;
            State.history.Add(result);
            State.fundsYen += result.incomeYen - result.expenseYen;
            if (State.turn == City.turnCount) State.finished = true;
            else State.turn++;
        }

        bool CanEdit(out string error) { error = State.finished ? "ゲームは終わっています" : null; return error == null; }

        bool CanEditMoney(out string error)
        {
            if (!CanEdit(out error)) return false;
            if (Stage.busOnly) error = Stage.displayName + "では、運賃と時給は変えられません";
            return error == null;
        }

        static bool CheckFare(FareSetting fare, int yen, out string error)
        {
            error = fare.Contains(yen) ? null : "運賃は" + fare.minYen + "〜" + fare.maxYen + "円です";
            return error == null;
        }

        static string Check(CityDefinition city, GameState s)
        {
            if (s == null) return "データがありません";
            if (s.version != GameState.CurrentVersion) return "対応していない版のデータです";
            if (!city.stages.Exists(x => x.id == s.stageId)) return "ステージがありません";
            if (s.turn < 1 || s.turn > city.turnCount) return "ターンが正しくありません";
            if (s.history == null || s.history.Count != (s.finished ? s.turn : s.turn - 1) || s.finished && s.turn != city.turnCount) return "ターンの記録が合いません";
            if (!city.busFare.Contains(s.busFareYen) || !city.taxiFare.Contains(s.taxiFareYen)) return "運賃が範囲の外です";
            foreach (var f in new[] { s.bus, s.taxi })
                if (f == null || f.vehicles < 0 || f.drivers < 0 || !city.IsWage(f.wagePerHour)) return "台数・人数・時給が正しくありません";
            if (s.areas == null || s.areas.Count != city.areas.Count || city.areas.Any(a => s.areas.Count(x => x.areaId == a.id) != 1)) return "エリアが合いません";
            if (s.areas.Any(x => x.busesPerHour < 0 || x.busesPerHour > city.Area(x.areaId).maxBusesPerHour)) return "本数が範囲の外です";
            if (s.areas.Any(x => !(x.demandRate > 0 && x.demandRate <= 2))) return "利用者のデータが正しくありません";
            return null;
        }
    }
}
