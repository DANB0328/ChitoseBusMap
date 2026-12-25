using System;
using UnityEngine;

namespace ChitoseMap
{
    [Serializable] public class MapLayer { public string name,color; public float[] vertices; public int[] triangles; }
    [Serializable] public class MapData { public float[] bounds; public MapLayer[] layers; public MapLandmark[] landmarks; }
    [Serializable] public class MapLandmark { public string name,osm_id; public double lat,lon; }
    [ExecuteAlways]
    public class MapView : MonoBehaviour
    {
        public Camera mapCamera;
        public RouteEditorUI routeEditor;
        public Vector4 bounds;
        public GameObject buildings,largeBuildings,minorRoads,minorEdges;
        public MapLandmark[] landmarks;
        public Font japaneseFont;
        public float minZoom=3,maxZoom=110;
        public bool showBuildings=true,showRail=true,showNature=true;
        public GameObject rail,railDash,forest,park,farmland;
        GUIStyle title,label,small,button,chip;
        Texture2D rounded,marker;
        Vector2 previousMouse;
        bool dragging;
        int dragButton;
        public static Vector2 Project(double lat,double lon) => new Vector2((float)((lon-141.73)*Math.PI/180*6378137*Math.Cos(42.835*Math.PI/180)/100),(float)((lat-42.835)*Math.PI/180*6378137/100));
        void OnEnable() { if(mapCamera) ApplyLOD(); }
        void OnDrawGizmos()
        {
#if UNITY_EDITOR
            if(landmarks==null)return;
            foreach(var m in landmarks)
            {
                var p=Project(m.lat,m.lon);var position=new Vector3(p.x,p.y,-3);
                Gizmos.color=new Color(.40f,.55f,.48f);Gizmos.DrawSphere(position,.35f);
                UnityEditor.Handles.Label(position,m.name,new GUIStyle{font=japaneseFont,fontSize=14,normal={textColor=new Color(.23f,.30f,.29f)}});
            }
#endif
        }
        void Update()
        {
            if(ChitoseShifts.ShiftManagementUI.Visible)return;
            if(!Application.isPlaying||!mapCamera)return;
            var mouse=(Vector2)Input.mousePosition;
            bool routing=routeEditor&&routeEditor.isActiveAndEnabled;
            bool overUI=routing?routeEditor.OverUI(mouse):mouse.y>Screen.height-126 || mouse.y<62 || mouse.x>Screen.width-92;
            bool leftAllowed=!routing||!routeEditor.ControlsLeftMouse;
            if(!overUI&&(Input.GetMouseButtonDown(1)||leftAllowed&&Input.GetMouseButtonDown(0))) {dragging=true;dragButton=Input.GetMouseButtonDown(1)?1:0;previousMouse=mouse;}
            if(Input.GetMouseButtonUp(dragButton))dragging=false;
            if(dragging) { var delta=mouse-previousMouse;PanPixels(delta);previousMouse=mouse; }
            float scroll=Input.mouseScrollDelta.y;
            if(Mathf.Abs(scroll)>0.01f&&!overUI) ZoomAt(mouse,Mathf.Pow(0.82f,scroll));
            if(Input.GetKeyDown(KeyCode.Home))SetPreset(0);
            ApplyLOD();
        }
        public void PanPixels(Vector2 delta) {var p=mapCamera.transform.position;p.x-=delta.x*mapCamera.orthographicSize*2/Screen.height;p.y-=delta.y*mapCamera.orthographicSize*2/Screen.height;mapCamera.transform.position=p;ClampCamera();}
        public void ZoomAt(Vector2 pixel,float factor)
        {
            Vector3 before=mapCamera.ScreenToWorldPoint(new Vector3(pixel.x,pixel.y,100));
            mapCamera.orthographicSize=Mathf.Clamp(mapCamera.orthographicSize*factor,minZoom,maxZoom);
            Vector3 after=mapCamera.ScreenToWorldPoint(new Vector3(pixel.x,pixel.y,100));
            mapCamera.transform.position+=before-after;ClampCamera();ApplyLOD();
        }
        public void ClampCamera()
        {
            var p=mapCamera.transform.position;float y=mapCamera.orthographicSize,x=y*mapCamera.aspect;
            p.x=x*2>bounds.z-bounds.x?(bounds.x+bounds.z)/2:Mathf.Clamp(p.x,bounds.x+x,bounds.z-x);
            p.y=y*2>bounds.w-bounds.y?(bounds.y+bounds.w)/2:Mathf.Clamp(p.y,bounds.y+y,bounds.w-y);
            mapCamera.transform.position=p;
        }
        public void SetPreset(int id)
        {
            Vector2 p;float zoom;
            if(id==1){p=Project(42.829,141.654);zoom=23;}
            else if(id==2){p=Project(42.794,141.713);zoom=29;}
            else if(id==3){p=Project(42.884,141.716);zoom=29;}
            else {p=new Vector2((bounds.x+bounds.z)/2,(bounds.y+bounds.w)/2);zoom=110;}
            mapCamera.transform.position=new Vector3(p.x,p.y,-100);mapCamera.orthographicSize=zoom;ClampCamera();ApplyLOD();
        }
        public void ApplyLOD()
        {
            if(!mapCamera)return;float z=mapCamera.orthographicSize;
            Active(buildings,showBuildings&&z<38);Active(largeBuildings,showBuildings&&z<65);
            Active(minorRoads,z<65);Active(minorEdges,z<38);Active(rail,showRail);Active(railDash,showRail);
            Active(forest,showNature);Active(park,showNature);Active(farmland,showNature);
        }
        static void Active(GameObject g,bool b){if(g&&g.activeSelf!=b)g.SetActive(b);}
        void Styles()
        {
            if(rounded)return;
            rounded=new Texture2D(32,32);marker=new Texture2D(32,32);
            for(int y=0;y<32;y++)for(int x=0;x<32;x++)
            {
                float dx=Mathf.Max(6-x,x-25),dy=Mathf.Max(6-y,y-25);
                rounded.SetPixel(x,y,new Color(1,1,1,Mathf.Clamp01(6.5f-Mathf.Sqrt(Mathf.Max(0,dx)*Mathf.Max(0,dx)+Mathf.Max(0,dy)*Mathf.Max(0,dy)))));
                marker.SetPixel(x,y,new Color(1,1,1,Mathf.Clamp01(15.3f-Vector2.Distance(new Vector2(x,y),new Vector2(15.5f,15.5f)))));
            }
            rounded.Apply();marker.Apply();
            title=Text(28,FontStyle.Bold,new Color(.25f,.33f,.33f));label=Text(15,FontStyle.Bold,new Color(.26f,.34f,.34f));small=Text(12,FontStyle.Normal,new Color(.39f,.46f,.46f));
            button=new GUIStyle(label){alignment=TextAnchor.MiddleCenter};button.normal.background=rounded;button.hover.background=rounded;button.active.background=rounded;button.padding=new RectOffset(12,12,5,5);
            chip=new GUIStyle(label){alignment=TextAnchor.MiddleLeft};chip.normal.background=rounded;chip.padding=new RectOffset(12,10,3,3);
        }
        GUIStyle Text(int size,FontStyle weight,Color c){var s=new GUIStyle{font=japaneseFont,fontSize=size,fontStyle=weight};s.normal.textColor=c;return s;}
        void Card(Rect r,Color c){var old=GUI.color;GUI.color=c;GUI.DrawTexture(r,rounded);GUI.color=old;}
        bool Button(Rect r,string text,bool selected=false){var old=GUI.backgroundColor;GUI.backgroundColor=selected?new Color(.74f,.86f,.79f):new Color(.99f,.98f,.95f);bool v=GUI.Button(r,text,button);GUI.backgroundColor=old;return v;}
        void OnGUI()
        {
            if(!mapCamera)return;GUI.depth=0;Styles();float scale=Mathf.Min(Screen.width/1600f,Screen.height/900f);GUI.matrix=Matrix4x4.Scale(new Vector3(scale,scale,1));float W=Screen.width/scale,H=Screen.height/scale;
            bool routing=Application.isPlaying&&routeEditor&&routeEditor.isActiveAndEnabled;float left=routing?370:24;float menu=routing?370:452;
            DrawLandmarks(W,H,scale);
            if(!routing){
            Card(new Rect(24,22,408,96),new Color(1,.99f,.96f,.97f));
            GUI.Label(new Rect(44,31,370,38),"ちとせ、まちの地図。",title);
            GUI.Label(new Rect(46,78,370,24),"CHITOSE  /  HOKKAIDO     •     MAP STUDY 01",small);
            }
            string[] names={"全景","千歳市街","空港・Rapidus","キウス"};
            for(int i=0;i<4;i++)if(Button(new Rect(menu+i*145,30,133,38),names[i]))SetPreset(i);
            if(Button(new Rect(menu,80,132,31),"建物 "+(showBuildings?"ON":"OFF"),showBuildings)){showBuildings=!showBuildings;ApplyLOD();}
            if(Button(new Rect(menu+144,80,132,31),"鉄道 "+(showRail?"ON":"OFF"),showRail)){showRail=!showRail;ApplyLOD();}
            if(Button(new Rect(menu+288,80,132,31),"緑地 "+(showNature?"ON":"OFF"),showNature)){showNature=!showNature;ApplyLOD();}
            GUI.Label(new Rect(W-72,148,50,24),"N ↑",label);
            if(Button(new Rect(W-74,195,46,44),"＋"))ZoomAt(new Vector2(Screen.width/2,Screen.height/2),.8f);
            if(Button(new Rect(W-74,247,46,44),"−"))ZoomAt(new Vector2(Screen.width/2,Screen.height/2),1.25f);
            Card(new Rect(left,H-76,routing?650:570,50),new Color(1,.99f,.96f,.96f));
            GUI.Label(new Rect(left+16,H-67,630,25),routing?"右ドラッグ：移動  /  ホイール：拡縮  /  路線は道路上だけに作成できます":"ドラッグで移動    /    ホイールで拡大・縮小    /    Homeで全景",small);
            Card(new Rect(W-472,H-76,448,50),new Color(1,.99f,.96f,.97f));
            if(GUI.Button(new Rect(W-456,H-63,420,27),"© OpenStreetMap contributors  ·  ODbL",small))Application.OpenURL("https://www.openstreetmap.org/copyright");
            float units=mapCamera.orthographicSize*2;float desired=units*100/5;float pow=Mathf.Pow(10,Mathf.Floor(Mathf.Log10(desired)));float metres=(desired/pow>=5?5:desired/pow>=2?2:1)*pow;
            float length=metres/100/units*Screen.height/scale;
            Card(new Rect(left,H-128,length+34,40),new Color(1,.99f,.96f,.96f));
            GUI.Label(new Rect(left+14,H-126,180,21),metres>=1000?(metres/1000)+" km":metres+" m",small);
            var old=GUI.color;GUI.color=new Color(.35f,.44f,.43f);GUI.DrawTexture(new Rect(left+16,H-103,length,3),Texture2D.whiteTexture);GUI.color=old;
        }
        void DrawLandmarks(float W,float H,float scale)
        {
            if(landmarks==null)return;
            var occupied=new System.Collections.Generic.List<Rect>();
            var points=new System.Collections.Generic.List<Vector2>();
            foreach(var m in landmarks){Vector3 screen=mapCamera.WorldToScreenPoint(Project(m.lat,m.lon));points.Add(new Vector2(screen.x/scale,(Screen.height-screen.y)/scale));}
            foreach(var m in landmarks)
            {
                Vector2 world=Project(m.lat,m.lon);Vector3 p=mapCamera.WorldToScreenPoint(world);float x=p.x/scale,y=(Screen.height-p.y)/scale;
                if(x<8||x>W-90||y<135||y>H-140)continue;
                bool factory=m.name.Contains("Rapidus");bool airport=m.name=="新千歳空港";
                var color=factory?new Color(.64f,.53f,.72f):airport?new Color(.40f,.65f,.73f):new Color(.39f,.57f,.51f);
                var old=GUI.color;GUI.color=color;GUI.DrawTexture(new Rect(x-9,y-9,18,18),marker);GUI.color=Color.white;GUI.DrawTexture(new Rect(x-3,y-3,6,6),marker);GUI.color=old;
                float width=label.CalcSize(new GUIContent(m.name)).x+24;var r=new Rect(x+14,y-16,width,32);
                if(r.xMax>W-94)r.x=x-width-14;
                for(int tries=0;tries<8;tries++)
                {
                    bool hit=false;
                    foreach(var q in occupied)if(r.Overlaps(q)){hit=true;break;}
                    if(!hit)foreach(var q in points)if(r.Overlaps(new Rect(q.x-11,q.y-11,22,22))){hit=true;break;}
                    if(!hit)break;r.y+=35;
                }
                if(r.y>H-143)r.y=y-65;
                occupied.Add(r);Card(r,new Color(1,.99f,.96f,.95f));GUI.Label(new Rect(r.x+11,r.y+4,r.width-16,26),m.name,label);
            }
        }
    }
}
