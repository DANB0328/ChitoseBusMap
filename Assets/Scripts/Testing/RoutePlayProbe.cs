#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Collections;
using UnityEngine;
using UnityEditor;

namespace ChitoseMap
{
    public class RoutePlayProbe : MonoBehaviour
    {
        public bool capture;
        IEnumerator Start()
        {
            yield return null;var ui=GetComponent<RouteEditorUI>();
            string error=null;bool ready=false;
            try
            {
                if(ui.Service==null||ui.InputLocked)throw new Exception("Route UI did not initialize");
                if(!ui.CreateExample(out error))throw new Exception(error);
                var route=ui.Draft;var firstPath=ui.DraftPath;
                if(firstPath==null||firstPath.steps.Count<3)throw new Exception("Sample has no road path");
                // Insert an actual point on the first leg before Minami-Chitose, then recalculate.
                var mid=firstPath.steps[Math.Min(10,firstPath.steps.Count-1)];var edge=ui.Service.roads.data.edges[mid.edge];
                route.points.Insert(1,new RoutePoint{waypoint=new RoadAnchor(edge.id,(mid.fromT+mid.toT)/2)});ui.Refresh();
                if(ui.DraftPath==null||!ui.Service.SaveRoute(route))throw new Exception("Road waypoint failed");
                if(!ui.Service.Save(ui.SavePath,out error))throw new Exception(error);
                var reload=new RouteService(ui.Service.roads);if(!reload.Load(ui.SavePath,out error)||reload.Document.routes.Count!=1)throw new Exception("Runtime persistence failed: "+error);
                var lines=ui.GetComponentsInChildren<LineRenderer>();var line=lines.Last();var points=ui.DraftPath.Points(ui.Service.roads);
                if(line.positionCount!=points.Count)throw new Exception("LineRenderer removed road geometry");
                for(int i=0;i<points.Count;i++)if(((Vector2)line.GetPosition(i)-points[i]).sqrMagnitude>.000001f)throw new Exception("LineRenderer shortcut");
                ui.view.mapCamera.orthographicSize=34;var center=MapView.Project(42.808,141.664);ui.view.mapCamera.transform.position=new Vector3(center.x,center.y,-100);ui.view.ApplyLOD();
                File.WriteAllText("Tests/route-play-verification.txt","PASS: actual UI Awake, 3 bus stops + road waypoint, shared routing, runtime save/load in isolated test file, actual LineRenderer vertices match every graph step.\n"+points.Count+" rendered points / "+(ui.DraftPath.length*.1f).ToString("0.000")+" km\nUnity "+Application.unityVersion+"\nReal mouse input not simulated.");ready=true;
            }
            catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}
            if(!ready)yield break;
            for(int i=0;i<20;i++)yield return null;
            if(capture)
            {
                yield return new WaitForEndOfFrame();ScreenCapture.CaptureScreenshot(Path.GetFullPath("Screenshots/05-road-route-editor.png"));
                for(int i=0;i<20;i++)yield return null;
            }
            Debug.Log("CHITOSE_ROUTE_PLAY_OK");EditorApplication.Exit(0);
        }
    }
}
#endif
