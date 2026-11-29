using UnityEngine;
using System.Collections.Generic;

namespace Eclipse
{
    // Owns transient monsters, pickups and projectiles; all are removed on room change.
    public sealed class EclipseArena : MonoBehaviour
    {
        sealed class Pickup { public SpriteRenderer sr; public Vector2 origin;public EclipseWeapon weapon; }
        sealed class Projectile { public SpriteRenderer sr; public float direction,life; }
        sealed class Slash { public SpriteRenderer sr; public float direction,life; }
        readonly List<Pickup> pickups=new List<Pickup>();
        readonly List<Projectile> projectiles=new List<Projectile>();
        readonly List<Slash> slashes=new List<Slash>();
        readonly List<EclipseEnemy> enemies=new List<EclipseEnemy>();
        EclipseCombat combat;
        public void Build(EclipseCombat owner,int room)
        {
            combat=owner;
            if(room==1)
            {
                AddPickup(EclipseWeapon.Knife,-12.1f,EclipseIllustratedLevel.Floor+.55f);
                AddPickup(EclipseWeapon.Star,7.1f,EclipseIllustratedLevel.Floor+.55f);
                AddEnemy(-5.4f,EclipseIllustratedLevel.Floor,-7.1f,-4.1f);
                AddEnemy(10.5f,EclipseIllustratedLevel.Floor,8.3f,12.7f);
            }
            else
            {
                float floor=EclipseIllustratedLevel.Pixel(0,727).y;
                AddPickup(EclipseWeapon.Star,-10.5f,floor+.55f);
                AddPickup(EclipseWeapon.Knife,-8.7f,floor+.55f);
                AddEnemy(-3.5f,floor,-6.4f,-1.1f);
                AddEnemy(9.6f,floor,7.1f,12.5f);
            }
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
        void AddEnemy(float x,float floor,float left,float right)
        {
            var g=new GameObject("Masked forest spirit (3 HP)");g.transform.SetParent(transform,false);
            g.transform.position=new Vector3(x,floor+.42f,0);
            var e=g.AddComponent<EclipseEnemy>();e.Setup(combat,left,right);enemies.Add(e);
        }
        public void Melee(float direction)
        {
            Vector2 origin=combat.transform.position;
            var r=Art("Knife arc",combat.KnifeSprite,origin+new Vector2(direction*.65f,.12f),1.25f,12);
            r.flipX=direction<0;slashes.Add(new Slash{sr=r,direction=direction,life=.15f});
            EclipseEnemy best=null;float bestDistance=1.45f;
            foreach(var enemy in enemies)
            {
                if(!enemy||!enemy.Alive)continue;
                Vector2 delta=(Vector2)enemy.transform.position-origin;
                if(delta.x*direction<-.12f||Mathf.Abs(delta.y)>.82f||Mathf.Abs(delta.x)>bestDistance)continue;
                if(Physics2D.Linecast(origin,enemy.transform.position,1<<0))continue;
                best=enemy;bestDistance=Mathf.Abs(delta.x);
            }
            if(best)best.Hit(direction);
        }
        public void Throw(float direction)
        {
            Vector2 p=(Vector2)combat.transform.position+new Vector2(direction*.34f,.15f);
            var r=Art("Flying rose star",combat.StarSprite,p,.48f,12);
            projectiles.Add(new Projectile{sr=r,direction=direction,life=.75f});
        }
        void Update()
        {
            if(!combat||!combat.GetComponent<EclipsePlayer>().enabled)return;
            float dt=Time.deltaTime;
            for(int i=pickups.Count-1;i>=0;i--)
            {
                var p=pickups[i];
                p.sr.transform.position=p.origin+Vector2.up*(Mathf.Sin(Time.time*3+i)*.12f);
                p.sr.transform.rotation=Quaternion.Euler(0,0,Mathf.Sin(Time.time*2+i)*12);
                p.sr.color=new Color(1,.92f,.96f,.82f+Mathf.Sin(Time.time*4)*.15f);
                if(Vector2.Distance(combat.transform.position,p.origin)<.82f)
                {combat.Collect(p.weapon);Destroy(p.sr.gameObject);pickups.RemoveAt(i);}
            }
            for(int i=slashes.Count-1;i>=0;i--)
            {
                var s=slashes[i];s.life-=dt;
                if(s.life<=0){Destroy(s.sr.gameObject);slashes.RemoveAt(i);continue;}
                s.sr.transform.position=combat.transform.position+new Vector3(s.direction*.65f,.12f,0);
                s.sr.transform.rotation=Quaternion.Euler(0,0,s.direction*Mathf.Lerp(-65,65,s.life/.15f));
                s.sr.color=new Color(1,1,1,s.life/.15f);
            }
            for(int i=projectiles.Count-1;i>=0;i--)
            {
                var p=projectiles[i];p.life-=dt;
                Vector2 origin=p.sr.transform.position;Vector2 dir=Vector2.right*p.direction;
                float distance=14f*dt;
                bool struck=false;float nearest=distance+.01f;EclipseEnemy victim=null;
                // Swept circle avoids tunneling; terrain also stops projectiles.
                var hits=Physics2D.CircleCastAll(origin,.10f,dir,distance);
                foreach(var h in hits)
                {
                    if(!h.collider||h.collider.gameObject==combat.gameObject)continue;
                    var enemy=h.collider.GetComponent<EclipseEnemy>();
                    if(enemy&&!enemy.Alive)continue;
                    if(!enemy&&h.collider.gameObject.layer!=0)continue;
                    if(h.distance<nearest){nearest=h.distance;victim=enemy;struck=true;}
                }
                if(struck&&victim)victim.Hit(p.direction);
                if(struck||p.life<=0){Destroy(p.sr.gameObject);projectiles.RemoveAt(i);continue;}
                p.sr.transform.position=origin+dir*distance;p.sr.transform.Rotate(0,0,-p.direction*950*dt);
            }
        }
    }
}
