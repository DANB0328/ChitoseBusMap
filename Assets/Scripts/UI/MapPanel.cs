using System.Collections.Generic;
using ChitoseMap;
using UnityEngine;
using UnityEngine.UIElements;

namespace ChitoseGame.UI
{
    /// <summary>地図の移動と拡大、エリアと駅の名札。地図のカメラを、画面のまん中の空いた場所に合わせる。</summary>
    public sealed class MapPanel
    {
        const float OverviewZoom = 58;
        readonly MapView view;
        readonly VisualElement map, pins;
        readonly CityDefinition city;
        readonly Dictionary<string, VisualElement> areaPins = new Dictionary<string, VisualElement>();
        readonly List<(VisualElement element, Vector2 world)> placed = new List<(VisualElement, Vector2)>();
        int dragPointer = -1;
        Rect fittedMap, fittedAll;
        bool ready;

        public MapPanel(VisualElement root, MapView view, CityDefinition city)
        {
            this.view = view;
            this.city = city;
            map = root.Q("map");
            pins = root.Q("pins");

            // 線路は RailMapOverlay が描く。駅名は、電車と結果の窓の後ろに回るようにここで描く。
            var rail = view.GetComponent<ChitoseMap.Railway.RailMapOverlay>();
            if (rail != null) rail.guiMarkers = false;
            foreach (var s in city.stations)
            {
                var facility = city.facilities.Find(f => f.id == s.facilityId);
                var pin = UiParts.Box(root.Q("places"), "station");
                UiParts.Box(pin, "station__dot");
                UiParts.Text(pin, facility.displayName, "station__name");
                placed.Add((pin, facility.MapPosition));
            }
            foreach (var a in city.areas)
            {
                var pin = UiParts.Box(pins, "pin");
                UiParts.Text(pin, a.displayName.Split('（')[0], "pin__name");
                UiParts.Text(pin, "", "pin__info");
                UiParts.Box(pin, "pin__levels");
                areaPins[a.id] = pin;
                placed.Add((pin, MapView.Project(a.latitude, a.longitude)));
            }
            pins.Query().ForEach(e => e.pickingMode = PickingMode.Ignore);

            map.RegisterCallback<GeometryChangedEvent>(_ => FitCamera());
            map.RegisterCallback<PointerDownEvent>(e => { if (e.target != map) return; dragPointer = e.pointerId; map.CapturePointer(e.pointerId); });
            map.RegisterCallback<PointerMoveEvent>(e => { if (e.pointerId == dragPointer) Pan(e.deltaPosition); });
            map.RegisterCallback<PointerUpEvent>(e => { if (e.pointerId != dragPointer) return; map.ReleasePointer(e.pointerId); dragPointer = -1; });
            map.RegisterCallback<PointerCaptureOutEvent>(_ => dragPointer = -1);
            map.RegisterCallback<WheelEvent>(e => { Zoom(Mathf.Pow(1.08f, Mathf.Clamp(e.delta.y, -3, 3)), e.mousePosition); e.StopPropagation(); });
            root.Q<Button>("zoom-in").clicked += () => Zoom(.8f, map.worldBound.center);
            root.Q<Button>("zoom-out").clicked += () => Zoom(1.25f, map.worldBound.center);
            root.Q<Button>("zoom-reset").clicked += Overview;
            root.Q<Label>("credit").RegisterCallback<ClickEvent>(_ => Application.OpenURL("https://www.openstreetmap.org/copyright"));
        }

        Camera Camera => view.mapCamera;

        void FitCamera()
        {
            var all = map.panel.visualTree.worldBound;
            var r = map.worldBound;
            if (all.width <= 0 || r.width <= 0 || r.height <= 0) return;
            fittedMap = r;
            fittedAll = all;
            Camera.rect = new Rect(r.x / all.width, 1 - r.yMax / all.height, r.width / all.width, r.height / all.height);
            if (!ready) { ready = true; Overview(); }
            view.ClampCamera();
        }

        void Overview()
        {
            Vector2 min = Vector2.positiveInfinity, max = Vector2.negativeInfinity;
            foreach (var p in placed) { min = Vector2.Min(min, p.world); max = Vector2.Max(max, p.world); }
            var center = (min + max) / 2;
            Camera.orthographicSize = OverviewZoom;
            Camera.transform.position = new Vector3(center.x, center.y, -100);
            view.ClampCamera();
            view.ApplyLOD();
        }

        float UnitsPerPixel => Camera.orthographicSize * 2 / map.worldBound.height;

        void Pan(Vector2 delta)
        {
            Camera.transform.position += new Vector3(-delta.x, delta.y) * UnitsPerPixel;
            view.ClampCamera();
        }

        void Zoom(float factor, Vector2 point)
        {
            // 指している場所が動かないように拡大・縮小する。
            var offset = point - map.worldBound.center;
            float before = UnitsPerPixel;
            Camera.orthographicSize = Mathf.Clamp(Camera.orthographicSize * factor, 8, 90);
            Camera.transform.position += new Vector3(offset.x, -offset.y) * (before - UnitsPerPixel);
            view.ClampCamera();
            view.ApplyLOD();
        }

        public bool Ready => ready;
        public float ZoomSize => Camera.orthographicSize;
        /// <summary>地図の座標を、画面の地図部分の中の位置に直す。</summary>
        public Vector2 ToPanel(Vector2 world)
        {
            var d = (world - (Vector2)Camera.transform.position) / UnitsPerPixel;
            return new Vector2(map.worldBound.width / 2 + d.x, map.worldBound.height / 2 - d.y);
        }

        /// <summary>毎フレーム、名札を地図の場所に合わせる。</summary>
        public void Update()
        {
            if (!ready) return;
            // 端末の画面の比率が変わると、地図の大きさは同じでも位置だけがずれる。
            if (map.worldBound != fittedMap || map.panel.visualTree.worldBound != fittedAll) FitCamera();
            foreach (var p in placed)
            {
                var at = ToPanel(p.world);
                p.element.style.left = at.x;
                p.element.style.top = at.y;
            }
        }

        public void SetArea(string areaId, string info, bool bad)
        {
            areaPins[areaId].Q<Label>(className: "pin__info").text = info;
            areaPins[areaId].EnableInClassList("pin--bad", bad);
        }

        /// <summary>今の、バスの混みぐあいと、いちばん混んでいる停留所で待つ人の5段階を名札に出す。</summary>
        public void SetLevels(string areaId, TownIcons icons, int bus, int waiting)
        {
            var box = areaPins[areaId].Q(className: "pin__levels");
            box.Clear();
            if (bus > 0) { UiParts.Text(box, "車内", "pin__caption"); TownLayer.Level(box, icons, bus); }
            if (waiting > 0) { UiParts.Text(box, "　待つ人", "pin__caption"); TownLayer.Level(box, icons, waiting); }
            box.Query().ForEach(e => e.pickingMode = PickingMode.Ignore);
        }

        public void Focus(string areaId, bool on) => areaPins[areaId].EnableInClassList("pin--focus", on);
    }
}
