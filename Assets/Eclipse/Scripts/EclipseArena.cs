using UnityEngine;
using System.Collections.Generic;

namespace Eclipse
{
    // Owns transient monsters, pickups and projectiles; all are removed on room change.
    [DefaultExecutionOrder(50)]
    public sealed class EclipseArena : MonoBehaviour
    {
        sealed class Pickup { public SpriteRenderer sr; public Vector2 origin;public EclipseWeapon weapon; public SpriteRenderer halo; }
        sealed class Projectile { public SpriteRenderer sr; public Vector2 velocity; public int damage; public float radius,life,trailClock;public bool arrow,hostile,visualOnly,heavyArrow;public HashSet<EclipseEnemy> volley; }
        sealed class RainVolley { public Vector2 center; public float facing,timer,interval,hitTimer; public int totalDrops,spawned,realLeft; }
        readonly List<RainVolley> rainVolleys=new List<RainVolley>();
        sealed class RequiemWave { public Vector2 center; public float facing,radius,timer; public int phase; }
        readonly List<RequiemWave> requiemWaves=new List<RequiemWave>();
        sealed class Slash { public SpriteRenderer sr; public float direction,life,angle,sweep; }
        readonly List<Pickup> pickups=new List<Pickup>();
        readonly List<Projectile> projectiles=new List<Projectile>();
        readonly List<Slash> slashes=new List<Slash>();
        sealed class Trail { public SpriteRenderer sr; public float life,duration,opacity=.64f,spin;public Sprite source; }
        readonly List<Trail> trails=new List<Trail>();
        sealed class Spark { public SpriteRenderer sr;public Vector2 velocity; public float life,maxLife; }
        readonly List<Spark> sparks=new List<Spark>();
        sealed class RingWave { public SpriteRenderer sr; public float startScale,endScale,life,maxLife,spin; }
        readonly List<RingWave> rings=new List<RingWave>();
        Sprite arcSprite,arrowSprite,edgeSprite,pickupGlow,ringSprite,boltSprite;
        Sprite[] crowFrames;
        Texture2D crowSheet;
        Texture2D pickupGlowTexture,ringTexture,boltTexture;
        static readonly Dictionary<int,Sprite> attackShapes=new Dictionary<int,Sprite>();
        static readonly Dictionary<Sprite,SlashFrames> slashFrames=new Dictionary<Sprite,SlashFrames>();
        sealed class SlashFrames{public Sprite[] body,core;public byte[] firstVisible;public int resolution;}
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
        EclipsePlayer cachedPlayer;
        CapsuleCollider2D cachedPlayerBox;
        EclipseEnemy boss;
        PrototypeRoom run;
        EclipseIllustratedLevel level;
        public EclipseIllustratedLevel Level => level;
        int encounterRoom;
        string SpawnId(float x,float floor,int variant)=>encounterRoom+":"+Mathf.RoundToInt(x*1000)+":"+Mathf.RoundToInt(floor*1000)+":"+variant;
        internal void RecordDefeat(string id){if(run)run.RecordEnemyProgress(id);}
        internal int SummonsUsed(string keeperId)
        {int count=0;while(count<2&&run&&run.EnemyCleared(keeperId+":summoned:"+count))count++;return count;}
        public bool DiscoverIcon(Camera camera,out WorldIcon icon)
        {
            foreach(var enemy in enemies)
                if(enemy&&enemy.DiscoverIcon(camera,out icon))return true;
            icon=default;
            return false;
        }
        public bool GuardsRemain=>enemies.Exists(enemy=>enemy&&enemy.Alive);
        public int RemainingGuards{get{int c=0;for(int i=0;i<enemies.Count;i++)if(enemies[i]&&enemies[i].Alive)c++;return c;}}
        public int RemainingNonBossGuards{get{int c=0;for(int i=0;i<enemies.Count;i++)if(enemies[i]&&enemies[i].Alive&&!enemies[i].IsBoss)c++;return c;}}
        public bool BossDefeated=>boss&&boss.Defeated;
        public string BossName=>boss?(boss.IsFinalBoss?"THE SPIRE SOVEREIGN":"THE ECLIPSE WARDEN"):"";
        public int BossHealth=>boss?boss.Health:0;
        public int BossMaxHealth=>boss?boss.MaxHealth:0;
        public bool BossStaggered=>boss&&boss.Staggered;
        public float BossStaggerProgress=>boss?boss.StaggerProgress:0;
        public void Build(EclipseCombat owner,int room,bool bossCleared=false,PrototypeRoom progress=null)
        {
            combat=owner;run=progress;encounterRoom=room;level=GetComponent<EclipseIllustratedLevel>();
            cachedPlayer=owner?owner.GetComponent<EclipsePlayer>():null;
            cachedPlayerBox=owner?owner.GetComponent<CapsuleCollider2D>():null;
            LoadCrow();MakeArc();MakeLanternIcon();LoadInventoryIcons();MakePickupGlow();MakeRing();MakeBolt();
            projectileFilter=new ContactFilter2D();projectileFilter.SetLayerMask((1<<0)|(1<<2));projectileFilter.useTriggers=false;
            MakeWeaponIcon(EclipseWeapon.Axe);MakeWeaponIcon(EclipseWeapon.Bow);MakeWeaponIcon(EclipseWeapon.Scythe);MakeArrow();
            var data=EclipseWorldMap.Get(room);
            if(data.Pickups!=null)
                foreach(var p in data.Pickups)
                    AddPickup(p.Weapon,p.X,p.Y);
            if(data.Enemies!=null)
            {
                foreach(var e in data.Enemies)
                {
                    if(e.Variant==2||e.Variant==18)
                    {
                        if(!bossCleared)boss=AddEnemy(e.X,e.FloorY,e.MinX,e.MaxX,e.Variant);
                    }
                    else AddEnemy(e.X,e.FloorY,e.MinX,e.MaxX,e.Variant);
                }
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
        Color WeaponTint(){var w=combat.ActiveWeapon;return w==EclipseWeapon.Axe?new Color(1f,.40f,.04f):w==EclipseWeapon.Scythe?new Color(.75f,.10f,1f):w==EclipseWeapon.Bow?new Color(.08f,.85f,1f):w==EclipseWeapon.Star?new Color(1f,.22f,.72f):new Color(1f,.06f,.16f);}
        Material GlowMat=>combat&&combat.GlowMaterial?combat.GlowMaterial:combat?combat.Material:null;
        void MakeBolt()
        {
            const int n=64;boltTexture=new Texture2D(n,n,TextureFormat.RGBA32,false);var p=new Color[n*n];
            Vector2[] pts={new Vector2(-.92f,.02f),new Vector2(-.48f,.32f),new Vector2(-.12f,-.26f),new Vector2(.28f,.30f),new Vector2(.62f,-.18f),new Vector2(.94f,.06f)};
            for(int y=0;y<n;y++)for(int x=0;x<n;x++)
            {
                Vector2 q=new Vector2((x+.5f)/n*2f-1f,(y+.5f)/n*2f-1f);
                float best=9f;
                for(int i=0;i<pts.Length-1;i++)
                {
                    Vector2 d=pts[i+1]-pts[i];
                    float f=Mathf.Clamp01(Vector2.Dot(q-pts[i],d)/d.sqrMagnitude);
                    float dist=Vector2.Distance(q,pts[i]+d*f);
                    if(dist<best)best=dist;
                }
                float core=Mathf.Clamp01((.075f-best)/.035f);
                float glow=Mathf.Exp(-Mathf.Pow(best/.14f,2f))*.55f;
                float a=Mathf.Clamp01(core+glow);
                p[y*n+x]=new Color(1f,1f,1f,a);
            }
            boltTexture.SetPixels(p);boltTexture.Apply();boltTexture.filterMode=FilterMode.Bilinear;
            boltSprite=Sprite.Create(boltTexture,new Rect(0,0,n,n),new Vector2(.5f,.5f),n);
        }
        void SpawnElectricSpark(Vector2 pos,float angleDeg,float scale=.55f,Color? tint=null)
        {
            if(!boltSprite)return;
            var b=Art("Energy lightning",boltSprite,pos,scale,14);
            b.transform.rotation=Quaternion.Euler(0,0,angleDeg);
            b.flipY=Random.value>.5f;
            Color c=tint??new Color(.35f,.92f,1f,.95f);
            b.color=c;
            trails.Add(new Trail{sr=b,life=.085f,duration=.085f,opacity=c.a});
        }
        void SpawnThunderStrike(Vector2 hitPos)
        {
            // Clean tight electric impact burst (no sky-to-ground vertical pillar)
            SpawnElectricSpark(hitPos,28f,.95f);
            SpawnElectricSpark(hitPos,-32f,.90f);
            Burst(hitPos,1f,10,true);
        }
        void MakeRing()
        {
            const int n=128;ringTexture=new Texture2D(n,n,TextureFormat.RGBA32,false);var p=new Color[n*n];
            for(int y=0;y<n;y++)for(int x=0;x<n;x++)
            {
                float u=(x+.5f)/n*2-1,v=(y+.5f)/n*2-1;float r=Mathf.Sqrt(u*u+v*v);
                // Razor-thin hollow energy ring (completely transparent center so it never forms a white ball!)
                float sharp=Mathf.Exp(-Mathf.Pow((r-.82f)/.028f,2f));
                float halo=Mathf.Exp(-Mathf.Pow((r-.82f)/.075f,2f))*.32f;
                float a=Mathf.Clamp01(sharp+halo)*Mathf.Clamp01((1f-r)*8f);
                p[y*n+x]=new Color(1,1,1,a);
            }
            ringTexture.SetPixels(p);ringTexture.Apply();ringTexture.filterMode=FilterMode.Bilinear;
            ringSprite=Sprite.Create(ringTexture,new Rect(0,0,n,n),new Vector2(.5f,.5f),n);
        }
        void SpawnRing(Vector2 pos,float startScale,float endScale,float duration,Color color,int order=15,float spin=0f)
        {
            if(!ringSprite)return;
            var sr=GlowArt("Skill shockwave ring",ringSprite,pos,startScale,order);
            sr.color=color;
            rings.Add(new RingWave{sr=sr,startScale=startScale,endScale=endScale,life=duration,maxLife=duration,spin=spin});
        }
        void AddEdge(SpriteRenderer sr)
        {
            // Keep ONLY the razor-sharp white-cream center core — no blurry outer rim glow!
            if(slashFrames.TryGetValue(sr.sprite,out var frames))
            {
                var c=new GameObject("White blade edge");c.transform.SetParent(sr.transform,false);
                var core=c.AddComponent<SpriteRenderer>();core.sprite=frames.core[4];
                core.flipX=sr.flipX;core.sortingLayerID=sr.sortingLayerID;core.sortingOrder=sr.sortingOrder+1;
                core.sharedMaterial=combat.Material;core.color=new Color(1f,.97f,.92f,sr.color.a);
            }
        }
        void SetEdgeOpacity(SpriteRenderer sr,SpriteRenderer rim){}
        void FadeEdge(SpriteRenderer sr)
        {
            if(sr.transform.childCount>0){var core=sr.transform.GetChild(0).GetComponent<SpriteRenderer>();if(core){core.color=new Color(1f,.97f,.92f,Mathf.Clamp01(sr.color.a));core.flipX=sr.flipX;}}
        }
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
        // Angular 10-frame grow-and-chase ribbon slash system (inspired by 01-Cut / 02-Backhand / 03-Return / 04-Pierce, sharpened with crisp manga facets)
        struct RibbonSpec
        {
            public Vector2 p0, p1, p2;
            public float width, angularity;
            public bool twinCross;
            public Vector2 q0, q1, q2;
        }
        RibbonSpec GetRibbonSpec(int id)
        {
            switch(id)
            {
                // Sword (Knife) 4-hit combo: 01-Cut, 02-Backhand (U-curve), 03-Return (arch), 04-Pierce (straight thrust)
                case 0:  return new RibbonSpec{p0=new Vector2(-.76f,-.62f),p1=new Vector2(.08f,.14f),p2=new Vector2(.84f,.66f),width=.155f,angularity=.24f};
                case 1:  return new RibbonSpec{p0=new Vector2(-.86f,.22f),p1=new Vector2(.02f,-.42f),p2=new Vector2(.88f,.24f),width=.185f,angularity=.22f};
                case 2:  return new RibbonSpec{p0=new Vector2(-.88f,-.20f),p1=new Vector2(-.02f,.44f),p2=new Vector2(.86f,-.24f),width=.185f,angularity=.22f};
                case 3:  return new RibbonSpec{p0=new Vector2(-.88f,-.16f),p1=new Vector2(.04f,.04f),p2=new Vector2(.94f,.20f),width=.145f,angularity=.28f};
                // Sword Heavy (wide fierce angular cleave)
                case 4:  return new RibbonSpec{p0=new Vector2(-.82f,.72f),p1=new Vector2(.48f,.06f),p2=new Vector2(-.42f,-.78f),width=.23f,angularity=.26f};
                // Sword Skill (CRIMSON WHIRL — sharp wide angular cleave, layered into 3-slash cross in PoseEffect)
                case 5:  return new RibbonSpec{p0=new Vector2(-.92f,-.26f),p1=new Vector2(.02f,.32f),p2=new Vector2(.92f,-.24f),width=.18f,angularity=.28f};
                // Axe: wider, heavier angular cleaves
                case 10: return new RibbonSpec{p0=new Vector2(-.78f,.74f),p1=new Vector2(.52f,.10f),p2=new Vector2(-.32f,-.80f),width=.25f,angularity=.28f};
                case 11: return new RibbonSpec{p0=new Vector2(-.90f,.26f),p1=new Vector2(.02f,-.44f),p2=new Vector2(.90f,.26f),width=.23f,angularity=.26f};
                case 12: return new RibbonSpec{p0=new Vector2(-.82f,-.70f),p1=new Vector2(.54f,-.04f),p2=new Vector2(-.28f,.78f),width=.25f,angularity=.28f};
                case 13: return new RibbonSpec{p0=new Vector2(-.84f,.76f),p1=new Vector2(.62f,.02f),p2=new Vector2(-.36f,-.82f),width=.27f,angularity=.30f};
                case 14: return new RibbonSpec{p0=new Vector2(-.65f,.86f),p1=new Vector2(.62f,.18f),p2=new Vector2(.42f,-.82f),width=.26f,angularity=.30f};
                case 15: return new RibbonSpec{p0=new Vector2(-.32f,.84f),p1=new Vector2(.58f,.0f),p2=new Vector2(-.32f,-.84f),width=.22f,angularity=.30f};
                // Scythe: sleek sweeping angular violet-crimson reaper arcs
                case 20: return new RibbonSpec{p0=new Vector2(-.92f,.34f),p1=new Vector2(.08f,-.46f),p2=new Vector2(.92f,.22f),width=.18f,angularity=.28f};
                case 21: return new RibbonSpec{p0=new Vector2(-.90f,-.58f),p1=new Vector2(.28f,.40f),p2=new Vector2(.90f,.52f),width=.18f,angularity=.28f};
                case 22: return new RibbonSpec{p0=new Vector2(-.82f,.76f),p1=new Vector2(.56f,.08f),p2=new Vector2(-.34f,-.80f),width=.20f,angularity=.30f};
                case 23: return new RibbonSpec{p0=new Vector2(-.92f,-.24f),p1=new Vector2(.0f,.48f),p2=new Vector2(.92f,-.28f),width=.19f,angularity=.28f};
                case 24: return new RibbonSpec{p0=new Vector2(-.92f,-.24f),p1=new Vector2(.08f,.10f),p2=new Vector2(.94f,.30f),width=.19f,angularity=.32f};
                case 25: return new RibbonSpec{p0=new Vector2(-.88f,.68f),p1=new Vector2(.62f,.08f),p2=new Vector2(-.42f,-.80f),width=.22f,angularity=.32f};
                default: return new RibbonSpec{p0=new Vector2(-.94f,-.30f),p1=new Vector2(.0f,.38f),p2=new Vector2(.94f,-.28f),width=.20f,angularity=.32f};
            }
        }
        static Vector2 EvalAngularCurve(Vector2 a,Vector2 b,Vector2 c,float t,float angularity)
        {
            // Blend quadratic Bezier with a sharp piecewise-linear V-corner for crisp, angular manga blade edges!
            float inv=1f-t;
            Vector2 bez=inv*inv*a+2f*inv*t*b+t*t*c;
            Vector2 lin=t<.5f?Vector2.Lerp(a,b,t*2f):Vector2.Lerp(b,c,(t-.5f)*2f);
            return Vector2.Lerp(bez,lin,angularity);
        }
        static void SamplePrecomputedRibbon(Vector2[] pts,int steps,float width,int n,float[] bodyBuf,float[] coreBuf)
        {
            float minX=99f,minY=99f,maxX=-99f,maxY=-99f;
            for(int i=0;i<=steps;i++)
            {
                if(pts[i].x<minX)minX=pts[i].x;if(pts[i].x>maxX)maxX=pts[i].x;
                if(pts[i].y<minY)minY=pts[i].y;if(pts[i].y>maxY)maxY=pts[i].y;
            }
            float pad=width*1.25f+.03f;
            int x0=Mathf.Max(0,Mathf.FloorToInt(((minX-pad)+1f)*.5f*n));
            int x1=Mathf.Min(n-1,Mathf.CeilToInt(((maxX+pad)+1f)*.5f*n));
            int y0=Mathf.Max(0,Mathf.FloorToInt(((minY-pad)+1f)*.5f*n));
            int y1=Mathf.Min(n-1,Mathf.CeilToInt(((maxY+pad)+1f)*.5f*n));
            float invN=2f/n;
            for(int y=y0;y<=y1;y++)
            {
                float py=(y+.5f)*invN-1f;
                int row=y*n;
                for(int x=x0;x<=x1;x++)
                {
                    float px=(x+.5f)*invN-1f;
                    float bestSq=99f,bestU=0f;
                    for(int s=0;s<steps;s++)
                    {
                        float ax=pts[s].x,ay=pts[s].y;
                        float dx=pts[s+1].x-ax,dy=pts[s+1].y-ay;
                        float sq=dx*dx+dy*dy;
                        float f=sq>1e-6f?Mathf.Clamp01(((px-ax)*dx+(py-ay)*dy)/sq):0f;
                        float ex=px-(ax+dx*f),ey=py-(ay+dy*f);
                        float dSq=ex*ex+ey*ey;
                        if(dSq<bestSq){bestSq=dSq;bestU=(s+f)/steps;}
                    }
                    float bestDist=Mathf.Sqrt(bestSq);
                    float tri=bestU<.55f?bestU/.55f:(1f-bestU)/.45f;
                    float profile=Mathf.Pow(Mathf.Clamp01(tri),.78f);
                    float sinFacet=Mathf.Sin(bestU*16f);
                    float facet=1f+.12f*Mathf.Sign(sinFacet)*Mathf.Sqrt(Mathf.Abs(sinFacet));
                    float halfW=width*profile*facet;
                    if(halfW<.003f||bestDist>halfW+.02f)continue;
                    int at=row+x;
                    float bMask=Mathf.Clamp01((halfW-bestDist)/.014f);
                    float bandRatio=bestDist/halfW;
                    if(bandRatio>.52f&&bandRatio<.66f)bMask*=.82f;
                    if(bMask>bodyBuf[at])bodyBuf[at]=bMask;
                    float coreW=halfW*.36f;
                    float cMask=Mathf.Clamp01((coreW-bestDist)/.011f)*Mathf.Clamp01(tri*1.4f);
                    if(cMask>coreBuf[at])coreBuf[at]=cMask;
                }
            }
        }
        static Sprite[] BuildFrameAtlas(int n,int count,float[][] layers)
        {
            var pixels=new Color32[n*n*count];
            for(int frame=0;frame<count;frame++)
            {
                var buf=layers[frame];
                for(int i=0;i<n*n;i++)
                    pixels[frame*n*n+i]=new Color32(255,255,255,(byte)Mathf.RoundToInt(255f*Mathf.Clamp01(buf[i])));
            }
            var tex=new Texture2D(n,n*count,TextureFormat.RGBA32,false);tex.SetPixels32(pixels);tex.Apply(false,true);
            tex.filterMode=FilterMode.Bilinear;tex.wrapMode=TextureWrapMode.Clamp;
            var frames=new Sprite[count];for(int i=0;i<count;i++)frames[i]=Sprite.Create(tex,new Rect(0,i*n,n,n),new Vector2(.5f,.5f),n,0,SpriteMeshType.FullRect);return frames;
        }
        Sprite AttackShape(int id)
        {
            if(attackShapes.TryGetValue(id,out var cached)&&cached)return cached;
            const int n=112,count=10,steps=14;
            var bodyLayers=new float[count][];var coreLayers=new float[count][];
            var spec=GetRibbonSpec(id);
            var pts=new Vector2[steps+1];
            for(int f=0;f<count;f++)
            {
                bodyLayers[f]=new float[n*n];coreLayers[f]=new float[n*n];
                float tailT=f<5?0f:(f-4)/5.4f;
                float headT=f<5?(f+1)/5f:1f;
                float span=Mathf.Max(.04f,headT-tailT);
                float wScale=f<5?Mathf.Lerp(.55f,1.05f,(f+1)/5f):Mathf.Lerp(1.0f,.42f,(f-4)/5f);
                for(int s=0;s<=steps;s++)pts[s]=EvalAngularCurve(spec.p0,spec.p1,spec.p2,tailT+span*(s/(float)steps),spec.angularity);
                SamplePrecomputedRibbon(pts,steps,spec.width*wScale,n,bodyLayers[f],coreLayers[f]);
                if(spec.twinCross)
                {
                    for(int s=0;s<=steps;s++)pts[s]=EvalAngularCurve(spec.q0,spec.q1,spec.q2,tailT+span*(s/(float)steps),spec.angularity);
                    SamplePrecomputedRibbon(pts,steps,spec.width*wScale*.92f,n,bodyLayers[f],coreLayers[f]);
                }
            }
            var frames=new SlashFrames{body=BuildFrameAtlas(n,count,bodyLayers),core=BuildFrameAtlas(n,count,coreLayers)};
            frames.resolution=n;
            frames.firstVisible=new byte[n*n];
            var peak=bodyLayers[4];
            for(int i=0;i<peak.Length;i++)frames.firstVisible[i]=peak[i]>.14f?(byte)0:byte.MaxValue;
            var sprite=frames.body[4];attackShapes[id]=sprite;slashFrames[sprite]=frames;return sprite;
        }
        void SetReveal(SpriteRenderer sr,Sprite source,float phase)
        {
            if(!source||!slashFrames.TryGetValue(source,out var f))return;
            int index=Mathf.Clamp(Mathf.FloorToInt(phase*f.body.Length),0,f.body.Length-1);
            sr.sprite=f.body[index];
            if(sr.transform.childCount>0){var c=sr.transform.GetChild(0).GetComponent<SpriteRenderer>();if(c)c.sprite=f.core[index];}
        }
        void PoseEffect(int id,Vector2 origin,float facing,float size,float duration,Color tint,float angle=0f)
        {
            var sprite=AttackShape(id);var sr=Art("Pose-specific slash "+id,sprite,origin,size*1.32f,12);sr.flipX=facing<0;sr.color=new Color(tint.r,tint.g,tint.b,1f);if(angle!=0f)sr.transform.rotation=Quaternion.Euler(0,0,angle);AddEdge(sr);
            swingArt=sr;swingSource=sprite;swingFrames=slashFrames[sprite];
            SetReveal(sr,sprite,0f);FadeEdge(sr);
            duration=Mathf.Max(.26f,duration+.05f);
            trails.Add(new Trail{sr=sr,life=duration,duration=duration,source=sprite,opacity=1f,spin=0f});
        }
        void SpawnCrossBurst(int id,Vector2 origin,float facing,float size,float duration,Color tint,params float[] angles)
        {
            for(int i=0;i<angles.Length;i++)
            {
                var sprite=AttackShape(id);
                var sr=Art("Cross slash "+i,sprite,origin,size*(i==0?1.32f:1.18f),12+i);
                sr.flipX=(facing<0)^(i%2==1);
                sr.color=new Color(tint.r,tint.g,tint.b,1f);
                sr.transform.rotation=Quaternion.Euler(0,0,angles[i]);
                AddEdge(sr);
                SetReveal(sr,sprite,0f);FadeEdge(sr);
                if(i==0){swingArt=sr;swingSource=sprite;swingFrames=slashFrames[sprite];}
                trails.Add(new Trail{sr=sr,life=duration+i*.03f,duration=duration+i*.03f,source=sprite,opacity=1f,spin=0f});
            }
        }
        void SpawnRadialSlashRing(Vector2 center,float facing,float ringRadius,float slashSize,int count,float angleOffsetDeg,float duration,Color primary,Color accent)
        {
            for(int i=0;i<count;i++)
            {
                float deg=angleOffsetDeg+(360f/count)*i;
                float rad=deg*Mathf.Deg2Rad;
                Vector2 pos=center+new Vector2(Mathf.Cos(rad)*ringRadius*1.08f,Mathf.Sin(rad)*ringRadius*.75f);
                int id=20+(i%5);
                var sprite=AttackShape(id);
                var sr=Art("Requiem radial slash "+i,sprite,pos,slashSize,12+(i%3));
                sr.flipX=(facing<0)^(i%2==1);
                Color c=i%2==0?primary:accent;
                sr.color=new Color(c.r,c.g,c.b,1f);
                sr.transform.rotation=Quaternion.Euler(0,0,deg+72f+(i%2==0?14f:-14f));
                AddEdge(sr);
                SetReveal(sr,sprite,0f);FadeEdge(sr);
                float life=duration+(i%3)*.025f;
                trails.Add(new Trail{sr=sr,life=life,duration=life,source=sprite,opacity=1f,spin=0f});
            }
        }
        void Echo(Sprite sprite,Vector2 position,float size,float angle,bool flip,float duration)
        {
            var r=GlowArt("Crimson attack trail",sprite,position,size,10);
            r.flipX=flip;r.transform.rotation=Quaternion.Euler(0,0,angle);
            var tint=WeaponTint();tint.a=.72f;r.color=tint;AddEdge(r);
            trails.Add(new Trail{sr=r,life=duration,duration=duration,opacity=.72f});
        }
        SpriteRenderer GlowArt(string name,Sprite sprite,Vector2 pos,float size,int order)
        {
            var r=Art(name,sprite,pos,size,order);
            if(GlowMat)r.sharedMaterial=GlowMat;
            return r;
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
        EclipseEnemy AddEnemy(float x,float floor,float left,float right,int variant=0,string spawnId=null)
        {
            string id=spawnId??SpawnId(x,floor,variant);if(run&&run.EnemyCleared(id))return null;
            string enemyName=variant>=18&&variant<=22?EclipseEnemyArt.CustomNames[variant-18]
                :variant>=8&&variant<=17?EclipseCreatureArt.Names[variant-8]
                :variant==2?"The Eclipse Warden":variant==1?"Shrine hunter":variant==3?"Crimson Raven":variant==4?"Void Acolyte":variant==5?"Ash Charger":variant==6?"Shielded Guard":variant==7?"Grave Hopper":"Masked forest spirit";
            var g=new GameObject(enemyName);g.transform.SetParent(transform,false);
            float lift=variant==2||variant==18?.72f:variant==3?2.5f:variant==12?1.9f:variant==20?1.75f:variant==10||variant==17?1.1f:.42f;
            g.transform.position=new Vector3(x,floor+lift,0);
            var e=g.AddComponent<EclipseEnemy>();e.Setup(combat,left,right,variant,id);enemies.Add(e);return e;
        }
        internal bool SummonCreature(Vector2 origin,float left,float right,string keeperId,int summonIndex)
        {
            if(enemies.FindAll(e=>e&&e.Alive).Count>=18)return false;
            for(int side=-1;side<=1;side+=2)
            {
                float x=origin.x+side*1.2f;if(x<left||x>right)continue;
                var floor=Physics2D.Raycast(new Vector2(x,origin.y+.4f),Vector2.down,2f,1<<0);
                if(!floor||Physics2D.OverlapBox(floor.point+Vector2.up*.47f,new Vector2(.88f,.72f),0,(1<<0)|(1<<2)))continue;
                if(Vector2.Distance(floor.point,combat.transform.position)<1.1f)continue;
                string id=keeperId+":minion:"+summonIndex;
                if(!AddEnemy(x,floor.point.y,left,right,0,id))return false;
                if(run)run.RecordEnemyProgress(keeperId+":summoned:"+summonIndex);
                return true;
            }
            return false;
        }
        void LoadCrow()
        {
            var asset=Resources.Load<TextAsset>("Eclipse/CrowFlight");if(!asset)return;
            crowSheet=new Texture2D(2,2,TextureFormat.RGBA32,false);
            if(!ImageConversion.LoadImage(crowSheet,asset.bytes,false))return;
            int w=crowSheet.width/3,h=crowSheet.height/2;crowFrames=new Sprite[6];
            for(int i=0;i<6;i++)crowFrames[i]=Sprite.Create(crowSheet,new Rect(i%3*w,(1-i/3)*h,w,h),new Vector2(.5f,.5f),w);
        }
        public Sprite CrowFrame(int i)=>crowFrames!=null?crowFrames[i]:combat.EnemyIdle;
        public void FireEnemyOrb(Vector2 origin,Vector2 aim)
        {
            if(aim.sqrMagnitude<.01f)return;
            Vector2 dir=aim.normalized;SpawnHostile(origin+dir*.5f,dir*5.8f,false);
        }
        public void FireEnemySpread(Vector2 origin,Vector2 aim,int count,float spreadDeg,Color tint,float speed=5.6f)
        {
            if(aim.sqrMagnitude<.01f)aim=Vector2.right;
            float baseAngle=Mathf.Atan2(aim.y,aim.x)*Mathf.Rad2Deg;
            int n=Mathf.Max(1,count);
            for(int i=0;i<n;i++)
            {
                float offset=n==1?0f:Mathf.Lerp(-spreadDeg*.5f,spreadDeg*.5f,(float)i/(n-1));
                float rad=(baseAngle+offset)*Mathf.Deg2Rad;
                Vector2 dir=new Vector2(Mathf.Cos(rad),Mathf.Sin(rad));
                SpawnHostile(origin+dir*.5f,dir*speed,false,tint);
            }
        }
        public void FireEnemyWave(Vector2 origin,float dir,Color tint,float speed=8.6f)
        {
            SpawnHostile(origin+new Vector2(dir*.65f,.32f),Vector2.right*dir*speed,true,tint);
        }
        public void EnemySlash(Vector2 pos,float facing,int shapeId,float size,Color tint,float angle=0f,float duration=.22f)
        {
            var sprite=AttackShape(shapeId);
            var sr=Art("Enemy slash "+shapeId,sprite,pos,size,13);
            sr.flipX=facing<0;
            sr.color=new Color(tint.r,tint.g,tint.b,1f);
            if(angle!=0f)sr.transform.rotation=Quaternion.Euler(0,0,angle);
            AddEdge(sr);
            SetReveal(sr,sprite,0f);FadeEdge(sr);
            trails.Add(new Trail{sr=sr,life=duration,duration=duration,source=sprite,opacity=1f,spin=0f});
        }
        public void EnemyTelegraphGlint(Vector2 pos,Color tint,float scale=1.15f)
        {
            var art=GetComponent<EclipseEnemyArt>();if(!art)art=gameObject.AddComponent<EclipseEnemyArt>();
            var sr=GlowArt("Enemy telegraph glint",art.GlintSprite,pos,scale,16);
            sr.color=new Color(tint.r,tint.g,tint.b,1f);
            trails.Add(new Trail{sr=sr,life=.20f,duration=.20f,opacity=1f,spin=120f});
        }
        public void EnemyCastRing(Vector2 pos,Color tint,float endScale=2.4f,float duration=.32f)
        {
            SpawnRing(pos,.30f,endScale,duration,tint,14,90f);
        }
        public void EnemyAfterimage(SpriteRenderer source,Color tint,float duration=.18f)
        {
            if(!source||!source.sprite)return;
            var sr=Art("Enemy echo",source.sprite,source.transform.position,1f,6);
            sr.transform.rotation=source.transform.rotation;
            sr.transform.localScale=source.transform.lossyScale;
            sr.flipX=source.flipX;
            sr.color=new Color(tint.r,tint.g,tint.b,.48f);
            trails.Add(new Trail{sr=sr,life=duration,duration=duration,opacity=.48f,spin=0f});
        }
        public void EnemyDeathBurst(Vector2 pos,Color tint,bool boss=false)
        {
            Burst(pos,1f,boss?34:16,true);
            SpawnRing(pos,.35f,boss?5.2f:2.1f,boss?.46f:.28f,tint,15,65f);
        }
        public void WaterSplash(Vector2 pos)
        {
            Burst(pos,0f,18,false);
            SpawnRing(pos,.35f,2.4f,.32f,new Color(.45f,.92f,1f),14,0f);
        }
        void SpawnHostile(Vector2 p,Vector2 velocity,bool shock,Color? customTint=null)
        {
            var sr=Art(shock?"Warden shockwave":"Void orb",shock?AttackShape(14):pickupGlow,p,shock?1.15f:.65f,17);
            sr.color=customTint??(shock?new Color(1,.22f,.35f):new Color(.82f,.36f,1f));
            sr.flipX=velocity.x<0;
            if(!shock){var core=new GameObject("Orb core");core.transform.SetParent(sr.transform,false);core.transform.localScale=new Vector3(.45f,.45f,1);var r=core.AddComponent<SpriteRenderer>();r.sprite=pickupGlow;r.color=new Color(1,.87f,1);r.sortingOrder=18;if(combat.Material)r.sharedMaterial=combat.Material;}
            projectiles.Add(new Projectile{sr=sr,velocity=velocity,radius=shock?.19f:.22f,life=shock?.72f:2.0f,hostile=true,arrow=true});
        }
        public void WardenImpact(Vector2 ground,bool finalBoss=false)
        {
            Vector2 d=(Vector2)combat.transform.position-ground;
            if(Mathf.Abs(d.x)<1.85f&&d.y<1.65f&&d.y>=0&&!Physics2D.Linecast(ground+Vector2.up*.3f,combat.transform.position,1<<0))combat.Damage(d.x>=0?1:-1,boss,2);
            Color c=finalBoss?new Color(.76f,.22f,1f):new Color(1f,.22f,.35f);
            Burst(ground+Vector2.up*.3f,1,24,false);
            SpawnRing(ground+Vector2.up*.35f,.4f,3.6f,.34f,c,14,0f);
            SpawnHostile(ground+new Vector2(.7f,.3f),Vector2.right*(finalBoss?9.2f:8f),true,c);
            SpawnHostile(ground+new Vector2(-.7f,.3f),Vector2.left*(finalBoss?9.2f:8f),true,c);
        }
        readonly HashSet<EclipseEnemy> swingHits=new HashSet<EclipseEnemy>();
        SpriteRenderer swingArt;
        SlashFrames swingFrames;
        Vector2 swordOffset;
        bool horizontalSword;
        Vector2 SwordSlashCenter(Vector2 origin,float facing,EclipseAttackKind kind,int combo)
        {
            if(!character)return origin+swordOffset;
            Vector2 grip=character.SwordGrip(kind,combo,facing);
            // The horizontal blade sweeps across the enemy body, below the raised wrist.
            if(horizontalSword)return new Vector2(grip.x+facing*.38f*EclipsePlayer.HeroScale,origin.y-.28f*EclipsePlayer.HeroScale);
            return grip+swordOffset;
        }
        void LateUpdate()
        {
            if(!swingArt||!combat.Attacking||combat.PoseFrame!=2)return;
            if(combat.ActiveWeapon==EclipseWeapon.Knife&&character)
                swingArt.transform.position=SwordSlashCenter(combat.transform.position,combat.AttackFacing,combat.AttackKind,combat.ComboStep);
            else if(combat.ActiveWeapon==EclipseWeapon.Axe||combat.ActiveWeapon==EclipseWeapon.Scythe)
                swingArt.transform.position=(Vector2)combat.transform.position+swordOffset;
        }
        bool groundImpact;
        bool pogoTriggered;
        bool wasBinding;
        SpriteRenderer chargeGlow, shieldAura, bindAura;
        EclipseSpriteCharacter character;
        public void CharacterSignature(bool lily)
        {
            Vector2 origin=combat.transform.position;
            Color tint=lily?new Color(1f,.78f,.20f,1f):new Color(1f,.08f,.20f,1f);
            float facing=cachedPlayer?cachedPlayer.Facing:1f;
            // Dramatic 4-angle crisp angular starburst (zero goofy white bullseye rings!)
            SpawnCrossBurst(lily?5:26,origin,facing,lily?4.6f:5.8f,.38f,tint,0f,48f,-48f,90f);
            Burst(origin,facing,18,true);
            foreach(var enemy in enemies)
            {
                if(!enemy||!enemy.Targetable)continue;
                Vector2 delta=(Vector2)enemy.transform.position-origin;
                var box=enemy.BodyCollider;
                if(!box||((Vector2)box.ClosestPoint(origin)-origin).sqrMagnitude>(lily?9f:16f)||!ClearStrike(origin,enemy))continue;
                if(enemy.Hit(delta.x>=0?1:-1,lily?2:4,lily?2:3))
                    Burst(enemy.transform.position,delta.x>=0?1:-1,16,true,enemy);
            }
        }
        public void BeginSwing()
        {
            swingHits.Clear();
            swingArt=null;
            groundImpact=false;
            pogoTriggered=false;
        }
        void GroundBurst(Vector2 origin,float reach)
        {
            if(groundImpact)return;
            var floor=Physics2D.Raycast(origin,Vector2.down,reach,1<<0);
            if(!floor.collider)return;
            groundImpact=true;
            for(int i=0;i<12;i++)
            {
                bool chip=i%3==0;
                var sr=Art(chip?"Stone chip":"Impact dust",chip?combat.Square:pickupGlow,floor.point,chip?.09f:.48f,13);
                sr.color=chip?new Color(.52f,.44f,.48f):new Color(.71f,.61f,.62f);
                float life=.24f+i%4*.035f;
                sparks.Add(new Spark{sr=sr,velocity=floor.normal*(1.1f+i%4*.55f)+Vector2.right*((i-5.5f)*.46f),life=life,maxLife=life});
            }
        }
        public void ArmorImpact(Vector2 point,float direction)
        {
            for(int i=0;i<8;i++)
            {
                float angle=(i-3.5f)*.23f;
                Vector2 velocity=new Vector2(-direction*Mathf.Cos(angle),Mathf.Sin(angle))*(4f+i%3);
                var ray=GlowArt("Armor spark",combat.Square,point,.1f,19);
                ray.transform.localScale=new Vector3(.18f+i%3*.09f,.026f,1);
                ray.transform.right=velocity.normalized;
                ray.color=new Color(1,.78f+.03f*(i%4),.36f);
                float life=.12f+.017f*(i%4);
                sparks.Add(new Spark{sr=ray,velocity=velocity,life=life,maxLife=life});
            }
        }
        void SampleSlash(Vector2 center)
        {
            if(swingArt)swingArt.transform.position=center;
        }
        Sprite swingSource;
        // Contact uses both bodies, not sprite pixels. It is intentionally independent of facing:
        // overlapping enemies can be on either side of a player during a dash or turn.
        bool CloseContact(EclipseEnemy enemy,float padding=.18f)
        {
            var playerBox=cachedPlayerBox;
            var target=enemy.BodyCollider;
            if(!playerBox||!target||!enemy.Targetable)return false;
            Bounds body=playerBox.bounds;
            body.Expand(new Vector3(padding*2,padding*2,0));
            return body.Intersects(target.bounds);
        }
        bool ClearStrike(Vector2 origin,EclipseEnemy enemy)
        {
            var box=enemy.BodyCollider;if(!box||!enemy.Targetable)return false;
            Bounds b=box.bounds;
            Vector2 nearest=box.ClosestPoint(origin);
            return !Physics2D.Linecast(origin,nearest,1<<0)
                ||!Physics2D.Linecast(origin,b.center,1<<0)
                ||!Physics2D.Linecast(origin,new Vector2(b.center.x,b.max.y-.05f),1<<0);
        }
        static bool InFan(Vector2 point,Vector2 origin,Vector2 axis,float radius,float cosine)
        {
            Vector2 d=point-origin;float sq=d.sqrMagnitude;
            return sq<=radius*radius&&(sq<.000001f||Vector2.Dot(d,axis)>=Mathf.Sqrt(sq)*cosine);
        }
        // Test the solid swept sector against an enemy's whole collider, including its edges.
        // Boundary rays cover a long thin collider crossing the sector without a corner inside.
        static bool FanTouches(Bounds bounds,Vector2 origin,Vector2 axis,float radius,float halfAngle)
        {
            if(halfAngle>=180f)return ((Vector2)bounds.ClosestPoint(origin)-origin).sqrMagnitude<=radius*radius;
            float cosine=Mathf.Cos(halfAngle*Mathf.Deg2Rad);
            Vector2 nearest=bounds.ClosestPoint(origin);
            if(InFan(nearest,origin,axis,radius,cosine))return true;
            Vector2 lo=bounds.min,hi=bounds.max;
            if(InFan(lo,origin,axis,radius,cosine)||InFan(hi,origin,axis,radius,cosine)
                ||InFan(new Vector2(lo.x,hi.y),origin,axis,radius,cosine)
                ||InFan(new Vector2(hi.x,lo.y),origin,axis,radius,cosine))return true;
            for(int i=-1;i<=1;i++)
            {
                Vector2 ray=Quaternion.Euler(0,0,i*halfAngle)*axis;
                if(bounds.IntersectRay(new Ray(origin,ray),out float distance)&&distance<=radius)return true;
            }
            return false;
        }
        bool TouchesSlash(EclipseEnemy enemy,float facing,int dirY,float radius,float halfAngle,float padding=.12f,bool diagonalDive=false)
        {
            var box=enemy.BodyCollider;if(!box||!enemy.Targetable)return false;
            Vector2 origin=cachedPlayerBox.bounds.center;
            if(CloseContact(enemy))return ClearStrike(origin,enemy);
            if(!ClearStrike(origin,enemy))return false;
            Bounds bounds=box.bounds;bounds.Expand(new Vector3(padding*2,padding*2,0));
            Vector2 axis=diagonalDive?new Vector2(facing,-1f).normalized:dirY==0?Vector2.right*facing:Vector2.up*dirY;
            if(FanTouches(bounds,origin,axis,radius,halfAngle))return true;
            // Include the completed authored slash outline as well as its solid interior.
            // Collision does not depend on the decorative reveal/fade frames.
            if(!swingArt||swingFrames==null)return false;
            Vector2 lo=bounds.min,hi=bounds.max;
            Vector2 a=swingArt.transform.InverseTransformPoint(lo);
            Vector2 b=swingArt.transform.InverseTransformPoint(hi);
            Vector2 c=swingArt.transform.InverseTransformPoint(new Vector2(lo.x,hi.y));
            Vector2 d=swingArt.transform.InverseTransformPoint(new Vector2(hi.x,lo.y));
            if(swingArt.flipX){a.x=-a.x;b.x=-b.x;c.x=-c.x;d.x=-d.x;}
            int n=swingFrames.resolution;
            Vector2 lower=(Vector2.Min(Vector2.Min(a,b),Vector2.Min(c,d))+Vector2.one*.5f)*n;
            Vector2 upper=(Vector2.Max(Vector2.Max(a,b),Vector2.Max(c,d))+Vector2.one*.5f)*n;
            for(int y=Mathf.Max(0,Mathf.FloorToInt(lower.y));y<Mathf.Min(n,Mathf.CeilToInt(upper.y));y++)
                for(int x=Mathf.Max(0,Mathf.FloorToInt(lower.x));x<Mathf.Min(n,Mathf.CeilToInt(upper.x));x++)
                    if(swingFrames.firstVisible[y*n+x]!=byte.MaxValue)return true;
            return false;
        }
        // Ranged releases can start inside or in front of a touching enemy's collider.
        // Resolve that close contact before creating the projectile, then exclude the victim
        // from the same volley so it cannot take duplicate damage from the spawn point.
        HashSet<EclipseEnemy> ResolvePointBlank(Vector2 muzzle,float facing,int damage)
        {
            var victims=new HashSet<EclipseEnemy>();
            Vector2 origin=combat.GetComponent<CapsuleCollider2D>().bounds.center;
            EclipseEnemy closest=null;float best=float.PositiveInfinity;
            foreach(var enemy in enemies)
            {
                if(!enemy||!enemy.Targetable||!CloseContact(enemy,.24f)||!ClearStrike(origin,enemy))continue;
                var box=enemy.GetComponent<BoxCollider2D>();
                float sq=(box.ClosestPoint(muzzle)-muzzle).sqrMagnitude;
                if(sq<best){best=sq;closest=enemy;}
            }
            if(closest)
            {
                victims.Add(closest);
                float away=closest.transform.position.x>=origin.x?1:-1;
                if(closest.Hit(away,damage)){Burst(closest.transform.position,facing,12,true,closest);combat.GainEnergy(8);}
            }
            return victims;
        }
        void SetVolley(int start,HashSet<EclipseEnemy> victims,bool shared)
        {
            for(int i=start;i<projectiles.Count;i++)projectiles[i].volley=shared?victims:new HashSet<EclipseEnemy>(victims);
        }
        void ResolveEnvironmentPogoAndDeflect(Vector2 origin,Vector2 slashPos,float direction,int dirY,float reach,bool spin)
        {
            var player=combat.GetComponent<EclipsePlayer>();
            // Deflect / pogo off hostile projectiles within the melee arc.
            for(int i=projectiles.Count-1;i>=0;i--)
            {
                var proj=projectiles[i];
                if(!proj.hostile||!proj.sr)continue;
                Vector2 pos=proj.sr.transform.position;
                float dist=Vector2.Distance(slashPos,pos);
                float originDist=Vector2.Distance(origin,pos);
                if(dist>reach*.92f+proj.radius&&originDist>reach+proj.radius)continue;
                if(Physics2D.Linecast(origin,pos,1<<0))continue;
                ArmorImpact(pos,-direction);
                combat.EnemyHitSound();
                combat.Impact(.35f);
                Destroy(proj.sr.gameObject);
                projectiles.RemoveAt(i);
                if(dirY==-1&&!spin&&!pogoTriggered&&player)
                {
                    pogoTriggered=true;
                    player.PogoBounce();
                }
            }
            // Pogo off hanging Sanctuary Bells
            if(!spin&&!pogoTriggered&&player&&level!=null&&level.SlashHitsPogoBell(slashPos,reach*.95f,out Vector2 bellHit))
            {
                if(dirY==-1||!player.Grounded){pogoTriggered=true;player.PogoBounce();PrototypeRoom.SpawnPopup(bellHit+Vector2.up*.55f,"POGO!",new Color(1f,.86f,.46f));}
                ArmorImpact(bellHit,-direction);
                EclipseAudio.PlayBell();
                combat.Impact(.35f);
            }
            // Smash breakable Silk Urns & Crystal Nodes for Eclipse Energy
            if(level!=null&&level.SlashHitsBreakable(slashPos,reach*.95f,out Vector2 breakHit,out int reward))
            {
                Burst(breakHit,direction,12,true);
                combat.GainEnergy(reward);
                EclipseAudio.PlayShatter();
                PrototypeRoom.SpawnPopup(breakHit+Vector2.up*.45f,"+"+reward+" ENERGY",new Color(.68f,.95f,1f));
                combat.Impact(.25f);
            }
            // Pogo off thorns/spikes when slashing downward.
            if(dirY==-1&&!spin&&!pogoTriggered&&player&&level!=null&&level.SlashHitsThorn(slashPos,reach*.82f,out Vector2 thornHit))
            {
                pogoTriggered=true;
                player.PogoBounce();
                ArmorImpact(thornHit,-direction);
                EclipseAudio.PlayParry();
                combat.Impact(.35f);
            }
        }
        public void Melee(float direction,int damage=1,EclipseAttackKind kind=EclipseAttackKind.Normal,int combo=0,int dirY=0,bool first=true)
        {
            Vector2 origin=combat.transform.position;
            int style=kind==EclipseAttackKind.Heavy?4:kind==EclipseAttackKind.Skill?5:Mathf.Clamp(combo,0,3);
            float size=(kind==EclipseAttackKind.Skill?5f:kind==EclipseAttackKind.Heavy?3.9f:combo==3?4.5f:3.3f)*EclipsePlayer.HeroScale;
            bool spin=kind==EclipseAttackKind.Skill;
            bool diagonalDive=!spin&&kind==EclipseAttackKind.Normal&&dirY==-1;
            Vector2 slashPos=spin?origin:dirY==1?origin+Vector2.up*.85f:diagonalDive?origin+new Vector2(direction*.55f,-.68f):dirY==-1?origin+new Vector2(direction*.22f,-.82f):origin+Vector2.right*direction*.75f;
            float angle=spin?0f:dirY==1?90f*direction:diagonalDive?-45f*direction:dirY==-1?-90f*direction:0f;
            if(!character)character=combat.GetComponent<EclipseSpriteCharacter>();
            swordOffset=(slashPos-origin)*EclipsePlayer.HeroScale;
            horizontalSword=kind==EclipseAttackKind.Normal&&dirY==0&&(combo==1||combo==2);
            slashPos=SwordSlashCenter(origin,direction,kind,combo);
            if(dirY<0)GroundBurst(origin,size*.55f);
            if(first)
            {
                if(spin)SpawnCrossBurst(style,slashPos,direction,size,.32f,WeaponTint(),0f,52f,-52f);
                else PoseEffect(style,slashPos,direction,size,.21f,WeaponTint(),angle);
            }
            if(first)Burst(slashPos,direction,kind==EclipseAttackKind.Normal?5:10,false);
            if(swingArt)swingArt.transform.position=slashPos;
            SampleSlash(slashPos);
            float reach=(spin?2.7f:kind==EclipseAttackKind.Heavy?2.85f:combo==3?3.25f:2.35f)*EclipsePlayer.HeroScale;
            bool hitAny=false;
            foreach(var enemy in enemies)
            {
                if(!enemy||!enemy.Targetable||swingHits.Contains(enemy))continue;
                Vector2 delta=(Vector2)enemy.transform.position-origin;
                float half=spin?180f:combo==3&&kind==EclipseAttackKind.Normal?55f:82f;
                if(!TouchesSlash(enemy,direction,dirY,reach,half,.12f,diagonalDive))continue;
                if(swingHits.Add(enemy)&&enemy.Hit(delta.x>=0?1:-1,spin?2:damage))
                {
                    Burst(enemy.transform.position,direction,damage>1?16:10,true,enemy);
                    combat.GainEnergy(damage>1?7:5);
                    hitAny=true;
                }
            }
            if(hitAny)
            {
                var p=combat.GetComponent<EclipsePlayer>();
                if(p)
                {
                    if(dirY==-1&&!pogoTriggered){pogoTriggered=true;p.PogoBounce();}
                    else if(dirY==0&&!spin)p.ApplyAttackRecoil(-direction);
                }
            }
            ResolveEnvironmentPogoAndDeflect(origin,slashPos,direction,dirY,reach,spin);
        }
        public void SpecialAttack(EclipseWeapon weapon,float facing,EclipseAttackKind kind,int combo,float charge=0,int dirY=0,bool first=true)
        {
            Vector2 origin=combat.transform.position;
            bool skill=kind==EclipseAttackKind.Skill,heavy=kind==EclipseAttackKind.Heavy;
            if(weapon==EclipseWeapon.Bow)
            {
                var artwork=combat.GetComponent<EclipseSpriteCharacter>();
                Vector2 p=artwork?artwork.BowReleasePoint(kind,combo,facing):origin+new Vector2(facing*.55f,.48f);
                Vector2 aim=dirY!=0?new Vector2(facing*.45f,dirY).normalized:Vector2.right*facing;
                float nearest=14f;
                foreach(var enemy in enemies){if(!enemy||!enemy.Targetable)continue;Vector2 d=(Vector2)enemy.transform.position-p;if(dirY==0&&(d.x*facing<=0||Mathf.Abs(d.y)>3))continue;if(dirY!=0&&d.y*dirY<=0)continue;if(d.magnitude>=nearest||Physics2D.Linecast(p,p+d,1<<0))continue;nearest=d.magnitude;aim=d.normalized;}
                if(Physics2D.Linecast(origin,p,1<<0))p=origin;
                int volleyStart=projectiles.Count;
                var contactVictims=ResolvePointBlank(p,facing,skill?1:heavy?2+Mathf.RoundToInt(charge*2):1);
                if(skill)
                {
                    Vector2 center=p+aim*Mathf.Min(nearest,4.8f);
                    // Staggered cinematic Arrow Rain: 21 visual arrows cascading over 0.72s + 7 guaranteed full-zone AoE hits!
                    rainVolleys.Add(new RainVolley{center=center,facing=facing,timer=0f,interval=.034f,hitTimer=.16f,totalDrops=21,spawned=0,realLeft=7});
                    SpawnElectricSpark(center+Vector2.up*4.2f,0f,1.6f);
                }
                else
                {
                    if(heavy)
                    {
                        float arrowSize=1.45f+charge*.45f;
                        SpawnStar(p,aim,2+Mathf.RoundToInt(charge*2),arrowSize,.32f,24f+charge*6f,true,false,true);
                        SpawnElectricSpark(p,Mathf.Atan2(aim.y,aim.x)*Mathf.Rad2Deg,1.15f);
                    }
                    else
                    {
                        SpawnStar(p,aim,1,.46f,.13f,18f,true);
                        if(combo==2)SpawnStar(p+Vector2.up*.18f,Quaternion.Euler(0,0,8*facing)*aim,1,.38f,.12f,17f,true);
                    }
                }
                SetVolley(volleyStart,contactVictims,false);
                Burst(p,facing,heavy?14:7,false);return;
            }
            bool scythe=weapon==EclipseWeapon.Scythe;
            // Remade Scythe: huge sweeping reach, wide 256° fan (360° on Skill), heavy damage, zero energy lock!
            float range=(scythe?(skill?6.4f:heavy?4.8f:4.1f):(skill?4.4f:heavy?3.35f:2.85f))*EclipsePlayer.HeroScale;
            int damage=scythe?(skill?4:heavy?6:combo==4?6:combo==3?4:3):(skill?3:heavy?3:combo==2?4:2);
            Color tint=scythe?new Color(.78f,.12f,1f,1f):new Color(1f,.42f,.05f,1f);
            Color crimsonAccent=new Color(1f,.10f,.34f,1f);
            int style=scythe?(skill?26:heavy?25:20+Mathf.Clamp(combo,0,4)):(skill?14:heavy?13:10+Mathf.Clamp(combo,0,2));
            float forwardDist=scythe?1.55f:1.25f;
            Vector2 slashPos=skill&&scythe?origin:dirY==1?origin+Vector2.up*1.15f:dirY==-1?origin+new Vector2(facing*.25f,-1.05f):origin+Vector2.right*facing*forwardDist;
            float angle=skill&&scythe?0f:dirY==1?90f*facing:dirY==-1?-90f*facing:0f;
            swordOffset=slashPos-origin;
            if(dirY<0||heavy||skill||(!scythe&&combo==2)||(scythe&&combo==4))GroundBurst(origin+Vector2.right*facing*.7f,range*.75f);
            if(first)
            {
                if(skill&&scythe)
                {
                    // Phase 0 of ECLIPSE REQUIEM: tight inner ring of 4 outward-radiating reaper slashes
                    SpawnRadialSlashRing(origin,facing,1.15f,2.65f,4,25f,.30f,tint,crimsonAccent);
                    for(int b=0;b<4;b++)
                    {
                        float a=b*1.57f+.4f;
                        SpawnElectricSpark(origin+new Vector2(Mathf.Cos(a)*1.1f,Mathf.Sin(a)*.8f),a*Mathf.Rad2Deg+90f,.85f,b%2==0?tint:crimsonAccent);
                    }
                    requiemWaves.Add(new RequiemWave{center=origin,facing=facing,radius=range,timer=.13f,phase=1});
                    combat.Impact(.40f);
                }
                else if(heavy&&scythe)
                {
                    // Twin-angled violet reaper cleave
                    SpawnCrossBurst(style,slashPos,facing,range*1.08f,.28f,tint,angle+12f,angle-16f);
                    SpawnElectricSpark(slashPos,angle+facing*15f,.88f,tint);
                }
                else if(scythe&&combo==4)
                {
                    // 5th-hit finisher: crimson-violet X-reap
                    SpawnCrossBurst(style,slashPos,facing,range*1.10f,.26f,tint,angle,angle+28f);
                    SpawnCrossBurst(23,slashPos,facing,range*.98f,.23f,crimsonAccent,angle-24f);
                }
                else PoseEffect(style,slashPos,facing,range*(scythe?1.05f:1.38f),skill?.30f:.24f,tint,angle);
            }
            if(swingArt)swingArt.transform.position=slashPos;
            SampleSlash(slashPos);
            if(first)Burst(slashPos,facing,skill?28:scythe?15:12,false);
            if(first&&weapon==EclipseWeapon.Axe&&skill){Vector2 point=origin+Vector2.right*facing*1.15f;var wave=Art("Rift shockwave",AttackShape(15),point,2.35f,12);wave.flipX=facing<0;wave.color=new Color(1f,.42f,.06f,1f);AddEdge(wave);projectiles.Add(new Projectile{sr=wave,velocity=Vector2.right*facing*10.5f,damage=2,radius=.45f,life=.52f,arrow=true});}
            bool hitAny=false;
            int stagger=scythe?(skill?2:heavy?2:1):2;
            foreach(var enemy in enemies)
            {
                if(!enemy||!enemy.Targetable||swingHits.Contains(enemy))continue;
                Vector2 d=(Vector2)enemy.transform.position-origin;
                if(!TouchesSlash(enemy,facing,dirY,range,skill?180f:scythe?128f:80f))continue;
                if(swingHits.Add(enemy)&&enemy.Hit(d.x>=0?1:-1,damage,stagger)){Burst(enemy.transform.position,facing,16,true,enemy);combat.GainEnergy(8);hitAny=true;}
            }
            if(hitAny&&!skill)
            {
                var p=combat.GetComponent<EclipsePlayer>();
                if(p){if(dirY==-1&&!pogoTriggered){pogoTriggered=true;p.PogoBounce();}else if(dirY==0)p.ApplyAttackRecoil(-facing);}
            }
            ResolveEnvironmentPogoAndDeflect(origin,slashPos,facing,dirY,range,skill);
        }
        public void Throw(float direction,int damage=1,EclipseAttackKind kind=EclipseAttackKind.Normal,int combo=0,int dirY=0)
        {
            var box=combat.GetComponent<CapsuleCollider2D>();
            Vector2 p=new Vector2(combat.transform.position.x+direction*.36f*EclipsePlayer.HeroScale,box.bounds.min.y+.52f*EclipsePlayer.HeroScale);
            Vector2 aim=dirY!=0?new Vector2(direction*.45f,dirY).normalized:Vector2.right*direction;
            float best=10f;
            foreach(var enemy in enemies)
            {
                if(!enemy||!enemy.Targetable)continue;
                Vector2 delta=(Vector2)enemy.GetComponent<BoxCollider2D>().bounds.center-p;
                if(delta.x*direction<=0||Mathf.Abs(delta.y)>2.1f||delta.magnitude>=best)continue;
                if(Physics2D.Linecast(p,p+delta,1<<0))continue;
                best=delta.magnitude;aim=delta.normalized;
            }
            Vector2 bodyCenter=box.bounds.center;
            if(Physics2D.Linecast(bodyCenter,p,1<<0))p=bodyCenter;
            int volleyStart=projectiles.Count;
            var contactVictims=ResolvePointBlank(p,direction,kind==EclipseAttackKind.Skill?1:damage);
            if(kind==EclipseAttackKind.Skill)
            {
                SpawnStar(p,aim,1,.55f,.14f);
                SpawnStar(p,Quaternion.Euler(0,0,12)*aim,1,.48f,.14f);
                SpawnStar(p,Quaternion.Euler(0,0,-12)*aim,1,.48f,.14f);
            }
            else if(kind==EclipseAttackKind.Normal&&combo==1)SpawnStar(p,aim,damage,.54f,.18f,17f);
            else if(kind==EclipseAttackKind.Normal&&combo==2){SpawnStar(p,aim,damage,.48f,.16f,16f);SpawnStar(p+Vector2.up*.13f,Quaternion.Euler(0,0,direction*7)*aim,damage,.43f,.14f,13f);}
            else if(kind==EclipseAttackKind.Normal&&combo==3){SpawnStar(p,aim,damage,.60f,.20f,15f);SpawnStar(p,Quaternion.Euler(0,0,18)*aim,damage,.40f,.13f,13f);SpawnStar(p,Quaternion.Euler(0,0,-18)*aim,damage,.40f,.13f,13f);}
            else SpawnStar(p,aim,damage,kind==EclipseAttackKind.Heavy ? .82f:.48f,kind==EclipseAttackKind.Heavy ? .25f:.16f);
            SetVolley(volleyStart,contactVictims,kind==EclipseAttackKind.Normal);
            Burst(p,direction,6,false);
        }
        void SpawnStar(Vector2 p,Vector2 aim,int damage,float size,float radius,float speed=14f,bool arrow=false,bool visualOnly=false,bool heavyArrow=false)
        {
            var r=Art(arrow?"Astral arrow":"Flying rose star",arrow?arrowSprite:combat.StarSprite,p,size,12);
            if(arrow)r.transform.rotation=Quaternion.Euler(0,0,Mathf.Atan2(aim.y,aim.x)*Mathf.Rad2Deg);
            if(visualOnly)r.color=new Color(.55f,.90f,1f,.62f);
            else if(heavyArrow)
            {
                r.color=new Color(.82f,.98f,1f,1f);
                // Wrap sleek electric light sheath + 2 crackling lightning arcs directly around the Heavy arrow!
                var aura=new GameObject("Lightning sheath");aura.transform.SetParent(r.transform,false);
                aura.transform.localScale=new Vector3(1.38f,.26f,1f);
                var ar=aura.AddComponent<SpriteRenderer>();ar.sprite=pickupGlow;ar.sortingOrder=11;
                if(combat.Material)ar.sharedMaterial=combat.Material;
                ar.color=new Color(.22f,.86f,1f,.62f);
                for(int j=0;j<2;j++)
                {
                    var arc=new GameObject("Arrow lightning wrap");arc.transform.SetParent(r.transform,false);
                    arc.transform.localPosition=new Vector3(j==0?.05f:-.18f,j==0?.06f:-.06f,0f);
                    arc.transform.localScale=new Vector3(1.05f,.42f,1f);
                    arc.transform.localRotation=Quaternion.Euler(0,0,j==0?7f:-7f);
                    var br=arc.AddComponent<SpriteRenderer>();br.sprite=boltSprite;br.sortingOrder=13;
                    br.flipY=j==1;
                    if(combat.Material)br.sharedMaterial=combat.Material;
                    br.color=j==0?new Color(.65f,.97f,1f,.95f):new Color(.22f,.82f,1f,.88f);
                }
            }
            projectiles.Add(new Projectile{sr=r,velocity=aim.normalized*speed,damage=damage,radius=radius,life=arrow?(visualOnly?.42f:1.1f):.48f,arrow=arrow,visualOnly=visualOnly,heavyArrow=heavyArrow});
        }
        void Burst(Vector2 point,float direction,int count,bool hit,EclipseEnemy victim=null)
        {
            if(hit)
            {
                var tint=victim?victim.HitTint:WeaponTint();
                for(int i=0;i<count;i++)
                {
                    float a=(i/(float)count)*Mathf.PI*2;
                    Vector2 v=new Vector2(Mathf.Cos(a)*3.4f+direction*2.2f,Mathf.Sin(a)*3.4f);
                    var sr=Art("Attack spark",combat.Square,point,.07f+(i%3)*.025f,18);
                    sr.transform.localScale=new Vector3(.18f,.048f,1);sr.transform.rotation=Quaternion.Euler(0,0,Mathf.Atan2(v.y,v.x)*Mathf.Rad2Deg);
                    if(victim)sr.transform.localScale=new Vector3(victim.SparkLength,.048f,1);sr.color=Color.Lerp(tint,Color.white,.35f);
                    float life=.16f+(i%4)*.045f;sparks.Add(new Spark{sr=sr,velocity=v,life=life,maxLife=life});
                }
            }
        }
        float bowSparkClock;
        void Update()
        {
            if(!combat||!cachedPlayer||!cachedPlayer.enabled)return;
            float dt=Time.deltaTime;
            if(dt<=0)return;
            if(combat.ChargingBow)
            {
                if(!character)character=combat.GetComponent<EclipseSpriteCharacter>();
                float facing=cachedPlayer.Facing;
                Vector2 grip=character?character.BowReleasePoint(EclipseAttackKind.Heavy,0,facing):(Vector2)combat.transform.position;
                // Clean cyan energy point + crackling lightning arcs (NO blinding white orb!)
                if(!chargeGlow)chargeGlow=Art("Bow charge",pickupGlow,grip,.22f,13);
                chargeGlow.transform.position=grip;
                float s=Mathf.Lerp(.18f,.58f,combat.BowCharge);
                chargeGlow.transform.localScale=new Vector3(s,s,1);
                chargeGlow.color=new Color(.22f,.86f,1f,Mathf.Lerp(.45f,.82f,combat.BowCharge));
                bowSparkClock-=dt;
                if(bowSparkClock<=0f)
                {
                    bowSparkClock=Mathf.Lerp(.11f,.045f,combat.BowCharge);
                    SpawnElectricSpark(grip+new Vector2(Random.Range(-.18f,.18f),Random.Range(-.18f,.18f)),Random.Range(0f,360f),Mathf.Lerp(.35f,.75f,combat.BowCharge));
                }
            }
            else if(chargeGlow){Destroy(chargeGlow.gameObject);chargeGlow=null;bowSparkClock=0f;}

            // Lily's delicate Golden Solar Shield ring while active (clean alpha-blended gold, not white donut)
            if(combat.ShieldRemaining>0&&ringSprite)
            {
                if(!shieldAura)shieldAura=Art("Solar ward aura",ringSprite,combat.transform.position,1.9f,14);
                shieldAura.transform.position=combat.transform.position;
                float pulse=1.85f+.10f*Mathf.Sin(Time.time*7f);
                shieldAura.transform.localScale=new Vector3(pulse,pulse,1);
                shieldAura.transform.Rotate(0,0,65f*dt);
                shieldAura.color=new Color(1f,.80f,.26f,.72f);
            }
            else if(shieldAura){Destroy(shieldAura.gameObject);shieldAura=null;}

            // Delicate rose-silk Bind healing ring channeling around the heroine
            if(combat.Binding&&ringSprite)
            {
                if(!bindAura)bindAura=Art("Bind silk ring",ringSprite,combat.transform.position,2.2f,14);
                bindAura.transform.position=combat.transform.position;
                float s=Mathf.Lerp(2.2f,.75f,combat.BindProgress);
                bindAura.transform.localScale=new Vector3(s,s,1);
                bindAura.transform.Rotate(0,0,-160f*dt);
                bindAura.color=Color.Lerp(new Color(1f,.35f,.58f,.65f),new Color(1f,.85f,.92f,.9f),combat.BindProgress);
                wasBinding=true;
            }
            else
            {
                if(wasBinding&&!combat.Binding&&combat.Health>0)
                {
                    Burst(combat.transform.position,1f,10,true);
                }
                wasBinding=false;
                if(bindAura){Destroy(bindAura.gameObject);bindAura=null;}
            }

            // Animate expanding HDR skill shockwave rings
            for(int i=rings.Count-1;i>=0;i--)
            {
                var r=rings[i];r.life-=dt;
                if(r.life<=0){if(r.sr)Destroy(r.sr.gameObject);rings.RemoveAt(i);continue;}
                float t=1f-r.life/r.maxLife;
                float eased=1f-Mathf.Pow(1f-t,2.4f);
                float scale=Mathf.Lerp(r.startScale,r.endScale,eased);
                r.sr.transform.localScale=new Vector3(scale,scale,1);
                if(r.spin!=0f)r.sr.transform.Rotate(0,0,r.spin*dt);
                var c=r.sr.color;c.a=Mathf.Clamp01(1f-t*t);r.sr.color=c;
            }
            for(int i=sparks.Count-1;i>=0;i--){var s=sparks[i];s.life-=dt;if(s.life<=0){Destroy(s.sr.gameObject);sparks.RemoveAt(i);continue;}s.velocity+=Vector2.down*dt*5;s.sr.transform.position+=(Vector3)(s.velocity*dt);var color=s.sr.color;color.a=s.life/s.maxLife;s.sr.color=color;}
            for(int i=trails.Count-1;i>=0;i--)
            {
                var t=trails[i];t.life-=dt;
                if(t.life<=0){Destroy(t.sr.gameObject);trails.RemoveAt(i);continue;}
                if(t.spin!=0f)t.sr.transform.Rotate(0,0,t.spin*dt);
                var tint=t.sr.color;float age=1-t.life/t.duration;
                if(t.source){SetReveal(t.sr,t.source,age);tint.a=t.opacity*Mathf.SmoothStep(1f,.84f,age);}else tint.a=t.opacity*t.life/t.duration;
                t.sr.color=tint;FadeEdge(t.sr);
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
            // Update staggered cinematic Astral Rain volleys (21 cascading visual arrows + 7 guaranteed full-zone AoE hits)
            for(int i=rainVolleys.Count-1;i>=0;i--)
            {
                var rv=rainVolleys[i];
                rv.timer-=dt;
                while(rv.timer<=0f&&rv.spawned<rv.totalDrops)
                {
                    rv.timer+=rv.interval*Random.Range(.65f,1.35f);
                    bool bright=rv.spawned%3==0;
                    rv.spawned++;
                    float spreadX=Random.Range(-2.65f,2.65f);
                    float startY=Random.Range(3.6f,5.4f);
                    Vector2 start=rv.center+new Vector2(spreadX-rv.facing*.85f,startY);
                    Vector2 rainDir=new Vector2(rv.facing*.22f,-1f).normalized;
                    if(!Physics2D.OverlapCircle(start,.10f,1<<0))
                    {
                        SpawnStar(start,rainDir,0,bright?.56f:.38f,.08f,Random.Range(18f,24f),true,true);
                        if(bright)SpawnElectricSpark(start,Mathf.Atan2(rainDir.y,rainDir.x)*Mathf.Rad2Deg,.65f);
                    }
                }
                if(rv.realLeft>0)
                {
                    rv.hitTimer-=dt;
                    if(rv.hitTimer<=0f)
                    {
                        rv.hitTimer+=.105f;
                        rv.realLeft--;
                        bool hitAny=false;
                        foreach(var enemy in enemies)
                        {
                            if(!enemy||!enemy.Targetable)continue;
                            var box=enemy.BodyCollider;
                            Vector2 pos=box?(Vector2)box.bounds.center:(Vector2)enemy.transform.position;
                            if(Mathf.Abs(pos.x-rv.center.x)>3.15f||pos.y<rv.center.y-2.6f||pos.y>rv.center.y+4.8f)continue;
                            if(enemy.Hit(rv.facing,1))
                            {
                                Burst(pos,rv.facing,6,true,enemy);
                                SpawnElectricSpark(pos+new Vector2(Random.Range(-.2f,.2f),Random.Range(-.15f,.25f)),Random.Range(0f,180f),.72f);
                                combat.GainEnergy(3);
                                hitAny=true;
                            }
                        }
                        if(hitAny)combat.EnemyHitSound();
                    }
                }
                if(rv.spawned>=rv.totalDrops&&rv.realLeft<=0)rainVolleys.RemoveAt(i);
            }
            // Update multi-phase ECLIPSE REQUIEM (Scythe Skill L) waves
            for(int i=requiemWaves.Count-1;i>=0;i--)
            {
                var rw=requiemWaves[i];
                rw.timer-=dt;
                if(rw.timer>0f)continue;
                Vector2 c=combat?(Vector2)combat.transform.position:rw.center;
                Color violet=new Color(.78f,.12f,1f,1f);
                Color crimson=new Color(1f,.10f,.34f,1f);
                if(rw.phase==1)
                {
                    // Phase 1: Mid expanding ring — 6 sharp crimson & violet slashes radiating outward
                    SpawnRadialSlashRing(c,rw.facing,2.05f,2.90f,6,10f,.32f,crimson,violet);
                    for(int b=0;b<6;b++)
                    {
                        float a=b*1.047f+.2f;
                        SpawnElectricSpark(c+new Vector2(Mathf.Cos(a)*2.0f,Mathf.Sin(a)*1.4f),a*Mathf.Rad2Deg+85f,.90f,b%2==0?crimson:violet);
                    }
                    foreach(var enemy in enemies)
                    {
                        if(!enemy||!enemy.Targetable)continue;
                        var box=enemy.BodyCollider;
                        if(!box||((Vector2)box.ClosestPoint(c)-c).sqrMagnitude>rw.radius*rw.radius||!ClearStrike(c,enemy))continue;
                        Vector2 d=(Vector2)enemy.transform.position-c;
                        if(enemy.Hit(d.x>=0?1:-1,3,1)){Burst(enemy.transform.position,d.x>=0?1:-1,14,true,enemy);combat.GainEnergy(4);}
                    }
                    combat.EnemyHitSound();
                    rw.phase=2;rw.timer=.15f;
                }
                else
                {
                    // Phase 2: Outer Eclipse Storm — 8 wide reaper slashes bursting around the perimeter
                    SpawnRadialSlashRing(c,-rw.facing,2.95f,3.15f,8,22.5f,.36f,violet,crimson);
                    for(int b=0;b<6;b++)
                    {
                        float a=b*1.047f;
                        SpawnElectricSpark(c+new Vector2(Mathf.Cos(a)*2.8f,Mathf.Sin(a)*1.9f),a*Mathf.Rad2Deg+90f,1.0f,b%2==0?violet:crimson);
                    }
                    foreach(var enemy in enemies)
                    {
                        if(!enemy||!enemy.Targetable)continue;
                        var box=enemy.BodyCollider;
                        if(!box||((Vector2)box.ClosestPoint(c)-c).sqrMagnitude>(rw.radius*1.08f)*(rw.radius*1.08f)||!ClearStrike(c,enemy))continue;
                        Vector2 d=(Vector2)enemy.transform.position-c;
                        if(enemy.Hit(d.x>=0?1:-1,4,2)){Burst(enemy.transform.position,d.x>=0?1:-1,20,true,enemy);combat.GainEnergy(6);}
                    }
                    combat.EnemyHitSound();
                    combat.Impact(.65f);
                    requiemWaves.RemoveAt(i);
                }
            }
            for(int i=projectiles.Count-1;i>=0;i--)
            {
                var p=projectiles[i];p.life-=dt;
                Vector2 origin=p.sr.transform.position;Vector2 dir=p.velocity.normalized;
                p.trailClock-=dt;
                if(!p.hostile&&p.trailClock<=0&&dt>0){p.trailClock=.024f;if(p.sr.sprite==arrowSprite)
                    {
                        // Longer sleek cyan afterimage tail + crackling lightning arcs (dramatic thunderbolt on Heavy K!)
                        float len=p.heavyArrow?2.05f:p.visualOnly?.65f:1.18f;
                        float thick=p.heavyArrow?.11f:p.visualOnly?.04f:.058f;
                        float life=p.heavyArrow?.17f:p.visualOnly?.09f:.13f;
                        var ribbon=Art("Arrow light ribbon",pickupGlow,origin-dir*(len*.32f),1,11);
                        ribbon.transform.right=dir;
                        ribbon.transform.localScale=new Vector3(len,thick,1);
                        ribbon.color=new Color(.28f,.88f,1f,p.visualOnly?.45f:.78f);
                        trails.Add(new Trail{sr=ribbon,life=life,duration=life,opacity=p.visualOnly?.45f:.78f});
                        if(!p.visualOnly)
                        {
                            float baseAngle=Mathf.Atan2(dir.y,dir.x)*Mathf.Rad2Deg;
                            if(p.heavyArrow)
                            {
                                // Animate the lightning arcs wrapped directly onto the Heavy arrow shaft!
                                for(int cIdx=1;cIdx<p.sr.transform.childCount;cIdx++)
                                {
                                    var ch=p.sr.transform.GetChild(cIdx);
                                    var br=ch.GetComponent<SpriteRenderer>();
                                    if(br){br.flipY=Random.value>.5f;br.flipX=Random.value>.5f;}
                                    ch.localPosition=new Vector3(cIdx==1?.08f:-.22f,Random.Range(-.08f,.08f),0f);
                                }
                                SpawnElectricSpark(origin-dir*.25f+new Vector2(Random.Range(-.10f,.10f),Random.Range(-.10f,.10f)),baseAngle+Random.Range(-12f,12f),.75f);
                            }
                            else SpawnElectricSpark(origin-dir*.15f+new Vector2(Random.Range(-.12f,.12f),Random.Range(-.12f,.12f)),baseAngle+Random.Range(-25f,25f),.48f);
                        }
                    }
                    else if(p.arrow)
                    {
                        // Fiery ground sparks trailing behind Rift Shockwave instead of goofy tiny chevron echoes!
                        var ember=GlowArt("Wave ember",combat.Square,origin+new Vector2(-Mathf.Sign(p.velocity.x)*.35f,Random.Range(-.45f,.45f)),.08f,13);
                        ember.transform.localScale=new Vector3(.22f,.04f,1);
                        ember.color=new Color(1f,.52f,.12f,.95f);
                        sparks.Add(new Spark{sr=ember,velocity=new Vector2(-p.velocity.x*.25f,Random.Range(.8f,2.6f)),life=.18f,maxLife=.18f});
                    }
                    else
                    {
                        // Sleek subtle rose-pink light streak behind the thrown star (no duplicate star clones!)
                        var streak=Art("Star light streak",pickupGlow,origin-dir*.22f,1,11);
                        streak.transform.right=dir;
                        streak.transform.localScale=new Vector3(.90f,.095f,1);
                        streak.color=new Color(1f,.38f,.72f,.52f);
                        trails.Add(new Trail{sr=streak,life=.11f,duration=.11f,opacity=.52f});
                    }}
                float distance=p.velocity.magnitude*dt;
                float direction=Mathf.Sign(p.velocity.x);
                bool struck=false;float nearest=distance+.01f;EclipseEnemy victim=null;bool hitPlayer=false;
                // Swept circle avoids tunneling; terrain also stops projectiles.
                // Enemies use layer 2 (Ignore Raycast), excluded by DefaultRaycastLayers.
                // Explicitly include terrain and enemy colliders; the player is skipped below.
                if(!p.hostile&&!p.visualOnly)
                {
                    foreach(var e in enemies)
                    {
                        if(!e||!e.Alive||p.volley!=null&&p.volley.Contains(e))continue;
                        var box=e.BodyCollider;if(!box||((Vector2)box.ClosestPoint(origin)-origin).sqrMagnitude>p.radius*p.radius)continue;
                        if(Physics2D.Linecast(origin,box.ClosestPoint(origin),1<<0))continue;
                        nearest=0;victim=e;struck=true;break;
                    }
                }
                int hitCount=Physics2D.CircleCast(origin,p.radius,dir,projectileFilter,projectileHits,distance);
                for(int hIndex=0;hIndex<hitCount;hIndex++)
                {
                    var h=projectileHits[hIndex];
                    if(!h.collider)continue;
                    bool playerHit=h.collider.gameObject==combat.gameObject;
                    if(playerHit&&!p.hostile)continue;
                    var enemy=h.collider.GetComponent<EclipseEnemy>();
                    if(enemy&&(p.visualOnly||!enemy.Targetable||p.hostile||p.volley!=null&&p.volley.Contains(enemy)))continue;
                    if(!playerHit&&!enemy&&h.collider.gameObject.layer!=0)continue;
                    if(h.distance<nearest){nearest=h.distance;victim=enemy;struck=true;hitPlayer=playerHit;}
                }
                if(struck&&hitPlayer)combat.Damage(direction==0?1:direction);
                if(struck&&victim&&!p.visualOnly&&(p.volley==null||p.volley.Add(victim))&&victim.Hit(direction,p.damage))
                {
                    Burst(origin+dir*nearest,direction,12,true,victim);
                    if(p.heavyArrow)SpawnThunderStrike(origin+dir*nearest);
                    else if(p.sr.sprite==arrowSprite)SpawnElectricSpark(origin+dir*nearest,Random.Range(0f,180f),.85f);
                    combat.GainEnergy(8);
                }
                else if(struck&&p.heavyArrow)
                {
                    SpawnThunderStrike(origin+dir*nearest);
                }
                if(struck||p.life<=0){Destroy(p.sr.gameObject);projectiles.RemoveAt(i);continue;}
                p.sr.transform.position=origin+dir*distance;if(!p.arrow)p.sr.transform.Rotate(0,0,-direction*950*dt);
            }
        }
        void OnDestroy(){if(crowFrames!=null)foreach(var frame in crowFrames)if(frame)Destroy(frame);if(crowSheet)Destroy(crowSheet);foreach(var icon in weaponIcons.Values)if(icon)Destroy(icon);foreach(var tex in iconTextures)if(tex)Destroy(tex);if(pickupGlow)Destroy(pickupGlow);if(pickupGlowTexture)Destroy(pickupGlowTexture);if(ringSprite)Destroy(ringSprite);if(ringTexture)Destroy(ringTexture);if(boltSprite)Destroy(boltSprite);if(boltTexture)Destroy(boltTexture);if(edgeSprite)Destroy(edgeSprite);if(edgeTexture)Destroy(edgeTexture);if(inventoryIcons!=null)foreach(var icon in inventoryIcons)if(icon)Destroy(icon);if(inventoryAtlas)Destroy(inventoryAtlas);if(LanternIcon)Destroy(LanternIcon);if(arrowSprite)Destroy(arrowSprite);if(arcSprite)Destroy(arcSprite);if(arcTexture)Destroy(arcTexture);}
    }
}
