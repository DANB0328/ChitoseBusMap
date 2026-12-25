using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace ChitoseGame.Editor
{
    /// <summary>1か月の計算が、リサーチ結果と決まったルールどおりに動くかを確かめる。</summary>
    public static class MonthTests
    {
        static int passed;
        static void Check(bool ok, string label) { if (!ok) throw new Exception("1か月の計算の検証に失敗：" + label); passed++; }
        static CityGame New(CityDefinition city, int seed = 0) => CityGame.StartNew(city, city.stages[1].id, seed); // すべて操作できるステージ
        static AreaResult Of(TurnResult r, string id) => r.areas.Find(a => a.areaId == id);

        [MenuItem("Chitose Game/1か月の計算の自動検証")]
        public static void Run()
        {
            passed = 0;
            var city = AssetDatabase.LoadAssetAtPath<CityDefinition>(CityDataBuilder.AssetPath);
            Effects(city);
            Drivers(city);
            Consistency(city);
            Events(city);
            Difficulty(city);
            Debug.Log("CHITOSE_MONTH_OK " + passed + "項目");
        }

        static void Effects(CityDefinition city)
        {
            string id = city.areas[0].id;
            var normal = New(city).Forecast();

            var fewer = New(city);
            fewer.SetBusesPerHour(id, 1, out _);
            var cut = fewer.Forecast();
            Check(Of(cut, id).busRiders < Of(normal, id).busRiders && Of(cut, id).satisfaction < Of(normal, id).satisfaction, "減便すると利用者と満足度が下がる");
            Check(Of(cut, id).waitMinutes > Of(normal, id).waitMinutes && Of(cut, id).crowding > Of(normal, id).crowding, "減便すると待ち時間と混みぐあいが増える");
            Check(cut.expenseYen < normal.expenseYen, "減便すると支出は減る");

            fewer.SetBusesPerHour(id, 0, out _);
            var none = Of(fewer.Forecast(), id);
            Check(none.busRiders == 0 && none.waitScore == 0 && none.crowdScore == 0 && none.gaveUp > 0, "0本ならバスに乗れず、あきらめる人が出る");

            var cheap = New(city);
            cheap.SetBusFare(city.busFare.minYen, out _);
            var low = cheap.Forecast();
            Check(Of(low, id).fareScore > Of(normal, id).fareScore && low.busIncomeYen < normal.busIncomeYen, "バス運賃を下げると運賃の満足は上がり、収入は減る");
            // 満員だと利用者が増えないので、本数に余裕がある状態で比べる。
            var roomy = New(city);
            roomy.SetBusesPerHour(id, 4, out _);
            var usual = Of(roomy.Forecast(), id);
            roomy.SetBusFare(city.busFare.minYen, out _);
            var busy = Of(roomy.Forecast(), id);
            Check(busy.busRiders > usual.busRiders && busy.crowdScore < usual.crowdScore, "運賃を下げると利用者が増え、バスが混む");
            var taxi = New(city);
            taxi.SetTaxiFare(city.taxiFare.maxYen, out _);
            Check(taxi.Forecast().areas.Sum(a => a.taxiRiders) < normal.areas.Sum(a => a.taxiRiders), "タクシー運賃を上げると乗る人が減る");
            Check(normal.areas.All(a => Mathf.Abs(a.demand - a.busRiders - a.taxiRiders - a.gaveUp) < .01f), "移動したい人の合計が合う");
            Check(normal.incomeYen == normal.busIncomeYen + normal.taxiIncomeYen && normal.expenseYen == normal.wageYen + normal.vehicleYen, "収支の内訳が合う");
            Check(Mathf.Approximately(normal.fairness, normal.areas.Min(a => a.satisfaction)), "公平性は一番不便なエリアの点数");
        }

        static void Drivers(CityDefinition city)
        {
            var low = New(city);
            low.SetBusWage(city.minWagePerHour, out _);
            var high = New(city);
            high.SetBusWage(city.maxWagePerHour, out _);
            Check(low.Forecast().busDriverChange < 0 && high.Forecast().busDriverChange == 0, "時給が低いと運転手が辞め、定員は超えない");
            Check(low.Forecast().continuity < high.Forecast().continuity, "時給が高いほど継続性が上がる");
            Check(!low.SetBusWage(city.minWagePerHour - 1, out _), "範囲外の時給は選べない");

            var half = New(city);
            half.State.bus.drivers = half.BusesInUse; // 使うバス1台につき1人しかいない
            Check(half.Forecast().areas.All(a => a.busesPerHour < half.BusesPerHour(a.areaId)), "運転手が足りないと、全エリアが減便になる");
            Check(half.Forecast().continuity < New(city).Forecast().continuity, "1台あたりの人数が減ると継続性が下がる");
            half.SetBusWage(city.maxWagePerHour, out _);
            Check(half.Forecast().busDriverChange > 0, "時給を上げると運転手が戻る");

            var locked = UnityEngine.Object.Instantiate(city);
            locked.playerCanChangeWage = false;
            Check(!New(locked).SetBusWage(1700, out _), "設定をオフにすると時給を変えられない");
            UnityEngine.Object.DestroyImmediate(locked);
        }

        static void Consistency(CityDefinition city)
        {
            var g = New(city);
            string before = JsonUtility.ToJson(g.State);
            g.Forecast();
            Check(JsonUtility.ToJson(g.State) == before, "予想では状態が変わらない");
            string Play(int seed) { var x = New(city, seed); while (!x.State.finished) x.AdvanceMonth(); x.State.seed = 0; return JsonUtility.ToJson(x.State); }
            Check(Play(5) == Play(5), "同じ条件なら同じ結果になる");
            Check(Play(5) != Play(6), "電車で来る人は毎回変わる");

            foreach (int fare in new[] { 0, 1 })
            foreach (int bus in new[] { 0, 1 })
            foreach (int wage in new[] { 0, 1 })
            {
                var x = New(city, 3);
                x.SetBusFare(fare == 0 ? city.busFare.minYen : city.busFare.maxYen, out _);
                x.SetBusWage(wage == 0 ? city.minWagePerHour : city.maxWagePerHour, out _);
                if (bus == 0) foreach (var a in city.areas) x.SetBusesPerHour(a.id, 0, out _);
                while (!x.State.finished) x.AdvanceMonth();
                foreach (var r in x.State.history)
                    Check(new[] { r.fairness, r.continuity, r.satisfaction, r.finance }.All(s => s >= 0 && s <= 100), "極端な操作でも点数は0〜100");
                Check(CityGame.TryResume(city, JsonUtility.FromJson<GameState>(JsonUtility.ToJson(x.State)), out _, out var error), "極端な操作でもセーブを読める：" + error);
            }
        }

        static void Events(CityDefinition city)
        {
            var none = UnityEngine.Object.Instantiate(city);
            none.events.Clear();
            TurnResult At(CityDefinition c, int month) { var g = New(c); g.State.turn = month; return g.Forecast(); }
            for (int month = 1; month <= 12; month++)
            {
                TurnResult with = At(city, month), without = At(none, month);
                float buses = with.areas.Sum(a => a.busesPerHour) / without.areas.Sum(a => a.busesPerHour);
                Check(Mathf.Approximately(buses, month == 1 ? .9f : month == 2 || month == 12 ? .8f : 1), month + "月のバスの本数");
                Check(month == 2 || month == 12 ? with.arrivals < without.arrivals : Mathf.Approximately(with.arrivals, without.arrivals), month + "月に電車で来る人");
                foreach (var a in city.areas)
                {
                    if (month == 2 || month == 12) continue; // 電車で来る人も減るので、ほかの月だけ比べる
                    float rise = Of(with, a.id).demand / Of(without, a.id).demand, want = month == 3 ? 1.2f : month >= 4 && a.id == "area-airport" ? 1.3f : 1;
                    Check(Mathf.Abs(rise - want) < .001f, month + "月の" + a.displayName + "の利用者");
                }
            }
            Check(At(city, 2).satisfaction < At(none, 2).satisfaction, "大雪の月は満足度が下がる");
            Check(city.EventsStarting(12).Count == 1 && city.EventsStarting(13).Count == 0 && city.EventsStarting(5).Count == 0, "できごとの予告");
            UnityEngine.Object.DestroyImmediate(none);
        }

        static void Difficulty(CityDefinition city)
        {
            for (int seed = 0; seed < 10; seed++)
            {
                Check(!Play(city, seed, g => { }).Cleared, "何もしないとクリアできない");
                Check(!Play(city, seed, g => { g.SetBusFare(city.busFare.minYen, out _); g.SetBusWage(city.maxWagePerHour, out _); g.SetTaxiWage(city.maxWagePerHour, out _); }).Cleared, "お金を使いすぎるとクリアできない");
                Check(!Play(city, seed, g => { g.SetBusFare(city.busFare.maxYen, out _); g.SetBusWage(city.minWagePerHour, out _); g.SetTaxiWage(city.minWagePerHour, out _); }).Cleared, "黒字だけを目指してもクリアできない");
            }
            Check(Winners(city).Count > 0, "うまく配分すればクリアできる");
            Check(Winners(city, 1).Count > 0, "1か月目は様子を見ても、2か月目から直せばクリアできる");
        }

        public static Evaluation Play(CityDefinition city, int seed, Action<CityGame> plan, int wait = 0)
        {
            var g = New(city, seed);
            for (int i = 0; i < wait; i++) g.AdvanceMonth();
            plan(g);
            while (!g.State.finished) g.AdvanceMonth();
            return new Evaluation(city, g.State);
        }

        /// <summary>wait か月は何もせず、そのあと同じ計画を続けたとき、クリアできる組み合わせを探す。難しさの調整用。</summary>
        public static List<string> Winners(CityDefinition city, int wait = 0)
        {
            var found = new List<string>();
            foreach (int c in new[] { 2, 3, 4, 5 }) foreach (int n in new[] { 1, 2, 3 }) foreach (int a in new[] { 1, 2, 3 }) foreach (int e in new[] { 1, 2 })
            foreach (int bus in new[] { 200, 240, 280 }) foreach (int taxi in new[] { 640, 740, 840 }) foreach (int wage in new[] { 1500, 1600, 1700 })
            {
                int[] plan = { c, n, a, e };
                if (city.areas.Select((x, i) => x.BusesNeeded(plan[i])).Sum() > city.initialBusCount) continue;
                bool ok = true;
                var result = Play(city, 1, g =>
                {
                    int[] want = { c, n, a, e };
                    for (int i = 0; i < 4; i++) if (want[i] < g.BusesPerHour(city.areas[i].id)) ok &= g.SetBusesPerHour(city.areas[i].id, want[i], out _);
                    for (int i = 0; i < 4; i++) ok &= g.SetBusesPerHour(city.areas[i].id, want[i], out _);
                    g.SetBusFare(bus, out _); g.SetTaxiFare(taxi, out _); g.SetBusWage(wage, out _); g.SetTaxiWage(wage, out _);
                }, wait);
                if (ok && result.Cleared) found.Add($"{c}/{n}/{a}/{e} バス{bus} タクシー{taxi} 時給{wage}：公{result.fairness:0} 継{result.continuity:0} 満{result.satisfaction:0} 財{result.finance:0}");
            }
            return found;
        }
    }
}
