using System;
using UnityEngine;

namespace ChitoseGame
{
    /// <summary>1か月の計算に使う係数。すべて仮の値で、ChitoseCity.asset から調整できる。</summary>
    [Serializable]
    public sealed class SimulationSettings
    {
        public int daysPerMonth = 30;
        [Tooltip("4つの評価の合格点")] public float passScore = 60;

        [Header("利用者")]
        [Range(0, 1), Tooltip("本数と運賃がちょうどよいとき、バスを選ぶ人の割合")] public float busShare = .7f;
        [Range(0, 1), Tooltip("バスに乗らなかった人のうち、タクシーを選ぶ割合")] public float taxiShare = .35f;
        [Range(0, 1), Tooltip("電車で来た人のうち、バスやタクシーを使う割合")] public float arrivalShare = .25f;
        public int busCapacity = 60;
        [Tooltip("混む時間帯は平均の何倍か")] public float peakFactor = 2;
        [Tooltip("タクシー1台が1日に運べる回数")] public int taxiTripsPerDay = 20;

        [Header("満足度")]
        [Tooltip("この待ち時間（分）までは満点")] public float goodWaitMinutes = 5;
        [Tooltip("この待ち時間（分）で0点")] public float badWaitMinutes = 30;
        [Tooltip("満足度が高い町は利用者が増え、低い町は減る（1か月の最大の割合）")] public float loyaltyChange = .05f;

        [Header("継続性")]
        [Tooltip("これより時給が低いと運転手が辞めていく")] public int marketWage = 1600;
        [Tooltip("時給が100円低いとき、1か月に辞める割合")] public float leaveRatePer100Yen = .03f;

        [Header("お金")]
        [Tooltip("定期券や割引を含めた、実際に入る運賃の割合")] public float busFareYield = .7f;
        [Tooltip("初乗りに足される平均の金額")] public int taxiExtraYen = 700;
        public int driverHoursPerMonth = 168;
        [Tooltip("バスが1周するごとの燃料と整備")] public int busCostPerTrip = 2500;
        public int busCostPerMonth = 300000;
        public int taxiCostPerMonth = 250000;
    }
}
