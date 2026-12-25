using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using ChitoseDepot;

namespace ChitoseShifts
{
    public enum ShiftState { Planned, Active, Completed, Interrupted, Cancelled }
    [Serializable] public sealed class WorkShift
    {
        public string id,driverId,busId,routeId;
        public double startMinute,endMinute,actualStart,actualEnd;
        public ShiftState state;
        public bool hasActualStart,hasActualEnd,fictionalHistory;
        public double drivingMinutes,deadheadMinutes,yardMinutes,stopMinutes;
        public double Start=>hasActualStart?actualStart:startMinute;
        public double End=>hasActualEnd?actualEnd:endMinute;
    }
    public static class GameClock
    {
        public static readonly DateTime Epoch=new DateTime(2026,12,24,0,0,0,DateTimeKind.Unspecified);
        public static bool Parse(string text,out double minute)
        {
            minute=0;if(!DateTime.TryParseExact(text,"yyyy-MM-dd HH:mm",CultureInfo.InvariantCulture,DateTimeStyles.None,out var date))return false;
            minute=(date-Epoch).TotalMinutes;return minute>=0&&minute<5256000;
        }
        public static string Format(double minute)=>Epoch.AddMinutes(minute).ToString("yyyy-MM-dd HH:mm");
        public static string Duration(double minutes)=>Math.Max(0,(int)Math.Round(minutes))+"分（"+(Math.Max(0,minutes)/60).ToString("0.0")+"時間）";
    }
    public sealed class WorkCheck
    {
        public readonly List<string> errors=new List<string>(),warnings=new List<string>();
        public bool Allowed=>errors.Count==0;
        public string Message=>string.Join("\n",errors.Concat(warnings));
    }
    // Pure interval checks. Not a complete implementation of the Improvement Standards Notification.
    public static class WorkRules
    {
        public const double MinimumRest=540,PreferredRest=660,PreferredDuty=780,MaximumDuty=900;
        public static bool Overlap(double a,double b,double c,double d)=>a<d&&c<b;
        public static WorkCheck Evaluate(CompanyData company,WorkShift candidate,string ignoreId=null)
        {
            var result=new WorkCheck();var driver=company.drivers.Find(d=>d.driverId==candidate.driverId);
            if(driver==null)result.errors.Add("運転手を選択してください");
            if(!company.buses.Any(b=>b.busId==candidate.busId))result.errors.Add("バスを選択してください");
            if(string.IsNullOrEmpty(candidate.routeId))result.errors.Add("保存済みの路線を選択してください");
            double a=candidate.startMinute,b=candidate.endMinute;
            if(!double.IsFinite(a)||!double.IsFinite(b)||a<0||b<=a||b>=5256000){result.errors.Add("勤務日時を正しく指定してください");return result;}
            double duty=b-a;
            if(duty>MaximumDuty)result.errors.Add("拘束時間が15時間を超えています");
            else if(duty>PreferredDuty)result.warnings.Add("拘束時間が原則13時間を超えています（簡易上限15時間以内）");
            if(driver!=null&&(a<driver.availableFromMinute||b>driver.availableUntilMinute))result.errors.Add("運転手の勤務可能期間の外です");
            var other=company.workShifts.Where(s=>s.id!=ignoreId&&s.state!=ShiftState.Cancelled).ToList();
            foreach(var s in other)
            {
                if(Overlap(a,b,s.Start,s.End))
                {
                    if(s.driverId==candidate.driverId)result.errors.Add("同じ運転手の勤務時間が重複しています");
                    if(s.busId==candidate.busId&&!string.IsNullOrEmpty(s.busId))result.errors.Add("同じバスの運行時間が重複しています");
                }
                if(s.driverId!=candidate.driverId)continue;
                double rest=s.End<=a?a-s.End:s.Start>=b?s.Start-b:double.PositiveInfinity;
                if(rest<MinimumRest)result.errors.Add("勤務間の休息が9時間未満です："+GameClock.Duration(rest));
                else if(rest<PreferredRest)result.warnings.Add("休息は9時間以上ですが目標11時間未満です："+GameClock.Duration(rest));
            }
            // Sum duty in each relevant rolling 24-hour window, including a midnight-crossing shift.
            var intervals=other.Where(s=>s.driverId==candidate.driverId).Select(s=>(s.Start,s.End)).ToList();intervals.Add((a,b));
            double maximum=0;
            foreach(double start in intervals.SelectMany(s=>new[]{s.Item1,s.Item2-1440}))
            {
                if(start>=b||start+1440<=a)continue;
                double total=intervals.Sum(s=>Math.Max(0,Math.Min(s.Item2,start+1440)-Math.Max(s.Item1,start)));
                maximum=Math.Max(maximum,total);
            }
            if(maximum>MaximumDuty+.00001)result.errors.Add("連続24時間内の拘束時間の合計が15時間を超えます（デモ簡易判定）");
            else if(maximum>PreferredDuty+.00001)result.warnings.Add("連続24時間内の拘束時間の合計が13時間を超えます（デモ簡易判定）");
            return result;
        }
    }
    public static class WorkSeed
    {
        public static void Ensure(CompanyData company)
        {
            if(company.workSchemaVersion==1)return;
            if(company.workSchemaVersion!=0)throw new InvalidOperationException("未対応の勤務データです");
            if(company.drivers==null)company.drivers=new List<DriverRecord>();
            if(company.workShifts==null)company.workShifts=new List<WorkShift>();
            if(company.drivers.Count!=0||company.workShifts.Count!=0)throw new InvalidOperationException("既存の勤務データを自動上書きできません");
            company.gameMinute=1800; // Dec 25 06:00. Planning clock pauses while idle.
            company.drivers.Add(new DriverRecord{driverId="driver-001",displayName="千歳 はる",depotId="chitose-main",availableFromMinute=0,availableUntilMinute=10080});
            company.drivers.Add(new DriverRecord{driverId="driver-002",displayName="美々 そら",depotId="chitose-main",availableFromMinute=0,availableUntilMinute=10080});
            company.workShifts.Add(new WorkShift{id="seed-a",driverId="driver-001",startMinute=840,endMinute=1380,actualStart=840,actualEnd=1380,hasActualStart=true,hasActualEnd=true,state=ShiftState.Completed,fictionalHistory=true,drivingMinutes=300});
            company.workShifts.Add(new WorkShift{id="seed-b",driverId="driver-002",startMinute=480,endMinute=1020,actualStart=480,actualEnd=1020,hasActualStart=true,hasActualEnd=true,state=ShiftState.Completed,fictionalHistory=true,drivingMinutes=240});
            company.workSchemaVersion=1;
        }
    }
    public sealed class WorkRoster
    {
        readonly CompanyData company;
        public WorkRoster(CompanyData data){company=data;WorkSeed.Ensure(data);Validate();}
        public void Validate()
        {
            if(company.drivers==null||company.workShifts==null||!double.IsFinite(company.gameMinute)||company.gameMinute<0||company.gameMinute>=5256000)throw new InvalidOperationException("勤務セーブが不正です");
            if(company.drivers.Any(d=>d==null||string.IsNullOrEmpty(d.driverId)||!double.IsFinite(d.availableFromMinute)||!double.IsFinite(d.availableUntilMinute)||d.availableUntilMinute<=d.availableFromMinute)||company.drivers.Select(d=>d.driverId).Distinct().Count()!=company.drivers.Count)throw new InvalidOperationException("運転手データが不正です");
            if(company.workShifts.Any(s=>s==null||string.IsNullOrEmpty(s.id)||!company.drivers.Any(d=>d.driverId==s.driverId)||!Enum.IsDefined(typeof(ShiftState),s.state)||!double.IsFinite(s.startMinute)||!double.IsFinite(s.endMinute)||s.startMinute<0||s.endMinute<=s.startMinute||s.endMinute>=5256000||!double.IsFinite(s.Start)||!double.IsFinite(s.End)||s.Start<0||s.End<=s.Start||s.End>=5256000||new[]{s.drivingMinutes,s.deadheadMinutes,s.yardMinutes,s.stopMinutes}.Any(m=>!double.IsFinite(m)||m<0)||s.state==ShiftState.Active&&!s.hasActualStart||s.hasActualEnd&&!s.hasActualStart)||company.workShifts.Select(s=>s.id).Distinct().Count()!=company.workShifts.Count)throw new InvalidOperationException("勤務履歴が不正です");
        }
        public WorkShift Assigned(BusRecord bus)=>company.workShifts.Find(s=>s.id==bus.assignedShiftId);
        public string DriverName(string id)=>company.drivers.Find(d=>d.driverId==id)?.displayName??"未割当て";
        public double Rest(string driverId)=>Math.Max(0,company.gameMinute-company.workShifts.Where(s=>s.driverId==driverId&&s.hasActualEnd).Select(s=>s.actualEnd).DefaultIfEmpty(-10080).Max());
        public bool OnDuty(string driverId)=>company.workShifts.Any(s=>s.driverId==driverId&&s.state==ShiftState.Active);
        public WorkCheck Register(WorkShift shift,Func<string,bool> routeExists)
        {
            var check=WorkRules.Evaluate(company,shift);
            if(shift.startMinute<company.gameMinute-.00001)check.errors.Add("過去の日時には勤務を登録できません");
            if(!routeExists(shift.routeId))check.errors.Add("指定した路線は保存されていません");
            if(company.buses.Any(b=>b.busId==shift.busId&&b.state!=BusOperatingState.Parked))check.errors.Add("このデモではバスの帰庫後に勤務を登録してください");
            if(!check.Allowed)return check;
            shift.id=Guid.NewGuid().ToString("N");shift.state=ShiftState.Planned;shift.hasActualStart=shift.hasActualEnd=false;company.workShifts.Add(shift);Assign(shift);return check;
        }
        public bool Assign(WorkShift shift)
        {
            var bus=company.buses.Find(b=>b.busId==shift.busId);if(bus==null||shift.state!=ShiftState.Planned||bus.state!=BusOperatingState.Parked)return false;
            bus.assignedDriverId=shift.driverId;bus.assignedShiftId=shift.id;bus.assignedRouteId=shift.routeId;return true;
        }
        public bool Cancel(WorkShift shift)
        {
            if(shift.state!=ShiftState.Planned)return false;shift.state=ShiftState.Cancelled;
            foreach(var bus in company.buses.Where(b=>b.assignedShiftId==shift.id)){bus.assignedShiftId=null;bus.assignedDriverId=null;}return true;
        }
        public WorkCheck CanDepart(BusRecord bus,string routeId,double expectedMinutes)
        {
            var shift=Assigned(bus);var check=new WorkCheck();
            if(shift==null||shift.state!=ShiftState.Planned||shift.busId!=bus.busId||shift.driverId!=bus.assignedDriverId||shift.routeId!=routeId){check.errors.Add("運転手・バス・路線をシフト管理で登録し、選択してください");return check;}
            var remaining=new WorkShift{driverId=shift.driverId,busId=shift.busId,routeId=shift.routeId,startMinute=company.gameMinute,endMinute=shift.endMinute};
            check=WorkRules.Evaluate(company,remaining,shift.id);
            if(company.gameMinute<shift.startMinute)check.errors.Add("勤務開始前です。「開始時刻へ進める」を利用してください");
            if(!double.IsFinite(expectedMinutes)||expectedMinutes<0||company.gameMinute+expectedMinutes>shift.endMinute)check.errors.Add("帰庫までの所要時間が勤務終了時刻を超えます");
            if(company.workShifts.Any(s=>s.state==ShiftState.Active&&(s.driverId==shift.driverId||s.busId==bus.busId)))check.errors.Add("運転手またはバスがすでに勤務中です");
            return check;
        }
        public void Begin(BusRecord bus)
        {var s=Assigned(bus);s.state=ShiftState.Active;s.hasActualStart=true;s.actualStart=company.gameMinute;}
        public void Finish(BusRecord bus,bool interrupted=false)
        {
            var s=Assigned(bus);if(s==null||s.state!=ShiftState.Active)return;
            s.actualEnd=Math.Max(s.actualStart+.000001,company.gameMinute);s.hasActualEnd=true;s.state=interrupted?ShiftState.Interrupted:ShiftState.Completed;
        }
        public void Recover()
        {
            foreach(var s in company.workShifts.Where(s=>s.state==ShiftState.Active)){s.hasActualEnd=true;s.actualEnd=Math.Max(s.actualStart+.000001,company.gameMinute);s.state=ShiftState.Interrupted;}
        }
        public bool Advance(double target,out string error)
        {
            error=null;if(!double.IsFinite(target)||target<company.gameMinute||target>=5256000){error="時刻は未来へだけ進められます";return false;}
            if(company.workShifts.Any(s=>s.state==ShiftState.Active)){error="運行中は計画用の時刻変更ができません";return false;}
            company.gameMinute=target;return true;
        }
    }
}
