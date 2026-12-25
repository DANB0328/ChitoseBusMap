using System.Collections.Generic;
using UnityEngine;

namespace ChitoseMap
{
    // Draw only graph-derived steps: no straight stop-to-stop fallback and no curve smoothing.
    public class RouteMapRenderer : MonoBehaviour
    {
        readonly List<GameObject> objects=new List<GameObject>();
        readonly List<Material> materials=new List<Material>();
        public void Clear()
        {
            foreach(var obj in objects)if(obj)Destroy(obj);objects.Clear();
            foreach(var mat in materials)if(mat)Destroy(mat);materials.Clear();
        }
        public void Add(RoadNetwork roads,RoadPath path,string color,bool draft)
        {
            var points=path.Points(roads);if(points.Count<2)return;
            var obj=new GameObject(draft?"Draft Road Route":"Saved Road Route");obj.transform.SetParent(transform);objects.Add(obj);
            var line=obj.AddComponent<LineRenderer>();var mat=new Material(Shader.Find("Chitose/MapFlat"));ColorUtility.TryParseHtmlString(color,out var c);mat.color=c;materials.Add(mat);
            line.sharedMaterial=mat;line.useWorldSpace=true;line.widthMultiplier=draft?.10f:.075f;line.numCornerVertices=0;line.numCapVertices=3;line.alignment=LineAlignment.View;
            line.positionCount=points.Count;for(int i=0;i<points.Count;i++)line.SetPosition(i,new Vector3(points[i].x,points[i].y,draft?-4.2f:-4));
        }
        void OnDestroy(){foreach(var mat in materials)if(mat)Destroy(mat);}
    }
}
