using UnityEngine;
namespace ChitoseDepot
{
    public sealed class DepotComputer : MonoBehaviour
    {
        public float useDistance=1.5f;
        public bool CanUse(DepotPlayer player)
        {
            if(!player||player.Locked||Vector2.Distance(player.transform.position,transform.position)>useDistance)return false;
            foreach(var h in Physics2D.LinecastAll(player.transform.position,transform.position))if(h.collider&&!h.collider.isTrigger&&h.collider.GetComponentInParent<DepotPlayer>()!=player)return false;
            return true;
        }
        public bool TryUse(DepotPlayer player)=>CanUse(player)&&CompanySession.Ensure().OpenCity();
        void Update(){if(Input.GetKeyDown(KeyCode.E))TryUse(FindFirstObjectByType<DepotPlayer>());}
    }
}
