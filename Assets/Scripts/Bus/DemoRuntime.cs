using System;
using System.IO;
using System.Linq;
using UnityEngine;
using ChitoseMap;
using ChitoseDepot;
using ChitoseShifts;

namespace ChitoseDemo
{
    [Serializable]public sealed class DemoSaveData {public int version=1;public string graphFingerprint;public CompanyData company;}
    public sealed class DemoRuntime : MonoBehaviour
    {
        public static DemoRuntime Instance=>CompanySession.Ensure().GetComponent<DemoRuntime>();
        public WorkRoster Roster {get;private set;}
        public RouteService Routes {get;private set;}public BusTrip Trip {get;private set;}public RoadAnchor Portal {get;private set;}
        public CompanyData Company=>CompanySession.Instance.Data;
        public string RouteError {get;private set;}public string SaveError {get;private set;}public string Notice {get;set;}
        public bool Active=>Trip!=null&&Trip.Active;
        public float TimeFactor=20;
        public string SelectedRouteId;
        public string StorageDirectory
        {
            get{
                var args=Environment.GetCommandLineArgs();for(int i=0;i+1<args.Length;i++)if(args[i]=="--demo-profile-dir")return Path.GetFullPath(args[i+1]);
#if UNITY_EDITOR
                string test=UnityEditor.SessionState.GetString("ChitoseDemo.TestStorage","");if(!string.IsNullOrEmpty(test))return test;
#endif
                return Application.persistentDataPath;
            }
        }
        public string RouteFile=>Path.Combine(StorageDirectory,"chitose-routes-v1.json");
        public string CompanyFile=>Path.Combine(StorageDirectory,"chitose-company-demo-v01.json");
        string loadedRoutePath;float saveTimer;BusOperatingState previous;
        public static string StateName(BusOperatingState state)
        {
            switch(state){case BusOperatingState.Parked:return "駐車中";case BusOperatingState.Exiting:return "出庫中";case BusOperatingState.Deadheading:return "回送中";case BusOperatingState.InService:return "営業運行中";case BusOperatingState.AtStop:return "バス停停車中";case BusOperatingState.Returning:return "帰庫中";case BusOperatingState.OutOfFuel:return "燃料切れ";case BusOperatingState.Maintenance:return "整備中";default:return "待機中";}
        }
        void Awake()
        {
            var source=Resources.Load<TextAsset>("RoadGraph");Routes=new RouteService(new RoadNetwork(JsonUtility.FromJson<RoadGraphData>(source.text)));
            SelectRouteStorage(RouteFile);Routes.roads.Snap(MapView.Project(42.824,141.649),1.5f,true,out var portal);Portal=portal;
            LoadCompany();Roster=new WorkRoster(Company);Roster.Recover();SelectedRouteId=Company.buses[0].assignedRouteId;
        }
        public void SelectRouteStorage(string path)
        {
            if(loadedRoutePath==path)return;if(Active)throw new InvalidOperationException("Cannot replace routes during operation");
            var service=new RouteService(Routes.roads);service.Load(path,out var error);Routes=service;RouteError=error;loadedRoutePath=path;
            Routes.IsRouteLocked=id=>Active&&Trip.route.id==id;
        }
        void LoadCompany()
        {
            if(!File.Exists(CompanyFile))return;
            try
            {
                var saved=JsonUtility.FromJson<DemoSaveData>(File.ReadAllText(CompanyFile));var c=saved?.company;
                if(saved==null||saved.version!=1||saved.graphFingerprint!=Routes.roads.data.fingerprint||c==null||c.buses==null||c.buses.Count!=1||c.builtParking==null||c.depots==null||c.depots.Count==0)throw new InvalidDataException("会社データの形式・道路版が一致しません");
                var bus=c.buses[0];if(bus==null||bus.busId!="bus-001"||bus.depotId!="chitose-main"||!float.IsFinite(bus.fuelLitres)||!float.IsFinite(bus.tankLitres)||bus.tankLitres<=0||bus.fuelLitres<0||bus.fuelLitres>bus.tankLitres)throw new InvalidDataException("バスの保存データが不正です");
                if(c.builtParking.Any(p=>p==null||p.depotId!="chitose-main"||string.IsNullOrEmpty(p.slotId)||!float.IsFinite(p.x)||!float.IsFinite(p.y))||c.builtParking.Select(p=>p.slotId).Distinct().Count()!=c.builtParking.Count)throw new InvalidDataException("駐車枠データが不正です");
                var validated=new WorkRoster(c);validated.Recover();bus.state=BusOperatingState.Parked;CompanySession.Instance.ReplaceCompany(c);
            }
            catch(Exception e){SaveError=e.Message;Notice="会社セーブを保護しています："+e.Message;}
        }
        public bool SaveCompany()
        {
            if(SaveError!=null)return false;
            try
            {
                Directory.CreateDirectory(StorageDirectory);string temp=CompanyFile+".tmp";
                File.WriteAllText(temp,JsonUtility.ToJson(new DemoSaveData{company=Company,graphFingerprint=Routes.roads.data.fingerprint},true));
                if(File.Exists(CompanyFile))File.Replace(temp,CompanyFile,CompanyFile+".bak");else File.Move(temp,CompanyFile);return true;
            }
            catch(Exception e){Notice="会社データの保存に失敗："+e.Message;return false;}
        }
        public bool StartRoute(string routeId,out string error)
        {
            // Every departure, including non-UI calls, must pass the roster gate.
            error=null;if(SaveError!=null||RouteError!=null){error="保存データの読み込みを確認してください";return false;}
            if(Active){error="すでに運行中です";return false;}
            var route=Routes.Document.routes.Find(r=>r.id==routeId);if(route==null){error="保存済みの路線を選んでください";return false;}
            if(!BusTrip.Plan(Routes,route,Company.buses[0],Portal,out var trip,out error))return false;
            var check=Roster.CanDepart(Company.buses[0],routeId,trip.EstimatedMinutes);if(!check.Allowed){error=check.Message;return false;}
            Roster.Begin(Company.buses[0]);Trip=trip;Trip.cityTimeFactor=TimeFactor;Trip.Begin();SelectedRouteId=routeId;Notice="出庫しました。Mマップでも現在位置を確認できます";SaveCompany();return true;
        }
        public bool EndOperation(out string error)
        {if(Trip==null){error="まだ運行していません";return false;}bool result=Trip.RequestReturn(out error);if(result){Notice="現在位置から道路に沿って帰庫します";SaveCompany();}return result;}
        public bool Refuel(out string error)
        {
            error=null;var bus=Company.buses[0];if(Active||bus.state!=BusOperatingState.Parked){error="給油は駐車中に行ってください";return false;}
            if(SaveError!=null){error=SaveError;return false;}bus.fuelLitres=Mathf.Min(bus.tankLitres,bus.fuelLitres+30);SaveCompany();return true;
        }
        void Update()
        {
            TickOperation(Time.deltaTime);
        }
        public void TickOperation(float seconds)
        {
            if(Trip==null||!Trip.Active)return;Trip.cityTimeFactor=TimeFactor;double before=Trip.ElapsedMinutes;Trip.Tick(seconds);Company.gameMinute+=Trip.ElapsedMinutes-before;
            var shift=Roster.Assigned(Company.buses[0]);if(shift!=null&&shift.state==ShiftState.Active){shift.drivingMinutes=Trip.serviceMinutes+Trip.deadheadMinutes+Trip.yardMinutes;shift.deadheadMinutes=Trip.deadheadMinutes;shift.yardMinutes=Trip.yardMinutes;shift.stopMinutes=Trip.stopMinutes;}
            if(!Trip.Active){Roster.Finish(Company.buses[0]);Notice="帰庫しました。実際の勤務終了時刻と履歴を記録しました";}saveTimer+=seconds;
            if(previous!=Company.buses[0].state||saveTimer>15){previous=Company.buses[0].state;saveTimer=0;SaveCompany();}
        }
        void OnApplicationQuit(){SaveCompany();}
    }
}
