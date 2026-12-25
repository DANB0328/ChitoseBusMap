"""Build independent rail graph from preserved OSM ways; never join geometric crossings."""
import json,math,pathlib,collections,hashlib,datetime
ROOT=pathlib.Path(__file__).resolve().parents[1]
def project(lat,lon):return [(lon-141.73)*math.pi/180*6378137*math.cos(math.radians(42.835))/100,(lat-42.835)*math.pi/180*6378137/100]
def build():
 source=ROOT/'Data/Source/chitose.osm.json';raw=json.loads(source.read_text(encoding='utf-8'));prov=json.loads((source.parent/'provenance.json').read_text()); bbox=prov['bbox'];south,west,north,east=bbox
 ways=[w for w in raw['elements'] if w['type']=='way' and w.get('tags',{}).get('railway') in ['rail','light_rail']];nodes={};edges=[];tracks=[];boundaries=[]
 def clip(a,b):
  lo,hi=0.,1.;dx=b['lon']-a['lon'];dy=b['lat']-a['lat']
  for p,q in [(-dx,a['lon']-west),(dx,east-a['lon']),(-dy,a['lat']-south),(dy,north-a['lat'])]:
   if abs(p)<1e-15:
    if q<0:return None
   elif p<0:lo=max(lo,q/p)
   else:hi=min(hi,q/p)
  return (lo,hi) if lo<=hi else None
 def node(key,lat,lon,osm,boundary=False):
  if key not in nodes:nodes[key]=dict(id=key,osmNodeId=str(osm),lat=lat,lon=lon,x=project(lat,lon)[0],y=project(lat,lon)[1],boundary=boundary)
  return key
 for w in ways:
  t=w['tags'];track=dict(id='way/'+str(w['id']),osmWayId=str(w['id']),line=t.get('name','unclassified'),usage=t.get('usage',''),service=t.get('service',''),status='osm_rail_present_not_independently_verified',layer=t.get('layer','0'),bridge=t.get('bridge','no'),tunnel=t.get('tunnel','no'),gauge=t.get('gauge',''),electrified=t.get('electrified',''),oneway=t.get('oneway',''),access=t.get('access',''),source='Data/Source/chitose.osm.json',tags=t,edgeIds=[],coordinates=[dict(lat=g['lat'],lon=g['lon'],x=project(g['lat'],g['lon'])[0],y=project(g['lat'],g['lon'])[1]) for g in w['geometry']]);tracks.append(track)
  assert len(w['nodes'])==len(w['geometry'])
  for i,(a,b) in enumerate(zip(w['geometry'],w['geometry'][1:])):
   clipped=clip(a,b)
   if clipped is None:continue
   lo,hi=clipped
   if hi-lo<1e-12:continue
   ids=[]
   for j,v in enumerate([lo,hi]):
    original=(v==0 or v==1);oid=w['nodes'][i+(1 if v==1 else 0)] if original else '';key='node/'+str(oid) if original else f"boundary/{w['id']}/{i}/{j}";lat=a['lat']+(b['lat']-a['lat'])*v;lon=a['lon']+(b['lon']-a['lon'])*v;ids.append(node(key,lat,lon,oid,not original))
    if not original:boundaries.append(dict(nodeId=key,trackId=track['id'],segmentIndex=i,fraction=v,outsideOsmNodeId=str(w['nodes'][i if j==0 else i+1]),reason='map_bbox_clip'))
   e=dict(id=f"edge/{w['id']}/{i}",trackId=track['id'],fromId=ids[0],toId=ids[1],sourceSegment=i,startFraction=lo,endFraction=hi,lengthMetres=math.dist([nodes[ids[0]]['x'],nodes[ids[0]]['y']],[nodes[ids[1]]['x'],nodes[ids[1]]['y']])*100);edges.append(e);track['edgeIds'].append(e['id'])
 stations=[]
 for s in raw['elements']:
  if s['type']!='node' or s.get('tags',{}).get('railway') not in ['station','halt']:continue
  p=project(s['lat'],s['lon']);matches=[]
  for e in edges:
   a=nodes[e['fromId']];b=nodes[e['toId']];dx=b['x']-a['x'];dy=b['y']-a['y'];den=dx*dx+dy*dy;v=max(0,min(1,((p[0]-a['x'])*dx+(p[1]-a['y'])*dy)/den)) if den else 0;d=math.dist(p,[a['x']+dx*v,a['y']+dy*v])*100
   if d<150:matches.append(dict(edgeId=e['id'],trackId=e['trackId'],fraction=v,distanceMetres=d,x=a['x']+dx*v,y=a['y']+dy*v,kind='geometric_candidate_not_verified_stop'))
  matches.sort(key=lambda m:m['distanceMetres']);unique={}
  for m in matches:unique.setdefault(m['trackId'],m)
  stations.append(dict(id='station/'+str(s['id']),osmNodeId=str(s['id']),name=s['tags']['name'],lat=s['lat'],lon=s['lon'],x=p[0],y=p[1],trackCandidates=list(unique.values()),confirmedStopPositions=[],platforms=[],transfer=dict(lat=s['lat'],lon=s['lon'],maximumSearchMetres=300,kind='station_marker_not_verified_entrance'),source='Data/Source/chitose.osm.json',tags=s['tags']))
 adjacency=collections.defaultdict(set)
 for e in edges:adjacency[e['fromId']].add(e['toId']);adjacency[e['toId']].add(e['fromId'])
 components=[];seen=set()
 for n in nodes:
  if n in seen:continue
  todo=[n];seen.add(n);comp=[]
  while todo:
   cur=todo.pop();comp.append(cur)
   for nxt in adjacency[cur]:
    if nxt not in seen:seen.add(nxt);todo.append(nxt)
  components.append(comp)
 network=dict(schemaVersion=1,coordinateSystem='MapView.Project; XY east/north;100m/unit',bbox=bbox,source=prov,sourceSha256=hashlib.sha256(source.read_bytes()).hexdigest(),license='ODbL-1.0',tracks=tracks,nodes=list(nodes.values()),edges=edges,stations=stations,boundaries=boundaries,operatingPatterns=[],limitations=['No route=train relations in original query; physical track names are not service patterns.','Station anchors are geometric candidates, not confirmed train stops or accessible transfer paths.','Original query excluded abandoned/disused/construction lines and platforms. Supplemental download failed DNS; absence is unknown, not proof of no such facilities.','Rail present in OSM is not independent confirmation of current passenger operation.','Boundary nodes are map endpoints, not real termini.'])
 out=ROOT/'Assets/Resources/RailNetwork.json';out.write_text(json.dumps(network,ensure_ascii=False,separators=(',',':')),encoding='utf-8');dest=ROOT/'Data/Railway';dest.mkdir(exist_ok=True,parents=True)
 report=dict(result='PASS',tracks=len(tracks),nodes=len(nodes),edges=len(edges),stations=[dict(name=s['name'],lat=s['lat'],lon=s['lon'],nearestMetres=s['trackCandidates'][0]['distanceMetres'] if s['trackCandidates'] else None) for s in stations],boundaryConnections=len(boundaries),components=sorted([len(c) for c in components],reverse=True),junctions=sum(len(v)>2 for v in adjacency.values()),checks=['Node IDs retain OSM topology; no coordinate-based merging','All edges reference existing nodes','Clipped endpoints retain original way/segment/fraction','All seven station markers have a track candidate within 150m'])
 assert all(s['trackCandidates'] for s in stations);assert {s['name'] for s in stations}>={'長都','千歳','南千歳','新千歳空港'}
 (dest/'graph-verification.json').write_text(json.dumps(report,ensure_ascii=False,indent=2),encoding='utf-8');(dest/'provenance.json').write_text(json.dumps(dict(original=prov,derivedUtc=datetime.datetime.now(datetime.timezone.utc).isoformat(),sourceSha256=network['sourceSha256'],license='ODbL-1.0',supplement='DNS failed; not used'),indent=2));print(json.dumps(report,ensure_ascii=True))
if __name__=='__main__':build()
