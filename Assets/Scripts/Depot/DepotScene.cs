using UnityEngine;

namespace ChitoseDepot
{
    public sealed class DepotScene : MonoBehaviour
    {
        public string depotId="chitose-main";public DepotPlayer player;public Camera depotCamera;public DepotComputer computer;public Font font;
        public DepotDefinition definition;
        GUIStyle title,small,room,prompt;Texture2D panel;
        void Start(){CompanySession.Ensure();}
        void OnGUI()
        {
            if(!player||!depotCamera)return;
            if(title==null)
            {
                panel=Texture2D.whiteTexture;
                GUIStyle Style(int size,bool bold){var s=new GUIStyle{font=font,fontSize=size,fontStyle=bold?FontStyle.Bold:FontStyle.Normal};s.normal.textColor=new Color(.25f,.36f,.34f);return s;}
                title=Style(26,true);small=Style(14,false);room=Style(18,true);prompt=Style(19,true);prompt.alignment=TextAnchor.MiddleCenter;
            }
            GUI.depth=-10;float s=Mathf.Min(Screen.width/1600f,Screen.height/900f);GUI.matrix=Matrix4x4.Scale(new Vector3(s,s,1));float W=Screen.width/s,H=Screen.height/s;
            void Card(Rect r,Color c){var old=GUI.color;GUI.color=c;GUI.DrawTexture(r,panel);GUI.color=old;}
            Card(new Rect(22,22,380,89),new Color(1,.99f,.94f,.96f));GUI.Label(new Rect(42,33,350,37),"ちとせ まちのバス営業所",title);GUI.Label(new Rect(43,79,350,24),"デモ Ver.0.1   /   初期バス 1台",small);
            Card(new Rect(W-484,22,461,89),new Color(1,.99f,.94f,.96f));GUI.Label(new Rect(W-463,39,430,26),"WASD / 矢印キー：歩く",small);GUI.Label(new Rect(W-463,75,430,26),"E：施設　M：簡易マップ　B：駐車枠を建築",small);
            foreach(var label in definition.labels)
            {
                var p=depotCamera.WorldToScreenPoint(label.position);float x=p.x/s,y=(Screen.height-p.y)/s;
                if(x<20||x>W-220||y<130||y>H-95)continue;
                var text=label.text;float width=room.CalcSize(new GUIContent(text)).x+24;Card(new Rect(x-width/2,y-14,width,31),new Color(1,.99f,.94f,.88f));GUI.Label(new Rect(x-width/2+12,y-11,width-10,28),text,room);
            }
            if(computer.CanUse(player)&&!player.Locked)
            {
                Card(new Rect(W/2-250,H-90,500,56),new Color(.93f,.98f,.86f,.98f));GUI.Label(new Rect(W/2-245,H-81,490,40),"E：運行管理PCで千歳市マップを開く",prompt);
            }
            else
            {
                Card(new Rect(22,H-65,660,42),new Color(1,.99f,.94f,.95f));GUI.Label(new Rect(39,H-55,630,28),"扉を通って駐車場へ。運行管理室のPCから路線づくりを始められます。",small);
            }
        }
    }
}
