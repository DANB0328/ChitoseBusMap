"""OSM geometry -> projected features and batched triangle meshes. No tile images."""
import sys, json, math, pathlib, collections
ROOT=pathlib.Path(__file__).resolve().parents[1]
sys.path.insert(0,str(ROOT/'Tools/.deps'))
from shapely import constrained_delaunay_triangles, make_valid
from shapely.geometry import Polygon, LineString, box, mapping, shape
from shapely.ops import polygonize, unary_union

LAT0,LON0=42.835,141.73
R=6378137.0
def project(lon,lat):
    return ((lon-LON0)*math.pi/180*R*math.cos(math.radians(LAT0))/100,
            (lat-LAT0)*math.pi/180*R/100)
def coords(g): return [project(p['lon'],p['lat']) for p in g if p and 'lat' in p]
def parts(g,typ):
    if g.is_empty: return
    if g.geom_type==typ: yield g
    elif hasattr(g,'geoms'):
        for p in g.geoms: yield from parts(p,typ)
raw=json.loads((ROOT/'Data/Source/chitose.osm.json').read_text(encoding='utf-8'))
source=json.loads((ROOT/'Data/Source/provenance.json').read_text())
s,w,n,e=source['bbox']; lo=project(w,s); hi=project(e,n); bounds=box(*lo,*hi)
layers=collections.defaultdict(lambda:dict(vertices=[],triangles=[]))
features=[]; counts=collections.Counter(); warnings=[]; landmarks=[]
palette={'land':'#F7F4E9','residential':'#F0E4DF','industrial':'#E7E5EE','farmland':'#E4E9BD','forest':'#C4DDC5','park':'#D8E9CA','water':'#AFD9E6','airport':'#E3E9E6','runway':'#C2CFCE','building':'#DDAF9E','buildingLarge':'#C5B4CC','roadEdge':'#D5C6AD','road':'#FFFDF5','majorEdge':'#CDB498','major':'#F5D59B','highwayEdge':'#C7ADA7','highway':'#EAB5A3','rail':'#83879C','railDash':'#EEE7F1'}
order=['land','residential','industrial','farmland','forest','park','water','airport','runway','building','buildingLarge','minorEdge','minor','majorEdge','major','highwayEdge','highway','rail','railDash']
def add(g,layer):
    g=g.intersection(bounds)
    if g.is_empty:return
    data=layers[layer]
    for p in parts(g,'Polygon'):
        if p.area<0.00001:continue
        for t in parts(constrained_delaunay_triangles(p),'Polygon'):
            pts=list(t.exterior.coords)[:3]; off=len(data['vertices'])//2
            for x,y in pts:data['vertices'].extend((round(x,5),round(y,5)))
            data['triangles'].extend((off,off+1,off+2))
def retain(g,layer,el):
    g=make_valid(g).intersection(bounds)
    if g.is_empty:return
    features.append(dict(type='Feature',geometry=mapping(g),properties=dict(osm_type=el['type'],osm_id=el['id'],layer=layer,tags=el.get('tags',{}))))
    counts[layer]+=1
    return g
add(bounds,'land')
# Multipolygon members are assembled, holes subtracted, member ways not drawn twice.
members=set()
for el in raw['elements']:
    if el['type']!='relation' or el.get('tags',{}).get('type')!='multipolygon':continue
    t=el['tags'];layer='water' if t.get('natural')=='water' else 'forest' if t.get('landuse')=='forest' else 'farmland'
    rings={'outer':[],'inner':[]}
    for m in el.get('members',[]):
        c=coords(m.get('geometry',[]));role=m.get('role','outer') or 'outer'
        if len(c)>1 and role in rings:rings[role].append(LineString(c));members.add(m['ref'])
    if not rings['outer']:continue
    outer=unary_union(list(polygonize(unary_union(rings['outer']))))
    inner=unary_union(list(polygonize(unary_union(rings['inner'])))) if rings['inner'] else Polygon()
    g=retain(outer.difference(inner),layer,el)
    if g is not None:add(g,layer)
