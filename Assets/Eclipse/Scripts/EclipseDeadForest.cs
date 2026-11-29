using UnityEngine;
using System.Collections.Generic;

namespace Eclipse
{
    // Original procedural scenery. Decorative sprites never participate in physics.
    [DefaultExecutionOrder(100)]
    public sealed class EclipseDeadForest : MonoBehaviour
    {
        Camera view;
        Material material;
        Transform sky, far, middle, near;
        Sprite[] birds;
        readonly List<Sprite> sprites = new List<Sprite>();
        readonly List<Texture2D> textures = new List<Texture2D>();
        readonly List<Crow> crows = new List<Crow>();
        System.Random rng = new System.Random(214);
        struct Crow { public SpriteRenderer renderer; public float phase, speed, height, direction, offset, scale; }
        float Range(float a,float b) => Mathf.Lerp(a,b,(float)rng.NextDouble());

        public void Build(Camera camera, Sprite square, Material shared)
        {
            view=camera; material=shared;
            sky=Layer("Crimson sky"); far=Layer("Distant dead forest");
            middle=Layer("Twisted forest"); near=Layer("Black thorn trees");
            var gradient=Make(256,256,(x,y)=>{
                float t=y/255f;
                Color c=t<.52f?Color.Lerp(new Color(.12f,.019f,.055f),new Color(.48f,.095f,.19f),t/.52f):
                    Color.Lerp(new Color(.48f,.095f,.19f),new Color(.09f,.012f,.04f),(t-.52f)/.48f);
                float cloud=Mathf.PerlinNoise(x*.019f,y*.034f)*.7f+Mathf.PerlinNoise(x*.037f,y*.011f)*.3f;
                return Color.Lerp(c,new Color(.11f,.025f,.055f),Mathf.SmoothStep(0,.46f,cloud-.57f));
            });
            Draw(sky,"Blood dusk",gradient,Vector2.zero,new Vector2(70,22),Color.white,-30);
            var halo=Make(128,128,(x,y)=>{
                float d=Vector2.Distance(new Vector2(x,y),new Vector2(63.5f,63.5f))/63.5f;
                return new Color(.96f,.12f,.25f,Mathf.Pow(Mathf.Clamp01(1-d),2)*.62f);
            });
            Draw(sky,"Red moon halo",halo,new Vector2(3.4f,2.6f),new Vector2(8.2f,8.2f),Color.white,-28);
            var moon=Make(192,192,(x,y)=>{
                float d=Vector2.Distance(new Vector2(x,y),new Vector2(95.5f,95.5f));
                float noise=Mathf.PerlinNoise(x*.055f,y*.055f)*.55f+Mathf.PerlinNoise(x*.13f,y*.13f)*.45f;
                Color c=Color.Lerp(new Color(.48f,.025f,.08f),new Color(1,.35f,.39f),noise);
                c=Color.Lerp(c,new Color(1,.43f,.40f),Mathf.Clamp01((d-84)/10)*.75f);
                c.a=Mathf.Clamp01((94-d)*.85f); return c;
            });
            Draw(sky,"Blood moon",moon,new Vector2(3.4f,2.6f),new Vector2(4.9f,4.9f),Color.white,-27);

            var trees=new Sprite[7];
            for(int i=0;i<trees.Length;i++)trees[i]=Tree();
            Populate(far,trees,24,2.7f,-4.5f,4.8f,7.5f,new Color(.30f,.064f,.13f),-20);
            Populate(middle,trees,23,3.1f,-4.7f,6.2f,9.1f,new Color(.15f,.025f,.065f),-14);
            Populate(near,trees,15,4.8f,-5.0f,7.0f,10.4f,new Color(.052f,.009f,.029f),-8);
            // Low blood-pink fog between the silhouettes.
            var mist=Make(192,64,(x,y)=>{
                float v=y/63f; float wave=Mathf.PerlinNoise(x*.027f,y*.055f);
                float a=Mathf.Sin(v*Mathf.PI)*Mathf.Clamp01((wave-.25f)*.38f);
                return new Color(.73f,.14f,.25f,a);
            });
            Draw(far,"Low red mist",mist,new Vector2(16,-1.2f),new Vector2(70,9.6f),Color.white,-17);
            Draw(middle,"Ground mist",mist,new Vector2(15,-2.1f),new Vector2(68,7.5f),new Color(1,.65f,.75f,.58f),-10);
            birds=new Sprite[5];
            for(int i=0;i<5;i++)birds[i]=Bird(i);
            for(int i=0;i<13;i++)
            {
                var g=Draw(sky,"Flying crow",birds[0],Vector2.zero,Vector2.one,new Color(.055f,.008f,.025f),-23);
                float s=Range(.28f,.58f);
                crows.Add(new Crow{renderer=g,phase=Range(0,6.28f),speed=Range(.65f,1.5f),height=Range(.8f,4.5f),direction=i%3==0?-1:1,offset=Range(0,36),scale=s});
            }
        }
        Transform Layer(string name)
        {
            var t=new GameObject(name).transform; t.SetParent(transform,false);return t;
        }
        SpriteRenderer Draw(Transform parent,string name,Sprite sprite,Vector2 position,Vector2 size,Color color,int order)
        {
            var o=new GameObject(name);o.transform.SetParent(parent,false);
            o.transform.localPosition=position; o.transform.localScale=new Vector3(size.x,size.y,1);
            var sr=o.AddComponent<SpriteRenderer>();sr.sprite=sprite;sr.color=color;sr.sortingOrder=order;
            if(material)sr.sharedMaterial=material;return sr;
        }
        Sprite Make(int w,int h,System.Func<int,int,Color> pixel)
        {
            var data=new Color32[w*h];
            for(int y=0;y<h;y++)for(int x=0;x<w;x++)data[y*w+x]=pixel(x,y);
            return Make(w,h,data);
        }
        Sprite Make(int w,int h,Color32[] data)
        {
            var t=new Texture2D(w,h,TextureFormat.RGBA32,false);
            t.SetPixels32(data); t.filterMode=FilterMode.Bilinear;t.wrapMode=TextureWrapMode.Clamp;t.Apply();
            // All sprites use a one-unit width and height for predictable scaling.
            var s=Sprite.Create(t,new Rect(0,0,w,h),new Vector2(.5f,.5f),w);
            textures.Add(t);sprites.Add(s);return s;
        }
        void Populate(Transform layer,Sprite[] variants,int count,float spacing,float root,float minHeight,float maxHeight,Color color,int order)
        {
            for(int i=0;i<count;i++)
            {
                float h=Range(minHeight,maxHeight);
                float x=-19+i*spacing+Range(-.65f,.65f);
                var s=Draw(layer,"Leafless tree",variants[i%variants.Length],new Vector2(x,root+h*.5f),new Vector2(h*.74f,h),color,order);
                s.flipX=i%2==0;
            }
        }
        Sprite Tree()
        {
            const int n=256;
            var data=new Color32[n*n];
            Vector2 start=new Vector2(128,0);
            Branch(data,n,start,Range(83,97),Range(90,115),Range(10,15),0);
            return Make(n,n,data);
        }
        void Branch(Color32[] data,int n,Vector2 start,float angle,float length,float width,int depth)
        {
            float a=angle*Mathf.Deg2Rad;
            Vector2 bend=start+new Vector2(Mathf.Cos(a),Mathf.Sin(a))*length*.52f;
            float b=(angle+Range(-17,17))*Mathf.Deg2Rad;
            Vector2 end=bend+new Vector2(Mathf.Cos(b),Mathf.Sin(b))*length*.48f;
            Stroke(data,n,start,bend,width,width*.65f);
            Stroke(data,n,bend,end,width*.65f,depth>=3 ? .35f : width*.32f);
            if(depth>=4 || length<13)return;
            float sign=rng.NextDouble()>.5?1:-1;
            Branch(data,n,end,angle+Range(-18,18),length*Range(.57f,.79f),width*.48f,depth+1);
            Branch(data,n,bend,angle+sign*Range(38,71),length*Range(.46f,.70f),width*.40f,depth+1);
            if(depth<3)Branch(data,n,Vector2.Lerp(bend,end,.42f),angle-sign*Range(40,76),length*Range(.37f,.62f),width*.34f,depth+1);
        }
        static void Stroke(Color32[] data,int n,Vector2 a,Vector2 b,float w0,float w1)
        {
            float w=Mathf.Max(w0,w1)+2;
            int xmin=Mathf.Clamp(Mathf.FloorToInt(Mathf.Min(a.x,b.x)-w),0,n-1),xmax=Mathf.Clamp(Mathf.CeilToInt(Mathf.Max(a.x,b.x)+w),0,n-1);
            int ymin=Mathf.Clamp(Mathf.FloorToInt(Mathf.Min(a.y,b.y)-w),0,n-1),ymax=Mathf.Clamp(Mathf.CeilToInt(Mathf.Max(a.y,b.y)+w),0,n-1);
            Vector2 ab=b-a; float den=Mathf.Max(.001f,ab.sqrMagnitude);
            for(int y=ymin;y<=ymax;y++)for(int x=xmin;x<=xmax;x++)
            {
                Vector2 p=new Vector2(x+.5f,y+.5f);
                float t=Mathf.Clamp01(Vector2.Dot(p-a,ab)/den);
                float d=Vector2.Distance(p,a+ab*t);
                byte alpha=(byte)(255*Mathf.Clamp01(Mathf.Lerp(w0,w1,t)-d+.5f));
                int i=y*n+x;if(alpha>data[i].a)data[i]=new Color32(255,255,255,alpha);
            }
        }
        Sprite Bird(int frame)
        {
            const int n=64;var data=new Color32[n*n];
            float lift=Mathf.Sin((frame/4f-.5f)*Mathf.PI)*21;
            Polygon(data,n,new Vector2[]{new Vector2(13,29),new Vector2(25,37),new Vector2(40,35),new Vector2(48,32),new Vector2(57,30),new Vector2(46,26),new Vector2(36,26),new Vector2(16,23),new Vector2(20,28)});
            Polygon(data,n,new Vector2[]{new Vector2(31,33),new Vector2(22,42+lift*.55f),new Vector2(5,39+lift),new Vector2(11,33+lift),new Vector2(4,29+lift),new Vector2(21,29+lift*.5f),new Vector2(38,29)});
            Polygon(data,n,new Vector2[]{new Vector2(34,32),new Vector2(43,42+lift*.3f),new Vector2(60,39+lift*.65f),new Vector2(54,31+lift*.5f),new Vector2(43,30),new Vector2(36,27)});
            return Make(n,n,data);
        }
        static void Polygon(Color32[] data,int n,Vector2[] points)
        {
            for(int y=0;y<n;y++)for(int x=0;x<n;x++)
            {
                bool inside=false;for(int i=0,j=points.Length-1;i<points.Length;j=i++)
                {
                    Vector2 a=points[i],b=points[j];
                    if((a.y>y)!=(b.y>y)&&x<(b.x-a.x)*(y-a.y)/(b.y-a.y)+a.x)inside=!inside;
                }
                if(inside)data[y*n+x]=new Color32(255,255,255,255);
            }
        }
        void LateUpdate()
        {
            if(!view)return;
            var v=view.transform.position;
            sky.position=new Vector3(v.x*.88f,v.y*.85f,0);
            far.position=new Vector3(v.x*.72f,v.y*.25f,0);
            middle.position=new Vector3(v.x*.46f,v.y*.12f,0);
            near.position=new Vector3(v.x*.22f,0,0);
            float t=Time.time;
            for(int i=0;i<crows.Count;i++)
            {
                var c=crows[i];
                float x=(Mathf.Repeat(t*c.speed+c.offset,36)-18)*c.direction;
                c.renderer.transform.localPosition=new Vector3(x,c.height+Mathf.Sin(t*.9f+c.phase)*.42f,0);
                c.renderer.transform.localScale=new Vector3(c.scale*c.direction,c.scale,1);
                int pose=Mathf.RoundToInt((Mathf.Sin(t*8+c.phase)*.5f+.5f)*4);
                c.renderer.sprite=birds[pose];
            }
        }
        void OnDestroy()
        {
            foreach(var s in sprites)if(s)Destroy(s);
            foreach(var t in textures)if(t)Destroy(t);
        }
    }
}
