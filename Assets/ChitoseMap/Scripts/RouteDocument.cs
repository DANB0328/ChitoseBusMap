using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;

namespace ChitoseMap
{
    [Serializable] public class BusStop {public string id,name;public RoadAnchor anchor;}
    [Serializable] public class RoutePoint {public string stopId;public RoadAnchor waypoint;public bool IsStop=>!string.IsNullOrEmpty(stopId);}
    [Serializable] public class BusRoute {public string id,name,color="#E29AA8";public List<RoutePoint> points=new List<RoutePoint>();}
    [Serializable] public class RouteDocument {public int version=1;public string graphFingerprint;public List<BusStop> stops=new List<BusStop>();public List<BusRoute> routes=new List<BusRoute>();}
    public sealed class RouteService
    {
        public readonly RoadNetwork roads;
        public RouteDocument Document {get;private set;}
        public Func<string,bool> IsRouteLocked;
        public RouteService(RoadNetwork graph){roads=graph;Document=new RouteDocument{graphFingerprint=graph.data.fingerprint};}
        public static T Copy<T>(T value)=>JsonUtility.FromJson<T>(JsonUtility.ToJson(value));
        public bool TryPath(BusRoute route,out RoadPath path)
        {
            path=null;if(route?.points==null||route.points.Count<2||route.points.Count>80)return false;
            var anchors=new List<RoadAnchor>();
            foreach(var point in route.points)
            {
                if(point==null)return false;
                var anchor=point.IsStop?Document.stops.Find(s=>s.id==point.stopId)?.anchor:point.waypoint;
                if(!roads.Valid(anchor,point.IsStop))return false;anchors.Add(anchor);
            }
            return roads.FindPath(anchors,out path);
        }
        public bool TryAddStop(string name,RoadAnchor anchor,out BusStop stop)
        {
            stop=null;if(!roads.Valid(anchor,true)||Document.stops.Any(s=>Vector2.Distance(roads.Position(s.anchor),roads.Position(anchor))<.03f))return false;
            stop=new BusStop{id=Guid.NewGuid().ToString("N"),name=name,anchor=Copy(anchor)};Document.stops.Add(stop);return true;
        }
        public bool TryMoveStop(string id,RoadAnchor anchor,BusRoute draft=null)
        {
            var stop=Document.stops.Find(s=>s.id==id);if(stop==null||!roads.Valid(anchor,true))return false;
            if(Document.routes.Any(r=>r.points.Any(p=>p.stopId==id)&&IsRouteLocked!=null&&IsRouteLocked(r.id)))return false;
            if(Document.stops.Any(s=>s.id!=id&&Vector2.Distance(roads.Position(s.anchor),roads.Position(anchor))<.03f))return false;
            var old=stop.anchor;stop.anchor=Copy(anchor);
            foreach(var route in Document.routes)if(route.points.Any(p=>p.stopId==id)&&!TryPath(route,out _)){stop.anchor=old;return false;}
            if(draft!=null&&draft.points.Count>=2&&draft.points.Any(p=>p.stopId==id)&&!TryPath(draft,out _)){stop.anchor=old;return false;}
            return true;
        }
        public bool DeleteStop(string id)
        {
            if(Document.routes.Any(r=>r.points.Any(p=>p.stopId==id)))return false;
            return Document.stops.RemoveAll(s=>s.id==id)>0;
        }
        public bool SaveRoute(BusRoute route)
        {
            if(route!=null&&!string.IsNullOrEmpty(route.id)&&IsRouteLocked!=null&&IsRouteLocked(route.id))return false;
            if(route==null||string.IsNullOrWhiteSpace(route.name)||!ColorUtility.TryParseHtmlString(route.color,out _)||route.points.Count<2||!route.points[0].IsStop||!route.points[route.points.Count-1].IsStop||route.points.Where(p=>p.IsStop).Select(p=>p.stopId).Distinct().Count()<2||!TryPath(route,out _))return false;
            var copy=Copy(route);if(string.IsNullOrEmpty(copy.id))copy.id=Guid.NewGuid().ToString("N");route.id=copy.id;
            Document.routes.RemoveAll(r=>r.id==copy.id);Document.routes.Add(copy);return true;
        }
        public bool DeleteRoute(string id)=>!(IsRouteLocked!=null&&IsRouteLocked(id))&&Document.routes.RemoveAll(r=>r.id==id)>0;
        public bool Load(string path,out string error)
        {
            error=null;if(!File.Exists(path))return true;var previous=Document;
            try
            {
                var document=JsonUtility.FromJson<RouteDocument>(File.ReadAllText(path));
                if(document==null||document.version!=1||document.graphFingerprint!=roads.data.fingerprint||document.stops==null||document.routes==null)throw new InvalidDataException("保存データの形式または道路グラフの版が一致しません");
                if(document.stops.Any(s=>s==null||string.IsNullOrEmpty(s.id)||!roads.Valid(s.anchor,true))||document.stops.Select(s=>s.id).Distinct().Count()!=document.stops.Count||document.routes.Any(r=>r==null||string.IsNullOrEmpty(r.id))||document.routes.Select(r=>r.id).Distinct().Count()!=document.routes.Count)throw new InvalidDataException("停留所・路線データが不正です");
                Document=document;foreach(var route in document.routes)if(!TryPath(route,out _)||route.points.Count<2||!route.points[0].IsStop||!route.points[route.points.Count-1].IsStop||!ColorUtility.TryParseHtmlString(route.color,out _))throw new InvalidDataException("接続できない保存路線があります");
                return true;
            }
            catch(Exception e){Document=previous;error=e.Message;return false;}
        }
        public bool Save(string path,out string error)
        {
            error=null;try
            {
                foreach(var route in Document.routes)if(!TryPath(route,out _))throw new InvalidDataException("接続不可の路線は保存できません");
                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));string temp=path+".tmp";File.WriteAllText(temp,JsonUtility.ToJson(Document,true));
                if(File.Exists(path))File.Replace(temp,path,path+".bak");else File.Move(temp,path);return true;
            }
            catch(Exception e){error=e.Message;return false;}
        }
    }
}
