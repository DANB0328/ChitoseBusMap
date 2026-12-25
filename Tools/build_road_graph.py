"""Bus centreline routing graph. Shared OSM node IDs, never geometric proximity, define connectivity."""
import json,pathlib,hashlib,math,collections,re
ROOT=pathlib.Path(__file__).resolve().parents[1]
ROAD_TYPES=set('motorway motorway_link trunk trunk_link primary primary_link secondary secondary_link tertiary tertiary_link unclassified residential living_street service road busway'.split())
ALLOW={'yes','designated','permissive','official'}
KEYS=['bus','psv','motor_vehicle','vehicle','access']
def access(tags,suffix=''):
    for k in KEYS:
        if k+suffix in tags:return tags[k+suffix] in ALLOW
    return True
def usable(tags):
    h=tags.get('highway','')
    if h not in ROAD_TYPES and not (h=='pedestrian' and tags.get('bus',tags.get('psv')) in ALLOW):return False,'non_bus_highway'
    if not access(tags):return False,'access'
    if tags.get('area')=='yes' or tags.get('construction') or tags.get('proposed'):return False,'unfinished_or_area'
    if tags.get('service') in {'parking_aisle','driveway','emergency_access'}:return False,'service_type'
    if any(':conditional' in k and any(k.startswith(x) for x in KEYS+['oneway','max']) for k in tags):return False,'conditional_conservative'
    # Conservative rigid bus profile: 2.5m wide, 3.5m high, 12t, 12m long.
    for key,limit in [('maxwidth',2.5),('maxheight',3.5),('maxlength',12),('maxweight',12),('maxaxleload',6)]:
        if key in tags and tags[key] not in {'none','default','unsigned'}:
            val=tags[key].strip()
            match=re.fullmatch(r'(\d+(?:\.\d+)?)\s*(m|t)?',val)
            if not match or float(match[1])<limit:return False,'dimensions'
    return True,''
def directions(tags):
    default='yes' if tags.get('highway') in {'motorway','motorway_link'} or tags.get('junction')=='roundabout' else 'no'
    one=tags.get('oneway:bus',tags.get('oneway:psv',tags.get('oneway',default)))
    if one not in {'yes','1','true','no','0','false','-1','reverse'}:return False,False
    f=one not in {'-1','reverse'};b=one not in {'yes','1','true'}
    return f and access(tags,':forward'),b and access(tags,':backward')
def project(lon,lat):
    return (round((lon-141.73)*math.pi/180*6378137*math.cos(math.radians(42.835))/100,6),round((lat-42.835)*math.pi/180*6378137/100,6))
def build(raw,rules,bbox):
    s,w,n,e=bbox;nodes=[];lookup={};edges=[];rejections=collections.Counter();blocked=set();restrictions=[];blocked_ways=set();notes=[]
    for el in rules['elements']:
        t=el.get('tags',{})
        if el['type']=='node':
            if not access(t) or any(':conditional' in k for k in t) or (t.get('barrier') not in {None,'cattle_grid','toll_booth','border_control','entrance'} and not any(t.get(k) in ALLOW for k in ['bus','psv','motor_vehicle','vehicle','access'])) or t.get('highway')=='bus_trap':blocked.add(el['id'])
        if el['type']!='relation':continue
        if any(x in t.get('except','').split(';') for x in ['bus','psv']) and not any(k in t for k in ['restriction:bus','restriction:psv']):continue
        kind=t.get('restriction:bus',t.get('restriction:psv',t.get('restriction','')))
        frm=[m['ref'] for m in el.get('members',[]) if m['role']=='from' and m['type']=='way'];to=[m['ref'] for m in el.get('members',[]) if m['role']=='to' and m['type']=='way'];via=[m for m in el.get('members',[]) if m['role']=='via']
        if any(':conditional' in k for k in t) or len(via)!=1 or not via or via[0]['type']!='node' or not (kind.startswith('no_') or kind.startswith('only_')):
            blocked_ways.update(frm+to+[m['ref'] for m in via if m['type']=='way']);notes.append(el['id']);continue
        for a in frm:
            for b in to:restrictions.append(dict(viaOsm=str(via[0]['ref']),fromWay=str(a),toWay=str(b),only=kind.startswith('only_'),uTurn=kind=='no_u_turn',relation=str(el['id'])))
    def node(oid,p):
        if oid not in lookup:lookup[oid]=len(nodes);x,y=project(p['lon'],p['lat']);nodes.append(dict(id=str(oid),x=x,y=y))
        return lookup[oid]
    for el in raw['elements']:
        if el['type']!='way' or 'highway' not in el.get('tags',{}):continue
        t=el['tags'];ok,reason=usable(t)
        if not ok:rejections[reason]+=1;continue
        if el['id'] in blocked_ways:rejections['complex_turn_rule_conservative']+=1;continue
        forward,backward=directions(t)
        if not forward and not backward:rejections['direction_access']+=1;continue
        coords=el.get('geometry',[]);ids=el.get('nodes',[])
        if len(coords)!=len(ids):raise ValueError('OSM node/geometry mismatch')
        for i,(p,q) in enumerate(zip(coords,coords[1:])):
            if not p or not q or ids[i] in blocked or ids[i+1] in blocked:continue
            if not all(s<=v['lat']<=n and w<=v['lon']<=e for v in [p,q]):continue
            if ids[i]==ids[i+1] or project(p['lon'],p['lat'])==project(q['lon'],q['lat']):continue
            edges.append(dict(id=f"{el['id']}:{i}",way=str(el['id']),a=node(ids[i],p),b=node(ids[i+1],q),forward=forward,backward=backward,stopAllowed=t['highway'] not in {'motorway','motorway_link','trunk','trunk_link'},name=t.get('name',t.get('ref',t['highway']))))
    restrictions=[dict(via=lookup[int(r['viaOsm'])],**{k:v for k,v in r.items() if k!='viaOsm'}) for r in restrictions if int(r['viaOsm']) in lookup]
    return dict(nodes=nodes,edges=edges,restrictions=restrictions),dict(excludedWays=dict(rejections),blockedBarrierNodes=len(blocked),conservativeComplexRelations=notes)
if __name__=='__main__':
    source=ROOT/'Data/Source/chitose.osm.json';supp=ROOT/'Data/Source/road_rules.osm.json'
    raw=json.loads(source.read_text(encoding='utf-8'));rules=json.loads(supp.read_text(encoding='utf-8'));bbox=json.loads((ROOT/'Data/Source/provenance.json').read_text())['bbox']
    graph,report=build(raw,rules,bbox)
    graph['version']=1;graph['fingerprint']=hashlib.sha256(source.read_bytes()+supp.read_bytes()+pathlib.Path(__file__).read_bytes()).hexdigest()
    (ROOT/'Assets/ChitoseMap/Resources/RoadGraph.json').write_text(json.dumps(graph,ensure_ascii=False,separators=(',',':')),encoding='utf-8')
    report.update(nodes=len(graph['nodes']),segments=len(graph['edges']),oneWaySegments=sum(e['forward']!=e['backward'] for e in graph['edges']),turnRestrictions=len(graph['restrictions']),fingerprint=graph['fingerprint'],coordinates='MapView.Project; XY east/north; 100m/unit. Do not merge by distance.')
    (ROOT/'Data/road_graph_report.json').write_text(json.dumps(report,ensure_ascii=False,indent=2),encoding='utf-8');print(json.dumps(report,ensure_ascii=True,indent=2))