for el in raw['elements']:
    t=el.get('tags',{});c=coords(el.get('geometry',[]))
    name=t.get('name','')
    if el['type']=='node' and ('railway' in t or any(k in name for k in ['Rapidus','ラピダス','キウス'])):
        if 'lat' in el:landmarks.append(dict(name=name,lon=el['lon'],lat=el['lat'],osm_id=f"node/{el['id']}",tags=t))
    if len(c)<2:continue
    closed=len(c)>3 and c[0]==c[-1]
    if name and any(k in name for k in ['Rapidus','ラピダス','IIM-1','キウス','新千歳空港']):
        center=Polygon(c).representative_point() if closed else LineString(c).centroid
        lon=LON0+center.x*100/(R*math.cos(math.radians(LAT0)))*180/math.pi
        lat=LAT0+center.y*100/R*180/math.pi
        landmarks.append(dict(name=name,lon=lon,lat=lat,osm_id=f"{el['type']}/{el['id']}",tags=t))
    if closed and el['id'] not in members:
        layer=None
        if t.get('landuse') in ['residential','industrial','farmland']:layer=t['landuse']
        if 'Rapidus' in name:layer='industrial'
        if t.get('landuse') in ['forest','orchard'] or t.get('natural')=='wood':layer='forest'
        if t.get('landuse') in ['grass','meadow','recreation_ground'] or t.get('leisure') in ['park','garden','pitch']:layer='park'
        if t.get('natural') in ['water','wetland']:layer='water'
        if t.get('aeroway') in ['aerodrome','apron']:layer='airport'
        if 'building' in t:layer='buildingLarge' if Polygon(c).area>0.15 else 'building'
        if layer:
            g=retain(Polygon(c).simplify(0.012,preserve_topology=True),layer,el)
            if g is not None:add(g,layer)
    line=LineString(c).simplify(0.015)
    if t.get('waterway') in ['river','stream','canal'] and not closed:
        g=retain(line,'waterline',el)
        if g is not None:add(g.buffer(0.075 if t['waterway']=='river' else 0.024,quad_segs=2),'water')
    road=t.get('highway')
    if road and road not in ['proposed','construction','steps','platform']:
        major=road in ['trunk','primary','secondary','tertiary','trunk_link','primary_link','secondary_link','tertiary_link']
        fast=road in ['motorway','motorway_link']
        layer='highway' if fast else 'major' if major else 'minor'
        width=0.16 if fast else 0.12 if major else 0.055 if road not in ['footway','path','track','cycleway'] else 0.025
        g=retain(line,layer,el)
        if g is not None:
            add(g.buffer(width+0.025,quad_segs=2),layer+'Edge');add(g.buffer(width,quad_segs=2),layer)
    if t.get('aeroway') in ['runway','taxiway'] and not closed:
        g=retain(line,'runway',el)
        if g is not None:add(g.buffer(0.30 if t['aeroway']=='runway' else 0.1,cap_style='flat'),'runway')
    if t.get('railway') in ['rail','light_rail'] and t.get('tunnel')!='yes':
        g=retain(line,'rail',el)
        if g is not None:
            add(g.buffer(0.055,quad_segs=2),'rail')
            for segment in parts(g,'LineString'):
                for j in range(math.ceil(segment.length/0.40)):
                    a=segment.interpolate(j*0.40);b=segment.interpolate(min(j*0.40+0.20,segment.length))
                    if a.distance(b)>0.001:add(LineString([a,b]).buffer(0.028,cap_style='flat'),'railDash')
out=[]
for layer in order:
    if layer not in layers:continue
    data=layers[layer];color=palette.get(layer,palette['roadEdge' if layer=='minorEdge' else 'road'])
    out.append(dict(name=layer,color=color,**data))
result=dict(bounds=[*lo,*hi],origin=[LAT0,LON0],metersPerUnit=100,layers=out,landmarks=landmarks)
(ROOT/'Assets/ChitoseMap/Resources/MapGeometry.json').write_text(json.dumps(result,separators=(',',':')),encoding='utf-8')
(ROOT/'Data/chitose.projected.geojson').write_text(json.dumps(dict(type='FeatureCollection',features=features),ensure_ascii=False,separators=(',',':')),encoding='utf-8')
(ROOT/'Data/landmark_candidates.json').write_text(json.dumps(landmarks,ensure_ascii=False,indent=2),encoding='utf-8')
stats=dict(source=source,features=dict(counts),layers=len(out),vertices=sum(len(x['vertices'])//2 for x in out),triangles=sum(len(x['triangles'])//3 for x in out),warnings=warnings,projection='Local equirectangular, R=6378137, latitude=42.835, longitude=141.73, 100 metres per Unity unit; X east Y north. GeoJSON is LOCAL, not WGS84.')
(ROOT/'Data/build_report.json').write_text(json.dumps(stats,ensure_ascii=False,indent=2),encoding='utf-8')
print(json.dumps(stats,ensure_ascii=True,indent=2))
