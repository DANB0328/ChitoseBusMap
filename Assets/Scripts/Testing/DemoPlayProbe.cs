#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEditor;
using ChitoseDepot;
using ChitoseMap;
using ChitoseShifts;

namespace ChitoseDemo
{
    public sealed class DemoPlayProbe : MonoBehaviour
    {
        public bool capture;readonly List<string> passed=new List<string>();
        void Check(bool ok,string name){if(!ok)throw new Exception("Demo Play: "+name);passed.Add(name);}
        IEnumerator WaitSwitch(CompanySession session){float end=Time.realtimeSinceStartup+60;while(session.Busy&&Time.realtimeSinceStartup<end)yield return null;Check(!session.Busy,"Scene switching completed");}
        IEnumerator Shot(string name)
        {if(!capture)yield break;for(int f=0;f<15;f++)yield return null;yield return new WaitForEndOfFrame();ScreenCapture.CaptureScreenshot(Path.GetFullPath("Screenshots/"+name+".png"));for(int f=0;f<15;f++)yield return null;}
        IEnumerator Start()
        {
            DontDestroyOnLoad(gameObject);Directory.CreateDirectory("Tests");Directory.CreateDirectory("Screenshots");yield return null;var stack=new Stack<IEnumerator>();stack.Push(Scenario());
            while(stack.Count>0)
            {
                bool next;object item=null;try{next=stack.Peek().MoveNext();if(next)item=stack.Peek().Current;}catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);yield break;}
                if(!next){stack.Pop();continue;}if(item is IEnumerator inner){stack.Push(inner);continue;}yield return item;
            }
            File.WriteAllText("Tests/demo-play-verification.txt","PASS "+passed.Count+" checks\n"+string.Join("\n",passed)+"\nUnity "+Application.unityVersion+" / "+DateTime.Now.ToString("O")+"\nReal keyboard/mouse hardware input not simulated by this probe.");Debug.Log("CHITOSE_DEMO_PLAY_OK");EditorApplication.Exit(0);
        }
        IEnumerator Scenario()
        {
            var session=CompanySession.Ensure();var rt=DemoRuntime.Instance;var depot=FindFirstObjectByType<DepotScene>();var tools=depot.GetComponent<DepotTools>();depot.player.ManualInputEnabled=false;
            Check(rt.Company.buses.Count==1,"One initial bus");
            depot.player.Motor.SetMoveInput(Vector2.down);yield return new WaitForSeconds(2.5f);depot.player.Motor.SetMoveInput(Vector2.zero);yield return new WaitForSeconds(.2f);
            Check(depot.player.transform.position.y<0,"Walk from depot office to outdoor yard with real Rigidbody2D");
            tools.OpenBuilding();yield return Shot("10-demo-building");Check(tools.Place(new Vector2(-16.5f,-8.5f),out var reason),"Place valid extra parking: "+reason);
            Check(!tools.Place(new Vector2(-16.5f,-8.5f),out _),"Reject overlapping parking");Check(!tools.Place(new Vector2(0,8),out _),"Reject building area");Check(!tools.Place(new Vector2(6,-18),out _),"Reject road area");tools.Close();
            var body=depot.player.GetComponent<Rigidbody2D>();depot.player.transform.position=new Vector3(0,8.25f,-2);body.position=new Vector2(0,8.25f);body.linearVelocity=Vector2.zero;Physics2D.SyncTransforms();
            Check(depot.computer.TryUse(depot.player),"PC opens management map");yield return WaitSwitch(session);
            var ui=FindFirstObjectByType<RouteEditorUI>();Check(ui&&ui.Service==rt.Routes&&!ui.ReadOnly,"PC uses shared editable routes");Check(ui.CreateExample(out var error),"Save player-editable route: "+error);ui.Service.Save(ui.SavePath,out _);
            var chosen=ui.Draft;chosen.name="自由作成・千歳空港線";Check(ui.Service.SaveRoute(chosen),"Re-edit route name");Check(!rt.StartRoute(chosen.id,out _),"Runtime rejects departure without driver assignment");
            var workUI=session.GetComponent<ShiftManagementUI>();workUI.Open();workUI.routeId=chosen.id;workUI.startText="2026-12-25 06:00";workUI.endText="2026-12-25 14:00";workUI.CheckOrRegister(true);
            Check(rt.Company.workShifts.Count==2&&workUI.result.Contains("9時間未満"),"PC form rejects seven-hour rest");yield return Shot("15-shifts-rest-rejected");
            workUI.startText="2026-12-25 08:00";workUI.endText="2026-12-25 16:00";workUI.CheckOrRegister(false);Check(workUI.result.Contains("11時間未満"),"PC form warns for nine-hour rest");yield return Shot("16-shifts-rest-warning");
            workUI.driverId="driver-002";workUI.startText="2026-12-25 06:00";workUI.endText="2026-12-25 14:00";workUI.CheckOrRegister(true);Check(rt.Roster.Assigned(rt.Company.buses[0])?.driverId=="driver-002","PC form registers available driver with route and bus");yield return Shot("17-shifts-assigned");workUI.Close();
            Check(rt.StartRoute(chosen.id,out error),"Assigned arbitrary saved route starts with valid driver: "+error);Check(rt.Roster.OnDuty("driver-002"),"Departed driver becomes on duty");Check(!ui.Service.DeleteRoute(chosen.id),"Running route deletion protected");
            session.ReturnToDepot();yield return WaitSwitch(session);yield return new WaitForSeconds(1);Check(rt.Company.buses[0].state==BusOperatingState.Exiting,"Bus departs yard while city is closed");
            yield return Shot("11-demo-departure");
            float until=Time.realtimeSinceStartup+35;while(rt.Trip!=null&&!rt.Trip.cityVisible&&Time.realtimeSinceStartup<until)yield return null;Check(rt.Trip.cityVisible,"Bus passes depot gate and enters city road");
            Vector2 before=rt.Trip.cityPosition;yield return new WaitForSeconds(1);Check(Vector2.Distance(before,rt.Trip.cityPosition)>.01f,"Bus moves on road while map is closed");
            Check(session.OpenCity(true),"Open M-style quick map from yard");yield return WaitSwitch(session);ui=FindFirstObjectByType<RouteEditorUI>();Check(rt.Roster.OnDuty(rt.Company.buses[0].assignedDriverId)&&rt.Company.buses[0].assignedDriverId=="driver-002","PC and M map share assigned working driver");Check(ui.ReadOnly&&session.QuickMap&&ui.Service==rt.Routes,"M map is read-only and uses same operational data");var draft=ui.Draft;ui.NewRoute();Check(ui.Draft==draft&&!ui.CreateExample(out _),"Quick map rejects route editing operations");
            ui.view.mapCamera.orthographicSize=18;ui.view.mapCamera.transform.position=new Vector3(rt.Trip.cityPosition.x,rt.Trip.cityPosition.y,-100);ui.view.ClampCamera();ui.view.ApplyLOD();yield return Shot("12-demo-bus-quick-map");
            session.ReturnToDepot();yield return WaitSwitch(session);Check(rt.Company.builtParking.Count==1&&FindObjectsByType<ParkingSlot>(FindObjectsSortMode.None).Length==4,"Added parking survives map switches");
            Check(!rt.Refuel(out _),"Refuel during operation rejected");Check(rt.EndOperation(out error),"End operation requests on-road return: "+error);
            until=Time.realtimeSinceStartup+90;while(rt.Active&&Time.realtimeSinceStartup<until)yield return null;Check(!rt.Active&&rt.Company.buses[0].state==BusOperatingState.Parked,"Bus returns through gate to parking");
            var finished=rt.Roster.Assigned(rt.Company.buses[0]);Check(finished.state==ShiftState.Completed&&finished.hasActualEnd&&finished.drivingMinutes>0&&finished.deadheadMinutes>0,"Return records duty end, driving and deadhead history");
            Check(!rt.StartRoute(chosen.id,out _),"Completed shift cannot be reused without new assignment");
            rt.Roster.Advance(rt.Company.gameMinute+660,out _);var another=RouteService.Copy(chosen);another.id=null;another.name="運転手交代テスト線";another.points.RemoveAt(1);Check(ui.Service.SaveRoute(another),"Save different player route for driver change");
            var change=new WorkShift{driverId="driver-001",busId="bus-001",routeId=another.id,startMinute=rt.Company.gameMinute,endMinute=rt.Company.gameMinute+120};Check(rt.Roster.Register(change,id=>rt.Routes.Document.routes.Any(r=>r.id==id)).Allowed,"Register another driver for a different route");
            Check(rt.StartRoute(another.id,out _)&&rt.Trip.route.id==another.id&&rt.Company.buses[0].assignedDriverId=="driver-001","Changing driver still uses correct saved route");
            for(int i=0;i<30000&&rt.Active;i++)rt.TickOperation(.1f);Check(!rt.Active&&change.state==ShiftState.Completed,"Second driver completes selected road route and history");
            float fuel=rt.Company.buses[0].fuelLitres;Check(fuel<80&&rt.Refuel(out _)&&rt.Company.buses[0].fuelLitres>fuel,"Driving consumes fuel; parked refuel increases it");
            Check(rt.SaveCompany()&&File.Exists(rt.CompanyFile)&&File.Exists(rt.CompanyFile+".bak"),"Company, fuel and parking saved with backup");var saved=JsonUtility.FromJson<DemoSaveData>(File.ReadAllText(rt.CompanyFile));Check(saved.company.builtParking.Count==1&&saved.company.buses.Count==1,"Saved placement and bus restore data");
            var follow=depot.depotCamera.GetComponent<ChitoseDepot.Reused.CameraFollow2D>();follow.enabled=false;depot.depotCamera.orthographicSize=22;depot.depotCamera.transform.position=new Vector3(2,-1,-10);yield return Shot("13-demo-yard-final");
        }
    }
}
#endif
