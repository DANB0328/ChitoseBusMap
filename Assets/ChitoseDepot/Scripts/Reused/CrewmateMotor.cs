using UnityEngine;

namespace ChitoseDepot.Reused
{
    [RequireComponent(typeof(Rigidbody2D))]
    public sealed class CrewmateMotor : MonoBehaviour
    {
        public static readonly Vector2 ColliderSize = new(0.64f, 0.88f);
        public static readonly Vector2 ColliderOffset = new(0f, -0.08f);

        private Rigidbody2D body;
        public float Speed { get; set; } = 4.2f;
        public Vector2 MoveInput { get; private set; }
        public Vector2 Position => body.position;
        public bool IsMoving => MoveInput.sqrMagnitude > 0.01f;

        private void Awake() => body = GetComponent<Rigidbody2D>();

        public void SetMoveInput(Vector2 input) => MoveInput = Vector2.ClampMagnitude(input, 1f);

        private void FixedUpdate() => body.linearVelocity = MoveInput * Speed;

        private void OnDisable()
        {
            MoveInput = Vector2.zero;
            body.linearVelocity = Vector2.zero;
        }
    }
}
