using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace ChitoseGame.UI
{
    /// <summary>いくつかの画面で使う部品。色や大きさは Assets/UI/Style.uss で決める。</summary>
    public static class UiParts
    {
        public static VisualElement Box(VisualElement parent, params string[] classes)
        {
            var e = new VisualElement();
            foreach (var c in classes) e.AddToClassList(c);
            parent.Add(e);
            return e;
        }

        public static Label Text(VisualElement parent, string text, params string[] classes)
        {
            var e = new Label(text);
            foreach (var c in classes) e.AddToClassList(c);
            parent.Add(e);
            return e;
        }

        public static Button Button(VisualElement parent, string text, Action action, params string[] classes)
        {
            var e = new Button(action) { text = text };
            e.AddToClassList("button");
            foreach (var c in classes) e.AddToClassList(c);
            parent.Add(e);
            return e;
        }

        /// <summary>評価1つ分。棒の中の縦線が合格点。色だけに頼らず文字でも合否を書く。</summary>
        public static void Score(VisualElement parent, string name, float value, float pass, float? before = null)
        {
            bool ok = value >= pass;
            var card = Box(parent, "score");
            var top = Box(card, "row");
            Text(top, name, "bold", "grow");
            Text(top, ok ? "合格" : "あと" + Mathf.Max(1, Mathf.CeilToInt(pass - value)) + "点", "bold", ok ? "good" : "bad");
            var middle = Box(card, "row");
            Text(middle, Whole(value) + "点", "score__value");
            if (before.HasValue)
            {
                int change = Whole(value) - Whole(before.Value);
                Text(middle, change == 0 ? "　変化なし" : change > 0 ? "　↑ " + change : "　↓ " + -change, "sub");
            }
            var bar = Box(card, "bar");
            var fill = Box(bar, "bar__fill");
            fill.EnableInClassList("bar__fill--bad", !ok);
            fill.style.width = Length.Percent(Mathf.Clamp(value, 0, 100));
            Box(bar, "bar__line").style.left = Length.Percent(pass);
        }

        // 59.6点を「60点」と出して不合格にしないよう、切り捨てる。
        static int Whole(float value) => Mathf.FloorToInt(value + .0001f);

        public static string Yen(long yen)
        {
            string sign = yen < 0 ? "－" : "";
            long man = (long)Math.Round(Math.Abs(yen) / 10000d);
            return sign + (man >= 10000 ? man / 10000 + "億" + (man % 10000 > 0 ? (man % 10000).ToString("#,0") + "万" : "") : man.ToString("#,0") + "万") + "円";
        }

        public static string SignedYen(long yen) => (yen > 0 ? "＋" : "") + Yen(yen);
        public static string People(float value) => Mathf.RoundToInt(value).ToString("#,0") + "人";
        public static string Wait(float minutes) => minutes >= 120 ? "バスなし" : "約" + Mathf.RoundToInt(minutes) + "分";
    }
}
