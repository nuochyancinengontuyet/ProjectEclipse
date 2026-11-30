using UnityEngine;

namespace Eclipse
{
    public sealed class EclipseCrumblingFloor : MonoBehaviour
    {
        float timer;
        Collider2D surface;
        SpriteRenderer art;
        void Awake(){surface=GetComponent<Collider2D>();art=GetComponent<SpriteRenderer>();}
        void OnCollisionStay2D(Collision2D hit)
        {
            if(timer<=0&&hit.gameObject.GetComponent<EclipsePlayer>()&&hit.transform.position.y>transform.position.y)
                timer=2.55f;
        }
        void FixedUpdate()
        {
            if(timer<=0)return;
            timer=Mathf.Max(0,timer-Time.fixedDeltaTime);
            surface.enabled=timer>2||timer==0;
            art.enabled=surface.enabled;
            art.color=timer>2?new Color(1,.58f,.53f):Color.white;
        }
    }
}
