using UnityEngine;
using System.Collections.Generic;

namespace Eclipse
{
    public sealed class EclipseSpriteCharacter : MonoBehaviour
    {
        struct Echo { public SpriteRenderer renderer; public float life,duration; }
        readonly List<Echo> echoes=new List<Echo>();
        readonly Stack<SpriteRenderer> echoPool=new Stack<SpriteRenderer>();
        public readonly NoaAnimationMachine Motion=new NoaAnimationMachine();
        Texture2D blinkTexture;
        Texture2D sheet,attackSheet;
        Sprite[] attacks, swordCombo, starCombo,axeCombo,bowCombo,scytheCombo;
        Texture2D swordComboSheet, starComboSheet,axeSheet,bowSheet,scytheSheet;
        public const float VisualScale=2f*EclipsePlayer.HeroScale;
        Sprite[] poses,lilyCombat,lilyExtra,lilyGrace,noaSignature;
        Texture2D lilyCombatSheet,lilyExtraSheet,lilyGraceSheet,noaSignatureSheet;
        bool lily;
        SpriteRenderer visual,heldLantern,solarWard,groundShadow;
        Texture2D wardTexture,shadowTexture;
        Sprite wardSprite,shadowSprite;
        Texture2D heldAtlas;
        Sprite heldSprite;
        EclipsePlayer player;
        EclipseCombat combat;
        Rigidbody2D body;
        float landingTime, echoClock, poseStretch,moveLean,moveCompression;
        int lastLanding;

