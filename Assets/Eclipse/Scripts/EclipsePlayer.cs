using UnityEngine;
using UnityEngine.InputSystem;

namespace Eclipse
{
    [RequireComponent(typeof(Rigidbody2D), typeof(BoxCollider2D))]
    public sealed class EclipsePlayer : MonoBehaviour
    {
        [SerializeField] float speed = 7f, jumpSpeed = 12f, dashSpeed = 18f;
        Rigidbody2D body;
        BoxCollider2D box;
        float axis, facing = 1, coyote, jumpBuffer, dashTime, cooldown;
        bool dashQueued, airDashUsed;
        Vector2 spawn;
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
            if (axis != 0 && !Dashing) facing = Mathf.Sign(axis);
            if (k.spaceKey.wasPressedThisFrame) jumpBuffer = 0.13f;
            if (k.leftShiftKey.wasPressedThisFrame || k.rightShiftKey.wasPressedThisFrame) dashQueued = true;
            if (k.rKey.wasPressedThisFrame || body.position.y < -12) Respawn();
        }

        void FixedUpdate()
        {
            float dt = Time.fixedDeltaTime;
            // The prototype uses layer 0 for terrain and layer 2 for its player.
            Bounds b = box.bounds;
            bool grounded = body.linearVelocity.y <= 0.05f && Physics2D.BoxCast(
                new Vector2(b.center.x, b.min.y + 0.06f),
                new Vector2(b.size.x * 0.85f, 0.08f), 0, Vector2.down, 0.12f, 1 << 0);
            Grounded = grounded;
            coyote = grounded ? 0.12f : Mathf.Max(0, coyote - dt);
            if (grounded && !Dashing) airDashUsed = false;
            cooldown = Mathf.Max(0, cooldown - dt);
            if (dashQueued && cooldown <= 0 && !airDashUsed)
            {
                dashTime = 0.15f;
                cooldown = 0.35f;
                airDashUsed = true;
            }
            dashQueued = false;
            if (Dashing)
            {
                body.gravityScale = 0;
                body.linearVelocity = new Vector2(facing * dashSpeed, 0);
                dashTime = Mathf.Max(0, dashTime - dt);
                return;
            }
            body.gravityScale = 3;
            Vector2 v = body.linearVelocity;
            v.x = Mathf.MoveTowards(v.x, speed * axis, 70 * dt);
            if (jumpBuffer > 0 && coyote > 0)
            {
                v.y = jumpSpeed;
                coyote = jumpBuffer = 0;
            }
            jumpBuffer = Mathf.Max(0, jumpBuffer - dt);
            body.linearVelocity = v;
        }

        void Respawn()
        {
            body.position = spawn;
            body.linearVelocity = Vector2.zero;
            body.gravityScale = 3;
            dashTime = cooldown = jumpBuffer = coyote = 0;
            airDashUsed = dashQueued = false;
        }
    }
}
