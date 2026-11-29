using UnityEngine;
using System.Collections.Generic;

namespace Eclipse
{
    [DefaultExecutionOrder(110)]
    public sealed class EclipseIllustratedLevel : MonoBehaviour
    {
        const float Width=14.5f, Height=14.5f*941f/1672f;
        const float Floor=-2.5f;
        Camera view;
        Transform focus, darkness, edgeShade;
        Material material;
        Sprite artSprite;
        readonly List<Sprite> ownedSprites=new List<Sprite>();
        readonly List<Texture2D> ownedTextures=new List<Texture2D>();
        public void Build(Camera camera, Material shared)
        {
            view=camera; material=shared;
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
                artSprite=Sprite.Create(illustration,new Rect(0,0,illustration.width,illustration.height),new Vector2(.5f,.5f),illustration.width/Width);
                ownedSprites.Add(artSprite);
                var art=Draw("Crimson forest illustration",artSprite,Pixel(836,470.5f),Vector2.one,-20);
                art.transform.SetParent(transform,true);
            }
            else Debug.LogError("CrimsonForest artwork is missing from Resources/Eclipse.");

            // Collision surfaces trace the visible top edges of the painted branches.
            Surface("Forest floor",false,new Vector2(0,775),new Vector2(1672,775));
            Surface("Lower branch",true,new Vector2(43,513),new Vector2(105,521),new Vector2(258,520),new Vector2(329,520),new Vector2(376,531));
            Surface("Middle branch",true,new Vector2(40,377),new Vector2(104,384),new Vector2(270,383),new Vector2(335,389));
            Surface("Upper branch",true,new Vector2(40,236),new Vector2(107,244),new Vector2(268,244),new Vector2(335,251));
            // The trunk is scenery, not a wall, so the player can cross to the slope.
            Surface("Descending branch",true,new Vector2(333,520),new Vector2(403,542),new Vector2(480,576),new Vector2(565,593),new Vector2(650,615),new Vector2(730,653),new Vector2(815,704),new Vector2(900,741),new Vector2(1000,767),new Vector2(1080,775));
            Wall(-7.28f); Wall(7.28f);

            var spot=MakeMask(256,(u,v)=>{
                float r=Mathf.Sqrt(u*u+v*v);
                float a=Mathf.SmoothStep(0,.91f,Mathf.Clamp01((r-.16f)/.66f));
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
        public void Focus(Transform actor){focus=actor;UpdateMasks();}
        static Vector2 Pixel(float x,float y)=>new Vector2((x/1672f-.5f)*Width,Floor+(775-y)*Height/941f);
        void Surface(string label,bool oneWay,params Vector2[] pixels)
        {
            var g=new GameObject(label);g.transform.SetParent(transform,false);
            var edge=g.AddComponent<EdgeCollider2D>();
            var points=new Vector2[pixels.Length];
            for(int i=0;i<points.Length;i++)points[i]=Pixel(pixels[i].x,pixels[i].y);
            edge.points=points;
            if(oneWay)
            {
                var effector=g.AddComponent<PlatformEffector2D>();
                effector.useOneWay=true;effector.surfaceArc=150;
                edge.usedByEffector=true;
            }
        }
        void Wall(float x)
        {
            var g=new GameObject("Room boundary");g.transform.SetParent(transform,false);
            g.transform.position=new Vector3(x,.2f,0);
            g.AddComponent<BoxCollider2D>().size=new Vector2(.15f,12);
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
        void LateUpdate(){UpdateMasks();}
        void UpdateMasks()
        {
            if(!view||!focus)return;
            darkness.position=new Vector3(focus.position.x,focus.position.y+.30f,0);
            float h=view.orthographicSize*2;
            float w=h*view.aspect;
            darkness.localScale=new Vector3(Mathf.Max(18,w*2.3f),Mathf.Max(15,h*2.3f),1);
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
