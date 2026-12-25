using System;
using System.Collections.Generic;
using System.Linq;
using ChitoseMap;
using UnityEngine;
using UnityEngine.UIElements;

namespace ChitoseGame.UI
{
    /// <summary>操作画面。値の変更はすべて CityGame に頼み、できない理由があれば画面に出す。</summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class GameScreen : MonoBehaviour
    {
        public CityDefinition city;
        public MapView mapView;
        public TownIcons icons;
        public int fareStep = 20, wageStep = 50;
        [Tooltip("1か月の早送りにかける秒数")] public float runSeconds = 12;
        [Tooltip("早送り中の町の速さ。上げすぎると目が回るので、数倍までにする")] public float runSpeed = 4;

        CityGame game;
        VisualElement root;
        MapPanel map;
        TownLayer town;
        TurnResult plan;
        readonly Dictionary<string, (int bus, int waiting)> shownLevels = new Dictionary<string, (int, int)>();
        ResultDialog dialog;
        HelpDialog help;
        float running = -1; // 早送りを始めてからの秒数。止まっているときは負
        Action refreshRows;

        void Start()
        {
            // このシーンを直接再生したときは、ステージ1を始める。
            if (GameSession.Current == null) GameSession.StartNew(city, city.stages[0].id);
            game = GameSession.Current;
            root = GetComponent<UIDocument>().rootVisualElement;
            map = new MapPanel(root, mapView, city);
            town = new TownLayer(root, city, icons, game.State.seed);
            Legend();
            help = new HelpDialog(root, city);
            dialog = new ResultDialog(root, city);

            root.Q<Button>("next").clicked += NextMonth;
            Toggle("panel-tab", root.Q("panel"), open => open ? "▶" : "◀", true);
            Toggle("legend-toggle", root.Q("legend-body"), open => (open ? "▼" : "▶") + " マークの見方", false);
            Fold("areas", "1. バスの本数（1時間）", () => "", true);
            string locked = game.Stage.busOnly ? "（固定）" : "";
            Fold("fares", "2. 運賃" + locked, () => "バス" + game.State.busFareYen + "円・タクシー" + game.State.taxiFareYen + "円", false);
            Fold("wages", "3. 時給" + locked, () => "バス" + game.State.bus.wagePerHour + "円・タクシー" + game.State.taxi.wagePerHour + "円", false);
            root.Q<Button>("quit").clicked += Quit;
            BuildRows();
            Refresh();
            if (game.State.finished) ShowFinal();
        }

        void LateUpdate()
        {
            if (map == null || !map.Ready) return;
            map.Update();
            town.Update(game.State, plan, Time.deltaTime * (running >= 0 ? runSpeed : 1), map.ZoomSize, map.ToPanel);
            Run();
            foreach (var a in city.areas)
            {
                var now = (town.BusLevel(a.id), town.WaitingLevel(a.id));
                if (shownLevels.TryGetValue(a.id, out var shown) && shown == now) continue;
                shownLevels[a.id] = now;
                map.SetLevels(a.id, icons, now.Item1, now.Item2);
            }
        }

        /// <summary>ボタンを押すたびに、中身を出したり隠したりする。</summary>
        void Toggle(string button, VisualElement content, Func<bool, string> text, bool open)
        {
            var b = root.Q<Button>(button);
            void Set(bool on) { open = on; content.EnableInClassList("hidden", !on); b.text = text(on); }
            b.clicked += () => Set(!open);
            Set(open);
        }

        /// <summary>操作パネルの見出し。閉じている間は、今の値を見出しの右に出す。</summary>
        void Fold(string section, string title, Func<string> now, bool open)
        {
            var header = root.Q<Button>(section + "-fold");
            var mark = UiParts.Text(header, "", "fold__mark");
            UiParts.Text(header, title, "card__title", "grow");
            var value = UiParts.Text(header, "", "fold__now");
            void Show()
            {
                root.Q(section).EnableInClassList("hidden", !open);
                mark.text = open ? "▼" : "▶";
                value.text = open ? "" : now();
            }
            header.clicked += () => { open = !open; Show(); };
            refreshRows += Show;
        }

        /// <summary>左下の説明。アイコンが入ると、丸の代わりにアイコンが出る。</summary>
        void Legend()
        {
            var box = root.Q("legend-body");
            var row = UiParts.Box(box, "legend__row");
            void Item(string style, Texture2D icon, float width, string text)
            {
                var sample = UiParts.Box(row, ("vehicle " + style).Split(' '));
                var image = UiParts.Box(sample, icon ? "vehicle__icon" : "vehicle__icon--plain");
                if (icon) { image.style.backgroundImage = icon; image.style.width = width; image.style.height = width * icon.height / icon.width; }
                UiParts.Text(row, text);
            }
            Item("vehicle--bus", icons.Bus(0), icons.busWidth, "バス");
            Item("vehicle--train", icons.trainRapid, icons.trainWidth, "電車");
            Item("vehicle--taxi", icons.taxiOccupied, icons.taxiWidth, "タクシー（乗客あり）");
            Item("vehicle--taxi vehicle--empty", icons.taxiEmpty, icons.taxiWidth, "タクシー（空車）");
            row = UiParts.Box(box, "legend__row");
            UiParts.Text(row, "停留所の数字は待つ人（4人ごとに1段階）、バスと電車は乗車率");
            for (int from = 1; from <= 5; from += 3)
            {
                row = UiParts.Box(box, "legend__row");
                for (int level = from; level < from + 3 && level <= 5; level++) { TownLayer.Level(row, icons, level); UiParts.Text(row, Congestion.Labels[level - 1]); }
            }
            box.Query().ForEach(e => e.pickingMode = PickingMode.Ignore);
        }

        void BuildRows()
        {
            foreach (var a in city.areas)
            {
                var area = a;
                var row = Stepper(root.Q("areas"), area.id, area.displayName, 1,
                    () => game.BusesPerHour(area.id), v => game.SetBusesPerHour(area.id, v, out var e) ? null : e,
                    v => v + "本", v => AreaHint(area, v), 0, area.maxBusesPerHour);
                row.RegisterCallback<PointerEnterEvent>(_ => map.Focus(area.id, true));
                row.RegisterCallback<PointerLeaveEvent>(_ => map.Focus(area.id, false));
            }
            var fares = root.Q("fares");
            Stepper(fares, "bus-fare", "バス", fareStep, () => game.State.busFareYen, v => game.SetBusFare(v, out var e) ? null : e, v => v + "円", _ => "1回の運賃", city.busFare.minYen, city.busFare.maxYen, !game.Stage.busOnly);
            Stepper(fares, "taxi-fare", "タクシー", fareStep, () => game.State.taxiFareYen, v => game.SetTaxiFare(v, out var e) ? null : e, v => v + "円", _ => "初乗り運賃", city.taxiFare.minYen, city.taxiFare.maxYen, !game.Stage.busOnly);
            var wages = root.Q("wages");
            bool wagesOpen = city.playerCanChangeWage && !game.Stage.busOnly;
            Stepper(wages, "bus-wage", "バス", wageStep, () => game.State.bus.wagePerHour, v => game.SetBusWage(v, out var e) ? null : e, v => v.ToString("#,0") + "円", _ => Drivers(game.State.bus), city.minWagePerHour, city.maxWagePerHour, wagesOpen);
            Stepper(wages, "taxi-wage", "タクシー", wageStep, () => game.State.taxi.wagePerHour, v => game.SetTaxiWage(v, out var e) ? null : e, v => v.ToString("#,0") + "円", _ => Drivers(game.State.taxi), city.minWagePerHour, city.maxWagePerHour, wagesOpen);
        }

        string AreaHint(AreaDefinition area, int perHour) =>
            perHour == 0 ? "バスなし" : "平均の待ち時間 " + UiParts.Wait(30f / perHour) + "・バス" + area.BusesNeeded(perHour) + "台";

        string Drivers(Fleet fleet) => "運転手 " + fleet.drivers + "人／必要 " + fleet.vehicles * city.driversPerVehicle + "人";

        VisualElement Stepper(VisualElement parent, string id, string title, int step, Func<int> get, Func<int, string> set, Func<int, string> format, Func<int, string> hint, int min, int max, bool editable = true)
        {
            var row = UiParts.Box(parent, "item");
            var name = UiParts.Box(row, "item__name");
            UiParts.Text(name, title, "item__title");
            var note = UiParts.Text(name, "", "sub");
            Button Step(string text, string side, int sign)
            {
                var b = new Button(() =>
                {
                    int target = Mathf.Clamp(get() + step * sign, min, max);
                    Refresh(set(target));
                }) { text = text, name = id + side };
                b.AddToClassList("step");
                return b;
            }
            var minus = Step("－", "-minus", -1);
            var value = new Label { name = id + "-value" };
            value.AddToClassList("step__value");
            var plus = Step("＋", "-plus", 1);
            row.Add(minus); row.Add(value); row.Add(plus);
            refreshRows += () =>
            {
                int v = get();
                value.text = format(v);
                note.text = hint(v);
                minus.SetEnabled(editable && !game.State.finished && v > min);
                plus.SetEnabled(editable && !game.State.finished && v < max);
            };
            return row;
        }

        void Refresh(string notice = null)
        {
            refreshRows();
            var state = game.State;
            var forecast = state.finished ? state.history.Last() : game.Forecast();
            plan = forecast;

            root.Q<Label>("stage").text = game.Stage.displayName;
            root.Q<Label>("month").text = game.Month + "月の計画";
            root.Q<Label>("turn").text = state.turn + "／" + city.turnCount + "か月目";
            var dots = root.Q("dots");
            dots.Clear();
            for (int i = 1; i <= city.turnCount; i++) UiParts.Box(dots, "dot", i < state.turn ? "dot--done" : i == state.turn ? "dot--now" : "dot--later");
            root.Q<Label>("funds").text = UiParts.Yen(state.fundsYen);
            root.Q<Label>("balance").text = !game.Stage.hints || state.finished ? "" : UiParts.SignedYen(forecast.incomeYen - forecast.expenseYen);

            root.Q("balance-title").EnableInClassList("hidden", !game.Stage.hints || state.finished);
            root.Q<Label>("news-now").text = state.finished ? "" : News("今月", state.turn);
            root.Q<Label>("news-next").text = state.finished ? "" : News("来月", state.turn + 1);

            int free = game.BusesFree;
            var badge = root.Q<Label>("buses");
            badge.text = free >= 0 ? "あと" + free + "台使える" : -free + "台分の運転手が不足";
            badge.EnableInClassList("badge--empty", free == 0);
            badge.EnableInClassList("badge--bad", free < 0);

            var last = state.history.LastOrDefault();
            foreach (var a in city.areas)
            {
                var result = last?.areas.Find(r => r.areaId == a.id);
                bool bad = result != null && result.satisfaction < city.simulation.passScore;
                map.SetArea(a.id, "1時間" + game.BusesPerHour(a.id) + "本" + (result == null ? "" : bad ? "　不満 " + (int)result.satisfaction + "点" : "　満足 " + (int)result.satisfaction + "点"), bad);
            }
            Scores(forecast, last);
            Advice(forecast);
            root.Q<Label>("notice").text = notice ?? "";
            root.Q<Button>("next").text = state.finished ? "1年の結果を見る" : state.turn == city.turnCount ? "最後の1か月を進める" : "この計画で1か月進める";
        }

        string News(string when, int turn)
        {
            var events = city.EventsStarting(turn);
            return events.Count == 0 ? "" : when + "：" + string.Join("／", events.Select(e => e.displayName + "　" + e.effect));
        }

        /// <summary>おすすめが出るステージでは今月の予想、出ないステージでは先月の結果を出す。</summary>
        void Scores(TurnResult forecast, TurnResult last)
        {
            var box = root.Q("scores");
            box.Clear();
            var r = game.Stage.hints && !game.State.finished ? forecast : last;
            if (r == null)
            {
                var card = UiParts.Box(box, "score");
                UiParts.Text(card, "4つの評価（公平性・継続性・満足度・財政）", "bold");
                UiParts.Text(card, "1か月進めると、ここに点数が出ます。" + city.simulation.passScore + "点以上で合格です。", "sub");
                return;
            }
            string when = r == forecast && !game.State.finished ? "（予想）" : "（先月）";
            foreach (var (name, value) in ResultDialog.Items(r)) UiParts.Score(box, name + when, value, city.simulation.passScore);
        }

        void Advice(TurnResult forecast)
        {
            var box = root.Q("advice");
            box.Clear();
            box.EnableInClassList("hidden", !game.Stage.hints || game.State.finished);
            UiParts.Text(box, "おすすめ", "card__title");
            foreach (var tip in Advisor.Advise(game, forecast).Take(2)) UiParts.Text(box, "・" + tip, "advice__text");
        }

        void NextMonth()
        {
            if (dialog.IsOpen || help.IsOpen) return;
            if (game.State.finished) { ShowFinal(); return; }
            // 早送り中のボタンはスキップになる。続けて2回押しても飛ばないように、始めの少しの間は受けない。
            if (running >= 0) { if (running > .5f) FinishMonth(); return; }
            running = 0;
            SetRunning(true);
        }

        void SetRunning(bool on)
        {
            root.Q("run").EnableInClassList("hidden", !on);
            root.Q("panel").SetEnabled(!on);
            root.Q("quit").SetEnabled(!on);
            root.Q<Label>("run-event").text = on ? string.Join("・", city.EventsStarting(game.State.turn).Select(e => e.displayName)) : "";
            if (on) root.Q<Button>("next").text = "スキップ ▶▶";
        }

        /// <summary>早送り。日付だけを大きく進め、町は数倍の速さにとどめて、画面が目まぐるしくならないようにする。</summary>
        void Run()
        {
            if (running < 0) return;
            if (!help.IsOpen) running += Time.deltaTime;
            float done = Mathf.Clamp01(running / runSeconds);
            int days = city.simulation.daysPerMonth;
            root.Q<Label>("run-date").text = game.Month + "月" + Mathf.Min(days, 1 + (int)(done * days)) + "日";
            root.Q("run-fill").style.width = Length.Percent(done * 100);
            if (done >= 1) FinishMonth();
        }

        void FinishMonth()
        {
            running = -1;
            SetRunning(false);
            int month = game.Month;
            var before = game.State.history.LastOrDefault();
            var result = game.AdvanceMonth();
            string error = GameSession.Save();
            Refresh(error);
            dialog.ShowMonth(month, result, before, game.State.finished, () => { if (game.State.finished) ShowFinal(); });
        }

        void ShowFinal() => dialog.ShowFinal(game,
            () => { GameSession.StartNew(city, game.State.stageId); GameSession.Open(GameSession.GameScene); },
            () => GameSession.Open(GameSession.TitleScene));

        void Quit()
        {
            string error = GameSession.Save();
            if (error != null) { Refresh(error); return; }
            GameSession.Open(GameSession.TitleScene);
        }
    }
}
