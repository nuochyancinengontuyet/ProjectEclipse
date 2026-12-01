using UnityEngine;
using System.Collections.Generic;

namespace Eclipse
{
    // Owns transient monsters, pickups and projectiles; all are removed on room change.
    [DefaultExecutionOrder(50)]
    public sealed class EclipseArena : MonoBehaviour
    {
        sealed class Pickup { public SpriteRenderer sr; public Vector2 origin;public EclipseWeapon weapon; public SpriteRenderer halo; }
        sealed class Projectile { public SpriteRenderer sr; public Vector2 velocity; public int damage; public float radius,life,trailClock;public bool arrow,hostile;public HashSet<EclipseEnemy> volley; }
        sealed class Slash { public SpriteRenderer sr; public float direction,life,angle,sweep; }
        readonly List<Pickup> pickups=new List<Pickup>();
        readonly List<Projectile> projectiles=new List<Projectile>();
        readonly List<Slash> slashes=new List<Slash>();
        sealed class Trail { public SpriteRenderer sr; public float life,duration,opacity=.64f;public Sprite source; }
        readonly List<Trail> trails=new List<Trail>();
        sealed class Spark { public SpriteRenderer sr;public Vector2 velocity; public float life,maxLife; }
        readonly List<Spark> sparks=new List<Spark>();
        Sprite arcSprite,arrowSprite,edgeSprite,pickupGlow;
        Sprite[] crowFrames;
        Texture2D crowSheet;
        Texture2D pickupGlowTexture;
        readonly Dictionary<int,Sprite> attackShapes=new Dictionary<int,Sprite>();
        readonly Dictionary<Sprite,Sprite> attackRims=new Dictionary<Sprite,Sprite>();
        sealed class SlashFrames{public Sprite[] body,edge,core;public byte[] firstVisible;public int resolution;}
        readonly Dictionary<Sprite,SlashFrames> slashFrames=new Dictionary<Sprite,SlashFrames>();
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
        PrototypeRoom run;
        EclipseIllustratedLevel level;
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
        public bool BossDefeated=>boss&&boss.Defeated;
        public int BossHealth=>boss?boss.Health:0;
        public int BossMaxHealth=>boss?boss.MaxHealth:0;
        public bool BossStaggered=>boss&&boss.Staggered;
        public float BossStaggerProgress=>boss?boss.StaggerProgress:0;
        public void Build(EclipseCombat owner,int room,bool bossCleared=false,PrototypeRoom progress=null)
        {
            combat=owner;run=progress;encounterRoom=room;level=GetComponent<EclipseIllustratedLevel>();
            LoadCrow();MakeArc();MakeLanternIcon();LoadInventoryIcons();MakePickupGlow();
            foreach(int id in new[]{0,1,2,3,4,5,10,11,12,13,14,20,21,22,23,24,25,26})AttackShape(id);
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
                    if(e.Variant==2)
                    {
                        if(!bossCleared)boss=AddEnemy(e.X,e.FloorY,e.MinX,e.MaxX,2);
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
        Color WeaponTint(){var w=combat.ActiveWeapon;return w==EclipseWeapon.Axe?new Color(1,.52f,.14f):w==EclipseWeapon.Scythe?new Color(.65f,.28f,1):w==EclipseWeapon.Bow?new Color(.22f,.75f,1):w==EclipseWeapon.Star?new Color(1,.36f,.68f):new Color(1,.13f,.28f);}
        void AddEdge(SpriteRenderer sr)
        {
            Sprite edge;if(sr.sprite==arcSprite)edge=edgeSprite;else if(!attackRims.TryGetValue(sr.sprite,out edge))return;if(!edge)return;
            var g=new GameObject("Subtle slash rim");g.transform.SetParent(sr.transform,false);
            var rim=g.AddComponent<SpriteRenderer>();rim.sprite=edge;rim.flipX=sr.flipX;
            rim.sortingLayerID=sr.sortingLayerID;rim.sortingOrder=sr.sortingOrder+1;
            rim.sharedMaterial=sr.sharedMaterial;SetEdgeOpacity(sr,rim);
            if(slashFrames.TryGetValue(sr.sprite,out var frames)){var c=new GameObject("White slash core");c.transform.SetParent(sr.transform,false);var core=c.AddComponent<SpriteRenderer>();core.sprite=frames.core[frames.core.Length-1];core.flipX=sr.flipX;core.sortingLayerID=sr.sortingLayerID;core.sortingOrder=sr.sortingOrder+2;core.sharedMaterial=sr.sharedMaterial;core.color=new Color(1,1,1,sr.color.a*.90f);}
        }
        void SetEdgeOpacity(SpriteRenderer sr,SpriteRenderer rim)
        {
            bool golden=sr.color.r>.8f&&sr.color.g>.70f&&sr.color.b<.50f;
            Color c=golden?new Color(1f,.65f,.13f,sr.color.a*.78f):new Color(.96f,.045f,.13f,sr.color.a*.78f);rim.color=c;rim.flipX=sr.flipX;
        }
        void FadeEdge(SpriteRenderer sr){if(sr.transform.childCount>0){var rim=sr.transform.GetChild(0).GetComponent<SpriteRenderer>();if(rim)SetEdgeOpacity(sr,rim);}if(sr.transform.childCount>1){var core=sr.transform.GetChild(1).GetComponent<SpriteRenderer>();if(core){core.color=new Color(1,1,1,sr.color.a*.92f);core.flipX=sr.flipX;}}}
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
        // Each pose has its own authored shape, not a rotated copy of one crescent.
        struct Stroke {public Vector2[] points;public float width,opacity;}
        static Stroke Line(float width,float opacity,params float[] xy)
        {
            var pts=new Vector2[xy.Length/2];for(int i=0;i<pts.Length;i++)pts[i]=new Vector2(xy[i*2],xy[i*2+1]);
            return new Stroke{points=pts,width=width,opacity=opacity};
        }
        Stroke[] Pattern(int id)
        {
            switch(id)
            {
                case 0:return new[]{Line(.105f,1,-.12f,.90f,.30f,.52f,.48f,.05f,.32f,-.48f,-.02f,-.92f),Line(.035f,.72f,.05f,.80f,.42f,.46f,.57f,-.18f,.28f,-.75f)};
                case 1:return new[]{Line(.095f,1,-.82f,.20f,-.26f,.32f,.36f,.20f,.91f,-.08f),Line(.037f,.7f,-.66f,.03f,-.08f,.07f,.73f,-.23f)};
                case 2:return new[]{Line(.10f,1,.92f,.34f,.31f,.02f,-.28f,-.10f,-.85f,-.03f),Line(.042f,.72f,.80f,.08f,.18f,-.19f,-.65f,-.24f)};
                case 3:return new[]{Line(.11f,1,-.88f,-.65f,-.32f,-.28f,.20f,.16f,.92f,.76f),Line(.038f,.8f,-.78f,-.84f,.02f,-.15f,.80f,.52f),Line(.024f,.6f,-.36f,-.44f,.42f,.29f,.96f,.48f)};
                case 4:return new[]{Line(.17f,1,-.20f,.92f,.38f,.46f,.48f,-.08f,.19f,-.84f),Line(.055f,.65f,.06f,.76f,.57f,.10f,.43f,-.69f)};
                case 5:return new[]{Line(.10f,1,-.90f,-.12f,-.48f,.48f,.14f,.65f,.78f,.26f,.94f,-.20f),Line(.08f,.8f,.87f,-.18f,.35f,-.61f,-.38f,-.56f,-.88f,-.18f)};
                case 10:return new[]{Line(.18f,1,-.22f,.93f,.40f,.49f,.56f,-.18f,.32f,-.88f),Line(.064f,.65f,.02f,.78f,.61f,.29f,.56f,-.67f)};
                case 11:return new[]{Line(.16f,1,-.91f,.09f,-.37f,.32f,.38f,.28f,.94f,-.18f),Line(.055f,.75f,-.63f,-.16f,.12f,-.08f,.86f,-.36f)};
                case 12:return new[]{Line(.15f,1,-.61f,-.77f,-.13f,-.40f,.35f,.01f,.63f,.54f,.40f,.91f),Line(.045f,.7f,-.46f,-.83f,.20f,-.35f,.75f,.36f)};
                case 13:return new[]{Line(.21f,1,-.12f,.93f,.49f,.49f,.56f,-.21f,.17f,-.88f),Line(.07f,.85f,-.64f,-.82f,-.10f,-.69f,.42f,-.79f,.94f,-.59f),Line(.04f,.7f,-.42f,-.94f,.12f,-.86f,.80f,-.94f)};
                case 14:return new[]{Line(.15f,1,-.94f,-.55f,-.52f,-.40f,-.22f,-.52f,.02f,-.06f,.30f,-.43f,.62f,-.23f,.95f,-.34f),Line(.055f,.8f,-.86f,-.76f,-.27f,-.65f,.36f,-.72f,.95f,-.58f)};
                case 15:return new[]{Line(.12f,1,-.97f,-.65f,-.46f,-.5f,-.22f,.12f,.04f,-.42f,.43f,.75f,.62f,-.39f,.96f,-.62f)};
                case 20:return new[]{Line(.11f,1,-.91f,.36f,-.16f,.46f,.49f,.18f,.92f,-.40f),Line(.03f,.72f,-.66f,.13f,.24f,.17f,.82f,-.57f)};
                case 21:return new[]{Line(.10f,1,-.65f,-.87f,-.09f,-.58f,.48f,-.10f,.77f,.55f,.51f,.91f),Line(.037f,.75f,-.43f,-.85f,.38f,-.42f,.86f,.39f)};
                case 22:return new[]{Line(.14f,1,-.48f,.93f,.14f,.72f,.59f,.29f,.51f,-.47f,.02f,-.90f),Line(.043f,.7f,.01f,.79f,.75f,.17f,.48f,-.70f)};
                case 23:return new[]{Line(.11f,1,.93f,.62f,.47f,.14f,-.22f,-.19f,-.90f,-.13f),Line(.04f,.7f,.71f,.32f,.04f,-.17f,-.73f,-.43f)};
                case 24:return new[]{Line(.13f,1,-.95f,-.40f,-.26f,-.24f,.43f,.14f,.97f,.48f),Line(.055f,.84f,-.84f,-.66f,.03f,-.36f,.92f,.16f),Line(.04f,.72f,-.68f,-.08f,.14f,.31f,.88f,.72f)};
                case 25:return new[]{Line(.19f,1,-.90f,.20f,-.34f,.72f,.41f,.74f,.92f,.18f,.59f,-.65f),Line(.06f,.75f,-.67f,.03f,-.15f,.46f,.58f,.34f,.78f,-.45f)};
                default:return new[]{Line(.15f,1,-.94f,.03f,-.60f,.63f,.03f,.85f,.67f,.58f,.94f,-.04f),Line(.12f,.85f,.94f,-.04f,.56f,-.66f,-.08f,-.82f,-.72f,-.48f,-.94f,.03f),Line(.035f,.65f,-.55f,-.60f,.48f,.60f),Line(.035f,.65f,-.58f,.54f,.54f,-.55f)};
            }
        }
        Sprite[] MakeRevealAtlas(int n,int count,float[] mask,float[] progress)
        {
            var pixels=new Color32[n*n*count];
            for(int frame=0;frame<count;frame++){
                float limit=(frame+1)/(float)count;
                for(int y=0;y<n;y++)for(int x=0;x<n;x++){
                    int at=y*n+x;float reveal=frame==count-1?1:Mathf.Clamp01((limit-progress[at])/.14f);
                    pixels[(frame*n+y)*n+x]=new Color32(255,255,255,(byte)Mathf.RoundToInt(255*Mathf.Clamp01(mask[at]*reveal)));
                }
            }
            var tex=new Texture2D(n,n*count,TextureFormat.RGBA32,false);tex.SetPixels32(pixels);tex.Apply(false,true);
            tex.filterMode=FilterMode.Bilinear;tex.wrapMode=TextureWrapMode.Clamp;iconTextures.Add(tex);
            var frames=new Sprite[count];for(int i=0;i<count;i++)frames[i]=Sprite.Create(tex,new Rect(0,i*n,n,n),new Vector2(.5f,.5f),n,0,SpriteMeshType.FullRect);return frames;
        }
        Sprite AttackShape(int id)
        {
            if(attackShapes.TryGetValue(id,out var cached))return cached;
            const int n=128,count=6;var body=new float[n*n];var rim=new float[n*n];var core=new float[n*n];
            var bodyTime=new float[n*n];var rimTime=new float[n*n];var coreTime=new float[n*n];var strokes=Pattern(id);
            for(int y=0;y<n;y++)for(int x=0;x<n;x++)
            {
                Vector2 p=new Vector2((x+.5f)/n*2-1,(y+.5f)/n*2-1);int at=y*n+x;
                foreach(var stroke in strokes)for(int j=0;j<stroke.points.Length-1;j++)
                {
                    Vector2 start=stroke.points[j],d=stroke.points[j+1]-start;float t=Mathf.Clamp01(Vector2.Dot(p-start,d)/d.sqrMagnitude);
                    float progress=(j+t)/(stroke.points.Length-1);float taper=Mathf.Pow(Mathf.Max(0,Mathf.Sin(progress*Mathf.PI)),.80f);
                    float sweepSpeed=d.magnitude*(stroke.points.Length-1);
                    float widthScale=Mathf.Clamp(1.35f-.19f*sweepSpeed,.65f,1.3f);
                    float width=widthScale*stroke.width*taper*(.72f+.28f*Mathf.Repeat(progress*7f,1f));
                    float distance=Vector2.Distance(p,start+d*t);
                    float a=Mathf.Clamp01((width-distance)/Mathf.Max(.012f,width*.32f))*stroke.opacity;
                    float e=Mathf.Clamp01(1-Mathf.Abs(distance-width*.83f)/.021f)*taper*stroke.opacity*.6f;
                    // White inner ribbon fades into bright tinted body and the colored outside edge.
                    float c=Mathf.SmoothStep(0,1,Mathf.Clamp01(1-distance/Mathf.Max(.009f,width*.94f)))*taper*stroke.opacity;
                    if(a>body[at]){body[at]=a;bodyTime[at]=progress;}
                    if(e>rim[at]){rim[at]=e;rimTime[at]=progress;}
                    if(c>core[at]){core[at]=c;coreTime[at]=progress;}
                }
            }
            var frames=new SlashFrames{body=MakeRevealAtlas(n,count,body,bodyTime),edge=MakeRevealAtlas(n,count,rim,rimTime),core=MakeRevealAtlas(n,count,core,coreTime)};
            frames.resolution=n;
            frames.firstVisible=new byte[n*n];
            for(int i=0;i<body.Length;i++)
            {
                frames.firstVisible[i]=byte.MaxValue;
                for(byte f=0;f<count;f++)
                {
                    float reveal=f==count-1?1:Mathf.Clamp01(((f+1)/(float)count-bodyTime[i])/.14f);
                    if(body[i]*reveal<.12f)continue;
                    frames.firstVisible[i]=f;
                    break;
                }
            }
            var sprite=frames.body[count-1];attackShapes[id]=sprite;attackRims[sprite]=frames.edge[count-1];slashFrames[sprite]=frames;return sprite;
        }
        void SetReveal(SpriteRenderer sr,Sprite source,float phase)
        {
            if(!source||!slashFrames.TryGetValue(source,out var f))return;
            int index=Mathf.Clamp(Mathf.FloorToInt(phase*f.body.Length),0,f.body.Length-1);
            sr.sprite=f.body[index];
            if(sr.transform.childCount>0){var e=sr.transform.GetChild(0).GetComponent<SpriteRenderer>();if(e)e.sprite=f.edge[index];}
            if(sr.transform.childCount>1){var c=sr.transform.GetChild(1).GetComponent<SpriteRenderer>();if(c)c.sprite=f.core[index];}
        }
        void PoseEffect(int id,Vector2 origin,float facing,float size,float duration,Color tint,float angle=0f)
        {
            var sprite=AttackShape(id);var sr=Art("Pose-specific slash "+id,sprite,origin,size,12);sr.flipX=facing<0;sr.color=tint;if(angle!=0f)sr.transform.rotation=Quaternion.Euler(0,0,angle);AddEdge(sr);
            swingArt=sr;swingSource=sprite;swingFrames=slashFrames[sprite];
            float opacity=.88f;sr.color=new Color(tint.r,tint.g,tint.b,.03f);SetReveal(sr,sprite,0);FadeEdge(sr);
            duration=Mathf.Max(.30f,duration+.09f);
            trails.Add(new Trail{sr=sr,life=duration,duration=duration,source=sprite,opacity=opacity});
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
        EclipseEnemy AddEnemy(float x,float floor,float left,float right,int variant=0,string spawnId=null)
        {
            string id=spawnId??SpawnId(x,floor,variant);if(run&&run.EnemyCleared(id))return null;
            var g=new GameObject(variant>=8&&variant<=17?EclipseCreatureArt.Names[variant-8]:variant==2?"The Eclipse Warden":variant==1?"Shrine hunter":variant==3?"Crimson Raven":variant==4?"Void Acolyte":variant==5?"Ash Charger":variant==6?"Shielded Guard":variant==7?"Grave Hopper":"Masked forest spirit");g.transform.SetParent(transform,false);
            g.transform.position=new Vector3(x,floor+(variant==2 ? .72f:variant==3?2.5f:variant==12?1.9f:variant==10||variant==17?1.1f:.42f),0);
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
        void SpawnHostile(Vector2 p,Vector2 velocity,bool shock)
        {
            var sr=Art(shock?"Warden shockwave":"Void orb",shock?AttackShape(14):pickupGlow,p,shock?1.1f:.65f,17);
            sr.color=shock?new Color(1,.22f,.35f):new Color(.82f,.36f,1f);
            sr.flipX=velocity.x<0;
            if(!shock){var core=new GameObject("Orb core");core.transform.SetParent(sr.transform,false);core.transform.localScale=new Vector3(.45f,.45f,1);var r=core.AddComponent<SpriteRenderer>();r.sprite=pickupGlow;r.color=new Color(1,.87f,1);r.sortingOrder=18;if(combat.Material)r.sharedMaterial=combat.Material;}
            projectiles.Add(new Projectile{sr=sr,velocity=velocity,radius=shock?.17f:.22f,life=shock?.65f:1.8f,hostile=true,arrow=true});
        }
        public void WardenImpact(Vector2 ground)
        {
            Vector2 d=(Vector2)combat.transform.position-ground;
            if(Mathf.Abs(d.x)<1.8f&&d.y<1.6f&&d.y>=0&&!Physics2D.Linecast(ground+Vector2.up*.3f,combat.transform.position,1<<0))combat.Damage(d.x>=0?1:-1);
            Burst(ground+Vector2.up*.3f,1,20,false);
            SpawnHostile(ground+new Vector2(.7f,.3f),Vector2.right*8f,true);
            SpawnHostile(ground+new Vector2(-.7f,.3f),Vector2.left*8f,true);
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
        SpriteRenderer chargeGlow;
        EclipseSpriteCharacter character;
        public void CharacterSignature(bool lily)
        {
            Vector2 origin=combat.transform.position;
            Color tint=lily?new Color(1f,.78f,.29f,.95f):new Color(1f,.12f,.30f,.95f);
            PoseEffect(lily?14:26,origin,combat.GetComponent<EclipsePlayer>().Facing,lily?5.6f:7.2f,.45f,tint);
            var glow=Art(lily?"Solar bloom":"Crimson eclipse",pickupGlow,origin,lily?5.4f:7f,12);
            glow.color=tint;
            trails.Add(new Trail{sr=glow,life=.55f,duration=.55f,opacity=.65f});
            foreach(var enemy in enemies)
            {
                if(!enemy||!enemy.Targetable)continue;
                Vector2 delta=(Vector2)enemy.transform.position-origin;
                var box=enemy.GetComponent<BoxCollider2D>();
                if(!box||((Vector2)box.ClosestPoint(origin)-origin).sqrMagnitude>(lily?9f:16f)||!ClearStrike(origin,enemy))continue;
                if(enemy.Hit(delta.x>=0?1:-1,lily?2:4,lily?2:3))Burst(enemy.transform.position,delta.x>=0?1:-1,20,true,enemy);
            }
        }
        public void BeginSwing()
        {
            swingHits.Clear();
            swingArt=null;
            groundImpact=false;
            pogoTriggered=false;
            if(combat.AttackKind==EclipseAttackKind.Skill)
            {
                var light=Art("Skill light on ruins",pickupGlow,combat.transform.position,12f,0);
                light.color=Color.Lerp(WeaponTint(),Color.white,.25f);
                trails.Add(new Trail{sr=light,life=.38f,duration=.38f,opacity=.38f});
            }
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
                var ray=Art("Armor spark",combat.Square,point,.1f,19);
                ray.transform.localScale=new Vector3(.18f+i%3*.09f,.026f,1);
                ray.transform.right=velocity.normalized;
                ray.color=new Color(1,.74f+.03f*(i%4),.32f);
                float life=.11f+.017f*(i%4);
                sparks.Add(new Spark{sr=ray,velocity=velocity,life=life,maxLife=life});
            }
        }
        void SampleSlash(Vector2 center)
        {
            swingArt.transform.position=center;
            SetReveal(swingArt,swingSource,combat.SwingProgress);
        }
        Sprite swingSource;
        // Contact uses both bodies, not sprite pixels. It is intentionally independent of facing:
        // overlapping enemies can be on either side of a player during a dash or turn.
        bool CloseContact(EclipseEnemy enemy,float padding=.18f)
        {
            var playerBox=combat.GetComponent<CapsuleCollider2D>();
            var target=enemy.GetComponent<BoxCollider2D>();
            if(!playerBox||!target||!enemy.Targetable)return false;
            Bounds body=playerBox.bounds;
            body.Expand(new Vector3(padding*2,padding*2,0));
            return body.Intersects(target.bounds);
        }
        bool ClearStrike(Vector2 origin,EclipseEnemy enemy)
        {
            var box=enemy.GetComponent<BoxCollider2D>();if(!box||!enemy.Targetable)return false;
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
            var box=enemy.GetComponent<BoxCollider2D>();if(!box||!enemy.Targetable)return false;
            Vector2 origin=combat.GetComponent<CapsuleCollider2D>().bounds.center;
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
                if(dirY==-1||!player.Grounded){pogoTriggered=true;player.PogoBounce();}
                ArmorImpact(bellHit,-direction);
                combat.EnemyHitSound();
                combat.Impact(.35f);
            }
            // Smash breakable Silk Urns & Crystal Nodes for Eclipse Energy
            if(level!=null&&level.SlashHitsBreakable(slashPos,reach*.95f,out Vector2 breakHit,out int reward))
            {
                Burst(breakHit,direction,12,true);
                combat.GainEnergy(reward);
                combat.EnemyHitSound();
                combat.Impact(.25f);
            }
            // Pogo off thorns/spikes when slashing downward.
            if(dirY==-1&&!spin&&!pogoTriggered&&player&&level!=null&&level.SlashHitsThorn(slashPos,reach*.82f,out Vector2 thornHit))
            {
                pogoTriggered=true;
                player.PogoBounce();
                ArmorImpact(thornHit,-direction);
                combat.EnemyHitSound();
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
            if(first)PoseEffect(style,slashPos,direction,size,.21f,WeaponTint(),angle);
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
                    combat.GainEnergy(8);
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
                if(skill){Vector2 center=p+aim*Mathf.Min(nearest,4.5f);for(int i=-2;i<=2;i++){Vector2 start=center+new Vector2(i*.65f,3.2f);if(!Physics2D.OverlapCircle(start,.12f,1<<0))SpawnStar(start,Vector2.down,1,.58f,.15f,19f,true);}}
                else{SpawnStar(p,aim,heavy?2+Mathf.RoundToInt(charge*2):1,heavy ? .8f:.42f,heavy ? .25f:.13f,heavy?20f+charge*6f:18f,true);if(combo==2&&!heavy)SpawnStar(p+Vector2.up*.18f,Quaternion.Euler(0,0,8*facing)*aim,1,.36f,.12f,17f,true);}
                SetVolley(volleyStart,contactVictims,false);
                Burst(p,facing,heavy?14:7,false);return;
            }
            bool scythe=weapon==EclipseWeapon.Scythe;
            float range=(scythe?(skill?5f:heavy?3.4f:2.7f):(skill?4.1f:heavy?2.8f:2.2f))*EclipsePlayer.HeroScale;
            int damage=skill?(scythe?4:3):heavy?3:scythe?(combo==4?3:1):combo==2?4:2;
            Color tint=scythe?new Color(.67f,.23f,1,.8f):new Color(1,.56f,.19f,.8f);
            int style=scythe?(skill?26:heavy?25:20+Mathf.Clamp(combo,0,4)):(skill?14:heavy?13:10+Mathf.Clamp(combo,0,2));
            Vector2 slashPos=skill?origin:dirY==1?origin+Vector2.up*.85f:dirY==-1?origin+new Vector2(facing*.22f,-.85f):origin+Vector2.right*facing*.65f;
            float angle=skill?0f:dirY==1?90f*facing:dirY==-1?-90f*facing:0f;
            slashPos=origin+(slashPos-origin)*EclipsePlayer.HeroScale;
            swordOffset=slashPos-origin;
            if(dirY<0||!scythe&&(heavy||skill||combo==2))GroundBurst(origin+Vector2.right*facing*.4f,range*.75f);
            if(first)PoseEffect(style,slashPos,facing,range*1.55f,skill ? .33f:.24f,tint,angle);
            if(swingArt)swingArt.transform.position=slashPos;
            SampleSlash(slashPos);
            if(first)Burst(slashPos,facing,skill?24:12,false);
            if(first&&weapon==EclipseWeapon.Axe&&skill){Vector2 point=origin+Vector2.right*facing*1.15f;var wave=Art("Rift shockwave",AttackShape(15),point,1.9f,12);wave.flipX=facing<0;wave.color=new Color(1,.65f,.23f,.85f);AddEdge(wave);projectiles.Add(new Projectile{sr=wave,velocity=Vector2.right*facing*9f,damage=2,radius=.40f,life=.55f,arrow=true});}
            bool hitAny=false;
            foreach(var enemy in enemies)
            {
                if(!enemy||!enemy.Targetable||swingHits.Contains(enemy))continue;
                Vector2 d=(Vector2)enemy.transform.position-origin;
                if(!TouchesSlash(enemy,facing,dirY,range,skill?180f:scythe?88f:80f))continue;
                if(swingHits.Add(enemy)&&enemy.Hit(d.x>=0?1:-1,damage,scythe?0:2)){Burst(enemy.transform.position,facing,16,true,enemy);if(!scythe)combat.GainEnergy(8);hitAny=true;}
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
            else if(kind==EclipseAttackKind.Normal&&combo==3){SpawnStar(p,aim,damage,.60f,.20f,15f);SpawnStar(p,Quaternion.Euler(0,0,18)*aim,damage,.40f,.13f,13f);SpawnStar(p,Quaternion.Euler(0,0,-18)*aim,damage,.40f,.13f,13f);Echo(combat.StarSprite,p,.9f,45,false,.24f);}
            else SpawnStar(p,aim,damage,kind==EclipseAttackKind.Heavy ? .82f:.48f,kind==EclipseAttackKind.Heavy ? .25f:.16f);
            SetVolley(volleyStart,contactVictims,kind==EclipseAttackKind.Normal);
            Burst(p,direction,6,false);
        }
        void SpawnStar(Vector2 p,Vector2 aim,int damage,float size,float radius,float speed=14f,bool arrow=false)
        {
            var r=Art(arrow?"Astral arrow":"Flying rose star",arrow?arrowSprite:combat.StarSprite,p,size,12);
            if(arrow)r.transform.rotation=Quaternion.Euler(0,0,Mathf.Atan2(aim.y,aim.x)*Mathf.Rad2Deg);
            projectiles.Add(new Projectile{sr=r,velocity=aim.normalized*speed,damage=damage,radius=radius,life=arrow?1.1f:.48f,arrow=arrow});
        }
        void Burst(Vector2 point,float direction,int count,bool hit,EclipseEnemy victim=null)
        {
            if(hit)
            for(int i=0;i<count;i++)
            {
                float a=(i/(float)count)*Mathf.PI*2;
                Vector2 v=new Vector2(Mathf.Cos(a)*3f+direction*2,Mathf.Sin(a)*3f);
                var sr=Art("Attack spark",combat.Square,point,.07f+(i%3)*.025f,18);
                sr.transform.localScale=new Vector3(.16f,.045f,1);sr.transform.rotation=Quaternion.Euler(0,0,Mathf.Atan2(v.y,v.x)*Mathf.Rad2Deg);
                var tint=victim?victim.HitTint:WeaponTint();if(victim)sr.transform.localScale=new Vector3(victim.SparkLength,.045f,1);sr.color=hit?Color.Lerp(tint,Color.white,.55f):tint;AddEdge(sr);
                float life=.16f+(i%4)*.045f;sparks.Add(new Spark{sr=sr,velocity=v,life=life,maxLife=life});
            }
        }
        void Update()
        {
            if(!combat||!combat.GetComponent<EclipsePlayer>().enabled)return;
            float dt=Time.deltaTime;
            if(dt<=0)return;
            if(combat.ChargingBow)
            {
                if(!character)character=combat.GetComponent<EclipseSpriteCharacter>();
                float facing=combat.GetComponent<EclipsePlayer>().Facing;
                Vector2 grip=character?character.BowReleasePoint(EclipseAttackKind.Heavy,0,facing):(Vector2)combat.transform.position;
                if(!chargeGlow)chargeGlow=Art("Bow charge",pickupGlow,grip,.3f,13);
                chargeGlow.transform.position=grip;
                chargeGlow.transform.localScale=Vector3.one*Mathf.Lerp(.3f,1.55f,combat.BowCharge);
                chargeGlow.color=Color.Lerp(new Color(.25f,.68f,1),Color.white,combat.BowCharge);
            }
            else if(chargeGlow){Destroy(chargeGlow.gameObject);chargeGlow=null;}
            for(int i=sparks.Count-1;i>=0;i--){var s=sparks[i];s.life-=dt;if(s.life<=0){Destroy(s.sr.gameObject);sparks.RemoveAt(i);continue;}s.velocity+=Vector2.down*dt*5;s.sr.transform.position+=(Vector3)(s.velocity*dt);var color=s.sr.color;color.a=s.life/s.maxLife;s.sr.color=color;}
            for(int i=trails.Count-1;i>=0;i--)
            {
                var t=trails[i];t.life-=dt;
                if(t.life<=0){Destroy(t.sr.gameObject);trails.RemoveAt(i);continue;}
                var tint=t.sr.color;float age=1-t.life/t.duration;
                if(t.source){if(t.sr!=swingArt||!combat.Attacking||combat.PoseFrame!=2)SetReveal(t.sr,t.source,1f);float rise=Mathf.SmoothStep(0,1,Mathf.Clamp01(age/.18f));float fall=1-Mathf.SmoothStep(0,1,Mathf.Clamp01((age-.36f)/.64f));tint.a=t.opacity*rise*fall;}else tint.a=t.opacity*t.life/t.duration;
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
            for(int i=projectiles.Count-1;i>=0;i--)
            {
                var p=projectiles[i];p.life-=dt;
                Vector2 origin=p.sr.transform.position;Vector2 dir=p.velocity.normalized;
                p.trailClock-=dt;
                if(!p.hostile&&p.trailClock<=0&&dt>0){p.trailClock=.026f;if(p.sr.sprite==arrowSprite)
                    {
                        var ribbon=Art("Arrow light ribbon",pickupGlow,origin-dir*.34f,1,11);
                        ribbon.transform.right=dir;
                        ribbon.transform.localScale=new Vector3(1.3f,.16f,1);
                        ribbon.color=new Color(.42f,.85f,1);
                        trails.Add(new Trail{sr=ribbon,life=.13f,duration=.13f});
                    }
                    else Echo(p.sr.sprite,origin,.48f,p.sr.transform.eulerAngles.z,p.sr.flipX,.16f);}
                float distance=p.velocity.magnitude*dt;
                float direction=Mathf.Sign(p.velocity.x);
                bool struck=false;float nearest=distance+.01f;EclipseEnemy victim=null;bool hitPlayer=false;
                // Swept circle avoids tunneling; terrain also stops projectiles.
                // Enemies use layer 2 (Ignore Raycast), excluded by DefaultRaycastLayers.
                // Explicitly include terrain and enemy colliders; the player is skipped below.
                if(!p.hostile)
                {
                    foreach(var e in enemies)
                    {
                        if(!e||!e.Alive||p.volley!=null&&p.volley.Contains(e))continue;
                        var box=e.GetComponent<BoxCollider2D>();if(!box||((Vector2)box.ClosestPoint(origin)-origin).sqrMagnitude>p.radius*p.radius)continue;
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
                    if(enemy&&(!enemy.Targetable||p.hostile||p.volley!=null&&p.volley.Contains(enemy)))continue;
                    if(!playerHit&&!enemy&&h.collider.gameObject.layer!=0)continue;
                    if(h.distance<nearest){nearest=h.distance;victim=enemy;struck=true;hitPlayer=playerHit;}
                }
                if(struck&&hitPlayer)combat.Damage(direction==0?1:direction);
                if(struck&&victim&&(p.volley==null||p.volley.Add(victim))&&victim.Hit(direction,p.damage)){Burst(origin+dir*nearest,direction,12,true,victim);combat.GainEnergy(8);}
                if(struck||p.life<=0){Destroy(p.sr.gameObject);projectiles.RemoveAt(i);continue;}
                p.sr.transform.position=origin+dir*distance;if(!p.arrow)p.sr.transform.Rotate(0,0,-direction*950*dt);
            }
        }
        void OnDestroy(){if(crowFrames!=null)foreach(var frame in crowFrames)if(frame)Destroy(frame);if(crowSheet)Destroy(crowSheet);foreach(var icon in weaponIcons.Values)if(icon)Destroy(icon);foreach(var tex in iconTextures)if(tex)Destroy(tex);foreach(var frames in slashFrames.Values){foreach(var sprite in frames.body)if(sprite)Destroy(sprite);foreach(var sprite in frames.edge)if(sprite)Destroy(sprite);foreach(var sprite in frames.core)if(sprite)Destroy(sprite);}if(pickupGlow)Destroy(pickupGlow);if(pickupGlowTexture)Destroy(pickupGlowTexture);if(edgeSprite)Destroy(edgeSprite);if(edgeTexture)Destroy(edgeTexture);if(inventoryIcons!=null)foreach(var icon in inventoryIcons)if(icon)Destroy(icon);if(inventoryAtlas)Destroy(inventoryAtlas);if(LanternIcon)Destroy(LanternIcon);if(arrowSprite)Destroy(arrowSprite);if(arcSprite)Destroy(arcSprite);if(arcTexture)Destroy(arcTexture);}
    }
}
