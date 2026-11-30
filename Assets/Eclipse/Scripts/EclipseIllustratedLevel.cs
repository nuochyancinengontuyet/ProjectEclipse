using UnityEngine;
using System.Collections.Generic;

namespace Eclipse
{
    [DefaultExecutionOrder(110)]
    public sealed class EclipseIllustratedLevel : MonoBehaviour
    {
        public const float Width=30f, Height=Width*941f/1672f;
        public const float Floor=-2.5f;
        public static Vector2 EntryPixel(int room)=>new Vector2(85,room==1?775:727);
        // Keep the original map coordinates intact; the eastern expedition is a second full-sized section.
        public const float EndPixel=5850f;
        public const float SkyTopPixel=-520f;
        public static float LeftBound=>Pixel(0,775).x;
        static float activeEnd=EndPixel;
        public static float RightBound=>Pixel(activeEnd,775).x;
        public static Vector2 CheckpointPixel(int room)=>new Vector2(2510,Route(room)[4,2]);
        public static Vector2 ExitPixel(int room)=>new Vector2(EndPixel-120,Route(room)[Route(room).GetLength(0)-1,2]);
        // x start, x end, surface height, bottom. Each row is a traversable island.
        static readonly int[][,] Routes = {
            new[,]{{1672,1850,775,941},{1930,2070,710,941},{2140,2270,650,941},{2335,2395,605,665},{2450,2600,650,941},{2675,2810,565,941},{2880,3030,500,565},{3100,3450,445,941},{4120,4410,480,941},{4520,4740,560,941},{5390,5610,475,941},{5680,5850,425,941}},
            new[,]{{1672,1840,727,941},{1910,2050,650,941},{2130,2280,590,941},{2350,2410,535,595},{2460,2600,590,941},{2680,2820,525,941},{2900,3050,460,530},{3120,3450,405,941},{4080,4350,365,941},{4470,4780,455,941},{5450,5580,410,941},{5650,5850,470,941}},
            new[,]{{1672,1850,727,941},{1940,2070,645,941},{2160,2280,575,941},{2350,2410,515,575},{2460,2600,575,941},{2690,2820,485,941},{2910,3050,405,475},{3140,3450,350,941},{4150,4380,440,941},{4500,4700,530,941},{5410,5620,475,941},{5700,5850,410,941}},
            new[,]{{1672,1840,727,941},{1930,2050,640,941},{2140,2260,560,941},{2340,2410,480,540},{2460,2600,545,941},{2690,2820,455,941},{2910,3040,365,430},{3130,3450,300,941},{4090,4390,380,941},{4490,4750,315,941},{5400,5610,390,941},{5680,5850,350,941}}
        };
        static readonly int[][,] TraversableRoutes=BuildTraversableRoutes();
        static int[][,] BuildTraversableRoutes()
        {
            var result=new int[Routes.Length][,];
            for(int room=0;room<Routes.Length;room++)
            {
                var route=(int[,])Routes[room].Clone();
                for(int i=1;i<route.GetLength(0);i++)
                {
                    int needed=85-(route[i,0]-route[i-1,1]);
                    if(needed<=0)continue;
                    // Preserve at least 80 pixels of landing surface; widen by trimming
                    // the adjacent edges, never moving platforms or their vertical heights.
                    int leftRoom=Mathf.Max(0,route[i-1,1]-route[i-1,0]-80);
                    int rightRoom=Mathf.Max(0,route[i,1]-route[i,0]-80);
                    int left=Mathf.Min(leftRoom,needed/2);
                    int right=Mathf.Min(rightRoom,needed-left);
                    left+=Mathf.Min(leftRoom-left,needed-left-right);
                    route[i-1,1]-=left;route[i,0]+=right;
                }
                // Expand important landing surfaces into unused space without closing a traversal gap.
                foreach(int i in new[]{0,2,4,5,7,8,9,10,11})
                {
                    int desired=i==4?185: i==7?530:175;
                    int extra=Mathf.Max(0,desired-(route[i,1]-route[i,0]));
                    int left=i==0?0:Mathf.Min(extra/2,Mathf.Max(0,route[i,0]-route[i-1,1]-78));
                    int right=i==route.GetLength(0)-1?0:Mathf.Min(extra-left,Mathf.Max(0,route[i+1,0]-route[i,1]-78));
                    route[i,0]-=left;route[i,1]+=right;
                    if(i==4)route[i,0]-=Mathf.Min(30,Mathf.Max(0,route[i,0]-route[i-1,1]-48));
                }
                result[room]=route;
            }
            return result;
        }
        public static int[,] Route(int room)=>TraversableRoutes[Mathf.Clamp(room-1,0,3)];
        static readonly int[] ThornTerraces={2,5,6,8,10};
        SpriteRenderer checkpointBeacon;
        EclipseWorldIcons worldIcons;
        readonly List<SpriteRenderer> grappleMarkers=new List<SpriteRenderer>();
        public void SetGrappleAvailable(bool available)
        {
            foreach(var marker in grappleMarkers)if(marker)marker.enabled=available;
        }

        public bool DiscoverIcon(Camera camera,out WorldIcon icon)
        {
            icon=WorldIcon.Grapple;
            foreach(var marker in grappleMarkers)
                if(EclipseFieldNotes.Observe(icon,marker,camera))return true;
            icon=WorldIcon.Checkpoint;
            if(EclipseFieldNotes.Observe(icon,checkpointBeacon,camera))return true;
            icon=WorldIcon.Memory;
            return EclipseFieldNotes.Observe(icon,memoryMarker,camera);
        }
        public void LightCheckpoint(){if(checkpointBeacon)checkpointBeacon.color=new Color(.63f,1f,.85f);}

