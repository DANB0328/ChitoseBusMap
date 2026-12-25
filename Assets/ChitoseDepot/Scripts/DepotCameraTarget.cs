using UnityEngine;
using ChitoseDepot.Reused;
namespace ChitoseDepot
{
    public sealed class DepotCameraTarget : MonoBehaviour
    {
        public Transform target;
        void OnEnable(){GetComponent<CameraFollow2D>().SetTarget(target);}
    }
}
