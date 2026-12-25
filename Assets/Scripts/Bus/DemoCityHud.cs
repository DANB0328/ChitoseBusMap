using System.Linq;
using UnityEngine;
using ChitoseDepot;
using ChitoseMap;
using ChitoseShifts;

namespace ChitoseDemo
{
    public sealed class DemoCityHud : MonoBehaviour
    {
        static Rect marker;
        GameObject cityBus;MapView view;bool follow;Vector2 scroll;
        public static bool BlocksPointer(Vector2 mouse)
        {
            if(ShiftManagementUI.Visible)return true;
            if(!CompanySession.Instance||CompanySession.Instance.InDepot)return false;
            float s=DemoGui.Scale;return new Rect(Screen.width-324*s,Screen.height-858*s,300*s,732*s).Contains(mouse)||marker.Contains(new Vector2(mouse.x,Screen.height-mouse.y));
        }
        void Update()
        {
            var runtime=GetComponent<DemoRuntime>();var session=CompanySession.Instance;
            if(!session||session.InDepot){if(cityBus)cityBus.SetActive(false);return;}
            if(!view||!view.gameObject.activeInHierarchy)view=FindFirstObjectByType<MapView>();
            marker=default;
            bool visible=runtime.Trip!=null&&runtime.Trip.cityVisible&&runtime.Active;
            if(!cityBus)
            {
                var assets=Resources.Load<DemoAssets>("DemoAssets");if(assets&&assets.busPrefab){cityBus=Instantiate(assets.busPrefab,transform);cityBus.name="City demo bus";foreach(var c in cityBus.GetComponentsInChildren<Collider2D>())c.enabled=false;}
            }
            if(cityBus)
            {
                cityBus.SetActive(visible&&view);if(visible&&view)
                {
                    var trip=runtime.Trip;cityBus.transform.position=new Vector3(trip.cityPosition.x,trip.cityPosition.y,-6);cityBus.transform.localScale=Vector3.one*Mathf.Clamp(view.mapCamera.orthographicSize*.006f,.10f,.7f);
                    if(trip.direction.sqrMagnitude>.00001f)cityBus.transform.rotation=Quaternion.Euler(0,0,Mathf.Atan2(trip.direction.y,trip.direction.x)*Mathf.Rad2Deg-90);
                    if(Input.GetMouseButtonDown(0)||Input.GetMouseButtonDown(1)||Mathf.Abs(Input.mouseScrollDelta.y)>.01f)follow=false;
                    var screen=view.mapCamera.WorldToScreenPoint(trip.cityPosition);marker=new Rect(screen.x-18*DemoGui.Scale,Screen.height-screen.y-22*DemoGui.Scale,120*DemoGui.Scale,44*DemoGui.Scale);
                    if(!ShiftManagementUI.Visible&&Input.GetMouseButtonDown(0)&&marker.Contains(new Vector2(Input.mousePosition.x,Screen.height-Input.mousePosition.y)))runtime.Notice="01号車を選択：担当運転手と次の停留所は右パネルに表示しています";
                    if(follow&&!ShiftManagementUI.Visible){view.mapCamera.transform.position=new Vector3(trip.cityPosition.x,trip.cityPosition.y,-100);view.ClampCamera();}
                }
            }
        }
        void OnGUI()
        {
            var session=CompanySession.Instance;if(!session||session.InDepot)return;var rt=GetComponent<DemoRuntime>();if(rt==null||rt.Company.buses.Count==0)return;
            DemoGui.Begin(-15);float W=Screen.width/DemoGui.Scale;float x=W-324;var bus=rt.Company.buses[0];
            if(rt.Trip!=null&&rt.Trip.cityVisible&&rt.Active&&view)
            {
                var p=view.mapCamera.WorldToScreenPoint(rt.Trip.cityPosition);float bx=p.x/DemoGui.Scale,by=(Screen.height-p.y)/DemoGui.Scale;
                DemoGui.Card(new Rect(bx-15,by-19,30,38),new Color(1,.99f,.94f,.98f));DemoGui.Card(new Rect(bx-9,by-14,18,28),new Color(.39f,.65f,.57f));DemoGui.Card(new Rect(bx-6,by-10,12,5),new Color(.88f,.96f,.89f));DemoGui.Card(new Rect(bx-6,by+8,12,3),new Color(.80f,.90f,.82f));
                DemoGui.Card(new Rect(bx+19,by-14,79,29),new Color(1,.99f,.94f,.98f));GUI.Label(new Rect(bx+27,by-9,70,24),"01号車",DemoGui.Small);
            }
            DemoGui.Card(new Rect(x,126,300,732),new Color(.995f,.985f,.945f,.98f));GUI.Label(new Rect(x+18,140,270,29),session.QuickMap?"運行状況 / 簡易マップ":"バス運行モニター",DemoGui.Title);
            GUI.Label(new Rect(x+18,179,268,23),GameClock.Format(rt.Company.gameMinute),DemoGui.Small);
            GUI.enabled=!ShiftManagementUI.Visible;
            if(!session.QuickMap&&DemoGui.Btn(new Rect(x+18,209,264,35),"運転手・シフト管理"))GetComponent<ShiftManagementUI>().Open();
            GUI.Label(new Rect(x+18,257,270,26),"01号車　"+DemoRuntime.StateName(bus.state),DemoGui.Label);
            var assigned=rt.Routes.Document.routes.Find(r=>r.id==bus.assignedRouteId);
            GUI.Label(new Rect(x+18,292,267,39),"路線："+(assigned?.name??"未割当て"),DemoGui.Wrap);
            GUI.Label(new Rect(x+18,338,268,27),"運転手："+rt.Roster.DriverName(bus.assignedDriverId),DemoGui.Label);
            string location=rt.Trip!=null&&rt.Active?(rt.Trip.cityVisible?"市街地 XY "+rt.Trip.cityPosition.ToString("F1"):"営業所内 "+rt.Trip.yardPosition.ToString("F1")):"営業所・駐車枠";
            GUI.Label(new Rect(x+18,374,268,38),"現在位置："+location,DemoGui.Wrap);
            GUI.Label(new Rect(x+18,418,268,39),"次："+(rt.Trip!=null&&rt.Active?rt.Trip.NextStopName:"営業所で待機"),DemoGui.Wrap);
            GUI.Label(new Rect(x+18,465,268,24),"燃料 "+bus.fuelLitres.ToString("0.0")+" / "+bus.tankLitres.ToString("0")+" L",DemoGui.Small);
            DemoGui.Card(new Rect(x+18,493,264,8),new Color(.85f,.88f,.80f));DemoGui.Card(new Rect(x+18,493,264*Mathf.Clamp01(bus.fuelLitres/bus.tankLitres),8),new Color(.49f,.71f,.60f));
            if(DemoGui.Btn(new Rect(x+18,514,264,32),follow?"追従中（地図ドラッグで解除）":"走行中のバスを追う",follow)&&rt.Trip!=null&&rt.Trip.cityVisible)
            {follow=!follow;if(view){view.mapCamera.orthographicSize=Mathf.Min(view.mapCamera.orthographicSize,18);view.ApplyLOD();}}
            if(session.QuickMap)
                GUI.Label(new Rect(x+18,570,264,97),"確認専用です。バスをクリックして\n担当・位置・状態を確認できます。\n勤務登録・路線編集はPCから。\nM / Escで閉じます。",DemoGui.Wrap);
            else
            {
                GUI.enabled=!rt.Active&&!ShiftManagementUI.Visible;
                scroll=GUI.BeginScrollView(new Rect(x+15,562,272,72),scroll,new Rect(0,0,249,rt.Routes.Document.routes.Count*30));
                for(int i=0;i<rt.Routes.Document.routes.Count;i++){var route=rt.Routes.Document.routes[i];if(DemoGui.Btn(new Rect(0,i*30,249,27),route.name,rt.SelectedRouteId==route.id))rt.SelectedRouteId=route.id;}GUI.EndScrollView();
                if(DemoGui.Btn(new Rect(x+18,646,264,31),"選択路線の勤務を登録する")){GetComponent<ShiftManagementUI>().routeId=rt.SelectedRouteId;GetComponent<ShiftManagementUI>().Open();}
                if(DemoGui.Btn(new Rect(x+18,691,125,34),"運行開始")){if(!rt.StartRoute(bus.assignedRouteId,out var error))rt.Notice=error;}
                GUI.enabled=rt.Active&&!ShiftManagementUI.Visible;if(DemoGui.Btn(new Rect(x+153,691,129,34),"運行終了・帰庫")){if(!rt.EndOperation(out var error))rt.Notice=error;}GUI.enabled=true;
            }
            GUI.enabled=true;
            GUI.Label(new Rect(x+18,740,266,23),"市街地の表示速度 ×"+rt.TimeFactor.ToString("0"),DemoGui.Small);
            GUI.Label(new Rect(x+18,775,268,75),rt.SaveError??rt.RouteError??rt.Notice??"路線保存 → 勤務登録 → 運行開始",DemoGui.Wrap);
        }
    }
}
