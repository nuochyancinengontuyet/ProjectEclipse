using UnityEngine;
namespace Eclipse
{
    public sealed class EclipseCamera : MonoBehaviour
    {
        public Transform target;
        Vector3 velocity, followPosition;
        EclipsePlayer player;
        int lastLanding,lastImpact;
        EclipseCombat combat;
        float shakeTime, shakeStrength;
        bool snap = true;
        public void SnapNextFrame(){snap=true;velocity=Vector3.zero;shakeTime=0;}
        void LateUpdate()
        {
            if (!target) return;
            if (!player)
            {
                player = target.GetComponent<EclipsePlayer>();combat=target.GetComponent<EclipseCombat>();
                followPosition = transform.position;
            }
            if (player && lastLanding != player.LandingSequence)
            {
                lastLanding = player.LandingSequence;
                shakeTime = .12f;
                shakeStrength = Mathf.Lerp(.035f,.12f,player.LandingStrength);
            }
            if(combat&&lastImpact!=combat.ImpactSequence){lastImpact=combat.ImpactSequence;shakeTime=.12f;shakeStrength=Mathf.Lerp(.035f,.15f,combat.ImpactStrength);}
            var cam = GetComponent<Camera>();
            float halfW = cam.orthographicSize * cam.aspect;
            float halfH = cam.orthographicSize;
            float left=EclipseIllustratedLevel.LeftBound-.8f,right=EclipseIllustratedLevel.RightBound+.8f;
            float look=player?Mathf.Lerp(player.Facing*.55f,player.MoveIntent*2.15f,Mathf.Abs(player.MoveIntent)):0;
            float x = halfW*2 >= right-left ? (left+right)*.5f : Mathf.Clamp(target.position.x + look, left + halfW, right - halfW);
            float lo = EclipseIllustratedLevel.Floor - EclipseIllustratedLevel.Height * (166f/941f) + halfH;
            float hi = EclipseIllustratedLevel.Pixel(0,EclipseIllustratedLevel.SkyTopPixel).y - halfH;
            float y = lo > hi ? .14f : Mathf.Clamp(target.position.y + .65f + (player&&!player.Grounded?Mathf.Clamp(player.GetComponent<Rigidbody2D>().linearVelocity.y*.06f,-.85f,.65f):0), lo, hi);
            Vector3 destination = new Vector3(x,y,-10);
            if(snap){followPosition=destination;velocity=Vector3.zero;snap=false;}
            else followPosition = Vector3.SmoothDamp(followPosition, destination, ref velocity, 0.16f);
            float offset = shakeTime > 0 ? -Mathf.Cos((.12f-shakeTime)*65f)*shakeStrength*(shakeTime/.12f) : 0;
            transform.position = followPosition + Vector3.up * offset;
            shakeTime = Mathf.Max(0,shakeTime-Time.unscaledDeltaTime);
        }
    }
}
