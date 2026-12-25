using UnityEngine;
using ChitoseDepot.Reused;
namespace ChitoseDepot
{
    public sealed class StaffWalkVisual : MonoBehaviour
    {
        public Transform leftFoot,rightFoot,body;
        CrewmateMotor motor;float phase;
        void Awake(){motor=GetComponent<CrewmateMotor>();}
        void Update()
        {
            if(!motor)return;phase+=Time.deltaTime*13;float stride=motor.IsMoving?Mathf.Sin(phase)*.085f:0;
            if(leftFoot)leftFoot.localPosition=new Vector3(-.19f,-.53f+stride,-.02f);
            if(rightFoot)rightFoot.localPosition=new Vector3(.19f,-.53f-stride,-.02f);
            if(body)body.localRotation=Quaternion.Euler(0,0,motor.IsMoving?Mathf.Sin(phase)*2:0);
        }
    }
}
