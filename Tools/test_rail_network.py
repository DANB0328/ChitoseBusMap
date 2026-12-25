import json,pathlib,collections,hashlib
r=pathlib.Path(__file__).resolve().parents[1];d=json.loads((r/'Assets/Resources/RailNetwork.json').read_text(encoding='utf-8'));nodes={n['id']:n for n in d['nodes']};edges={e['id']:e for e in d['edges']};adj=collections.defaultdict(set)
for e in edges.values():
 assert e['fromId'] in nodes and e['toId'] in nodes
 assert e['lengthMetres']>0
 adj[e['fromId']].add(e['toId']);adj[e['toId']].add(e['fromId'])
seen=set();components=[]
for k in nodes:
 if k in seen:continue
 todo=[k];seen.add(k);comp=[]
 while todo:
  cur=todo.pop();comp.append(cur)
  for nxt in adj[cur]:
   if nxt not in seen:seen.add(nxt);todo.append(nxt)
 components.append(comp)
components.sort(key=len,reverse=True)
main=set(components[0]);assert all(edges[s['trackCandidates'][0]['edgeId']]['fromId'] in main for s in d['stations'])
# Original OSM IDs establish connectivity. Equal coordinates are deliberately not sufficient.
for e in edges.values():
 for key in [e['fromId'],e['toId']]:
  n=nodes[key];assert n['boundary'] or key=='node/'+n['osmNodeId']
  assert d['bbox'][0]-1e-9<=n['lat']<=d['bbox'][2]+1e-9 and d['bbox'][1]-1e-9<=n['lon']<=d['bbox'][3]+1e-9
report=dict(result='PASS',allSevenStationsConnected=True,connectedComponentSizes=[len(c) for c in components],isolatedComponents=[dict(nodeIds=c,trackIds=sorted({e['trackId'] for e in edges.values() if e['fromId'] in c})) for c in components[1:]],interpretation='Disconnected source geometry retained; no inferred repair. Connectivity is physical, not train operating authorization.')
(r/'Data/Railway/topology-verification.json').write_text(json.dumps(report,ensure_ascii=False,indent=2),encoding='utf-8');print(json.dumps(report))
