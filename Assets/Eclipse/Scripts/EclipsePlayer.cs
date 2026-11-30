using UnityEngine;
using UnityEngine.InputSystem;

namespace Eclipse
{
    [RequireComponent(typeof(Rigidbody2D), typeof(BoxCollider2D))]
    public sealed class EclipsePlayer : MonoBehaviour
    {
        [SerializeField] float speed = 7f, jumpSpeed = 13.1f, dashSpeed = 18f;
        Rigidbody2D body;
        BoxCollider2D box;
        float axis, facing = 1, coyote, jumpBuffer, dashTime, cooldown;
        bool dashQueued, airDashUsed, airJumpUsed;
        float dashBuffer;
        bool jumpHeld;
        float jumpLock, knockbackTime;
        float wallCoyote, wallJumpLock, recoilTime;
        int wallDir, lastWallDir;
        float strikeTime,strikeSpeed,strikeFacing;
        bool strikeBraking;
        public bool StrikeMoving=>strikeTime>0;
        public bool WallSliding { get; private set; }
        public int WallDir => wallDir;
        public bool Binding { get; set; }
        public void BeginStrike(float direction,float distance,float duration)
        {
            strikeBraking=false;strikeFacing=Mathf.Sign(direction);facing=strikeFacing;strikeTime=duration;strikeSpeed=distance/duration;
        }
        public void CancelStrike(){if((strikeTime>0||strikeBraking)&&body)body.linearVelocity=new Vector2(0,body.linearVelocity.y);strikeTime=0;strikeBraking=false;}
        public void PogoBounce()
        {
            CancelStrike();
            dashTime=0;dashQueued=false;
            airDashUsed=false;airJumpUsed=false;
            jumpLock=0.06f;coyote=0;
            body.gravityScale=3f;
            body.linearVelocity=new Vector2(body.linearVelocity.x, 12.2f);
            AirJumpSequence++;
        }
        public void ApplyAttackRecoil(float direction)
        {
            if(StrikeMoving||Dashing||KnockedBack)return;
            recoilTime=0.075f;
            body.linearVelocity=new Vector2(Mathf.Sign(direction)*4.2f, body.linearVelocity.y);
        }
        public bool KnockedBack=>knockbackTime>0;
        public int RespawnSequence { get; private set; }
        public bool LastRespawnHeals {get;private set;}
        public bool AirJumpReady => !airJumpUsed;
        public int AirJumpSequence { get; private set; }
        Vector2 spawn;
        float incomingFallSpeed;
        readonly ContactPoint2D[] contacts = new ContactPoint2D[16];
        public int LandingSequence { get; private set; }
        public float LandingStrength { get; private set; }
        public Vector2 LandingPoint { get; private set; }
        public bool Dashing => dashTime > 0;
        public float Facing => facing;
        public bool Grounded { get; private set; }

        void Awake()
        {
            body = GetComponent<Rigidbody2D>();
            box = GetComponent<BoxCollider2D>();
            spawn = body.position;
        }

        void Update()
        {
            var k = Keyboard.current;
            if (k == null) return;
            axis = ((k.dKey.isPressed || k.rightArrowKey.isPressed) ? 1 : 0)
                 - ((k.aKey.isPressed || k.leftArrowKey.isPressed) ? 1 : 0);
            if (axis != 0 && !Dashing && !StrikeMoving && !Binding && wallJumpLock <= 0) facing = Mathf.Sign(axis);
            jumpHeld=k.spaceKey.isPressed;
            if (k.spaceKey.wasPressedThisFrame) jumpBuffer = 0.13f;
            if (k.leftShiftKey.wasPressedThisFrame || k.rightShiftKey.wasPressedThisFrame) { dashQueued = true; dashBuffer=.12f; }
            if(body.position.y < -12)RespawnAfterDeath();
            else if(k.rKey.wasPressedThisFrame){LastRespawnHeals=false;RespawnSequence++;Respawn();}
        }

