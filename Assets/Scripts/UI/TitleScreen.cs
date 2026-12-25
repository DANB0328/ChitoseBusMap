using UnityEngine;
using UnityEngine.UIElements;

namespace ChitoseGame.UI
{
    /// <summary>タイトルとステージ選択。</summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class TitleScreen : MonoBehaviour
    {
        public CityDefinition city;

        void OnEnable()
        {
            var root = GetComponent<UIDocument>().rootVisualElement;
            root.Q<Label>("goal").text = "3. " + city.turnCount + "か月後に「公平性・継続性・満足度・財政」がすべて" + city.simulation.passScore + "点以上ならクリア";

            var stages = root.Q("stages");
            foreach (var stage in city.stages)
            {
                var card = UiParts.Box(stages, "stage");
                UiParts.Text(card, Level(stage.assist), "stage__level");
                UiParts.Text(card, stage.displayName, "stage__name");
                UiParts.Text(card, Description(stage.assist), "stage__text");
                var id = stage.id;
                UiParts.Button(card, "はじめる", () => { GameSession.StartNew(city, id); GameSession.Open(GameSession.GameScene); }).name = "start-" + id;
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
            if (!GameSession.TryLoad(city, out var game, out var error)) { message.text = "前の記録は使えません（" + error + "）"; return; }

            var stage = city.stages.Find(s => s.id == game.State.stageId).displayName;
            button.text = game.State.finished ? "前の結果を見る（" + stage + "）" : "つづきから（" + stage + "　" + game.Month + "月）";
            button.clicked += () => { GameSession.Resume(game); GameSession.Open(GameSession.GameScene); };
            button.RemoveFromClassList("hidden");
            message.text = "新しくはじめると、前の記録は上書きされます";
        }

        static string Level(AssistLevel assist) => assist == AssistLevel.Full ? "はじめての人向け" : assist == AssistLevel.Partial ? "慣れてきた人向け" : "腕だめし";

        static string Description(AssistLevel assist)
        {
            switch (assist)
            {
                case AssistLevel.Full: return "おすすめと、点数の予想を見ながら進められる。";
                case AssistLevel.Partial: return "おすすめは1つだけ。点数の予想は出ない。";
                default: return "おすすめも予想も出ない。結果を見て自分で考える。";
            }
        }
    }
}
