using System.Collections.Generic;
using System.Linq;

namespace ChitoseGame
{
    /// <summary>おすすめ表示の文章。今の計画の予想から、困りそうなことを大事な順に並べる。</summary>
    public static class Advisor
    {
        public static List<string> Advise(CityGame game, TurnResult forecast)
        {
            var tips = new List<string>();
            var city = game.City;
            float pass = city.simulation.passScore;

            if (game.BusesFree < 0) tips.Add("運転手が足りず、予定どおりに走れません。どこかの本数を減らしましょう。");

            var worst = forecast.areas.OrderBy(a => a.satisfaction).First();
            if (worst.satisfaction < pass) tips.Add(city.Area(worst.areaId).displayName + "が不便です。" + Reason(worst, game.Stage.busOnly));

            foreach (var (name, fleet) in new[] { ("バス", game.State.bus), ("タクシー", game.State.taxi) })
                if (fleet.wagePerHour < city.simulation.marketWage) tips.Add(name + "の時給が低く、運転手が辞めていきそうです。");

            if (forecast.projectedFundsYen < 0) tips.Add("このままだと年末にお金が足りません。" + (game.Stage.busOnly ? "本数が多すぎるエリアを減らしましょう。" : "運賃や時給を見直しましょう。"));
            if (tips.Count == 0) tips.Add("よいバランスです。このまま進めてみましょう。");
            return tips;
        }

        static string Reason(AreaResult a, bool busOnly)
        {
            var parts = new[]
            {
                (a.waitScore, "待ち時間が長いので、本数を増やしましょう。"),
                (a.frequencyScore, "バスの本数を増やしましょう。"),
                (a.crowdScore, "バスが混んでいるので、本数を増やしましょう。"),
                (a.fareScore, "運賃を下げると喜ばれます。")
            };
            return parts.Take(busOnly ? 3 : 4).OrderBy(p => p.Item1).First().Item2;
        }
    }
}
