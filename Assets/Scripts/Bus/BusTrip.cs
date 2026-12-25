using System;
using System.Collections.Generic;
using UnityEngine;
using ChitoseMap;
using ChitoseDepot;

namespace ChitoseDemo
{
    public sealed class TripStop {public string id,name;public float distance;}
    // Distances in Unity city units (100m). Keep every directed graph step; never smooth or draw a straight shortcut.
    public sealed class RoadJourney
    {
        public RoadNetwork roads;public RoadPath path;public readonly List<float> ends=new List<float>();public readonly List<TripStop> stops=new List<TripStop>();
        public float Length=>ends.Count==0?0:ends[ends.Count-1];
        public RoadJourney(RoadNetwork graph,RoadPath route)
        {roads=graph;path=route;float sum=0;foreach(var s in route.steps){sum+=Vector2.Distance(graph.Position(s.edge,s.fromT),graph.Position(s.edge,s.toT));ends.Add(sum);}}
        public Vector2 Position(float distance)=>roads.Position(Anchor(distance));
        public RoadAnchor Anchor(float distance)
        {
            if(path.steps.Count==0)throw new InvalidOperationException("Empty journey");
            distance=Mathf.Clamp(distance,0,Length);int index=ends.BinarySearch(distance);if(index<0)index=~index;index=Mathf.Min(index,path.steps.Count-1);
            float start=index==0?0:ends[index-1];var step=path.steps[index];float t=(distance-start)/Mathf.Max(.000001f,ends[index]-start);
            return new RoadAnchor(roads.data.edges[step.edge].id,Mathf.Lerp(step.fromT,step.toT,t));
        }
        public Vector2 Direction(float distance)
        {var a=Position(Mathf.Max(0,distance-.015f));var b=Position(Mathf.Min(Length,distance+.015f));return (b-a).normalized;}
        public bool ScheduleStops(BusRoute route,RouteDocument document)
        {
            float previous=0;
            foreach(var point in route.points)
            {
                var stop=point.IsStop?document.stops.Find(s=>s.id==point.stopId):null;var anchor=stop!=null?stop.anchor:point.waypoint;if(!roads.Valid(anchor))return false;
                Vector2 location=roads.Position(anchor);bool found=false;float start=0;
                for(int i=0;i<path.steps.Count;i++)
                {
                    var step=path.steps[i];var a=roads.Position(step.edge,step.fromT);var b=roads.Position(step.edge,step.toT);float length=ends[i]-start;
                    float t=Mathf.Clamp01(Vector2.Dot(location-a,b-a)/Mathf.Max(.0000001f,(b-a).sqrMagnitude));float distance=start+t*length;
                    if(distance+.0001f>=previous&&(location-Vector2.Lerp(a,b,t)).sqrMagnitude<.0000001f)
                    {previous=Mathf.Max(previous,distance);if(stop!=null)stops.Add(new TripStop{id=stop.id,name=stop.name,distance=previous});found=true;break;}start=ends[i];
                }
                if(!found)return false;
            }
            return stops.Count>=2;
        }
    }
    public sealed class BusTrip
    {
        public BusRecord bus;public BusRoute route;public RoadAnchor portal;public RoadJourney deadhead,service,home,current;
        public float progress,dwell;public int nextStop;public bool cityVisible;public Vector2 cityPosition,yardPosition;public Vector2 direction=Vector2.up;
        public float cityMetresPerSecond=12,cityTimeFactor=20,yardMetresPerSecond=3,stopSeconds=3,litresPerKm=.35f;
        public double deadheadMinutes,serviceMinutes,yardMinutes,stopMinutes;
        public double ElapsedMinutes=>deadheadMinutes+serviceMinutes+yardMinutes+stopMinutes;
        public double EstimatedMinutes=>(deadhead.Length+service.Length+home.Length)*100/cityMetresPerSecond/60+2*37.8/yardMetresPerSecond/60+service.stops.Count*stopSeconds/60+.5;public float travelledKm;
        readonly List<Vector2> outward=new List<Vector2>{new Vector2(-11,-8),new Vector2(-11,-2.5f),new Vector2(5.8f,-2.5f),new Vector2(5.8f,-18)};
        List<Vector2> yardPath;int yardTarget;
        public bool Active=>bus.state!=BusOperatingState.Parked&&bus.state!=BusOperatingState.Maintenance;
        public string NextStopName=>bus.state==BusOperatingState.Exiting?"営業所出入口":bus.state==BusOperatingState.Deadheading?service.stops[0].name:bus.state==BusOperatingState.Returning?"営業所":nextStop<service.stops.Count?service.stops[nextStop].name:"終点";
        public static bool Plan(RouteService routes,BusRoute selected,BusRecord bus,RoadAnchor portal,out BusTrip trip,out string error)
        {
            trip=null;error=null;
            if(bus.state!=BusOperatingState.Parked){error="バスが駐車中ではありません";return false;}
            if(!routes.roads.Valid(portal,true)||!routes.TryPath(selected,out var path)||path.steps.Count==0){error="路線または営業所の道路接続が無効です";return false;}
            var snapshot=RouteService.Copy(selected);var first=routes.Document.stops.Find(s=>s.id==snapshot.points[0].stopId);var last=routes.Document.stops.Find(s=>s.id==snapshot.points[snapshot.points.Count-1].stopId);
            if(first==null||last==null||!routes.roads.FindPath(new[]{portal,first.anchor},out var toFirst)||!routes.roads.FindPath(new[]{last.anchor,portal},out var toHome))
            {error="営業所からの回送、または終点からの帰庫経路が接続不可です";return false;}
            var candidate=new BusTrip{bus=bus,route=snapshot,portal=RouteService.Copy(portal),service=new RoadJourney(routes.roads,path),deadhead=new RoadJourney(routes.roads,toFirst),home=new RoadJourney(routes.roads,toHome)};
            if(!candidate.service.ScheduleStops(snapshot,routes.Document)){error="停留所を道路上の運行順に対応できません";return false;}
            float needed=(candidate.service.Length+candidate.deadhead.Length+candidate.home.Length)*.1f*candidate.litresPerKm+1;
            if(!float.IsFinite(bus.fuelLitres)||bus.fuelLitres<needed){error="往復に必要な燃料が不足しています。営業所で給油してください";return false;}
            candidate.yardPosition=candidate.outward[0];trip=candidate;return true;
        }
        public void Begin(){bus.assignedRouteId=route.id;bus.state=BusOperatingState.Exiting;yardPath=new List<Vector2>(outward);yardTarget=1;cityVisible=false;}
        void Spend(float km){travelledKm+=km;bus.fuelLitres=Mathf.Max(0,bus.fuelLitres-km*litresPerKm);}
        void RoadStart(RoadJourney journey,BusOperatingState state)
        {
            current=journey;progress=0;bus.state=state;cityVisible=true;
            if(journey.Length>.00001f){cityPosition=journey.Position(0);direction=journey.Direction(0);}else cityPosition=current.roads.Position(portal);
        }
        void StopAt(int index){nextStop=index;dwell=stopSeconds;bus.state=BusOperatingState.AtStop;cityPosition=service.roads.Position(service.path.steps.Count>0?service.Anchor(service.stops[index].distance):portal);}
        public void Tick(float realSeconds)
        {
            if(!Active||bus.state==BusOperatingState.OutOfFuel||!float.IsFinite(realSeconds)||realSeconds<=0)return;
            if(bus.state==BusOperatingState.Exiting||bus.state==BusOperatingState.Returning&&!cityVisible)
            {
                float remaining=realSeconds*yardMetresPerSecond;yardMinutes+=realSeconds/60;
                while(remaining>0&&yardTarget<yardPath.Count)
                {
                    Vector2 delta=yardPath[yardTarget]-yardPosition;float distance=delta.magnitude;float move=Mathf.Min(distance,remaining);if(distance>.000001f)direction=delta/distance;yardPosition+=direction*move;remaining-=move;Spend(move/1000);
                    if(distance<=move+.000001f)yardTarget++;else break;
                }
                if(yardTarget>=yardPath.Count)
                {
                    if(bus.state==BusOperatingState.Exiting){RoadStart(deadhead,BusOperatingState.Deadheading);if(deadhead.Length<.00001f)StopAt(0);}
                    else {bus.state=BusOperatingState.Parked;yardPosition=outward[0];direction=Vector2.up;}
                }
                return;
            }
            if(bus.state==BusOperatingState.AtStop)
            {
                stopMinutes+=Mathf.Min(dwell,realSeconds)/60;dwell-=realSeconds;if(dwell>0)return;
                if(nextStop==service.stops.Count-1){RoadStart(home,BusOperatingState.Returning);if(home.Length<.00001f)EnterYard();}
                else {int completed=nextStop;nextStop++;current=service;progress=service.stops[completed].distance;bus.state=BusOperatingState.InService;}
                return;
            }
            if(current==null||!cityVisible)return;
            float limit=current.Length;if(bus.state==BusOperatingState.InService)limit=service.stops[nextStop].distance;
            float moveUnits=Mathf.Min(cityMetresPerSecond*cityTimeFactor*realSeconds/100,Mathf.Max(0,limit-progress));
            progress+=moveUnits;Spend(moveUnits*.1f);float minutes=moveUnits*100/cityMetresPerSecond/60;
            if(bus.state==BusOperatingState.InService)serviceMinutes+=minutes;else deadheadMinutes+=minutes;
            if(current.Length>.00001f){cityPosition=current.Position(progress);direction=current.Direction(progress);}
            if(progress+.000001f>=limit)
            {
                if(bus.state==BusOperatingState.Deadheading)StopAt(0);
                else if(bus.state==BusOperatingState.InService)StopAt(nextStop);
                else if(bus.state==BusOperatingState.Returning)EnterYard();
            }
            if(bus.fuelLitres<=0&&Active)bus.state=BusOperatingState.OutOfFuel;
        }
        void EnterYard(){cityVisible=false;bus.state=BusOperatingState.Returning;yardPath=new List<Vector2>(outward);yardPath.Reverse();yardPosition=yardPath[0];yardTarget=1;}
        public bool RequestReturn(out string error)
        {
            error=null;if(!Active||bus.state==BusOperatingState.Returning){error="駐車中、または帰庫中です";return false;}
            if(!cityVisible)
            {
                yardPath=new List<Vector2>{yardPosition};for(int i=Mathf.Min(yardTarget-1,outward.Count-1);i>=0;i--)yardPath.Add(outward[i]);yardTarget=1;bus.state=BusOperatingState.Returning;return true;
            }
            RoadAnchor origin=bus.state==BusOperatingState.AtStop?service.Anchor(service.stops[nextStop].distance):current.Anchor(progress);
            if(!service.roads.FindPath(new[]{origin,portal},out var back)){error="現在位置から帰庫できる道路経路がありません";return false;}
            RoadStart(new RoadJourney(service.roads,back),BusOperatingState.Returning);if(current.Length<.00001f)EnterYard();return true;
        }
    }
}
