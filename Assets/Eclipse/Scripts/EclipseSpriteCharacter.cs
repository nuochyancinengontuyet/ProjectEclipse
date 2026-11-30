using UnityEngine;
using System.Collections.Generic;

namespace Eclipse
{
    public sealed class EclipseSpriteCharacter : MonoBehaviour
    {
        struct Echo { public SpriteRenderer renderer; public float life,duration; }
        readonly List<Echo> echoes=new List<Echo>();
        public readonly NoaAnimationMachine Motion=new NoaAnimationMachine();
        Texture2D blinkTexture;
        Texture2D sheet,attackSheet;
        Sprite[] attacks, swordCombo, starCombo,axeCombo,bowCombo,scytheCombo;
        Texture2D swordComboSheet, starComboSheet,axeSheet,bowSheet,scytheSheet;
        public const float VisualScale=2f;
        Sprite[] poses;
        SpriteRenderer visual,heldLantern;
        Texture2D heldAtlas;
        Sprite heldSprite;
        EclipsePlayer player;
        EclipseCombat combat;
        Rigidbody2D body;
        float landingTime, echoClock, poseStretch,moveLean,moveCompression;
        int lastLanding;

        public bool Build(Material shared)
        {
            var asset=Resources.Load<TextAsset>("Eclipse/NoaAnimation");
            if(!asset)return false;
            sheet=new Texture2D(2,2,TextureFormat.RGBA32,false);
            if(!ImageConversion.LoadImage(sheet,asset.bytes,false))return false;
            if(sheet.width!=768||sheet.height!=384)return false;
            sheet.filterMode=FilterMode.Bilinear;sheet.wrapMode=TextureWrapMode.Clamp;
            poses=new Sprite[9];
            // All images share the same feet baseline and pixels-per-unit.
            for(int i=0;i<8;i++)
                poses[i]=Sprite.Create(sheet,new Rect((i%4)*192,(1-i/4)*192,192,192),
                    new Vector2(.5f,16f/192f),150f,0,SpriteMeshType.FullRect);
            // Close the visible eye for one frame using colors from the original idle cell.
            blinkTexture=new Texture2D(192,192,TextureFormat.RGBA32,false);
            blinkTexture.SetPixels(sheet.GetPixels(0,192,192,192));
            Color skin=blinkTexture.GetPixel(106,191-55);
            Color lash=blinkTexture.GetPixel(105,191-48);
            for(int y=48;y<=54;y++)
                for(int x=103;x<=108;x++)
                    blinkTexture.SetPixel(x,191-y,y==(x==103||x==108?50:51)?lash:skin);
            blinkTexture.Apply();
            poses[8]=Sprite.Create(blinkTexture,new Rect(0,0,192,192),poses[0].pivot/192f,150f,0,SpriteMeshType.FullRect);
            var attackAsset=Resources.Load<TextAsset>("Eclipse/NoaAttacks");
            if(attackAsset)
            {
                attackSheet=new Texture2D(2,2,TextureFormat.RGBA32,false);
                if(ImageConversion.LoadImage(attackSheet,attackAsset.bytes,false)&&attackSheet.width==768&&attackSheet.height==512)
                {
                    attackSheet.filterMode=FilterMode.Bilinear;attackSheet.wrapMode=TextureWrapMode.Clamp;
                    attacks=new Sprite[6];
                    for(int i=0;i<6;i++)attacks[i]=Sprite.Create(attackSheet,
                        new Rect((i%3)*256,(1-i/3)*256,256,256),new Vector2(.5f,16f/256f),150f,0,SpriteMeshType.FullRect);
                }
            }
            swordCombo=LoadCombo("NoaSwordCombo",out swordComboSheet);
            starCombo=LoadCombo("NoaStarCombo",out starComboSheet);
            axeCombo=LoadCombo("NoaAxeCombo",out axeSheet,5);
            bowCombo=LoadCombo("NoaBowCombo",out bowSheet,5);
            scytheCombo=LoadCombo("NoaScytheCombo",out scytheSheet,7);
            player=GetComponent<EclipsePlayer>();body=GetComponent<Rigidbody2D>();combat=GetComponent<EclipseCombat>();
            var artwork=new GameObject("Noa - hand drawn sprite animation");
            artwork.transform.SetParent(transform,false);
            artwork.transform.localPosition=new Vector3(0,-GetComponent<BoxCollider2D>().size.y*.5f+.025f,0);
            visual=artwork.AddComponent<SpriteRenderer>();
            visual.sprite=poses[0];visual.sortingOrder=8;
            if(shared)visual.sharedMaterial=shared;
            var equipment=Resources.Load<TextAsset>("Eclipse/EclipseEquipmentIcons");
            if(equipment){heldAtlas=new Texture2D(2,2,TextureFormat.RGBA32,false);if(ImageConversion.LoadImage(heldAtlas,equipment.bytes,false)&&heldAtlas.width==768&&heldAtlas.height==512){heldAtlas.filterMode=FilterMode.Bilinear;heldSprite=Sprite.Create(heldAtlas,new Rect(512,0,256,256),new Vector2(.5f,.5f),256,0,SpriteMeshType.FullRect);var lamp=new GameObject("Equipped lantern");lamp.transform.SetParent(transform,false);heldLantern=lamp.AddComponent<SpriteRenderer>();heldLantern.sprite=heldSprite;heldLantern.sortingOrder=10;heldLantern.sharedMaterial=shared;heldLantern.enabled=false;}}
            return true;
        }

