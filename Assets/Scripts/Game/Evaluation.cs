using System.Linq;

namespace ChitoseGame
{
    /// <summary>
    /// 12か月後の評価。満足度と公平性は1年の平均、継続性と財政は最後の月の値。
    /// 4つすべてが合格点以上ならクリア。
    /// </summary>
    public sealed class Evaluation
    {
        public readonly float fairness, continuity, satisfaction, finance, passScore;
        public bool Cleared => new[] { fairness, continuity, satisfaction, finance }.All(Passed);
        public bool Passed(float score) => score >= passScore;

        public Evaluation(CityDefinition city, GameState state)
        {
            var last = state.history[state.history.Count - 1];
            passScore = city.simulation.passScore;
            fairness = state.history.Average(r => r.fairness);
            satisfaction = state.history.Average(r => r.satisfaction);
            continuity = last.continuity;
            finance = last.finance;
        }
    }
}
