using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using ChitoseDepot;

namespace ChitoseShifts.Editor
{
    public static class ShiftTests
    {
        public static void Run()
        {
            try
            {
                var checks=new List<string>();void Check(bool ok,string name){if(!ok)throw new Exception(name);checks.Add(name);}
                CompanyData Fresh()=>CompanyData.CreateInitial();
                WorkShift Shift(double start=2040,double end=2520,string driver="driver-001",string bus="bus-001")=>new WorkShift{driverId=driver,busId=bus,routeId="test-route",startMinute=start,endMinute=end};
                var c=Fresh();var roster=new WorkRoster(c);
                Check(c.drivers.Count==2&&c.drivers.Select(d=>d.driverId).Distinct().Count()==2,"Two initial drivers with unique IDs and fictional previous duty");
                Check(GameClock.Parse("2026-12-25 06:00",out var six)&&six==1800,"Full date parsing uses absolute minutes");
                Check(!GameClock.Parse("2026-02-30 06:00",out _)&&!GameClock.Parse("25 6",out _),"Invalid or ambiguous dates rejected");
                Check(!WorkRules.Evaluate(c,Shift(1800,2280)).Allowed,"23:00 to next 06:00 = 7h rest rejected");
                var nine=WorkRules.Evaluate(c,Shift(1920,2400));Check(nine.Allowed&&nine.warnings.Count>0,"23:00 to next 08:00 = 9h rest allowed with warning");
                var eleven=WorkRules.Evaluate(c,Shift());Check(eleven.Allowed&&eleven.warnings.Count==0,"23:00 to next 10:00 = 11h rest no warning");
                foreach(var pair in new[]{(539,false),(540,true),(659,true),(660,true)})
                {var result=WorkRules.Evaluate(c,Shift(1380+pair.Item1,1380+pair.Item1+60));Check(result.Allowed==pair.Item2,"Rest boundary "+pair.Item1+" minutes");if(pair.Item1>=540)Check((result.warnings.Count>0)==(pair.Item1<660),"Rest warning boundary "+pair.Item1);}
                foreach(int duration in new[]{780,781,900,901})
                {var result=WorkRules.Evaluate(c,Shift(3000,3000+duration));Check(result.Allowed==(duration<=900),"Duty limit "+duration+" minutes");if(duration<=900)Check((result.warnings.Count>0)==(duration>780),"Duty warning "+duration);}
                Check(!roster.CanDepart(c.buses[0],"test-route",10).Allowed,"Driverless departure rejected");
                Check(!roster.Register(Shift(1790,2100),_=>true).Allowed,"Past assignment rejected");
                Check(!roster.Register(Shift(),_=>false).Allowed,"Missing saved route rejected");
                Check(roster.Register(Shift(),_=>true).Allowed,"Valid shift registered and assigned");
                var registered=c.workShifts.Last();Check(c.buses[0].assignedDriverId==registered.driverId&&c.buses[0].assignedRouteId==registered.routeId,"Driver, bus and route assigned together");
                Check(!roster.CanDepart(c.buses[0],"test-route",10).Allowed,"Departure before shift start rejected");
                Check(roster.Advance(2040,out _)&&roster.CanDepart(c.buses[0],"test-route",10).Allowed,"Normal shift can depart after advancing to start");
                Check(!roster.CanDepart(c.buses[0],"wrong-route",10).Allowed,"Route mismatch rejected");
                Check(!roster.CanDepart(c.buses[0],"test-route",481).Allowed,"Trip exceeding shift end rejected");
                c.buses.Add(new BusRecord{busId="bus-002"});
                Check(!roster.Register(Shift(bus:"bus-002"),_=>true).Allowed,"Same driver on overlapping second bus rejected");
                Check(!roster.Register(Shift(driver:"driver-002"),_=>true).Allowed,"Same bus on overlapping second driver rejected");
                Check(!roster.Register(Shift(2520,2580,bus:"bus-002"),_=>true).Allowed,"Adjacent driver duty without rest rejected");
                var next=Shift(2400,2460,driver:"driver-002",bus:"bus-002");Check(roster.Register(next,_=>true).Allowed,"Different driver and bus may overlap");
                Check(roster.Cancel(next)&&next.state==ShiftState.Cancelled,"Planned assignment cancellation");
                roster.Begin(c.buses[0]);Check(roster.OnDuty("driver-001"),"Driver becomes on duty at departure");
                Check(!roster.Advance(3000,out _)&&!roster.Cancel(registered),"Cannot jump clock or cancel active work");
                c.gameMinute=2050;roster.Finish(c.buses[0]);Check(registered.state==ShiftState.Completed&&registered.actualEnd==2050,"Actual end recorded after return");
                Check(roster.Rest("driver-001")==0&&!roster.OnDuty("driver-001"),"Driver begins rest after actual return");
                Check(!roster.Register(Shift(2100,2200),_=>true).Allowed,"New work after return respects actual rest");
                Check(!roster.Advance(1900,out _),"Clock cannot be rewound to bypass rest");
                var recovered=JsonUtility.FromJson<CompanyData>(JsonUtility.ToJson(c));var restored=new WorkRoster(recovered);Check(restored.Rest("driver-001")==0&&recovered.workShifts.Count==c.workShifts.Count,"Save/reload preserves history and rest");
                recovered.workShifts[2].state=ShiftState.Active;restored.Recover();Check(recovered.workShifts[2].state==ShiftState.Interrupted,"Interrupted active work recovered without dropping history");
                var old=new CompanyData();old.depots=c.depots;old.buses.Add(new BusRecord{busId="bus-001",fuelLitres=42,assignedRouteId="old-route"});old.builtParking.Add(new BuiltParkingRecord{slotId="extra"});new WorkRoster(old);
                Check(old.drivers.Count==2&&old.buses[0].fuelLitres==42&&old.buses[0].assignedRouteId=="old-route"&&old.builtParking.Count==1,"Legacy migration preserves fuel, route and built facilities");
                WorkSeed.Ensure(old);Check(old.drivers.Count==2&&old.workShifts.Count==2,"Migration is idempotent");
                var availability=Fresh();availability.drivers[0].availableUntilMinute=2000;Check(!WorkRules.Evaluate(availability,Shift()).Allowed,"Driver availability window enforced");
                var overnight=Fresh();var overnightRoster=new WorkRoster(overnight);Check(overnightRoster.Register(Shift(2820,3300),_=>true).Allowed,"Overnight duty 25th23:00 to 26th07:00 valid");Check(!overnightRoster.Register(Shift(3720,3780),_=>true).Allowed,"Overnight duty followed by 7h rest rejected");
                var recheck=Fresh();var rr=new WorkRoster(recheck);rr.Register(Shift(),_=>true);rr.Advance(2040,out _);recheck.workShifts[0].actualEnd=1700;Check(!rr.CanDepart(recheck.buses[0],"test-route",10).Allowed,"Departure rechecks history changed after registration");
                EditorSceneManager.OpenScene("Assets/ChitoseDepot/Scenes/Depot.unity");ChitoseDemo.Editor.DemoTests.Run();
                Directory.CreateDirectory("Tests");File.WriteAllText("Tests/driver-shifts-core.txt","PASS "+checks.Count+" checks\n"+string.Join("\n",checks)+"\nUnity "+Application.unityVersion);Debug.Log("CHITOSE_SHIFTS_CORE_OK");
            }
            catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}
        }
    }
}
