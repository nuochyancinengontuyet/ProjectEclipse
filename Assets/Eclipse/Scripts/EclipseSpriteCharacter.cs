using UnityEngine;
using System.Collections.Generic;

namespace Eclipse
{
    public sealed class EclipseSpriteCharacter : MonoBehaviour
    {
        struct Echo { public SpriteRenderer renderer; public float life; }
        readonly List<Echo> echoes=new List<Echo>();
        readonly int[] runCycle={1,2,3,4};
        Texture2D sheet;
        Sprite[] poses;
        SpriteRenderer visual;
        EclipsePlayer player;
        EclipseCombat combat;
        Rigidbody2D body;
        float runClock, landingTime, echoClock;
        int lastLanding;

        public bool Build(Material shared)
        {
            var asset=Resources.Load<TextAsset>("Eclipse/NoaAnimation");
            if(!asset)return false;
            sheet=new Texture2D(2,2,TextureFormat.RGBA32,false);
            if(!ImageConversion.LoadImage(sheet,asset.bytes,false))return false;
            if(sheet.width!=768||sheet.height!=384)return false;
            sheet.filterMode=FilterMode.Bilinear;sheet.wrapMode=TextureWrapMode.Clamp;
            poses=new Sprite[8];
            // All images share the same feet baseline and pixels-per-unit.
            for(int i=0;i<8;i++)
                poses[i]=Sprite.Create(sheet,new Rect((i%4)*192,(1-i/4)*192,192,192),
                    new Vector2(.5f,16f/192f),150f,0,SpriteMeshType.FullRect);
            player=GetComponent<EclipsePlayer>();body=GetComponent<Rigidbody2D>();combat=GetComponent<EclipseCombat>();
            var artwork=new GameObject("Noa - hand drawn sprite animation");
            artwork.transform.SetParent(transform,false);
            artwork.transform.localPosition=new Vector3(0,-.525f,0);
            visual=artwork.AddComponent<SpriteRenderer>();
            visual.sprite=poses[0];visual.sortingOrder=8;
            if(shared)visual.sharedMaterial=shared;
            return true;
        }

        void LateUpdate()
        {
            if(!visual||!player||!body)return;
            float dt=Time.deltaTime;
            Vector2 velocity=body.linearVelocity;
            bool moving=Mathf.Abs(velocity.x)>.2f;
            if(lastLanding!=player.LandingSequence)
            {
                lastLanding=player.LandingSequence;
                landingTime=.13f;
            }
            int next;
            if(player.Dashing)next=7;
            else if(!player.Grounded)next=velocity.y>.1f?5:6;
            else if(landingTime>.07f){next=0;runClock=0;}
            else if(moving)
            {
                runClock+=dt*Mathf.Clamp(Mathf.Abs(velocity.x)/7f,.55f,1.25f);
                next=runCycle[Mathf.FloorToInt(runClock*12f)%runCycle.Length];
            }
            else {next=0;runClock=0;}
            visual.sprite=poses[next];
            visual.flipX=player.Facing<0;
            visual.color=combat&&combat.Hurt?new Color(1,.55f,.64f,Mathf.Repeat(Time.time*14,1)>.5f ? .5f : 1f):Color.white;
            float squash=landingTime>0 && player.Grounded ?
                (.12f+.09f*player.LandingStrength)*Mathf.Pow(landingTime/.13f,2):0;
            visual.transform.localScale=new Vector3(1+squash*.4f,1-squash,1);
            landingTime=Mathf.Max(0,landingTime-dt);
            echoClock-=dt;
            if(player.Dashing&&echoClock<=0)
            {
                echoClock=.045f;
                var ghost=new GameObject("Noa dash echo").AddComponent<SpriteRenderer>();
                ghost.transform.SetPositionAndRotation(visual.transform.position,visual.transform.rotation);
                ghost.transform.localScale=visual.transform.lossyScale;
                ghost.sprite=visual.sprite;ghost.flipX=visual.flipX;
                ghost.sharedMaterial=visual.sharedMaterial;ghost.sortingOrder=2;
                ghost.color=new Color(.97f,.37f,.56f,.35f);
                echoes.Add(new Echo{renderer=ghost,life=.16f});
            }
            for(int i=echoes.Count-1;i>=0;i--)
            {
                var echo=echoes[i];echo.life-=dt;
                if(echo.life<=0){Destroy(echo.renderer.gameObject);echoes.RemoveAt(i);continue;}
                var tint=echo.renderer.color;tint.a=.35f*echo.life/.16f;echo.renderer.color=tint;
                echoes[i]=echo;
            }
        }
        void OnDestroy()
        {
            foreach(var echo in echoes)if(echo.renderer)Destroy(echo.renderer.gameObject);
            if(poses!=null)foreach(var pose in poses)if(pose)Destroy(pose);
            if(sheet)Destroy(sheet);
        }
    }
}
