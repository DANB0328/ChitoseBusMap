using UnityEngine;
using ChitoseDepot;
namespace ChitoseDemo
{
    public sealed class YardBusView : MonoBehaviour
    {
        Vector3 parked;Collider2D[] colliders;Renderer[] renderers;
        void Awake(){parked=transform.position;colliders=GetComponentsInChildren<Collider2D>();renderers=GetComponentsInChildren<Renderer>();}
        void Update()
        {
            var rt=DemoRuntime.Instance;var trip=rt.Trip;bool visible=trip==null||!trip.Active||!trip.cityVisible;
            foreach(var r in renderers)r.enabled=visible;foreach(var c in colliders)c.enabled=visible&&!rt.Active;
            if(trip!=null&&trip.Active&&!trip.cityVisible)
            {transform.position=new Vector3(trip.yardPosition.x,trip.yardPosition.y,parked.z);if(trip.direction.sqrMagnitude>.00001f)transform.rotation=Quaternion.Euler(0,0,Mathf.Atan2(trip.direction.y,trip.direction.x)*Mathf.Rad2Deg-90);}
            else if(!rt.Active){transform.position=parked;transform.rotation=Quaternion.identity;}
        }
    }
}
