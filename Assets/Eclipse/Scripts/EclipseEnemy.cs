using UnityEngine;

namespace Eclipse
{
    public sealed class EclipseEnemy : MonoBehaviour
    {
        public int Health { get; private set; }=3;
        public bool Alive=>Health>0;
        EclipseCombat combat;
        Rigidbody2D body;
        SpriteRenderer visual;
        SpriteRenderer[] bars=new SpriteRenderer[3];
        float minX,maxX,direction=1,windup,recovery,stun,flash;
        float attackDirection;
        bool attacking;
        public void Setup(EclipseCombat owner,float left,float right)
        {
            combat=owner;minX=left;maxX=right;
            gameObject.layer=2;
            var collider=gameObject.AddComponent<BoxCollider2D>();collider.size=new Vector2(.88f,.72f);
            var playerCollider=owner.GetComponent<BoxCollider2D>();
            if(playerCollider)Physics2D.IgnoreCollision(collider,playerCollider);
            body=gameObject.AddComponent<Rigidbody2D>();body.gravityScale=3;body.freezeRotation=true;
            body.collisionDetectionMode=CollisionDetectionMode2D.Continuous;body.interpolation=RigidbodyInterpolation2D.Interpolate;
            var sprite=new GameObject("Masked forest spirit");sprite.transform.SetParent(transform,false);
            sprite.transform.localPosition=new Vector3(0,-.36f,0);sprite.transform.localScale=new Vector3(1.48f,1.48f,1);
            visual=sprite.AddComponent<SpriteRenderer>();visual.sprite=owner.EnemyIdle;visual.sortingOrder=7;
            if(owner.Material)visual.sharedMaterial=owner.Material;
            for(int i=0;i<3;i++)
            {
                float x=(i-1)*.27f;
                DrawBar("Health frame",x,.97f,new Vector2(.25f,.105f),new Color(.10f,.02f,.05f),14);
                bars[i]=DrawBar("Health pip",x,.97f,new Vector2(.20f,.065f),new Color(.96f,.24f,.39f),15);
            }
        }
        SpriteRenderer DrawBar(string label,float x,float y,Vector2 size,Color color,int order)
        {
            var g=new GameObject(label);g.transform.SetParent(transform,false);g.transform.localPosition=new Vector3(x,y,0);
            g.transform.localScale=new Vector3(size.x,size.y,1);
            var r=g.AddComponent<SpriteRenderer>();r.sprite=combat.Square;r.color=color;r.sortingOrder=order;
            if(combat.Material)r.sharedMaterial=combat.Material;return r;
        }
        void FixedUpdate()
        {
            if(!Alive||!combat||!combat.GetComponent<EclipsePlayer>().enabled)return;
            float dt=Time.fixedDeltaTime;
            flash=Mathf.Max(0,flash-dt);recovery=Mathf.Max(0,recovery-dt);
            if(stun>0){stun=Mathf.Max(0,stun-dt);return;}
            Vector2 delta=(Vector2)combat.transform.position-body.position;
            bool nearby=Mathf.Abs(delta.y)<1.1f&&Mathf.Abs(delta.x)<5.5f;
            if(attacking)
            {
                windup-=dt;body.linearVelocity=new Vector2(0,body.linearVelocity.y);
                if(windup<=0)
                {
                    attacking=false;recovery=.7f;
                    if(Mathf.Abs(delta.x)<1.25f&&Mathf.Abs(delta.y)<.95f&&Mathf.Sign(delta.x)==attackDirection
                        &&!Physics2D.Linecast(body.position,combat.transform.position,1<<0))
                        combat.Damage(attackDirection);
                }
                return;
            }
            if(recovery>0){body.linearVelocity=new Vector2(0,body.linearVelocity.y);return;}
            if(nearby)
            {
                direction=delta.x>=0?1:-1;
                if(Mathf.Abs(delta.x)<1.05f)
                {
                    attacking=true;windup=.32f;attackDirection=direction;
                    combat.EnemyAttackSound();body.linearVelocity=new Vector2(0,body.linearVelocity.y);return;
                }
            }
            else
            {
                if(body.position.x<=minX)direction=1;
                else if(body.position.x>=maxX)direction=-1;
            }
            float speed=nearby?2.1f:1.05f;
            if((body.position.x<minX&&direction<0)||(body.position.x>maxX&&direction>0))speed=0;
            body.linearVelocity=new Vector2(direction*speed,body.linearVelocity.y);
        }
        void LateUpdate()
        {
            if(!visual)return;
            visual.flipX=direction<0;
            visual.sprite=attacking||recovery>.52f?combat.EnemyAttack:combat.EnemyIdle;
            visual.color=flash>0?new Color(1,.48f,.6f):attacking?new Color(1,.76f,.76f):Color.white;
        }
        public bool Hit(float away,int damage=1)
        {
            if(!Alive)return false;
            Health=Mathf.Max(0,Health-damage);for(int i=0;i<3;i++)bars[i].enabled=i<Health;
            combat.EnemyHitSound();
            if(Health==0){body.simulated=false;Destroy(gameObject);return true;}
            attacking=false;windup=0;recovery=.3f;stun=.19f;flash=.15f;
            body.linearVelocity=new Vector2(away*(damage>1?7f:5.2f),damage>1?3.4f:2.4f);
            return true;
        }
    }
}
