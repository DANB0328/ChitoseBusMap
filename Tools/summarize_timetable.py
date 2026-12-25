"""時刻データ（電車のCSV、バスのxlsx）を、ゲームで使う本数と所要時間にまとめる。

使い方: python Tools/summarize_timetable.py <電車.csv> <バス.xlsx>
結果は Data/Timetable/summary.json。平日の 6〜21時台だけを数える。
"""
import collections, csv, json, re, statistics, sys, zipfile
import xml.etree.ElementTree as ET
from pathlib import Path

START, END = 6, 22
N = "{http://schemas.openxmlformats.org/spreadsheetml/2006/main}"
R = "{http://schemas.openxmlformats.org/officeDocument/2006/relationships}id"
# エリア: (往路または循環の表, 復路の表)。循環は復路なし。市外へ出る千歳線は使わない。
STATIONS = {"長都": "jr-osatsu", "千歳": "jr-chitose", "南千歳": "jr-minami", "新千歳空港": "jr-airport"}
AREAS = {
    "area-center": [("桜木線_市役所先回り", None), ("桜木線_北栄先回り", None), ("稲穂団地線_往路", "稲穂団地線_復路")],
    "area-northwest": [("みどり台線_往路", "みどり台線_復路")],
    "area-airport": [("空港発_支笏湖新星市内", "空港行_支笏湖新星市内")],
    "area-east": [("東部隊線_往路", "東部隊線_復路")],
}


def sheets(path):
    z = zipfile.ZipFile(path)
    shared = ["".join(t.text or "" for t in si.iter(N + "t")) for si in ET.fromstring(z.read("xl/sharedStrings.xml"))] if "xl/sharedStrings.xml" in z.namelist() else []
    rel = {r.get("Id"): r.get("Target") for r in ET.fromstring(z.read("xl/_rels/workbook.xml.rels"))}
    out = {}
    for s in ET.fromstring(z.read("xl/workbook.xml")).iter(N + "sheet"):
        target = rel[s.get(R)]
        rows = []
        for r in ET.fromstring(z.read(target.lstrip("/") if target.startswith("/") else "xl/" + target)).iter(N + "row"):
            row = {}
            for c in r.iter(N + "c"):
                v = c.find(N + "v")
                x = "".join(t.text or "" for t in c.iter(N + "t")) if c.get("t") == "inlineStr" else None if v is None else shared[int(v.text)] if c.get("t") == "s" else v.text
                if x:
                    row[re.match("[A-Z]+", c.get("r"))[0]] = x
            rows.append(row)
        out[s.get("name")] = [{h: row.get(k, "") for k, h in rows[0].items()} for row in rows[1:]]
    return out


def minutes(text):
    h, m = text.split(":")[:2]
    return int(h) * 60 + int(m)


def bus_areas(path):
    book = sheets(path)
    section = {t["trip_id"]: t["元表セクション"] for t in book["便一覧"]}
    stops = collections.defaultdict(list)
    for r in book["停留所時刻"]:
        stops[r["trip_id"]].append(r)
    trips = collections.defaultdict(list)
    for trip, rows in stops.items():
        rows.sort(key=lambda r: int(float(r["停留所順"])))
        if any(r["曜日区分（暫定）"] == "土日祝のみ運行" for r in rows):
            continue
        # 桜木線・みどり台線の空港行きが、空港行の表にも「千歳駅前発」として重ねて載っている。
        if section[trip].startswith("空港行") and rows[0]["停留所名"] == "千歳駅前":
            continue
        a, b = minutes(rows[0]["時刻（正規化）"]), minutes(rows[-1]["時刻（正規化）"])
        if START * 60 <= a < END * 60:
            trips[section[trip]].append(b - a)
    result = []
    for area, lines in AREAS.items():
        count = total = 0
        for out, back in lines:
            n = len(trips[out]) if back is None else (len(trips[out]) + len(trips[back])) / 2
            time = statistics.median(trips[out]) + (statistics.median(trips[back]) if back else 0)
            count += n
            total += n * time
        result.append({"id": area, "weekday_round_trips": count, "per_hour": round(count / (END - START), 2), "round_trip_minutes": round(total / count), "lines": [o for o, _ in lines]})
    return result


def train_stations(path):
    count = collections.Counter()
    for r in csv.DictReader(open(path, encoding="utf-8-sig")):
        # 新千歳空港の札幌方面は出発なので、着く人はいない。
        if START * 60 <= int(r["minute_of_day"]) < END * 60 and not (r["station"] == "新千歳空港" and r["direction"] == "札幌方面"):
            count[r["station"]] += 1
    return [{"id": i, "name": k, "trains_per_day": count[k], "per_hour": round(count[k] / (END - START), 2)} for k, i in STATIONS.items()]


if __name__ == "__main__":
    data = {
        "hours": [START, END],
        "train_source": "千歳線 ゲーム用簡略ダイヤ（実際の頻度を参考に簡略化・架空化したもの）",
        "bus_source": "北海道中央バス 2026冬ダイヤ（2026-12-11改正）からの自動転記。元PDFとは未照合",
        "stations": train_stations(sys.argv[1]),
        "areas": bus_areas(sys.argv[2]),
    }
    out = Path(__file__).resolve().parents[1] / "Data" / "Timetable" / "summary.json"
    out.parent.mkdir(exist_ok=True)
    out.write_text(json.dumps(data, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    print(out.read_text(encoding="utf-8"))
