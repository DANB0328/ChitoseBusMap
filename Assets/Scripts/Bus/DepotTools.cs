using System;
using UnityEngine;
using ChitoseDepot;

namespace ChitoseDemo
{
    public sealed class DepotTools : MonoBehaviour
    {
        public DepotScene depot;public Transform fuelPoint;
        public bool Building {get;private set;}public bool FuelOpen {get;private set;}
        DemoAssets assets;Vector2 candidate;bool valid;string status;
        float oldZoom;Vector3 oldCamera;bool restoreCamera,oldFollow;
        public static bool Overlap(Rect a,Rect b)=>a.xMin<b.xMax&&a.xMax>b.xMin&&a.yMin<b.yMax&&a.yMax>b.yMin;
        public Rect Footprint(Vector2 center)=>new Rect(center-assets.parkingFootprint/2,assets.parkingFootprint);
        public bool CanPlace(Vector2 center,out string reason)
        {
            reason=null;var area=Footprint(center);var zone=assets.parkingBuildZone;
            if(!zone.Contains(area.min)||!zone.Contains(area.max)){reason="緑の建築エリア内に配置してください";return false;}
            foreach(var existing in depot.definition.parking)if(Overlap(area,new Rect(existing.localPosition-assets.parkingFootprint/2,assets.parkingFootprint))){reason="既存の駐車枠と重なっています";return false;}
            foreach(var existing in DemoRuntime.Instance.Company.builtParking)if(Overlap(area,new Rect(new Vector2(existing.x,existing.y)-assets.parkingFootprint/2,assets.parkingFootprint))){reason="追加した駐車枠と重なっています";return false;}
            var hits=Physics2D.OverlapBoxAll(center,assets.parkingFootprint,0);
            foreach(var hit in hits)if(!hit.isTrigger&&hit.GetComponentInParent<DepotPlayer>()==null){reason="壁・設備・車両と重なっています";return false;}
            return true;
        }
        public bool Place(Vector2 center,out string reason)
        {
            if(DemoRuntime.Instance.SaveError!=null){reason="セーブの読み込みエラーを確認してください";return false;}
            if(!CanPlace(center,out reason))return false;
            var item=new BuiltParkingRecord{depotId=depot.depotId,slotId="parking-built-"+Guid.NewGuid().ToString("N"),x=center.x,y=center.y};
            DemoRuntime.Instance.Company.builtParking.Add(item);Spawn(item);DemoRuntime.Instance.SaveCompany();return true;
        }
        void Spawn(BuiltParkingRecord record)
        {
            var obj=Instantiate(assets.parkingPrefab,transform);obj.name=record.slotId;obj.transform.position=new Vector3(record.x,record.y,-.1f);obj.GetComponent<ParkingSlot>().slotId=record.slotId;
        }
        void Start()
        {
            assets=Resources.Load<DemoAssets>("DemoAssets");var runtime=DemoRuntime.Instance;
            var done=new System.Collections.Generic.List<BuiltParkingRecord>();
            foreach(var record in runtime.Company.builtParking)
            {
                var area=Footprint(new Vector2(record.x,record.y));var zone=assets.parkingBuildZone;
                if(record.depotId!=depot.depotId||!zone.Contains(area.min)||!zone.Contains(area.max)||done.Exists(p=>Overlap(area,Footprint(new Vector2(p.x,p.y)))))
                {status="保存済み駐車枠の配置が不正です。元のセーブは保持します。";continue;}Spawn(record);done.Add(record);
            }
        }
        public void OpenBuilding()
        {
            Close();Building=true;depot.player.SetLocked(true);var follow=depot.depotCamera.GetComponent<ChitoseDepot.Reused.CameraFollow2D>();oldFollow=follow.enabled;oldZoom=depot.depotCamera.orthographicSize;oldCamera=depot.depotCamera.transform.position;restoreCamera=true;follow.enabled=false;depot.depotCamera.orthographicSize=22;depot.depotCamera.transform.position=new Vector3(2,-1,-10);
        }
        public void Close()
        {
            Building=false;FuelOpen=false;if(depot&&depot.player)depot.player.SetLocked(false);
            if(restoreCamera){depot.depotCamera.orthographicSize=oldZoom;depot.depotCamera.transform.position=oldCamera;depot.depotCamera.GetComponent<ChitoseDepot.Reused.CameraFollow2D>().enabled=oldFollow;restoreCamera=false;}
        }
        void Update()
        {
            var session=CompanySession.Instance;if(!session||!session.InDepot||session.Busy)return;
            if(Input.GetKeyDown(KeyCode.B)){if(Building)Close();else OpenBuilding();}
            if(Input.GetKeyDown(KeyCode.Escape)){Close();return;}
            if(Building)
            {
                var mouse=Input.mousePosition;Vector2 world=depot.depotCamera.ScreenToWorldPoint(new Vector3(mouse.x,mouse.y,10));candidate=new Vector2(Mathf.Round(world.x*2)/2,Mathf.Round(world.y*2)/2);valid=CanPlace(candidate,out _);
                if(Input.GetMouseButtonDown(0)&&mouse.y<Screen.height-155*DemoGui.Scale&&mouse.y>120*DemoGui.Scale)
                {if(Place(candidate,out var reason))status="駐車枠を設置・保存しました";else status=reason;}
            }
            else if(!FuelOpen&&fuelPoint&&Vector2.Distance(depot.player.transform.position,fuelPoint.position)<1.6f&&Input.GetKeyDown(KeyCode.E))
            {FuelOpen=true;depot.player.SetLocked(true);}
        }
        Rect ScreenRect(Rect world)
        {
            var a=depot.depotCamera.WorldToScreenPoint(world.min);var b=depot.depotCamera.WorldToScreenPoint(world.max);float s=DemoGui.Scale;return new Rect(a.x/s,(Screen.height-b.y)/s,(b.x-a.x)/s,(b.y-a.y)/s);
        }
        void OnGUI()
        {
            if(!depot||!assets)return;DemoGui.Begin(-25);float W=Screen.width/DemoGui.Scale,H=Screen.height/DemoGui.Scale;
            if(Building)
            {
                DemoGui.Card(ScreenRect(assets.parkingBuildZone),new Color(.55f,.85f,.62f,.20f));DemoGui.Card(ScreenRect(Footprint(candidate)),valid?new Color(.40f,.82f,.52f,.45f):new Color(.93f,.47f,.46f,.45f));
                DemoGui.Card(new Rect(W/2-310,H-172,620,86),new Color(.99f,.98f,.91f,.99f));GUI.Label(new Rect(W/2-292,H-159,580,28),"駐車枠の建築 / マウスで配置・BまたはEscで終了",DemoGui.Label);GUI.Label(new Rect(W/2-292,H-122,580,25),status??"西側の緑エリアに追加できます。地図切替・再起動後も残ります。",DemoGui.Small);
            }
            else if(FuelOpen)
            {
                var rt=DemoRuntime.Instance;var bus=rt.Company.buses[0];DemoGui.Card(new Rect(W/2-230,H/2-120,460,240),new Color(.99f,.98f,.91f,.99f));GUI.Label(new Rect(W/2-210,H/2-95,420,32),"給油設備 / 01号車",DemoGui.Title);GUI.Label(new Rect(W/2-210,H/2-45,420,28),"燃料 "+bus.fuelLitres.ToString("0.0")+" / "+bus.tankLitres+" L",DemoGui.Label);
                GUI.enabled=!rt.Active;if(DemoGui.Btn(new Rect(W/2-210,H/2+4,200,38),"30 L 給油する")){if(rt.Refuel(out var error))status="給油しました";else status=error;}GUI.enabled=true;
                if(DemoGui.Btn(new Rect(W/2+10,H/2+4,200,38),"閉じる (Esc)"))Close();GUI.Label(new Rect(W/2-210,H/2+61,420,40),rt.Active?"運行中です。帰庫・駐車後に給油できます。":status??"デモでは駐車中の車両へ補給します。",DemoGui.Wrap);
            }
            else if(fuelPoint&&Vector2.Distance(depot.player.transform.position,fuelPoint.position)<1.6f)
            {DemoGui.Card(new Rect(W/2-200,H-95,400,54),new Color(.95f,.98f,.86f,.98f));GUI.Label(new Rect(W/2-183,H-79,370,30),"E：給油設備で燃料を確認・補給",DemoGui.Label);}
        }
        void OnDisable(){Close();}
    }
}