        Sprite[] LoadCombo(string name,out Texture2D texture,int rows=4)
        {
            texture=null;var asset=Resources.Load<TextAsset>("Eclipse/"+name);if(!asset)return null;
            texture=new Texture2D(2,2,TextureFormat.RGBA32,false);
            if(!ImageConversion.LoadImage(texture,asset.bytes,false)||texture.width!=1024||texture.height!=rows*256){Destroy(texture);texture=null;return null;}
            texture.filterMode=FilterMode.Bilinear;texture.wrapMode=TextureWrapMode.Clamp;
            var frames=new Sprite[rows*4];for(int i=0;i<frames.Length;i++)frames[i]=Sprite.Create(texture,new Rect((i%4)*256,(rows-1-i/4)*256,256,256),new Vector2(.5f,16f/256f),150f,0,SpriteMeshType.FullRect);return frames;
        }
        // Grip centers in the active (third) cell of each 256-pixel sword row.
        static readonly Vector2[] swordGrips={
            new Vector2(164,186),new Vector2(180,144),new Vector2(170,154),new Vector2(179,97)
        };
        public Vector2 SwordGrip(EclipseAttackKind kind,int row,float facing)
        {
            if(!visual)return transform.position;
            Vector2 grip=kind==EclipseAttackKind.Normal&&swordCombo!=null?swordGrips[row]:new Vector2(185,181);
            return visual.transform.TransformPoint(new Vector3((grip.x-128)*facing/150f,(240-grip.y)/150f,0));
        }
        // Pixel anchors measured at the center of the bow in each release pose (frame 3).
        public Vector2 BowReleasePoint(EclipseAttackKind kind,int combo,float facing)
        {
            int row=kind==EclipseAttackKind.Heavy?3:kind==EclipseAttackKind.Skill?4:Mathf.Clamp(combo,0,2);
            Vector2[] anchors={new Vector2(167,146),new Vector2(153,138),new Vector2(153,98),new Vector2(153,106),new Vector2(143,86)};
            Vector2 pixel=anchors[row];Vector3 local=new Vector3((pixel.x-128)/150f*Mathf.Sign(facing),(240-pixel.y)/150f,0);
            if(visual)return visual.transform.TransformPoint(local);
            return transform.position+new Vector3(facing*.55f,.48f,0);
        }
        public void PlayDeath()
        {
            if(visual)
            {
                var fallen=new GameObject("Noa fall").AddComponent<SpriteRenderer>();
                fallen.sprite=poses[7];
                fallen.flipX=player.Facing<0;
                fallen.sharedMaterial=visual.sharedMaterial;
                fallen.sortingOrder=visual.sortingOrder;
                fallen.transform.SetPositionAndRotation(visual.transform.position,Quaternion.Euler(0,0,-player.Facing*55));
                fallen.transform.localScale=visual.transform.lossyScale;
                echoes.Add(new Echo{renderer=fallen,life=.24f,duration=.24f});
            }
            Motion.Play(NoaPose.Death,.18f);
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
            Motion.Tick(player,combat,velocity,dt);
            int next=Motion.Frame;
            bool attacking=Motion.State==NoaPose.Combo||Motion.State==NoaPose.Heavy||Motion.State==NoaPose.Skill;
            var w=attacking?combat.ActiveWeapon:EclipseWeapon.None;
            var combo=w==EclipseWeapon.Knife?swordCombo:w==EclipseWeapon.Star?starCombo:w==EclipseWeapon.Axe?axeCombo:w==EclipseWeapon.Bow?bowCombo:w==EclipseWeapon.Scythe?scytheCombo:null;
            bool newWeapon=w==EclipseWeapon.Axe||w==EclipseWeapon.Bow||w==EclipseWeapon.Scythe;
            bool unique=attacking&&combo!=null&&(combat.AttackKind==EclipseAttackKind.Normal||newWeapon);
            int row=attacking&&combat.AttackKind!=EclipseAttackKind.Normal?EclipseCombat.ComboCount(w)+(combat.AttackKind==EclipseAttackKind.Skill?1:0):combat?combat.ComboStep:0;
            if(Motion.State==NoaPose.DrawBow&&bowCombo!=null)visual.sprite=bowCombo[12+Mathf.Min(1,Mathf.FloorToInt(combat.BowCharge*2))];
            else if(unique)visual.sprite=combo[row*4+combat.PoseFrame];
            else if(attacking&&attacks!=null)visual.sprite=attacks[(combat.ActiveWeapon==EclipseWeapon.Knife?0:3)+Mathf.Min(2,combat.PoseFrame)];
            else visual.sprite=poses[next];
            visual.flipX=(attacking?combat.AttackFacing:player.WallSliding?-player.WallDir:player.Facing)<0;
            if(heldLantern){heldLantern.enabled=combat&&combat.Weapon==EclipseWeapon.Lantern;float side=player.Facing;heldLantern.transform.localPosition=new Vector3(side*.48f,.02f+Mathf.Sin(Time.time*7)*.045f,0);heldLantern.transform.localScale=Vector3.one*.83f;heldLantern.flipX=side<0;}
            float attackTilt=!unique&&attacking&&combat.AttackKind==EclipseAttackKind.Normal?Mathf.Sin(combat.AttackProgress*Mathf.PI)*(combat.ComboStep==1?10:combat.ComboStep==2?-8:0)*combat.AttackFacing:0;
            float targetLean=0,targetCompression=0;
            if(!attacking)
            {
                if(player.Sliding){targetLean=-player.Facing*17f;targetCompression=.48f;}
                else if(player.Grappling)targetLean=-player.Facing*13f;
                else if(player.Hanging||player.Climbing)targetLean=-player.Facing*4f;
                else if(player.Grounded)
                {
                    float intent=player.MoveIntent;
                    float acc=player.AccelerationBlend;
                    targetLean=-Mathf.Clamp(acc*13f+velocity.x*.8f,-17f,17f);
                    if(player.TurnBlend>0)targetLean=player.Facing*18f*player.TurnBlend;
                    targetCompression=Mathf.Abs(intent)<.1f&&moving?.08f:player.Sprinting?.06f:0;
                }
            }
            targetCompression+=Motion.Compression;
            switch(Motion.State)
            {
                case NoaPose.Death:targetLean=player.Facing*72;break;
                case NoaPose.Stun:case NoaPose.Knockback:targetLean=player.Facing*22;break;
                case NoaPose.Knockdown:targetLean=player.Facing*45;break;
                case NoaPose.OpenChest:case NoaPose.Pickup:targetLean=-player.Facing*12;break;
                case NoaPose.Rest:targetLean=-player.Facing*5;break;
            }
            moveLean=Mathf.Lerp(moveLean,targetLean,Mathf.Clamp01(dt*15f));
            moveCompression=Mathf.Lerp(moveCompression,targetCompression,Mathf.Clamp01(dt*18f));
            visual.transform.localRotation=Quaternion.Euler(0,0,attacking?attackTilt:moveLean);
            visual.color=combat&&combat.Hurt?new Color(1,.55f,.64f,Mathf.Repeat(Time.time*14,1)>.5f ? .5f : 1f):combat&&combat.Binding?Color.Lerp(Color.white,new Color(1f,.58f,.80f),.5f+.5f*Mathf.Sin(Time.time*26f)):Color.white;
            if(Motion.State==NoaPose.Death||Motion.State==NoaPose.Revive)
            {
                var color=visual.color;
                color.a=Motion.State==NoaPose.Death?0:Mathf.SmoothStep(0,1,Motion.Age/.28f);
                visual.color=color;
            }
            float squash=landingTime>0 && player.Grounded ?
                (.12f+.09f*player.LandingStrength)*Mathf.Pow(landingTime/.13f,2):0;
            float targetStretch=player.Dashing?-.10f:!player.Grounded?Mathf.Clamp(velocity.y*.009f,-.08f,.10f):0;
            poseStretch=Mathf.MoveTowards(poseStretch,targetStretch,dt*1.8f);
            visual.transform.localScale=new Vector3(VisualScale*(1+squash*.4f-poseStretch*.4f+moveCompression*.25f),VisualScale*(1-squash+poseStretch-moveCompression),1);
            landingTime=Mathf.Max(0,landingTime-dt);
            echoClock-=dt;
            if((player.Dashing||player.Grappling||player.Sliding||(attacking&&combat.AttackProgress>.23f))&&echoClock<=0&&dt>0)
            {
                bool reaping=attacking&&w==EclipseWeapon.Scythe;
                echoClock=reaping?.033f:.045f;
                var ghost=new GameObject("Noa crimson echo").AddComponent<SpriteRenderer>();
                ghost.transform.SetPositionAndRotation(visual.transform.position,visual.transform.rotation);
                ghost.transform.localScale=visual.transform.lossyScale;
                ghost.sprite=visual.sprite;ghost.flipX=visual.flipX;
                ghost.sharedMaterial=visual.sharedMaterial;ghost.sortingOrder=2;
                ghost.color=reaping?new Color(.81f,.23f,.64f,.42f):attacking?new Color(1,.08f,.16f,.42f):new Color(.97f,.37f,.56f,.35f);
                float duration=reaping?.34f:.16f;
                echoes.Add(new Echo{renderer=ghost,life=duration,duration=duration});
            }
            for(int i=echoes.Count-1;i>=0;i--)
            {
                var echo=echoes[i];echo.life-=dt;
                if(echo.life<=0){Destroy(echo.renderer.gameObject);echoes.RemoveAt(i);continue;}
                var tint=echo.renderer.color;tint.a=.35f*echo.life/echo.duration;echo.renderer.color=tint;
                echoes[i]=echo;
            }
        }
        void OnDestroy()
        {
            foreach(var echo in echoes)if(echo.renderer)Destroy(echo.renderer.gameObject);
            if(poses!=null)foreach(var pose in poses)if(pose)Destroy(pose);
            if(attacks!=null)foreach(var pose in attacks)if(pose)Destroy(pose);
            if(swordCombo!=null)foreach(var sprite in swordCombo)if(sprite)Destroy(sprite);
            if(starCombo!=null)foreach(var sprite in starCombo)if(sprite)Destroy(sprite);
            foreach(var frames in new[]{axeCombo,bowCombo,scytheCombo})if(frames!=null)foreach(var sprite in frames)if(sprite)Destroy(sprite);
            if(axeSheet)Destroy(axeSheet);if(bowSheet)Destroy(bowSheet);if(scytheSheet)Destroy(scytheSheet);
            if(swordComboSheet)Destroy(swordComboSheet);if(starComboSheet)Destroy(starComboSheet);
            if(attackSheet)Destroy(attackSheet);
            if(heldSprite)Destroy(heldSprite);if(heldAtlas)Destroy(heldAtlas);
            if(blinkTexture)Destroy(blinkTexture);
            if(sheet)Destroy(sheet);
        }
    }
}
