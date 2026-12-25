using System;
using System.Collections.Generic;

namespace ChitoseGame
{
    /// <summary>ゲーム中に変わる値。このままJSONで保存する。値の変更は CityGame から行う。</summary>
    [Serializable]
    public sealed class GameState
    {
        public const int CurrentVersion = 1;
        public int version = CurrentVersion;
        public string stageId;
        [UnityEngine.Tooltip("1から始まる")] public int turn = 1;
        [UnityEngine.Tooltip("電車で来る人数などの偶然を決める数")] public int seed;
        public bool finished;
        public long fundsYen;
        public int busFareYen, taxiFareYen;
        public Fleet bus = new Fleet(), taxi = new Fleet();
        public List<AreaService> areas = new List<AreaService>();
        public List<TurnResult> history = new List<TurnResult>();
    }

    [Serializable]
    public sealed class Fleet
    {
        public int vehicles, drivers, wagePerHour;
        /// <summary>1台あたりの運転手の人数。継続性の計算に使う。</summary>
        public float DriversPerVehicle => vehicles == 0 ? 0 : (float)drivers / vehicles;
        /// <summary>早番・遅番の運転手がそろい、1日動かせる台数。</summary>
        public int Operable(int driversPerVehicle) => Math.Min(vehicles, drivers / driversPerVehicle);
    }

    [Serializable]
    public sealed class AreaService
    {
        public string areaId;
        public int busesPerHour;
        [UnityEngine.Tooltip("移動したい人の増減。最初は1")] public float demandRate = 1;
    }

    /// <summary>1ターンの結果。点数は0〜100。人数は1日あたり。</summary>
    [Serializable]
    public sealed class TurnResult
    {
        public int turn;
        public long incomeYen, expenseYen;
        public float satisfaction, continuity, finance;
        [UnityEngine.Tooltip("公平性＝一番不便なエリアの満足度")] public bool hasFairness;
        public float fairness;

        public long busIncomeYen, taxiIncomeYen, wageYen, vehicleYen, projectedFundsYen;
        public int busDriverChange, taxiDriverChange;
        public float arrivals;
        public List<AreaResult> areas = new List<AreaResult>();
    }

    [Serializable]
    public sealed class AreaResult
    {
        public string areaId;
        [UnityEngine.Tooltip("減便を反映した、実際の1時間の本数")] public float busesPerHour;
        public float arrivals, demand, busRiders, taxiRiders, gaveUp;
        public float waitMinutes;
        [UnityEngine.Tooltip("混む時間帯の乗車率。1で満員")] public float crowding;
        public float frequencyScore, waitScore, crowdScore, fareScore, satisfaction;
    }
}
