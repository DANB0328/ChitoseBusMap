import urllib.request, urllib.parse, json, pathlib, datetime
root=pathlib.Path(__file__).resolve().parents[1]
bbox="42.745,141.605,42.925,141.855"
query=f"""[out:json][timeout:120][bbox:{bbox}];
(
way[highway];
way[railway~"^(rail|light_rail)$"];
way[building];
way[landuse~"^(forest|grass|meadow|farmland|orchard|recreation_ground|industrial|residential)$"];
way[leisure~"^(park|garden|pitch)$"];
way[natural~"^(water|wood|wetland)$"];
way[waterway~"^(river|stream|canal)$"];
way[aeroway~"^(runway|taxiway|apron|aerodrome)$"];
nwr[railway=station];
nwr[name~"Rapidus|ラピダス|IIM-1|キウス",i];
relation[type=multipolygon][natural=water];
relation[type=multipolygon][landuse~"forest|farmland"];
);
out body geom;"""
(root/"Data/Source/query.overpassql").write_text(query,encoding="utf-8")
endpoints=["https://overpass-api.de/api/interpreter","https://overpass.kumi.systems/api/interpreter"]
for endpoint in endpoints:
 try:
  print("Fetching",endpoint,flush=True)
  req=urllib.request.Request(endpoint,data=urllib.parse.urlencode({"data":query}).encode(),headers={"User-Agent":"ChitoseBusMap-StudentMap/0.1"})
  with urllib.request.urlopen(req,timeout=170) as response: raw=response.read()
  data=json.loads(raw)
  if data.get("remark"): raise RuntimeError(data["remark"])
  if not data.get("elements"): raise RuntimeError("Empty OSM response")
  (root/"Data/Source/chitose.osm.json").write_bytes(raw)
  meta=dict(endpoint=endpoint,retrieved_utc=datetime.datetime.now(datetime.timezone.utc).isoformat(),bbox=list(map(float,bbox.split(","))),osm_timestamp=data.get("osm3s",{}).get("timestamp_osm_base"),elements=len(data["elements"]))
  (root/"Data/Source/provenance.json").write_text(json.dumps(meta,indent=2),encoding="utf-8")
  print(meta,flush=True)
  break
 except Exception as e: print(type(e).__name__,str(e),flush=True)
else: raise RuntimeError("OSM fetch failed")
