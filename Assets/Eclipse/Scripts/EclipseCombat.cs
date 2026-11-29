using UnityEngine;
using UnityEngine.InputSystem;

namespace Eclipse
{
    public enum EclipseWeapon { None, Knife, Star }
    public enum EclipseAttackKind { Normal, Heavy, Skill }

    // Persistent player health and inventory. Room transitions do not refill health.
    public sealed class EclipseCombat : MonoBehaviour
    {
        public const int MaxHealth=10;
        public int Health { get; private set; }=MaxHealth;
        public bool HasKnife { get; private set; }
        public bool HasStar { get; private set; }
        public EclipseWeapon Weapon { get; private set; }
        public bool Hurt => invulnerability>.55f;
        public int DamageSequence { get; private set; }
        public string Notice { get; private set; }="";
        public float NoticeTime { get; private set; }
        public Sprite EnemyIdle,EnemyAttack,KnifeSprite,StarSprite,Square;
        public Material Material;
        EclipsePlayer player;
        EclipseArena arena;
        Texture2D sheet;
        Sprite[] art;
        AudioSource audioSource;
        AudioClip slash,throwSound,hit,pickup,warning;
        float cooldown,invulnerability,attackTime,attackDuration,knifeSkill,starSkill;
        public EclipseAttackKind AttackKind {get;private set;}
        public float SkillRemaining=>Weapon==EclipseWeapon.Knife?knifeSkill:starSkill;
        bool pendingHit;
        Vector2 finisherLast;
        bool finisherStarted;
        readonly System.Collections.Generic.HashSet<EclipseEnemy> finisherHits=new System.Collections.Generic.HashSet<EclipseEnemy>();
        EclipseAttackKind bufferedAttack;
        float attackBuffer, hitStop, comboWindow;
        public int ComboStep {get;private set;}
        public int ImpactSequence {get;private set;}
        public float ImpactStrength {get;private set;}
        public void Impact(float strength)
        {
            ImpactSequence++;ImpactStrength=strength;
            if(!player||!player.enabled||Time.timeScale<=0)return;
            hitStop=Mathf.Max(hitStop,Mathf.Lerp(.035f,.075f,strength));
            Time.timeScale=.12f;
        }
        void ClearHitStop(){if(hitStop>0&&Mathf.Approximately(Time.timeScale,.12f))Time.timeScale=1f;hitStop=0;}
        public void DungeonNotice(string message){Show(message);}
        public EclipseWeapon ActiveWeapon {get;private set;}
        public float AttackFacing {get;private set;}
        public bool Attacking=>attackTime>0;
        public float AttackProgress=>attackDuration>0?Mathf.Clamp01(1-attackTime/attackDuration):0;
        int lastRespawn;
        public void Setup(Sprite square,Material material)
        {
            Square=square;Material=material;player=GetComponent<EclipsePlayer>();
            var asset=Resources.Load<TextAsset>("Eclipse/CombatSprites");
            if(asset)
            {
                sheet=new Texture2D(2,2,TextureFormat.RGBA32,false);
                if(ImageConversion.LoadImage(sheet,asset.bytes,false)&&sheet.width==512&&sheet.height==512)
                {
                    sheet.filterMode=FilterMode.Bilinear;
                    art=new Sprite[4];
                    for(int i=0;i<4;i++)
                    {
                        Vector2 pivot=i<2?new Vector2(.5f,21f/256f):new Vector2(.5f,.5f);
                        art[i]=Sprite.Create(sheet,new Rect((i%2)*256,(1-i/2)*256,256,256),pivot,256,0,SpriteMeshType.FullRect);
                    }
                    EnemyIdle=art[0];EnemyAttack=art[1];KnifeSprite=art[2];StarSprite=art[3];
                }
            }
            if(!EnemyIdle){Debug.LogWarning("Combat sprite sheet missing; using fallback shapes.");EnemyIdle=EnemyAttack=KnifeSprite=StarSprite=Square;}
            audioSource=gameObject.AddComponent<AudioSource>();audioSource.playOnAwake=false;audioSource.spatialBlend=0;
            slash=Sound("Knife swing",.14f,660,170, .65f,20);
            throwSound=Sound("Star throw",.11f,1000,300,.45f,27);
            hit=Sound("Impact",.17f,115,45,.35f,23);
            pickup=Sound("Weapon pickup",.22f,500,850,.06f,10);
            warning=Sound("Creature attack",.13f,180,90,.35f,21);
        }
        static AudioClip Sound(string name,float seconds,float start,float end,float noiseMix,float decay)
        {
            const int rate=22050;
            var data=new float[Mathf.RoundToInt(rate*seconds)];
            var random=new System.Random(83);float phase=0;
            for(int i=0;i<data.Length;i++)
            {
                float t=(float)i/rate;
                float hz=Mathf.Lerp(start,end,t/seconds);phase+=2*Mathf.PI*hz/rate;
                float tone=Mathf.Sin(phase),noise=(float)random.NextDouble()*2-1;
                data[i]=((1-noiseMix)*tone+noiseMix*noise)*Mathf.Exp(-t*decay)*Mathf.Min(1,t*420)*.6f;
            }
            var clip=AudioClip.Create(name,data.Length,1,rate,false);clip.SetData(data,0);return clip;
        }
        public void RestoreInventory(bool knife,bool star,EclipseWeapon selected,int hp)
        {
            HasKnife=knife;HasStar=star;
            Weapon=Owns(selected)?selected:knife?EclipseWeapon.Knife:star?EclipseWeapon.Star:EclipseWeapon.None;
            Health=Mathf.Clamp(hp,1,MaxHealth); cooldown=0;invulnerability=0;NoticeTime=0;CancelAttack();
            lastRespawn=player.RespawnSequence;attackBuffer=0;knifeSkill=starSkill=0;ClearHitStop();
        }
        public void SetArena(EclipseArena value){arena=value;cooldown=0;attackBuffer=0;ClearHitStop();CancelAttack();}
        void CancelAttack(){attackTime=0;pendingHit=false;comboWindow=0;ComboStep=0;finisherStarted=false;if(player)player.CancelStrike();}
        public bool Owns(EclipseWeapon weapon)=>weapon==EclipseWeapon.Knife?HasKnife:weapon==EclipseWeapon.Star&&HasStar;
        public void Collect(EclipseWeapon weapon)
        {
            if(Owns(weapon))return;
            if(weapon==EclipseWeapon.Knife)HasKnife=true;else if(weapon==EclipseWeapon.Star)HasStar=true;
            if(Weapon==EclipseWeapon.None)Weapon=weapon;
            Show(weapon==EclipseWeapon.Knife?"Knife acquired  /  1: equip":"Throwing star acquired  /  2: equip");
            Play(pickup,.58f);
        }
        public void EnemyHitSound(){Play(hit,.8f);}
        public void EnemyAttackSound(){Play(warning,.4f);}
        void Play(AudioClip clip,float volume){if(audioSource&&clip)audioSource.PlayOneShot(clip,volume);}
        void Show(string message){Notice=message;NoticeTime=2.5f;}
        void Update()
        {
            if(hitStop>0){hitStop-=Time.unscaledDeltaTime;if(hitStop<=0){if(Mathf.Approximately(Time.timeScale,.12f))Time.timeScale=1;hitStop=0;}}
            if(!player||!player.enabled||!arena)return;
            float dt=Time.deltaTime;
            attackBuffer=Mathf.Max(0,attackBuffer-dt);comboWindow=Mathf.Max(0,comboWindow-dt);
            var k=Keyboard.current;var m=Mouse.current;
            if(k!=null&&k.lKey.wasPressedThisFrame){bufferedAttack=EclipseAttackKind.Skill;attackBuffer=.24f;}
            else if(k!=null&&k.kKey.wasPressedThisFrame){bufferedAttack=EclipseAttackKind.Heavy;attackBuffer=.24f;}
            else if((k!=null&&k.jKey.wasPressedThisFrame)||(m!=null&&m.leftButton.wasPressedThisFrame)){bufferedAttack=EclipseAttackKind.Normal;attackBuffer=.40f;}
            knifeSkill=Mathf.Max(0,knifeSkill-dt);starSkill=Mathf.Max(0,starSkill-dt);
            cooldown=Mathf.Max(0,cooldown-dt);invulnerability=Mathf.Max(0,invulnerability-dt);NoticeTime=Mathf.Max(0,NoticeTime-dt);
            if(lastRespawn!=player.RespawnSequence)
            {
                lastRespawn=player.RespawnSequence;Health=MaxHealth;invulnerability=1.15f;attackBuffer=0;CancelAttack();
            }
            if(player.Dashing||player.KnockedBack)CancelAttack();
            if(Attacking)
            {
                attackTime=Mathf.Max(0,attackTime-dt);
                float impactAt=AttackKind==EclipseAttackKind.Normal&&ActiveWeapon==EclipseWeapon.Knife&&ComboStep==0 ? .50f:.30f;
                if(finisherStarted){Vector2 now=transform.position;arena.FinisherSweep(finisherLast,now,AttackFacing,finisherHits);finisherLast=now;}
                if(pendingHit&&AttackProgress>=impactAt)
                {
                    pendingHit=false;
                    int damage=AttackKind==EclipseAttackKind.Heavy?2:1;
                    if(ActiveWeapon==EclipseWeapon.Knife){Play(slash,AttackKind==EclipseAttackKind.Normal ? .65f:.9f);if(AttackKind==EclipseAttackKind.Normal&&ComboStep==3){finisherStarted=true;finisherLast=transform.position;finisherHits.Clear();arena.FinisherSweep(finisherLast,finisherLast,AttackFacing,finisherHits);player.BeginStrike(AttackFacing,3.4f,.19f);arena.Melee(AttackFacing,damage,AttackKind,ComboStep,true);}else arena.Melee(AttackFacing,damage,AttackKind,ComboStep);}
                    else{Play(throwSound,.75f);arena.Throw(AttackFacing,damage,AttackKind,ComboStep);}
                }
                if(!Attacking){finisherStarted=false;player.CancelStrike();}
                return;
            }
            if(k!=null)
            {
                if(k.digit1Key.wasPressedThisFrame&&HasKnife)Weapon=EclipseWeapon.Knife;
                if(k.digit2Key.wasPressedThisFrame&&HasStar)Weapon=EclipseWeapon.Star;
            }
            if(attackBuffer<=0||cooldown>0||player.Dashing||player.KnockedBack)return;
            bool skill=bufferedAttack==EclipseAttackKind.Skill;
            bool heavy=bufferedAttack==EclipseAttackKind.Heavy;
            attackBuffer=0;
            if(Weapon==EclipseWeapon.None){Show("Find a weapon first.");cooldown=.35f;return;}
            if(skill&&SkillRemaining>0){Show("Skill recovering.");return;}
            AttackKind=skill?EclipseAttackKind.Skill:heavy?EclipseAttackKind.Heavy:EclipseAttackKind.Normal;
            if(AttackKind==EclipseAttackKind.Normal){ComboStep=comboWindow>0&&ActiveWeapon==Weapon?(ComboStep+1)%4:0;comboWindow=1.1f;}else{ComboStep=0;comboWindow=0;}
            ActiveWeapon=Weapon;AttackFacing=player.Facing;
            if(skill){if(Weapon==EclipseWeapon.Knife)knifeSkill=5f;else starSkill=6f;
                Show(Weapon==EclipseWeapon.Knife?"CRIMSON WHIRL":"ROSE CONSTELLATION");}
            attackDuration=skill ? .55f:heavy ? .46f:ActiveWeapon==EclipseWeapon.Knife ? .27f:.36f;
            if(AttackKind==EclipseAttackKind.Normal)attackDuration+=ComboStep==3 ? .10f:ComboStep==2 ? .045f:ComboStep==1 ? -.025f:0;
            attackTime=attackDuration;pendingHit=true;finisherStarted=false;
            if(AttackKind==EclipseAttackKind.Normal&&ActiveWeapon==EclipseWeapon.Knife&&ComboStep<3)player.BeginStrike(AttackFacing,ComboStep==0 ? .50f:ComboStep==1 ? .65f:.80f,.12f);
            cooldown=skill ? .75f:heavy ? .65f:attackDuration+.045f;
        }
        public bool Damage(float direction)
        {
            if(invulnerability>0||!player||!player.enabled)return false;
            Health=Mathf.Max(0,Health-1);DamageSequence++;invulnerability=.9f;
            attackBuffer=0;CancelAttack();Play(hit,.85f);player.ApplyKnockback(direction);Impact(.65f);
            if(Health==0)
            {
                player.RespawnAfterDeath();Health=MaxHealth;invulnerability=1.35f;
                Show("Noa has fallen. Returned to checkpoint.");
            }
            return true;
        }
        void OnDestroy()
        {
            ClearHitStop();
            if(art!=null)foreach(var s in art)if(s)Destroy(s);
            if(sheet)Destroy(sheet);
            foreach(var c in new[]{slash,throwSound,hit,pickup,warning})if(c)Destroy(c);
        }
    }
}
