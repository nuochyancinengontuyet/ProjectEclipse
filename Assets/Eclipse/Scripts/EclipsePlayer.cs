using UnityEngine;
using UnityEngine.InputSystem;

namespace Eclipse
{
    [RequireComponent(typeof(Rigidbody2D), typeof(CapsuleCollider2D))]
    public sealed class EclipsePlayer : MonoBehaviour
    {
        public const float HeroScale=.76f, BodyHeight=1.40f, BodyWidth=.48f, SpawnLift=BodyHeight*.5f+.06f;
        public const int SolidMask=1<<0, WalkableMask=SolidMask|(1<<8);
        [SerializeField] float speed = 7.8f, jumpSpeed = 13.1f, dashSpeed = 18f;
        EclipseCombat movementCombat;
        bool CanCancelAttack(){if(!movementCombat)movementCombat=GetComponent<EclipseCombat>();return !movementCombat||movementCombat.AllowMovementCancel();}
        Rigidbody2D body;
        CapsuleCollider2D box;
        float axis, facing = 1, coyote, jumpBuffer, dashTime, cooldown;
        bool dashQueued, airDashUsed, airJumpUsed;
        float dashBuffer;
        bool jumpHeld, sprintHeld, dashHeld, swiftStepActive;
        float slideTime,ledgeTime,grappleTime,ledgeLock;
        Vector2 standingSize,standingOffset,ledgeTarget,grappleTarget;
        LineRenderer grappleLine;
        float ledgeSide;
        bool crouched;
        public bool SprintUnlocked {get;private set;}
        public bool LedgeUnlocked {get;private set;}
        public bool SlideUnlocked {get;private set;}
        public bool GrappleUnlocked {get;private set;}
        public bool Sprinting=>((SprintUnlocked&&sprintHeld)||swiftStepActive)&&Mathf.Abs(axis)>.1f&&!crouched&&(Grounded||swiftStepActive);
        public bool Sliding=>crouched;
        public bool Hanging {get;private set;}
        public bool Climbing {get;private set;}
        public bool Grappling=>grappleTime>0;
        public bool TraversalBusy=>Hanging||Climbing||Grappling||Sliding;
        public float MoveIntent=>axis;
        public float TurnBlend {get;private set;}
        public float AccelerationBlend {get;private set;}
        public void SetTraversalUnlocks(bool sprint,bool ledge,bool slide,bool grapple)
        {SprintUnlocked=sprint;LedgeUnlocked=ledge;SlideUnlocked=slide;GrappleUnlocked=grapple;}

