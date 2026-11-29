using UnityEngine;
using System.Collections.Generic;

namespace Eclipse
{
    // Owns transient monsters, pickups and projectiles; all are removed on room change.
    public sealed class EclipseArena : MonoBehaviour
    {
        sealed class Pickup { public SpriteRenderer sr; public Vector2 origin;public EclipseWeapon weapon; public SpriteRenderer halo; }
        sealed class Projectile { public SpriteRenderer sr; public Vector2 velocity; public int damage; public float radius,life,trailClock;public bool arrow; }
        sealed class Slash { public SpriteRenderer sr; public float direction,life,angle,sweep; }
        readonly List<Pickup> pickups=new List<Pickup>();
        readonly List<Projectile> projectiles=new List<Projectile>();
        readonly List<Slash> slashes=new List<Slash>();
        sealed class Trail { public SpriteRenderer sr; public float life,duration; }
        readonly List<Trail> trails=new List<Trail>();
        sealed class Spark { public SpriteRenderer sr;public Vector2 velocity; public float life,maxLife; }
        readonly List<Spark> sparks=new List<Spark>();
        Sprite arcSprite,arrowSprite,edgeSprite,pickupGlow;
        Texture2D pickupGlowTexture;
        readonly RaycastHit2D[] projectileHits=new RaycastHit2D[32];
        ContactFilter2D projectileFilter;
        Texture2D inventoryAtlas;
        Sprite[] inventoryIcons;
        public Sprite LanternIcon {get;private set;}
        Texture2D edgeTexture;
        readonly Dictionary<EclipseWeapon,Sprite> weaponIcons=new Dictionary<EclipseWeapon,Sprite>();
        readonly List<Texture2D> iconTextures=new List<Texture2D>();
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
            MakeArc();MakeLanternIcon();LoadInventoryIcons();MakePickupGlow();
            projectileFilter=new ContactFilter2D();projectileFilter.SetLayerMask((1<<0)|(1<<2));projectileFilter.useTriggers=false;
            MakeWeaponIcon(EclipseWeapon.Axe);MakeWeaponIcon(EclipseWeapon.Bow);MakeWeaponIcon(EclipseWeapon.Scythe);MakeArrow();
            if(room==1)
            {
                AddPickup(EclipseWeapon.Axe,-8.8f,EclipseIllustratedLevel.Floor+.55f);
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
                AddPickup(EclipseWeapon.Bow,-6.8f,floor+.55f);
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
        void MakeArrow(){const int n=96;var t=new Texture2D(n,n,TextureFormat.RGBA32,false);var p=new Color[n*n];for(int y=0;y<n;y++)for(int x=0;x<n;x++){float u=(x+.5f)/n*2-1,v=(y+.5f)/n*2-1;bool core=Mathf.Abs(v)<.06f&&u>-.84f&&u<.83f;bool head=u>.40f&&u<.87f&&Mathf.Abs(v)<(.87f-u)*.47f;bool feather=u<-.48f&&u>-.83f&&Mathf.Abs(v)<.15f;float glow=Mathf.Clamp01(1-Mathf.Abs(v)*5)*Mathf.Clamp01(1-Mathf.Abs(u));p[y*n+x]=core||head||feather?new Color(.86f,.96f,1):new Color(.25f,.63f,1,glow*.32f);}t.SetPixels(p);t.Apply();iconTextures.Add(t);arrowSprite=Sprite.Create(t,new Rect(0,0,n,n),new Vector2(.5f,.5f),n);}
        void MakeLanternIcon(){const int n=96;var t=new Texture2D(n,n,TextureFormat.RGBA32,false);var p=new Color[n*n];for(int y=0;y<n;y++)for(int x=0;x<n;x++){float u=(x+.5f)/n*2-1,v=(y+.5f)/n*2-1;bool ring=Mathf.Abs(Mathf.Sqrt(u*u+(v-.66f)*(v-.66f))-.16f)<.04f;bool frame=Mathf.Abs(u)<.46f&&v>-.65f&&v<.40f;bool border=frame&&(Mathf.Abs(u)>.36f||v<-.52f||v>.32f);bool roof=v>.40f&&v<.55f&&Mathf.Abs(u)<(.64f-v)*2.3f;float glow=Mathf.Clamp01(1-Mathf.Sqrt(u*u+(v+.12f)*(v+.12f))*2);p[y*n+x]=ring||border||roof?new Color(.91f,.63f,.52f):frame?new Color(1,.52f,.32f,.25f+glow*.75f):Color.clear;}t.SetPixels(p);t.Apply();iconTextures.Add(t);LanternIcon=Sprite.Create(t,new Rect(0,0,n,n),new Vector2(.5f,.5f),n);}
        void MakeWeaponIcon(EclipseWeapon weapon)
        {
            const int n=96;var t=new Texture2D(n,n,TextureFormat.RGBA32,false);var pixels=new Color[n*n];
            for(int y=0;y<n;y++)for(int x=0;x<n;x++){
                float u=(x+.5f)/n*2-1,v=(y+.5f)/n*2-1;float r=Mathf.Sqrt(u*u+v*v);
                bool shaft=Mathf.Abs(u+v*.55f)<.065f&&Mathf.Abs(v)<.83f;
                bool mark=weapon==EclipseWeapon.Axe?shaft||(v>.15f&&v<.78f&&Mathf.Abs(u+.25f)<.48f-v*.12f):weapon==EclipseWeapon.Bow?(Mathf.Abs(r-.76f)<.075f&&u>.02f)||Mathf.Abs(u-.04f)<.035f&&Mathf.Abs(v)<.74f:shaft||(v>.10f&&Mathf.Abs(Mathf.Sqrt((u-.10f)*(u-.10f)+(v-.20f)*(v-.20f))-.59f)<.11f&&u>-.30f);
                pixels[y*n+x]=mark?new Color(.83f,.79f,1):Color.clear;
            }
            t.SetPixels(pixels);t.Apply();iconTextures.Add(t);weaponIcons[weapon]=Sprite.Create(t,new Rect(0,0,n,n),new Vector2(.5f,.5f),n);
        }
        Color WeaponTint(){var w=combat.ActiveWeapon;return w==EclipseWeapon.Axe?new Color(1,.52f,.14f):w==EclipseWeapon.Scythe?new Color(.65f,.28f,1):w==EclipseWeapon.Bow?new Color(.22f,.75f,1):w==EclipseWeapon.Star?new Color(1,.36f,.68f):new Color(1,.13f,.28f);}
        void AddEdge(SpriteRenderer sr)
        {
            if(sr.sprite!=arcSprite||!edgeSprite)return;
            var g=new GameObject("Subtle slash rim");g.transform.SetParent(sr.transform,false);
            var rim=g.AddComponent<SpriteRenderer>();rim.sprite=edgeSprite;rim.flipX=sr.flipX;
            rim.sortingLayerID=sr.sortingLayerID;rim.sortingOrder=sr.sortingOrder+1;
            rim.sharedMaterial=sr.sharedMaterial;SetEdgeOpacity(sr,rim);
        }
        void SetEdgeOpacity(SpriteRenderer sr,SpriteRenderer rim)
        {
            Color c=Color.Lerp(sr.color,Color.white,.22f);c.a=sr.color.a*.46f;rim.color=c;rim.flipX=sr.flipX;
        }
        void FadeEdge(SpriteRenderer sr){if(sr.transform.childCount>0){var rim=sr.transform.GetChild(0).GetComponent<SpriteRenderer>();if(rim)SetEdgeOpacity(sr,rim);}}
        // Original angular, tapered manga-style streaks, with a restrained edge highlight.
        void MakeArc()
        {
            const int n=256;
            edgeTexture=new Texture2D(n,n,TextureFormat.RGBA32,false);
            arcTexture=new Texture2D(n,n,TextureFormat.RGBA32,false);
            var edges=new Color32[n*n];var pixels=new Color32[n*n];
            for(int y=0;y<n;y++)for(int x=0;x<n;x++)
            {
                float u=(x+.5f)/n*2-1,v=(y+.5f)/n*2-1;
                float body=0,rim=0;
                // Main stroke: asymmetric curved blade with long pointed ends.
                SlashBand(u,v,-.92f,.92f,.32f,.49f,.105f,1f,0f,ref body,ref rim);
                // Separate short, jagged ribbons break up the silhouette.
                SlashBand(u,v,-.57f,.90f,.12f,.47f,.060f,.79f,.14f,ref body,ref rim);
                SlashBand(u,v,-.88f,.24f,.08f,.39f,.042f,.60f,-.06f,ref body,ref rim);
                SlashBand(u,v,.08f,.97f,.53f,.34f,.037f,.66f,.08f,ref body,ref rim);
                SlashBand(u,v,-.96f,-.06f,.34f,.30f,.028f,.55f,-.10f,ref body,ref rim);
                pixels[y*n+x]=new Color(1,1,1,Mathf.Clamp01(body));
                edges[y*n+x]=new Color(1,1,1,Mathf.Clamp01(rim));
            }
            arcTexture.SetPixels32(pixels);arcTexture.Apply();arcTexture.filterMode=FilterMode.Bilinear;
            arcSprite=Sprite.Create(arcTexture,new Rect(0,0,n,n),new Vector2(.5f,.5f),n,0,SpriteMeshType.FullRect);
            edgeTexture.SetPixels32(edges);edgeTexture.Apply();edgeTexture.filterMode=FilterMode.Bilinear;
            edgeSprite=Sprite.Create(edgeTexture,new Rect(0,0,n,n),new Vector2(.5f,.5f),n,0,SpriteMeshType.FullRect);
        }
        static void SlashBand(float u,float v,float low,float high,float baseX,float bend,float width,float opacity,float slant,ref float body,ref float rim)
        {
            float t=(v-low)/(high-low);if(t<=0||t>=1)return;
            float taper=Mathf.Pow(Mathf.Sin(t*Mathf.PI),.78f);
            // Intentional sharp notches; they are baked into the texture, not animated flicker.
            float tooth=Mathf.Repeat(t*5.0f,1f);
            float jag=Mathf.Lerp(.60f,1.18f,tooth);
            float center=baseX+bend*taper+slant*(t-.5f);
            float half=width*taper*jag;
            float dist=Mathf.Abs(u-center);
            float mask=Mathf.Clamp01((half-dist)/.012f)*opacity;
            body=Mathf.Max(body,mask);
            float edge=Mathf.Clamp01(1-Mathf.Abs(u-(center+half*.70f))/.012f)*taper*opacity;
            rim=Mathf.Max(rim,edge);
        }
        void Echo(Sprite sprite,Vector2 position,float size,float angle,bool flip,float duration)
        {
            var r=Art("Crimson attack trail",sprite,position,size,10);
            r.flipX=flip;r.transform.rotation=Quaternion.Euler(0,0,angle);
            var tint=WeaponTint();tint.a=.64f;r.color=tint;AddEdge(r);
            trails.Add(new Trail{sr=r,life=duration,duration=duration});
        }
        SpriteRenderer Art(string name,Sprite sprite,Vector2 pos,float size,int order)
        {
            var g=new GameObject(name);g.transform.SetParent(transform,false);g.transform.position=pos;
            g.transform.localScale=new Vector3(size,size,1);
            var r=g.AddComponent<SpriteRenderer>();r.sprite=sprite;r.sortingOrder=order;
            if(combat.Material)r.sharedMaterial=combat.Material;return r;
        }
        void LoadInventoryIcons()
        {
            var asset=Resources.Load<TextAsset>("Eclipse/EclipseEquipmentIcons");if(!asset)return;
            inventoryAtlas=new Texture2D(2,2,TextureFormat.RGBA32,false);
            if(!ImageConversion.LoadImage(inventoryAtlas,asset.bytes,false)||inventoryAtlas.width!=768||inventoryAtlas.height!=512){Destroy(inventoryAtlas);inventoryAtlas=null;return;}
            inventoryAtlas.filterMode=FilterMode.Bilinear;inventoryIcons=new Sprite[6];for(int i=0;i<6;i++)inventoryIcons[i]=Sprite.Create(inventoryAtlas,new Rect(i%3*256,(1-i/3)*256,256,256),new Vector2(.5f,.5f),256,0,SpriteMeshType.FullRect);
        }
        public Sprite WeaponIcon(EclipseWeapon weapon)
        {
            if(inventoryIcons!=null&&(int)weapon>=1&&(int)weapon<=6)return inventoryIcons[(int)weapon-1];
            if(weapon==EclipseWeapon.Lantern)return LanternIcon;
            if(weapon==EclipseWeapon.Knife)return combat.KnifeSprite;
            if(weapon==EclipseWeapon.Star)return combat.StarSprite;
            return weaponIcons.TryGetValue(weapon,out var sprite)?sprite:null;
        }
        void MakePickupGlow(){const int n=64;pickupGlowTexture=new Texture2D(n,n,TextureFormat.RGBA32,false);var p=new Color[n*n];for(int y=0;y<n;y++)for(int x=0;x<n;x++){float u=(x+.5f)/n*2-1,v=(y+.5f)/n*2-1;float d=Mathf.Sqrt(u*u+v*v);p[y*n+x]=new Color(1,1,1,Mathf.Pow(Mathf.Clamp01(1-d),2));}pickupGlowTexture.SetPixels(p);pickupGlowTexture.Apply();pickupGlowTexture.filterMode=FilterMode.Bilinear;pickupGlow=Sprite.Create(pickupGlowTexture,new Rect(0,0,n,n),new Vector2(.5f,.5f),n);}
        Color PickupTint(EclipseWeapon w)=>w==EclipseWeapon.Axe?new Color(1,.58f,.24f):w==EclipseWeapon.Bow?new Color(.35f,.76f,1):w==EclipseWeapon.Scythe?new Color(.72f,.40f,1):new Color(1,.40f,.60f);
        void AddPickup(EclipseWeapon weapon,float x,float y)
        {
            if(combat.Owns(weapon))return;
            Vector2 pos=new Vector2(x,y);
            var r=Art(weapon.ToString()+" pickup",WeaponIcon(weapon),pos,1.15f,11);
            var halo=Art("Equipment aura",pickupGlow,pos,1.65f,9);var tint=PickupTint(weapon);tint.a=.32f;halo.color=tint;
            pickups.Add(new Pickup{sr=r,origin=pos,weapon=weapon,halo=halo});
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
            var r=Art("Knife arc",arcSprite,origin+new Vector2(direction*.48f,.05f),3.2f,12);AddEdge(r);
            for(int i=0;i<3;i++)Echo(arcSprite,origin+new Vector2(direction*(.36f-i*.12f),.05f),3.2f-i*.22f,direction*(i*19-18),direction<0,.17f+i*.035f);
            float angle=combo==0?65:combo==1?8:combo==2?-8:-42;
            float sweep=combo==0?150:combo==1?-100:combo==2?110:145;
            r.flipX=direction<0;FadeEdge(r);slashes.Add(new Slash{sr=r,direction=direction,life=.15f,angle=angle,sweep=sweep});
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
                if(spin){if(delta.magnitude<=2.85f&&!Physics2D.Linecast(origin,enemy.transform.position,1<<0))if(enemy.Hit(delta.x>=0?1:-1,2))combat.GainEnergy(5);continue;}
                if(delta.x*direction<-.12f||Mathf.Abs(delta.x)>bestDistance)continue;
                if(Physics2D.Linecast(origin,enemy.transform.position,1<<0))continue;
                best=enemy;bestDistance=Mathf.Abs(delta.x);
            }
            if(best&&best.Hit(direction,damage)){Burst(best.transform.position,direction,damage>1?16:10,true);combat.GainEnergy(5);}
        }
        public void SpecialAttack(EclipseWeapon weapon,float facing,EclipseAttackKind kind,int combo,float charge=0)
        {
            Vector2 origin=combat.transform.position;
            bool skill=kind==EclipseAttackKind.Skill,heavy=kind==EclipseAttackKind.Heavy;
            if(weapon==EclipseWeapon.Bow)
            {
                var artwork=combat.GetComponent<EclipseSpriteCharacter>();
                Vector2 p=artwork?artwork.BowReleasePoint(kind,combo,facing):origin+new Vector2(facing*.55f,.48f);
                Vector2 aim=Vector2.right*facing;float nearest=14f;
                foreach(var enemy in enemies){if(!enemy||!enemy.Alive)continue;Vector2 d=(Vector2)enemy.transform.position-p;if(d.x*facing<=0||Mathf.Abs(d.y)>3||d.magnitude>=nearest||Physics2D.Linecast(p,p+d,1<<0))continue;nearest=d.magnitude;aim=d.normalized;}
                if(skill){Vector2 center=p+aim*Mathf.Min(nearest,4.5f);for(int i=-2;i<=2;i++){Vector2 start=center+new Vector2(i*.65f,3.2f);if(!Physics2D.OverlapCircle(start,.12f,1<<0))SpawnStar(start,Vector2.down,1,.58f,.15f,19f,true);}}
                else{SpawnStar(p,aim,heavy?2+Mathf.RoundToInt(charge*2):1,heavy ? .8f:.42f,heavy ? .25f:.13f,heavy?20f+charge*6f:18f,true);if(combo==2&&!heavy)SpawnStar(p+Vector2.up*.18f,Quaternion.Euler(0,0,8*facing)*aim,1,.36f,.12f,17f,true);}
                Burst(p,facing,heavy?14:7,false);return;
            }
            bool scythe=weapon==EclipseWeapon.Scythe;
            float range=scythe?(skill?5f:heavy?3.4f:2.7f):(skill?4.1f:heavy?2.8f:2.2f);
            int damage=skill?(scythe?4:3):heavy?3:scythe?(combo==4?3:1):2;
            int arcs=skill?8:heavy?5:3;
            Color tint=scythe?new Color(.67f,.23f,1,.8f):new Color(1,.56f,.19f,.8f);
            for(int i=0;i<arcs;i++){
                var sr=Art("Weapon crescent",arcSprite,origin+Vector2.right*facing*.5f,range*1.7f,12);sr.flipX=facing<0;sr.transform.rotation=Quaternion.Euler(0,0,skill?i*45:facing*((i-1)*25+combo*12));sr.color=tint;AddEdge(sr);trails.Add(new Trail{sr=sr,life=.24f+i*.025f,duration=.24f+i*.025f});
            }
            Burst(origin+Vector2.right*facing*.8f,facing,skill?24:12,false);
            if(weapon==EclipseWeapon.Axe&&skill){Vector2 point=origin+Vector2.right*facing*1.15f;var wave=Art("Rift shockwave",arcSprite,point,1.9f,12);wave.flipX=facing<0;wave.color=new Color(1,.65f,.23f,.85f);AddEdge(wave);projectiles.Add(new Projectile{sr=wave,velocity=Vector2.right*facing*9f,damage=2,radius=.40f,life=.55f,arrow=true});}
            foreach(var enemy in enemies){if(!enemy||!enemy.Alive)continue;Vector2 d=(Vector2)enemy.transform.position-origin;if(Mathf.Abs(d.y)>1.65f||d.magnitude>range||(!skill&&d.x*facing<-.15f)||Physics2D.Linecast(origin,enemy.transform.position,1<<0))continue;if(enemy.Hit(d.x>=0?1:-1,damage)){Burst(enemy.transform.position,facing,16,true);combat.GainEnergy(5);}}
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
                hit.Add(enemy);if(enemy.Hit(facing,2)){Burst(target,facing,16,true);combat.GainEnergy(5);}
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
        void SpawnStar(Vector2 p,Vector2 aim,int damage,float size,float radius,float speed=14f,bool arrow=false)
        {
            var r=Art(arrow?"Astral arrow":"Flying rose star",arrow?arrowSprite:combat.StarSprite,p,size,12);
            if(arrow)r.transform.rotation=Quaternion.Euler(0,0,Mathf.Atan2(aim.y,aim.x)*Mathf.Rad2Deg);
            projectiles.Add(new Projectile{sr=r,velocity=aim.normalized*speed,damage=damage,radius=radius,life=arrow?1.1f:.85f,arrow=arrow});
        }
        void Burst(Vector2 point,float direction,int count,bool hit)
        {
            if(hit)
            for(int i=0;i<count;i++)
            {
                float a=(i/(float)count)*Mathf.PI*2;
                Vector2 v=new Vector2(Mathf.Cos(a)*3f+direction*2,Mathf.Sin(a)*3f);
                var sr=Art("Attack spark",combat.Square,point,.07f+(i%3)*.025f,18);
                sr.transform.localScale=new Vector3(.16f,.045f,1);sr.transform.rotation=Quaternion.Euler(0,0,Mathf.Atan2(v.y,v.x)*Mathf.Rad2Deg);
                var tint=WeaponTint();sr.color=hit?Color.Lerp(tint,Color.white,.55f):tint;AddEdge(sr);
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
                var tint=t.sr.color;tint.a=.52f*t.life/t.duration;t.sr.color=tint;FadeEdge(t.sr);
            }
            for(int i=pickups.Count-1;i>=0;i--)
            {
                var p=pickups[i];
                p.sr.transform.position=p.origin+Vector2.up*(Mathf.Sin(Time.time*3+i)*.12f);
                p.sr.transform.rotation=Quaternion.Euler(0,0,Mathf.Sin(Time.time*2+i)*12);
                p.sr.color=Color.white;
                if(p.halo){p.halo.transform.position=p.sr.transform.position;var tint=PickupTint(p.weapon);tint.a=.23f+.09f*Mathf.Sin(Time.time*3+i);p.halo.color=tint;}
                if(Vector2.Distance(combat.transform.position,p.origin)<1.05f)
                {combat.Collect(p.weapon);Burst(p.origin,1,9,false);Destroy(p.sr.gameObject);if(p.halo)Destroy(p.halo.gameObject);pickups.RemoveAt(i);}
            }
            for(int i=slashes.Count-1;i>=0;i--)
            {
                var s=slashes[i];s.life-=dt;
                if(s.life<=0){Destroy(s.sr.gameObject);slashes.RemoveAt(i);continue;}
                s.sr.transform.position=combat.transform.position+new Vector3(s.direction*.48f,.05f,0);
                s.sr.transform.rotation=Quaternion.Euler(0,0,s.direction*(s.angle+Mathf.Lerp(-s.sweep*.5f,s.sweep*.5f,s.life/.15f)));
                s.sr.color=new Color(1,.12f,.23f,.72f*s.life/.15f);FadeEdge(s.sr);
            }
            for(int i=projectiles.Count-1;i>=0;i--)
            {
                var p=projectiles[i];p.life-=dt;
                Vector2 origin=p.sr.transform.position;Vector2 dir=p.velocity.normalized;
                p.trailClock-=dt;
                if(p.trailClock<=0&&dt>0){p.trailClock=.026f;Echo(p.sr.sprite,origin,.48f,p.sr.transform.eulerAngles.z,p.sr.flipX,.16f);}
                float distance=p.velocity.magnitude*dt;
                float direction=Mathf.Sign(p.velocity.x);
                bool struck=false;float nearest=distance+.01f;EclipseEnemy victim=null;
                // Swept circle avoids tunneling; terrain also stops projectiles.
                // Enemies use layer 2 (Ignore Raycast), excluded by DefaultRaycastLayers.
                // Explicitly include terrain and enemy colliders; the player is skipped below.
                int hitCount=Physics2D.CircleCast(origin,p.radius,dir,projectileFilter,projectileHits,distance);
                for(int hIndex=0;hIndex<hitCount;hIndex++)
                {
                    var h=projectileHits[hIndex];
                    if(!h.collider||h.collider.gameObject==combat.gameObject)continue;
                    var enemy=h.collider.GetComponent<EclipseEnemy>();
                    if(enemy&&!enemy.Alive)continue;
                    if(!enemy&&h.collider.gameObject.layer!=0)continue;
                    if(h.distance<nearest){nearest=h.distance;victim=enemy;struck=true;}
                }
                if(struck&&victim&&victim.Hit(direction,p.damage)){Burst(origin+dir*nearest,direction,12,true);combat.GainEnergy(5);}
                if(struck||p.life<=0){Destroy(p.sr.gameObject);projectiles.RemoveAt(i);continue;}
                p.sr.transform.position=origin+dir*distance;if(!p.arrow)p.sr.transform.Rotate(0,0,-direction*950*dt);
            }
        }
        void OnDestroy(){foreach(var icon in weaponIcons.Values)if(icon)Destroy(icon);foreach(var tex in iconTextures)if(tex)Destroy(tex);if(pickupGlow)Destroy(pickupGlow);if(pickupGlowTexture)Destroy(pickupGlowTexture);if(edgeSprite)Destroy(edgeSprite);if(edgeTexture)Destroy(edgeTexture);if(inventoryIcons!=null)foreach(var icon in inventoryIcons)if(icon)Destroy(icon);if(inventoryAtlas)Destroy(inventoryAtlas);if(LanternIcon)Destroy(LanternIcon);if(arrowSprite)Destroy(arrowSprite);if(arcSprite)Destroy(arcSprite);if(arcTexture)Destroy(arcTexture);}
    }
}
