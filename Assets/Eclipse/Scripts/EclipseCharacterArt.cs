using UnityEngine;
using System.Collections.Generic;

namespace Eclipse
{
    // Small original illustrated sprites, generated once per room, not every frame.
    public sealed class EclipseCharacterArt : MonoBehaviour
    {
        readonly List<Texture2D> textures = new List<Texture2D>();
        readonly List<Sprite> sprites = new List<Sprite>();
        Transform rig, hair, cape, legA, legB, armA, armB;
        Rigidbody2D body;
        EclipsePlayer player;
        Material material;
        float trailClock, phase, landingTime;
        int lastLanding;
        readonly List<SpriteRenderer> renderers = new List<SpriteRenderer>();
        readonly List<SpriteRenderer> ghosts = new List<SpriteRenderer>();
        readonly List<float> ghostLife = new List<float>();
        readonly Color ink = new Color32(39, 25, 49, 255);
        readonly Color cream = new Color32(249, 231, 229, 255);
        readonly Color pink = new Color32(231, 151, 178, 255);
        readonly Color dark = new Color32(66, 45, 83, 255);

        public void Build(Material shared)
        {
            material = shared;
            body = GetComponent<Rigidbody2D>();
            player = GetComponent<EclipsePlayer>();
            rig = new GameObject("Noa - illustrated rig").transform;
            rig.SetParent(transform, false);
            // Each piece is drawn in local coordinates on its own transparent canvas.
            cape = Part("Cape", new Vector2(-.07f,.18f), 3, 0.64f, 0.72f, (t)=>{
                Poly(t, ink, .45f,.94f,.83f,.84f,.92f,.1f,.5f,.18f,.07f,.05f,.25f,.75f);
                Poly(t, dark,.45f,.85f,.75f,.77f,.84f,.20f,.50f,.28f,.17f,.14f,.31f,.69f);
                Poly(t, pink,.18f,.14f,.51f,.28f,.83f,.20f,.79f,.27f,.51f,.34f,.21f,.22f);
            }, new Vector2(.5f,.86f));
            legA = Leg("Far boot", -.10f, 4);
            armA = Arm("Far sleeve", -.19f, 4);
            Part("Dress",new Vector2(0,-.01f),6,.59f,.60f,t=>{
                Poly(t,ink,.30f,.98f,.69f,.98f,.79f,.58f,.97f,.12f,.80f,.03f,.21f,.03f,.03f,.12f,.21f,.58f);
                Poly(t,dark,.32f,.88f,.67f,.88f,.70f,.56f,.89f,.15f,.68f,.09f,.28f,.09f,.11f,.15f,.28f,.56f);
                Poly(t,cream,.32f,.88f,.51f,.72f,.68f,.88f,.57f,.54f,.44f,.54f);
                Poly(t,pink,.24f,.55f,.76f,.55f,.73f,.47f,.27f,.47f);
                Poly(t,pink,.13f,.15f,.29f,.09f,.69f,.09f,.87f,.15f,.85f,.21f,.68f,.15f,.29f,.15f,.15f,.21f);
                Poly(t,cream,.50f,.67f,.56f,.60f,.50f,.54f,.44f,.60f);
            },new Vector2(.5f,.65f));
            legB = Leg("Near boot", .09f, 5);
            armB = Arm("Near sleeve", .19f, 7);
            hair = Part("Trailing hair",new Vector2(-.08f,.43f),5,.53f,.61f,t=>{
                Poly(t,ink,.46f,.98f,.83f,.84f,.76f,.45f,.99f,.12f,.67f,.19f,.53f,.04f,.36f,.16f,.06f,.03f,.23f,.50f,.18f,.80f);
                Poly(t,pink,.46f,.92f,.76f,.79f,.68f,.44f,.85f,.20f,.63f,.26f,.53f,.12f,.37f,.24f,.16f,.12f,.31f,.51f,.25f,.75f);
                Poly(t,cream,.36f,.78f,.44f,.81f,.34f,.43f,.20f,.20f,.29f,.53f);
            },new Vector2(.5f,.82f));
            Part("Face and hair",new Vector2(.03f,.38f),8,.37f,.38f,t=>{
                Poly(t,ink,.06f,.51f,.09f,.76f,.25f,.96f,.62f,1f,.88f,.87f,.98f,.64f,.89f,.29f,.70f,.10f,.40f,.09f,.16f,.23f);
                Poly(t,cream,.22f,.64f,.37f,.79f,.81f,.71f,.88f,.49f,.75f,.26f,.56f,.17f,.37f,.22f,.24f,.40f);
                Poly(t,pink,.12f,.54f,.15f,.76f,.31f,.91f,.62f,.95f,.84f,.83f,.91f,.64f,.76f,.67f,.64f,.83f,.56f,.60f,.39f,.76f,.27f,.40f,.20f,.18f,.13f,.34f);
                Poly(t,cream,.19f,.73f,.32f,.88f,.48f,.91f,.34f,.78f,.29f,.57f);
                Poly(t,ink,.61f,.52f,.83f,.54f,.79f,.44f,.65f,.44f);
                Poly(t,new Color32(171,64,108,255),.70f,.49f,.78f,.49f,.78f,.44f,.70f,.44f);
                Poly(t,cream,.72f,.51f,.75f,.51f,.75f,.48f,.72f,.48f);
                Poly(t,ink,.77f,.31f,.84f,.32f,.79f,.29f);
                Poly(t,dark,.09f,.80f,.08f,.96f,.24f,.89f,.37f,.98f,.40f,.77f,.25f,.79f,.15f,.67f);
                Poly(t,pink,.22f,.82f,.28f,.88f,.32f,.81f,.27f,.76f);
            },new Vector2(.5f,.5f));
        }

