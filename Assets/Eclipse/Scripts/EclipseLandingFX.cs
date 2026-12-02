using UnityEngine;
using System.Collections.Generic;
namespace Eclipse
{
    public sealed class EclipseLandingFX : MonoBehaviour
    {
        struct Dust { public SpriteRenderer sprite; public Vector2 velocity; public float remaining, duration; }
        readonly List<Dust> dust = new List<Dust>();
        readonly Stack<SpriteRenderer> dustPool = new Stack<SpriteRenderer>();
        EclipsePlayer player;
        Sprite sprite;
        Texture2D puffTex;
        Material material;
        AudioSource audioSource;
        AudioClip thump;
        int lastLanding;
        public void Setup(Sprite square, Material shared)
        {
            material=shared;
            const int n=32;
            puffTex=new Texture2D(n,n,TextureFormat.RGBA32,false);
            var px=new Color[n*n];
            for(int y=0;y<n;y++)for(int x=0;x<n;x++)
            {
                float u=(x+.5f)/n*2f-1f, v=(y+.5f)/n*2f-1f;
                float r=Mathf.Sqrt(u*u+v*v);
                float puff=Mathf.Clamp01(1f-r*1.12f);
                float wisp=Mathf.Pow(puff,1.35f);
                px[y*n+x]=new Color(1f,1f,1f,wisp);
            }
            puffTex.SetPixels(px);puffTex.Apply();puffTex.filterMode=FilterMode.Bilinear;puffTex.wrapMode=TextureWrapMode.Clamp;
            sprite=Sprite.Create(puffTex,new Rect(0,0,n,n),new Vector2(.5f,.5f),n);
            player=GetComponent<EclipsePlayer>();
            audioSource=gameObject.AddComponent<AudioSource>();
            audioSource.playOnAwake=false; audioSource.spatialBlend=0;
            const int rate=22050;
            float[] data=new float[3308];
            var random=new System.Random(41);
            for(int i=0;i<data.Length;i++)
            {
                float t=(float)i/rate;
                float bass=Mathf.Sin(2*Mathf.PI*(88*t-170*t*t))*Mathf.Exp(-t*32);
                float noise=((float)random.NextDouble()*2-1)*Mathf.Exp(-t*85);
                data[i]=(bass*.65f+noise*.23f)*Mathf.Min(1,t*500);
            }
            thump=AudioClip.Create("Soft stone landing",data.Length,1,rate,false);
            thump.SetData(data,0);
        }
        void LateUpdate()
        {
            if(!player)return;
            if(lastLanding!=player.LandingSequence)
            {
                lastLanding=player.LandingSequence;
                float strength=player.LandingStrength;
                audioSource.PlayOneShot(thump,Mathf.Lerp(.23f,.56f,strength));
                for(int i=0;i<6+Mathf.RoundToInt(strength*5);i++)
                {
                    SpriteRenderer sr=null;
                    while(dustPool.Count>0&&!sr)sr=dustPool.Pop();
                    GameObject obj;
                    if(!sr)
                    {
                        obj=new GameObject("Landing dust");
                        sr=obj.AddComponent<SpriteRenderer>();
                        sr.sprite=sprite; if(material)sr.sharedMaterial=material;
                        sr.sortingOrder=3;
                    }
                    else { obj=sr.gameObject; obj.SetActive(true); }
                    float side=i%2==0?-1:1;
                    obj.transform.position=player.LandingPoint+new Vector2(side*Random.Range(.08f,.28f),.05f);
                    float size=Random.Range(.065f,.14f);
                    obj.transform.localScale=new Vector3(size*1.45f,size,1);
                    obj.transform.rotation=Quaternion.Euler(0,0,Random.Range(-25f,25f));
                    sr.color=new Color(.91f,.70f,.79f,.75f);
                    float duration=Random.Range(.18f,.28f);
                    dust.Add(new Dust{sprite=sr,velocity=new Vector2(side*Random.Range(.8f,2.4f),Random.Range(.4f,1.3f)),remaining=duration,duration=duration});
                }
            }
            for(int i=dust.Count-1;i>=0;i--)
            {
                var d=dust[i]; d.remaining-=Time.deltaTime;
                if(d.remaining<=0)
                {
                    if(d.sprite){d.sprite.gameObject.SetActive(false);dustPool.Push(d.sprite);}
                    dust.RemoveAt(i);continue;
                }
                d.sprite.transform.position+=(Vector3)(d.velocity*Time.deltaTime);
                d.velocity*=Mathf.Exp(-5*Time.deltaTime);
                var c=d.sprite.color;c.a=.75f*d.remaining/d.duration;d.sprite.color=c;
                dust[i]=d;
            }
        }
        void OnDestroy()
        {
            foreach(var d in dust)if(d.sprite)Destroy(d.sprite.gameObject);
            while(dustPool.Count>0){var r=dustPool.Pop();if(r)Destroy(r.gameObject);}
            if(thump)Destroy(thump);
            if(sprite)Destroy(sprite);
            if(puffTex)Destroy(puffTex);
        }
    }
}