        public void Reload(Material shared)
        {
            if(visual){visual.gameObject.SetActive(false);Destroy(visual.gameObject);}
            if(heldLantern){heldLantern.gameObject.SetActive(false);Destroy(heldLantern.gameObject);}
            if(solarWard){solarWard.gameObject.SetActive(false);Destroy(solarWard.gameObject);}
            if(groundShadow){groundShadow.gameObject.SetActive(false);Destroy(groundShadow.gameObject);}
            Release();echoes.Clear();
            visual=null;heldLantern=null;solarWard=null;groundShadow=null;poses=null;attacks=null;swordCombo=null;starCombo=null;axeCombo=null;bowCombo=null;scytheCombo=null;lilyCombat=null;lilyExtra=null;lilyGrace=null;noaSignature=null;
            sheet=blinkTexture=attackSheet=swordComboSheet=starComboSheet=axeSheet=bowSheet=scytheSheet=lilyCombatSheet=lilyExtraSheet=lilyGraceSheet=noaSignatureSheet=wardTexture=shadowTexture=heldAtlas=null;
            wardSprite=shadowSprite=heldSprite=null;
            Motion.Play(NoaPose.Idle,0);
            if(!Build(shared))Debug.LogError("Unable to load character sprite atlas.");
        }
        public bool Build(Material shared)
        {
            combat=GetComponent<EclipseCombat>();
            lily=combat&&combat.IsLily;
            var asset=Resources.Load<TextAsset>("Eclipse/"+(lily?"LilyAnimation":"NoaAnimation"));
            if(!asset)return false;
            sheet=new Texture2D(2,2,TextureFormat.RGBA32,false);
            if(!ImageConversion.LoadImage(sheet,asset.bytes,false))return false;
            if(sheet.width!=768||sheet.height!=384)return false;
            sheet.filterMode=FilterMode.Bilinear;sheet.wrapMode=TextureWrapMode.Clamp;
            poses=new Sprite[9];
            // Auto-align feet X/Y pivot for Lily's grounded poses so Idle, Walk & Combat match 1:1 with zero sliding.
            Color32[] basePixels=lily?sheet.GetPixels32():null;
            for(int i=0;i<8;i++)
            {
                int cx=(i%4)*192, cy=(1-i/4)*192;
                Vector2 pivot=lily&&i<4?MeasureFeetPivot(basePixels,sheet.width,cx,cy,192,192):new Vector2(.5f,16f/192f);
                poses[i]=Sprite.Create(sheet,new Rect(cx,cy,192,192),pivot,150f,0,SpriteMeshType.FullRect);
            }
            // Close the visible eye for one frame using colors from the original idle cell (for both Noa & Lily!).
            blinkTexture=new Texture2D(192,192,TextureFormat.RGBA32,false);
            blinkTexture.SetPixels(sheet.GetPixels(0,192,192,192));
            if(lily)
            {
                // Detect Lily's warm amber eye pixels in head area and draw a natural closed eyelid lash
                int minEx=192,maxEx=-1,minEy=192,maxEy=-1;
                for(int y=126;y<=154;y++)for(int x=92;x<=126;x++)
                {
                    Color c=blinkTexture.GetPixel(x,y);
                    if(c.a>.8f&&c.r>.65f&&c.g>.30f&&c.g<.68f&&c.b<.28f)
                    {if(x<minEx)minEx=x;if(x>maxEx)maxEx=x;if(y<minEy)minEy=y;if(y>maxEy)maxEy=y;}
                }
                if(maxEx>=minEx)
                {
                    Color skin=new Color(.98f,.91f,.85f,1f);
                    Color lash=new Color(.24f,.17f,.15f,1f);
                    int midY=(minEy+maxEy)/2;
                    for(int y=minEy-1;y<=maxEy+1;y++)for(int x=minEx-1;x<=maxEx+1;x++)
                        blinkTexture.SetPixel(x,y,y==midY?lash:skin);
                }
                blinkTexture.Apply();
                poses[8]=Sprite.Create(blinkTexture,new Rect(0,0,192,192),poses[0].pivot/192f,150f,0,SpriteMeshType.FullRect);
            }
            else
            {
                Color skin=blinkTexture.GetPixel(106,191-55);
                Color lash=blinkTexture.GetPixel(105,191-48);
                for(int y=48;y<=54;y++)
                    for(int x=103;x<=108;x++)
                        blinkTexture.SetPixel(x,191-y,y==(x==103||x==108?50:51)?lash:skin);
                blinkTexture.Apply();
                poses[8]=Sprite.Create(blinkTexture,new Rect(0,0,192,192),poses[0].pivot/192f,150f,0,SpriteMeshType.FullRect);
            }
            var attackAsset=lily?null:Resources.Load<TextAsset>("Eclipse/NoaAttacks");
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
            if(lily)
            {
                // Calibrated PPU + per-frame feet-center pivot + tone harmonization so Lily's attack model matches her Idle model 1:1!
                lilyCombat=LoadCombo("LilyCombat",out lilyCombatSheet,5,147f,true,true);
                lilyExtra=LoadCombo("LilyExtra",out lilyExtraSheet,2,145f,true,false);
                lilyGrace=LoadCombo("LilyGrace",out lilyGraceSheet,2,148f,true,false);
                swordCombo=LoadCombo("LilySwordCombo",out swordComboSheet,4,140f,true,true);
                starCombo=LoadCombo("LilyStarCombo",out starComboSheet,4,141f,true,true);
                axeCombo=LoadCombo("LilyAxeCombo",out axeSheet,5,146f,true,true);
                bowCombo=LoadCombo("LilyBowCombo",out bowSheet,5,150f,true,true);
                scytheCombo=LoadCombo("LilyScytheCombo",out scytheSheet,7,144f,true,true);
            }
            else
            {
            noaSignature=LoadCombo("NoaSignature",out noaSignatureSheet,1);
            swordCombo=LoadCombo("NoaSwordCombo",out swordComboSheet);
            starCombo=LoadCombo("NoaStarCombo",out starComboSheet);
            axeCombo=LoadCombo("NoaAxeCombo",out axeSheet,5);
            bowCombo=LoadCombo("NoaBowCombo",out bowSheet,5);
            scytheCombo=LoadCombo("NoaScytheCombo",out scytheSheet,7);
            }
            player=GetComponent<EclipsePlayer>();body=GetComponent<Rigidbody2D>();combat=GetComponent<EclipseCombat>();
            var artwork=new GameObject(combat.HeroName+" - sprite animation");
            artwork.transform.SetParent(transform,false);
            artwork.transform.localPosition=new Vector3(0,-GetComponent<CapsuleCollider2D>().size.y*.5f+.025f,0);
            visual=artwork.AddComponent<SpriteRenderer>();
            visual.sprite=poses[0];visual.sortingOrder=8;
            if(shared)visual.sharedMaterial=shared;
            var equipment=Resources.Load<TextAsset>("Eclipse/EclipseEquipmentIcons");
            if(equipment){heldAtlas=new Texture2D(2,2,TextureFormat.RGBA32,false);if(ImageConversion.LoadImage(heldAtlas,equipment.bytes,false)&&heldAtlas.width==768&&heldAtlas.height==512){heldAtlas.filterMode=FilterMode.Bilinear;heldSprite=Sprite.Create(heldAtlas,new Rect(512,0,256,256),new Vector2(.5f,.5f),256,0,SpriteMeshType.FullRect);var lamp=new GameObject("Equipped lantern");lamp.transform.SetParent(transform,false);heldLantern=lamp.AddComponent<SpriteRenderer>();heldLantern.sprite=heldSprite;heldLantern.sortingOrder=10;heldLantern.sharedMaterial=shared;heldLantern.enabled=false;}}
            if(lily)
            {
                wardTexture=new Texture2D(128,128,TextureFormat.RGBA32,false);
                var pixels=new Color[128*128];
                for(int y=0;y<128;y++)for(int x=0;x<128;x++)
                {
                    Vector2 q=new Vector2((x-63.5f)/60f,(y-63.5f)/60f);
                    float a=Mathf.Atan2(q.y,q.x),r=q.magnitude;
                    float petal=.80f+.105f*Mathf.Cos(a*6);
                    float line=Mathf.Exp(-Mathf.Pow((r-petal)/.027f,2));
                    float ring=Mathf.Exp(-Mathf.Pow((r-.96f)/.014f,2));
                    pixels[y*128+x]=new Color(1f,.80f,.33f,Mathf.Clamp01(line*.8f+ring*.46f));
                }
                wardTexture.SetPixels(pixels);wardTexture.Apply();wardTexture.filterMode=FilterMode.Bilinear;
                wardSprite=Sprite.Create(wardTexture,new Rect(0,0,128,128),new Vector2(.5f,.5f),64f);
                solarWard=new GameObject("Solar lily ward").AddComponent<SpriteRenderer>();
                solarWard.transform.SetParent(transform,false);solarWard.sharedMaterial=shared;solarWard.sprite=wardSprite;solarWard.sortingOrder=10;solarWard.enabled=false;
            }
            // Soft elliptical ground contact shadow to visually anchor character feet onto stone floors
            shadowTexture=new Texture2D(64,32,TextureFormat.RGBA32,false);
            var spx=new Color[64*32];
            for(int y=0;y<32;y++)for(int x=0;x<64;x++)
            {
                float u=(x+.5f)/64f*2f-1f,v=(y+.5f)/32f*2f-1f;
                float r=Mathf.Sqrt(u*u+v*v);
                spx[y*64+x]=new Color(.02f,.008f,.03f,Mathf.Pow(Mathf.Clamp01(1f-r),1.8f)*.56f);
            }
            shadowTexture.SetPixels(spx);shadowTexture.Apply();shadowTexture.filterMode=FilterMode.Bilinear;shadowTexture.wrapMode=TextureWrapMode.Clamp;
            shadowSprite=Sprite.Create(shadowTexture,new Rect(0,0,64,32),new Vector2(.5f,.5f),64f);
            groundShadow=new GameObject(combat.HeroName+" contact shadow").AddComponent<SpriteRenderer>();
            groundShadow.transform.SetParent(transform,false);groundShadow.sprite=shadowSprite;groundShadow.sortingOrder=1;
            if(shared)groundShadow.sharedMaterial=shared;
            return true;
        }

