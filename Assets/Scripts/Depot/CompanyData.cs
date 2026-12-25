using System;
using System.Collections.Generic;

namespace ChitoseDepot
{
    public enum BusOperatingState { Parked, Maintenance, Assigned, Driving, Exiting, Deadheading, InService, AtStop, Returning, OutOfFuel }
    public enum DriverActivity { OtherWork, Driving, Break, RestPeriod, OffDuty }
    [Serializable] public sealed class BusRecord { public string busId,depotId,parkingSlotId,assignedRouteId,assignedDriverId,assignedShiftId;public BusOperatingState state;public float fuelLitres=80,tankLitres=100; }
    [Serializable] public sealed class BuiltParkingRecord {public string slotId,depotId;public float x,y;}
    [Serializable] public sealed class DepotRecord { public string depotId,displayName,sceneName;public double latitude,longitude;public List<string> unlockedParcels=new List<string>(); }
    [Serializable] public sealed class DriverInterval { public DriverActivity activity;public double startMinute,endMinute; }
    [Serializable] public sealed class DriverRecord
    {
        public string driverId,depotId,displayName;public double availableFromMinute,availableUntilMinute;public List<DriverInterval> history=new List<DriverInterval>();
        public bool TryAppend(DriverInterval entry)
        {
            if(entry==null||!double.IsFinite(entry.startMinute)||!double.IsFinite(entry.endMinute)||entry.endMinute<=entry.startMinute||entry.startMinute<0||history.Count>0&&entry.startMinute<history[history.Count-1].endMinute)return false;
            history.Add(entry);return true;
        }
        public double Minutes(DriverActivity type){double sum=0;foreach(var e in history)if(e.activity==type)sum+=e.endMinute-e.startMinute;return sum;}
        public double WorkingMinutes=>Minutes(DriverActivity.Driving)+Minutes(DriverActivity.OtherWork);
    }
    // Legacy extension interface stays fail-closed. Live dispatch uses ChitoseShifts.WorkRoster.
    public interface IDriverWorkRuleEvaluator { bool CanAssign(DriverRecord driver,DriverInterval proposal,out string reason); }
    public sealed class UnconfiguredDriverWorkRules : IDriverWorkRuleEvaluator
    {
        public bool CanAssign(DriverRecord driver,DriverInterval proposal,out string reason){reason="勤務・運転・休息の規則が未設定のため配車できません";return false;}
    }
    [Serializable] public sealed class DriverPolicyDefinition
    {
        public string policyId,version,effectiveFrom,sourceUrl;
        public int dailyDutyLimitMinutes,minimumRestMinutes,preferredRestMinutes,continuousDrivingLimitMinutes,minimumBreakBlockMinutes,requiredBreakTotalMinutes;
        public int monthlyDutyLimitMinutes,annualDutyLimitMinutes;
        public List<RollingTimeRule> rollingLimits=new List<RollingTimeRule>();
    }
    [Serializable] public sealed class RollingTimeRule {public string metric;public int windowDays,limitMinutes;}
    [Serializable] public sealed class CompanyData
    {
        public int workSchemaVersion;public double gameMinute;public List<ChitoseShifts.WorkShift> workShifts=new List<ChitoseShifts.WorkShift>();
        public int schemaVersion=1;public string companyId="chitose-demo-company";public long fundsYen;
        public List<DepotRecord> depots=new List<DepotRecord>();public List<BusRecord> buses=new List<BusRecord>();public List<DriverRecord> drivers=new List<DriverRecord>();
        public List<BuiltParkingRecord> builtParking=new List<BuiltParkingRecord>();
        public static CompanyData CreateInitial()
        {
            var data=new CompanyData();data.depots.Add(new DepotRecord{depotId="chitose-main",displayName="千歳中央営業所",sceneName="Depot",latitude=42.824,longitude=141.649,unlockedParcels=new List<string>{"main-yard"}});
            data.buses.Add(new BusRecord{busId="bus-001",depotId="chitose-main",parkingSlotId="parking-01",state=BusOperatingState.Parked});
            ChitoseShifts.WorkSeed.Ensure(data);return data;
        }
    }
}
