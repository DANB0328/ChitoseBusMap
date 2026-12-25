"""国土数値情報「バス停留所データ（2022年度・北海道）」から、千歳周辺の中央バスの停留所を取り出す。

使い方: python Tools/extract_bus_stops.py <P11-22_01_GML.zip>
元データ: https://nlftp.mlit.go.jp/ksj/gml/datalist/KsjTmplt-P11-2022.html （CC BY 4.0）
結果は Data/BusStops/chitose.json。
"""
import json, re, sys, zipfile
from pathlib import Path

archive = zipfile.ZipFile(sys.argv[1])
text = archive.read(next(n for n in archive.namelist() if n.endswith("/P11-22_01.xml"))).decode("utf-8")
places = {i: (float(lat), float(lon)) for i, lat, lon in re.findall(r'<gml:Point gml:id="([^"]+)">\s*<gml:pos>([\d.]+) ([\d.]+)</gml:pos>', text)}
stops = {}
for body in re.findall(r"<ksj:BusStop .*?</ksj:BusStop>", text, re.S):
    lat, lon = places[re.search(r'#([^"]+)"', body)[1]]
    if not (42.745 < lat < 42.925 and 141.605 < lon < 141.855) or "北海道中央バス" not in body:
        continue
    routes = re.findall(r"<ksj:brn>(.*?)</", body)
    if not any(re.fullmatch(r"空?\d+", r) for r in routes):
        continue
    stops[re.search(r"<ksj:bsn>(.*?)</", body)[1].replace("［千歳市］", "")] = {"latitude": lat, "longitude": lon, "routes": routes}
out = Path(__file__).resolve().parents[1] / "Data/BusStops/chitose.json"
out.parent.mkdir(exist_ok=True)
out.write_text(json.dumps({"source": "国土数値情報（バス停留所データ）（国土交通省）を加工して作成", "license": "CC BY 4.0", "stops": stops}, ensure_ascii=False, indent=1) + "\n", encoding="utf-8")
print(len(stops), "か所")
