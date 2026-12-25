using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ChitoseMap.Railway
{
    // Shared by Game (disabled MapView) and the legacy ChitoseMap. No scene or road graph changes.
    public sealed class RailMapOverlay : MonoBehaviour
    {
        public Color trackColor=new Color(.49f,.48f,.60f),tunnelColor=new Color(.64f,.63f,.73f),stationColor=new Color(.38f,.41f,.64f);
        public float trackWidth=.065f;
        public bool labels=true;
        // Game画面では駅をUI Toolkitで描く。IMGUIは結果の窓より手前に出てしまうため。
        public bool guiMarkers=true;
        public RailNetwork Network {get;private set;}
        MapView view;GameObject lines;Material material;GUIStyle style;bool oldRail,oldDash;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]static void Register(){SceneManager.sceneLoaded-=Loaded;SceneManager.sceneLoaded+=Loaded;}
        static void Loaded(Scene scene,LoadSceneMode mode)
        {
            foreach(var root in scene.GetRootGameObjects())foreach(var v in root.GetComponentsInChildren<MapView>(true))if(!v.GetComponent<RailMapOverlay>())v.gameObject.AddComponent<RailMapOverlay>();
        }
        void Awake()
        {
            view=GetComponent<MapView>();var source=Resources.Load<TextAsset>("RailNetwork");if(!source||!view)return;
            Network=new RailNetwork(JsonUtility.FromJson<RailData>(source.text));
            oldRail=view.rail&&view.rail.activeSelf;oldDash=view.railDash&&view.railDash.activeSelf;
            lines=new GameObject("Railway - physical OSM network");lines.transform.SetParent(transform,false);
            material=new Material(Shader.Find("Chitose/MapFlat"));
            Build(false);Build(true);
        }
        void Build(bool tunnel)
        {
            var vertices=new List<Vector3>();var triangles=new List<int>();var tracks=new Dictionary<string,RailTrack>();foreach(var t in Network.Data.tracks)tracks.Add(t.id,t);
            foreach(var e in Network.Data.edges)
            {
                if((tracks[e.trackId].tunnel!="no")==tunnel)
                {
                    var a=Network.Nodes[e.fromId].Position;var b=Network.Nodes[e.toId].Position;Vector2 delta=b-a;
                    if(delta.sqrMagnitude<.00000001f)continue;var side=new Vector2(-delta.y,delta.x).normalized*trackWidth*.5f;
                    int i=vertices.Count;foreach(var p in new[]{a-side,a+side,b+side,b-side})vertices.Add(new Vector3(p.x,p.y,-3.3f));triangles.AddRange(new[]{i,i+1,i+2,i,i+2,i+3});
                }
            }
            var go=new GameObject(tunnel?"Underground tracks (OSM)":"Surface tracks (OSM)");go.transform.SetParent(lines.transform,false);
            var mesh=new Mesh{name="Independent rail geometry"};mesh.SetVertices(vertices);mesh.SetTriangles(triangles,0);mesh.RecalculateBounds();go.AddComponent<MeshFilter>().sharedMesh=mesh;
            var renderer=go.AddComponent<MeshRenderer>();renderer.sharedMaterial=new Material(material){color=tunnel?tunnelColor:trackColor};
        }
        void LateUpdate()
        {
            if(!lines)return;lines.SetActive(view.showRail);
            // Replace the old decorative rail meshes only. Road/building visibility is unaffected.
            if(view.rail)view.rail.SetActive(false);if(view.railDash)view.railDash.SetActive(false);
        }
        void OnGUI()
        {
            if(!guiMarkers||Network==null||!view.mapCamera||!view.showRail)return;
            GUI.depth=-3;GUI.matrix=Matrix4x4.identity;
            if(style==null){style=new GUIStyle{font=Resources.Load<Font>("NotoSansCJKjp-Regular"),fontSize=13,fontStyle=FontStyle.Bold};style.normal.textColor=stationColor;}
            var camera=view.mapCamera;var rect=camera.pixelRect;var old=GUI.color;
            foreach(var station in Network.Data.stations)
            {
                Vector3 p=camera.WorldToScreenPoint(new Vector3(station.x,station.y,0));if(!rect.Contains(new Vector2(p.x,p.y))||p.z<0)continue;
                var region=new Rect(rect.x,Screen.height-rect.yMax,rect.width,rect.height);GUI.BeginGroup(region);
                float x=p.x-rect.x,y=rect.yMax-p.y;
                GUI.color=stationColor;GUI.DrawTexture(new Rect(x-6,y-6,12,12),Texture2D.whiteTexture);GUI.color=new Color(1,.98f,.88f);GUI.DrawTexture(new Rect(x-3,y-3,6,6),Texture2D.whiteTexture);GUI.color=old;
                if(labels){string text=station.name+"駅";var size=style.CalcSize(new GUIContent(text));GUI.color=new Color(1,.99f,.94f,.95f);GUI.DrawTexture(new Rect(x+9,y-11,size.x+10,23),Texture2D.whiteTexture);GUI.color=old;GUI.Label(new Rect(x+14,y-10,size.x+5,23),text,style);}
                GUI.EndGroup();
            }
            GUI.color=old;
        }
        void OnDestroy()
        {
            if(view){if(view.rail)view.rail.SetActive(oldRail);if(view.railDash)view.railDash.SetActive(oldDash);}
            if(lines){foreach(var filter in lines.GetComponentsInChildren<MeshFilter>())Destroy(filter.sharedMesh);foreach(var renderer in lines.GetComponentsInChildren<MeshRenderer>())Destroy(renderer.sharedMaterial);Destroy(lines);}if(material)Destroy(material);
        }
    }
}
