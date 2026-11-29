using UnityEngine;

namespace Eclipse
{
    public sealed class EclipseCamera : MonoBehaviour
    {
        public Transform target;
        Vector3 velocity;
        void LateUpdate()
        {
            if (!target) return;
            Vector3 destination = new Vector3(Mathf.Clamp(target.position.x + 2, 0, 30),
                Mathf.Clamp(target.position.y + 1.4f, 0, 5), -10);
            transform.position = Vector3.SmoothDamp(transform.position, destination, ref velocity, 0.18f);
        }
    }
}
