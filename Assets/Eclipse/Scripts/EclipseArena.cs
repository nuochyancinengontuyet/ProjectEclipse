using UnityEngine;
using System.Collections.Generic;

namespace Eclipse
{
    // Owns transient monsters, pickups and projectiles; all are removed on room change.
    public sealed class EclipseArena : MonoBehaviour
    {
        sealed class Pickup { public SpriteRenderer sr; public Vector2 origin;public EclipseWeapon weapon; }
        sealed class Projectile { public SpriteRenderer sr; public Vector2 velocity; public int damage; public float radius,life,trailClock; }
        sealed class Slash { public SpriteRenderer sr; public float direction,life,angle,sweep; }
        readonly List<Pickup> pickups=new List<Pickup>();
        readonly List<Projectile> projectiles=new List<Projectile>();
        readonly List<Slash> slashes=new List<Slash>();
        sealed class Trail { public SpriteRenderer sr; public float life,duration; }
        readonly List<Trail> trails=new List<Trail>();
        sealed class Spark { public SpriteRenderer sr;public Vector2 velocity; public float life,maxLife; }
        readonly List<Spark> sparks=new List<Spark>();
        Sprite arcSprite;
        Texture2D arcTexture;
        readonly List<EclipseEnemy> enemies=new List<EclipseEnemy>();
        EclipseCombat combat;
        EclipseEnemy boss;
        public bool BossDefeated=>boss&&boss.Defeated;
        public int BossHealth=>boss?boss.Health:0;
        public int BossMaxHealth=>boss?boss.MaxHealth:0;
        public void Build(EclipseCombat owner,int room,bool bossCleared=false)
        {
            combat=owner;
            MakeArc();
            if(room==1)
            {
                AddPickup(EclipseWeapon.Knife,-12.1f,EclipseIllustratedLevel.Floor+.55f);
                AddPickup(EclipseWeapon.Star,7.1f,EclipseIllustratedLevel.Floor+.55f);
                AddEnemy(-5.4f,EclipseIllustratedLevel.Floor,-7.1f,-4.1f);
                AddEnemy(10.5f,EclipseIllustratedLevel.Floor,8.3f,12.7f,1);
            }
            else if(room==2)
            {
                float floor=EclipseIllustratedLevel.Pixel(0,727).y;
                AddPickup(EclipseWeapon.Star,-10.5f,floor+.55f);
                AddPickup(EclipseWeapon.Knife,-8.7f,floor+.55f);
                AddEnemy(-3.5f,floor,-6.4f,-1.1f);
                if(!bossCleared)boss=AddEnemy(9.6f,floor,5.5f,13.5f,2);
            }
            else
            {
                float floor=EclipseIllustratedLevel.Pixel(0,727).y;
                AddPickup(EclipseWeapon.Knife,-12f,floor+.55f);AddPickup(EclipseWeapon.Star,-10f,floor+.55f);
                AddEnemy(-5.5f,floor,-7.9f,-3.2f,1);
                AddEnemy(5.4f,floor,3.3f,7.6f,room==4?1:0);
                float upper=EclipseIllustratedLevel.Pixel(0,room==3?485:470).y;
                AddEnemy(4.9f,upper,4f,6.3f,1);
            }
        }
        void MakeArc()
        {
            const int n=128;
            arcTexture=new Texture2D(n,n,TextureFormat.RGBA32,false);
            var pixels=new Color32[n*n];
            for(int y=0;y<n;y++)for(int x=0;x<n;x++)
            {
                float u=(x+.5f)/n*2-1,v=(y+.5f)/n*2-1;
                float angle=Mathf.Atan2(v,u)*Mathf.Rad2Deg;
                float radius=Mathf.Sqrt(u*u+v*v);
                float taper=Mathf.Clamp01(1-Mathf.Abs(angle)/105f);
                float width=.18f*taper+.025f;
                float alpha=Mathf.Clamp01(1-Mathf.Abs(radius-.78f)/width)*taper;
                pixels[y*n+x]=new Color(1,.06f,.18f,alpha);
            }
            arcTexture.SetPixels32(pixels);arcTexture.Apply();arcTexture.filterMode=FilterMode.Bilinear;
            arcSprite=Sprite.Create(arcTexture,new Rect(0,0,n,n),new Vector2(.5f,.5f),n,0,SpriteMeshType.FullRect);
        }
        void Echo(Sprite sprite,Vector2 position,float size,float angle,bool flip,float duration)
        {
            var r=Art("Crimson attack trail",sprite,position,size,10);
            r.flipX=flip;r.transform.rotation=Quaternion.Euler(0,0,angle);
            r.color=new Color(1,.12f,.23f,.64f);
            trails.Add(new Trail{sr=r,life=duration,duration=duration});
        }
        SpriteRenderer Art(string name,Sprite sprite,Vector2 pos,float size,int order)
        {
            var g=new GameObject(name);g.transform.SetParent(transform,false);g.transform.position=pos;
            g.transform.localScale=new Vector3(size,size,1);
            var r=g.AddComponent<SpriteRenderer>();r.sprite=sprite;r.sortingOrder=order;
            if(combat.Material)r.sharedMaterial=combat.Material;return r;
        }
        void AddPickup(EclipseWeapon weapon,float x,float y)
        {
            if(combat.Owns(weapon))return;
            Vector2 pos=new Vector2(x,y);
            var r=Art(weapon.ToString()+" pickup",weapon==EclipseWeapon.Knife?combat.KnifeSprite:combat.StarSprite,pos,.92f,11);
            pickups.Add(new Pickup{sr=r,origin=pos,weapon=weapon});
        }
        EclipseEnemy AddEnemy(float x,float floor,float left,float right,int variant=0)
        {
            var g=new GameObject(variant==2?"The Eclipse Warden":variant==1?"Shrine hunter":"Masked forest spirit");g.transform.SetParent(transform,false);
            g.transform.position=new Vector3(x,floor+(variant==2 ? .72f:.42f),0);
            var e=g.AddComponent<EclipseEnemy>();e.Setup(combat,left,right,variant);enemies.Add(e);return e;
        }
        public void Melee(float direction,int damage=1,EclipseAttackKind kind=EclipseAttackKind.Normal,int combo=0,bool visualOnly=false)
        {
            Vector2 origin=combat.transform.position;
            var r=Art("Knife arc",arcSprite,origin+new Vector2(direction*.48f,.05f),3.2f,12);
            for(int i=0;i<3;i++)Echo(arcSprite,origin+new Vector2(direction*(.36f-i*.12f),.05f),3.2f-i*.22f,direction*(i*19-18),direction<0,.17f+i*.035f);
            float angle=combo==0?65:combo==1?8:combo==2?-8:-42;
            float sweep=combo==0?150:combo==1?-100:combo==2?110:145;
            r.flipX=direction<0;slashes.Add(new Slash{sr=r,direction=direction,life=.15f,angle=angle,sweep=sweep});
            if(kind==EclipseAttackKind.Normal&&combo==3)for(int i=0;i<3;i++)Echo(arcSprite,origin+Vector2.right*direction*.58f,3.6f,direction*(i*40-40),direction<0,.24f);
            Burst(origin+Vector2.right*direction*.65f,direction,kind==EclipseAttackKind.Normal?5:10,false);
            EclipseEnemy best=null;float bestDistance=kind==EclipseAttackKind.Heavy?2.65f:kind==EclipseAttackKind.Normal&&combo==3?2.35f:2f;
            bool spin=kind==EclipseAttackKind.Skill;
            if(spin)
            {
                for(int i=0;i<8;i++)Echo(arcSprite,origin,4.6f,i*45,false,.32f);
            }
            else if(kind==EclipseAttackKind.Heavy)
                for(int i=0;i<4;i++)Echo(arcSprite,origin+Vector2.right*direction*.6f,4.1f,direction*(i*18-27),direction<0,.28f);
            if(visualOnly)return;
            foreach(var enemy in enemies)
            {
                if(!enemy||!enemy.Alive)continue;
                Vector2 delta=(Vector2)enemy.transform.position-origin;
                if(Mathf.Abs(delta.y)>1.45f)continue;
                if(spin){if(delta.magnitude<=2.85f&&!Physics2D.Linecast(origin,enemy.transform.position,1<<0))enemy.Hit(delta.x>=0?1:-1,2);continue;}
                if(delta.x*direction<-.12f||Mathf.Abs(delta.x)>bestDistance)continue;
                if(Physics2D.Linecast(origin,enemy.transform.position,1<<0))continue;
                best=enemy;bestDistance=Mathf.Abs(delta.x);
            }
            if(best&&best.Hit(direction,damage))Burst(best.transform.position,direction,damage>1?16:10,true);
        }
        public void FinisherSweep(Vector2 from,Vector2 to,float facing,HashSet<EclipseEnemy> hit)
        {
            foreach(var enemy in enemies)
            {
                if(!enemy||!enemy.Alive||hit.Contains(enemy))continue;
                Vector2 target=enemy.transform.position;
                float min=Mathf.Min(from.x,to.x)-.35f,max=Mathf.Max(from.x,to.x)+.35f;
                if(facing>0)max+=.85f;else min-=.85f;
                if(target.x<min||target.x>max||Mathf.Abs(target.y-to.y)>1.45f)continue;
                if(Physics2D.Linecast(to,target,1<<0))continue;
                hit.Add(enemy);if(enemy.Hit(facing,2))Burst(target,facing,16,true);
            }
        }
        public void Throw(float direction,int damage=1,EclipseAttackKind kind=EclipseAttackKind.Normal,int combo=0)
        {
            var box=combat.GetComponent<BoxCollider2D>();
            Vector2 p=new Vector2(combat.transform.position.x+direction*.36f,box.bounds.min.y+.52f);
            Vector2 aim=Vector2.right*direction;
            float best=10f;
            foreach(var enemy in enemies)
            {
                if(!enemy||!enemy.Alive)continue;
                Vector2 delta=(Vector2)enemy.GetComponent<BoxCollider2D>().bounds.center-p;
                if(delta.x*direction<=0||Mathf.Abs(delta.y)>2.1f||delta.magnitude>=best)continue;
                if(Physics2D.Linecast(p,p+delta,1<<0))continue;
                best=delta.magnitude;aim=delta.normalized;
            }
            if(kind==EclipseAttackKind.Skill)
            {
                SpawnStar(p,aim,1,.55f,.14f);
                SpawnStar(p,Quaternion.Euler(0,0,12)*aim,1,.48f,.14f);
                SpawnStar(p,Quaternion.Euler(0,0,-12)*aim,1,.48f,.14f);
            }
            else if(kind==EclipseAttackKind.Normal&&combo==1)SpawnStar(p,aim,damage,.54f,.18f,17f);
            else if(kind==EclipseAttackKind.Normal&&combo==2){SpawnStar(p,aim,damage,.48f,.16f,16f);SpawnStar(p+Vector2.up*.13f,Quaternion.Euler(0,0,direction*7)*aim,damage,.43f,.14f,13f);}
            else if(kind==EclipseAttackKind.Normal&&combo==3){SpawnStar(p,aim,damage,.60f,.20f,15f);SpawnStar(p,Quaternion.Euler(0,0,18)*aim,damage,.40f,.13f,13f);SpawnStar(p,Quaternion.Euler(0,0,-18)*aim,damage,.40f,.13f,13f);Echo(combat.StarSprite,p,.9f,45,false,.24f);}
            else SpawnStar(p,aim,damage,kind==EclipseAttackKind.Heavy ? .82f:.48f,kind==EclipseAttackKind.Heavy ? .25f:.16f);
            Burst(p,direction,6,false);
        }
        void SpawnStar(Vector2 p,Vector2 aim,int damage,float size,float radius,float speed=14f)
        {
            var r=Art("Flying rose star",combat.StarSprite,p,size,12);
            projectiles.Add(new Projectile{sr=r,velocity=aim.normalized*speed,damage=damage,radius=radius,life=.85f});
        }
        void Burst(Vector2 point,float direction,int count,bool hit)
        {
            for(int i=0;i<count;i++)
            {
                float a=(i/(float)count)*Mathf.PI*2;
                Vector2 v=new Vector2(Mathf.Cos(a)*3f+direction*2,Mathf.Sin(a)*3f);
                var sr=Art("Attack spark",combat.Square,point,.07f+(i%3)*.025f,18);
                sr.transform.localScale=new Vector3(.16f,.045f,1);sr.transform.rotation=Quaternion.Euler(0,0,Mathf.Atan2(v.y,v.x)*Mathf.Rad2Deg);
                sr.color=hit?new Color(1,.78f,.66f):new Color(1,.25f,.38f);
                float life=.16f+(i%4)*.045f;sparks.Add(new Spark{sr=sr,velocity=v,life=life,maxLife=life});
            }
        }
        void Update()
        {
            if(!combat||!combat.GetComponent<EclipsePlayer>().enabled)return;
            float dt=Time.deltaTime;
            if(dt<=0)return;
            for(int i=sparks.Count-1;i>=0;i--){var s=sparks[i];s.life-=dt;if(s.life<=0){Destroy(s.sr.gameObject);sparks.RemoveAt(i);continue;}s.velocity+=Vector2.down*dt*5;s.sr.transform.position+=(Vector3)(s.velocity*dt);var color=s.sr.color;color.a=s.life/s.maxLife;s.sr.color=color;}
            for(int i=trails.Count-1;i>=0;i--)
            {
                var t=trails[i];t.life-=dt;
                if(t.life<=0){Destroy(t.sr.gameObject);trails.RemoveAt(i);continue;}
                t.sr.color=new Color(1,.12f,.23f,.64f*t.life/t.duration);
            }
            for(int i=pickups.Count-1;i>=0;i--)
            {
                var p=pickups[i];
                p.sr.transform.position=p.origin+Vector2.up*(Mathf.Sin(Time.time*3+i)*.12f);
                p.sr.transform.rotation=Quaternion.Euler(0,0,Mathf.Sin(Time.time*2+i)*12);
                p.sr.color=new Color(1,.92f,.96f,.82f+Mathf.Sin(Time.time*4)*.15f);
                if(Vector2.Distance(combat.transform.position,p.origin)<1.05f)
                {combat.Collect(p.weapon);Destroy(p.sr.gameObject);pickups.RemoveAt(i);}
            }
            for(int i=slashes.Count-1;i>=0;i--)
            {
                var s=slashes[i];s.life-=dt;
                if(s.life<=0){Destroy(s.sr.gameObject);slashes.RemoveAt(i);continue;}
                s.sr.transform.position=combat.transform.position+new Vector3(s.direction*.48f,.05f,0);
                s.sr.transform.rotation=Quaternion.Euler(0,0,s.direction*(s.angle+Mathf.Lerp(-s.sweep*.5f,s.sweep*.5f,s.life/.15f)));
                s.sr.color=new Color(1,.12f,.23f,s.life/.15f);
            }
            for(int i=projectiles.Count-1;i>=0;i--)
            {
                var p=projectiles[i];p.life-=dt;
                Vector2 origin=p.sr.transform.position;Vector2 dir=p.velocity.normalized;
                p.trailClock-=dt;
                if(p.trailClock<=0&&dt>0){p.trailClock=.026f;Echo(combat.StarSprite,origin,.48f,p.sr.transform.eulerAngles.z,false,.16f);}
                float distance=p.velocity.magnitude*dt;
                float direction=Mathf.Sign(p.velocity.x);
                bool struck=false;float nearest=distance+.01f;EclipseEnemy victim=null;
                // Swept circle avoids tunneling; terrain also stops projectiles.
                // Enemies use layer 2 (Ignore Raycast), excluded by DefaultRaycastLayers.
                // Explicitly include terrain and enemy colliders; the player is skipped below.
                const int projectileMask=(1<<0)|(1<<2);
                var hits=Physics2D.CircleCastAll(origin,p.radius,dir,distance,projectileMask);
                foreach(var h in hits)
                {
                    if(!h.collider||h.collider.gameObject==combat.gameObject)continue;
                    var enemy=h.collider.GetComponent<EclipseEnemy>();
                    if(enemy&&!enemy.Alive)continue;
                    if(!enemy&&h.collider.gameObject.layer!=0)continue;
                    if(h.distance<nearest){nearest=h.distance;victim=enemy;struck=true;}
                }
                if(struck&&victim&&victim.Hit(direction,p.damage))Burst(origin+dir*nearest,direction,12,true);
                if(struck||p.life<=0){Destroy(p.sr.gameObject);projectiles.RemoveAt(i);continue;}
                p.sr.transform.position=origin+dir*distance;p.sr.transform.Rotate(0,0,-direction*950*dt);
            }
        }
        void OnDestroy(){if(arcSprite)Destroy(arcSprite);if(arcTexture)Destroy(arcTexture);}
    }
}
