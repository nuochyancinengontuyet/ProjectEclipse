using UnityEngine;

namespace Eclipse
{
    public sealed class EclipseEnemy : MonoBehaviour
    {
        public int Health { get; private set; }=3;
        public bool Alive=>Health>0;
        public bool IsBoss {get;private set;}
        public int MaxHealth {get;private set;}=3;
        public bool Enraged=>IsBoss&&Health<=MaxHealth/2;
        public bool Defeated=>Health<=0;
        int pattern;
        bool lunging;
        float lungeTime;
        EclipseCombat combat;
        Rigidbody2D body;
        SpriteRenderer visual;
        SpriteRenderer[] bars=new SpriteRenderer[3];
        float minX,maxX,direction=1,windup,recovery,stun,flash;
        float attackDirection;
        Vector2 home;
        bool attacking;
        public void Setup(EclipseCombat owner,float left,float right,int variant=0)
        {
            combat=owner;minX=left;maxX=right;home=transform.position;IsBoss=variant==2;MaxHealth=IsBoss?18:variant==1?5:3;Health=MaxHealth;bars=new SpriteRenderer[MaxHealth];
            gameObject.layer=2;
            var collider=gameObject.AddComponent<BoxCollider2D>();collider.size=IsBoss?new Vector2(1.55f,1.26f):new Vector2(.88f,.72f);
            var playerCollider=owner.GetComponent<BoxCollider2D>();
            if(playerCollider)Physics2D.IgnoreCollision(collider,playerCollider);
            body=gameObject.AddComponent<Rigidbody2D>();body.gravityScale=3;body.freezeRotation=true;
            body.collisionDetectionMode=CollisionDetectionMode2D.Continuous;body.interpolation=RigidbodyInterpolation2D.Interpolate;
            var sprite=new GameObject("Masked forest spirit");sprite.transform.SetParent(transform,false);
            sprite.transform.localPosition=new Vector3(0,-collider.size.y*.5f,0);float scale=IsBoss?2.65f:1.48f;sprite.transform.localScale=new Vector3(scale,scale,1);
            visual=sprite.AddComponent<SpriteRenderer>();visual.sprite=owner.EnemyIdle;visual.sortingOrder=7;
            if(owner.Material)visual.sharedMaterial=owner.Material;
            for(int i=0;i<MaxHealth;i++)
            {
                float spacing=IsBoss ? .15f:.27f;float x=(i-(MaxHealth-1)*.5f)*spacing;float y=IsBoss?1.75f:.97f;
                DrawBar("Health frame",x,y,new Vector2(spacing*.92f,.105f),new Color(.10f,.02f,.05f),14);
                bars[i]=DrawBar("Health pip",x,y,new Vector2(spacing*.74f,.065f),new Color(.96f,.24f,.39f),15);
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
            if(body.position.y<-10f){body.position=home;body.linearVelocity=Vector2.zero;attacking=lunging=false;stun=0;recovery=.4f;return;}
            flash=Mathf.Max(0,flash-dt);recovery=Mathf.Max(0,recovery-dt);
            if(stun>0){stun=Mathf.Max(0,stun-dt);return;}
            Vector2 delta=(Vector2)combat.transform.position-body.position;
            bool nearby=Mathf.Abs(delta.y)<(IsBoss?2.5f:1.1f)&&Mathf.Abs(delta.x)<(IsBoss?9f:5.5f)&&!Physics2D.Linecast(body.position,combat.transform.position,1<<0);
            if(lunging)
            {
                lungeTime-=dt;
                bool wall=(body.position.x<=minX&&attackDirection<0)||(body.position.x>=maxX&&attackDirection>0);
                body.linearVelocity=new Vector2(wall?0:attackDirection*(Enraged?8f:6f),body.linearVelocity.y);
                if(Mathf.Abs(delta.x)<1.45f&&Mathf.Abs(delta.y)<1.25f&&!Physics2D.Linecast(body.position,combat.transform.position,1<<0))combat.Damage(attackDirection);
                if(lungeTime<=0||wall){lunging=false;recovery=Enraged ? .40f:.70f;body.linearVelocity=new Vector2(0,body.linearVelocity.y);}
                return;
            }
            if(attacking)
            {
                windup-=dt;body.linearVelocity=new Vector2(0,body.linearVelocity.y);
                if(windup<=0)
                {
                    attacking=false;recovery=Enraged ? .45f:.7f;
                    if(IsBoss&&pattern%2==0){lunging=true;lungeTime=Enraged ? .43f:.34f;return;}
                    if(Mathf.Abs(delta.x)<(IsBoss?1.9f:1.25f)&&Mathf.Abs(delta.y)<(IsBoss?1.35f:.95f)&&Mathf.Sign(delta.x)==attackDirection
                        &&!Physics2D.Linecast(body.position,combat.transform.position,1<<0))
                        combat.Damage(attackDirection);
                }
                return;
            }
            if(recovery>0){body.linearVelocity=new Vector2(0,body.linearVelocity.y);return;}
            if(nearby)
            {
                direction=delta.x>=0?1:-1;
                if(Mathf.Abs(delta.x)<(IsBoss?2.9f:1.05f))
                {
                    attacking=true;pattern++;windup=IsBoss?(Enraged ? .30f:.48f):MaxHealth>3 ? .42f:.32f;attackDirection=direction;
                    combat.EnemyAttackSound();body.linearVelocity=new Vector2(0,body.linearVelocity.y);return;
                }
            }
            else
            {
                if(body.position.x<=minX)direction=1;
                else if(body.position.x>=maxX)direction=-1;
            }
            float speed=nearby?(IsBoss?(Enraged?3.8f:2.6f):MaxHealth>3?2.8f:2.1f):1.05f;
            if((body.position.x<minX&&direction<0)||(body.position.x>maxX&&direction>0))speed=0;
            Vector2 edge=body.position+new Vector2(direction*(IsBoss ? .85f:.54f),0);
            bool hasGround=Physics2D.Raycast(edge,Vector2.down,IsBoss?1.45f:1.0f,1<<0);if(!hasGround&&Mathf.Abs(body.linearVelocity.y)<.15f){if(!nearby)direction=-direction;speed=0;}
            body.linearVelocity=new Vector2(direction*speed,body.linearVelocity.y);
        }
        void LateUpdate()
        {
            if(!visual)return;
            visual.flipX=direction<0;
            visual.sprite=attacking||lunging||recovery>.52f?combat.EnemyAttack:combat.EnemyIdle;
            visual.color=flash>0?new Color(1,.48f,.6f):attacking?new Color(1,.76f,.76f):lunging?new Color(1,.38f,.46f):Enraged?new Color(.95f,.58f,.65f):IsBoss?new Color(.72f,.86f,1):Color.white;
        }
        public bool Hit(float away,int damage=1)
        {
            if(!Alive)return false;
            bool wasEnraged=Enraged;Health=Mathf.Max(0,Health-damage);for(int i=0;i<MaxHealth;i++)bars[i].enabled=i<Health;
            combat.Impact(damage>1 ? .9f:.45f);
            if(IsBoss&&!wasEnraged&&Enraged&&Alive)combat.DungeonNotice("THE WARDEN AWAKENS / PHASE II");
            combat.EnemyHitSound();
            if(Health==0){body.simulated=false;if(IsBoss){combat.DungeonNotice("WARDEN DEFEATED");visual.enabled=false;foreach(var renderer in GetComponentsInChildren<SpriteRenderer>())renderer.enabled=false;GetComponent<BoxCollider2D>().enabled=false;}else Destroy(gameObject);return true;}
            if(IsBoss){flash=.15f;return true;}
            attacking=false;windup=0;recovery=.3f;stun=.19f;flash=.15f;
            body.linearVelocity=new Vector2(away*(damage>1?7f:5.2f),damage>1?3.4f:2.4f);
            return true;
        }
    }
}
