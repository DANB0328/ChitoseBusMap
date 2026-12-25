using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace ChitoseMap.Editor
{
    public static class RouteTests
    {
        static readonly List<string> passed=new List<string>();
        static void Check(bool condition,string message){if(!condition)throw new Exception("Route test FAILED: "+message);passed.Add(message);}
        static RoadAnchor A(string edge,float t)=>new RoadAnchor(edge,t);
        static RoadNetwork Fixture(RoadNode[] nodes,RoadEdge[] edges,TurnRule[] rules=null)=>new RoadNetwork(new RoadGraphData{version=1,fingerprint="fixture",nodes=nodes,edges=edges,restrictions=rules??Array.Empty<TurnRule>()});
        static RoadNode N(float x,float y)=>new RoadNode{x=x,y=y,id=Guid.NewGuid().ToString()};
        static RoadEdge E(string id,int a,int b,bool f=true,bool back=true)=>new RoadEdge{id=id,way=id,a=a,b=b,forward=f,backward=back,stopAllowed=true,name=id};
        public static RoadNetwork RealRoads()=>new RoadNetwork(JsonUtility.FromJson<RoadGraphData>(Resources.Load<TextAsset>("RoadGraph").text));
        public static bool Sample(RouteService service,out BusRoute route)
        {
            route=new BusRoute{name="千歳駅・空港テスト",color="#D77898"};
            var coords=new[]{MapView.Project(42.8282573,141.6518556),MapView.Project(42.8085307,141.6749514),MapView.Project(42.7878079,141.6808693)};
            foreach(var p in coords){if(!service.roads.Snap(p,1.5f,true,out var anchor)||!service.TryAddStop("試験停留所 "+route.points.Count,anchor,out var stop))return false;route.points.Add(new RoutePoint{stopId=stop.id});}
            return service.SaveRoute(route);
        }
        [MenuItem("Chitose Map/路線の自動検証")]
        public static void Run()
        {
            passed.Clear();
            var line=Fixture(new[]{N(0,0),N(10,0)},new[]{E("one",0,1,true,false)});
            Check(line.FindPath(new[]{A("one",.2f),A("one",.8f)},out var partial)&&Mathf.Abs(partial.length-6)<.001f,"Partial segment routing follows forward one-way");
            Check(!line.FindPath(new[]{A("one",.8f),A("one",.2f)},out _),"Reverse one-way is rejected; no straight fallback");
            Check(!line.Snap(new Vector2(5,3),.2f,true,out _),"Roadless placement rejected");
            Check(line.Snap(new Vector2(5,.1f),.2f,true,out var snapped)&&Mathf.Abs(line.Position(snapped).y)<.00001f,"Snap projects exactly onto road centreline");
            Check(!line.Valid(A("missing",.5f))&&!line.Valid(A("one",float.NaN)),"Invalid anchors rejected");
            var bridge=Fixture(new[]{N(-5,0),N(5,0),N(0,-5),N(0,5)},new[]{E("under",0,1),E("over",2,3)});
            Check(!bridge.FindPath(new[]{A("under",0),A("over",1)},out _),"Geometric crossing without shared OSM node stays disconnected");
            var detour=Fixture(new[]{N(0,0),N(0,4),N(5,4),N(5,0)},new[]{E("up",0,1),E("top",1,2),E("down",2,3)});
            Check(detour.FindPath(new[]{A("up",0),A("down",1)},out var around)&&Mathf.Abs(around.length-13)<.001f,"Route goes around gap/building instead of straight 5-unit shortcut");
            var turn=Fixture(new[]{N(0,0),N(4,0),N(4,4)},new[]{E("from",0,1,true,false),E("to",1,2,true,false)},new[]{new TurnRule{via=1,fromWay="from",toWay="to"}});
            Check(!turn.FindPath(new[]{A("from",0),A("to",1)},out _),"No-turn relation blocks movement");
            Check(!turn.FindPath(new[]{A("from",0),A("from",1),A("to",1)},out _),"Waypoint/stop at junction cannot bypass turn restriction");
            var only=Fixture(new[]{N(0,0),N(4,0),N(4,4),N(8,0)},new[]{E("in",0,1,true,false),E("allowed",1,2,true,false),E("other",1,3,true,false)},new[]{new TurnRule{via=1,fromWay="in",toWay="allowed",only=true}});
            Check(only.FindPath(new[]{A("in",0),A("allowed",1)},out _)&&!only.FindPath(new[]{A("in",0),A("other",1)},out _),"Only-turn permits designated outgoing way only");
            Check(detour.FindPath(new[]{A("up",0),A("top",.5f),A("down",1)},out var via)&&via.Points(detour).Any(p=>(p-new Vector2(2.5f,4)).sqrMagnitude<.000001f),"Via-point is on road and is visited in order");
            var service=new RouteService(detour);service.TryAddStop("始点",A("up",0),out var s0);service.TryAddStop("終点",A("down",1),out var s1);
            var route=new BusRoute{name="試験路線",points=new List<RoutePoint>{new RoutePoint{stopId=s0.id},new RoutePoint{stopId=s1.id}}};
            Check(service.SaveRoute(route),"Route saved through shared service");
            Check(!service.DeleteStop(s0.id),"Referenced stop deletion rejected");
            Check(service.TryMoveStop(s0.id,A("up",.25f)),"Stop move recalculates connected saved routes");
            route.name="再編集した路線";route.color="#6997C4";Check(service.SaveRoute(route)&&service.Document.routes.Count==1,"Re-edit replaces route without duplicates");
            string folder=Path.GetFullPath("Tests/RoutePersistence");Directory.CreateDirectory(folder);string file=Path.Combine(folder,"fixture.json");
            Check(service.Save(file,out _)&&service.Save(file,out _)&&File.Exists(file+".bak"),"Atomic save retains previous-file backup");
            var loaded=new RouteService(detour);Check(loaded.Load(file,out _)&&loaded.Document.routes[0].name==route.name&&loaded.Document.stops.Count==2,"Save/load round trip");
            string bad=Path.Combine(folder,"bad.json");File.WriteAllText(bad,"not json");Check(!loaded.Load(bad,out _)&&loaded.Document.routes.Count==1,"Corrupt load leaves in-memory document intact");
            var mismatch=RouteService.Copy(service.Document);mismatch.graphFingerprint="old graph";File.WriteAllText(bad,JsonUtility.ToJson(mismatch));Check(!loaded.Load(bad,out _)&&loaded.Document.routes.Count==1,"Changed graph version is rejected without overwrite");
            Check(loaded.DeleteRoute(route.id)&&loaded.DeleteStop(s0.id),"Route deletion then stop deletion");
            var isolated=Fixture(new[]{N(0,0),N(2,0),N(10,0),N(12,0)},new[]{E("a",0,1),E("b",2,3)});var moved=new RouteService(isolated);moved.TryAddStop("A",A("a",0),out var ma);moved.TryAddStop("B",A("a",1),out var mb);moved.SaveRoute(new BusRoute{name="移動保護",points=new List<RoutePoint>{new RoutePoint{stopId=ma.id},new RoutePoint{stopId=mb.id}}});
            Check(!moved.TryMoveStop(mb.id,A("b",1))&&mb.anchor.edgeId=="a","Disconnected stop move rolled back");
            Check(!moved.SaveRoute(new BusRoute{name="不正",points=new List<RoutePoint>{new RoutePoint{stopId=ma.id},new RoutePoint{waypoint=A("b",1)}}}),"Disconnected route cannot be saved");
            var real=RealRoads();var actual=new RouteService(real);Check(Sample(actual,out var sample),"Actual Chitose station -> Minami-Chitose -> airport route connects");
            Check(actual.TryPath(sample,out var realPath),"Actual sample route calculated");
            var positions=realPath.Points(real);Check(positions.Count==realPath.steps.Count+1,"Rendered polyline retains every road segment; no simplification");
            for(int i=0;i<realPath.steps.Count;i++)
            {
                var step=realPath.steps[i];var edge=real.data.edges[step.edge];
                if(!((step.toT>=step.fromT&&edge.forward)||(step.toT<=step.fromT&&edge.backward)))throw new Exception("Real path violates one-way");
                if((positions[i]-real.Position(step.edge,step.fromT)).sqrMagnitude>.00001f||(positions[i+1]-real.Position(step.edge,step.toT)).sqrMagnitude>.00001f)throw new Exception("Real route shortcut");
            }
            passed.Add("Every actual sample leg is a directed OSM segment with exact endpoints");
            string actualPath="Tests/actual-station-airport-route.json";
            File.WriteAllText(actualPath,JsonUtility.ToJson(new Evidence{kilometres=realPath.length*.1f,points=positions.Select(p=>new Point{x=p.x,y=p.y}).ToArray(),edgeIds=realPath.steps.Select(p=>real.data.edges[p.edge].id).ToArray()},true));
            Directory.CreateDirectory("Tests");File.WriteAllText("Tests/route-verification.txt","PASS "+passed.Count+" checks\n"+string.Join("\n",passed)+"\nActual route: "+(realPath.length*.1f).ToString("0.000")+" km / "+realPath.steps.Count+" segment steps\nUnity "+Application.unityVersion+" / "+DateTime.Now.ToString("O"));
            Debug.Log("CHITOSE_ROUTE_TESTS_OK "+passed.Count+" checks; actual route "+(realPath.length*.1f)+" km");
        }
        [Serializable]class Point{public float x,y;}
        [Serializable]class Evidence{public float kilometres;public Point[] points;public string[] edgeIds;}
    }
}