        Transform Leg(string name,float x,int order) => Part(name,new Vector2(x,-.17f),order,.21f,.40f,t=>{
            Poly(t,ink,.26f,.99f,.76f,.99f,.78f,.31f,.98f,.17f,.91f,.04f,.17f,.04f,.11f,.20f,.22f,.38f);
            Poly(t,cream,.39f,.92f,.64f,.92f,.64f,.58f,.38f,.58f);
            Poly(t,dark,.28f,.53f,.72f,.53f,.67f,.28f,.86f,.15f,.78f,.10f,.24f,.10f);
            Poly(t,pink,.29f,.50f,.72f,.50f,.71f,.43f,.29f,.43f);
        },new Vector2(.5f,.95f));
        Transform Arm(string name,float x,int order) => Part(name,new Vector2(x,.15f),order,.20f,.34f,t=>{
            Poly(t,ink,.19f,.98f,.80f,.98f,.93f,.31f,.70f,.08f,.30f,.08f,.08f,.31f);
            Poly(t,dark,.27f,.91f,.72f,.91f,.80f,.37f,.20f,.37f);
            Poly(t,pink,.20f,.37f,.80f,.37f,.76f,.26f,.24f,.26f);
            Poly(t,cream,.32f,.24f,.68f,.24f,.64f,.13f,.36f,.13f);
        },new Vector2(.5f,.93f));

        Transform Part(string name, Vector2 position, int order, float w, float h, System.Action<Texture2D> paint, Vector2 pivot)
        {
            const int n=96;
            var t = new Texture2D(n,n,TextureFormat.RGBA32,false);
            t.SetPixels32(new Color32[n*n]); t.filterMode=FilterMode.Bilinear;
            paint(t); t.Apply(); textures.Add(t);
            var s=Sprite.Create(t,new Rect(0,0,n,n),pivot,n); sprites.Add(s);
            var go=new GameObject(name); go.transform.SetParent(rig,false);
            go.transform.localPosition=position; 
            // A pivot is rotated independently; graphic size is stored on its child.
            var image=new GameObject("Illustration"); image.transform.SetParent(go.transform,false);
            image.transform.localScale=new Vector3(w,h,1);
            var sr=image.AddComponent<SpriteRenderer>(); sr.sprite=s; sr.sortingOrder=order;
            if(material) sr.sharedMaterial=material;
            renderers.Add(sr); return go.transform;
        }

