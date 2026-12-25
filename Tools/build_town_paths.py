"""ゲーム画面で乗り物を動かすための通り道と、電車の時刻をまとめる。

使い方: python Tools/build_town_paths.py <電車.csv>
結果は Assets/Resources/TownPaths.json（OpenStreetMap から作るので ODbL）。
バスは、国土数値情報の停留所（Data/BusStops/chitose.json、2022年度、CC BY 4.0）を系統の順に結ぶ。
停まるのは時刻表に載っている主要な停留所だけで、「-」のついた停留所は通り道を決めるために使う。
"""
import collections, csv, heapq, json, math, re, sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
RAIL_STATIONS = ["長都", "千歳", "南千歳", "新千歳空港"]
# 普通は各駅停車、特急は特急、そのほかの快速はすべて快速エアポートとして扱う。
TYPES = {"普通": "local", "特急": "express"}
SAKURAGI = """千歳駅前 -清水町6丁目 -東雲町5丁目 市役所前 仲の橋通 千歳高校 北斗1丁目 -橋爪斎苑前 -北斗3丁目 -北部隊前 -北桜コミュニティセンター
 -自由ヶ丘3丁目 桜木小学校前 -桜木3丁目 -勇舞すこやか公園前 -桜木4丁目 桜木5丁目 -桜木3号公園 桜木1丁目 -せせらぎ公園 -自由ヶ丘1丁目 開発局前
 -信濃小学校前 -富士3丁目 -ホーマック富士店前 -北光3丁目 市民病院 -富丘4丁目 -信濃3丁目 -新富2丁目 北栄団地前 -北栄2丁目 -イオン千歳店前 千歳駅前""".split()
INAHO = """千歳駅前 -末広4丁目 うたり団地 -稲穂1丁目 -稲穂3丁目 北星病院前 -清流2丁目 -清流3丁目 清流8丁目 -清流7丁目 -清流6丁目 総合武道館前
 -あずさ2丁目 -あずさ3丁目 フードD前 市民病院""".split()
MIDORIDAI = """千歳駅前 イオン千歳店前 -北栄2丁目 -富丘団地入口 富丘中央 -東10線 -富丘北 -富丘団地 市民病院 北光3丁目 -北陽3丁目 北陽高校前
 -第2わかば幼稚園前 -北陽4丁目 -6線中通 すずらん公園 長都駅東口 アークス長都店 -長都駅前4丁目 -ゴセン川 -みどり台南3丁目 -みどり台北4丁目 みどり台北2丁目""".split()
AIRPORT = """新千歳空港28番 新千歳空港・国際線 -エアカーゴ前 南千歳駅 -朝日町7丁目 -東雲町5丁目 -清水町6丁目 千歳駅前 -千代田町6丁目 -もりもと本店前
 -仲の橋通 -市役所前 -朝日町4丁目 本町2丁目 -錦町十字街 -春日町3丁目 -春日町5丁目 -大和2丁目 -大和団地入口 -桂木1丁目 -桂木3丁目 -桂木6丁目 新星""".split()
EAST = """千歳駅前 -清水町6丁目 -東雲町5丁目 -朝日町7丁目 -青葉ヶ丘南 青葉ヶ丘 -日の出5丁目 -千歳脳神経外科前 日の出3丁目 -梅ヶ丘1丁目 弥生1丁目
 祝梅小学校前 -弥生3丁目 -寿3丁目 温水プール前 寿1丁目 -水道前 東千歳駐屯地""".split()


def there_and_back(stops):
    return stops + stops[-2::-1]


# エリアのバスが続けて走る系統。桜木線は両回り、ほかは行って戻る。
BUS_LINES = {
    "area-center": [SAKURAGI, there_and_back(INAHO), SAKURAGI[::-1]],
    "area-northwest": [there_and_back(MIDORIDAI)],
    "area-airport": [there_and_back(AIRPORT)],
    "area-east": [there_and_back(EAST)],
}


def project(lat, lon):
    k = math.pi / 180 * 6378137 / 100
    return ((lon - 141.73) * k * math.cos(math.radians(42.835)), (lat - 42.835) * k)


def dijkstra(graph, start, targets=None):
    dist, back, heap = {start: 0}, {}, [(0, start)]
    left = set(targets or [])
    while heap:
        d, n = heapq.heappop(heap)
        if n in left:
            left.remove(n)
            if not left:
                break
        if d > dist[n]:
            continue
        for m, w in graph[n]:
            if d + w < dist.get(m, math.inf):
                dist[m], back[m] = d + w, n
                heapq.heappush(heap, (d + w, m))
    return dist, back


