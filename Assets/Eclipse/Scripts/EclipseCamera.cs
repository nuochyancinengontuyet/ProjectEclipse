using UnityEngine;
namespace Eclipse
{
    public sealed class EclipseCamera : MonoBehaviour
    {
        public Transform target;
        Vector3 velocity, followPosition;
        EclipsePlayer player;
        int lastLanding;
        float shakeTime, shakeStrength;
        void LateUpdate()
        {
            if (!target) return;
            if (!player)
            {
                player = target.GetComponent<EclipsePlayer>();
                followPosition = transform.position;
            }
            if (player && lastLanding != player.LandingSequence)
            {
                lastLanding = player.LandingSequence;
                shakeTime = .12f;
                shakeStrength = Mathf.Lerp(.035f,.12f,player.LandingStrength);
            }
            var cam = GetComponent<Camera>();
            float halfW = cam.orthographicSize * cam.aspect;
            float halfH = cam.orthographicSize;
            float x = halfW >= 7.25f ? 0 : Mathf.Clamp(target.position.x + .55f, -7.25f + halfW, 7.25f - halfW);
            float lo = -3.94f + halfH, hi = 4.22f - halfH;
            float y = lo > hi ? .14f : Mathf.Clamp(target.position.y + .70f, lo, hi);
            Vector3 destination = new Vector3(x,y,-10);
            followPosition = Vector3.SmoothDamp(followPosition, destination, ref velocity, 0.18f);
            float offset = shakeTime > 0 ? -Mathf.Cos((.12f-shakeTime)*65f)*shakeStrength*(shakeTime/.12f) : 0;
            transform.position = followPosition + Vector3.up * offset;
            shakeTime = Mathf.Max(0,shakeTime-Time.deltaTime);
        }
    }
}
