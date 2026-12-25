using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace ChitoseGame
{
    public enum FacilityType { Airport, Station, Hotel, Hospital, Shop, Factory, Base, Park }

    /// <summary>
    /// ゲーム中に変わらない設定。どのステージもここの初期値から始まる。
    /// 数値の調整は Assets/Data/ChitoseCity.asset をInspectorで開いて行う。
    /// </summary>
    [CreateAssetMenu(menuName = "Chitose/City Definition")]
    public sealed class CityDefinition : ScriptableObject
    {
        [Header("期間（1ターン＝1か月）")]
        public int turnCount = 12;
        [Tooltip("1ターン目の月。仮の値")] public int firstMonth = 1;

        [Header("運行時間（早番・遅番の2交代）")]
        public int serviceStartHour = 6;
        public int serviceEndHour = 22;
        [Tooltip("バスもタクシーも1台につき2人")] public int driversPerVehicle = 2;

        [Header("バス")]
        [Tooltip("仮の値")] public int initialBusCount = 12;
        public FareSetting busFare = new FareSetting();

        [Header("タクシー")]
        public int taxiCount = 50;
        [Tooltip("初乗り運賃")] public FareSetting taxiFare = new FareSetting();

        [Header("お金（仮の値）")]
        public int initialBusWagePerHour = 1500;
        public int initialTaxiWagePerHour = 1500;

        [Header("時給（仮の値）")]
        [Tooltip("オフにすると、プレイヤーは時給を変えられない")] public bool playerCanChangeWage = true;
        public int minWagePerHour = 1200;
        public int maxWagePerHour = 2000;

        [Header("1か月の計算")]
        public SimulationSettings simulation = new SimulationSettings();

        public List<AreaDefinition> areas = new List<AreaDefinition>();
        [Tooltip("電車の本数は固定。プレイヤーは変えられない")]
        public List<StationDefinition> stations = new List<StationDefinition>();
        public List<FacilityDefinition> facilities = new List<FacilityDefinition>();
        [Tooltip("操作できるもの、最初のお金、おすすめの有無がステージごとに違う")]
        public List<StageDefinition> stages = new List<StageDefinition>();
        [Tooltip("決まった月に起きること（効果の大きさは仮の値）")]
        public List<EventDefinition> events = new List<EventDefinition>();

        public int ServiceHours => serviceEndHour - serviceStartHour;
        public bool IsWage(int yen) => yen >= minWagePerHour && yen <= maxWagePerHour;
        public AreaDefinition Area(string id) => areas.Find(a => a.id == id);
        public StageDefinition Stage(string id) => stages.Find(s => s.id == id);
        public int MonthOf(int turn) => (firstMonth - 1 + turn - 1) % 12 + 1;

        /// <summary>そのターンに始まるできごと。</summary>
        public List<EventDefinition> EventsStarting(int turn) => turn > turnCount ? new List<EventDefinition>() : events.FindAll(e => e.months.Contains(MonthOf(turn)));
        /// <summary>そのターンに効いているできごと。前から続いているものも入る。</summary>
        public List<EventDefinition> EventsAt(int turn) => events.FindAll(e => e.lasting ? Enumerable.Range(1, turn).Any(t => e.months.Contains(MonthOf(t))) : e.months.Contains(MonthOf(turn)));

        /// <summary>設定の間違いを一覧で返す。空なら問題なし。</summary>
        public List<string> Validate()
        {
            var errors = new List<string>();
            void Require(bool ok, string message) { if (!ok) errors.Add(message); }

            Require(turnCount > 0, "ターン数は1以上にしてください");
            Require(firstMonth >= 1 && firstMonth <= 12, "開始月は1〜12にしてください");
            Require(serviceStartHour >= 0 && serviceEndHour <= 24 && ServiceHours > 0, "運行時間が正しくありません");
            Require(driversPerVehicle > 0 && initialBusCount >= 0 && taxiCount >= 0, "台数・人数が正しくありません");
            Require(initialBusWagePerHour > 0 && initialTaxiWagePerHour > 0, "時給は1円以上にしてください");
            Require(minWagePerHour < maxWagePerHour && IsWage(initialBusWagePerHour) && IsWage(initialTaxiWagePerHour), "時給の範囲が正しくありません");
            Require(busFare.IsValid, "バス運賃の範囲が正しくありません");
            Require(taxiFare.IsValid, "タクシー運賃の範囲が正しくありません");
            Require(areas.Count >= 3 && areas.Count <= 4, "エリアは3〜4つにしてください");
            Require(stages.Count > 0, "ステージがありません");

            var ids = new HashSet<string>();
            void RequireId(string id) => Require(!string.IsNullOrEmpty(id) && ids.Add(id), "IDが空か重複しています：" + id);
            foreach (var a in areas)
            {
                RequireId(a.id);
                Require(a.roundTripMinutes > 0, a.displayName + "：1周の時間は1分以上にしてください");
                Require(a.initialBusesPerHour >= 0 && a.initialBusesPerHour <= a.maxBusesPerHour, a.displayName + "：最初の本数が範囲の外です");
                Require(a.dailyTrips >= 0 && a.idealBusesPerHour > 0, a.displayName + "：移動する人数か、ちょうどよい本数が正しくありません");
            }
            foreach (var f in facilities) { RequireId(f.id); Require(Area(f.areaId) != null, f.displayName + "：エリアがありません"); }
            foreach (var s in stations)
            {
                RequireId(s.id);
                Require(facilities.Exists(f => f.id == s.facilityId && f.type == FacilityType.Station), s.id + "：駅の施設がありません");
                Require(s.trainsPerDay > 0 && s.arrivalChance >= 0 && s.arrivalChance <= 1, s.id + "：本数か確率が正しくありません");
                Require(s.minArrivals >= 0 && s.maxArrivals >= s.minArrivals, s.id + "：降りる人数が正しくありません");
            }
            Require(stations.TrueForAll(s => s.waitingTaxis >= 0) && stations.Sum(s => s.waitingTaxis) <= taxiCount, "駅で待つタクシーの合計が、タクシーの台数を超えています");
            foreach (var s in stages)
            {
                RequireId(s.id);
                Require(s.initialFundsYen > 0, s.displayName + "：最初のお金は1円以上にしてください");
                Require(!s.busOnly || busFare.Contains(s.busFareYen) && taxiFare.Contains(s.taxiFareYen) && IsWage(s.wagePerHour), s.displayName + "：固定する運賃か時給が範囲の外です");
            }
            foreach (var e in events)
            {
                RequireId(e.id);
                Require(e.months.Length > 0 && e.months.All(m => m >= 1 && m <= 12), e.displayName + "：月は1〜12にしてください");
                Require(string.IsNullOrEmpty(e.areaId) || Area(e.areaId) != null, e.displayName + "：エリアがありません");
                Require(e.busCut >= 0 && e.busCut < 1 && e.trainCut >= 0 && e.trainCut < 1 && e.demandRise > -1 && e.taxiRise > -1, e.displayName + "：効果の大きさが正しくありません");
            }
            return errors;
        }
    }

    [Serializable]
    public sealed class FareSetting
    {
        public int initialYen, minYen, maxYen;
        public bool Contains(int yen) => yen >= minYen && yen <= maxYen;
        public bool IsValid => minYen >= 0 && maxYen >= minYen && Contains(initialYen);
    }

    [Serializable]
    public sealed class AreaDefinition
    {
        public string id, displayName;
        public double latitude, longitude;
        [Tooltip("バスがエリアを1周する時間（分）")] public int roundTripMinutes;
        public int initialBusesPerHour, maxBusesPerHour;
        [Tooltip("1日に移動したい人の数（電車で来た人を除く）")] public int dailyTrips = 500;
        [Tooltip("住民がちょうどよいと感じる1時間の本数")] public float idealBusesPerHour = 4;
        [Tooltip("移動したい人が1か月に増える割合")] public float monthlyGrowth;
        [TextArea] public string note;

        /// <summary>1時間にこの本数を走らせるのに必要な台数。</summary>
        public int BusesNeeded(int busesPerHour) => (busesPerHour * roundTripMinutes + 59) / 60;
    }

    [Serializable]
    public sealed class StationDefinition
    {
        public string id, facilityId;
        [Tooltip("6〜21時台に着く電車の本数（固定）")] public int trainsPerDay;
        [Range(0, 1), Tooltip("電車1本ごとに、市外から来た人が降りる確率")] public float arrivalChance;
        public int minArrivals, maxArrivals;
        [Tooltip("だれも利用しないときに、駅で待っているタクシーの台数。残りは町中を走る")] public int waitingTaxis;
        [TextArea] public string note;
    }

    [Serializable]
    public sealed class FacilityDefinition
    {
        public string id, displayName, areaId;
        public FacilityType type;
        public double latitude, longitude;
        [Tooltip("位置の出典")] public string source;
        /// <summary>地図シーンの座標。</summary>
        public Vector2 MapPosition => ChitoseMap.MapView.Project(latitude, longitude);
    }

    [Serializable]
    public sealed class StageDefinition
    {
        public string id, displayName;
        public long initialFundsYen = 100000000;
        [Tooltip("オンにすると、おすすめと、点数・収支の予想を出す")] public bool hints;
        [Tooltip("オンにすると、変えられるのはバスの本数だけ。運賃と時給は下の値に固定する")] public bool busOnly;
        public int busFareYen, taxiFareYen, wagePerHour;
    }

    [Serializable]
    public sealed class EventDefinition
    {
        public string id, displayName;
        [Tooltip("画面に出す説明")] public string effect;
        [Tooltip("起きる月")] public int[] months = new int[0];
        [Tooltip("オンにすると、起きた月からあともずっと続く")] public bool lasting;
        [Tooltip("利用者が増えるエリア。空なら全エリア")] public string areaId;
        [Tooltip("移動したい人が増える割合")] public float demandRise;
        [Tooltip("遅れや運休で、走れなくなるバスの割合")] public float busCut;
        [Tooltip("運休する電車の割合")] public float trainCut;
        [Tooltip("電車の遅れ（分）。地図の表示だけに使う")] public int trainDelayMinutes;
        [Tooltip("タクシーに乗りたい人が増える割合")] public float taxiRise;
    }
}
