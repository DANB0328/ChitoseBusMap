using UnityEngine;
namespace ChitoseDemo
{
    public static class DemoGui
    {
        static Texture2D rounded;public static GUIStyle Title,Label,Small,Button,Wrap;
        public static float Scale=>Mathf.Min(Screen.width/1600f,Screen.height/900f);
        public static void Begin(int depth)
        {
            if(!rounded)
            {
                rounded=new Texture2D(32,32);for(int y=0;y<32;y++)for(int x=0;x<32;x++){float dx=Mathf.Max(0,Mathf.Max(5-x,x-26)),dy=Mathf.Max(0,Mathf.Max(5-y,y-26));rounded.SetPixel(x,y,new Color(1,1,1,Mathf.Clamp01(5.5f-Mathf.Sqrt(dx*dx+dy*dy))));}rounded.Apply();
                var font=Resources.Load<Font>("NotoSansCJKjp-Regular");GUIStyle Text(int size,bool bold){var s=new GUIStyle{font=font,fontSize=size,fontStyle=bold?FontStyle.Bold:FontStyle.Normal};s.normal.textColor=new Color(.25f,.35f,.33f);return s;}
                Title=Text(21,true);Label=Text(15,true);Small=Text(13,false);Wrap=new GUIStyle(Small){wordWrap=true};Button=new GUIStyle(Label){alignment=TextAnchor.MiddleCenter,border=new RectOffset(6,6,6,6)};Button.normal.background=rounded;Button.hover.background=rounded;Button.hover.textColor=Label.normal.textColor;Button.active.background=rounded;
            }
            GUI.depth=depth;GUI.matrix=Matrix4x4.Scale(new Vector3(Scale,Scale,1));
        }
        public static void Card(Rect r,Color color){var old=GUI.color;GUI.color=color;GUI.Box(r,GUIContent.none,new GUIStyle{border=new RectOffset(6,6,6,6),normal={background=rounded}});GUI.color=old;}
        public static bool Btn(Rect r,string text,bool selected=false){var old=GUI.backgroundColor;GUI.backgroundColor=selected?new Color(.69f,.86f,.76f):new Color(.88f,.93f,.83f);bool result=GUI.Button(r,text,Button);GUI.backgroundColor=old;return result;}
    }
}

