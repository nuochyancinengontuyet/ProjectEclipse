using UnityEngine;

namespace Eclipse
{
    [DefaultExecutionOrder(-30)]
    public sealed class EclipseMovingPlatform : MonoBehaviour
    {
        Rigidbody2D body;
        Vector2 start,offset;
        float period,age;
        public Vector2 Velocity {get;private set;}
        public void Setup(Vector2 travel,float seconds)
        {
            start=transform.position;offset=travel;period=seconds;
            body=gameObject.AddComponent<Rigidbody2D>();body.bodyType=RigidbodyType2D.Kinematic;
            body.interpolation=RigidbodyInterpolation2D.Interpolate;
        }
        void FixedUpdate()
        {
            if(!body)return;float dt=Time.fixedDeltaTime;age+=dt;
            Vector2 target=start+offset*(.5f-.5f*Mathf.Cos(age*Mathf.PI*2/period));
            Velocity=(target-body.position)/dt;body.MovePosition(target);
        }
    }
}
