using UnityEngine;
using UnityEngine.UIElements;

namespace ChitoseGame.UI
{
    /// <summary>
    /// タイトル画面とステージ選択画面。
    /// 同じTitleシーンの中で2画面を切り替える（新しいシーンは作らない）。
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class TitleScreen : MonoBehaviour
    {
        public CityDefinition city;

        bool built;

        void OnEnable()
        {
            if (built) return;
            built = true;

            var root = GetComponent<UIDocument>().rootVisualElement;
            var titleScreen = root.Q("title-screen");
            var stageScreen = root.Q("stage-screen");

            // タイトルの「はじめる」→ ステージ選択へ
            root.Q<Button>("start").clicked += () =>
            {
                titleScreen.AddToClassList("hidden");
                stageScreen.RemoveFromClassList("hidden");
            };

            // ステージ選択の「← タイトルへ」→ タイトルに戻る
            root.Q<Button>("back").clicked += () =>
            {
                stageScreen.AddToClassList("hidden");
                titleScreen.RemoveFromClassList("hidden");
            };

            var stages = root.Q("stages");
            foreach (var stage in city.stages)
            {
                var card = UiParts.Box(stages, "stage");
                UiParts.Text(card, Level(stage.assist), "stage__level");
                UiParts.Text(card, stage.displayName, "stage__name");

                var hintRow = UiParts.Box(card, "stage__hint-row");
                UiParts.Text(hintRow, Hint(stage.assist), "stage__hint");
                var dots = UiParts.Box(hintRow, "stage__dots");
                int on = stage.assist == AssistLevel.Full ? 3 : stage.assist == AssistLevel.Partial ? 2 : 1;
                for (int i = 0; i < 3; i++)
                {
                    var dot = UiParts.Box(dots, "stage__dot");
                    if (i < on) dot.AddToClassList("stage__dot--on");
                }

                UiParts.Text(card, Description(stage.assist), "stage__text");
                var id = stage.id;
                UiParts.Button(card, "このステージではじめる", () =>
                {
                    GameSession.StartNew(city, id);
                    GameSession.Open(GameSession.GameScene);
                }).name = "start-" + id;
            }

            Resume(root);
        }

        void Resume(VisualElement root)
        {
            var button = root.Q<Button>("resume");
            var message = root.Q<Label>("message");
            message.text = "";
            button.AddToClassList("hidden");
            if (!GameSession.HasSave) return;
            if (!GameSession.TryLoad(city, out var game, out var error))
            {
                message.text = "前の記録は使えません（" + error + "）";
                return;
            }

            // 前にどこで終わったかで、表示されるステージと月が変わる
            var stage = city.stages.Find(s => s.id == game.State.stageId).displayName;
            button.text = game.State.finished
                ? "前の結果を見る　" + stage
                : "つづきから　" + stage + "・" + game.Month + "月";
            button.clicked += () =>
            {
                GameSession.Resume(game);
                GameSession.Open(GameSession.GameScene);
            };
            button.RemoveFromClassList("hidden");
            message.text = "新しく始めると、前の記録は上書きされます";
        }

        static string Level(AssistLevel assist) =>
            assist == AssistLevel.Full ? "まずはここから" :
            assist == AssistLevel.Partial ? "慣れてきた人向け" : "腕だめし";

        static string Hint(AssistLevel assist) =>
            assist == AssistLevel.Full ? "ヒント多め" :
            assist == AssistLevel.Partial ? "ヒント少なめ" : "ヒントなし";

        static string Description(AssistLevel assist)
        {
            switch (assist)
            {
                case AssistLevel.Full: return "おすすめと点数の予想を見ながら進められる";
                case AssistLevel.Partial: return "おすすめは1つだけ。点数の予想は出ない";
                default: return "おすすめも予想もなし。結果を見て自分で考える";
            }
        }
    }
}
