using UnityEngine;
using System.Collections.Generic;

namespace Eclipse
{
    [DefaultExecutionOrder(110)]
    public sealed class EclipseIllustratedLevel : MonoBehaviour
    {
        public const float Width=30f, Height=Width*941f/1672f;
        public const float Floor=-2.5f;
        Camera view;
        Transform focus, darkness, edgeShade, skyLayer;
        Vector2 skyOrigin;
        Material material;
        Sprite artSprite;
        readonly List<Sprite> ownedSprites=new List<Sprite>();
        readonly List<Texture2D> ownedTextures=new List<Texture2D>();
        public void Build(Camera camera, Material shared, int room=1)
        {
            view=camera; material=shared;
            if(room==2)
            {
                var shrine=LoadLayer("CrimsonShrine");
                if(shrine)
                {
                    var sprite=Sprite.Create(shrine,new Rect(0,0,shrine.width,shrine.height),new Vector2(.5f,.5f),shrine.width/Width);
                    ownedSprites.Add(sprite);
                    Draw("Ruined shrine illustration",sprite,Pixel(836,470.5f),Vector2.one,-20);
                }
                else Debug.LogError("CrimsonShrine artwork missing.");
                Solid("Shrine floor",new Vector2(0,727),new Vector2(1672,727),new Vector2(1672,941),new Vector2(0,941));
                Solid("Shrine step 1",new Vector2(777,594),new Vector2(975,594),new Vector2(975,633),new Vector2(777,633));
                Solid("Shrine step 2",new Vector2(997,512),new Vector2(1203,512),new Vector2(1203,550),new Vector2(997,550));
                Solid("Shrine step 3",new Vector2(1249,423),new Vector2(1473,423),new Vector2(1473,466),new Vector2(1249,466));
            }
            else
            {
            // Load the raw JPEG as a TextAsset: independent of Unity texture importer settings.
            var bytes = Resources.Load<TextAsset>("Eclipse/CrimsonForestArtwork");
            Texture2D illustration = null;
            if (bytes)
            {
                illustration = new Texture2D(2,2,TextureFormat.RGBA32,false);
                if (ImageConversion.LoadImage(illustration,bytes.bytes,false))
                {
                    illustration.filterMode = FilterMode.Bilinear;
                    illustration.wrapMode = TextureWrapMode.Clamp;
                    ownedTextures.Add(illustration);
                }
                else { Destroy(illustration); illustration=null; }
            }
            if (!illustration) illustration=Resources.Load<Texture2D>("Eclipse/CrimsonForest");
            if (!illustration)
            {
                var importedSprite=Resources.Load<Sprite>("Eclipse/CrimsonForest");
                if (importedSprite) illustration=importedSprite.texture;
            }
            if(illustration)
            {
                var alphaMask = LoadLayer("CrimsonForestMask");
                var skyTexture = LoadLayer("CrimsonForestSky");
                if (alphaMask && skyTexture && alphaMask.width == illustration.width && alphaMask.height == illustration.height)
                {
                    // Apply the authored mask to a new texture; never move the collision-aligned art.
                    var colors = illustration.GetPixels32();
                    // Restore the painted root behind the old baked-in chest before drawing the small interactive sprite.
                    ErasePaintedChest(colors,illustration.width,illustration.height);
                    var alpha = alphaMask.GetPixels32();
                    for(int i=0;i<colors.Length;i++) colors[i].a=alpha[i].r;
                    var foreground = new Texture2D(illustration.width,illustration.height,TextureFormat.RGBA32,false);
                    foreground.SetPixels32(colors); foreground.Apply();
                    foreground.filterMode=FilterMode.Bilinear; foreground.wrapMode=TextureWrapMode.Clamp;
                    ownedTextures.Add(foreground); illustration=foreground;
                    var skySprite=Sprite.Create(skyTexture,new Rect(0,0,skyTexture.width,skyTexture.height),new Vector2(.5f,.5f),skyTexture.width/Width);
                    ownedSprites.Add(skySprite);
                    skyOrigin=Pixel(836,470.5f);
                    skyLayer=Draw("Distant sky and blood moon",skySprite,skyOrigin,new Vector2(1.35f,1.35f),-30).transform;
                }
                artSprite=Sprite.Create(illustration,new Rect(0,0,illustration.width,illustration.height),new Vector2(.5f,.5f),illustration.width/Width);
                ownedSprites.Add(artSprite);
                var art=Draw("Crimson forest illustration",artSprite,Pixel(836,470.5f),Vector2.one,-20);
                art.transform.SetParent(transform,true);
            }
            else Debug.LogError("CrimsonForest artwork is missing from Resources/Eclipse.");

            // Solid polygons trace both the upper and lower edges of each painted limb.
            // No platform effectors: a jump from beneath must hit the underside.
            Solid("Forest floor",new Vector2(0,775),new Vector2(1672,775),new Vector2(1672,941),new Vector2(0,941));
            // The walkable lower limb and ramp form one solid polygon: no seam to snag at the join.
            Solid("Lower limb and descending branch",new Vector2(43,513),new Vector2(105,521),new Vector2(258,520),new Vector2(329,520),
                new Vector2(403,542),new Vector2(480,576),new Vector2(565,593),new Vector2(650,615),new Vector2(730,653),new Vector2(815,704),new Vector2(900,741),new Vector2(1000,767),new Vector2(1080,775),
                new Vector2(900,790),new Vector2(815,745),new Vector2(730,698),new Vector2(650,656),new Vector2(565,630),new Vector2(480,614),new Vector2(403,583),new Vector2(329,552),new Vector2(258,548),new Vector2(105,544),new Vector2(65,530));
            Solid("Middle branch",new Vector2(40,377),new Vector2(104,384),new Vector2(270,383),new Vector2(335,389),
                new Vector2(335,414),new Vector2(270,410),new Vector2(104,407),new Vector2(64,393));
            Solid("Upper branch",new Vector2(40,236),new Vector2(107,244),new Vector2(268,244),new Vector2(335,251),
                new Vector2(335,278),new Vector2(268,269),new Vector2(107,267),new Vector2(63,250));
            }
            Wall(-Width*.5f); Wall(Width*.5f);
            gameObject.AddComponent<EclipseCrowFlock>().Build(camera, material);

            var spot=MakeMask(256,(u,v)=>{
                float r=Mathf.Sqrt(u*u+v*v);
                float a=Mathf.SmoothStep(0,.86f,Mathf.Clamp01((r-.08f)/.42f));
                return new Color(.018f,.004f,.013f,a);
            });
            darkness=Draw("Player-centered darkness",spot,Vector2.zero,new Vector2(18,15),25).transform;
            var frame=MakeMask(256,(u,v)=>{
                float vertical=Mathf.SmoothStep(0,.99f,Mathf.Clamp01((Mathf.Abs(v)-.49f)/.48f));
                float side=Mathf.SmoothStep(0,.55f,Mathf.Clamp01((Mathf.Abs(u)-.75f)/.25f));
                return new Color(0,0,0,1-(1-vertical)*(1-side));
            });
            edgeShade=Draw("Black cinematic frame",frame,Vector2.zero,Vector2.one,26).transform;
        }
        static void ErasePaintedChest(Color32[] pixels,int w,int h)
        {
            if(w!=1672||h!=941)return;
            var original=(Color32[])pixels.Clone();
            for(int y=708;y<779;y++)for(int x=263;x<373;x++)
            {
                float f=Mathf.Clamp01(Mathf.Min(Mathf.Min(x-263,372-x),Mathf.Min(y-708,778-y))/6f);
                int pos=(h-1-y)*w+x;
                int sample=(h-1-y)*w+Mathf.Clamp(390+(x-263),0,w-1);
                pixels[pos]=Color32.Lerp(original[pos],original[sample],f);
            }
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
        SpriteRenderer chestRenderer, rewardStar;
        Sprite chestClosed,chestOpen,starSprite;
        float starAge;
        bool lanternActive;
        float lanternBlend;
        SpriteRenderer memoryMarker;
        public void SetLantern(bool active,bool reveal)
        {
            lanternActive=active;
            if(reveal&&!memoryMarker)
            {
                var sprite=MakeMask(64,(u,v)=>{float r=Mathf.Abs(u)+Mathf.Abs(v);return new Color(.67f,.86f,1f,Mathf.Clamp01((.85f-r)*3f));});
                memoryMarker=Draw("Hidden memory crystal",sprite,Pixel(855,594)+Vector2.up*.55f,new Vector2(.55f,.75f),16);
            }
            if(memoryMarker)memoryMarker.enabled=reveal;
        }
        public void ShowChest(bool opened,bool claimed)
        {
            if(!chestRenderer)
            {
                var t=LoadLayer("BlackChestReward");
                if(!t||t.width!=768||t.height!=256){Debug.LogWarning("Black chest artwork missing.");return;}
                chestClosed=Sprite.Create(t,new Rect(0,0,256,256),new Vector2(.5f,16f/256f),90f,0,SpriteMeshType.FullRect);
                chestOpen=Sprite.Create(t,new Rect(256,0,256,256),new Vector2(.5f,16f/256f),90f,0,SpriteMeshType.FullRect);
                starSprite=Sprite.Create(t,new Rect(512,0,256,256),new Vector2(.5f,.5f),256f,0,SpriteMeshType.FullRect);
                ownedSprites.Add(chestClosed);ownedSprites.Add(chestOpen);ownedSprites.Add(starSprite);
                chestRenderer=Draw("Black wooden treasure chest",chestClosed,Pixel(316,778),new Vector2(.26f,.26f),-16);
                rewardStar=Draw("Character exchange star",starSprite,Pixel(316,775)+Vector2.up*.65f,Vector2.one,16);
                rewardStar.enabled=false;
            }
            chestRenderer.sprite=opened?chestOpen:chestClosed;
            bool reveal=opened&&!claimed;
            if(reveal&&!rewardStar.enabled)starAge=0;
            rewardStar.enabled=reveal;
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
            g.transform.position=new Vector3(x,Floor+Height*.5f,0);
            g.AddComponent<BoxCollider2D>().size=new Vector2(.15f,Height*1.5f);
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
            if(view && skyLayer) skyLayer.position=new Vector3(skyOrigin.x+view.transform.position.x*.66f,skyOrigin.y+(view.transform.position.y-skyOrigin.y)*.55f,0);
            if(rewardStar&&rewardStar.enabled)
            {
                starAge+=Time.deltaTime;
                float rise=Mathf.SmoothStep(0,1,Mathf.Clamp01(starAge/.65f));
                rewardStar.transform.position=Pixel(316,775)+Vector2.up*( .60f+rise*.65f+Mathf.Sin(starAge*3)*.10f);
                float size=.46f+.06f*Mathf.Sin(starAge*4);
                rewardStar.transform.localScale=new Vector3(size,size,1);
                rewardStar.color=new Color(1,1,1,Mathf.Clamp01(starAge*4));
            }
            lanternBlend=Mathf.MoveTowards(lanternBlend,lanternActive?1f:0f,Time.deltaTime*4f);
            if(memoryMarker&&memoryMarker.enabled)memoryMarker.transform.position=Pixel(855,594)+Vector2.up*(.55f+.09f*Mathf.Sin(Time.time*3f));
            UpdateMasks();
        }
        void UpdateMasks()
        {
            if(!view||!focus)return;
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
