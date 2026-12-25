using System;
using System.Collections.Generic;
using UnityEngine;

namespace ChitoseMap
{
    [Serializable] public class RoadNode { public string id; public float x,y; public Vector2 Position=>new Vector2(x,y); }
    [Serializable] public class RoadEdge { public string id,way,name; public int a,b; public bool forward,backward,stopAllowed; }
    [Serializable] public class TurnRule { public int via; public string fromWay,toWay,relation; public bool only,uTurn; }
    [Serializable] public class RoadGraphData { public int version; public string fingerprint; public RoadNode[] nodes; public RoadEdge[] edges; public TurnRule[] restrictions; }
    [Serializable] public class RoadAnchor { public string edgeId; public float t; public RoadAnchor(){} public RoadAnchor(string id,float fraction){edgeId=id;t=fraction;} }
    public class RoadStep { public int edge; public float fromT,toT; }
    public class RoadPath
    {
        public readonly List<RoadStep> steps=new List<RoadStep>();
        public float length;
        public List<Vector2> Points(RoadNetwork roads)
        {
            var result=new List<Vector2>();
            foreach(var step in steps){var a=roads.Position(step.edge,step.fromT);var b=roads.Position(step.edge,step.toT);if(result.Count==0)result.Add(a);result.Add(b);}
            return result;
        }
    }
    // The graph is independent of rendering/UI. Every output step is part of an allowed OSM segment.
    public sealed class RoadNetwork
    {
        public readonly RoadGraphData data;
        readonly Dictionary<string,int> byId=new Dictionary<string,int>();
        readonly Dictionary<long,List<int>> spatial=new Dictionary<long,List<int>>();
        readonly Dictionary<int,List<TurnRule>> turns=new Dictionary<int,List<TurnRule>>();
        static long Cell(int x,int y)=>((long)x<<32)^(uint)y;
        public RoadNetwork(RoadGraphData graph)
        {
            if(graph==null||graph.version!=1||graph.nodes==null||graph.edges==null)throw new ArgumentException("Invalid road graph");
            data=graph;
            for(int i=0;i<data.edges.Length;i++)
            {
                var e=data.edges[i];if(e.a<0||e.b<0||e.a>=data.nodes.Length||e.b>=data.nodes.Length||(!e.forward&&!e.backward))throw new ArgumentException("Invalid road edge");
                byId.Add(e.id,i);var a=data.nodes[e.a].Position;var b=data.nodes[e.b].Position;
                for(int x=Mathf.FloorToInt(Mathf.Min(a.x,b.x));x<=Mathf.FloorToInt(Mathf.Max(a.x,b.x));x++)
                for(int y=Mathf.FloorToInt(Mathf.Min(a.y,b.y));y<=Mathf.FloorToInt(Mathf.Max(a.y,b.y));y++)
                {long key=Cell(x,y);if(!spatial.TryGetValue(key,out var list))spatial[key]=list=new List<int>();list.Add(i);}
            }
            foreach(var r in data.restrictions??Array.Empty<TurnRule>()){if(!turns.TryGetValue(r.via,out var list))turns[r.via]=list=new List<TurnRule>();list.Add(r);}
        }
        public bool Valid(RoadAnchor anchor,bool stop=false)=>anchor!=null&&float.IsFinite(anchor.t)&&anchor.t>=0&&anchor.t<=1&&anchor.edgeId!=null&&byId.TryGetValue(anchor.edgeId,out int i)&&(!stop||data.edges[i].stopAllowed);
        public Vector2 Position(int edge,float t){var e=data.edges[edge];return Vector2.Lerp(data.nodes[e.a].Position,data.nodes[e.b].Position,t);}
        public Vector2 Position(RoadAnchor a)=>Position(byId[a.edgeId],a.t);
        public string RoadName(RoadAnchor a)
        {
            if(!Valid(a))return "道路なし";string name=data.edges[byId[a.edgeId]].name;
            switch(name){case "service":return "構内・接続道路";case "residential":return "生活道路";case "unclassified":case "road":return "一般道路（名称なし）";case "living_street":return "生活道路";default:return name;}
        }
        public bool Snap(Vector2 p,float radius,bool stop,out RoadAnchor anchor)
        {
            anchor=null;float best=radius*radius;var checkedEdges=new HashSet<int>();
            for(int x=Mathf.FloorToInt(p.x-radius);x<=Mathf.FloorToInt(p.x+radius);x++)
            for(int y=Mathf.FloorToInt(p.y-radius);y<=Mathf.FloorToInt(p.y+radius);y++)
            {
                if(!spatial.TryGetValue(Cell(x,y),out var list))continue;
                foreach(int i in list)
                {
                    if(!checkedEdges.Add(i))continue;var e=data.edges[i];if(stop&&!e.stopAllowed)continue;
                    var a=data.nodes[e.a].Position;var d=data.nodes[e.b].Position-a;
                    float t=Mathf.Clamp01(Vector2.Dot(p-a,d)/d.sqrMagnitude);float distance=(p-(a+d*t)).sqrMagnitude;
                    if(distance<=best){best=distance;anchor=new RoadAnchor(e.id,t);}
                }
            }
            return anchor!=null;
        }
        sealed class Arc {public int from,to,edge;public float t0,t1,length;}
        sealed class Split {public float t;public int node;}
        sealed class Queue
        {
            readonly List<(long key,float score)> heap=new List<(long,float)>();
            public int Count=>heap.Count;
            public void Push(long key,float score){heap.Add((key,score));int i=heap.Count-1;while(i>0){int p=(i-1)/2;if(heap[p].score<=score)break;heap[i]=heap[p];i=p;}heap[i]=(key,score);}
            public (long key,float score) Pop(){var result=heap[0];var last=heap[heap.Count-1];heap.RemoveAt(heap.Count-1);if(heap.Count==0)return result;int i=0;while(i*2+1<heap.Count){int j=i*2+1;if(j+1<heap.Count&&heap[j+1].score<heap[j].score)j++;if(heap[j].score>=last.score)break;heap[i]=heap[j];i=j;}heap[i]=last;return result;}
        }
        bool TurnAllowed(int node,Arc incoming,Arc outgoing)
        {
            if(incoming==null||!turns.TryGetValue(node,out var rules))return true;
            string from=data.edges[incoming.edge].way,to=data.edges[outgoing.edge].way;
            bool hasOnly=false,matchedOnly=false;
            foreach(var rule in rules)
            {
                if(rule.fromWay!=from)continue;
                if(rule.only){hasOnly=true;matchedOnly|=rule.toWay==to;}
                else if(rule.toWay==to&&(!rule.uTurn||incoming.edge==outgoing.edge&&Mathf.Sign(incoming.t1-incoming.t0)!=Mathf.Sign(outgoing.t1-outgoing.t0)))return false;
            }
            return !hasOnly||matchedOnly;
        }
        // Ordered anchors are solved together. Stops/waypoints NEVER clear incoming-turn history.
        public bool FindPath(IReadOnlyList<RoadAnchor> anchors,out RoadPath path)
        {
            path=null;if(anchors==null||anchors.Count<2)return false;
            var positions=new List<Vector2>();foreach(var n in data.nodes)positions.Add(n.Position);
            var splits=new Dictionary<int,List<Split>>();var targets=new int[anchors.Count];
            for(int i=0;i<anchors.Count;i++)
            {
                var a=anchors[i];if(!Valid(a))return false;int edge=byId[a.edgeId];var e=data.edges[edge];
                if(a.t<=0.000001f){targets[i]=e.a;continue;}if(a.t>=.999999f){targets[i]=e.b;continue;}
                if(!splits.TryGetValue(edge,out var list))splits[edge]=list=new List<Split>();
                var existing=list.Find(s=>Mathf.Abs(s.t-a.t)<.000001f);
                if(existing!=null){targets[i]=existing.node;continue;}
                int node=positions.Count;positions.Add(Position(edge,a.t));targets[i]=node;list.Add(new Split{t=a.t,node=node});
            }
            var adjacency=new List<int>[positions.Count];for(int i=0;i<adjacency.Length;i++)adjacency[i]=new List<int>();
            var arcs=new List<Arc>();
            void Add(int from,int to,int edge,float t0,float t1){var arc=new Arc{from=from,to=to,edge=edge,t0=t0,t1=t1,length=Vector2.Distance(positions[from],positions[to])};adjacency[from].Add(arcs.Count);arcs.Add(arc);}
            for(int i=0;i<data.edges.Length;i++)
            {
                var e=data.edges[i];var list=splits.TryGetValue(i,out var s)?new List<Split>(s):new List<Split>();list.Add(new Split{t=0,node=e.a});list.Add(new Split{t=1,node=e.b});list.Sort((a,b)=>a.t.CompareTo(b.t));
                for(int j=1;j<list.Count;j++){var a=list[j-1];var b=list[j];if(e.forward)Add(a.node,b.node,i,a.t,b.t);if(e.backward)Add(b.node,a.node,i,b.t,a.t);}
            }
            int stride=arcs.Count+1,stage=1;while(stage<targets.Length&&targets[stage]==targets[0])stage++;
            long start=(long)stage*stride;var distance=new Dictionary<long,float>{{start,0}};var parent=new Dictionary<long,long>();var queue=new Queue();
            float Heuristic(int node,int phase){float h=0;if(phase<targets.Length){h=Vector2.Distance(positions[node],positions[targets[phase]]);for(int j=phase+1;j<targets.Length;j++)h+=Vector2.Distance(positions[targets[j-1]],positions[targets[j]]);}return h;}
            queue.Push(start,Heuristic(targets[0],stage));long goal=-1;
            while(queue.Count>0)
            {
                var item=queue.Pop();long key=item.key;int phase=(int)(key/stride),incomingIndex=(int)(key%stride)-1;var incoming=incomingIndex<0?null:arcs[incomingIndex];int node=incoming==null?targets[0]:incoming.to;
                float g=distance[key];if(item.score>g+Heuristic(node,phase)+.0001f)continue;
                if(phase==targets.Length){goal=key;break;}
                foreach(int id in adjacency[node])
                {
                    var arc=arcs[id];if(!TurnAllowed(node,incoming,arc))continue;
                    int nextPhase=phase;while(nextPhase<targets.Length&&targets[nextPhase]==arc.to)nextPhase++;
                    long next=(long)nextPhase*stride+id+1;float cost=g+arc.length;
                    if(distance.TryGetValue(next,out float old)&&old<=cost+.000001f)continue;
                    distance[next]=cost;parent[next]=key;queue.Push(next,cost+Heuristic(arc.to,nextPhase));
                }
            }
            if(goal<0)return false;path=new RoadPath{length=distance[goal]};
            for(long k=goal;k!=start;k=parent[k]){int id=(int)(k%stride)-1;var arc=arcs[id];path.steps.Add(new RoadStep{edge=arc.edge,fromT=arc.t0,toT=arc.t1});}
            path.steps.Reverse();return true;
        }
    }
}
