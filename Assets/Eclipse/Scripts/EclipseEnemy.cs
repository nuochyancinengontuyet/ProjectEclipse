using UnityEngine;

namespace Eclipse
{
    public sealed class EclipseEnemy : MonoBehaviour
    {
        public int Health { get; private set; }=3;
        public bool Alive=>Health>0;
        public bool IsBoss {get;private set;}
        public bool IsFinalBoss {get;private set;}
        public int MaxHealth {get;private set;}=3;
        public bool Enraged=>IsBoss&&Health<=MaxHealth/2;
        public bool Defeated=>Health<=0;
        int pattern,variant,slam;
        float slamTime,slamX,poise,poiseDelay,stagger;
        Vector2 target;
        EclipseArena arena;
        SpriteRenderer marker,poiseBar,slamIcon;
        public bool Staggered=>stagger>0;
        public float StaggerProgress=>Mathf.Clamp01(poise/7f);
        bool Flying=>variant==3;
        bool Caster=>variant==4;
        bool Charger=>variant==5;
        bool Shielded=>variant==6;
        bool Hopper=>variant==7;
        SpriteRenderer accessory;
        float hopTime;
        bool hopping;
        bool lunging;
        float lungeTime;
        EclipseCombat combat;
        Rigidbody2D body;
        SpriteRenderer visual;
        SpriteRenderer[] bars=new SpriteRenderer[3];
        float minX,maxX,direction=1,windup,recovery,stun,flash;
        float attackDirection;
        Vector2 home;
        bool attacking;
        bool NewCreature=>variant>=8&&variant<=17;
        bool Spectral=>variant==10||variant==12||variant==17;
        EclipseCreatureArt creatureArt;
        AudioSource creatureAudio;
        BoxCollider2D creatureBox;
        public BoxCollider2D BodyCollider=>creatureBox;
        int phase,summons;
        string spawnId;
        float phaseTime,clock,deathClock;
        bool concealed,hitOnce;
        Vector2 lockedPoint;
        SpriteRenderer[] illusions;
        SpriteRenderer burrowTell;
        public bool Targetable=>Alive&&!concealed;
        void Cue(){if(creatureAudio&&creatureArt)creatureAudio.PlayOneShot(creatureArt.Call(variant),.55f);}
        void BeginPhase(int next,float seconds){phase=next;phaseTime=seconds;hitOnce=false;}
        void StopHorizontal(){body.linearVelocity=new Vector2(0,body.gravityScale==0?0:body.linearVelocity.y);}
        bool ClearPlayer(Vector2 delta,float range)=>delta.magnitude<range&&!Physics2D.Linecast(body.position,combat.transform.position,1<<0);
        void Strike(Vector2 delta,float range){if(!hitOnce&&ClearPlayer(delta,range)){hitOnce=true;combat.Damage(delta.x>=0?1:-1,this);}}
        void Walk(float speed)
        {
            if((direction<0&&body.position.x<=minX)||(direction>0&&body.position.x>=maxX)
                ||!Physics2D.Raycast(body.position+Vector2.right*direction*.52f,Vector2.down,1.05f,EclipsePlayer.WalkableMask)
                ||Physics2D.Raycast(body.position,Vector2.right*direction,.55f,1<<0))speed=0;
            body.linearVelocity=new Vector2(direction*speed,body.linearVelocity.y);
        }
        void Drift(Vector2 velocity)
        {
            if(velocity.sqrMagnitude>.01f&&Physics2D.Raycast(body.position,velocity.normalized,.65f,1<<0))velocity=Vector2.zero;
            body.linearVelocity=velocity;
        }
        void Hide(bool value)
        {
            concealed=value;creatureBox.enabled=!value;visual.enabled=!value;
            if(!value){var playerBox=combat.GetComponent<CapsuleCollider2D>();if(playerBox)Physics2D.IgnoreCollision(creatureBox,playerBox);}
            body.gravityScale=value||Spectral?0:3;
            foreach(var r in GetComponentsInChildren<SpriteRenderer>())if(r!=visual&&r!=burrowTell)r.enabled=!value;
            if(!value)for(int i=0;i<bars.Length;i++)bars[i].enabled=i<Health;
        }
        bool SafePoint(float x,out Vector2 p)
        {
            x=Mathf.Clamp(x,minX,maxX);
            var ground=Physics2D.Raycast(new Vector2(x,home.y+1.3f),Vector2.down,3.5f,EclipsePlayer.WalkableMask);
            p=ground?ground.point+Vector2.up*(creatureBox.size.y*.5f+.06f):home;
            return ground&&!Physics2D.OverlapBox(p,creatureBox.size*.92f,0,1<<0);
        }
        void Mirage(bool visible)
        {
            if(illusions==null)
            {
                if(!visible)return;
                illusions=new SpriteRenderer[2];
                for(int i=0;i<2;i++){var g=new GameObject("Mirror decoy");g.transform.SetParent(transform,false);var sr=g.AddComponent<SpriteRenderer>();sr.sharedMaterial=visual.sharedMaterial;sr.sortingOrder=6;sr.sprite=creatureArt.Frame(variant,1);sr.color=new Color(.45f,.8f,1,.38f);sr.transform.localScale=visual.transform.localScale;illusions[i]=sr;}
            }
            for(int i=0;i<2;i++){var r=illusions[i];r.enabled=visible;r.transform.localPosition=new Vector3((i==0?-1:1)*(.9f+Mathf.Sin(clock*4)*.25f),.15f,0);}
        }
        void TickCreature(Vector2 delta,float dt)
        {
            clock+=dt;phaseTime-=dt;
            bool visible=ClearPlayer(delta,variant==14?10f:6.5f);
            if(phase==0&&visible)direction=delta.x>=0?1:-1;
            if(phase==0&&!visible&&(body.position.x>=maxX||body.position.x<=minX))direction=body.position.x>=maxX?-1:1;
            switch(variant)
            {
                case 8: // Marionette: stop, jerk forward, then wind up.
                    if(phase==1){StopHorizontal();if(phaseTime<=0){BeginPhase(2,.22f);Cue();}return;}
                    if(phase==2){Walk(5.2f);Strike(delta,1.25f);if(phaseTime<=0)BeginPhase(3,.75f);return;}
                    if(phase==3){StopHorizontal();if(phaseTime<=0)phase=0;return;}
                    if(visible&&delta.magnitude<2.1f){BeginPhase(1,.42f);Cue();}else Walk(Mathf.Repeat(clock,.82f)<.28f?3.4f:0);break;
                case 9: // Worm: visible ground tell, then emerge from a safe point.
                    StopHorizontal();
                    if(phase==0&&visible){lockedPoint=body.position;BeginPhase(1,.55f);Cue();}
                    else if(phase==1&&phaseTime<=0){Hide(true);BeginPhase(2,.8f);if(SafePoint(combat.transform.position.x,out var p))lockedPoint=p;if(burrowTell){burrowTell.transform.position=lockedPoint+Vector2.down*.32f;burrowTell.enabled=true;}}
                    else if(phase==2&&phaseTime<=0){body.position=lockedPoint;Hide(false);if(burrowTell)burrowTell.enabled=false;BeginPhase(3,.52f);Cue();}
                    else if(phase==3&&phaseTime<=0){Strike(delta,1.45f);BeginPhase(4,1.25f);}
                    else if(phase==4&&phaseTime<=0)phase=0;break;
                case 10: // Mirror: two harmless images, only real body casts.
                    Drift(Vector2.ClampMagnitude((home+Vector2.up*Mathf.Sin(clock*2)*.25f-body.position)*2f,1.8f));
                    Mirage(phase==1);
                    if(phase==0&&visible){BeginPhase(1,.8f);lockedPoint=combat.transform.position;Cue();}
                    else if(phase==1&&phaseTime<=0){arena.FireEnemyOrb(body.position,lockedPoint-body.position);Mirage(false);BeginPhase(2,1.5f);}
                    else if(phase==2&&phaseTime<=0)phase=0;break;
                case 11: // Sentinel: guarded approach, counter after a blocked strike.
                    if(phase==1){StopHorizontal();if(phaseTime<=0){BeginPhase(2,.32f);Cue();}return;}
                    if(phase==2){Walk(4.5f);Strike(delta,1.6f);if(phaseTime<=0)BeginPhase(3,1.1f);return;}
                    if(phase==3){StopHorizontal();if(phaseTime<=0)phase=0;return;}
                    if(visible&&delta.magnitude<1.3f){BeginPhase(1,.55f);Cue();}else Walk(visible?1.45f:.65f);break;
                case 12: // Moth: elliptical flight and committed dive.
                    if(phase==1){Drift(Vector2.zero);if(phaseTime<=0)BeginPhase(2,.48f);return;}
                    if(phase==2){Drift((lockedPoint-body.position).normalized*6.8f);Strike(delta,.95f);if(phaseTime<=0)BeginPhase(3,1.2f);return;}
                    Vector2 orbit=home+new Vector2(Mathf.Sin(clock*2.1f)*Mathf.Min(1.5f,(maxX-minX)*.5f),Mathf.Cos(clock*2.1f)*.65f);
                    Drift(Vector2.ClampMagnitude((orbit-body.position)*3,3.2f));
                    if(phase==3&&phaseTime<=0)phase=0;
                    if(phase==0&&visible&&delta.magnitude<4f){lockedPoint=combat.transform.position;BeginPhase(1,.55f);Cue();}break;
                case 13: // Keeper: finite reinforcement budget, then ranged pressure.
                    StopHorizontal();
                    if(phase==0&&visible){BeginPhase(1,.9f);Cue();lockedPoint=combat.transform.position;}
                    else if(phase==1&&phaseTime<=0){if(summons<2&&arena.SummonCreature(body.position,minX,maxX,spawnId,summons)){summons++;}else arena.FireEnemyOrb(body.position,lockedPoint-body.position);BeginPhase(2,2.8f);}
                    else if(phase==2&&phaseTime<=0)phase=0;break;
                case 14: // Stalker: pursue only within the patrol bounds, then retreat.
                    if(phase==1){StopHorizontal();if(phaseTime<=0)BeginPhase(2,.3f);return;}
                    if(phase==2){Walk(5.5f);Strike(delta,1.3f);if(phaseTime<=0)BeginPhase(3,.9f);return;}
                    if(phase==3){Walk(1.3f);if(phaseTime<=0)phase=0;return;}
                    if(visible&&delta.magnitude<1.65f){BeginPhase(1,.48f);Cue();}else Walk(visible?3.6f:.75f);break;
                case 15: // Spider: latch onto an adjacent wall and descend, or pounce on ground.
                    var wall=Physics2D.Raycast(body.position,Vector2.right*direction,.75f,1<<0);
                    if(phase==0&&wall&&visible&&Mathf.Abs(delta.y)<4.5f){body.gravityScale=0;BeginPhase(1,.7f);Cue();}
                    if(phase==1){body.linearVelocity=new Vector2(0,Physics2D.Raycast(body.position,Vector2.up,.62f,1<<0)?0:2.1f);if(phaseTime<=0){body.gravityScale=3;BeginPhase(2,.75f);body.linearVelocity=new Vector2(-direction*3.3f,0);}return;}
                    if(phase==2){Strike(delta,1.05f);if(phaseTime<=0)BeginPhase(3,.8f);return;}
                    if(phase==3){StopHorizontal();if(phaseTime<=0)phase=0;return;}
                    if(visible&&delta.magnitude<2.4f){BeginPhase(2,.75f);Cue();body.linearVelocity=new Vector2(direction*3.6f,6f);}else Walk(1.8f);break;
                case 16: // Guardian: armor opens during recovery after crystal shot.
                    StopHorizontal();
                    if(phase==0&&visible){BeginPhase(1,.85f);Cue();lockedPoint=combat.transform.position;}
                    else if(phase==1&&phaseTime<=0){arena.FireEnemyOrb(body.position,lockedPoint-body.position);BeginPhase(2,1.55f);}
                    else if(phase==2&&phaseTime<=0){BeginPhase(3,.8f);}
                    else if(phase==3&&phaseTime<=0)phase=0;break;
                case 17: // Phantom: fade out, relocate, materialize before attacking.
                    if(phase==0)Drift(Vector2.ClampMagnitude((home+Vector2.up*Mathf.Sin(clock*2)*.3f-body.position)*2,1.5f));else Drift(Vector2.zero);
                    if(phase==0&&visible){BeginPhase(1,.55f);Cue();}
                    else if(phase==1&&phaseTime<=0){Hide(true);BeginPhase(2,.65f);}
                    else if(phase==2&&phaseTime<=0){if(SafePoint(combat.transform.position.x-direction*1.25f,out var phantomPoint))body.position=phantomPoint+Vector2.up*.45f;Hide(false);BeginPhase(3,.7f);Cue();}
                    else if(phase==3&&phaseTime<=0){Strike(delta,1.65f);BeginPhase(4,1.2f);}
                    else if(phase==4){Drift(Vector2.zero);if(phaseTime<=0)phase=0;}break;
            }
        }
        public void Setup(EclipseCombat owner,float left,float right,int variant=0,string id=null)
        {
            combat=owner;this.variant=variant;arena=GetComponentInParent<EclipseArena>();spawnId=id;if(variant==13&&arena)summons=arena.SummonsUsed(id);minX=left;maxX=right;home=transform.position;IsFinalBoss=variant==18;IsBoss=variant==2||IsFinalBoss;MaxHealth=IsFinalBoss?26:IsBoss?18:variant==1?5:variant==4?4:variant==5?4:variant==6?6:variant==7?3:3;if(NewCreature)MaxHealth=new[]{3,4,3,6,3,4,4,3,6,4}[variant-8];Health=MaxHealth;bars=new SpriteRenderer[MaxHealth];
            gameObject.layer=2;
            var collider=gameObject.AddComponent<BoxCollider2D>();collider.size=IsBoss?new Vector2(1.55f,1.26f):new Vector2(.88f,.72f);
            if(NewCreature)
            {
                Vector2[] silhouettes={new Vector2(.78f,1.02f),new Vector2(1.08f,.56f),new Vector2(.82f,1.02f),new Vector2(1.05f,1.05f),new Vector2(1.08f,.85f),new Vector2(.94f,1.05f),new Vector2(.90f,1.05f),new Vector2(1.12f,.84f),new Vector2(.94f,1.08f),new Vector2(.88f,1.04f)};
                collider.size=silhouettes[variant-8];
                if(!Spectral){transform.position+=Vector3.up*(collider.size.y*.5f-.36f);home=transform.position;}
            }
            creatureBox=collider;var playerCollider=owner.GetComponent<CapsuleCollider2D>();
            if(playerCollider)Physics2D.IgnoreCollision(collider,playerCollider);
            body=gameObject.AddComponent<Rigidbody2D>();body.gravityScale=Flying||Spectral?0:3;body.freezeRotation=true;
            body.collisionDetectionMode=CollisionDetectionMode2D.Continuous;body.interpolation=RigidbodyInterpolation2D.Interpolate;
            var sprite=new GameObject("Masked forest spirit");sprite.transform.SetParent(transform,false);
            sprite.transform.localPosition=new Vector3(0,-collider.size.y*.5f,0);float scale=IsFinalBoss?2.95f:IsBoss?2.65f:Shielded?1.75f:Hopper?1.20f:1.48f;sprite.transform.localScale=new Vector3(scale,scale,1);
            visual=sprite.AddComponent<SpriteRenderer>();visual.sprite=owner.EnemyIdle;visual.sortingOrder=7;
            if(IsFinalBoss)visual.color=new Color(.90f,.68f,1f,1f);
            if(owner.Material)visual.sharedMaterial=owner.Material;
            if(Flying){visual.transform.localPosition=Vector3.zero;visual.transform.localScale=new Vector3(1.4f,1.4f,1);visual.sprite=arena.CrowFrame(0);}
            if(NewCreature)
            {
                creatureArt=arena.GetComponent<EclipseCreatureArt>();if(!creatureArt)creatureArt=arena.gameObject.AddComponent<EclipseCreatureArt>();
                visual.sprite=creatureArt.Frame(variant,0)??combat.EnemyIdle;
                visual.transform.localPosition=Spectral?Vector3.zero:new Vector3(0,-collider.size.y*.5f,0);
                float artScale=new[]{1.55f,1.60f,1.45f,1.65f,1.55f,1.60f,1.65f,1.65f,1.60f,1.55f}[variant-8];
                visual.transform.localScale=new Vector3(artScale,artScale,1);
                if(variant==9){burrowTell=DrawBar("Burrow warning",0,0,new Vector2(1.5f,.1f),new Color(1,.25f,.45f,.8f),13);burrowTell.enabled=false;}
                creatureAudio=gameObject.AddComponent<AudioSource>();creatureAudio.playOnAwake=false;creatureAudio.spatialBlend=0;var existingAudio=owner.GetComponent<AudioSource>();if(existingAudio){creatureAudio.outputAudioMixerGroup=existingAudio.outputAudioMixerGroup;creatureAudio.volume=existingAudio.volume;}
            }
            if(Shielded)
            {
                accessory=DrawIcon("Iron shield",WorldIcon.Shield,.53f,.02f,1.05f,9);
                accessory.transform.localRotation=Quaternion.Euler(0,0,-12);
            }
            if(Charger)accessory=DrawIcon("Ash Charger crest",WorldIcon.Charger,0,.66f,.48f,12);
            if(Hopper)accessory=DrawIcon("Grave Hopper crest",WorldIcon.Hopper,0,.64f,.48f,12);
            if(Caster)accessory=DrawIcon("Void Acolyte crest",WorldIcon.Caster,0,.64f,.48f,12);
            if(IsBoss){DrawBar("Stagger frame",0,1.95f,new Vector2(2.7f,.10f),new Color(.12f,.08f,.18f),14);poiseBar=DrawBar("Stagger meter",0,1.95f,new Vector2(0,.065f),new Color(.65f,.83f,1),15);marker=DrawBar("Slam warning",0,0,new Vector2(3.6f,.13f),new Color(1,.18f,.32f,.75f),16);marker.enabled=false;slamIcon=DrawIcon("Slam danger",WorldIcon.Warning,0,0,.55f,16);slamIcon.enabled=false;}
            for(int i=0;i<MaxHealth;i++)
            {
                float spacing=IsBoss ? .15f:.27f;float x=(i-(MaxHealth-1)*.5f)*spacing;float y=IsBoss?1.75f:NewCreature?1.16f:.97f;
                DrawBar("Health frame",x,y,new Vector2(spacing*.92f,.105f),new Color(.10f,.02f,.05f),14);
                bars[i]=DrawBar("Health pip",x,y,new Vector2(spacing*.74f,.065f),new Color(.96f,.24f,.39f),15);
            }
        }
        SpriteRenderer DrawIcon(string label,WorldIcon icon,float x,float y,float size,int order)
        {
            var r=DrawBar(label,x,y,new Vector2(size,size),Color.white,order);
            var atlas=arena.GetComponent<EclipseWorldIcons>();
            r.sprite=atlas?atlas.Get(icon):null;
            return r;
        }
        SpriteRenderer DrawBar(string label,float x,float y,Vector2 size,Color color,int order)
        {
            var g=new GameObject(label);g.transform.SetParent(transform,false);g.transform.localPosition=new Vector3(x,y,0);
            g.transform.localScale=new Vector3(size.x,size.y,1);
            var r=g.AddComponent<SpriteRenderer>();r.sprite=combat.Square;r.color=color;r.sortingOrder=order;
            if(combat.Material)r.sharedMaterial=combat.Material;return r;
        }
        void FixedUpdate()
        {
            if(!Alive||!combat||!combat.GetComponent<EclipsePlayer>().enabled)return;
            float dt=Time.fixedDeltaTime;
            if(body.position.y<-10f){if(NewCreature){Hide(false);if(burrowTell)burrowTell.enabled=false;phase=0;body.gravityScale=Spectral?0:3;Mirage(false);}body.position=home;body.linearVelocity=Vector2.zero;attacking=lunging=hopping=false;slam=0;if(marker)marker.enabled=false;stun=0;recovery=.4f;return;}
            flash=Mathf.Max(0,flash-dt);recovery=Mathf.Max(0,recovery-dt);
            if(IsBoss)
            {
                poiseDelay=Mathf.Max(0,poiseDelay-dt);
                if(poiseDelay<=0)poise=Mathf.Max(0,poise-dt*1.4f);
                if(stagger>0){stagger=Mathf.Max(0,stagger-dt);if(stagger<=0)recovery=.5f;body.linearVelocity=new Vector2(0,body.linearVelocity.y);return;}
                if(slam!=0){TickSlam(dt);return;}
            }
            if(stun>0){stun=Mathf.Max(0,stun-dt);return;}
            Vector2 delta=(Vector2)combat.transform.position-body.position;
            if(NewCreature){TickCreature(delta,dt);return;}
            if(Flying){TickFlight(delta,dt);return;}
            if(Caster){TickCaster(delta,dt);return;}
            if(Hopper){TickHopper(delta,dt);return;}
            bool nearby=Mathf.Abs(delta.y)<(IsBoss?2.5f:1.1f)&&Mathf.Abs(delta.x)<(IsBoss?9f:5.5f)&&!Physics2D.Linecast(body.position,combat.transform.position,1<<0);
            if(lunging)
            {
                lungeTime-=dt;
                bool wall=(body.position.x<=minX&&attackDirection<0)||(body.position.x>=maxX&&attackDirection>0);
                if(Charger&&!Physics2D.Raycast(body.position+Vector2.right*attackDirection*.65f,Vector2.down,1.1f,EclipsePlayer.WalkableMask))wall=true;
                body.linearVelocity=new Vector2(wall?0:attackDirection*(Charger?10f:Enraged?8f:6f),body.linearVelocity.y);
                if(Mathf.Abs(delta.x)<1.45f&&Mathf.Abs(delta.y)<1.25f&&!Physics2D.Linecast(body.position,combat.transform.position,1<<0))combat.Damage(attackDirection,this);
                if(lungeTime<=0||wall){lunging=false;recovery=Enraged ? .40f:.70f;body.linearVelocity=new Vector2(0,body.linearVelocity.y);}
                return;
            }
            if(attacking)
            {
                windup-=dt;body.linearVelocity=new Vector2(0,body.linearVelocity.y);
                if(windup<=0)
                {
                    attacking=false;recovery=Enraged ? .45f:.7f;
                    if(Charger||IsBoss&&pattern%3==2){lunging=true;lungeTime=Charger?.42f:Enraged?.43f:.34f;return;}
                    if(Mathf.Abs(delta.x)<(IsBoss?1.9f:1.25f)&&Mathf.Abs(delta.y)<(IsBoss?1.35f:.95f)&&Mathf.Sign(delta.x)==attackDirection
                        &&!Physics2D.Linecast(body.position,combat.transform.position,1<<0))
                        combat.Damage(attackDirection,this);
                }
                return;
            }
            if(recovery>0){body.linearVelocity=new Vector2(0,body.linearVelocity.y);return;}
            if(nearby)
            {
                direction=delta.x>=0?1:-1;
                if(IsBoss&&pattern%3==2&&Mathf.Abs(delta.x)<5.5f){BeginSlam();return;}
                if(Mathf.Abs(delta.x)<(IsBoss?2.9f:Charger?3.6f:1.05f))
                {
                    attacking=true;pattern++;windup=IsBoss?(Enraged ? .30f:.48f):Charger?.58f:Shielded?.65f:MaxHealth>3 ? .42f:.32f;attackDirection=direction;
                    combat.EnemyAttackSound();body.linearVelocity=new Vector2(0,body.linearVelocity.y);return;
                }
            }
            else
            {
                if(body.position.x<=minX)direction=1;
                else if(body.position.x>=maxX)direction=-1;
            }
            float speed=nearby?(IsBoss?(Enraged?3.8f:2.6f):MaxHealth>3?2.8f:2.1f):1.05f;
            if((body.position.x<minX&&direction<0)||(body.position.x>maxX&&direction>0))speed=0;
            Vector2 edge=body.position+new Vector2(direction*(IsBoss ? .85f:.54f),0);
            bool hasGround=Physics2D.Raycast(edge,Vector2.down,IsBoss?1.45f:1.0f,EclipsePlayer.WalkableMask);if(!hasGround&&Mathf.Abs(body.linearVelocity.y)<.15f){if(!nearby)direction=-direction;speed=0;}
            body.linearVelocity=new Vector2(direction*speed,body.linearVelocity.y);
        }
        void BeginSlam()
        {
            pattern++;slamX=Mathf.Clamp(combat.transform.position.x,minX+.8f,maxX-.8f);
            var ground=Physics2D.Raycast(new Vector2(slamX,body.position.y+1f),Vector2.down,5f,EclipsePlayer.WalkableMask);
            if(!ground){recovery=.6f;return;}
            target=ground.point;slam=1;slamTime=.60f;marker.enabled=true;marker.transform.position=target+Vector2.up*.07f;
            combat.EnemyAttackSound();body.linearVelocity=new Vector2(0,body.linearVelocity.y);
        }
        void TickSlam(float dt)
        {
            slamTime-=dt;marker.transform.position=target+Vector2.up*.07f;
            if(slam==1)
            {
                body.linearVelocity=new Vector2(0,body.linearVelocity.y);
                if(slamTime<=0){slam=2;slamTime=.45f;body.linearVelocity=new Vector2(Mathf.Clamp((slamX-body.position.x)/.45f,-10f,10f),12f);}
            }
            else if(slam==2)
            {
                body.linearVelocity=new Vector2(Mathf.Clamp((slamX-body.position.x)/Mathf.Max(.08f,slamTime),-10f,10f),body.linearVelocity.y);
                if(slamTime<=0){slam=3;slamTime=1f;body.linearVelocity=new Vector2(0,-15f);}
            }
            else
            {
                var ground=Physics2D.Raycast(body.position,Vector2.down,.83f,EclipsePlayer.WalkableMask);
                if(ground){arena.WardenImpact(new Vector2(body.position.x,ground.point.y));combat.Impact(.9f);body.linearVelocity=Vector2.zero;slamTime=0;}
                if(slamTime<=0){slam=0;marker.enabled=false;recovery=Enraged?.65f:1f;}
            }
        }
        void TickFlight(Vector2 delta,float dt)
        {
            if(attacking)
            {
                windup-=dt;body.linearVelocity=Vector2.zero;
                if(windup<=0){attacking=false;lunging=true;lungeTime=.5f;target=combat.transform.position;attackDirection=direction;}
                return;
            }
            if(lunging)
            {
                lungeTime-=dt;Vector2 v=(target-body.position).normalized*7f;
                if(delta.magnitude<.85f&&!Physics2D.Linecast(body.position,combat.transform.position,1<<0))combat.Damage(attackDirection,this);
                if(lungeTime<=0||Vector2.Distance(body.position,target)<.3f||Physics2D.Raycast(body.position,v.normalized,.55f,1<<0)){lunging=false;recovery=.85f;v=Vector2.zero;}
                body.linearVelocity=v;return;
            }
            bool visible=delta.magnitude<6f&&!Physics2D.Linecast(body.position,combat.transform.position,1<<0);
            if(visible)direction=delta.x>=0?1:-1;
            if(visible&&recovery<=0&&delta.magnitude<4f){attacking=true;windup=.45f;combat.EnemyAttackSound();return;}
            Vector2 hover=new Vector2(visible?Mathf.Clamp(combat.transform.position.x,minX,maxX):home.x,home.y+Mathf.Sin(Time.time*2f)*.22f);
            Vector2 velocity=Vector2.ClampMagnitude((hover-body.position)*2f,2.8f);
            if(velocity.sqrMagnitude>.001f&&Physics2D.Raycast(body.position,velocity.normalized,.55f,1<<0))velocity=Vector2.zero;
            body.linearVelocity=velocity;
        }
        void TickCaster(Vector2 delta,float dt)
        {
            body.linearVelocity=new Vector2(0,body.linearVelocity.y);
            if(attacking){windup-=dt;if(windup<=0){attacking=false;recovery=1.55f;arena.FireEnemyOrb(body.position,target-body.position);}return;}
            if(recovery>0||delta.magnitude>7f||Physics2D.Linecast(body.position,combat.transform.position,1<<0))return;
            direction=delta.x>=0?1:-1;target=combat.transform.position;attacking=true;windup=.65f;combat.EnemyAttackSound();
        }
        void TickHopper(Vector2 delta,float dt)
        {
            if(hopping)
            {
                hopTime-=dt;
                if(!Physics2D.Linecast(body.position,combat.transform.position,1<<0)&&delta.magnitude<.90f)combat.Damage(attackDirection,this);
                bool landed=hopTime<.45f&&body.linearVelocity.y<=0&&Physics2D.Raycast(body.position,Vector2.down,.50f,EclipsePlayer.WalkableMask);
                if(landed||hopTime<=0){hopping=false;recovery=1.1f;body.linearVelocity=new Vector2(0,body.linearVelocity.y);}
                return;
            }
            if(attacking)
            {
                windup-=dt;
                if(windup<=0)
                {
                    attacking=false;hopping=true;hopTime=.9f;
                    float x=Mathf.Clamp(target.x,minX,maxX);
                    body.linearVelocity=new Vector2(Mathf.Clamp((x-body.position.x)/.65f,-5f,5f),9.8f);
                }
                return;
            }
            body.linearVelocity=new Vector2(0,body.linearVelocity.y);
            if(recovery>0||delta.magnitude>4.5f||Physics2D.Linecast(body.position,combat.transform.position,1<<0))return;
            if(!Physics2D.Raycast(body.position,Vector2.down,.60f,EclipsePlayer.WalkableMask))return;
            direction=delta.x>=0?1:-1;attackDirection=direction;target=combat.transform.position;
            attacking=true;windup=.5f;combat.EnemyAttackSound();
        }
        void LateUpdate()
        {
            if(!visual)return;
            if(NewCreature)
            {
                if(!Alive)
                {
                    deathClock+=Time.deltaTime;float fade=Mathf.Clamp01(1-deathClock/.32f);
                    visual.color=new Color(1,.35f,.45f,fade);
                    visual.transform.localRotation=Quaternion.Euler(0,0,-direction*deathClock*65f);
                    return;
                }
                bool attackPose=phase==1||phase==2&&(variant==8||variant==11||variant==12||variant==14||variant==15||variant==16)||phase==3&&(variant==9||variant==17);
                bool moving=body.linearVelocity.sqrMagnitude>.12f||Spectral||variant==15&&phase==1;
                int pose=flash>0?2:attackPose?3:moving?1+Mathf.FloorToInt(clock*(variant==12?10f:6f))%2:0;
                visual.flipX=direction<0;visual.sprite=creatureArt.Frame(variant,pose)??combat.EnemyIdle;
                visual.color=flash>0?new Color(1,.5f,.55f):phase==1?new Color(1,.72f,.66f):Color.white;
                visual.transform.localRotation=Quaternion.Euler(0,0,variant==15&&phase==1?-direction*90:0);
                if(variant==17&&phase==1)visual.color=new Color(1,1,1,Mathf.Max(.22f,phaseTime/.55f));
                return;
            }
            if(accessory&&Shielded)
            {
                accessory.enabled=Alive&&!attacking&&stun<=0;
                accessory.transform.localPosition=new Vector3(direction*.53f,0,0);
                accessory.transform.localRotation=Quaternion.Euler(0,0,-direction*12);
            }
            visual.flipX=direction<0;
            visual.sprite=Flying?arena.CrowFrame(Mathf.FloorToInt(Time.time*12f)%6):attacking||lunging||hopping||slam!=0||recovery>.52f?combat.EnemyAttack:combat.EnemyIdle;
            if(slamIcon){slamIcon.enabled=Alive&&slam!=0;slamIcon.transform.position=target+Vector2.up*.48f;}
            if(poiseBar){float p=StaggerProgress;poiseBar.transform.localScale=new Vector3(2.65f*p,.065f,1);poiseBar.transform.localPosition=new Vector3(-1.325f+1.325f*p,1.95f,0);}
            visual.color=Staggered?new Color(.68f,.72f,.85f):slam!=0?new Color(1,.35f,.40f):flash>0?new Color(1,.48f,.6f):attacking?new Color(1,.76f,.76f):lunging?new Color(1,.38f,.46f):Enraged?new Color(.95f,.58f,.65f):IsBoss?new Color(.72f,.86f,1):Flying?new Color(1,.47f,.57f):Caster?new Color(.67f,.55f,1):Charger?new Color(1,.55f,.27f):Shielded?new Color(.62f,.75f,.85f):Hopper?new Color(.48f,.95f,.71f):Color.white;
        }
        public bool DiscoverIcon(Camera camera,out WorldIcon icon)
        {
            icon=WorldIcon.Warning;
            if(!Alive)return false;
            if(EclipseFieldNotes.Observe(icon,slamIcon,camera))return true;
            if(!accessory)return false;
            icon=Shielded?WorldIcon.Shield:Charger?WorldIcon.Charger:Hopper?WorldIcon.Hopper:WorldIcon.Caster;
            return EclipseFieldNotes.Observe(icon,accessory,camera);
        }
        public Color HitTint=>IsBoss?Color.red:Shielded?Color.cyan:Caster?new Color(.8f,.35f,1):Hopper?Color.green:Charger?new Color(1,.5f,.1f):Flying?Color.magenta:Color.white;
        public float SparkLength=>Shielded||IsBoss?.28f:Flying?.08f:.16f;
        public bool Hit(float away,int damage=1,int staggerBonus=0)
        {
            if(!Targetable)return false;
            if(variant==11&&phase==0&&damage==1&&Mathf.Sign(away)==-direction)
            {BeginPhase(1,.55f);Cue();combat.DungeonNotice("SENTINEL / Dodge the counter");return false;}
            if(variant==16&&phase!=2&&damage==1)
            {flash=.12f;Cue();combat.DungeonNotice("CRYSTAL / Strike the open core or use heavy attack");return false;}
            if((Shielded||IsBoss)&&arena)arena.ArmorImpact((Vector2)transform.position-Vector2.right*away*.38f,away);
            if(Shielded&&!attacking&&stun<=0&&damage==1&&Mathf.Sign(away)==-direction)
            {
                flash=.12f;combat.EnemyHitSound();combat.DungeonNotice("SHIELD / Heavy attack or strike from behind");return false;
            }
            bool wasEnraged=Enraged;
            int totalDamage=damage+(combat?combat.BonusDamage:0);
            Health=Mathf.Max(0,Health-totalDamage);for(int i=0;i<MaxHealth;i++)bars[i].enabled=i<Health;
            PrototypeRoom.SpawnPopup((Vector2)transform.position+Vector2.up*(IsBoss?1.35f:.75f),totalDamage>=3?"-"+totalDamage+"!":"-"+totalDamage,totalDamage>=3?new Color(1f,.82f,.32f):new Color(1f,.92f,.94f));
            combat.Impact(totalDamage>1 ? .9f:.45f);
            string bossLabel=IsFinalBoss?"THE SPIRE SOVEREIGN":"THE WARDEN";
            if(IsBoss&&!wasEnraged&&Enraged&&Alive)combat.DungeonNotice(bossLabel+" AWAKENS / PHASE II");
            if(NewCreature)Cue();else combat.EnemyHitSound();
            if(Health==0){if(arena&&!IsBoss)arena.RecordDefeat(spawnId);body.simulated=false;if(IsBoss){combat.DungeonNotice(bossLabel+" DEFEATED");visual.enabled=false;foreach(var renderer in GetComponentsInChildren<SpriteRenderer>())renderer.enabled=false;GetComponent<BoxCollider2D>().enabled=false;}else if(NewCreature){creatureBox.enabled=false;Mirage(false);foreach(var renderer in GetComponentsInChildren<SpriteRenderer>())if(renderer!=visual)renderer.enabled=false;Destroy(gameObject,.34f);}else Destroy(gameObject);return true;}
            if(IsBoss)
            {
                flash=.15f;
                if(!Staggered){poise+=totalDamage+staggerBonus;poiseDelay=2.5f;if(poise>=7f){poise=0;stagger=2.2f;attacking=lunging=false;slam=0;marker.enabled=false;recovery=.5f;body.linearVelocity=new Vector2(0,body.linearVelocity.y);combat.DungeonNotice(bossLabel+" STAGGERED");PrototypeRoom.SpawnPopup((Vector2)transform.position+Vector2.up*1.9f,"STAGGERED!",new Color(1f,.90f,.36f));}}
                return true;
            }
            if(NewCreature){if(variant==10)Mirage(false);if(variant==15)body.gravityScale=3;if(variant!=16)BeginPhase(0,.55f);else if(phase!=2)BeginPhase(0,.55f);}
            attacking=lunging=hopping=false;windup=0;recovery=.3f;stun=.19f;flash=.15f;
            body.linearVelocity=new Vector2(away*(damage>1?7f:5.2f),damage>1?3.4f:2.4f);
            return true;
        }
    }
}
