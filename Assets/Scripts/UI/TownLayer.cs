using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace ChitoseGame.UI
{
    /// <summary>地図の上に、走る乗り物・施設の名前・混みぐあいを出す。</summary>
    public sealed class TownLayer
    {
        const float MinutesPerSecond = 1; // 1秒でゲームの1分
        const float NameZoom = 17; // これより拡大すると、停留所の名前も出す
        const float DetailZoom = 36; // これより拡大すると、施設の名前と停留所ごとの待つ人を出す

        const int StandColumns = 6;

        readonly CityDefinition city;
        readonly TownIcons icons;
        readonly TownTraffic traffic;
        readonly VisualElement vehicles, places;
        readonly Label clock;
        readonly List<VisualElement> buses = new List<VisualElement>(), taxis = new List<VisualElement>(), trains = new List<VisualElement>();
        readonly List<(Label label, float until, Vector2 world)> popups = new List<(Label, float, Vector2)>();
        readonly List<(VisualElement element, Vector2 world)> names = new List<(VisualElement, Vector2)>();
        readonly int[] standing; // 駅ごとに、並べ終えたタクシーの数
        readonly List<Stop> stops = new List<Stop>();
        sealed class Stop { public string name; public Vector2 world; public VisualElement element, level; public Label caption; public int shown = -1; }

        public TownLayer(VisualElement root, CityDefinition city, TownIcons icons, int seed)
        {
            this.city = city;
            this.icons = icons;
            standing = new int[city.stations.Count];
            traffic = new TownTraffic(city, TownPaths.Load(), seed);
            // 駅名（MapPanelが先に置く）より後ろに、施設と停留所を置く。
            places = new VisualElement();
            root.Q("places").Insert(0, places);
            vehicles = root.Q("vehicles");
            clock = root.Q<Label>("clock");

            foreach (var f in city.facilities.Where(f => f.type != FacilityType.Station))
            {
                var name = UiParts.Text(places, f.displayName, "place");
                // 駅に近い施設は、駅名と重ならないように左へずらす。
                name.EnableInClassList("place--left", city.facilities.Any(s => s.type == FacilityType.Station && Vector2.Distance(s.MapPosition, f.MapPosition) < 6));
                names.Add((name, f.MapPosition));
            }
            foreach (var line in traffic.paths.buses)
                for (int i = 0; i < line.stops.Length; i++)
                {
                    if (stops.Any(s => s.name == line.names[i])) continue;
                    var stop = UiParts.Box(places, "stop");
                    var sign = UiParts.Box(stop, "stop__sign");
                    var caption = UiParts.Text(sign, line.names[i], "stop__caption");
                    var level = UiParts.Box(sign, "stop__level");
                    UiParts.Box(stop, "stop__dot");
                    stops.Add(new Stop { name = line.names[i], world = line.Path.Position(line.stops[i]), element = stop, caption = caption, level = level });
                }
            foreach (var s in stops) if (s.name.EndsWith("駅前")) s.element.BringToFront();
            places.Query().ForEach(e => e.pickingMode = PickingMode.Ignore);
        }

        public void Update(GameState state, TurnResult plan, float seconds, float zoom, Func<Vector2, Vector2> toPanel)
        {
            traffic.Advance(state, plan, seconds * MinutesPerSecond);
            clock.text = (int)traffic.Minute / 60 + ":" + ((int)traffic.Minute % 60).ToString("00");
            bool detail = zoom < DetailZoom;

            Resize(taxis, traffic.taxis.Count, "vehicle--taxi");
            Array.Clear(standing, 0, standing.Length);
            for (int i = 0; i < taxis.Count; i++)
            {
                var t = traffic.taxis[i];
                Vehicle(taxis[i], icons.Taxi(t.occupied), icons.taxiWidth, toPanel(t.position) + (t.Waiting ? Stand(standing[t.station]++, detail ? 58 : 42) : Vector2.zero), null, 0);
                taxis[i].EnableInClassList("vehicle--empty", !t.occupied);
            }
            Resize(buses, traffic.buses.Count, "vehicle--bus");
            for (int i = 0; i < buses.Count; i++)
            {
                var b = traffic.buses[i];
                Vehicle(buses[i], icons.Bus(i), icons.busWidth, toPanel(b.position), null, detail ? b.level : 0);
            }
            Resize(trains, traffic.trains.Count, "vehicle--train");
            for (int i = 0; i < trains.Count; i++)
            {
                var t = traffic.trains[i];
                Vehicle(trains[i], icons.Train(t.type), icons.trainWidth, toPanel(t.position), TrainName(t.type), detail ? t.level : 0);
            }

            foreach (var n in names) { Show(n.element, detail); Move(n.element, toPanel(n.world)); }
            foreach (var s in stops)
            {
                Show(s.element, detail);
                if (!detail) continue;
                Move(s.element, toPanel(s.world));
                Show(s.caption, zoom < NameZoom);
                int level = Congestion.WaitingLevel(traffic.WaitingAt(s.name));
                if (level == s.shown) continue;
                s.shown = level;
                s.level.Clear();
                Level(s.level, icons, level);
                s.level.Query().ForEach(e => e.pickingMode = PickingMode.Ignore);
            }
            Popups(toPanel);
        }

        /// <summary>そのエリアのバスの混みぐあいと、いちばん混んでいる停留所の段階。</summary>
        public int BusLevel(string areaId) => traffic.BusLevel(areaId);
        public int WaitingLevel(string areaId) => Congestion.WaitingLevel(traffic.BusiestStop(areaId));

        public static string TrainName(TrainType type) => type == TrainType.Local ? "各駅停車" : type == TrainType.Rapid ? "快速エアポート" : "特急";

        /// <summary>駅で待つタクシーは、重ならないように駅名の下へ並べる。施設の名前も出ているときは、その下にする。</summary>
        Vector2 Stand(int order, float top)
        {
            float width = (icons.taxiEmpty ? icons.taxiWidth : 12) + 2;
            return new Vector2((order % StandColumns - (StandColumns - 1) / 2f) * width, top + order / StandColumns * width);
        }

        void Popups(Func<Vector2, Vector2> toPanel)
        {
            var rail = traffic.paths.Rail("airport");
            foreach (var a in traffic.arrivals)
            {
                var label = UiParts.Text(vehicles, "＋" + a.people + "人", "arrival");
                label.pickingMode = PickingMode.Ignore;
                popups.Add((label, Time.time + 1.6f, rail.Path.Position(rail.stations[a.station])));
            }
            for (int i = popups.Count - 1; i >= 0; i--)
            {
                float left = popups[i].until - Time.time;
                if (left <= 0) { popups[i].label.RemoveFromHierarchy(); popups.RemoveAt(i); continue; }
                Move(popups[i].label, toPanel(popups[i].world) + new Vector2(0, -56 + left * 10));
                popups[i].label.style.opacity = Mathf.Clamp01(left * 2);
            }
        }

        void Resize(List<VisualElement> list, int count, string style)
        {
            while (list.Count > count) { list[list.Count - 1].RemoveFromHierarchy(); list.RemoveAt(list.Count - 1); }
            while (list.Count < count)
            {
                var e = UiParts.Box(vehicles, "vehicle", style);
                e.usageHints = UsageHints.DynamicTransform;
                UiParts.Box(e, "vehicle__icon");
                UiParts.Text(e, "", "vehicle__name");
                UiParts.Box(e, "vehicle__level");
                e.Query().ForEach(x => x.pickingMode = PickingMode.Ignore);
                list.Add(e);
            }
        }

        void Vehicle(VisualElement e, Texture2D icon, float width, Vector2 at, string name, int level)
        {
            Move(e, at);
            if (e.userData is ValueTuple<Texture2D, string, int> old && old.Item1 == icon && old.Item2 == name && old.Item3 == level) return;
            e.userData = (icon, name, level);
            var image = e[0];
            image.EnableInClassList("vehicle__icon--plain", icon == null);
            if (icon) Picture(image, icon, width);
            else { image.style.backgroundImage = StyleKeyword.Null; image.style.width = StyleKeyword.Null; image.style.height = StyleKeyword.Null; }
            var label = (Label)e[1];
            label.text = name;
            Show(label, !string.IsNullOrEmpty(name));
            e[2].Clear();
            Level(e[2], icons, level);
            e[2].Query().ForEach(x => x.pickingMode = PickingMode.Ignore);
        }

        /// <summary>混みぐあいの5段階。画像があれば画像、なければ「3/5」の文字。</summary>
        public static void Level(VisualElement parent, TownIcons icons, int level)
        {
            if (level <= 0) return;
            var icon = icons ? icons.Crowding(level) : null;
            if (icon) Picture(UiParts.Box(parent, "level__icon"), icon, icons.crowdingWidth);
            else UiParts.Text(parent, level + "/5", "level", "level--" + level);
        }

        static void Picture(VisualElement e, Texture2D icon, float width)
        {
            e.style.backgroundImage = icon;
            e.style.width = width;
            e.style.height = width * icon.height / icon.width;
        }

        static void Show(VisualElement e, bool on) => e.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
        static void Move(VisualElement e, Vector2 at) => e.style.translate = new Translate(at.x, at.y);
    }
}
