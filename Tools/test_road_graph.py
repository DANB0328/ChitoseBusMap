import unittest,json,pathlib
from build_road_graph import usable,directions,build,project,ROOT
class GraphPolicyTests(unittest.TestCase):
    def test_access(self):
        for h in ['footway','cycleway','path','track','steps','construction']:
            self.assertFalse(usable({'highway':h})[0])
        self.assertFalse(usable({'highway':'residential','bus':'no'})[0])
        self.assertFalse(usable({'highway':'residential','access':'private'})[0])
        self.assertTrue(usable({'highway':'residential','access':'no','bus':'yes'})[0])
        self.assertTrue(usable({'highway':'pedestrian','psv':'yes'})[0])
    def test_directions(self):
        self.assertEqual(directions({'oneway':'yes'}),(True,False))
        self.assertEqual(directions({'oneway':'-1'}),(False,True))
        self.assertEqual(directions({'oneway':'yes','oneway:bus':'no'}),(True,True))
        self.assertEqual(directions({'junction':'roundabout'}),(True,False))
        self.assertEqual(directions({'bus:forward':'no'}),(False,True))
    def test_conservative(self):
        self.assertFalse(usable({'highway':'primary','access:conditional':'no @ (snow)'})[0])
        self.assertFalse(usable({'highway':'primary','maxheight':'3.2'})[0])
        self.assertFalse(usable({'highway':'service','service':'parking_aisle'})[0])
    def test_real_source_segments(self):
        raw=json.loads((ROOT/'Data/Source/chitose.osm.json').read_text(encoding='utf-8'))
        graph=json.loads((ROOT/'Assets/ChitoseMap/Resources/RoadGraph.json').read_text(encoding='utf-8'));ways={str(e['id']):e for e in raw['elements'] if e['type']=='way'}
        for e in graph['edges']:
            way,index=e['id'].split(':');w=ways[way];i=int(index);self.assertTrue(usable(w['tags'])[0]);a,b=graph['nodes'][e['a']],graph['nodes'][e['b']]
            self.assertEqual([a['id'],b['id']],[str(w['nodes'][i]),str(w['nodes'][i+1])])
            self.assertEqual([a['x'],a['y']],list(project(w['geometry'][i]['lon'],w['geometry'][i]['lat'])))
            self.assertEqual([b['x'],b['y']],list(project(w['geometry'][i+1]['lon'],w['geometry'][i+1]['lat'])))
            self.assertEqual((e['forward'],e['backward']),directions(w['tags']))
if __name__=='__main__':unittest.main()