        SpriteRenderer exitGate,exitArch,entryArch;
        float gateReveal;
        readonly List<SpriteRenderer> driftingDust=new List<SpriteRenderer>();
        readonly List<Vector2> dustOrigins=new List<Vector2>();
        readonly List<SpriteRenderer> fogLayers=new List<SpriteRenderer>();
        readonly List<Vector2> fogOrigins=new List<Vector2>();
        Color roomDetailColor;
        Camera view;
        Transform focus, darkness, edgeShade, skyLayer;
        float skyAspect=16f/9f;
        Material material;
        Sprite artSprite;
        readonly List<Sprite> ownedSprites=new List<Sprite>();
        readonly List<Texture2D> ownedTextures=new List<Texture2D>();
        public void Build(Camera camera, Material shared, int room=1)
        {
            view=camera; material=shared;roomIndex=room;
            worldIcons=gameObject.AddComponent<EclipseWorldIcons>();
            activeEnd=room>=5?1640:EndPixel;
            BuildArchitecture(room);
            Wall(LeftBound); Wall(room>=5?Pixel(1640,0).x:RightBound);
            if(room==1)gameObject.AddComponent<EclipseCrowFlock>().Build(camera, material);

            var spot=MakeMask(256,(u,v)=>{
                float r=Mathf.Sqrt(u*u+v*v);
                float a=Mathf.SmoothStep(0,.45f,Mathf.Clamp01((r-.12f)/.56f));
                return new Color(.025f,.015f,.035f,a*.58f);
            });
            darkness=Draw("Player-centered darkness",spot,Vector2.zero,new Vector2(18,15),25).transform;
            var frame=MakeMask(256,(u,v)=>{
                float vertical=Mathf.SmoothStep(0,.18f,Mathf.Clamp01((Mathf.Abs(v)-.60f)/.40f));
                float side=Mathf.SmoothStep(0,.12f,Mathf.Clamp01((Mathf.Abs(u)-.80f)/.20f));
                return new Color(.035f,.018f,.045f,1-(1-vertical)*(1-side));
            });
            edgeShade=Draw("Soft cinematic vignette",frame,Vector2.zero,Vector2.one,26).transform;
        }
        // Original modular ruins: the painted silhouettes and colliders share the same coordinates.
        void BuildArchitecture(int room)
        {
            Color dusk=room==1?new Color(.41f,.12f,.22f):room==2?new Color(.23f,.21f,.33f):room==3?new Color(.13f,.29f,.32f):new Color(.32f,.17f,.34f);
            Color stone=room==1?new Color(.17f,.075f,.12f):room==2?new Color(.15f,.13f,.22f):room==3?new Color(.10f,.19f,.22f):new Color(.19f,.12f,.24f);
            roomDetailColor=Color.Lerp(dusk,Color.white,.24f);
            var backdrop=MakeMask(512,(u,v)=>{
                float glow=Mathf.Exp(-((u-.28f)*(u-.28f)*2.8f+(v-.35f)*(v-.35f)*1.7f));
                float mist=.06f*Mathf.Sin(v*24+Mathf.Sin(u*9)*1.7f);
                return Color.Lerp(new Color(.025f,.018f,.045f),dusk,Mathf.Clamp01(.16f+glow*.75f+mist));
            });
            Draw("Atmospheric gradient",backdrop,Pixel(EndPixel*.5f,(941+SkyTopPixel)*.5f),new Vector2(EndPixel/1672f*Width,(941-SkyTopPixel)*Height/941f),-40);
            string[] panoramaNames={"CrimsonForestHD","RuinedShrineHD","DrownedAqueductHD","SilentArchiveHD","ForsakenVillageHD","MirrorCavernsHD","EclipseCitadelHD"};
            var painting=LoadLayer(panoramaNames[Mathf.Clamp(room-1,0,panoramaNames.Length-1)]);
            Rect paintRect;
            if(painting)paintRect=new Rect(0,0,painting.width,painting.height);
            else
            {
                painting=LoadLayer("EclipseRoomPaintings");
                int w=painting?painting.width/2:0,h=painting?painting.height/2:0;
                paintRect=new Rect(((room-1)%2)*w,(1-((room-1)/2)%2)*h,w,h);
            }
            if(painting&&paintRect.width>0&&paintRect.height>0)
            {
                var bg=Sprite.Create(painting,paintRect,new Vector2(.5f,.5f),paintRect.width,0,SpriteMeshType.FullRect);
                ownedSprites.Add(bg);skyAspect=paintRect.width/paintRect.height;
                skyLayer=Draw("Full-coverage painted panorama",bg,Vector2.zero,Vector2.one,-39).transform;
                UpdatePanorama();
            }
            var moon=MakeMask(128,(u,v)=>{
                float r=Mathf.Sqrt(u*u+v*v);
                float ring=Mathf.Clamp01(1-Mathf.Abs(r-.63f)*18f);
                return new Color(dusk.r*1.6f+.15f,dusk.g+.15f,dusk.b+.18f,ring*.8f+Mathf.Clamp01(1-r)*.16f);
            });
            if(!skyLayer)Draw("Distant eclipse halo",moon,Pixel(1030,240),new Vector2(8,8),-38);
            var ruin=MakeMask(256,(u,v)=>{
                float x=(u+1)*.5f,y=(v+1)*.5f;
                float cell=Mathf.Repeat(x*4,1)-.5f;
                bool arch=y<.57f?Mathf.Abs(cell)<.30f:Mathf.Sqrt(cell*cell+Mathf.Pow((y-.57f)*1.8f,2))<.30f;
                float edge=Mathf.Sin(x*97)*.025f+Mathf.Sin(x*31)*.035f;
                bool body=y<.86f+edge&&y>.02f&&!arch;
                return new Color(.06f,.035f,.08f,body ? .9f:0);
            });
            if(!skyLayer){Draw("Distant ruined arcade",ruin,Pixel(836,475),new Vector2(34,13),-32);Draw("Near ruined arcade",ruin,Pixel(730,670),new Vector2(28,9),-28).color=new Color(.64f,.65f,.83f,.70f);}
            var texture=MakeMask(256,(u,v)=>{
                float x=(u+1)*.5f,y=(v+1)*.5f;
                float row=Mathf.Floor(y*7), brick=Mathf.Repeat(x*12+(row%2)*.5f,1);
                float mortar=Mathf.Min(Mathf.Min(brick,1-brick),Mathf.Min(Mathf.Repeat(y*7,1),1-Mathf.Repeat(y*7,1)));
                float grain=Mathf.PerlinNoise(x*54,y*54)*.55f+Mathf.PerlinNoise(x*13,y*13)*.45f;
                Color c=Color.Lerp(stone*.72f,stone*1.34f,grain);
                if(mortar<.035f)c*=.55f;
                float fracture=Mathf.Abs(Mathf.Repeat(x*7+y*3+Mathf.PerlinNoise(x*12,y*8)*.75f,1)-.5f);if(fracture<.025f&&Mathf.PerlinNoise(x*8,y*7)>.53f)c*=.50f;
                if(Mathf.PerlinNoise(x*25,y*18)>.76f)c=Color.Lerp(c,room==3?new Color(.22f,.55f,.60f):new Color(.28f,.34f,.24f),.25f);

                c.a=1;return c;
            });
            Sprite doorArt=texture;
            var atlas=LoadLayer("EclipseRuinsDecor");
            if(atlas&&atlas.width==1024&&atlas.height==512)
            {
                doorArt=Sprite.Create(atlas,new Rect(0,256,256,256),new Vector2(.5f,16f/256f),256,0,SpriteMeshType.FullRect);
                ownedSprites.Add(doorArt);
            }
            foreach(var passage in EclipsePassage.All)
            {
                if(!passage.Includes(room))continue;
                Vector2 at=passage.Door(room);
                Draw("Branch passage",doorArt,Pixel(at.x,at.y),new Vector2(2.15f,2.8f),-7);
                Slab(texture,at.x-35,at.y+1,at.x+35,at.y+13,stone,"Door sill");
            }
            if(room>=5){BuildBranch(room,texture,stone);return;}
            float ground=room==1?775:727;
            // Real gaps in the lower route encourage jumps and connect to the upper terraces.
            float gapA=room==1?710:room==2?435:680;
            float gapB=room==1?1160:room==2?990:1410;
            Slab(texture,0,ground,gapA,941,stone,"West foundation");
            Slab(texture,gapA+100,ground,gapB,941,stone,"Central foundation");
            Slab(texture,gapB+100,ground,1672,941,stone,"East foundation");
            if(room==1)
            {
                Slab(texture,0,520,175,575,stone,"High west ledge");
                Slab(texture,215,465,430,490,stone,"Broken terrace");
                Ramp(texture,430,465,650,530,24,stone,"Broken rising causeway");
                Slab(texture,650,530,725,585,stone,"Upper arcade");
                Slab(texture,760,625,955,660,stone,"Suspended causeway");
                Ramp(texture,955,625,1100,500,45,stone,"Watchtower ascent");
                Slab(texture,1100,500,1240,555,stone,"Watch balcony");
                Slab(texture,1340,615,1540,653,stone,"Eastern landing");
            }
            else if(room==2)
            {
                Slab(texture,220,430,425,455,stone,"Shrine west balcony");
                Ramp(texture,425,430,640,480,28,stone,"Processional ramp");
                Slab(texture,640,480,705,535,stone,"Broken sanctuary");
                Slab(texture,805,594,975,620,stone,"Memory altar");
                Slab(texture,1040,475,1210,530,stone,"High shrine ledge");
                Ramp(texture,1210,475,1330,430,42,stone,"Warden bridge");
                Slab(texture,1330,430,1560,485,stone,"Warden gallery");
            }
            else if(room==3)
            {
                Slab(texture,180,420,385,445,stone,"Flooded ledge");
                Ramp(texture,385,420,590,470,36,stone,"Aqueduct ascent");
                Slab(texture,590,470,670,525,stone,"Aqueduct bridge");
                Slab(texture,770,585,945,620,stone,"Cistern landing");
                Slab(texture,1020,485,1215,540,stone,"Upper cistern");
                Ramp(texture,1215,485,1350,365,38,stone,"Crystal ascent");
                Slab(texture,1350,365,1485,420,stone,"Crystal balcony");
                Slab(texture,1300,585,1545,620,stone,"Exit terrace");
            }
            else
            {
                Slab(texture,150,410,370,435,stone,"Archive landing");
                Ramp(texture,370,410,565,460,42,stone,"Archive ascending gallery");
                Slab(texture,565,460,640,515,stone,"Broken shelves");
                Slab(texture,715,340,930,395,stone,"High archive");
                Slab(texture,1030,470,1190,525,stone,"Memory balcony");
                Ramp(texture,1190,470,1390,585,40,stone,"Collapsed reading hall");
                Slab(texture,1390,585,1490,620,stone,"Silent terrace");
            }
            BuildExpedition(room,texture,stone);
            BuildDecor(room,ground);
            var fog=MakeMask(128,(u,v)=>{float a=Mathf.Pow(Mathf.Clamp01(1-Mathf.Abs(v)),3)*Mathf.Clamp01(1-Mathf.Abs(u));a*=.45f+.55f*Mathf.PerlinNoise(u*3+7,v*2+5);return new Color(roomDetailColor.r,roomDetailColor.g,roomDetailColor.b,a*.38f);});
            for(int i=0;300+i*390<EndPixel;i++){Vector2 p=Pixel(300+i*390,720-i%2*260);fogOrigins.Add(p);fogLayers.Add(Draw("Drifting atmospheric mist",fog,p,new Vector2(16,3.5f),-12));}
            var lamp=MakeMask(128,(u,v)=>{
                float r=Mathf.Sqrt(u*u+v*v);
                return new Color(.90f,.45f,.52f,Mathf.Pow(Mathf.Clamp01(1-r),2)*.65f);
            });
            for(int i=0;110+i*240<EndPixel;i++)Draw("Ambient lantern haze",lamp,Pixel(110+i*240,ground-90-(i%3)*65),new Vector2(2.4f,3.8f),-10);
            // Door geometry is decorative; interactions remain on the ground-level route.
            var gate=MakeMask(128,(u,v)=>{
                float x=Mathf.Abs(u),y=(v+1)*.5f;
                float d=y<.65f?x:Mathf.Sqrt(x*x+Mathf.Pow((y-.65f)*2.8f,2));
                float a=Mathf.Clamp01(1-Mathf.Abs(d-.78f)*14);
                float inner=d<.72f?1f:0f;float ornament=Mathf.Abs(Mathf.Repeat(y*7,1)-.5f)<.04f ? .10f:0;
                float shine=Mathf.Clamp01(1-x)*Mathf.Sin(y*Mathf.PI);return new Color(.24f+shine*.38f,.12f+shine*.12f,.32f+shine*.30f,Mathf.Clamp01(a*.8f+inner*(.62f+ornament)));
            });
            Vector2 entry=EntryPixel(room),exit=ExitPixel(room);
            Draw("Entry gate",gate,Pixel(entry.x,entry.y-80),new Vector2(1.75f,3),-8);
            exitGate=Draw("Hidden exit gate",gate,Pixel(exit.x,exit.y-80),new Vector2(1.75f,3),-8);
            var gateAtlas=LoadLayer("EclipseRuinsDecor");if(gateAtlas&&gateAtlas.width==1024&&gateAtlas.height==512){var arch=Sprite.Create(gateAtlas,new Rect(0,256,256,256),new Vector2(.5f,16f/256f),256,0,SpriteMeshType.FullRect);ownedSprites.Add(arch);entryArch=Draw("Entrance carved arch",arch,Pixel(entry.x,entry.y),new Vector2(3.4f,3.9f),-7);exitArch=Draw("Hidden carved arch",arch,Pixel(exit.x,exit.y),new Vector2(3.4f,3.9f),-7);exitArch.enabled=false;}
            exitGate.enabled=false;
            var motes=MakeMask(32,(u,v)=>{float r=Mathf.Sqrt(u*u+v*v);return new Color(.85f,.72f,.94f,Mathf.Pow(Mathf.Clamp01(1-r),2));});
            var random=new System.Random(room*193);for(int i=0;i<70;i++){Vector2 p=Pixel((float)random.NextDouble()*EndPixel,(float)random.NextDouble()*800);float size=.045f+(float)random.NextDouble()*.12f;dustOrigins.Add(p);driftingDust.Add(Draw("Floating dust",motes,p,new Vector2(size,size),-3));}
        }
        GameObject crackedWall;
        public void RemoveCrackedWall(){if(crackedWall)crackedWall.SetActive(false);}
        void BuildBranch(int room,Sprite texture,Color stone)
        {
            Slab(texture,0,727,1640,941,stone,"Lower passage");
            if(room==5)
            {
                Slab(texture,440,625,625,657,stone,"Village steps");
                Slab(texture,735,525,930,565,stone,"Bell keeper balcony");
                Slab(texture,1030,430,1330,475,stone,"Belfry");
                Draw("Rest shrine",worldIcons.Get(WorldIcon.Checkpoint),Pixel(390,675),Vector2.one*1.4f,4);
            }
            else if(room==6)
            {
                Slab(texture,280,525,590,570,stone,"Cavern roof");
                Slab(texture,695,365,935,411,stone,"Mirror gallery");
                Slab(texture,1100,310,1430,354,stone,"Upper mirror chamber");
                var lift=Draw("Crystal lift",texture,Pixel(235,703),new Vector2(1.8f,.25f),-4);
                lift.gameObject.AddComponent<BoxCollider2D>();
                lift.gameObject.AddComponent<EclipseMovingPlatform>().Setup(Vector2.up*3.7f,4f);
                Draw("Flooded lower tunnel",texture,Pixel(625,692),new Vector2(8.3f,1.25f),9).color=new Color(.25f,.75f,.92f,.36f);
                Slab(texture,780,565,925,658,stone,"Low flooded crawlway");
                Slab(texture,980,540,1640,580,stone,"Vault ceiling");
                var seal=Draw("Fractured vault seal",texture,Pixel(1000,653.5f),new Vector2(.52f,147*Width/1672f),3);
                seal.color=new Color(.77f,.55f,.82f);seal.gameObject.AddComponent<BoxCollider2D>();crackedWall=seal.gameObject;
                AddAnchor(worldIcons.Get(WorldIcon.Grapple),1020,250);
            }
            else
            {
                Slab(texture,350,605,560,649,stone,"Guard balcony");
                Slab(texture,880,490,1020,525,stone,"Broken bridge pier");
                Slab(texture,1240,400,1510,438,stone,"Citadel battlements");
                for(int i=0;i<3;i++)
                {
                    var tread=Draw("Loose bridge stone",texture,Pixel(650+i*84,570-i*24),new Vector2(1.15f,.24f),-4);
                    tread.gameObject.AddComponent<BoxCollider2D>();
                    tread.gameObject.AddComponent<EclipseCrumblingFloor>();
                }
                AddAnchor(worldIcons.Get(WorldIcon.Grapple),1150,310);
            }
        }
        void BuildExpedition(int room,Sprite texture,Color stone)
        {
            var route=Route(room);
            var spike=MakeMask(128,(u,v)=>{
                float x=(u+1)*.5f,y=(v+1)*.5f;
                float tooth=1-Mathf.Abs(Mathf.Repeat(x*5,1)*2-1);
                return y<tooth?Color.Lerp(new Color(.16f,.045f,.09f),new Color(.95f,.32f,.43f),y):Color.clear;
            });
            var beacon=worldIcons.Get(WorldIcon.Checkpoint);
            for(int i=0;i<route.GetLength(0);i++)
            {
                int l=route[i,0],r=route[i,1],y=route[i,2],b=route[i,3];
                Slab(texture,l,y,r,b,stone,"Expedition terrace "+(i+1));
                if(i>0)
                {
                    int prev=route[i-1,1];
                    Draw("Abyss thorns",spike,Pixel((prev+l)*.5f,920),new Vector2((l-prev)/1672f*Width,.65f),-2);
                }
                // Spikes are visible at one edge, leaving a full safe landing zone.
                if(System.Array.IndexOf(ThornTerraces,i)>=0)
                {
                    float sx=r-30;
                    Draw("Crimson thorn trap",spike,Pixel(sx,y)+Vector2.up*.24f,new Vector2(.9f,.48f),5);
                }
            }
            // Optional ledges allow an alternate aerial route without changing the main path.
            Slab(texture,1770,route[0,2]-300,1900,route[0,2]-275,stone,"Overlook");
            Slab(texture,2030,route[1,2]-300,2150,route[1,2]-275,stone,"Upper bypass");
            Slab(texture,route[5,0],route[5,2]-225,route[5,1],route[5,2]-195,stone,"High bypass");
            // Moving platforms and grappling anchors complement the original route.
            var anchor=worldIcons.Get(WorldIcon.Grapple);
            for(int i=1;i<route.GetLength(0);i++)
            {
                if(i==8||i==10)
                {
                    // Three rings form a bidirectional crossing over the broken spans.
                    float height=Mathf.Min(route[i-1,2],route[i,2])-120;
                    for(int ring=1;ring<=3;ring++)
                    {
                        float across=Mathf.Lerp(route[i-1,1],route[i,0],ring*.25f);
                        AddAnchor(anchor,across,height-(ring==2?35:0));
                    }
                    continue;
                }
                if(i!=1&&i!=3&&i!=6)continue;
                float x=(route[i-1,1]+route[i,0])*.5f;
                float y=Mathf.Min(route[i-1,2],route[i,2]);
                AddAnchor(anchor,x,y-150);
            }
            AddAnchor(anchor,2480,route[4,2]-235);
            // Upper terraces are offset so a player can jump around the edge to reach the next tier.
            for(int i=0;i<3;i++)
            {
                int x=3650+i*690;
                int y=150-i*180-(room-1)*15;
                Slab(texture,x,y,x+160,y+28,stone,"Skyward terrace "+(i+1));
                Slab(texture,x+300,y-130,x+440,y-102,stone,"Suspended upper gallery "+(i+1));
                AddAnchor(anchor,x-100,y-55);
                AddAnchor(anchor,x+240,y-155);
                AddAnchor(anchor,x+500,y-180);
            }

            // An elevated bypass above the middle landing offers a second route.
            Slab(texture,route[8,1]-80,route[8,2]-225,route[8,1]+20,route[8,2]-195,stone,"Broken parapet");
            Slab(texture,route[9,0]-35,route[9,2]-225,route[9,0]+115,route[9,2]-195,stone,"Watchtower balcony");
            for(int i=2;i<=6;i+=4)
            {
                float x=(route[i-1,1]+route[i,0])*.5f;
                float y=i==2?Mathf.Max(route[i-1,2],route[i,2])+25:Mathf.Min(route[i-1,2],route[i,2])-150;
                Vector2 position=Pixel(x,y);
                var platform=Draw(i==2?"Ruin elevator":"Moving causeway",texture,position,new Vector2(.89f,.24f),-4);
                // Collider is sized in local units because the renderer already supplies the world scale.
                platform.gameObject.AddComponent<BoxCollider2D>().size=Vector2.one;
                platform.gameObject.AddComponent<EclipseMovingPlatform>().Setup(i==2?new Vector2(0,1.25f):new Vector2(2.1f,.15f),i==2?3.8f:3.2f);
            }
            // Off-route alcove above the midpoint, reached by turning back from the stepping stone.
            Slab(texture,2415,route[4,2]-195,2545,route[4,2]-150,stone,"Hidden reliquary alcove");
            checkpointBeacon=Draw("Expedition checkpoint",beacon,Pixel(CheckpointPixel(room).x,CheckpointPixel(room).y)+Vector2.up*.58f,new Vector2(.95f,.95f),4);
            checkpointBeacon.color=Color.white;
        }
        void AddAnchor(Sprite sprite,float x,float y)
        {
            var marker=Draw("Grapple anchor",sprite,Pixel(x,y),new Vector2(.8f,.8f),12);
            marker.gameObject.AddComponent<EclipseAnchor>();
            grappleMarkers.Add(marker);
            marker.enabled=false;
        }
        public bool TouchesThorn(Vector2 playerPosition)
        {
            if(roomIndex>=5)return false;
            var r=Route(roomIndex);
            foreach(int i in ThornTerraces)
            {
                Vector2 tip=Pixel(r[i,1]-30,r[i,2]);
                if(Mathf.Abs(playerPosition.x-tip.x)<.58f&&playerPosition.y>tip.y&&playerPosition.y<tip.y+1.10f)return true;
            }
            for(int i=1;i<r.GetLength(0);i++)
            {
                if(playerPosition.x>Pixel(r[i-1,1],0).x&&playerPosition.x<Pixel(r[i,0],0).x&&playerPosition.y<Pixel(0,920).y+.65f)return true;
            }
            return false;
        }
        void BuildDecor(int room,float ground)
        {
            var t=LoadLayer("EclipseRuinsDecor");if(!t||t.width!=1024||t.height!=512)return;
            var props=new Sprite[8];for(int i=0;i<8;i++){props[i]=Sprite.Create(t,new Rect(i%4*256,(1-i/4)*256,256,256),new Vector2(.5f,16f/256f),256,0,SpriteMeshType.FullRect);ownedSprites.Add(props[i]);}
            // All of these details are backgrounds, with no invisible collision.
            if(room==1){Decor(props[0],540,ground,4.5f,4.5f);Decor(props[6],195,ground,2.2f,1.75f);Decor(props[1],890,ground,3.4f,4.8f);Decor(props[4],305,465,3.1f,1.55f);Decor(props[7],665,530,2.5f,3.1f);}
            else if(room==2){Decor(props[1],335,ground,3.4f,4.5f);Decor(props[0],690,ground,4.3f,4.3f);Decor(props[4],860,594,3.1f,1.4f);Decor(props[6],1220,ground,2.4f,1.9f);Decor(props[7],1390,430,2.6f,3f);}
            else if(room==3){Decor(props[2],260,ground,2.8f,2.8f);Decor(props[2],850,ground,3.2f,3.2f);Decor(props[1],1130,ground,3.1f,4.5f);Decor(props[4],855,585,3.2f,1.4f);Decor(props[2],1390,585,1.9f,2.0f);}
            else{Decor(props[3],230,ground,4.5f,4.8f);Decor(props[3],890,ground,4.0f,4.4f);Decor(props[4],820,340,3f,1.3f);Decor(props[6],1460,ground,2.2f,1.8f);Decor(props[7],1100,470,2.2f,2.8f);}
            for(int i=0;i<3;i++)Decor(props[5],260+i*475,ground-100,1.7f,2.3f);
            var route=Route(room);
            for(int i=0;i<route.GetLength(0);i++)
            {
                // Leave the final terrace clear: props[0] is the same carved arch as the real gate.
                if(i==3||i==4||i==route.GetLength(0)-1)continue;
                int x=(route[i,0]+route[i,1])/2,y=route[i,2];
                Decor(props[(room+i)%4],x,y,2.8f,3.4f);
                if(i%2==0)Decor(props[5],x-35,y-90,1.3f,2f);
            }
        }
        void Decor(Sprite sprite,float x,float y,float width,float height)
        {
            Vector2 position=Pixel(x,y);
            Vector2 entry=EntryPixel(roomIndex),exit=ExitPixel(roomIndex);
            Vector2 entryWorld=Pixel(entry.x,entry.y),exitWorld=Pixel(exit.x,exit.y);
            // Keep the gate silhouette clear even if a future decoration is placed nearby.
            float clearance=width*.5f+1.7f;
            if((Mathf.Abs(position.x-entryWorld.x)<clearance&&Mathf.Abs(position.y-entryWorld.y)<height+3.9f)
                ||(Mathf.Abs(position.x-exitWorld.x)<clearance&&Mathf.Abs(position.y-exitWorld.y)<height+3.9f))return;
            Draw("Painted environment prop",sprite,position,new Vector2(width,height),-7);
        }
        void Ramp(Sprite texture,float x1,float y1,float x2,float y2,float depth,Color stone,string label)
        {
            float top=Mathf.Min(y1,y2),bottom=Mathf.Max(y1,y2)+depth;
            Sprite surface=MakeMask(192,(u,v)=>{float x=(u+1)*.5f,y=bottom-(v+1)*.5f*(bottom-top);float edge=Mathf.Lerp(y1,y2,x);if(y<edge||y>edge+depth)return Color.clear;float strip=(y-edge)/depth;Color c=texture.texture.GetPixelBilinear(x,1-strip);if(strip<.12f)c=Color.Lerp(c,roomDetailColor,.65f);return c;});
            Vector2 a=Pixel(x1,top),b=Pixel(x2,bottom);Draw(label,surface,(a+b)*.5f,new Vector2(b.x-a.x,a.y-b.y),-5);
            Solid(label+" collider",new Vector2(x1,y1),new Vector2(x2,y2),new Vector2(x2,y2+depth),new Vector2(x1,y1+depth));
        }
        void Slab(Sprite texture,float x1,float top,float x2,float bottom,Color stone,string label)
        {
            Vector2 a=Pixel(x1,top),b=Pixel(x2,bottom);
            float width=b.x-a.x,height=a.y-b.y;
            var masonry=Draw(label,texture,(a+b)*.5f,new Vector2(2.8f,1.65f),-5);
            masonry.drawMode=SpriteDrawMode.Tiled;
            masonry.size=new Vector2(width/2.8f,height/1.65f);
            // A continuous lit coping and underside shadow distinguish solid foreground from scenery.
            var rim=Draw(label+" carved cornice",texture,Pixel((x1+x2)*.5f,top+3),new Vector2(width,.11f),-4);
            rim.color=Color.Lerp(Color.white,roomDetailColor,.22f)*1.40f;
            var shadow=Draw(label+" underside",texture,Pixel((x1+x2)*.5f,bottom-3),new Vector2(width,.10f),-4);
            shadow.color=new Color(.43f,.35f,.48f);
            bool oneWay=bottom-top<=75&&!label.Contains("Door sill")&&!label.Contains("Vault ceiling")&&!label.Contains("crawlway");
            if(oneWay)
            {
                var g=new GameObject(label+" one-way surface");g.transform.SetParent(transform,false);
                g.layer=8;g.transform.position=new Vector3((a.x+b.x)*.5f,a.y-.09f,0);
                var collider=g.AddComponent<BoxCollider2D>();collider.size=new Vector2(width,.18f);
                var effector=g.AddComponent<PlatformEffector2D>();effector.useOneWay=true;effector.useOneWayGrouping=true;effector.surfaceArc=160;
                collider.usedByEffector=true;
            }
            else Solid(label+" collider",new Vector2(x1,top),new Vector2(x2,top),new Vector2(x2,bottom),new Vector2(x1,bottom));
        }
        Texture2D LoadLayer(string name)
        {
            var bytes=Resources.Load<TextAsset>("Eclipse/"+name);
            if (!bytes) return null;
            var t=new Texture2D(2,2,TextureFormat.RGBA32,false);
            if(!ImageConversion.LoadImage(t,bytes.bytes,false)){Destroy(t);return null;}
            t.filterMode=FilterMode.Bilinear;t.wrapMode=TextureWrapMode.Clamp;
            ownedTextures.Add(t);return t;
        }
        public void Focus(Transform actor){focus=actor;UpdateMasks();}
        public static Vector2 Pixel(float x,float y)=>new Vector2((x/1672f-.5f)*Width,Floor+(775-y)*Height/941f);
        sealed class ChestView
        {
            public int id;
            public Vector2 position;
            public bool opened,claimed,needsLight,discovered;
            public float reveal,starAge;
            public SpriteRenderer box,reward;
        }
        readonly List<ChestView> chests=new List<ChestView>();
        Sprite chestClosed,chestOpen,starSprite;
        public static Vector2 MainChestPixel=>new Vector2(95,520);
        public static int SecretChestCount=>14;
        public static int ChestStars(int id)=>id==0?1:id%3==0?2:1;
        public static int ChestEnergy(int id)=>id==0?0:id%3==0?35:20;
        bool lanternActive;
        float lanternBlend;
        int roomIndex;
        Vector2 MemoryPoint=>roomIndex==4?Pixel(825,340):Pixel(855,594);
        SpriteRenderer memoryMarker;
        public void SetLantern(bool active,bool reveal)
        {
            lanternActive=active;
            if(reveal&&!memoryMarker)
            {
                var sprite=worldIcons.Get(WorldIcon.Memory);
                memoryMarker=Draw("Hidden memory crystal",sprite,MemoryPoint+Vector2.up*.55f,new Vector2(.95f,.95f),16);
            }
            if(memoryMarker)memoryMarker.enabled=reveal;
        }
        public void ConfigureChests(int room,bool mainOpened,bool mainClaimed,int openedMask,int claimedMask)
        {
            var t=LoadLayer("BlackChestReward");
            if(!t||t.width!=768||t.height!=256){Debug.LogWarning("Black chest artwork missing.");return;}
            chestClosed=Sprite.Create(t,new Rect(0,0,256,256),new Vector2(.5f,16f/256f),90f,0,SpriteMeshType.FullRect);
            chestOpen=Sprite.Create(t,new Rect(256,0,256,256),new Vector2(.5f,16f/256f),90f,0,SpriteMeshType.FullRect);
            starSprite=Sprite.Create(t,new Rect(512,0,256,256),new Vector2(.5f,.5f),256f,0,SpriteMeshType.FullRect);
            ownedSprites.Add(chestClosed);ownedSprites.Add(chestOpen);ownedSprites.Add(starSprite);
            if(room>=5){if(room==6)AddSecret(13,new Vector2(1350,727),false,openedMask,claimedMask);if(room==7)AddSecret(14,new Vector2(965,490),false,openedMask,claimedMask);return;}
            if(room==1)AddChest(0,MainChestPixel,false,mainOpened,mainClaimed);
            int first=(room-1)*3+1;
            var route=Route(room);
            Vector2 high=room==1?new Vector2(680,530):room==2?new Vector2(665,480):room==3?new Vector2(1460,365):new Vector2(610,460);
            AddSecret(first,high,false,openedMask,claimedMask);
            AddSecret(first+1,new Vector2(2480,route[4,2]-195),false,openedMask,claimedMask);
            AddSecret(first+2,new Vector2((route[5,0]+route[5,1])*.5f,route[5,2]-225),true,openedMask,claimedMask);
        }
        void AddSecret(int id,Vector2 pixel,bool needsLight,int openedMask,int claimedMask)
        {
            int flag=1<<(id-1);
            AddChest(id,pixel,needsLight,(openedMask&flag)!=0,(claimedMask&flag)!=0);
        }
        void AddChest(int id,Vector2 pixel,bool needsLight,bool opened,bool claimed)
        {
            Vector2 position=Pixel(pixel.x,pixel.y);
            var c=new ChestView{id=id,position=position,opened=opened,claimed=claimed,needsLight=needsLight,discovered=opened};
            c.box=Draw(id==0?"Moon Seal reliquary":"Hidden reliquary "+id,opened?chestOpen:chestClosed,position,new Vector2(.26f,.26f),2);
            c.reward=Draw("Reliquary reward "+id,starSprite,position+Vector2.up*.65f,Vector2.one,16);
            c.box.enabled=c.reward.enabled=false;
            chests.Add(c);
        }
        public void SetChestState(int id,bool opened,bool claimed)
        {
            foreach(var c in chests)
            {
                if(c.id!=id)continue;
                if(opened&&!c.opened)c.starAge=0;
                c.opened=opened;c.claimed=claimed;c.discovered|=opened;
                c.box.sprite=opened?chestOpen:chestClosed;
                if(claimed)c.reward.enabled=false;
                break;
            }
        }
        bool ChestInSight(ChestView c,float distance)
        {
            return focus&&Vector2.Distance(focus.position,c.position+Vector2.up*.4f)<distance
                &&!Physics2D.Linecast(focus.position,c.position+Vector2.up*.4f,1<<0);
        }
        public int NearbyChest()
        {
            foreach(var c in chests)
                if(!c.claimed&&c.discovered&&ChestInSight(c,1.35f))return c.id;
            return -1;
        }
        public bool NearbySealedChest()
        {
            foreach(var c in chests)
                if(c.needsLight&&!c.discovered&&ChestInSight(c,1.3f))return true;
            return false;
        }
        void UpdateChests()
        {
            foreach(var c in chests)
            {
                if(!c.discovered&&ChestInSight(c,c.needsLight?2.15f:1.85f)&&(!c.needsLight||lanternActive))c.discovered=true;
                float target=c.discovered&&ChestInSight(c,2.8f)?1:0;
                c.reveal=Mathf.MoveTowards(c.reveal,target,Time.deltaTime*5f);
                c.box.enabled=c.reveal>.01f;c.box.color=new Color(1,1,1,c.reveal);
                c.reward.enabled=c.opened&&!c.claimed&&c.reveal>.01f;
                if(c.reward.enabled)
                {
                    c.starAge+=Time.deltaTime;
                    float rise=Mathf.SmoothStep(0,1,Mathf.Clamp01(c.starAge/.65f));
                    c.reward.transform.position=c.position+Vector2.up*(.6f+rise*.65f+Mathf.Sin(c.starAge*3)*.10f);
                    float size=.46f+.06f*Mathf.Sin(c.starAge*4);
                    c.reward.transform.localScale=new Vector3(size,size,1);
                    c.reward.color=new Color(1,1,1,Mathf.Clamp01(c.starAge*4)*c.reveal);
                }
            }
        }
        void Solid(string label,params Vector2[] pixels)
        {
            var g=new GameObject(label);g.transform.SetParent(transform,false);
            var polygon=g.AddComponent<PolygonCollider2D>();
            var points=new Vector2[pixels.Length];
            for(int i=0;i<points.Length;i++)points[i]=Pixel(pixels[i].x,pixels[i].y);
            polygon.points=points;
        }
        void Wall(float x)
        {
            var g=new GameObject("Room boundary");g.transform.SetParent(transform,false);
            float top=Pixel(0,SkyTopPixel-300).y,bottom=Pixel(0,1100).y;
            g.transform.position=new Vector3(x,(top+bottom)*.5f,0);
            g.AddComponent<BoxCollider2D>().size=new Vector2(.15f,top-bottom);
        }
        SpriteRenderer Draw(string name,Sprite sprite,Vector2 position,Vector2 scale,int order)
        {
            var g=new GameObject(name);g.transform.SetParent(transform,false);
            g.transform.position=position;g.transform.localScale=new Vector3(scale.x,scale.y,1);
            var sr=g.AddComponent<SpriteRenderer>();sr.sprite=sprite;sr.sortingOrder=order;
            if(material)sr.sharedMaterial=material;
            return sr;
        }
        Sprite MakeMask(int n,System.Func<float,float,Color> sample)
        {
            var t=new Texture2D(n,n,TextureFormat.RGBA32,false);
            var pixels=new Color32[n*n];
            for(int y=0;y<n;y++)for(int x=0;x<n;x++)pixels[y*n+x]=sample(x/(n-1f)*2-1,y/(n-1f)*2-1);
            t.SetPixels32(pixels);t.filterMode=FilterMode.Bilinear;t.wrapMode=TextureWrapMode.Clamp;t.Apply();
            var s=Sprite.Create(t,new Rect(0,0,n,n),new Vector2(.5f,.5f),n);
            ownedTextures.Add(t);ownedSprites.Add(s);return s;
        }
        void LateUpdate(){
            UpdatePanorama();
            for(int i=0;i<fogLayers.Count;i++){var sr=fogLayers[i];if(sr)sr.transform.position=fogOrigins[i]+new Vector2(Mathf.Sin(Time.time*.17f+i)*2.1f,Mathf.Sin(Time.time*.23f+i)*.35f);}
            for(int i=0;i<driftingDust.Count;i++){var sr=driftingDust[i];if(!sr)continue;float t=Time.time*.48f+i*1.7f;sr.transform.position=dustOrigins[i]+new Vector2(Mathf.Sin(t)*.48f,Mathf.Cos(t*.7f)*.30f);sr.color=new Color(1,1,1,.38f+.22f*Mathf.Sin(t));}
            if(focus)UpdateChests();
            lanternBlend=Mathf.MoveTowards(lanternBlend,lanternActive?1f:0f,Time.deltaTime*4f);
            if(memoryMarker&&memoryMarker.enabled)memoryMarker.transform.position=MemoryPoint+Vector2.up*(.55f+.09f*Mathf.Sin(Time.time*3f));
            UpdateMasks();
        }
        // Cover the entire viewport, including during camera shakes, zoom and aspect-ratio changes.
        // Use the image's true aspect ratio once; Sprite.Create already incorporates it.
        void UpdatePanorama()
        {
            if(!view||!skyLayer)return;
            float h=view.orthographicSize*2f,w=h*view.aspect;
            float width=Mathf.Max(w*1.22f,h*skyAspect*1.22f);
            float height=width/skyAspect;
            float xProgress=Mathf.InverseLerp(LeftBound,RightBound,view.transform.position.x);
            float yProgress=Mathf.InverseLerp(Pixel(0,1000).y,Pixel(0,SkyTopPixel).y,view.transform.position.y);
            // Limited parallax travel uses only overscan, so no image edge can enter the camera view.
            float shiftX=(.5f-xProgress)*(width-w)*.82f;
            float shiftY=(.5f-yProgress)*(height-h)*.82f;
            skyLayer.position=new Vector3(view.transform.position.x+shiftX,view.transform.position.y+shiftY,0);
            skyLayer.localScale=new Vector3(width,width,1);
        }
        void UpdateMasks()
        {
            if(!view||!focus)return;
            if(exitGate){float target=Vector2.Distance(focus.position,exitGate.transform.position)<4.0f?1:0;gateReveal=Mathf.MoveTowards(gateReveal,target,Time.deltaTime*3f);exitGate.enabled=gateReveal>.01f;exitGate.color=new Color(1,1,1,gateReveal);if(exitArch){exitArch.enabled=exitGate.enabled;exitArch.color=exitGate.color;}}
            darkness.position=new Vector3(focus.position.x,focus.position.y+.30f,0);
            float h=view.orthographicSize*2;
            float w=h*view.aspect;
            float expansion=Mathf.Lerp(1f,1.85f,lanternBlend);
            darkness.localScale=new Vector3(Mathf.Max(18,w*2.0f)*expansion,Mathf.Max(15,h*2.0f)*expansion,1);
            edgeShade.position=new Vector3(view.transform.position.x,view.transform.position.y,0);
            edgeShade.localScale=new Vector3(w*1.01f,h*1.01f,1);
        }
        void OnDestroy()
        {
            foreach(var s in ownedSprites)if(s)Destroy(s);
            foreach(var t in ownedTextures)if(t)Destroy(t);
        }
    }
}
