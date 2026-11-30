using UnityEngine;
using UnityEngine.InputSystem;

namespace Eclipse
{
    public enum EclipseWeapon { None, Knife, Star, Axe, Bow, Scythe, Lantern }
    public enum EclipseAttackKind { Normal, Heavy, Skill }

    // Persistent player health and inventory. Room transitions do not refill health.
    public sealed class EclipseCombat : MonoBehaviour
    {
        public const int MaxHealth=10;
        public const int BindCost=50;
        public const int BindHealAmount=3;
        const float BindDuration=0.65f;
        public int Health { get; private set; }=MaxHealth;
        public bool HasKnife { get; private set; }
        public bool HasStar { get; private set; }
        public bool HasAxe {get;private set;}
        public bool HasBow {get;private set;}
        public bool HasScythe {get;private set;}
        public int EclipseEnergy {get;private set;}
        public event System.Action InventoryChanged;
        EclipseWeapon queuedWeapon;
        float bowCharge;
        bool chargingBow;
        public static bool IsMelee(EclipseWeapon w)=>w==EclipseWeapon.Knife||w==EclipseWeapon.Axe||w==EclipseWeapon.Scythe;
        public static int ComboCount(EclipseWeapon w)=>w==EclipseWeapon.Scythe?5:w==EclipseWeapon.Axe||w==EclipseWeapon.Bow?3:4;
        public static string WeaponName(EclipseWeapon w)=>w==EclipseWeapon.Knife?"Sword":w==EclipseWeapon.Star?"Throwing star":w.ToString();
        public void GainEnergy(int amount){EclipseEnergy=Mathf.Clamp(EclipseEnergy+amount,0,100);}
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
        AudioClip slash,throwSound,hit,pickup,warning,healSound;
        float cooldown,invulnerability,attackTime,attackDuration,bindTime;
        public bool Binding=>bindTime>0;
        public float BindProgress=>bindTime>0?Mathf.Clamp01(1f-bindTime/BindDuration):0f;
        public int AttackDirY {get;private set;}
        int bufferedDirY;
        public EclipseAttackKind AttackKind {get;private set;}
        readonly float[] skillTimers=new float[7];
        public float SkillRemaining=>skillTimers[(int)Weapon];
        public bool ChargingBow=>chargingBow;
        public float BowCharge=>bowCharge;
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
            healSound=Sound("Bind heal",.28f,420,780,.05f,9);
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
        public void RestoreInventory(bool knife,bool star,EclipseWeapon selected,int hp,bool axe=false,bool bow=false,bool scythe=false,int energy=0)
        {
            HasKnife=knife;HasStar=star;HasAxe=axe;HasBow=bow;HasScythe=scythe;EclipseEnergy=Mathf.Clamp(energy,0,100);
            System.Array.Clear(skillTimers,0,skillTimers.Length);
            Weapon=Owns(selected)?selected:knife?EclipseWeapon.Knife:star?EclipseWeapon.Star:axe?EclipseWeapon.Axe:bow?EclipseWeapon.Bow:scythe?EclipseWeapon.Scythe:EclipseWeapon.None;
            Health=Mathf.Clamp(hp,1,MaxHealth); cooldown=0;invulnerability=0;NoticeTime=0;CancelAttack();
            lastRespawn=player.RespawnSequence;attackBuffer=0;queuedWeapon=EclipseWeapon.None;ClearHitStop();
        }
        public void SetArena(EclipseArena value){arena=value;cooldown=0;attackBuffer=0;queuedWeapon=EclipseWeapon.None;ClearHitStop();CancelAttack();}
        void CancelBind(){bindTime=0;if(player)player.Binding=false;}
        void CancelAttack(){chargingBow=false;bowCharge=0;attackTime=0;pendingHit=false;comboWindow=0;ComboStep=0;finisherStarted=false;CancelBind();if(player)player.CancelStrike();}
        public bool Owns(EclipseWeapon weapon)=>weapon==EclipseWeapon.Knife?HasKnife:weapon==EclipseWeapon.Star?HasStar:weapon==EclipseWeapon.Axe?HasAxe:weapon==EclipseWeapon.Bow?HasBow:weapon==EclipseWeapon.Scythe?HasScythe:weapon==EclipseWeapon.Lantern;
        public void Collect(EclipseWeapon weapon)
        {
            if(Owns(weapon))return;
            if(weapon==EclipseWeapon.Knife)HasKnife=true;else if(weapon==EclipseWeapon.Star)HasStar=true;else if(weapon==EclipseWeapon.Axe)HasAxe=true;else if(weapon==EclipseWeapon.Bow)HasBow=true;else if(weapon==EclipseWeapon.Scythe){HasScythe=true;GainEnergy(50);}else return;
            if(Weapon==EclipseWeapon.None)Weapon=weapon;
            Show(WeaponName(weapon)+" acquired  /  "+(int)weapon+": equip");
            Play(pickup,.58f);InventoryChanged?.Invoke();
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
            {if(EclipseInput.Shortcut(Key.Digit1)&&HasKnife)queuedWeapon=EclipseWeapon.Knife;else if(EclipseInput.Shortcut(Key.Digit2)&&HasStar)queuedWeapon=EclipseWeapon.Star;else if(EclipseInput.Shortcut(Key.Digit3)&&HasAxe)queuedWeapon=EclipseWeapon.Axe;else if(EclipseInput.Shortcut(Key.Digit4)&&HasBow)queuedWeapon=EclipseWeapon.Bow;else if(EclipseInput.Shortcut(Key.Digit5)&&HasScythe)queuedWeapon=EclipseWeapon.Scythe;}
            if(EclipseInput.Pressed(EclipseAction.EquipLantern))queuedWeapon=EclipseWeapon.Lantern;
            if(EclipseInput.Pressed(EclipseAction.NextWeapon)||EclipseInput.Pressed(EclipseAction.PreviousWeapon))
            {
                int direction=EclipseInput.Pressed(EclipseAction.NextWeapon)?1:-1;
                int current=Weapon==EclipseWeapon.None?(direction>0?0:7):(int)Weapon;
                for(int n=1;n<=6;n++){var candidate=(EclipseWeapon)(((current-1+direction*n+12)%6)+1);if(candidate==EclipseWeapon.Lantern||Owns(candidate)){queuedWeapon=candidate;break;}}
            }
            int aimY=EclipseInput.Vertical>.5f?1:EclipseInput.Vertical<-.5f&&!player.Grounded?-1:0;
            if(EclipseInput.Pressed(EclipseAction.Skill)){bufferedAttack=EclipseAttackKind.Skill;bufferedDirY=0;attackBuffer=.24f;}
            else if(EclipseInput.Pressed(EclipseAction.Heavy)&&Weapon==EclipseWeapon.Bow&&!Attacking&&!Binding&&cooldown<=0&&!player.Dashing&&!player.KnockedBack){chargingBow=true;bowCharge=0;attackBuffer=0;AttackDirY=aimY;}
            else if(EclipseInput.Pressed(EclipseAction.Heavy)){bufferedAttack=EclipseAttackKind.Heavy;bufferedDirY=aimY;attackBuffer=.24f;}
            else if(EclipseInput.Pressed(EclipseAction.Attack)){bufferedAttack=EclipseAttackKind.Normal;bufferedDirY=aimY;attackBuffer=.60f;}
            for(int i=1;i<skillTimers.Length;i++)skillTimers[i]=Mathf.Max(0,skillTimers[i]-dt);
            cooldown=Mathf.Max(0,cooldown-dt);invulnerability=Mathf.Max(0,invulnerability-dt);NoticeTime=Mathf.Max(0,NoticeTime-dt);
            if(lastRespawn!=player.RespawnSequence)
            {
                lastRespawn=player.RespawnSequence;if(player.LastRespawnHeals)Health=MaxHealth;invulnerability=1.15f;attackBuffer=0;CancelAttack();
            }
            if(player.Dashing||player.KnockedBack||player.TraversalBusy)CancelAttack();
            if(player.TraversalBusy){attackBuffer=0;return;}
            if(EclipseInput.Pressed(EclipseAction.Bind)&&!Binding&&!Attacking&&!chargingBow&&!player.Dashing&&!player.KnockedBack&&cooldown<=0)
            {
                if(Health>=MaxHealth)Show("Health already full.");
                else if(EclipseEnergy<BindCost)Show("Eclipse energy required / "+BindCost);
                else{bindTime=BindDuration;player.Binding=true;attackBuffer=0;cooldown=.15f;}
            }
            if(Binding)
            {
                bindTime-=dt;
                if(bindTime<=0)
                {
                    bindTime=0;player.Binding=false;
                    EclipseEnergy-=BindCost;
                    Health=Mathf.Min(MaxHealth,Health+BindHealAmount);
                    Play(healSound,.68f);
                    Show("BIND  /  +"+BindHealAmount+" HEALTH");
                }
                return;
            }
            if(chargingBow){if(queuedWeapon!=EclipseWeapon.None&&queuedWeapon!=Weapon){chargingBow=false;bowCharge=0;}else{bowCharge=Mathf.Min(1,bowCharge+dt/.85f);if(EclipseInput.Held(EclipseAction.Heavy)&&bowCharge<1){attackBuffer=0;return;}chargingBow=false;bufferedAttack=EclipseAttackKind.Heavy;bufferedDirY=aimY;attackBuffer=.24f;}}
            if(Attacking)
            {
                attackTime=Mathf.Max(0,attackTime-dt);
                float impactAt=ActiveWeapon==EclipseWeapon.Axe||ActiveWeapon==EclipseWeapon.Scythe||ActiveWeapon==EclipseWeapon.Bow ? .50f:AttackKind==EclipseAttackKind.Normal&&ActiveWeapon==EclipseWeapon.Knife&&ComboStep==0 ? .50f:.30f;
                if(finisherStarted){Vector2 now=transform.position;arena.FinisherSweep(finisherLast,now,AttackFacing,finisherHits);finisherLast=now;}
                if(pendingHit&&AttackProgress>=impactAt)
                {
                    pendingHit=false;
                    int damage=AttackKind==EclipseAttackKind.Heavy?2:1;
                    if(ActiveWeapon==EclipseWeapon.Axe||ActiveWeapon==EclipseWeapon.Scythe||ActiveWeapon==EclipseWeapon.Bow){arena.SpecialAttack(ActiveWeapon,AttackFacing,AttackKind,ComboStep,bowCharge,AttackDirY);bowCharge=0;Play(IsMelee(ActiveWeapon)?slash:throwSound,.85f);}
                    else
                    if(ActiveWeapon==EclipseWeapon.Knife){Play(slash,AttackKind==EclipseAttackKind.Normal ? .65f:.9f);if(AttackKind==EclipseAttackKind.Normal&&ComboStep==3&&AttackDirY==0){finisherStarted=true;finisherLast=transform.position;finisherHits.Clear();arena.FinisherSweep(finisherLast,finisherLast,AttackFacing,finisherHits);player.BeginStrike(AttackFacing,3.4f,.19f);arena.Melee(AttackFacing,damage,AttackKind,ComboStep,true,0);}else arena.Melee(AttackFacing,damage,AttackKind,ComboStep,false,AttackDirY);}
                    else{Play(throwSound,.75f);arena.Throw(AttackFacing,damage,AttackKind,ComboStep,AttackDirY);}
                }
                if(!Attacking){finisherStarted=false;player.CancelStrike();}
                return;
            }
            if(queuedWeapon!=EclipseWeapon.None){if(Weapon!=queuedWeapon){Weapon=queuedWeapon;comboWindow=0;attackBuffer=0;}queuedWeapon=EclipseWeapon.None;}
            if(attackBuffer<=0||cooldown>0||player.Dashing||player.KnockedBack)return;
            bool skill=bufferedAttack==EclipseAttackKind.Skill;
            bool heavy=bufferedAttack==EclipseAttackKind.Heavy;
            int dirY=skill?0:bufferedDirY;
            attackBuffer=0;
            if(Weapon==EclipseWeapon.Lantern){bowCharge=0;return;}
            if(Weapon==EclipseWeapon.None){Show("Find a weapon first.");cooldown=.35f;return;}
            if(skill&&SkillRemaining>0){Show("Skill recovering.");return;}
            if(skill&&Weapon==EclipseWeapon.Scythe&&EclipseEnergy<50){Show("Eclipse energy required / 50");return;}
            AttackKind=skill?EclipseAttackKind.Skill:heavy?EclipseAttackKind.Heavy:EclipseAttackKind.Normal;
            AttackDirY=dirY;
            if(AttackKind==EclipseAttackKind.Normal){ComboStep=comboWindow>0&&ActiveWeapon==Weapon?(ComboStep+1)%ComboCount(Weapon):0;comboWindow=1.1f;}else{ComboStep=0;comboWindow=0;}
            ActiveWeapon=Weapon;AttackFacing=player.Facing;
            if(skill){skillTimers[(int)Weapon]=Weapon==EclipseWeapon.Knife?5f:Weapon==EclipseWeapon.Scythe?8f:6f;
                if(Weapon==EclipseWeapon.Scythe)EclipseEnergy-=50;
                Show(Weapon==EclipseWeapon.Knife?"CRIMSON WHIRL":Weapon==EclipseWeapon.Star?"ROSE CONSTELLATION":Weapon==EclipseWeapon.Axe?"RIFT SHOCKWAVE":Weapon==EclipseWeapon.Bow?"ASTRAL RAIN":"ECLIPSE REQUIEM");}
            attackDuration=skill ? .55f:heavy ? .46f:ActiveWeapon==EclipseWeapon.Knife ? .27f:.36f;
            if(AttackKind==EclipseAttackKind.Normal)attackDuration+=ComboStep==3 ? .10f:ComboStep==2 ? .045f:ComboStep==1 ? -.025f:0;
            if(Weapon==EclipseWeapon.Axe)attackDuration=skill ? .73f:heavy ? .68f:.49f+ComboStep*.04f;
            if(Weapon==EclipseWeapon.Bow)attackDuration=skill ? .75f:heavy ? .42f:.32f+ComboStep*.04f;
            if(Weapon==EclipseWeapon.Scythe)attackDuration=skill ? .85f:heavy ? .61f:.32f+ComboStep*.035f;
            attackTime=attackDuration;pendingHit=true;finisherStarted=false;
            if(AttackDirY==0&&(Weapon==EclipseWeapon.Axe||Weapon==EclipseWeapon.Scythe))player.BeginStrike(AttackFacing,skill?1.05f:heavy ? .95f:Weapon==EclipseWeapon.Scythe&&ComboStep==4?2.25f:.55f+ComboStep*.14f,.16f);
            if(AttackDirY==0&&AttackKind==EclipseAttackKind.Normal&&ActiveWeapon==EclipseWeapon.Knife&&ComboStep<3)player.BeginStrike(AttackFacing,ComboStep==0 ? .50f:ComboStep==1 ? .65f:.80f,.12f);
            else if(AttackDirY==0&&ActiveWeapon==EclipseWeapon.Knife&&AttackKind!=EclipseAttackKind.Normal)player.BeginStrike(AttackFacing,heavy ? .95f:.7f,.15f);
            cooldown=Mathf.Max(attackDuration+.045f,skill ? .75f:heavy ? .65f:0);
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
            foreach(var c in new[]{slash,throwSound,hit,pickup,warning,healSound})if(c)Destroy(c);
        }
    }
}
