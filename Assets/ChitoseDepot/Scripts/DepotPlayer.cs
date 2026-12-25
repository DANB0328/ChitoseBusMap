using UnityEngine;
using ChitoseDepot.Reused;

namespace ChitoseDepot
{
    [RequireComponent(typeof(CrewmateMotor))]
    public sealed class DepotPlayer : MonoBehaviour
    {
        public bool ManualInputEnabled=true;
        public CrewmateMotor Motor {get;private set;}
        public bool Locked {get;private set;}
        void Awake(){Motor=GetComponent<CrewmateMotor>();}
        void Update()
        {
            if(!ManualInputEnabled)return;
            var session=CompanySession.Instance;
            if(Locked||session&&(!session.InDepot||session.Busy)){Motor.SetMoveInput(Vector2.zero);return;}
            float x=(Input.GetKey(KeyCode.D)||Input.GetKey(KeyCode.RightArrow)?1:0)-(Input.GetKey(KeyCode.A)||Input.GetKey(KeyCode.LeftArrow)?1:0);
            float y=(Input.GetKey(KeyCode.W)||Input.GetKey(KeyCode.UpArrow)?1:0)-(Input.GetKey(KeyCode.S)||Input.GetKey(KeyCode.DownArrow)?1:0);Motor.SetMoveInput(new Vector2(x,y));
        }
        public void SetLocked(bool value){Locked=value;if(value){Motor.SetMoveInput(Vector2.zero);GetComponent<Rigidbody2D>().linearVelocity=Vector2.zero;}}
        void OnDisable(){if(Motor){Motor.SetMoveInput(Vector2.zero);GetComponent<Rigidbody2D>().linearVelocity=Vector2.zero;}}
    }
}
