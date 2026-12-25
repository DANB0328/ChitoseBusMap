using System;
using System.Linq;
using UnityEngine;
using ChitoseDemo;
using ChitoseDepot;

namespace ChitoseShifts
{
    // PC-only presentation. All registration and departure rules live in WorkRoster/WorkRules.
    public sealed class ShiftManagementUI : MonoBehaviour
    {
        public static bool Visible {get;private set;}
        public string driverId="driver-001",busId="bus-001",routeId;
        public string startText="2026-12-25 10:00",endText="2026-12-25 18:00";
        public string result="日付と時刻を入力し、条件をチェックしてください。";
        Vector2 shiftsScroll;int tab;GUIStyle field;
        DemoRuntime Runtime=>GetComponent<DemoRuntime>();
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]static void Reset(){Visible=false;}
        public void Open()
        {
            if(CompanySession.Instance.InDepot||CompanySession.Instance.QuickMap)return;
            routeId=Runtime.SelectedRouteId??Runtime.Company.buses[0].assignedRouteId;
            Visible=true;tab=0;
        }
        public void Close(){Visible=false;GUI.FocusControl(null);}
        void OnDestroy(){Visible=false;}
        void Update(){if(Visible&&Input.GetKeyDown(KeyCode.Escape))Close();}
        WorkShift Proposal(out string error)
        {
            error=null;if(!GameClock.Parse(startText,out var a)||!GameClock.Parse(endText,out var b)){error="日時は yyyy-MM-dd HH:mm 形式で入力してください";return null;}
            return new WorkShift{driverId=driverId,busId=busId,routeId=routeId,startMinute=a,endMinute=b};
        }
        public void CheckOrRegister(bool register)
        {
            var shift=Proposal(out var error);if(shift==null){result=error;return;}
            var rt=Runtime;WorkCheck check;
            if(register)
            {
                if(rt.SaveError!=null){result=rt.SaveError;return;}
                check=rt.Roster.Register(shift,id=>rt.Routes.Document.routes.Any(r=>r.id==id));
                if(check.Allowed){rt.SaveCompany();rt.SelectedRouteId=routeId;}
            }
            else
            {
                check=WorkRules.Evaluate(rt.Company,shift);
                if(shift.startMinute<rt.Company.gameMinute)check.errors.Add("過去の勤務は登録できません");
                if(!rt.Routes.Document.routes.Any(r=>r.id==routeId))check.errors.Add("保存済みの路線を選択してください");
            }
            result=(check.Allowed?(register?"登録しました。勤務開始時刻になったら運行できます。":"この簡易判定では登録可能です。"):"登録できません。")+"\n"+check.Message;
        }
        void OnGUI()
        {
            if(!Visible)return;
            var rt=Runtime;var c=rt.Company;DemoGui.Begin(-60);
            float W=Screen.width/DemoGui.Scale,H=Screen.height/DemoGui.Scale,x=(W-1160)/2,y=Mathf.Max(80,(H-760)/2);
            DemoGui.Card(new Rect(0,0,W,H),new Color(.19f,.27f,.26f,.63f));
            DemoGui.Card(new Rect(x,y,1160,760),new Color(.99f,.98f,.94f));
            GUI.Label(new Rect(x+24,y+18,800,32),"運転手・シフト管理  /  千歳中央営業所",DemoGui.Title);
            if(DemoGui.Btn(new Rect(x+1010,y+15,126,34),"閉じる / Esc"))Close();
            GUI.Label(new Rect(x+24,y+58,920,24),"ゲーム内時刻："+GameClock.Format(c.gameMinute)+"　｜計画中は停止・運行中は走行時間で進みます",DemoGui.Small);
            for(int i=0;i<3;i++)if(DemoGui.Btn(new Rect(x+24+i*182,y+93,172,32),new[]{"シフト作成","勤務予定・履歴","交通アクセス（仮）"}[i],tab==i))tab=i;
            GUI.Label(new Rect(x+24,y+713,1110,40),"簡易判定：休息9時間未満は不可・11時間未満は警告、拘束13時間超は警告・15時間超は不可。\n週・月・連続運転・例外条件等は未判定です。法令への完全適合を示すものではありません。",DemoGui.Wrap);
            if(tab==1){History(new Rect(x+24,y+140,1110,553));return;}
            if(tab==2){Access(x+24,y+150);return;}
            float left=x+24,top=y+145,right=x+413;
            foreach(var d in c.drivers)
            {
                var active=c.workShifts.FirstOrDefault(s=>s.driverId==d.driverId&&s.state==ShiftState.Active);
                var chosen=c.workShifts.LastOrDefault(s=>s.driverId==d.driverId&&s.state==ShiftState.Planned);
                var s=active??chosen;double rest=rt.Roster.Rest(d.driverId);
                DemoGui.Card(new Rect(left,top,362,191),driverId==d.driverId?new Color(.82f,.91f,.85f):new Color(.93f,.94f,.89f));
                if(DemoGui.Btn(new Rect(left+12,top+10,337,32),d.displayName+"  /  "+d.driverId,driverId==d.driverId))driverId=d.driverId;
                string state=active!=null?"勤務中":rest<540?"休息中（割当て不可）":"待機・割当て可能";
                GUI.Label(new Rect(left+12,top+49,338,126),state+"\n休息："+GameClock.Duration(rest)+"\n最低9時間まで残り "+GameClock.Duration(540-rest)+"\n"+(s==null?"担当バス・路線：未割当て":"担当："+s.busId+" / "+RouteName(s.routeId))+"\n"+(s==null?"勤務日時：未登録":GameClock.Format(s.startMinute)+" ～\n"+GameClock.Format(s.endMinute)),DemoGui.Wrap);
                top+=205;
            }
            GUI.Label(new Rect(left,top+1,360,65),"仮の前日履歴：千歳はるは24日23:00終了。\n翌6:00→休息7時間で不可\n翌8:00→9時間で警告、10:00→11時間",DemoGui.Wrap);
            if(field==null){field=new GUIStyle(GUI.skin.textField){font=DemoGui.Label.font,fontSize=16,padding=new RectOffset(9,7,7,5)};}
            GUI.Label(new Rect(right,top=y+148,710,24),"勤務開始（年-月-日 時:分）                         勤務終了",DemoGui.Small);
            startText=GUI.TextField(new Rect(right,top+27,330,36),startText,field);endText=GUI.TextField(new Rect(right+350,top+27,330,36),endText,field);
            for(int i=0;i<3;i++)if(DemoGui.Btn(new Rect(right+i*138,top+73,130,28),new[]{"例：翌6時","例：翌8時","例：翌10時"}[i])){int hour=new[]{6,8,10}[i];startText="2026-12-25 "+hour.ToString("00")+":00";endText="2026-12-25 "+(hour+8).ToString("00")+":00";}
            GUI.Label(new Rect(right,top+115,680,22),"担当バス",DemoGui.Label);
            for(int i=0;i<c.buses.Count;i++)if(DemoGui.Btn(new Rect(right+i*175,top+143,165,32),c.buses[i].busId,busId==c.buses[i].busId))busId=c.buses[i].busId;
            GUI.Label(new Rect(right,top+188,680,22),"担当する保存済み路線",DemoGui.Label);
            shiftsScroll=GUI.BeginScrollView(new Rect(right,top+217,680,88),shiftsScroll,new Rect(0,0,650,Math.Max(55,rt.Routes.Document.routes.Count*32)));
            if(rt.Routes.Document.routes.Count==0)GUI.Label(new Rect(6,5,630,50),"先にPCの地図でバス停と路線を作成・保存してください。",DemoGui.Wrap);
            for(int i=0;i<rt.Routes.Document.routes.Count;i++){var route=rt.Routes.Document.routes[i];if(DemoGui.Btn(new Rect(0,i*32,645,29),route.name,routeId==route.id))routeId=route.id;}GUI.EndScrollView();
            GUI.enabled=rt.SaveError==null;
            if(DemoGui.Btn(new Rect(right,top+320,216,36),"勤務条件をチェック"))CheckOrRegister(false);
            if(DemoGui.Btn(new Rect(right+232,top+320,216,36),"シフト登録・割当て"))CheckOrRegister(true);
            GUI.enabled=true;
            DemoGui.Card(new Rect(right,top+368,680,103),new Color(.93f,.94f,.86f));GUI.Label(new Rect(right+12,top+378,656,88),result,DemoGui.Wrap);
            GUI.enabled=!rt.Active&&rt.SaveError==null;
            if(DemoGui.Btn(new Rect(right,top+484,327,34),"選択バスの勤務開始時刻へ進める"))
            {
                var assigned=rt.Roster.Assigned(c.buses.Find(b=>b.busId==busId));
                if(assigned==null)result="先にシフトを登録してください";
                else if(rt.Roster.Advance(Math.Max(c.gameMinute,assigned.startMinute),out var error)){rt.SaveCompany();result="勤務開始時刻へ進みました。閉じて運行開始を押してください。";}else result=error;
            }
            if(DemoGui.Btn(new Rect(right+350,top+484,330,34),"ゲーム内時刻を1時間進める")){if(rt.Roster.Advance(c.gameMinute+60,out var error)){rt.SaveCompany();result="1時間進めました。時刻は戻せません。";}else result=error;}
            GUI.enabled=true;
        }
        string RouteName(string id)=>Runtime.Routes.Document.routes.Find(r=>r.id==id)?.name??(string.IsNullOrEmpty(id)?"―":"削除された路線");
        void History(Rect rect)
        {
            var rt=Runtime;var list=rt.Company.workShifts.OrderByDescending(s=>s.startMinute).ToList();
            shiftsScroll=GUI.BeginScrollView(rect,shiftsScroll,new Rect(0,0,1080,Math.Max(100,list.Count*142)));
            for(int i=0;i<list.Count;i++)
            {
                var s=list[i];float y=i*142;DemoGui.Card(new Rect(0,y,1078,132),new Color(.92f,.94f,.89f));
                GUI.Label(new Rect(12,y+7,840,24),rt.Roster.DriverName(s.driverId)+" / "+(s.busId??"バス記録なし")+" / "+RouteName(s.routeId)+" / "+new[]{"予定","勤務中","完了","中断","取消"}[(int)s.state]+(s.fictionalHistory?"（教材用の仮履歴）":""),DemoGui.Label);
                GUI.Label(new Rect(12,y+38,850,84),"予定："+GameClock.Format(s.startMinute)+" ～ "+GameClock.Format(s.endMinute)+"\n実績："+(s.hasActualStart?GameClock.Format(s.actualStart):"未開始")+" ～ "+(s.hasActualEnd?GameClock.Format(s.actualEnd):"未終了")+"\n拘束 "+GameClock.Duration(s.End-s.Start)+" / 運転 "+GameClock.Duration(s.drivingMinutes)+"（回送 "+GameClock.Duration(s.deadheadMinutes)+" を含む） / 停車 "+GameClock.Duration(s.stopMinutes),DemoGui.Wrap);
                if(s.state==ShiftState.Planned)
                {
                    GUI.enabled=!rt.Active&&rt.SaveError==null;
                    if(DemoGui.Btn(new Rect(890,y+35,165,32),"この勤務を選択")){if(rt.Roster.Assign(s)){rt.SelectedRouteId=s.routeId;rt.SaveCompany();result="勤務を選択しました";}}
                    if(DemoGui.Btn(new Rect(890,y+77,165,30),"予定を取消す")){rt.Roster.Cancel(s);rt.SaveCompany();}GUI.enabled=true;
                }
            }
            GUI.EndScrollView();
        }
        void Access(float x,float y)
        {
            GUI.Label(new Rect(x,y,1100,46),"交通アクセスの簡易評価（教材用の仮データ）",DemoGui.Title);
            GUI.Label(new Rect(x,y+50,1080,60),"実測の人口・利用者数・交通改善効果を表すものではありません。\n停留所から300m以内の仮の施設を、同一路線が2地点以上つないだ場合に集計します。路線の長さ自体は加点しません。",DemoGui.Wrap);
            int row=0;foreach(var route in Runtime.Routes.Document.routes)
            {
                var result=AccessEvaluation.Evaluate(Runtime.Routes,route);
                GUI.Label(new Rect(x,y+135+row++*85,1080,76),route.name+"\n接続した仮施設 "+result.facilities+" / 新しく接続した施設 "+result.newFacilities+" / 地域 "+result.regions+" / 必要な運転手・バス 各1（1運行の仮定）",DemoGui.Wrap);
            }
        }
    }
}
