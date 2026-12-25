using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using ChitoseMap.Railway;
namespace ChitoseMap.Editor {
public static class RailTests {
 public static void Run(){try{
 var n=new RailNetwork(JsonUtility.FromJson<RailData>(Resources.Load<TextAsset>("RailNetwork").text));int checks=0;void C(bool ok,string reason){if(!ok)throw new Exception(reason);checks++;}
 C(n.Data.tracks.Length==205,"Track count");C(n.Data.stations.Length==7,"Seven OSM stations");
 foreach(var node in n.Data.nodes)C(Vector2.Distance(node.Position,MapView.Project(node.lat,node.lon))<.0001f,"Coordinate conversion");
 foreach(var e in n.Data.edges){C(n.Nodes.ContainsKey(e.fromId)&&n.Nodes.ContainsKey(e.toId),"Endpoints");C(Vector2.Distance(n.Position(e.id,.5f),(n.Nodes[e.fromId].Position+n.Nodes[e.toId].Position)/2)<.0001f,"Movement interpolation");}
 var first=n.Data.stations.First(s=>s.name=="千歳");var start=n.Edges[first.trackCandidates[0].edgeId].fromId;
 foreach(var s in n.Data.stations){C(s.trackCandidates.Length>0,"Station link");C(s.trackCandidates[0].distanceMetres<10,"Station nearest track under 10m");C(n.PhysicallyConnected(start,n.Edges[s.trackCandidates[0].edgeId].fromId),"Station connected: "+s.name);}
 foreach(var b in n.Data.boundaries)C(n.Nodes[b.nodeId].boundary,"Boundary metadata");
 ChitoseGame.Editor.CityDataTests.Run();ChitoseGame.Editor.MonthTests.Run();RouteTests.Run();
 Directory.CreateDirectory("Tests");File.WriteAllText("Tests/rail-unity-verification.txt","PASS "+checks+" rail assertions; CityDataTests, MonthTests and RouteTests completed. Unity "+Application.unityVersion);Debug.Log("RAIL_TESTS_OK");
 }catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}}
 public static void Capture(){EditorSceneManager.OpenScene("Assets/Scenes/Game.unity");MapCapture.ConfigureGameView();new GameObject("Rail capture").AddComponent<RailCaptureProbe>();EditorApplication.EnterPlaymode();}
}}