def trace(back, start, end):
    path = [end]
    while path[-1] != start:
        path.append(back[path[-1]])
    return path[::-1]


def reach(graph, start):
    seen, stack = {start}, [start]
    while stack:
        for m, _ in graph[stack.pop()]:
            if m not in seen:
                seen.add(m)
                stack.append(m)
    return seen


def simplify(p, tolerance=.05):
    if len(p) < 3:
        return p
    (ax, ay), (bx, by) = p[0], p[-1]
    length = math.hypot(bx - ax, by - ay)
    far = max(range(1, len(p) - 1), key=lambda i: abs((bx - ax) * (p[i][1] - ay) - (by - ay) * (p[i][0] - ax)) / length if length else math.hypot(p[i][0] - ax, p[i][1] - ay))
    x, y = p[far]
    off = abs((bx - ax) * (y - ay) - (by - ay) * (x - ax)) / length if length else math.hypot(x - ax, y - ay)
    return simplify(p[:far + 1], tolerance)[:-1] + simplify(p[far:], tolerance) if off > tolerance else [p[0], p[-1]]


def flat(points):
    return [round(v, 2) for p in points for v in p]


def length(p):
    return sum(math.dist(a, b) for a, b in zip(p, p[1:]))


def facilities():
    text = (ROOT / "Assets/Data/ChitoseCity.asset").read_text(encoding="utf-8")
    body = text[text.index("facilities:"):text.index("stages:")]
    return {m[0]: project(float(m[1]), float(m[2])) for m in re.findall(r"- id: ([\w-]+)\n(?:    .*\n)*?    latitude: ([\d.]+)\n    longitude: ([\d.]+)", body)}


def bus_stops():
    data = json.loads((ROOT / "Data/BusStops/chitose.json").read_text(encoding="utf-8"))["stops"]
    return {k: project(v["latitude"], v["longitude"]) for k, v in data.items()}


def roads():
    data = json.loads((ROOT / "Assets/Resources/RoadGraph.json").read_text(encoding="utf-8"))
    pos = [(n["x"], n["y"]) for n in data["nodes"]]
    out, into = collections.defaultdict(list), collections.defaultdict(list)
    for e in data["edges"]:
        w = math.dist(pos[e["a"]], pos[e["b"]])
        for a, b, ok in ((e["a"], e["b"], e["forward"]), (e["b"], e["a"], e["backward"])):
            if ok:
                out[a].append((b, w))
                into[b].append((a, w))
    return pos, out, into


def bus_line(area, lines, pos, graph, usable):
    """停留所を順に結ぶ。近くの交差点の候補から、遠回りが最も少ない組み合わせを選ぶ。"""
    where = bus_stops()
    order = lines[0] + [s for line in lines[1:] for s in line[1:]]
    near = {}
    for s in {s.lstrip("-") for s in order}:
        near[s] = sorted((math.dist(pos[n], where[s]), n) for n in usable if abs(pos[n][0] - where[s][0]) < 2.5 and abs(pos[n][1] - where[s][1]) < 2.5)[:8]
        assert near[s], s
    # 一周してつながるように、最初と最後は同じ場所にする。
    start = near[order[0]][0][1]
    best = {start: (0, [start])}
    for s in order[1:]:
        found = {}
        options = near[s.lstrip("-")]
        for a, (cost, path) in best.items():
            dist, back = dijkstra(graph, a, [n for _, n in options])
            for d, n in options:
                total = cost + dist[n] + d * 3
                if n not in found or total < found[n][0]:
                    found[n] = (total, a, back)
        best = {n: (c, best[a][1] + [(a, n, trace(back, a, n))]) for n, (c, a, back) in found.items()}
    legs = best[start][1][1:]
    points, stops, names = [], [], []
    for s, (_, _, leg) in zip(order, legs):
        if not s.startswith("-"):
            stops.append(round(length(points), 2))
            names.append(s)
        leg = simplify([pos[n] for n in leg])
        points += leg if not points else leg[1:]
        straight = math.dist(leg[0], leg[-1])
        if length(leg) > 8 and length(leg) > straight * 2.2:
            print(f"  遠回り {area} {s} {length(leg) / 10:.1f}km（直線 {straight / 10:.1f}km）")
    return {"areaId": area, "lines": len(lines), "points": flat(points), "stops": stops, "names": names}


