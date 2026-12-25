using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine.UIElements;

namespace ChitoseGame.UI
{
    /// <summary>1か月の結果と、1年の結果の窓。</summary>
    public sealed class ResultDialog
    {
        readonly VisualElement overlay, body;
        readonly Label title;
        readonly CityDefinition city;

        public ResultDialog(VisualElement root, CityDefinition city)
        {
            this.city = city;
            overlay = root.Q("overlay");
            body = root.Q("dialog-body");
            title = root.Q<Label>("dialog-title");
        }

        public bool IsOpen => !overlay.ClassListContains("hidden");

        public static List<(string name, float value)> Items(TurnResult r) => new List<(string, float)>
        {
            ("公平性", r.fairness), ("継続性", r.continuity), ("満足度", r.satisfaction), ("財政", r.finance)
        };

        void Open(string text) { title.text = text; body.Clear(); overlay.RemoveFromClassList("hidden"); }
        void Close() => overlay.AddToClassList("hidden");

        public void ShowMonth(int month, TurnResult r, TurnResult before, bool last, Action closed)
        {
            Open(month + "月の結果");
            foreach (var e in city.EventsStarting(r.turn)) UiParts.Text(body, "できごと「" + e.displayName + "」　" + e.effect, "bold", "wrap").style.marginBottom = 12;
            var scores = UiParts.Box(body, "row");
            var old = before == null ? null : Items(before);
            var items = Items(r);
            for (int i = 0; i < items.Count; i++) UiParts.Score(scores, items[i].name, items[i].value, city.simulation.passScore, old?[i].value);

            Row("table__head", "エリア（1日あたり）", "移動したい人", "バス", "タクシー", "あきらめた人", "待ち時間", "満足度");
            foreach (var a in r.areas)
            {
                var row = Row(null, city.Area(a.areaId).displayName, UiParts.People(a.demand), UiParts.People(a.busRiders), UiParts.People(a.taxiRiders), UiParts.People(a.gaveUp), UiParts.Wait(a.waitMinutes), (int)a.satisfaction + "点");
                row.Children().Last().AddToClassList(a.satisfaction >= city.simulation.passScore ? "good" : "bad");
            }

            Row("table__head", "お金", "バス運賃", "タクシー運賃", "運転手の給料", "燃料・整備など", "差し引き");
            var money = Row(null, "今月", UiParts.Yen(r.busIncomeYen), UiParts.Yen(r.taxiIncomeYen), UiParts.Yen(-r.wageYen), UiParts.Yen(-r.vehicleYen), UiParts.SignedYen(r.incomeYen - r.expenseYen));
            money.Children().Last().AddToClassList(r.incomeYen >= r.expenseYen ? "good" : "bad");

            UiParts.Text(body, "運転手：バス " + People(r.busDriverChange) + "、タクシー " + People(r.taxiDriverChange) + "　／　電車で来た人：1日 約" + UiParts.People(r.arrivals), "wrap").style.marginTop = 14;
            Buttons().Add(Main(last ? "1年の結果を見る" : "次の月の計画へ", () => { Close(); closed(); }));
        }

        public void ShowFinal(CityGame game, Action retry, Action toTitle)
        {
            var e = new Evaluation(city, game.State);
            Open("1年の結果");
            UiParts.Text(body, e.Cleared ? "クリア！" : "もう少し！", "verdict", e.Cleared ? "good" : "bad");
            UiParts.Text(body, e.Cleared ? "千歳のみんなの足を、1年間守ることができました。" : "4つすべてが" + e.passScore + "点以上になるとクリアです。", "center");

            var scores = UiParts.Box(body, "row");
            scores.style.marginTop = 16;
            UiParts.Score(scores, "公平性", e.fairness, e.passScore);
            UiParts.Score(scores, "継続性", e.continuity, e.passScore);
            UiParts.Score(scores, "満足度", e.satisfaction, e.passScore);
            UiParts.Score(scores, "財政", e.finance, e.passScore);

            Wide(Row("table__head", "評価", "見ていること", "次に試すこと"));
            Explain("公平性", "一番不便なエリアの満足度（1年の平均）", "点数の低いエリアの本数を増やす", e.Passed(e.fairness));
            Explain("継続性", "時給と、運転手の人数（年末）", "時給を上げて、辞める人を減らす", e.Passed(e.continuity));
            Explain("満足度", "本数・待ち時間・混みぐあい・運賃（1年の平均）", "利用者の多いエリアを便利にする", e.Passed(e.satisfaction));
            Explain("財政", "年末に残ったお金（" + UiParts.Yen(game.State.fundsYen) + "）", "運賃を見直し、使いすぎを減らす", e.Passed(e.finance));

            var buttons = Buttons();
            var title = UiParts.Button(buttons, "タイトルへ", toTitle);
            title.name = "to-title";
            title.style.height = 64;
            title.style.marginRight = 16;
            buttons.Add(Main("もう一度、同じステージ", retry));
        }

        void Explain(string name, string what, string next, bool ok)
        {
            var row = Row(null, name, what, ok ? "合格" : next);
            Wide(row);
            row.Children().Last().AddToClassList(ok ? "good" : "bad");
        }

        // 文章の表は、2列目からを広くして左にそろえる。
        static void Wide(VisualElement row)
        {
            foreach (var cell in row.Children().Skip(1)) { cell.style.flexGrow = 6; cell.style.unityTextAlign = UnityEngine.TextAnchor.MiddleLeft; }
        }

        VisualElement Row(string extra, params string[] cells)
        {
            var row = UiParts.Box(body, "table__row");
            if (extra != null) { row.AddToClassList(extra); row.AddToClassList("table"); }
            for (int i = 0; i < cells.Length; i++) UiParts.Text(row, cells[i], i == 0 ? "cell--name" : "cell").AddToClassList("cell");
            return row;
        }

        VisualElement Buttons()
        {
            var row = UiParts.Box(body, "row");
            row.style.justifyContent = Justify.Center;
            row.style.marginTop = 18;
            return row;
        }

        static Button Main(string text, Action action)
        {
            var b = new Button(action) { text = text, name = "dialog-main" };
            b.AddToClassList("button");
            b.AddToClassList("button--main");
            b.style.width = 380;
            return b;
        }

        static string People(int change) => change == 0 ? "変わらず" : change > 0 ? change + "人増えた" : -change + "人辞めた";
    }
}