        void FixedUpdate()
        {
            float dt = Time.fixedDeltaTime;
            // The prototype uses layer 0 for terrain and layer 2 for its player.
            // A floor contact must have an upward-facing normal; sides and ceilings do not refill jumps.
            jumpLock = Mathf.Max(0,jumpLock-dt);
            wallJumpLock = Mathf.Max(0,wallJumpLock-dt);
            recoilTime = Mathf.Max(0,recoilTime-dt);
            bool grounded = false;
            int count = body.GetContacts(contacts);
            for (int i = 0; i < count; i++)
                if (jumpLock <= 0 && contacts[i].normal.y > .55f) { grounded = true; break; }
            Grounded = grounded;
            coyote = grounded ? 0.12f : Mathf.Max(0, coyote - dt);
            if (grounded && !Dashing) { airDashUsed = false; airJumpUsed = false; }

            // Check terrain walls (layer 0) for Silksong-style wall slide & wall jump.
            wallDir = 0;
            if (!grounded && box)
            {
                Vector2 castSize = new Vector2(box.size.x * 0.85f, box.size.y * 0.72f);
                if (Physics2D.BoxCast(box.bounds.center, castSize, 0f, Vector2.right, 0.09f, 1 << 0)) wallDir = 1;
                else if (Physics2D.BoxCast(box.bounds.center, castSize, 0f, Vector2.left, 0.09f, 1 << 0)) wallDir = -1;
            }
            bool pressingWall = wallDir != 0 && axis * wallDir > 0;
            WallSliding = !grounded && !Dashing && !KnockedBack && !Binding && wallDir != 0 && (pressingWall || body.linearVelocity.y < -0.5f && wallJumpLock <= 0 && axis == 0 && wallCoyote > 0);
            if (wallDir != 0 && !grounded) { wallCoyote = 0.12f; lastWallDir = wallDir; }
            else wallCoyote = Mathf.Max(0, wallCoyote - dt);
            if (WallSliding) airDashUsed = false;

            cooldown = Mathf.Max(0, cooldown - dt);
            if(KnockedBack)
            {
                knockbackTime=Mathf.Max(0,knockbackTime-dt);
                body.gravityScale=3;dashQueued=false;jumpBuffer=0;WallSliding=false;return;
            }
            if (Binding)
            {
                body.gravityScale = 0.15f;
                incomingFallSpeed = 0;
                dashQueued = false; jumpBuffer = 0;
                body.linearVelocity = Vector2.Lerp(body.linearVelocity, Vector2.zero, dt * 16f);
                return;
            }
            dashBuffer=Mathf.Max(0,dashBuffer-dt);
            if (dashQueued && dashBuffer>0 && cooldown <= 0 && !airDashUsed)
            {
                CancelStrike();dashTime = 0.15f;
                cooldown = 0.30f;
                if (WallSliding) facing = -wallDir;
                airDashUsed = true;dashQueued=false;dashBuffer=0;
            }
            if(dashBuffer<=0)dashQueued=false;
            if (Dashing)
            {
                body.gravityScale = 0;
                incomingFallSpeed = 0;
                body.linearVelocity = new Vector2(facing * dashSpeed, 0);
                dashTime = Mathf.Max(0, dashTime - dt);
                return;
            }
            Vector2 v = body.linearVelocity;
            // Keep the rise familiar, but make descent more decisive.
            body.gravityScale = v.y < -0.05f && !grounded ? 5.4f : 3f;
            if(strikeBraking){v.x=0;strikeBraking=false;}
            if(StrikeMoving)
            {
                float step=Mathf.Min(dt,strikeTime);v.x=strikeFacing*strikeSpeed*step/dt;strikeTime=Mathf.Max(0,strikeTime-dt);if(strikeTime<=0)strikeBraking=true;
            }
            else if (recoilTime <= 0 && wallJumpLock <= 0)
                v.x = Mathf.MoveTowards(v.x, speed * axis, (grounded ? (axis == 0 ? 125f : 100f) : 72f) * dt);
            if(!jumpHeld && v.y>5f && jumpLock<=0 && !grounded) v.y=Mathf.MoveTowards(v.y,5f,38f*dt);
            if (jumpBuffer > 0)
            {
                if (coyote > 0)
                {
                    v.y = jumpSpeed;
                    body.gravityScale = 3f;
                    Grounded = false;
                    jumpLock = .07f;
                    coyote = jumpBuffer = 0;
                }
                else if (wallCoyote > 0 && lastWallDir != 0)
                {
                    facing = -lastWallDir;
                    v = new Vector2(facing * 9.8f, jumpSpeed * 0.96f);
                    body.gravityScale = 3f;
                    Grounded = false;
                    WallSliding = false;
                    jumpLock = .07f;
                    wallJumpLock = .13f;
                    wallCoyote = jumpBuffer = 0;
                }
                else if (!grounded && !airJumpUsed)
                {
                    airJumpUsed = true; AirJumpSequence++;
                    v.y = 13.1f;
                    body.gravityScale = 3f;
                    Grounded = false;
                    jumpLock = .07f;
                    jumpBuffer = 0;
                }
            }
            jumpBuffer = Mathf.Max(0, jumpBuffer - dt);
            float maxFall = WallSliding ? -3.8f : -21f;
            v.y = Mathf.Max(v.y, maxFall);
            incomingFallSpeed = Mathf.Max(0, -v.y - Physics2D.gravity.y * body.gravityScale * dt);
            body.linearVelocity = v;
        }

