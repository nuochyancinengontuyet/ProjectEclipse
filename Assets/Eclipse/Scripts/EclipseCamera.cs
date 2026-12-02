using UnityEngine;
namespace Eclipse
{
    public sealed class EclipseCamera : MonoBehaviour
    {
        public Transform target;
        Vector3 followPosition;
        float velX, velY;
        float anchorX, anchorY;
        float lookAheadX;
        EclipsePlayer player;
        Rigidbody2D playerBody;
        Camera cam;
        int lastLanding,lastImpact;
        EclipseCombat combat;
        float shakeTime, shakeStrength;
        float lookHoldTime, lookOffsetY;
        bool snap = true;

        const float DeadzoneX = 1.15f;
        const float DeadzoneUp = 1.65f;
        const float DeadzoneDown = 0.85f;

        public void SnapNextFrame(){snap=true;velX=velY=0;shakeTime=0;lookHoldTime=0;lookOffsetY=0;lookAheadX=0;}

        void LateUpdate()
        {
            if (!target) return;
            if (!cam) cam = GetComponent<Camera>();
            if (!player)
            {
                player = target.GetComponent<EclipsePlayer>();
                combat = target.GetComponent<EclipseCombat>();
                playerBody = target.GetComponent<Rigidbody2D>();
                followPosition = transform.position;
                anchorX = target.position.x;
                anchorY = target.position.y;
            }
            if (player && lastLanding != player.LandingSequence)
            {
                lastLanding = player.LandingSequence;
                if (player.LandingStrength > 0.72f)
                {
                    shakeTime = .10f;
                    shakeStrength = Mathf.Lerp(.02f, .06f, Mathf.InverseLerp(0.72f, 1f, player.LandingStrength));
                }
            }
            if (combat && lastImpact != combat.ImpactSequence)
            {
                lastImpact = combat.ImpactSequence;
                if (combat.ImpactStrength > 0.4f)
                {
                    shakeTime = .10f;
                    shakeStrength = Mathf.Lerp(.02f, .08f, combat.ImpactStrength);
                }
            }

            float dt = Time.deltaTime;
            float verticalInput = EclipseInput.Vertical;
            bool canLook = player && player.enabled && player.Grounded && Mathf.Abs(player.MoveIntent) < .1f
                && !player.Dashing && !player.Binding && !player.TraversalBusy && !player.KnockedBack
                && (!combat || (!combat.Attacking && !combat.ChargingBow && !combat.CharacterCasting))
                && Mathf.Abs(verticalInput) > .5f;
            if (canLook)
            {
                lookHoldTime += dt;
                float targetLook = lookHoldTime >= .35f ? (verticalInput > 0 ? 2.4f : -2.8f) : 0f;
                lookOffsetY = Mathf.MoveTowards(lookOffsetY, targetLook, dt * 8f);
            }
            else
            {
                lookHoldTime = 0f;
                lookOffsetY = Mathf.MoveTowards(lookOffsetY, 0f, dt * 11f);
            }

            Vector2 pos = target.position;
            if (snap)
            {
                anchorX = pos.x;
                anchorY = pos.y;
                lookAheadX = player ? player.Facing * 0.9f : 0f;
            }
            else
            {
                // Horizontal deadzone prevents micro-adjustments and turn-arounds from whipping the camera.
                if (pos.x > anchorX + DeadzoneX) anchorX = pos.x - DeadzoneX;
                else if (pos.x < anchorX - DeadzoneX) anchorX = pos.x + DeadzoneX;

                // Vertical deadzone keeps normal jumps steady; smoothly glides when landing on a new height or falling.
                if (player && player.Grounded)
                {
                    anchorY = Mathf.MoveTowards(anchorY, pos.y, dt * 6.5f);
                }
                else
                {
                    if (pos.y > anchorY + DeadzoneUp) anchorY = pos.y - DeadzoneUp;
                    else if (pos.y < anchorY - DeadzoneDown) anchorY = pos.y + DeadzoneDown;
                }

                // Gentle, gradual look-ahead only when actively moving.
                float targetLookX = player && Mathf.Abs(player.MoveIntent) > .15f ? Mathf.Sign(player.MoveIntent) * 1.45f : (player ? player.Facing * 0.55f : 0f);
                lookAheadX = Mathf.MoveTowards(lookAheadX, targetLookX, dt * 2.6f);
            }

            float halfW = cam.orthographicSize * cam.aspect;
            float halfH = cam.orthographicSize;
            float left = EclipseIllustratedLevel.LeftBound;
            float right = EclipseIllustratedLevel.RightBound;
            float x = halfW * 2 >= right - left
                ? (left + right) * .5f
                : Mathf.Clamp(anchorX + lookAheadX, left + halfW, right - halfW);

            float lo = EclipseIllustratedLevel.BottomBound + halfH;
            float hi = EclipseIllustratedLevel.TopBound - halfH;
            float fallLead = player && !player.Grounded && playerBody && playerBody.linearVelocity.y < -11f
                ? Mathf.Clamp((playerBody.linearVelocity.y + 11f) * .12f, -1.1f, 0f)
                : 0f;
            float y = lo > hi
                ? (lo + hi) * .5f
                : Mathf.Clamp(anchorY + 1.0f + fallLead + lookOffsetY, lo, hi);

            if (snap)
            {
                followPosition = new Vector3(x, y, -10f);
                velX = velY = 0f;
                snap = false;
            }
            else
            {
                float nx = Mathf.SmoothDamp(followPosition.x, x, ref velX, 0.24f, 22f, dt);
                float ny = Mathf.SmoothDamp(followPosition.y, y, ref velY, 0.28f, 18f, dt);
                followPosition = new Vector3(nx, ny, -10f);
            }

            if (shakeTime > 0f)
            {
                float t = shakeTime / .10f;
                float phase = (.10f - shakeTime) * 38f;
                float oy = -Mathf.Cos(phase) * shakeStrength * t;
                float ox = Mathf.Sin(phase * 1.37f) * shakeStrength * .45f * t;
                transform.position = followPosition + new Vector3(ox, oy, 0f);
                shakeTime = Mathf.Max(0f, shakeTime - dt);
            }
            else
            {
                transform.position = followPosition;
            }
        }
    }
}