        static Vector2 MeasureFeetPivot(Color32[] pixels,int tw,int x0,int y0,int cw,int ch)
        {
            int minY=ch;
            for(int y=0;y<ch;y++)
            {
                int rowOff=(y0+y)*tw+x0;
                for(int x=0;x<cw;x++)
                    if(pixels[rowOff+x].a>50){minY=y;goto FoundBottom;}
            }
            FoundBottom:
            if(minY>=ch)return new Vector2(.5f,16f/ch);
            int fMin=cw,fMax=-1;
            int bandTop=Mathf.Min(ch-1,minY+16);
            for(int y=minY;y<=bandTop;y++)
            {
                int rowOff=(y0+y)*tw+x0;
                for(int x=0;x<cw;x++)
                    if(pixels[rowOff+x].a>65){if(x<fMin)fMin=x;if(x>fMax)fMax=x;}
            }
            float cx=fMax>=fMin?Mathf.Clamp((fMin+fMax)*.5f,cw*.25f,cw*.75f):cw*.5f;
            return new Vector2(cx/cw,Mathf.Clamp(minY,0,ch/3)/(float)ch);
        }

        static void HarmonizeLilyTone(Texture2D tex)
        {
            // Gently warm & brighten Lily's combat sheets so her blonde hair & navy coat match LilyAnimation seamlessly.
            var px=tex.GetPixels32();
            for(int i=0;i<px.Length;i++)
            {
                if(px[i].a<12)continue;
                float r=px[i].r/255f, g=px[i].g/255f, b=px[i].b/255f;
                float lum=r*.30f+g*.59f+b*.11f;
                if(lum>.34f) { r=Mathf.Clamp01(r*1.06f+.015f); g=Mathf.Clamp01(g*1.045f+.010f); b=Mathf.Clamp01(b*1.01f); }
                else if(lum>.08f) { r=Mathf.Clamp01(r*.94f); g=Mathf.Clamp01(g*.95f); b=Mathf.Clamp01(b*1.04f); }
                px[i]=new Color32((byte)Mathf.RoundToInt(r*255f),(byte)Mathf.RoundToInt(g*255f),(byte)Mathf.RoundToInt(b*255f),px[i].a);
            }
            tex.SetPixels32(px);tex.Apply();
        }

