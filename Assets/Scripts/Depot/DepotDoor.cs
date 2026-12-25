using UnityEngine;
namespace ChitoseDepot
{
    public sealed class DepotDoor : MonoBehaviour
    {
        public Transform leftPanel,rightPanel;public float openingDistance=2f;float open;
        void Update()
        {
            var player=FindFirstObjectByType<DepotPlayer>();bool near=player&&Vector2.Distance(player.transform.position,transform.position)<openingDistance;
            open=Mathf.MoveTowards(open,near?1:0,Time.deltaTime*4);
            if(leftPanel)leftPanel.localPosition=new Vector3(-.57f-open*.8f,0,-.7f);
            if(rightPanel)rightPanel.localPosition=new Vector3(.57f+open*.8f,0,-.7f);
        }
    }
}