def town(places):
    pos, out, into = roads()
    near = lambda p, nodes: min(nodes, key=lambda n: math.dist(pos[n], p))
    seed = near(places["station-chitose"], [n for n in range(len(pos)) if len(out[n]) > 2])
    # 行って戻ってこられる道路だけを使う。
    usable = reach(out, seed) & reach(into, seed)
    node = {k: near(p, usable) for k, p in places.items()}
    for k, n in node.items():
        print(f"  {k}: 道路まで {math.dist(pos[n], places[k]) * 100:.0f}m")
    trees = {k: dijkstra(out, n) for k, n in node.items()}
    path = lambda a, b: [pos[n] for n in trace(trees[a][1], node[a], node[b])]

    buses = [bus_line(area, lines, pos, out, usable) for area, lines in BUS_LINES.items()]

    ids = [k for k in places if k in FACILITIES]
    pairs = set()
    for a in ids:
        others = sorted((b for b in ids if node[b] != node[a]), key=lambda b: trees[a][0][node[b]])
        for b in others[:4]:
            pairs |= {(a, b), (b, a)}
        for hub in ("station-chitose", "airport"):
            if node[hub] != node[a]:
                pairs |= {(a, hub), (hub, a)}
    taxis = [{"from": a, "to": b, "points": flat(simplify(path(a, b)))} for a, b in sorted(pairs)]
    return buses, taxis


def rail():
    data = json.loads((ROOT / "Assets/Resources/RailNetwork.json").read_text(encoding="utf-8"))
    pos = {n["id"]: (n["x"], n["y"]) for n in data["nodes"]}
    track = {t["id"]: t for t in data["tracks"]}
    graph = collections.defaultdict(list)
    for e in data["edges"]:
        t = track[e["trackId"]]
        w = math.dist(pos[e["fromId"]], pos[e["toId"]]) * (1 if t["line"] == "千歳線" and not t["service"] else 4)
        graph[e["fromId"]].append((e["toId"], w))
        graph[e["toId"]].append((e["fromId"], w))
    station = {}
    for s in data["stations"]:
        edge = next(e for e in data["edges"] if e["id"] == s["trackCandidates"][0]["edgeId"])
        station[s["name"]] = edge["fromId"]
    ends = [b["nodeId"] for b in data["boundaries"] if track[b["trackId"]]["line"] == "千歳線"]
    north = max(ends, key=lambda n: pos[n][1])
    south = min(ends, key=lambda n: pos[n][1])
    lines = []
    for name, order in {"airport": [north, *(station[s] for s in RAIL_STATIONS)], "tomakomai": [north, *(station[s] for s in RAIL_STATIONS[:3]), south]}.items():
        points, marks = [], []
        for i, (a, b) in enumerate(zip(order, order[1:])):
            leg = simplify([pos[n] for n in trace(dijkstra(graph, a)[1], a, b)], .02)
            if i:
                marks.append(round(length(points), 2))
            points += leg if not points else leg[1:]
        if name == "airport":
            marks.append(round(length(points), 2))
        lines.append({"id": name, "points": flat(points), "stations": marks})
        print(" ", name, f"{length(points) / 10:.1f}km", [m / 10 for m in marks])
    return lines


def trains(path):
    services = collections.defaultdict(list)
    for r in csv.DictReader(open(path, encoding="utf-8-sig")):
        services[r["service_id"]].append(r)
    result = []
    for rows in services.values():
        rows.sort(key=lambda r: int(r["minute_of_day"]))
        names = [r["station"] for r in rows]
        line = "airport" if "新千歳空港" in names else "tomakomai"
        result.append({
            "type": TYPES.get(rows[0]["train_type"], "rapid"), "line": line, "toSapporo": rows[0]["direction"] == "札幌方面",
            "stations": [RAIL_STATIONS.index(n) for n in names], "minutes": [int(r["minute_of_day"]) for r in rows],
            "crowding": [int(r["passenger_pressure"]) for r in rows]})
    return sorted(result, key=lambda t: t["minutes"][0])


if __name__ == "__main__":
    FACILITIES = facilities()
    buses, taxis = town(FACILITIES)
    data = {"license": "© OpenStreetMap contributors, ODbL 1.0 / バス停：国土数値情報（国土交通省）CC BY 4.0", "buses": buses, "taxis": taxis, "rails": rail(), "trains": trains(sys.argv[1])}
    out = ROOT / "Assets/Resources/TownPaths.json"
    out.write_text(json.dumps(data, ensure_ascii=False, separators=(",", ":")), encoding="utf-8")
    for b in buses:
        p = list(zip(b["points"][::2], b["points"][1::2]))
        print(" ", b["areaId"], f"{length(p) / 10:.1f}km", len(p), b["stops"])
    print(len(FACILITIES), "施設", len(taxis), "タクシーの道", collections.Counter((t["type"], t["line"]) for t in data["trains"]), out.stat().st_size, "bytes")
