"""Independent checks against source IDs, mesh indices, bounds and polygon holes."""
import pathlib,json,sys,math,zipfile,hashlib
ROOT=pathlib.Path(__file__).resolve().parents[1]
sys.path.insert(0,str(ROOT/'Tools/.deps'))
from shapely.geometry import shape,Polygon
from shapely import constrained_delaunay_triangles
d=json.loads((ROOT/'Assets/ChitoseMap/Resources/MapGeometry.json').read_text(encoding='utf-8'))
raw=json.loads((ROOT/'Data/Source/chitose.osm.json').read_text(encoding='utf-8'))
ids={(e['type'],e['id']) for e in raw['elements']}
features=json.loads((ROOT/'Data/chitose.projected.geojson').read_text(encoding='utf-8'))['features']
assert all((f['properties']['osm_type'],f['properties']['osm_id']) in ids for f in features)
x0,y0,x1,y1=d['bounds']
for layer in d['layers']:
    v=layer['vertices'];t=layer['triangles'];assert len(v)%2==0 and len(t)%3==0
    assert all(0<=i<len(v)//2 for i in t)
    assert all(math.isfinite(v[i]) and x0-.001<=v[i]<=x1+.001 and y0-.001<=v[i+1]<=y1+.001 for i in range(0,len(v),2))
    assert len(t)>0
for name in ['千歳','南千歳','長都','新千歳空港','Rapidus株式会社 IIM','キウス周堤墓群']:
    assert any(m['name']==name for m in d['landmarks']),name
factory=next(m for m in d['landmarks'] if 'IIM' in m['name'])
airport=next(m for m in d['landmarks'] if m['name']=='新千歳空港' and m['osm_id'].startswith('node/'))
assert factory['lon']>airport['lon']
# Exercise the actual triangulator with an L outline and a hole, not just a rectangle.
polygon=Polygon([(0,0),(10,0),(10,4),(6,4),(6,10),(0,10)],holes=[[(1,1),(3,1),(3,3),(1,3)]])
triangles=list(constrained_delaunay_triangles(polygon).geoms)
assert abs(sum(t.area for t in triangles)-polygon.area)<1e-8
assert all(polygon.covers(t) for t in triangles)
backup=sorted(ROOT.parent.glob('ChitoseBus-before-Map-*.zip'))[-1]
with zipfile.ZipFile(backup) as z:
    checked=0
    for info in z.infolist():
        if info.is_dir():continue
        path=ROOT.parent/'ChitoseBus'/info.filename
        assert path.exists(),str(path)
        assert hashlib.sha256(z.read(info)).digest()==hashlib.sha256(path.read_bytes()).digest(),str(path)
        checked+=1
report={'result':'PASS','features_with_verified_source_ids':len(features),'mesh_layers':len(d['layers']),'checks':['indices','finite coordinates','clipped bounds','required landmarks','Rapidus east of airport','concave polygon and hole triangulation'],'prior_project_backup_identical_files':checked}
(ROOT/'Tests').mkdir(exist_ok=True)
(ROOT/'Tests/data-verification.json').write_text(json.dumps(report,indent=2),encoding='utf-8')
print(json.dumps(report,indent=2))
