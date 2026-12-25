using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using ChitoseMap;
using ChitoseDepot;

namespace ChitoseDemo.Editor
{
    public static class DemoTests
    {
        public static void Run()
        {
            var checks=new List<string>();void Check(bool value,string text){if(!value)throw new Exception("Demo test: "+text);checks.Add(text);}
            var routes=new RouteService(ChitoseMap.Editor.RouteTests.RealRoads());Check(ChitoseMap.Editor.RouteTests.Sample(routes,out var route),"Existing arbitrary route service creates a valid route");
            Check(routes.roads.Snap(MapView.Project(42.824,141.649),1.5f,true,out var portal),"Depot portal snaps to bus-accessible OSM road");
            var bus=CompanyData.CreateInitial().buses[0];Check(BusTrip.Plan(routes,route,bus,portal,out var trip,out var error),"Plan depot deadhead, user route and road return: "+error);
            Check(trip.service.stops.Count==3&&trip.service.stops[0].distance<.001f&&Mathf.Abs(trip.service.stops[2].distance-trip.service.Length)<.01f,"Stop distances preserve route order");
            var seen=new HashSet<BusOperatingState>();var states=new List<string>();float oldFuel=bus.fuelLitres;trip.Begin();int stoppingFrames=0;bool allOnRoad=true;float elapsed=0;
            for(int i=0;i<30000&&trip.Active;i++)
            {
                seen.Add(bus.state);if(states.Count==0||states[states.Count-1]!=bus.state.ToString())states.Add(bus.state.ToString());if(bus.state==BusOperatingState.AtStop)stoppingFrames++;
                trip.Tick(.1f);elapsed+=.1f;
                if(trip.cityVisible&&trip.current!=null&&trip.current.Length>.000001f)
                {
                    var expected=bus.state==BusOperatingState.AtStop?trip.service.Position(trip.service.stops[trip.nextStop].distance):trip.current.Position(trip.progress);
                    if(Vector2.Distance(trip.cityPosition,expected)>.0001f)allOnRoad=false;
                }
            }
            Check(bus.state==BusOperatingState.Parked&&elapsed<600,"Full departure, service, terminal and return finish parked");
            Check(new[]{BusOperatingState.Exiting,BusOperatingState.Deadheading,BusOperatingState.InService,BusOperatingState.AtStop,BusOperatingState.Returning}.All(s=>seen.Contains(s)),"All six required operating states reached (including parked)");
            Check(stoppingFrames>=85,"Three stops dwell for approximately three seconds each");Check(allOnRoad,"Every city movement sample remains exactly on graph journey");
            Check(bus.fuelLitres<oldFuel&&bus.fuelLitres>0,"Driving consumes fuel and trip reserve prevents exhaustion");Check(trip.deadheadMinutes>0&&trip.serviceMinutes>0,"Deadhead and revenue-driving durations separated from driver data");
            Check(!BusTrip.Plan(routes,route,new BusRecord{fuelLitres=0,state=BusOperatingState.Parked},portal,out _,out _),"Insufficient fuel prevents departure");
            var changed=RouteService.Copy(route);changed.name="User-made second route";changed.id=null;changed.points.RemoveAt(1);Check(routes.SaveRoute(changed),"Route with a different user stop sequence saved");
            var secondBus=CompanyData.CreateInitial().buses[0];Check(BusTrip.Plan(routes,changed,secondBus,portal,out var second,out _),"Second free route (not hardcoded sample) can operate");second.Begin();
            for(int i=0;i<2000&&secondBus.state!=BusOperatingState.InService;i++)second.Tick(.1f);
            Check(secondBus.state==BusOperatingState.InService&&second.RequestReturn(out _),"Stop operation from current on-road position requests valid return");
            for(int i=0;i<5000&&second.Active;i++)second.Tick(.1f);Check(secondBus.state==BusOperatingState.Parked,"Early service termination returns to parking");
            routes.IsRouteLocked=id=>id==route.id;Check(!routes.DeleteRoute(route.id)&&!routes.SaveRoute(route),"Active route cannot be deleted or overwritten");
            Check(!routes.TryMoveStop(route.points[0].stopId,routes.Document.stops[0].anchor),"Active route stop cannot be moved");routes.IsRouteLocked=null;
            Check(DepotTools.Overlap(new Rect(0,0,4,8),new Rect(3,1,4,8))&&!DepotTools.Overlap(new Rect(0,0,4,8),new Rect(5,0,4,8)),"Parking overlap test");
            var depot=UnityEngine.Object.FindFirstObjectByType<DepotScene>();Check(depot&&depot.GetComponent<DepotTools>()&&UnityEngine.Object.FindObjectsByType<BusIdentity>(FindObjectsSortMode.None).Length==1,"Saved demo scene has depot tools and exactly one bus");
            Check(Resources.Load<DemoAssets>("DemoAssets").fuelPrefab&&Resources.Load<DemoAssets>("DemoAssets").parkingPrefab,"Replaceable fuel and parking prefabs");
            Check(!new UnconfiguredDriverWorkRules().CanAssign(new DriverRecord(),new DriverInterval(),out _),"Real driver assignment still fails closed without labor rules");
            Directory.CreateDirectory("Tests");File.WriteAllText("Tests/demo-core-verification.txt","PASS "+checks.Count+" checks\n"+string.Join("\n",checks)+"\nTrip states: "+string.Join(" -> ",states)+" -> Parked\nSimulated real demo duration: "+elapsed.ToString("0.0")+" sec\nUnity "+Application.unityVersion);
            ChitoseDepot.Editor.DepotTests.Run();Debug.Log("CHITOSE_DEMO_CORE_TESTS_OK");
        }
        public static void PlayVerify(){Prepare(false);}
        public static void Capture(){Prepare(true);}
        static void Prepare(bool capture)
        {
            try
            {
                SessionState.SetString("ChitoseDemo.TestStorage",Path.GetFullPath("Tests/DemoRun-"+Guid.NewGuid().ToString("N")));EditorSceneManager.OpenScene("Assets/ChitoseDepot/Scenes/Depot.unity");if(capture)ChitoseMap.Editor.MapCapture.ConfigureGameView();
                new GameObject("Demo scenario verification").AddComponent<DemoPlayProbe>().capture=capture;EditorApplication.EnterPlaymode();
            }
            catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}
        }
    }
}
