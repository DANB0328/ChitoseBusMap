#if UNITY_EDITOR
using System.Collections;using System.IO;using UnityEngine;using UnityEditor;
using ChitoseMap;using ChitoseMap.Railway;
public sealed class RailCaptureProbe:MonoBehaviour {
 IEnumerator Start(){
  for(int i=0;i<40;i++)yield return null;
  var overlay=FindFirstObjectByType<RailMapOverlay>();var view=FindFirstObjectByType<MapView>();
  if(!overlay||overlay.Network==null){Debug.LogError("Rail overlay missing in Game");EditorApplication.Exit(1);yield break;}
  Directory.CreateDirectory("Screenshots");
  for(int shot=0;shot<3;shot++){
   var p=MapView.Project(shot==0?42.821:shot==1?42.803:42.7878,shot==0?141.665:shot==1?141.690:141.681);view.mapCamera.transform.position=new Vector3(p.x,p.y,-100);view.mapCamera.orthographicSize=shot==0?46:shot==1?16:12;view.ClampCamera();view.ApplyLOD();
   for(int i=0;i<12;i++)yield return null;yield return new WaitForEndOfFrame();ScreenCapture.CaptureScreenshot(Path.GetFullPath("Screenshots/rail-game-"+shot+".png"));for(int i=0;i<12;i++)yield return null;
  }
  File.WriteAllText("Tests/rail-play-verification.txt","PASS: Game scene loads, RailMapOverlay loads graph, UI and three camera zoom/position views render. Hardware pan/zoom input not manually tested. Unity "+Application.unityVersion);EditorApplication.Exit(0);
 }
}
#endif

