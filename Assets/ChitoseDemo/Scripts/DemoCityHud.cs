using System.Linq;
using UnityEngine;
using ChitoseDepot;
using ChitoseMap;

namespace ChitoseDemo
{
    public sealed class DemoCityHud : MonoBehaviour
    {
        GameObject cityBus;MapView view;bool follow;Vector2 scroll;
        public static bool BlocksPointer(Vector2 mouse)
        {
            if(!CompanySession.Instance||CompanySession.Instance.InDepot)return false;
            float s=DemoGui.Scale;return new Rect(Screen.width-324*s,Screen.height-775*s,300*s,649*s).Contains(mouse);
        }
        void Update()
        {
            var runtime=GetComponent<DemoRuntime>();var session=CompanySession.Instance;
            if(!session||session.InDepot){if(cityBus)cityBus.SetActive(false);return;}
            if(!view||!view.gameObject.activeInHierarchy)view=FindFirstObjectByType<MapView>();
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
                    if(follow){view.mapCamera.transform.position=new Vector3(trip.cityPosition.x,trip.cityPosition.y,-100);view.ClampCamera();}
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
            DemoGui.Card(new Rect(x,126,300,530),new Color(.995f,.985f,.945f,.98f));GUI.Label(new Rect(x+18,143,270,29),session.QuickMap?"運行状況 / 簡易マップ":"バス運行モニター",DemoGui.Title);
            GUI.Label(new Rect(x+18,187,270,28),"01号車　"+DemoRuntime.StateName(bus.state),DemoGui.Label);
            var assigned=rt.Routes.Document.routes.Find(r=>r.id==bus.assignedRouteId);GUI.Label(new Rect(x+18,224,267,47),"担当："+(assigned?.name??"未割当て"),DemoGui.Wrap);
            GUI.Label(new Rect(x+18,279,268,42),"次："+(rt.Trip!=null&&rt.Active?rt.Trip.NextStopName:"営業所で待機"),DemoGui.Wrap);
            GUI.Label(new Rect(x+18,324,268,24),"燃料 "+bus.fuelLitres.ToString("0.0")+" / "+bus.tankLitres.ToString("0")+" L",DemoGui.Small);
            DemoGui.Card(new Rect(x+18,353,264,8),new Color(.85f,.88f,.80f));DemoGui.Card(new Rect(x+18,353,264*Mathf.Clamp01(bus.fuelLitres/bus.tankLitres),8),new Color(.49f,.71f,.60f));
            if(DemoGui.Btn(new Rect(x+18,375,264,32),follow?"追従中（地図ドラッグで解除）":"走行中のバスを追う",follow)&&rt.Trip!=null&&rt.Trip.cityVisible)
            {follow=!follow;if(view){view.mapCamera.orthographicSize=Mathf.Min(view.mapCamera.orthographicSize,18);view.ApplyLOD();}}
            if(session.QuickMap)
            {
                GUI.Label(new Rect(x+18,431,264,75),"確認専用です。\n運行管理・路線編集はPCから。\nM / Escで閉じます。",DemoGui.Wrap);
            }
            else
            {
                GUI.enabled=!rt.Active;
                scroll=GUI.BeginScrollView(new Rect(x+15,419,272,87),scroll,new Rect(0,0,249,rt.Routes.Document.routes.Count*30));
                for(int i=0;i<rt.Routes.Document.routes.Count;i++){var route=rt.Routes.Document.routes[i];if(DemoGui.Btn(new Rect(0,i*30,249,27),route.name,rt.SelectedRouteId==route.id))rt.SelectedRouteId=route.id;}GUI.EndScrollView();
                if(DemoGui.Btn(new Rect(x+18,517,264,31),"選択した路線を割り当て")){if(rt.Routes.Document.routes.Any(r=>r.id==rt.SelectedRouteId)){bus.assignedRouteId=rt.SelectedRouteId;rt.SaveCompany();rt.Notice="路線を割り当てました";}else rt.Notice="先に路線を保存して選んでください";}
                if(DemoGui.Btn(new Rect(x+18,559,125,34),"運行開始")){if(!rt.StartRoute(bus.assignedRouteId,out var error))rt.Notice=error;}
                GUI.enabled=rt.Active;if(DemoGui.Btn(new Rect(x+153,559,129,34),"運行終了・帰庫")){if(!rt.EndOperation(out var error))rt.Notice=error;}GUI.enabled=true;
            }
            GUI.Label(new Rect(x+18,615,266,26),"市街地のデモ速度 ×"+rt.TimeFactor.ToString("0"),DemoGui.Small);
            if(!string.IsNullOrEmpty(rt.Notice)||rt.RouteError!=null||rt.SaveError!=null)
            {DemoGui.Card(new Rect(x,670,300,105),new Color(.92f,.96f,.87f,.98f));GUI.Label(new Rect(x+16,683,268,82),rt.SaveError??rt.RouteError??rt.Notice,DemoGui.Wrap);}
        }
    }
}
