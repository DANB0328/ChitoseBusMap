using UnityEngine;

namespace ChitoseGame
{
    /// <summary>
    /// 混みぐあいの5段階。バスは乗車率、停留所は待っている人4人ごとに1段階。1＝座席に座れる、2＝ゆったり立てる、3＝少し混み合う、4＝肩がふれあう、5＝かなり混み合う。
    /// </summary>
    public static class Congestion
    {
        public static readonly string[] Labels = { "座席に座れる", "ゆったり立てる", "少し混み合う", "肩がふれあう", "かなり混み合う" };
        static readonly float[] BusLimits = { .4f, .6f, .8f, 1f };
        public const int PeoplePerLevel = 4;

        /// <summary>バスの乗車率（1で満員）から段階を決める。</summary>
        public static int BusLevel(float load)
        {
            int level = 1;
            foreach (float limit in BusLimits) if (load > limit) level++;
            return level;
        }

        /// <summary>1〜4人で1、5〜8人で2、…、17人以上で5。だれもいなければ0。</summary>
        public static int WaitingLevel(int people) => Mathf.Clamp((people + PeoplePerLevel - 1) / PeoplePerLevel, 0, 5);
    }
}