        float jumpLock, knockbackTime;
        float wallCoyote, wallJumpLock, recoilTime;
        int wallDir, lastWallDir;
        float strikeTime,strikeSpeed,strikeFacing;
        bool strikeBraking;
        float diveTime, diveFacing;
        public bool StrikeMoving=>strikeTime>0;
        public bool Diving=>diveTime>0;
        public bool FastFalling { get; private set; }
        public bool WallSliding { get; private set; }
        public int WallDir => wallDir;
        public bool Binding { get; set; }
        public void BeginStrike(float direction,float distance,float duration)
        {
            diveTime=0;strikeBraking=false;strikeFacing=Mathf.Sign(direction);facing=strikeFacing;strikeTime=duration;strikeSpeed=distance/duration;
        }
        public void BeginDiagonalDive(float direction,float duration)
        {
            CancelStrike();
            diveFacing=Mathf.Sign(direction);
            facing=diveFacing;
            diveTime=duration;
            swiftStepActive=false;
        }
        public void CancelStrike(){if((strikeTime>0||strikeBraking)&&body)body.linearVelocity=new Vector2(0,body.linearVelocity.y);strikeTime=0;strikeBraking=false;diveTime=0;}
        public void LiftAirAttack()
        {
            jumpLock=.14f;
            body.linearVelocity=new Vector2(body.linearVelocity.x,Mathf.Max(body.linearVelocity.y,7f));
        }
        public void PogoBounce()
        {
            CancelStrike();
            dashTime=0;dashQueued=false;swiftStepActive=false;
            airDashUsed=false;airJumpUsed=false;
            jumpLock=0.06f;coyote=0;
            body.gravityScale=3f;
            body.linearVelocity=new Vector2(body.linearVelocity.x, 12.6f);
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
        readonly RaycastHit2D[] terrainHits=new RaycastHit2D[24];
        ContactFilter2D terrainFilter;
        const float CollisionSkin=.012f;
        // Sweep the actual collider, not a reduced probe. Ignore tangent contacts
        // so touching the ground never prevents lateral movement.
        Vector2 SafeMotion(Vector2 displacement)
        {
            float length=displacement.magnitude;
            if(length<.00001f)return displacement;
            Vector2 direction=displacement/length;
            int count=box.Cast(direction,terrainFilter,terrainHits,length+CollisionSkin,true);
            float travel=length;
            for(int i=0;i<count;i++)
            {
                var hit=terrainHits[i];
                if(!hit.collider)continue;
                Vector2 normal=hit.normal;
                // Casts starting at a touching surface can report a synthetic inverse
                // cast direction. Use the real separation normal instead, particularly
                // at underside corners where formerly the zero-distance hit was ignored.
                if(hit.distance<=.001f)
                {
                    var distance=hit.collider.Distance(box);
                    if(!distance.isValid)continue;
                    normal=distance.normal;
                    // The separation normal points from the terrain collider to the player.
                    // Orient it using the closest points for non-overlapping contacts.
                    Vector2 outward=(Vector2)box.bounds.center-(Vector2)hit.collider.ClosestPoint(box.bounds.center);
                    if(outward.sqrMagnitude>.000001f&&Vector2.Dot(normal,outward)<0)normal=-normal;
                }
                if(Vector2.Dot(direction,normal)>-.05f)continue;
                travel=Mathf.Min(travel,Mathf.Max(0,hit.distance+.001f));
            }
            return direction*travel;
        }
        void SetSafeVelocity(Vector2 velocity)
        {
            float dt=Time.fixedDeltaTime;
            Vector2 displacement=velocity*dt;
            // Include the next gravity increment in the sweep, then subtract it
            // only if an upward/downward collision actually shortens the step.
            Vector2 gravity=Physics2D.gravity*body.gravityScale*dt*dt;
            Vector2 predicted=displacement+gravity;
            Vector2 allowed=SafeMotion(predicted);
            if((allowed-predicted).sqrMagnitude>.0000001f)
            {
                // Preserve motion parallel to a wall or floor where possible.
                Vector2 x=SafeMotion(new Vector2(predicted.x,0));
                Vector2 y=SafeMotion(new Vector2(0,predicted.y));
                Vector2 separated=x+y;
                allowed=SafeMotion(separated);
                body.linearVelocity=(allowed-gravity)/dt;
            }
            else body.linearVelocity=velocity;
        }
        bool ClearStandingAt(Vector2 position)
        {
            return !Physics2D.OverlapCapsule(position+standingOffset,standingSize-Vector2.one*.004f,CapsuleDirection2D.Vertical,0,SolidMask);
        }
        public int LandingSequence { get; private set; }
        public float LandingStrength { get; private set; }
        public Vector2 LandingPoint { get; private set; }
        public bool Dashing => dashTime > 0;
        public float Facing => facing;
        public bool Grounded { get; private set; }

        void Awake()
        {
            body = GetComponent<Rigidbody2D>();
            box = GetComponent<CapsuleCollider2D>();
            spawn = body.position;standingSize=box.size;standingOffset=box.offset;
            terrainFilter=new ContactFilter2D();terrainFilter.SetLayerMask(SolidMask);terrainFilter.useTriggers=false;body.collisionDetectionMode=CollisionDetectionMode2D.Continuous;
        }

        void Update()
        {
            if(!movementCombat)movementCombat=GetComponent<EclipseCombat>();
            bool casting=movementCombat&&movementCombat.CharacterCasting;
            axis=casting?0:EclipseInput.Horizontal;
            float oldFacing=facing;
            if (Mathf.Abs(axis)>.1f && !Dashing && !StrikeMoving && !Diving && !Binding && !TraversalBusy && wallJumpLock <= 0) facing = Mathf.Sign(axis);
            if(oldFacing!=facing&&Grounded)TurnBlend=1f;
            TurnBlend=Mathf.MoveTowards(TurnBlend,0,Time.deltaTime*6f);
            sprintHeld=EclipseInput.Held(EclipseAction.Sprint);
            dashHeld=EclipseInput.Held(EclipseAction.Dash);
            jumpHeld=EclipseInput.Held(EclipseAction.Jump);
            if(EclipseInput.Pressed(EclipseAction.Jump))jumpBuffer=.13f;
            if(EclipseInput.Pressed(EclipseAction.Dash)){dashQueued=true;dashBuffer=.12f;}
            if(!casting&&EclipseInput.Pressed(EclipseAction.Slide)&&SlideUnlocked&&Grounded&&!Wading&&!KnockedBack&&!Binding&&!Dashing&&!StrikeMoving&&!Diving&&!TraversalBusy)StartSlide();
            if(!casting&&EclipseInput.Pressed(EclipseAction.Grapple)&&GrappleUnlocked&&!KnockedBack&&!Binding&&!Dashing&&!TraversalBusy&&!StrikeMoving&&!Diving)TryGrapple();
            if(body.position.y < -12)RespawnAfterDeath();
            else if(EclipseInput.Pressed(EclipseAction.Respawn)){LastRespawnHeals=false;RespawnSequence++;Respawn();}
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
            Vector2 platformVelocity=Vector2.zero;
            ledgeLock=Mathf.Max(0,ledgeLock-dt);
            int count = body.GetContacts(contacts);
            for (int i = 0; i < count; i++)
                if (jumpLock <= 0 && contacts[i].normal.y > .55f)
                {
                    grounded=true;
                    var other=contacts[i].collider==box?contacts[i].otherCollider:contacts[i].collider;
                    if(other){var platform=other.GetComponent<EclipseMovingPlatform>();if(platform)platformVelocity=platform.Velocity;}
                    break;
                }
            Grounded = grounded;
            if(!KnockedBack&&!Binding&&TickTraversal(dt))return;
            coyote = grounded ? 0.12f : Mathf.Max(0, coyote - dt);
            if (grounded && !Dashing) { airDashUsed = false; airJumpUsed = false; }

            // Check terrain walls (layer 0) for Silksong-style wall slide & wall jump.
            wallDir = 0;
            if (!grounded && box)
            {
                Vector2 castSize = new Vector2(box.size.x * .82f, box.size.y * .68f);
                var right=Physics2D.CapsuleCast(box.bounds.center,castSize,CapsuleDirection2D.Vertical,0f,Vector2.right,.14f,1<<0);
                var left=Physics2D.CapsuleCast(box.bounds.center,castSize,CapsuleDirection2D.Vertical,0f,Vector2.left,.14f,1<<0);
                bool rightWall=right&&right.normal.x<-.55f;
                bool leftWall=left&&left.normal.x>.55f;
                // Ignore the wall we just kicked from, not the opposite wall in a narrow shaft.
                if(wallJumpLock>0){if(lastWallDir>0)rightWall=false;else if(lastWallDir<0)leftWall=false;}
                if(rightWall&&leftWall)wallDir=Mathf.Abs(axis)>.1f?(axis>0?1:-1):body.linearVelocity.x>=0?1:-1;
                else if(rightWall)wallDir=1;
                else if(leftWall)wallDir=-1;
                if(wallJumpLock>0&&wallDir!=0&&wallDir!=lastWallDir)wallJumpLock=0;
            }
            bool pressingWall = wallDir != 0 && axis * wallDir > 0;
            WallSliding = !grounded && !Dashing && !KnockedBack && !Binding && wallDir != 0 && (pressingWall || body.linearVelocity.y < -0.5f && wallJumpLock <= 0 && axis == 0 && wallCoyote > 0);
            if (wallDir != 0 && !grounded) { wallCoyote = 0.12f; lastWallDir = wallDir; }
            else wallCoyote = Mathf.Max(0, wallCoyote - dt);
            if (WallSliding) airDashUsed = false;
            if(LedgeUnlocked&&!grounded&&!Dashing&&!KnockedBack&&!Binding&&!StrikeMoving&&!Diving&&!crouched&&ledgeLock<=0&&wallJumpLock<=0&&body.linearVelocity.y<=.4f&&jumpBuffer<=0&&Mathf.Abs(axis)>.1f&&TryHang(Mathf.Sign(axis)))return;

            cooldown = Mathf.Max(0, cooldown - dt);
            if(KnockedBack)
            {
                knockbackTime=Mathf.Max(0,knockbackTime-dt);
                body.gravityScale=3;dashQueued=false;jumpBuffer=0;WallSliding=false;SetSafeVelocity(body.linearVelocity);return;
            }
            if (Binding)
            {
                body.gravityScale = 0.15f;
                incomingFallSpeed = 0;
                dashQueued = false; jumpBuffer = 0;
                SetSafeVelocity(Vector2.Lerp(body.linearVelocity, Vector2.zero, dt * 16f));
                return;
            }
            dashBuffer=Mathf.Max(0,dashBuffer-dt);
            if (dashQueued && dashBuffer>0 && cooldown <= 0 && !airDashUsed && !Wading && CanCancelAttack())
            {
                CancelStrike();dashTime = 0.15f;
                cooldown = 0.28f;
                if (WallSliding) facing = -wallDir;
                airDashUsed = true;dashQueued=false;dashBuffer=0;swiftStepActive=false;
                EclipseAudio.PlayDash();
            }
            if(dashBuffer<=0)dashQueued=false;
            if (Dashing)
            {
                // Allow Silksong-style jump cancel out of dash when grounded or wall-adjacent after initial burst.
                if (dashTime < 0.10f && jumpBuffer > 0 && (coyote > 0 || wallCoyote > 0))
                {
                    dashTime = 0;
                    if (dashHeld && Mathf.Abs(axis) > .1f) swiftStepActive = true;
                }
                else
                {
                    body.gravityScale = 0;
                    incomingFallSpeed = 0;
                    SetSafeVelocity(new Vector2(facing * dashSpeed, 0));
                    dashTime = Mathf.Max(0, dashTime - dt);
                    if (dashTime <= 0 && dashHeld && Mathf.Abs(axis) > .1f) swiftStepActive = true;
                    return;
                }
            }
            if (swiftStepActive && (!dashHeld || Mathf.Abs(axis) < .1f || WallSliding || Wading)) swiftStepActive = false;
            if (Diving)
            {
                if (grounded) { diveTime = 0; }
                else
                {
                    body.gravityScale = 0;
                    incomingFallSpeed = 0;
                    SetSafeVelocity(new Vector2(diveFacing * 11.5f, -11.5f));
                    diveTime = Mathf.Max(0, diveTime - dt);
                    return;
                }
            }
            Vector2 v = body.linearVelocity;
            if (Wading)
            {
                FastFalling = false;
                airDashUsed = false;
                airJumpUsed = false;
                body.gravityScale = 0.55f;
                float swimTargetX = speed * .62f * axis;
                v.x = Mathf.MoveTowards(v.x, swimTargetX, 38f * dt);
                if (jumpBuffer > 0)
                {
                    v.y = 9.2f;
                    jumpBuffer = 0;
                    coyote = 0;
                    EclipseAudio.PlayJump(false);
                }
                else if (EclipseInput.Vertical > .35f || jumpHeld)
                {
                    v.y = Mathf.MoveTowards(v.y, 4.8f, 24f * dt);
                }
                else if (EclipseInput.Vertical < -.35f)
                {
                    v.y = Mathf.MoveTowards(v.y, -4.4f, 22f * dt);
                }
                else
                {
                    v.y = Mathf.Max(v.y, -2.2f);
                }
                jumpBuffer = Mathf.Max(0, jumpBuffer - dt);
                incomingFallSpeed = 0;
                SetSafeVelocity(v);
                return;
            }
            // Hold Down (S) in midair past the jump apex to Fast Fall smoothly (never cuts upward jump height!).
            bool wantsFastFall = !grounded && !WallSliding && !Dashing && !Diving && !Grappling && !Hanging && !Climbing && !Binding
                && (EclipseInput.Held(EclipseAction.Down) || EclipseInput.Vertical < -0.55f);
            FastFalling = wantsFastFall && v.y <= 1.2f;
            if (FastFalling)
            {
                body.gravityScale = 9.2f;
                if (v.y > -14.5f) v.y = Mathf.MoveTowards(v.y, -15.5f, 52f * dt);
            }
            else
            {
                // Keep the rise familiar, but make descent more decisive.
                body.gravityScale = v.y < -0.05f && !grounded ? 5.4f : 3f;
            }
            if(strikeBraking){v.x=0;strikeBraking=false;}
            if(StrikeMoving)
            {
                float step=Mathf.Min(dt,strikeTime);v.x=strikeFacing*strikeSpeed*step/dt;strikeTime=Mathf.Max(0,strikeTime-dt);if(strikeTime<=0)strikeBraking=true;
            }
            else if (recoilTime <= 0 && wallJumpLock <= 0)
            {
                float moveSpeed = Wading ? speed * .60f : Sprinting ? 11.2f : speed;
                float target = moveSpeed * axis + platformVelocity.x;
                float acceleration = grounded
                    ? (Mathf.Abs(axis) < .1f ? 140f : Mathf.Sign(v.x - platformVelocity.x) != Mathf.Sign(axis) ? 180f : 120f)
                    : 115f;
                float before = v.x;
                v.x = Mathf.MoveTowards(v.x, target, acceleration * dt);
                AccelerationBlend = Mathf.Lerp(AccelerationBlend, Mathf.Clamp((v.x - before) / Mathf.Max(.01f, dt) / 110f, -1f, 1f), dt * 12f);
            }
            if (jumpBuffer > 0 && (coyote>0||wallCoyote>0||!grounded&&!airJumpUsed) && CanCancelAttack())
            {
                if (coyote > 0)
                {
                    if (Sprinting && Mathf.Abs(axis) > .1f) v.x = Mathf.Sign(axis) * 10.6f + platformVelocity.x;
                    v.y = jumpSpeed+Mathf.Max(0,platformVelocity.y);
                    body.gravityScale = 3f;
                    Grounded = false;
                    jumpLock = .07f;
                    coyote = jumpBuffer = 0;
                    EclipseAudio.PlayJump(false);
                }
                else if (wallCoyote > 0 && lastWallDir != 0)
                {
                    facing = -lastWallDir;
                    v = new Vector2(facing * 9.8f, jumpSpeed * 0.96f);
                    body.gravityScale = 3f;
                    Grounded = false;
                    WallSliding = false;
                    jumpLock = .07f;
                    wallJumpLock = .10f;
                    wallCoyote = jumpBuffer = 0;
                    EclipseAudio.PlayJump(false);
                }
                else if (!grounded && !airJumpUsed)
                {
                    airJumpUsed = true; AirJumpSequence++;
                    v.y = 13.1f;
                    body.gravityScale = 3f;
                    Grounded = false;
                    jumpLock = .07f;
                    jumpBuffer = 0;
                    EclipseAudio.PlayJump(true);
                }
            }
            jumpBuffer = Mathf.Max(0, jumpBuffer - dt);
            if (grounded || WallSliding || Dashing || Diving) FastFalling = false;
            float maxFall = WallSliding ? -3.8f : FastFalling ? -30f : -21f;
            v.y = Mathf.Max(v.y, maxFall);
            incomingFallSpeed = Mathf.Max(0, -v.y - Physics2D.gravity.y * body.gravityScale * dt);
            SetSafeVelocity(v);
        }

        void StartSlide()
        {
            crouched=true;slideTime=.42f;
            box.size=new Vector2(standingSize.x,.55f);
            box.offset=standingOffset+Vector2.down*(standingSize.y-.55f)*.5f;
            CancelStrike();body.linearVelocity=new Vector2(facing*10.8f,body.linearVelocity.y);
        }
        bool CanStand()
        {
            return ClearStandingAt(body.position);
        }
        void Stand(){box.size=standingSize;box.offset=standingOffset;crouched=false;slideTime=0;}
        bool TryHang(float side)
        {
            Vector2 p=body.position;
            var wall=Physics2D.Raycast(p+Vector2.up*.30f,Vector2.right*side,.50f,1<<0);
            if(!wall||Physics2D.Raycast(p+Vector2.up*.83f,Vector2.right*side,.72f,1<<0))return false;
            Vector2 probe=new Vector2(wall.point.x+side*.32f,p.y+.92f);
            var top=Physics2D.Raycast(probe,Vector2.down,.85f,WalkableMask);
            if(!top||top.normal.y<.65f)return false;
            Vector2 stand=top.point+Vector2.up*(standingSize.y*.5f+.055f)-standingOffset;
            if(!ClearStandingAt(stand))return false;
            Vector2 hang=new Vector2(wall.point.x-side*(standingSize.x*.5f+.065f),top.point.y-.37f);
            if(!ClearStandingAt(hang)||(SafeMotion(hang-p)-(hang-p)).sqrMagnitude>.0001f)return false;
            ledgeTarget=stand;ledgeSide=side;Hanging=true;Climbing=false;
            body.position=hang;
            body.linearVelocity=Vector2.zero;body.gravityScale=0;WallSliding=false;airJumpUsed=false;airDashUsed=false;jumpBuffer=0;return true;
        }
        void TryGrapple()
        {
            if(!EclipseAnchor.Find(body.position,facing,out grappleTarget))return;
            EclipseAudio.PlayGrapple();
            grappleTime=.65f;CancelStrike();body.gravityScale=0;body.linearVelocity=Vector2.zero;
            if(!grappleLine)
            {
                var g=new GameObject("Eclipse grapple thread");g.transform.SetParent(transform,false);
                grappleLine=g.AddComponent<LineRenderer>();grappleLine.positionCount=2;grappleLine.useWorldSpace=true;grappleLine.startWidth=.055f;grappleLine.endWidth=.025f;
                var combat=GetComponent<EclipseCombat>();if(combat&&(combat.GlowMaterial||combat.Material))grappleLine.sharedMaterial=combat.GlowMaterial?combat.GlowMaterial:combat.Material;
                grappleLine.startColor=new Color(1,.86f,.72f);grappleLine.endColor=new Color(1,.35f,.55f);grappleLine.sortingOrder=11;
            }
            grappleLine.SetPosition(0,body.position);grappleLine.SetPosition(1,grappleTarget);grappleLine.enabled=true;
        }
        bool TickTraversal(float dt)
        {
            if(crouched)
            {
                jumpBuffer=0;dashBuffer=0;dashQueued=false;
                slideTime=Mathf.Max(0,slideTime-dt);
                if(slideTime<=0&&CanStand()){Stand();return false;}
                body.gravityScale=3;
                SetSafeVelocity(new Vector2(slideTime>0?facing*Mathf.Lerp(4f,10.8f,slideTime/.42f):axis*2.6f,body.linearVelocity.y));
                return true;
            }
            if(Grappling)
            {
                jumpBuffer=0;dashBuffer=0;dashQueued=false;WallSliding=false;
                grappleTime-=dt;Vector2 delta=grappleTarget-body.position;
                if(grappleTime<=0||delta.magnitude<.8f||Physics2D.CapsuleCast(body.position,standingSize*.8f,CapsuleDirection2D.Vertical,0,delta.normalized,.32f,1<<0))
                {grappleTime=0;if(grappleLine)grappleLine.enabled=false;body.gravityScale=3;SetSafeVelocity(new Vector2(facing*3.5f,5.5f));airJumpUsed=false;airDashUsed=false;return true;}
                body.gravityScale=0;SetSafeVelocity(delta.normalized*17f);
                if(grappleLine){grappleLine.SetPosition(0,transform.position);grappleLine.SetPosition(1,grappleTarget);}
                return true;
            }
            if(Hanging)
            {
                dashBuffer=0;dashQueued=false;WallSliding=false;
                body.gravityScale=0;body.linearVelocity=Vector2.zero;
                if(EclipseInput.Vertical<-.5f||axis*ledgeSide<-.3f){Hanging=false;ledgeLock=.35f;body.gravityScale=3;return true;}
                if(jumpBuffer>0||EclipseInput.Vertical>.5f){Hanging=false;Climbing=true;ledgeTime=.4f;jumpBuffer=0;}
                return true;
            }
            if(Climbing)
            {
                jumpBuffer=0;dashBuffer=0;dashQueued=false;WallSliding=false;
                ledgeTime-=dt;body.gravityScale=0;body.linearVelocity=Vector2.zero;
                Vector2 p=body.position;
                Vector2 target=p.y<ledgeTarget.y-.04f?new Vector2(p.x,ledgeTarget.y):ledgeTarget;
                Vector2 step=Vector2.MoveTowards(p,target,8.5f*dt)-p;
                body.MovePosition(p+SafeMotion(step));
                if(Vector2.Distance(p,ledgeTarget)<.09f||ledgeTime<=0)
                {Climbing=false;ledgeLock=.35f;body.gravityScale=3;}
                return true;
            }
            return false;
        }
        void CancelTraversal(bool forceStand=false)
        {
            Hanging=Climbing=false;grappleTime=slideTime=diveTime=0;swiftStepActive=false;
            if(grappleLine)grappleLine.enabled=false;
            if(crouched&&(forceStand||CanStand()))Stand();
            ledgeLock=.35f;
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
            CancelTraversal();CancelStrike();knockbackTime=.20f;
            dashTime=0;dashQueued=false;jumpBuffer=0;coyote=0;wallCoyote=0;wallJumpLock=0;recoilTime=0;Binding=false;WallSliding=false;
            body.gravityScale=3;
            body.linearVelocity=new Vector2(Mathf.Sign(direction)*5.7f,3.0f);
        }
        public bool Wading {get;set;}
        public bool WallKicking=>wallJumpLock>0;
        public void ShowPose(NoaPose pose,float duration)
        {
            var art=GetComponent<EclipseSpriteCharacter>();
            if(art){var combat=GetComponent<EclipseCombat>();art.Motion.Play(pose,pose==NoaPose.Pickup&&combat&&combat.IsLily?.36f:duration);}
        }
        public void RespawnAfterDeath()
        {
            var art=GetComponent<EclipseSpriteCharacter>();
            if(art)art.PlayDeath();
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
            CancelTraversal(true);
            AccelerationBlend=TurnBlend=0;
            body.position = spawn;
            body.linearVelocity = Vector2.zero;
            body.gravityScale = 3;
            dashTime = cooldown = jumpBuffer = coyote = 0;
            airDashUsed = dashQueued = airJumpUsed = false;
            jumpLock=knockbackTime=dashBuffer=strikeTime=diveTime=wallCoyote=wallJumpLock=recoilTime=0;strikeBraking=false;swiftStepActive=false; Grounded=false; WallSliding=false; Binding=false; wallDir=lastWallDir=0;
            incomingFallSpeed = 0;
        }
    }
}