        static void Poly(Texture2D t,Color color,params float[] xy)
        {
            int n=xy.Length/2;
            for(int y=0;y<t.height;y++) for(int x=0;x<t.width;x++)
            {
                float u=(x+.5f)/t.width,v=(y+.5f)/t.height; bool inside=false;
                for(int i=0,j=n-1;i<n;j=i++)
                {
                    float yi=xy[2*i+1],yj=xy[2*j+1];
                    if((yi>v)!=(yj>v) && u<(xy[2*j]-xy[2*i])*(v-yi)/(yj-yi)+xy[2*i]) inside=!inside;
                }
                if(inside)t.SetPixel(x,y,color);
            }
        }

        void LateUpdate()
        {
            if(!rig || !body || !player)return;
            var v=body.linearVelocity;
            bool moving=Mathf.Abs(v.x)>.15f, airborne=!player.Grounded;
            float dt=Time.deltaTime;
            phase+=dt*(moving?13f:3f);
            float wave=Mathf.Sin(phase);
            if (lastLanding != player.LandingSequence)
            {
                lastLanding = player.LandingSequence;
                landingTime = .13f;
            }
            // Snap to the impact pose, then release quickly; feet stay planted.
            float squash = landingTime > 0 ? (.16f + .12f * player.LandingStrength) * Mathf.Pow(landingTime / .13f, 2) : 0;
            landingTime = Mathf.Max(0, landingTime - dt);
            rig.localScale=new Vector3(player.Facing*(1+squash*.48f),1-squash,1);
            rig.localPosition=new Vector3(0,(airborne?0:Mathf.Abs(wave)*(moving ? .025f : .008f))-.53f*squash,0);
            rig.localRotation=Quaternion.Euler(0,0,-player.Facing*(player.Dashing?17:moving?5:0));
            float stride=squash>.06f?0:airborne?(v.y>0?24:10):moving?wave*36:0;
            Rotate(legA,-stride); Rotate(legB,stride);
            Rotate(armA,stride*.65f); Rotate(armB,-stride*.65f);
            Rotate(hair,Mathf.Sin(phase*.65f)*5+(moving?-12:0));
            Rotate(cape,Mathf.Sin(phase*.65f+1)*7+(player.Dashing?-48:moving?-18:0));
            trailClock-=dt;
            if(player.Dashing && trailClock<=0)
            {
                trailClock=.045f;
                foreach(var source in renderers)
                {
                    var ghost=new GameObject("Dash echo").AddComponent<SpriteRenderer>();
                    ghost.transform.SetPositionAndRotation(source.transform.position,source.transform.rotation);
                    var scale=source.transform.lossyScale;
                    ghost.transform.localScale=new Vector3(Mathf.Abs(scale.x),Mathf.Abs(scale.y),1);
                    ghost.flipX=player.Facing<0;
                    ghost.sprite=source.sprite; ghost.sharedMaterial=source.sharedMaterial;
                    ghost.sortingOrder=2; ghost.color=new Color(1,.47f,.72f,.36f);
                    ghosts.Add(ghost); ghostLife.Add(.18f);
                }
            }
            for(int i=ghosts.Count-1;i>=0;i--)
            {
                ghostLife[i]-=dt;
                if(ghostLife[i]<=0){Destroy(ghosts[i].gameObject); ghosts.RemoveAt(i);ghostLife.RemoveAt(i);}
                else {var c=ghosts[i].color;c.a=.36f*ghostLife[i]/.18f;ghosts[i].color=c;}
            }
        }
        static void Rotate(Transform t,float a){if(t)t.localRotation=Quaternion.Euler(0,0,a);}
        void OnDestroy()
        {
            foreach(var g in ghosts)if(g)Destroy(g.gameObject);
            foreach(var s in sprites)if(s)Destroy(s);
            foreach(var t in textures)if(t)Destroy(t);
        }
    }
}