        void OnCollisionEnter2D(Collision2D collision)
        {
            if (incomingFallSpeed < 3.5f || Dashing) return;
            for (int i = 0; i < collision.contactCount; i++)
            {
                var contact = collision.GetContact(i);
                if (contact.normal.y < 0.65f) continue;
                LandingStrength = Mathf.InverseLerp(3.5f, 18f, incomingFallSpeed);
                LandingPoint = contact.point;
                LandingSequence++;
                incomingFallSpeed = 0;
                break;
            }
        }

        public void ApplyKnockback(float direction)
        {
            CancelStrike();knockbackTime=.20f;
            dashTime=0;dashQueued=false;jumpBuffer=0;coyote=0;wallCoyote=0;wallJumpLock=0;recoilTime=0;Binding=false;WallSliding=false;
            body.gravityScale=3;
            body.linearVelocity=new Vector2(Mathf.Sign(direction)*5.7f,3.0f);
        }
        public void RespawnAfterDeath()
        {
            LastRespawnHeals=true;RespawnSequence++;
            Respawn();
        }

        public void RememberCheckpoint(Vector2 position){spawn=position;}

        public void ArriveAtGate(Vector2 position,float travelDirection)
        {
            facing=Mathf.Sign(travelDirection);axis=0;jumpHeld=false;
            SetCheckpoint(position);
            // The body may be disabled during a room transition; synchronize the visible pose too.
            transform.position=new Vector3(position.x,position.y,transform.position.z);
            body.position=position;
            Physics2D.SyncTransforms();
        }

        public void SetCheckpoint(Vector2 position)
        {
            spawn=position;
            Respawn();
        }

        void Respawn()
        {
            body.position = spawn;
            body.linearVelocity = Vector2.zero;
            body.gravityScale = 3;
            dashTime = cooldown = jumpBuffer = coyote = 0;
            airDashUsed = dashQueued = airJumpUsed = false;
            jumpLock=knockbackTime=dashBuffer=strikeTime=wallCoyote=wallJumpLock=recoilTime=0;strikeBraking=false; Grounded=false; WallSliding=false; Binding=false; wallDir=lastWallDir=0;
            incomingFallSpeed = 0;
        }
    }
}