        Sprite[] LoadCombo(string name,out Texture2D texture,int rows=4,float ppu=150f,bool autoFeetPivot=false,bool harmonizeTone=false)
        {
            texture=null;var asset=Resources.Load<TextAsset>("Eclipse/"+name);if(!asset)return null;
            texture=new Texture2D(2,2,TextureFormat.RGBA32,false);
            if(!ImageConversion.LoadImage(texture,asset.bytes,false)||texture.width!=1024||texture.height!=rows*256){Destroy(texture);texture=null;return null;}
            if(harmonizeTone)HarmonizeLilyTone(texture);
            texture.filterMode=FilterMode.Bilinear;texture.wrapMode=TextureWrapMode.Clamp;
            Color32[] pixels=autoFeetPivot?texture.GetPixels32():null;
            var frames=new Sprite[rows*4];
            for(int i=0;i<frames.Length;i++)
            {
                int cx=(i%4)*256, cy=(rows-1-i/4)*256;
                Vector2 pivot=autoFeetPivot?MeasureFeetPivot(pixels,texture.width,cx,cy,256,256):new Vector2(.5f,16f/256f);
                frames[i]=Sprite.Create(texture,new Rect(cx,cy,256,256),pivot,ppu,0,SpriteMeshType.FullRect);
            }
            return frames;
        }
        // Grip centers in the active (third) cell of each 256-pixel sword row.
        static readonly Vector2[] swordGrips={
            new Vector2(164,186),new Vector2(180,144),new Vector2(170,154),new Vector2(179,97)
        };
        public Vector2 SwordGrip(EclipseAttackKind kind,int row,float facing)
        {
            if(!visual)return transform.position;
            float ppu=visual.sprite?visual.sprite.pixelsPerUnit:150f;
            float pivX=visual.sprite?visual.sprite.pivot.x:128f;
            float pivY=visual.sprite?visual.sprite.pivot.y:16f;
            if(lily){Vector2[] grips={new Vector2(175,183),new Vector2(182,178),new Vector2(175,146),new Vector2(183,155)};Vector2 g=grips[Mathf.Clamp(row,0,3)];return visual.transform.TransformPoint(new Vector3((g.x-pivX)*facing/ppu,(256f-g.y-pivY)/ppu,0));}
            Vector2 grip=kind==EclipseAttackKind.Normal&&swordCombo!=null?swordGrips[row]:new Vector2(185,181);
            return visual.transform.TransformPoint(new Vector3((grip.x-128)*facing/150f,(240-grip.y)/150f,0));
        }
        // Pixel anchors measured at the center of the bow in each release pose (frame 3).
        public Vector2 BowReleasePoint(EclipseAttackKind kind,int combo,float facing)
        {
            if(lily&&visual)return visual.transform.TransformPoint(new Vector3(.39f*facing,.74f,0));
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
                var fallen=new GameObject(combat.HeroName+" fall").AddComponent<SpriteRenderer>();
                fallen.sprite=lily&&lilyExtra!=null?lilyExtra[7]:poses[7];
                fallen.flipX=player.Facing<0;
                fallen.sharedMaterial=visual.sharedMaterial;
                fallen.sortingOrder=visual.sortingOrder;
                fallen.transform.SetPositionAndRotation(visual.transform.position,Quaternion.Euler(0,0,lily?0:-player.Facing*55));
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
            if(!lily&&combat.CharacterCasting&&noaSignature!=null)visual.sprite=noaSignature[Mathf.Clamp(Mathf.FloorToInt((1-combat.SignatureCast/.45f)*4),0,3)];
            else if(lily&&combat.CharacterCasting&&lilyExtra!=null)visual.sprite=lilyExtra[combat.SignatureCast>.23f?5:6];
            else if(lily&&Motion.State==NoaPose.DrawBow&&bowCombo!=null)visual.sprite=bowCombo[12+(combat.BowCharge>.2f?1:0)];
            else if(lily&&Motion.State==NoaPose.DrawBow&&lilyCombat!=null)visual.sprite=lilyCombat[12+(combat.BowCharge>.2f?1:0)];
            else if(lily&&unique)visual.sprite=combo[row*4+combat.PoseFrame];
            else if(lily&&attacking&&lilyCombat!=null&&(int)w>=(int)EclipseWeapon.Knife&&(int)w<=(int)EclipseWeapon.Scythe)
            {
                visual.sprite=lilyCombat[((int)w-1)*4+combat.PoseFrame];
                unique=true;
            }
            else if(lily&&lilyGrace!=null&&(Motion.State==NoaPose.WallSlide||Motion.State==NoaPose.Hang))visual.sprite=lilyGrace[Mathf.FloorToInt(Motion.Age*5f)%4];
            else if(lily&&lilyGrace!=null&&Motion.State==NoaPose.Pickup)visual.sprite=lilyGrace[4+Mathf.Clamp(Mathf.FloorToInt(Motion.Age/.36f*4),0,3)];
            else if(lily&&lilyExtra!=null&&LilyExtraFrame(Motion.State)>=0)visual.sprite=lilyExtra[LilyExtraFrame(Motion.State)];
            else if(Motion.State==NoaPose.DrawBow&&bowCombo!=null)visual.sprite=bowCombo[12+Mathf.Min(1,Mathf.FloorToInt(combat.BowCharge*2))];
            else if(unique)visual.sprite=combo[row*4+combat.PoseFrame];
            else if(attacking&&attacks!=null)visual.sprite=attacks[(combat.ActiveWeapon==EclipseWeapon.Knife?0:3)+Mathf.Min(2,combat.PoseFrame)];
            else visual.sprite=poses[lily?LilyMotionFrame(Motion.State,next):next];
            visual.flipX=(attacking?combat.AttackFacing:player.WallSliding?(lily&&lilyGrace!=null?player.WallDir:-player.WallDir):player.Facing)<0;
            if(solarWard){solarWard.enabled=combat.ShieldRemaining>0;solarWard.transform.localScale=Vector3.one*(1.18f*EclipsePlayer.HeroScale+.035f*Mathf.Sin(Time.time*6));solarWard.transform.localRotation=Quaternion.Euler(0,0,Time.time*26);solarWard.color=new Color(1f,1f,1f,.60f+.22f*Mathf.Sin(Time.time*5));}
            if(heldLantern){heldLantern.enabled=combat&&combat.Weapon==EclipseWeapon.Lantern;float side=player.Facing;heldLantern.transform.localPosition=new Vector3(side*.48f*EclipsePlayer.HeroScale,.02f+Mathf.Sin(Time.time*7)*.045f,0);heldLantern.transform.localScale=Vector3.one*.83f*EclipsePlayer.HeroScale;heldLantern.flipX=side<0;}
            float attackTilt=!unique&&attacking&&combat.AttackKind==EclipseAttackKind.Normal?Mathf.Sin(combat.AttackProgress*Mathf.PI)*(combat.ComboStep==1?10:combat.ComboStep==2?-8:0)*combat.AttackFacing:0;
            float targetLean=0,targetCompression=0;
            if(!attacking)
            {
                if(player.Wading){targetLean=moving?-player.Facing*26f:Mathf.Sin(Time.time*4f)*6f;targetCompression=.08f;}
                else if(player.Dashing){targetLean=0f;targetCompression=0f;}
                else if(player.Sliding){targetLean=0f;targetCompression=.16f;}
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
            targetCompression+=lily&&lilyGrace!=null&&Motion.State==NoaPose.Pickup?0:Motion.Compression;
            switch(Motion.State)
            {
                case NoaPose.Death:targetLean=lily?0:player.Facing*72;break;
                case NoaPose.Stun:case NoaPose.Knockback:targetLean=player.Facing*22;break;
                case NoaPose.Knockdown:targetLean=player.Facing*45;break;
                case NoaPose.OpenChest:case NoaPose.Pickup:targetLean=lily&&Motion.State==NoaPose.Pickup?0:-player.Facing*12;break;
                case NoaPose.Rest:targetLean=-player.Facing*5;break;
            }
            moveLean=Mathf.Lerp(moveLean,targetLean,Mathf.Clamp01(dt*15f));
            moveCompression=Mathf.Lerp(moveCompression,targetCompression,Mathf.Clamp01(dt*18f));
            float diveTilt=player.Diving?-player.Facing*34f:0f;
            visual.transform.localRotation=Quaternion.Euler(0,0,player.Diving?diveTilt:attacking?attackTilt:moveLean);
            visual.color=combat&&combat.Hurt?new Color(1,.55f,.64f,Mathf.Repeat(Time.time*14,1)>.5f ? .5f : 1f):combat&&combat.Binding?Color.Lerp(Color.white,new Color(1f,.58f,.80f),.5f+.5f*Mathf.Sin(Time.time*26f)):Color.white;
            if(combat.CharacterCasting)visual.color=lily?new Color(1f,.89f,.48f):new Color(1f,.46f,.55f);
            if(Motion.State==NoaPose.Death||Motion.State==NoaPose.Revive)
            {
                var color=visual.color;
                color.a=Motion.State==NoaPose.Death?0:Mathf.SmoothStep(0,1,Motion.Age/.28f);
                visual.color=color;
            }
            float squash=landingTime>0 && player.Grounded ?
                (.12f+.09f*player.LandingStrength)*Mathf.Pow(landingTime/.13f,2):0;
            float idleBreath=player.Grounded&&!moving&&!attacking?Mathf.Sin(Time.time*2.6f)*.018f:0f;
            float targetStretch=player.FastFalling?.14f:player.Diving?-.08f:player.Dashing?0f:!player.Grounded?Mathf.Clamp(velocity.y*.009f,-.08f,.10f):idleBreath;
            poseStretch=Mathf.MoveTowards(poseStretch,targetStretch,dt*2.4f);
            visual.transform.localScale=new Vector3(VisualScale*(1+squash*.4f-poseStretch*.4f+moveCompression*.25f),VisualScale*(1-squash+poseStretch-moveCompression),1);
            if(groundShadow)
            {
                var hit=Physics2D.Raycast(transform.position,Vector2.down,4.2f,EclipsePlayer.WalkableMask);
                if(hit&&Motion.State!=NoaPose.Death)
                {
                    float dist=Mathf.Max(0f,transform.position.y-GetComponent<CapsuleCollider2D>().size.y*.5f-hit.point.y);
                    float t=Mathf.Clamp01(1f-dist/3.2f);
                    groundShadow.enabled=t>.05f;
                    groundShadow.transform.position=new Vector3(transform.position.x,hit.point.y+.02f,0f);
                    float wShadow=(.92f+.20f*t)*EclipsePlayer.HeroScale;
                    groundShadow.transform.localScale=new Vector3(wShadow,wShadow*.48f,1f);
                    groundShadow.color=new Color(1f,1f,1f,t*.85f);
                }
                else groundShadow.enabled=false;
            }
            landingTime=Mathf.Max(0,landingTime-dt);
            echoClock-=dt;
            if((player.Dashing||player.Diving||player.FastFalling||player.Grappling||player.Sliding||(attacking&&combat.AttackProgress>.23f))&&echoClock<=0&&dt>0)
            {
                bool reaping=attacking&&w==EclipseWeapon.Scythe;
                echoClock=reaping?.033f:(player.Diving||player.FastFalling)?.032f:.045f;
                SpriteRenderer ghost=null;
                while(echoPool.Count>0&&!ghost)ghost=echoPool.Pop();
                if(!ghost)ghost=new GameObject(combat.HeroName+" echo").AddComponent<SpriteRenderer>();
                else ghost.gameObject.SetActive(true);
                ghost.transform.SetPositionAndRotation(visual.transform.position,visual.transform.rotation);
                ghost.transform.localScale=visual.transform.lossyScale;
                ghost.sprite=visual.sprite;ghost.flipX=visual.flipX;
                ghost.sharedMaterial=visual.sharedMaterial;ghost.sortingOrder=2;
                ghost.color=lily?new Color(1f,.78f,.32f,.42f):reaping?new Color(.81f,.23f,.64f,.42f):(attacking||player.Diving)?new Color(1,.08f,.16f,.42f):new Color(.97f,.37f,.56f,.35f);
                float duration=reaping?.34f:.16f;
                echoes.Add(new Echo{renderer=ghost,life=duration,duration=duration});
            }
            for(int i=echoes.Count-1;i>=0;i--)
            {
                var echo=echoes[i];echo.life-=dt;
                if(echo.life<=0)
                {
                    if(echo.renderer){echo.renderer.gameObject.SetActive(false);echoPool.Push(echo.renderer);}
                    echoes.RemoveAt(i);continue;
                }
                var tint=echo.renderer.color;tint.a=.35f*echo.life/echo.duration;echo.renderer.color=tint;
                echoes[i]=echo;
            }
        }
        int LilyExtraFrame(NoaPose p)
        {
            switch(p)
            {
                case NoaPose.WallSlide:case NoaPose.Hang:return 0;
                case NoaPose.Climb:return 1;
                case NoaPose.OpenChest:case NoaPose.Pickup:return 2;
                case NoaPose.Stun:case NoaPose.Knockback:return 3;
                case NoaPose.Rest:return 4;
                case NoaPose.Charge:return 5;
                case NoaPose.Heal:return 6;
                case NoaPose.Knockdown:case NoaPose.Death:return 7;
                default:return -1;
            }
        }
        int LilyMotionFrame(NoaPose p,int fallback)
        {
            switch(p)
            {
                case NoaPose.Walk:case NoaPose.Run:return 1+(fallback-1)%3;
                case NoaPose.Rise:case NoaPose.Launch:case NoaPose.WallKick:return 4;
                case NoaPose.Fall:case NoaPose.Apex:return 5;
                case NoaPose.LandSoft:case NoaPose.LandHard:case NoaPose.Anticipate:return 6;
                default:return fallback;
            }
        }
        void OnDestroy(){Release();}
        void Release()
        {
            foreach(var echo in echoes)if(echo.renderer)Destroy(echo.renderer.gameObject);
            while(echoPool.Count>0){var r=echoPool.Pop();if(r)Destroy(r.gameObject);}
            if(poses!=null)foreach(var pose in new HashSet<Sprite>(poses))if(pose)Destroy(pose);
            foreach(var frames in new[]{lilyCombat,lilyExtra,lilyGrace,noaSignature})if(frames!=null)foreach(var sprite in frames)if(sprite)Destroy(sprite);
            if(noaSignatureSheet)Destroy(noaSignatureSheet);if(lilyCombatSheet)Destroy(lilyCombatSheet);if(lilyExtraSheet)Destroy(lilyExtraSheet);if(lilyGraceSheet)Destroy(lilyGraceSheet);
            if(attacks!=null)foreach(var pose in attacks)if(pose)Destroy(pose);
            if(swordCombo!=null)foreach(var sprite in swordCombo)if(sprite)Destroy(sprite);
            if(starCombo!=null)foreach(var sprite in starCombo)if(sprite)Destroy(sprite);
            foreach(var frames in new[]{axeCombo,bowCombo,scytheCombo})if(frames!=null)foreach(var sprite in frames)if(sprite)Destroy(sprite);
            if(axeSheet)Destroy(axeSheet);if(bowSheet)Destroy(bowSheet);if(scytheSheet)Destroy(scytheSheet);
            if(swordComboSheet)Destroy(swordComboSheet);if(starComboSheet)Destroy(starComboSheet);
            if(attackSheet)Destroy(attackSheet);
            if(heldSprite)Destroy(heldSprite);if(heldAtlas)Destroy(heldAtlas);
            if(wardSprite)Destroy(wardSprite);if(wardTexture)Destroy(wardTexture);
            if(shadowSprite)Destroy(shadowSprite);if(shadowTexture)Destroy(shadowTexture);
            if(blinkTexture)Destroy(blinkTexture);
            if(sheet)Destroy(sheet);
        }
    }
}
