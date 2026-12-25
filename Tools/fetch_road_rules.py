"""Supplement the unchanged map snapshot with turn restrictions and barrier nodes."""
import pathlib,json,urllib.request,urllib.parse,datetime
ROOT=pathlib.Path(__file__).resolve().parents[1]
query='''[out:json][timeout:90][bbox:42.745,141.605,42.925,141.855];
(relation[type=restriction];node[barrier];node[access];node[vehicle];node[motor_vehicle];node[bus=no];node[highway=bus_trap];);
out body;'''
for endpoint in ['https://overpass-api.de/api/interpreter','https://overpass.kumi.systems/api/interpreter']:
    try:
        req=urllib.request.Request(endpoint,data=urllib.parse.urlencode({'data':query}).encode(),headers={'User-Agent':'ChitoseBusMap/0.2 student project'})
        raw=urllib.request.urlopen(req,timeout=130).read();d=json.loads(raw)
        if d.get('remark'):raise RuntimeError(d['remark'])
        (ROOT/'Data/Source/road_rules.osm.json').write_bytes(raw)
        (ROOT/'Data/Source/road_rules.provenance.json').write_text(json.dumps(dict(endpoint=endpoint,query=query,retrieved_utc=datetime.datetime.now(datetime.timezone.utc).isoformat(),osm_timestamp=d.get('osm3s',{}).get('timestamp_osm_base'),elements=len(d['elements'])),indent=2),encoding='utf-8')
        print('Fetched',len(d['elements']),'rule/barrier elements');break
    except Exception as e:print(endpoint,str(e),flush=True)
else:raise RuntimeError('Cannot obtain road restriction data')
