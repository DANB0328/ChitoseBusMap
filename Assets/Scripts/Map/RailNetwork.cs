using System;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;

namespace ChitoseMap.Railway
{
    [Serializable] public sealed class RailNode {public string id,osmNodeId;public double lat,lon;public float x,y;public bool boundary;public Vector2 Position=>new Vector2(x,y);}
    [Serializable] public sealed class RailEdge {public string id,trackId,fromId,toId;public float lengthMetres,startFraction,endFraction;public int sourceSegment;}
    [Serializable] public sealed class RailTrack {public string id,osmWayId,line,usage,service,status,layer,bridge,tunnel,gauge,electrified,oneway,access,source;public string[] edgeIds;}
    [Serializable] public sealed class RailAnchor {public string edgeId,trackId,kind;public float fraction,distanceMetres,x,y;}
    [Serializable] public sealed class RailStation {public string id,osmNodeId,name,source;public double lat,lon;public float x,y;public RailAnchor[] trackCandidates;}
    [Serializable] public sealed class RailBoundary {public string nodeId,trackId,outsideOsmNodeId,reason;public int segmentIndex;public float fraction;}
    [Serializable] public sealed class RailData {public int schemaVersion;public RailNode[] nodes;public RailEdge[] edges;public RailTrack[] tracks;public RailStation[] stations;public RailBoundary[] boundaries;public string[] limitations;}
    // Physical connectivity only. No permission, train direction, signal or timetable rules are implied.
    public sealed class RailNetwork
    {
        public readonly RailData Data;
        public readonly Dictionary<string,RailNode> Nodes;
        public readonly Dictionary<string,RailEdge> Edges;
        readonly Dictionary<string,List<RailEdge>> adjacency=new Dictionary<string,List<RailEdge>>();
        public RailNetwork(RailData data)
        {
            Data=data;if(data.schemaVersion!=1)throw new InvalidOperationException("Unknown rail schema");
            Nodes=data.nodes.ToDictionary(n=>n.id);Edges=data.edges.ToDictionary(e=>e.id);
            foreach(var n in data.nodes)adjacency[n.id]=new List<RailEdge>();
            foreach(var e in data.edges){adjacency[e.fromId].Add(e);adjacency[e.toId].Add(e);}
        }
        public Vector2 Position(string edgeId,float fraction)
        {var edge=Edges[edgeId];return Vector2.Lerp(Nodes[edge.fromId].Position,Nodes[edge.toId].Position,Mathf.Clamp01(fraction));}
        public bool PhysicallyConnected(string fromNode,string toNode)
        {
            if(!Nodes.ContainsKey(fromNode)||!Nodes.ContainsKey(toNode))return false;
            var seen=new HashSet<string>{fromNode};var queue=new Queue<string>();queue.Enqueue(fromNode);
            while(queue.Count>0){var id=queue.Dequeue();if(id==toNode)return true;foreach(var e in adjacency[id]){var next=e.fromId==id?e.toId:e.fromId;if(seen.Add(next))queue.Enqueue(next);}}return false;
        }
    }
}
