using UnityEngine;

namespace ChitoseDepot.Reused
{
    public sealed class CameraFollow2D : MonoBehaviour
    {
        [SerializeField, Min(0.01f)] private float smoothTime = 0.12f;

        private Transform target;
        private Vector3 velocity;

        public void SetTarget(Transform followTarget)
        {
            target = followTarget;
        }

        private void LateUpdate()
        {
            if (target == null)
            {
                return;
            }

            var targetPosition = new Vector3(target.position.x, target.position.y, -10f);
            transform.position = Vector3.SmoothDamp(transform.position, targetPosition, ref velocity, smoothTime);
        }
    }
}
