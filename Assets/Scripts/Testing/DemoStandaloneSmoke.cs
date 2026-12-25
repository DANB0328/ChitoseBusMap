using System;
using System.IO;
using System.Linq;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using ChitoseDepot;
using ChitoseMap;
using ChitoseShifts;

namespace ChitoseDemo
{
    // Only activated by explicit QA command-line flags. Normal double-click play never runs automated actions.
    public sealed class DemoStandaloneSmoke : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]static void Boot()
        {var args=Environment.GetCommandLineArgs();if(args.Contains("--demo-self-test")||args.Contains("--demo-restore-test"))new GameObject("Standalone QA").AddComponent<DemoStandaloneSmoke>();}
        readonly List<string> checks=new List<string>();
        void Check(bool ok,string name){if(!ok)throw new Exception("Standalone QA: "+name);checks.Add(name);}
        IEnumerator Start()
        {
            DontDestroyOnLoad(gameObject);yield return null;var stack=new Stack<IEnumerator>();stack.Push(Scenario());
            while(stack.Count>0)
            {
                object item=null;bool next;try{next=stack.Peek().MoveNext();if(next)item=stack.Peek().Current;}catch(Exception e){Debug.LogException(e);File.WriteAllText(Path.Combine(DemoRuntime.Instance.StorageDirectory,"standalone-failure.txt"),e.ToString());Application.Quit(1);yield break;}
                if(!next){stack.Pop();continue;}if(item is IEnumerator inner){stack.Push(inner);continue;}yield return item;
            }
            string name=Environment.GetCommandLineArgs().Contains("--demo-restore-test")?"standalone-restore.txt":"standalone-smoke.txt";
            File.WriteAllText(Path.Combine(DemoRuntime.Instance.StorageDirectory,name),"PASS "+checks.Count+" checks\n"+string.Join("\n",checks)+"\nUnity Windows Player "+Application.unityVersion);Debug.Log("CHITOSE_DEMO_STANDALONE_OK");Application.Quit(0);
        }
        IEnumerator Switch(CompanySession session){float end=Time.realtimeSinceStartup+60;while(session.Busy&&Time.realtimeSinceStartup<end)yield return null;Check(!session.Busy,"Scene loaded in Windows build");}
        IEnumerator Scenario()
        {
            var rt=DemoRuntime.Instance;var session=CompanySession.Instance;var depot=FindFirstObjectByType<DepotScene>();var tools=depot.GetComponent<DepotTools>();Check(depot&&rt.Company.buses.Count==1,"Depot and initial bus loaded from built data");
            if(Environment.GetCommandLineArgs().Contains("--demo-restore-test"))
            {Check(rt.Company.builtParking.Count==1&&FindObjectsByType<ParkingSlot>(FindObjectsSortMode.None).Length==4,"Additional parking restored after restart");Check(rt.Company.drivers.Count==2&&rt.Company.workShifts.Count==3&&rt.Company.workShifts.Last().state==ShiftState.Completed,"Driver history restored after Windows restart");Check(rt.Routes.Document.routes.Count==1,"User route restored after restart");Check(rt.Company.buses[0].state==BusOperatingState.Parked&&rt.Company.buses[0].fuelLitres>80,"Fuel and parked recovery restored after restart");yield break;}
            depot.player.ManualInputEnabled=false;depot.player.Motor.SetMoveInput(Vector2.down);yield return new WaitForSeconds(2.5f);depot.player.Motor.SetMoveInput(Vector2.zero);yield return new WaitForFixedUpdate();Check(depot.player.transform.position.y<0,"Walk through door into yard in Windows player");
            tools.OpenBuilding();Check(tools.Place(new Vector2(-16.5f,-8.5f),out _),"Construct and persist parking in Windows player");tools.Close();
            depot.player.transform.position=new Vector3(0,8.25f,-2);depot.player.GetComponent<Rigidbody2D>().position=new Vector2(0,8.25f);Physics2D.SyncTransforms();Check(depot.computer.TryUse(depot.player),"PC interaction in Windows player");yield return Switch(session);
            var ui=FindFirstObjectByType<RouteEditorUI>();Check(ui.CreateExample(out _),"Create editable route in built player");ui.Service.Save(ui.SavePath,out _);Check(!rt.StartRoute(ui.Draft.id,out _),"Built player rejects driverless departure");
            var form=session.GetComponent<ShiftManagementUI>();form.Open();form.routeId=ui.Draft.id;form.startText="2026-12-25 06:00";form.endText="2026-12-25 14:00";form.CheckOrRegister(true);Check(rt.Company.workShifts.Count==2,"Built PC form rejects insufficient rest");form.driverId="driver-002";form.CheckOrRegister(true);form.Close();
            Check(rt.StartRoute(ui.Draft.id,out _)&&rt.Roster.OnDuty("driver-002"),"Start saved route with valid working driver");session.ReturnToDepot();yield return Switch(session);
            float timeout=Time.realtimeSinceStartup+40;while(!rt.Trip.cityVisible&&Time.realtimeSinceStartup<timeout)yield return null;Check(rt.Trip.cityVisible,"Bus exits depot via gate into city");Vector2 before=rt.Trip.cityPosition;yield return new WaitForSeconds(.6f);Check(Vector2.Distance(before,rt.Trip.cityPosition)>.01f,"Background bus progresses while city is hidden");
            session.OpenCity(true);yield return Switch(session);ui=FindFirstObjectByType<RouteEditorUI>();Check(rt.Company.buses[0].assignedDriverId=="driver-002"&&rt.Roster.OnDuty("driver-002"),"PC and M map share active driver");Check(ui.ReadOnly&&ui.Service==rt.Routes,"Quick map is read-only and shares trip state");
            ui.view.mapCamera.orthographicSize=18;ui.view.mapCamera.transform.position=new Vector3(rt.Trip.cityPosition.x,rt.Trip.cityPosition.y,-100);ui.view.ApplyLOD();
            for(int f=0;f<10;f++)yield return null;yield return new WaitForEndOfFrame();ScreenCapture.CaptureScreenshot(Path.Combine(rt.StorageDirectory,"standalone-bus.png"));for(int f=0;f<10;f++)yield return null;
            session.ReturnToDepot();yield return Switch(session);Check(rt.EndOperation(out _),"Terminate service and return via roads");timeout=Time.realtimeSinceStartup+90;while(rt.Active&&Time.realtimeSinceStartup<timeout)yield return null;Check(!rt.Active,"Bus returned and parked in Windows player");Check(rt.Roster.Assigned(rt.Company.buses[0]).state==ShiftState.Completed&&rt.Roster.Assigned(rt.Company.buses[0]).deadheadMinutes>0,"Return persists actual work and deadhead");Check(rt.Refuel(out _)&&rt.Company.buses[0].fuelLitres>80,"Refuel and save in Windows player");rt.SaveCompany();
        }
    }
}
