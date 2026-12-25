using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine;

namespace ChitoseMap
{
    public class RouteEditorUI : MonoBehaviour
    {
        public MapView view;
        [Tooltip("道路への吸着距離（メートル）。近くに道路がなければ設置不可")]
        [Range(3,40)]public float snapDistanceMetres=20;
        public enum Tool { Browse,AddStop,MoveStop,RouteStops,Waypoint }
        public Tool mode;
        public RouteService Service {get;private set;}
        public bool ReadOnly;
        public BusRoute Draft {get;private set;}
        public RoadPath DraftPath {get;private set;}
#if UNITY_EDITOR
        [HideInInspector] public string testSavePath;
#endif
        public string SavePath
        {
            get{
#if UNITY_EDITOR
                if(!string.IsNullOrEmpty(testSavePath))return testSavePath;
#endif
                return ChitoseDemo.DemoRuntime.Instance.RouteFile;
            }
        }
        public string Status {get;private set;}="バス停を道路上に置いて、路線を作りましょう。";
        public bool ControlsLeftMouse=>!ReadOnly&&mode!=Tool.Browse;
        public bool InputLocked {get;private set;}
        string selectedStop,loadError,moveDrag;
        RoadAnchor preview;
        Vector2 stopScroll,pointScroll,routeScroll;
        RouteMapRenderer mapRenderer;
        GUIStyle title,label,small,button,textfield,wrap;
        Texture2D background,circle;
        Texture2D rounded;
        readonly string[] colors={"#D77898","#5A9D9A","#8878B4","#DDA15B","#6997C4","#A3A450"};
        float Scale=>Mathf.Min(Screen.width/1600f,Screen.height/900f);
        public bool OverUI(Vector2 mouse)
        {
            float s=Scale;return mouse.x<350*s||mouse.y>Screen.height-126*s||mouse.y<80*s||mouse.x>Screen.width-92*s||ChitoseDemo.DemoCityHud.BlocksPointer(mouse);
        }
        void Awake()
        {
            if(!view)view=FindFirstObjectByType<MapView>();
            try
            {
                var source=Resources.Load<TextAsset>("RoadGraph");if(!source)throw new Exception("RoadGraph.jsonがありません。道路グラフを生成してください。");
                var runtime=ChitoseDemo.DemoRuntime.Instance;runtime.SelectRouteStorage(SavePath);Service=runtime.Routes;
                mapRenderer=gameObject.AddComponent<RouteMapRenderer>();
                loadError=runtime.RouteError;if(loadError!=null){InputLocked=true;Status="保存データを読み込めません。元ファイルは保持しています。";}
                Refresh();
            }
            catch(Exception e){loadError=e.Message;InputLocked=true;Status=e.Message;Debug.LogError("Route editor: "+e.Message);}
        }
        void Update()
        {
            if(ChitoseShifts.ShiftManagementUI.Visible)return;
            if(Service==null||InputLocked||!view||ReadOnly)return;
            if(Input.GetKeyDown(KeyCode.Escape)){mode=Tool.Browse;moveDrag=null;preview=null;Status="地図操作に戻りました。編集中の路線は保持しています。";}
            var mouse=(Vector2)Input.mousePosition;
            if(OverUI(mouse)){preview=null;if(Input.GetMouseButtonUp(0))moveDrag=null;return;}
            Vector2 world=view.mapCamera.ScreenToWorldPoint(new Vector3(mouse.x,mouse.y,100));
            preview=null;if(mode==Tool.AddStop||mode==Tool.MoveStop||mode==Tool.Waypoint)Service.roads.Snap(world,snapDistanceMetres/100,mode!=Tool.Waypoint,out preview);
            if(Input.GetMouseButtonDown(0))
            {
                var stop=HitStop(mouse);
                if(mode==Tool.Browse){if(stop!=null)selectedStop=stop.id;}
                else if(mode==Tool.AddStop)AddStop(preview);
                else if(mode==Tool.RouteStops)
                {
                    if(stop==null){Status="路線に追加するバス停をクリックしてください。";return;}
                    if(Draft==null)NewRoute();
                    if(Draft.points.Count>=80){Status="1路線のポイントは80個までです。";return;}
                    Draft.points.Add(new RoutePoint{stopId=stop.id});selectedStop=stop.id;Refresh();
                }
                else if(mode==Tool.Waypoint)
                {
                    if(Draft==null){Status="先に新規路線を作成してください。";return;}
                    if(preview==null){Status="設置不可：通行可能な道路から離れています。";return;}
                    if(Draft.points.Count>=80){Status="1路線のポイントは80個までです。";return;}
                    Draft.points.Add(new RoutePoint{waypoint=RouteService.Copy(preview)});Refresh();
                }
                else if(mode==Tool.MoveStop)
                {
                    if(stop!=null){selectedStop=stop.id;moveDrag=stop.id;}
                    else MoveSelected(preview);
                }
            }
            if(mode==Tool.MoveStop&&Input.GetMouseButtonUp(0)&&moveDrag!=null){MoveSelected(preview);moveDrag=null;}
        }
        BusStop HitStop(Vector2 mouse)
        {
            BusStop closest=null;float best=16*Scale;
            foreach(var stop in Service.Document.stops){var p=(Vector2)view.mapCamera.WorldToScreenPoint(Service.roads.Position(stop.anchor));float d=Vector2.Distance(mouse,p);if(d<best){best=d;closest=stop;}}
            return closest;
        }
        void Persist(){if(!Service.Save(SavePath,out var error))Status="保存失敗（メモリー内の編集は保持）："+error;}
        void AddStop(RoadAnchor anchor)
        {
            if(anchor==null){Status="設置不可：道路がない場所や、バスが通れない道路には置けません。";return;}
            if(!Service.TryAddStop("バス停 "+(Service.Document.stops.Count+1),anchor,out var stop)){Status="設置不可：既存バス停に近すぎます。";return;}
            selectedStop=stop.id;Status="道路に吸着してバス停を設置しました。";Persist();Refresh(false);
        }
        void MoveSelected(RoadAnchor anchor)
        {
            if(string.IsNullOrEmpty(selectedStop)){Status="先に移動するバス停を選択してください。";return;}
            if(anchor==null||!Service.TryMoveStop(selectedStop,anchor,Draft)){Status="移動不可：道路外・重複・路線の接続不可。元の位置を維持しました。";return;}
            Status="バス停を移動し、関係する路線を再計算しました。";Persist();Refresh(false);
        }
        public void NewRoute(){if(ReadOnly)return;Draft=new BusRoute{name="新しい路線",color=colors[0]};DraftPath=null;mode=Tool.RouteStops;Refresh();}
        public void Refresh(bool updateStatus=true)
        {
            if(Service==null||!mapRenderer)return;mapRenderer.Clear();DraftPath=null;
            foreach(var route in Service.Document.routes)if(Draft==null||Draft.id!=route.id)if(Service.TryPath(route,out var path))mapRenderer.Add(Service.roads,path,route.color,false);
            if(Draft!=null&&Draft.points.Count>=2)
            {
                if(Service.TryPath(Draft,out var path)){DraftPath=path;mapRenderer.Add(Service.roads,path,Draft.color,true);if(updateStatus)Status="道路上の経路："+(path.length*.1f).ToString("0.00")+" km";}
                else if(updateStatus)Status="接続不可：この順序では道路・通行制限を満たす経路がありません。";
            }
            else if(updateStatus&&Draft!=null)Status="バス停を運行順に選択してください（始点と終点が必要）。";
        }
        public bool CreateExample(out string error)
        {
            error=null;if(ReadOnly){error="簡易マップは確認専用です";return false;}var made=new List<BusStop>();
            var coords=new[]{MapView.Project(42.8282573,141.6518556),MapView.Project(42.8085307,141.6749514),MapView.Project(42.7878079,141.6808693)};
            var names=new[]{"千歳駅付近（例）","南千歳駅付近（例）","空港ターミナル付近（例）"};
            foreach(var p in coords)
            {
                if(!Service.roads.Snap(p,1.5f,true,out var anchor)||!Service.TryAddStop(names[made.Count],anchor,out var stop))
                {foreach(var s in made)Service.DeleteStop(s.id);error="サンプルを設置できません（既存停留所との重複など）。";return false;}made.Add(stop);
            }
            var draft=new BusRoute{name="千歳・空港 おためし線",color=colors[0]};foreach(var s in made)draft.points.Add(new RoutePoint{stopId=s.id});
            if(!Service.SaveRoute(draft)){foreach(var s in made)Service.DeleteStop(s.id);error="サンプル経路が接続不可です。";return false;}
            Draft=RouteService.Copy(draft);selectedStop=made[0].id;Refresh();view.SetPreset(1);return true;
        }
        void Styles()
        {
            if(background)return;background=Texture2D.whiteTexture;circle=new Texture2D(32,32);rounded=new Texture2D(32,32);
            for(int y=0;y<32;y++)for(int x=0;x<32;x++)
            {
                circle.SetPixel(x,y,new Color(1,1,1,Mathf.Clamp01(15.5f-Vector2.Distance(new Vector2(x,y),new Vector2(15.5f,15.5f)))));
                float dx=Mathf.Max(0,Mathf.Max(5-x,x-26)),dy=Mathf.Max(0,Mathf.Max(5-y,y-26));rounded.SetPixel(x,y,new Color(1,1,1,Mathf.Clamp01(5.5f-Mathf.Sqrt(dx*dx+dy*dy))));
            }
            circle.Apply();rounded.Apply();
            GUIStyle Text(int size,FontStyle weight){var s=new GUIStyle{font=view?view.japaneseFont:null,fontSize=size,fontStyle=weight};s.normal.textColor=new Color(.25f,.34f,.33f);return s;}
            title=Text(23,FontStyle.Bold);label=Text(14,FontStyle.Bold);small=Text(12,FontStyle.Normal);wrap=new GUIStyle(small){wordWrap=true};
            button=new GUIStyle(label){fontSize=13,alignment=TextAnchor.MiddleCenter,border=new RectOffset(6,6,6,6)};button.normal.background=rounded;button.hover.background=rounded;button.active.background=rounded;button.hover.textColor=label.normal.textColor;button.active.textColor=label.normal.textColor;
            textfield=new GUIStyle(small){fontSize=14,padding=new RectOffset(8,8,6,4),border=new RectOffset(6,6,6,6)};textfield.normal.background=rounded;textfield.focused.background=rounded;textfield.focused.textColor=label.normal.textColor;
        }
        void Fill(Rect r,Color c){var old=GUI.color;GUI.color=c;GUI.DrawTexture(r,background);GUI.color=old;}
        bool Button(float x,float y,float w,float h,string text,bool active=false){var old=GUI.backgroundColor;GUI.backgroundColor=active?new Color(.64f,.84f,.73f):new Color(.92f,.95f,.88f);bool hit=GUI.Button(new Rect(x,y,w,h),text,button);GUI.backgroundColor=old;return hit;}
        void OnGUI()
        {
            if(ChitoseShifts.ShiftManagementUI.Visible)return;
            if(!view)return;Styles();GUI.depth=-5;float s=Scale;GUI.matrix=Matrix4x4.Scale(new Vector3(s,s,1));float H=Screen.height/s;
            DrawMarkers(s,H);Fill(new Rect(0,0,344,H),new Color(.98f,.975f,.94f,1));Fill(new Rect(343,0,2,H),new Color(.80f,.85f,.79f));
            GUI.Label(new Rect(20,20,310,34),"ちとせ バス路線工房",title);GUI.Label(new Rect(20,56,310,24),"道路をつないで、まちをつなごう。",small);
            if(InputLocked)
            {
                GUI.Label(new Rect(20,100,300,140),Status+"\n"+loadError,wrap);
                GUI.Label(new Rect(20,250,300,150),"保存先：\n"+SavePath+"\n\n保存ファイルは削除・上書きしていません。内容を確認して別名へ退避し、再生し直してください。",wrap);return;
            }
            if(Service==null)return;
            if(ReadOnly)
            {
                GUI.Label(new Rect(20,97,300,26),"簡易マップ / 確認専用",label);
                GUI.Label(new Rect(20,139,300,80),"路線編集・バス割当ては運行管理室のPCから行います。\n\nM / Escで営業所へ戻れます。",wrap);
                GUI.Label(new Rect(20,240,300,25),"保存済み路線 "+Service.Document.routes.Count+"件",label);
                for(int i=0;i<Mathf.Min(12,Service.Document.routes.Count);i++)GUI.Label(new Rect(20,278+i*30,300,26),Service.Document.routes[i].name,small);
                GUI.Label(new Rect(20,H-80,300,50),"地図はドラッグ・ホイールで操作できます。\nバスはこの画面を閉じても走り続けます。",wrap);return;
            }
            if(Button(18,90,95,30,"地図操作",mode==Tool.Browse))mode=Tool.Browse;
            if(Button(120,90,95,30,"バス停新設",mode==Tool.AddStop))mode=Tool.AddStop;
            if(Button(222,90,103,30,"バス停移動",mode==Tool.MoveStop))mode=Tool.MoveStop;
            GUI.Label(new Rect(20,133,300,24),"01  バス停  /  "+Service.Document.stops.Count,label);
            stopScroll=GUI.BeginScrollView(new Rect(18,159,308,118),stopScroll,new Rect(0,0,280,Service.Document.stops.Count*30));
            for(int i=0;i<Service.Document.stops.Count;i++){var stop=Service.Document.stops[i];if(Button(0,i*30,280,27,stop.name,selectedStop==stop.id))selectedStop=stop.id;}GUI.EndScrollView();
            var selected=Service.Document.stops.Find(x=>x.id==selectedStop);
            if(selected!=null)
            {
                string name=GUI.TextField(new Rect(20,281,203,28),selected.name??"",48,textfield);if(name!=selected.name){selected.name=name;Persist();}
                if(Button(232,281,91,28,"削除"))
                {
                    bool draftUses=Draft!=null&&Draft.points.Exists(p=>p.stopId==selected.id);
                    if(draftUses||!Service.DeleteStop(selected.id))Status="このバス停は路線で使用中です。先に路線の一覧から外してください。";
                    else {selectedStop=null;Status="バス停を削除しました。";Persist();Refresh(false);}
                }
                GUI.Label(new Rect(20,312,300,21),Service.roads.RoadName(selected.anchor),small);
            }
            GUI.Label(new Rect(20,342,300,24),"02  路線を編集",label);
            if(Button(20,371,300,30,"＋ 新規路線（現在の下書きは破棄）"))NewRoute();
            if(Draft!=null)
            {
                Draft.name=GUI.TextField(new Rect(20,412,300,28),Draft.name??"",48,textfield);
                for(int i=0;i<colors.Length;i++){ColorUtility.TryParseHtmlString(colors[i],out var c);var old=GUI.color;GUI.color=c;if(Button(20+i*50,448,43,25,Draft.color==colors[i]?"●":"")){Draft.color=colors[i];Refresh(false);}GUI.color=old;}
                if(Button(20,483,145,29,"バス停を順番に選択",mode==Tool.RouteStops))mode=Tool.RouteStops;
                if(Button(175,483,145,29,"通過点を道路に追加",mode==Tool.Waypoint))mode=Tool.Waypoint;
                pointScroll=GUI.BeginScrollView(new Rect(18,522,310,135),pointScroll,new Rect(0,0,286,Draft.points.Count*29));
                for(int i=0;i<Draft.points.Count;i++)
                {
                    var point=Draft.points[i];string name=point.IsStop?Service.Document.stops.Find(x=>x.id==point.stopId)?.name:"◇ 通過点";
                    GUI.Label(new Rect(0,i*29+3,178,24),(i+1)+". "+name,small);
                    if(Button(179,i*29,30,25,"↑")&&i>0){var a=Draft.points[i-1];Draft.points[i-1]=point;Draft.points[i]=a;Refresh();}
                    if(Button(213,i*29,30,25,"↓")&&i+1<Draft.points.Count){var a=Draft.points[i+1];Draft.points[i+1]=point;Draft.points[i]=a;Refresh();}
                    if(Button(247,i*29,30,25,"×")){Draft.points.RemoveAt(i);Refresh();break;}
                }
                GUI.EndScrollView();
                if(Button(20,666,192,31,"路線を保存")){if(Service.SaveRoute(Draft)){Status="路線を保存しました。";Persist();Refresh(false);}else Status="保存不可：運行中の路線は終了後に編集します。2つ以上のバス停と接続可能な順序が必要です。";}
                if(Button(222,666,98,31,"編集終了")){Draft=null;DraftPath=null;mode=Tool.Browse;Refresh(false);}
            }
            else GUI.Label(new Rect(20,420,300,40),"新規路線を作るか、保存済み路線を選択。",wrap);
            float savedY=Draft!=null?708:480;
            GUI.Label(new Rect(20,savedY,300,23),"保存済み路線  /  "+Service.Document.routes.Count,label);
            float listHeight=Mathf.Max(40,Mathf.Min(95,H-150-savedY-28));
            routeScroll=GUI.BeginScrollView(new Rect(18,savedY+28,310,listHeight),routeScroll,new Rect(0,0,286,Service.Document.routes.Count*30));
            for(int i=0;i<Service.Document.routes.Count;i++)
            {
                var route=Service.Document.routes[i];
                if(Button(0,i*30,241,27,route.name)){Draft=RouteService.Copy(route);mode=Tool.RouteStops;Refresh();}
                if(Button(247,i*30,30,27,"×")){if(!Service.DeleteRoute(route.id)){Status="運行中の路線は削除できません。帰庫後に削除してください。";break;}if(Draft?.id==route.id)Draft=null;Persist();Refresh(false);break;}
            }
            GUI.EndScrollView();
            if(Draft==null&&Button(20,savedY+listHeight+66,300,31,"千歳駅→空港のサンプルを作成")){if(CreateExample(out var error))Persist();else Status=error;}
            Fill(new Rect(12,H-112,320,100),new Color(.90f,.94f,.87f));GUI.Label(new Rect(23,H-103,298,67),Status,wrap);GUI.Label(new Rect(23,H-35,300,22),"右ドラッグ：地図移動  /  Esc：地図操作",small);
        }
        void DrawMarkers(float scale,float H)
        {
            if(Service==null)return;
            foreach(var stop in Service.Document.stops)
            {
                var world=Service.roads.Position(stop.anchor);var p=view.mapCamera.WorldToScreenPoint(world);float x=p.x/scale,y=(Screen.height-p.y)/scale;if(x<350||y<125||y>H-80)continue;
                var old=GUI.color;GUI.color=stop.id==selectedStop?new Color(.79f,.41f,.54f):new Color(.35f,.58f,.54f);GUI.DrawTexture(new Rect(x-10,y-10,20,20),circle);GUI.color=Color.white;GUI.DrawTexture(new Rect(x-4,y-4,8,8),circle);GUI.color=old;
                Fill(new Rect(x+13,y-13,Mathf.Min(205,label.CalcSize(new GUIContent(stop.name)).x+12),27),new Color(1,.99f,.96f,.95f));GUI.Label(new Rect(x+19,y-10,202,24),stop.name,label);
            }
            if(Draft!=null)
            {
                foreach(var point in Draft.points)if(!point.IsStop&&Service.roads.Valid(point.waypoint))
                {var p=view.mapCamera.WorldToScreenPoint(Service.roads.Position(point.waypoint));Fill(new Rect(p.x/scale-5,(Screen.height-p.y)/scale-5,10,10),new Color(.62f,.49f,.73f));}
            }
            if(preview!=null)
            {
                var p=view.mapCamera.WorldToScreenPoint(Service.roads.Position(preview));var old=GUI.color;GUI.color=new Color(.46f,.69f,.59f,.8f);GUI.DrawTexture(new Rect(p.x/scale-12,(Screen.height-p.y)/scale-12,24,24),circle);GUI.color=old;
            }
        }
    }
}
