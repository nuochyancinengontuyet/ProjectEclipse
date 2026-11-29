using UnityEngine;
using System.Collections.Generic;

namespace Eclipse
{
    // Ambient wildlife only: no colliders or changes to player movement.
    [DefaultExecutionOrder(115)]
    public sealed class EclipseCrowFlock : MonoBehaviour
    {
        sealed class Bird
        {
            public SpriteRenderer renderer;
            public float direction, speed, phase, height, depth, parallax, age, delay, flapRate;
            public bool active;
            public Vector3 position;
        }
        readonly List<Bird> birds = new List<Bird>();
        readonly int[] cycle = {0,1,2,3,4,3,5,1};
        Sprite[] frames;
        Texture2D sheet;
        Camera view;
        Vector3 previousCamera;
        bool initialized;

        public void Build(Camera camera, Material shared)
        {
            view=camera;
            var asset=Resources.Load<TextAsset>("Eclipse/CrowFlight");
            if(!asset){Debug.LogWarning("CrowFlight sprite sheet not found.");return;}
            sheet=new Texture2D(2,2,TextureFormat.RGBA32,false);
            if(!ImageConversion.LoadImage(sheet,asset.bytes,false))
            { Debug.LogWarning("CrowFlight could not be decoded.");return; }
            sheet.filterMode=FilterMode.Bilinear; sheet.wrapMode=TextureWrapMode.Clamp;
            frames=new Sprite[6];
            int w=sheet.width/3,h=sheet.height/2;
            for(int i=0;i<6;i++)
                frames[i]=Sprite.Create(sheet,new Rect((i%3)*w,(1-i/3)*h,w,h),new Vector2(.5f,.5f),w,0,SpriteMeshType.FullRect);
            for(int i=0;i<9;i++)
            {
                var go=new GameObject("Crow "+(i+1));go.transform.SetParent(transform,false);
                var sr=go.AddComponent<SpriteRenderer>();
                sr.sprite=frames[0];if(shared)sr.sharedMaterial=shared;
                bool distant=i<6;
                sr.sortingOrder=distant?-25:-18;
                sr.color=distant?new Color(.55f,.31f,.37f,.88f):new Color(.78f,.58f,.66f,1f);
                sr.enabled=false;
                birds.Add(new Bird{renderer=sr,parallax=distant ? .66f:.25f,depth=distant ? .52f:1.05f,delay=i<3?0:Random.Range(1f,8f)});
            }
            initialized=true;
        }
        void LateUpdate()
        {
            if(!initialized||!view)return;
            Vector3 cameraPosition=view.transform.position;
            if(previousCamera==Vector3.zero)previousCamera=cameraPosition;
            Vector3 delta=cameraPosition-previousCamera;
            previousCamera=cameraPosition;
            float halfWidth=view.orthographicSize*view.aspect,halfHeight=view.orthographicSize;
            float dt=Time.deltaTime;
            for(int i=0;i<birds.Count;i++)
            {
                var b=birds[i];
                if(!b.active)
                {
                    b.delay-=dt;
                    if(b.delay<=0)Spawn(b,cameraPosition,halfWidth,halfHeight,i<3);
                    continue;
                }
                b.age+=dt;
                b.position.x+=b.direction*b.speed*dt+delta.x*b.parallax;
                b.position.y+=delta.y*b.parallax*.5f;
                float bob=Mathf.Sin(b.age*2.2f+b.phase)*.13f+Mathf.Sin(b.age*.7f+b.phase)*.27f;
                b.renderer.transform.position=b.position+Vector3.up*bob;
                b.renderer.transform.rotation=Quaternion.Euler(0,0,b.direction*Mathf.Sin(b.age*2.2f+b.phase)*4f);
                bool glide=Mathf.Sin(b.age*.9f+b.phase)>.79f;
                int frame=glide?2:cycle[Mathf.FloorToInt((b.age+b.phase)*b.flapRate)%cycle.Length];
                b.renderer.sprite=frames[frame];
                if((b.direction>0 && b.position.x>cameraPosition.x+halfWidth+2) ||
                   (b.direction<0 && b.position.x<cameraPosition.x-halfWidth-2) ||
                   Mathf.Abs(b.position.x-cameraPosition.x)>halfWidth+20 ||
                   Mathf.Abs(b.position.y-cameraPosition.y)>halfHeight+9)
                {
                    b.active=false;b.renderer.enabled=false;b.delay=Random.Range(1.4f,7f);
                }
            }
        }
        void Spawn(Bird b,Vector3 cam,float halfW,float halfH,bool initial)
        {
            b.active=true;b.age=0;b.phase=Random.Range(0f,6.28f);
            b.direction=Random.value<.5f?-1:1;
            b.speed=Random.Range(1.8f,3.8f)*(b.parallax>.5f ? .8f : 1.25f);
            b.flapRate=Random.Range(11f,16f);
            float size=b.depth*Random.Range(.8f,1.22f);
            b.renderer.transform.localScale=new Vector3(size,size,1);
            b.renderer.flipX=b.direction<0;
            float x=initial?cam.x+Random.Range(-halfW*.8f,halfW*.8f):cam.x-b.direction*(halfW+1.25f);
            b.position=new Vector3(x,cam.y+Random.Range(halfH*.12f,halfH*.75f),0);
            b.renderer.transform.position=b.position;
            b.renderer.enabled=true;
        }
        void OnDestroy()
        {
            if(frames!=null)foreach(var s in frames)if(s)Destroy(s);
            if(sheet)Destroy(sheet);
        }
    }
}
