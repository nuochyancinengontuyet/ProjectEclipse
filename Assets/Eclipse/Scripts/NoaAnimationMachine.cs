using UnityEngine;

namespace Eclipse
{
    public enum NoaPose
    {
        Idle, Blink, Walk, StartRun, Run, Brake, Turn, Anticipate, Launch, Rise, Apex, Fall,
        LandSoft, LandHard, Hang, Climb, WallSlide, WallKick, Dash, Slide, Grapple, Combo,
        Heavy, Skill, DrawBow, Stun, Knockback, Knockdown, OpenChest, Door, Pickup, Charge, Heal, Rest, Death, Revive
    }

    // Timed states own their exit. Gameplay continues to own input and attack timing.
    public sealed class NoaAnimationMachine
    {
        public NoaPose State { get; private set; }
        public float Age { get; private set; }
        float hold, idleClock, gait;
        int landing, damage;
        bool grounded;

        public void Play(NoaPose state,float duration)
        {
            State=state;
            Age=0;
            hold=duration;
        }

        public void Tick(EclipsePlayer p,EclipseCombat c,Vector2 v,float dt)
        {
            Age+=dt;
            hold-=dt;
            bool landed=landing!=p.LandingSequence;
            bool tookOff=grounded&&!p.Grounded&&v.y>1;
            grounded=p.Grounded;
            landing=p.LandingSequence;
            bool hurt=c!=null&&damage!=c.DamageSequence;
            if(c)damage=c.DamageSequence;
            if(State==NoaPose.Death&&hold<=0)Play(NoaPose.Revive,.28f);
            if((State==NoaPose.Death||State==NoaPose.Revive)&&hold>0)return;
            if(hurt)Play(NoaPose.Stun,.07f);
            if(State==NoaPose.Stun&&hold>0)return;
            NoaPose next;
            if(p.KnockedBack)next=v.y<0?NoaPose.Knockdown:NoaPose.Knockback;
            else if(c&&c.CharacterCasting)next=NoaPose.Heal;
            else if(c&&c.Attacking)next=c.AttackKind==EclipseAttackKind.Normal?NoaPose.Combo:c.AttackKind==EclipseAttackKind.Heavy?NoaPose.Heavy:NoaPose.Skill;
            else if(c&&c.ChargingBow)next=NoaPose.DrawBow;
            else if(p.Binding)next=NoaPose.Charge;
            else if(p.Dashing)next=NoaPose.Dash;
            else if(p.Grappling)next=NoaPose.Grapple;
            else if(p.Sliding)next=NoaPose.Slide;
            else if(p.Climbing)next=NoaPose.Climb;
            else if(p.Hanging)next=NoaPose.Hang;
            else if(p.WallKicking)next=NoaPose.WallKick;
            else if(p.WallSliding)next=NoaPose.WallSlide;
            else if(hold>0)return;
            else if(tookOff){Play(NoaPose.Anticipate,.035f);return;}
            else if(State==NoaPose.Anticipate&&!grounded){Play(NoaPose.Launch,.07f);return;}
            else if(!grounded)next=Mathf.Abs(v.y)<1.8f?NoaPose.Apex:v.y>0?NoaPose.Rise:NoaPose.Fall;
            else if(landed){Play(p.LandingStrength>.55f?NoaPose.LandHard:NoaPose.LandSoft,p.LandingStrength>.55f?.15f:.07f);return;}
            else if(p.TurnBlend>.55f)next=NoaPose.Turn;
            else if(Mathf.Abs(v.x)>.25f)
            {
                idleClock=0;
                gait+=dt*Mathf.Clamp(Mathf.Abs(v.x)*1.65f,3,17);
                next=Mathf.Abs(p.MoveIntent)<.1f?NoaPose.Brake:
                    Mathf.Abs(v.x)<3?NoaPose.StartRun:p.Sprinting?NoaPose.Run:NoaPose.Walk;
            }
            else
            {
                idleClock+=dt;
                next=idleClock>12?NoaPose.Rest:Mathf.Repeat(idleClock,3.6f)>3.48f?NoaPose.Blink:NoaPose.Idle;
            }
            if(next!=NoaPose.Rest&&next!=NoaPose.Blink&&next!=NoaPose.Idle)idleClock=0;
            if(next!=State)Play(next,0);
        }

        public int Frame
        {
            get
            {
                switch(State)
                {
                    case NoaPose.Walk: case NoaPose.Run: return 1+Mathf.FloorToInt(gait)%4;
                    case NoaPose.Door: case NoaPose.StartRun: return 1;
                    case NoaPose.Turn: case NoaPose.Brake: return 4;
                    case NoaPose.WallSlide: case NoaPose.Hang: case NoaPose.Climb:
                    case NoaPose.Rest: case NoaPose.WallKick: case NoaPose.Launch: case NoaPose.Rise: return 5;
                    case NoaPose.Fall: case NoaPose.Apex: case NoaPose.Knockback: return 6;
                    case NoaPose.Knockdown: case NoaPose.Death: case NoaPose.Grapple:
                    case NoaPose.Dash: case NoaPose.Slide: return 7;
                    case NoaPose.Blink:return 8;
                    default:return 0;
                }
            }
        }

        public float Compression
        {
            get
            {
                switch(State)
                {
                    case NoaPose.Rest:return .10f;
                    case NoaPose.Anticipate: case NoaPose.OpenChest: case NoaPose.Pickup:return .13f;
                    case NoaPose.Charge:return .08f+.025f*Mathf.Sin(Age*14);
                    case NoaPose.Heal: case NoaPose.Launch:return -.065f;
                    case NoaPose.LandHard:return .17f;
                    case NoaPose.LandSoft:return .07f;
                    case NoaPose.Idle: case NoaPose.Blink:return .012f*Mathf.Sin(Time.time*2.6f);
                    default:return 0;
                }
            }
        }
    }
}
