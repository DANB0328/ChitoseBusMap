using UnityEngine.UIElements;

namespace ChitoseGame.UI
{
    /// <summary>「？」で開く遊び方の説明。タイトルとゲームの両方で使う。</summary>
    public sealed class HelpDialog
    {
        readonly (string title, string[] lines)[] pages;
        readonly VisualElement overlay, body;
        readonly Label title, number;
        readonly Button back, next;
        int page;

        public HelpDialog(VisualElement document, CityDefinition city)
        {
            int pass = (int)city.simulation.passScore;
            pages = new[]
            {
                ("遊び方　ゲームのゴール", new[]
                {
                    "千歳市の交通の責任者になって、" + city.turnCount + "か月間、市民の足を守ります。",
                    city.turnCount + "か月後に、次の4つがすべて" + pass + "点以上ならクリアです。",
                    "・公平性：一番不便なエリアの人も、満足しているか",
                    "・継続性：運転手の時給と人数は足りているか",
                    "・満足度：本数、待ち時間、混みぐあい、運賃に満足しているか",
                    "・財政：年末にお金が残っているか"
                }),
                ("遊び方　進め方", new[]
                {
                    "1. 右のパネルで、バスの本数・運賃・運転手の時給を決めます。",
                    "2.「この計画で1か月進める」を押すと、1か月が早送りで進みます。待てないときはスキップできます。",
                    "3. 結果を見て、次の月の計画を直します。",
                    "・本数や時給を増やすと、お金がかかります。時給が" + city.simulation.marketWage.ToString("#,0") + "円より低いと、運転手が辞めていきます。",
                    "・大雪や転勤など、決まった月にできごとが起きます。来月の予告は、画面の上に出ます。",
                    "・ステージ1で変えられるのは、バスの本数だけです。"
                }),
                ("遊び方　画面の見方", new[]
                {
                    "・地図はドラッグで動かし、マウスのホイールで大きさを変えます。大きくすると、停留所や施設の名前が出ます。",
                    "・左上の「町の時刻」は、地図の中の時刻です。朝と夕方は混みます。点数には関係ありません。",
                    "・右のパネルは「▶」で隠し、「◀」で出せます。パネルの見出しを押すと、1つずつ開け閉めできます。",
                    "・地図の「マークの見方」を押すと、丸や数字の意味が出ます。"
                })
            };

            overlay = UiParts.Box(document.Q("root"), "overlay", "hidden");
            document.Q("root").Q(className: "bars")?.BringToFront();
            var dialog = UiParts.Box(overlay, "dialog", "help");
            title = UiParts.Text(UiParts.Box(dialog, "dialog__head"), "", "dialog__title");
            body = UiParts.Box(dialog, "help__body");
            var foot = UiParts.Box(dialog, "help__foot");
            back = UiParts.Button(foot, "前へ", () => Show(page - 1), "button--ghost");
            number = UiParts.Text(foot, "", "help__page");
            next = UiParts.Button(foot, "", () => { if (page == pages.Length - 1) Close(); else Show(page + 1); }, "button--main");
            next.name = "help-next";
            overlay.RegisterCallback<ClickEvent>(e => { if (e.target == overlay) Close(); });
            document.Q<Button>("help").clicked += Open;
        }

        public bool IsOpen => !overlay.ClassListContains("hidden");
        void Open() { Show(0); overlay.RemoveFromClassList("hidden"); }
        void Close() => overlay.AddToClassList("hidden");

        void Show(int index)
        {
            page = index;
            title.text = pages[page].title;
            body.Clear();
            foreach (var line in pages[page].lines) UiParts.Text(body, line, "help__line");
            number.text = page + 1 + " / " + pages.Length;
            back.SetEnabled(page > 0);
            next.text = page == pages.Length - 1 ? "閉じる" : "次へ";
        }
    }
}
