using UnityEngine;

namespace Eclipse
{
    public sealed class EclipseEnemy : MonoBehaviour
    {
        public int Health { get; private set; } = 3;
        public bool Alive => Health > 0;
        public bool IsBoss { get; private set; }
        public bool IsFinalBoss { get; private set; }
        public int MaxHealth { get; private set; } = 3;
        public bool Enraged => IsBoss && Health <= MaxHealth / 2;
        public bool Defeated => Health <= 0;
        public bool Staggered => stagger > 0;
        public float StaggerProgress => Mathf.Clamp01(poise / (IsFinalBoss ? 18f : 14f));
        public BoxCollider2D BodyCollider => creatureBox;
        public bool Targetable => Alive && !concealed;

        int pattern, variant, slam;
        float slamTime, slamX, poise, poiseDelay, stagger, armorCooldown;
        Vector2 target;
        EclipseArena arena;
        SpriteRenderer marker, poiseBar, slamIcon, hpFillBar;
        float hpBarWidth;
        SpriteRenderer accessory;
        float hopTime, lungeTime, minX, maxX, direction = 1, windup, recovery, stun, flash;
        float attackDirection, phaseTime, clock, deathClock, echoClock, strikeFlash, baseScale = 1.48f;
        float visualLean, visualSquash;
        bool hopping, lunging, attacking, concealed, hitOnce, deathPlayed;
        int phase, summons, comboHitsLeft;
        string spawnId;
        Vector2 home, lockedPoint;
        EclipseCombat combat;
        Rigidbody2D body;
        SpriteRenderer visual, groundShadow;
        SpriteRenderer[] bars = new SpriteRenderer[3];
        SpriteRenderer[] illusions;
        SpriteRenderer burrowTell;
        EclipseCreatureArt creatureArt;
        EclipseEnemyArt customArt;
        AudioSource creatureAudio;
        BoxCollider2D creatureBox;

        bool Flying => variant == 3;
        bool Caster => variant == 4;
        bool Charger => variant == 5;
        bool Shielded => variant == 6;
        bool Hopper => variant == 7;
        bool NewCreature => variant >= 8 && variant <= 17;
        bool CustomArchetype => variant >= 19 && variant <= 22;
        bool Spectral => variant == 10 || variant == 12 || variant == 17 || variant == 20;

        Color AttackTint => IsFinalBoss ? new Color(.78f, .24f, 1f)
            : IsBoss ? new Color(1f, .16f, .30f)
            : variant == 19 ? new Color(1f, .12f, .26f)
            : variant == 20 ? new Color(.84f, .28f, 1f)
            : variant == 21 ? new Color(.98f, .30f, .24f)
            : variant == 22 ? new Color(.92f, .86f, 1f)
            : variant == 17 || variant == 10 ? new Color(.56f, .78f, 1f)
            : variant == 16 ? new Color(.65f, .92f, 1f)
            : variant == 13 ? new Color(1f, .78f, .36f)
            : new Color(1f, .26f, .42f);

        void Cue()
        {
            if (NewCreature && creatureAudio && creatureArt)
                creatureAudio.PlayOneShot(creatureArt.Call(variant), .55f);
            else if (combat)
                combat.EnemyAttackSound();
        }

        void Telegraph(float scale = 1.15f)
        {
            Cue();
            if (arena)
                arena.EnemyTelegraphGlint(body.position + new Vector2(direction * .28f, IsBoss ? .65f : .35f), AttackTint, scale);
        }

        void SpawnStrikeArc(int shapeId, float size, float angle = 0f, float offsetX = .75f, float offsetY = .12f)
        {
            strikeFlash = .20f;
            if (arena)
                arena.EnemySlash(body.position + new Vector2(direction * offsetX, offsetY), direction, shapeId, size, AttackTint, angle, .22f);
        }

        void EmitEcho(float interval = .045f)
        {
            echoClock -= Time.fixedDeltaTime;
            if (echoClock <= 0f && arena && visual)
            {
                echoClock = interval;
                arena.EnemyAfterimage(visual, AttackTint, .18f);
            }
        }

        void BeginPhase(int next, float seconds) { phase = next; phaseTime = seconds; hitOnce = false; }
        void StopHorizontal() { body.linearVelocity = new Vector2(0, body.gravityScale == 0 ? 0 : body.linearVelocity.y); }
        bool ClearPlayer(Vector2 delta, float range) => delta.magnitude < range && !Physics2D.Linecast(body.position, combat.transform.position, 1 << 0);
        void Strike(Vector2 delta, float range) { if (!hitOnce && ClearPlayer(delta, range)) { hitOnce = true; combat.Damage(delta.x >= 0 ? 1 : -1, this, IsBoss && Enraged ? 2 : 1); } }

        void Walk(float speed)
        {
            if ((direction < 0 && body.position.x <= minX) || (direction > 0 && body.position.x >= maxX)
                || !Physics2D.Raycast(body.position + Vector2.right * direction * .52f, Vector2.down, 1.05f, EclipsePlayer.WalkableMask)
                || Physics2D.Raycast(body.position, Vector2.right * direction, .55f, 1 << 0)) speed = 0;
            body.linearVelocity = new Vector2(direction * speed, body.linearVelocity.y);
        }

        void Drift(Vector2 velocity)
        {
            if (velocity.sqrMagnitude > .01f && Physics2D.Raycast(body.position, velocity.normalized, .65f, 1 << 0)) velocity = Vector2.zero;
            body.linearVelocity = velocity;
        }

        void Hide(bool value)
        {
            concealed = value; creatureBox.enabled = !value; visual.enabled = !value;
            if (!value) { var playerBox = combat.GetComponent<CapsuleCollider2D>(); if (playerBox) Physics2D.IgnoreCollision(creatureBox, playerBox); }
            body.gravityScale = value || Spectral ? 0 : 3;
            foreach (var r in GetComponentsInChildren<SpriteRenderer>()) if (r != visual && r != burrowTell) r.enabled = !value;
            if (!value)
            {
                if (hpFillBar) hpFillBar.enabled = Health > 0;
                else for (int i = 0; i < bars.Length; i++) bars[i].enabled = i < Health;
            }
        }

        bool SafePoint(float x, out Vector2 p)
        {
            x = Mathf.Clamp(x, minX, maxX);
            var ground = Physics2D.Raycast(new Vector2(x, home.y + 1.4f), Vector2.down, 3.8f, EclipsePlayer.WalkableMask);
            p = ground ? ground.point + Vector2.up * (creatureBox.size.y * .5f + .06f) : home;
            return ground && !Physics2D.OverlapBox(p, creatureBox.size * .92f, 0, 1 << 0);
        }

        void Mirage(bool visible)
        {
            if (illusions == null)
            {
                if (!visible) return;
                illusions = new SpriteRenderer[2];
                for (int i = 0; i < 2; i++)
                {
                    var g = new GameObject("Mirror decoy"); g.transform.SetParent(transform, false);
                    var sr = g.AddComponent<SpriteRenderer>(); sr.sharedMaterial = visual.sharedMaterial; sr.sortingOrder = 6;
                    sr.sprite = creatureArt.Frame(variant, 1); sr.color = new Color(.45f, .8f, 1, .38f);
                    sr.transform.localScale = visual.transform.localScale; illusions[i] = sr;
                }
            }
            for (int i = 0; i < 2; i++) { var r = illusions[i]; r.enabled = visible; r.transform.localPosition = new Vector3((i == 0 ? -1 : 1) * (.9f + Mathf.Sin(clock * 4) * .25f), .15f, 0); }
        }

        // 4 Brand-new enemy archetypes (19..22)
        void TickCustomArchetype(Vector2 delta, float dt)
        {
            clock += dt; phaseTime -= dt;
            bool visible = ClearPlayer(delta, variant == 22 ? 9.5f : 7.8f);
            if (phase == 0 && visible) direction = delta.x >= 0 ? 1 : -1;
            if (phase == 0 && !visible && (body.position.x >= maxX || body.position.x <= minX)) direction = body.position.x >= maxX ? -1 : 1;

            switch (variant)
            {
                case 19: // Blood Lancer: mid-range crouch telegraph -> blistering piercing lance dash!
                    if (phase == 1)
                    {
                        StopHorizontal();
                        if (phaseTime <= 0)
                        {
                            BeginPhase(2, .34f);
                            attackDirection = direction;
                            SpawnStrikeArc(3, 3.2f, 0f, 1.05f, .06f);
                            Cue();
                        }
                        return;
                    }
                    if (phase == 2)
                    {
                        EmitEcho(.038f);
                        bool wall = (body.position.x <= minX && attackDirection < 0) || (body.position.x >= maxX && attackDirection > 0)
                            || !Physics2D.Raycast(body.position + Vector2.right * attackDirection * .65f, Vector2.down, 1.15f, EclipsePlayer.WalkableMask);
                        body.linearVelocity = new Vector2(wall ? 0 : attackDirection * 11.2f, body.linearVelocity.y);
                        Strike(delta, 1.55f);
                        if (phaseTime <= 0 || wall) { StopHorizontal(); BeginPhase(3, .95f); }
                        return;
                    }
                    if (phase == 3) { StopHorizontal(); if (phaseTime <= 0) phase = 0; return; }
                    if (visible && Mathf.Abs(delta.x) < 4.8f && Mathf.Abs(delta.y) < 1.6f)
                    {
                        BeginPhase(1, .52f);
                        Telegraph(1.35f);
                    }
                    else Walk(visible ? 2.4f : 1.1f);
                    break;

                case 20: // Cinder Wisp: figure-8 float -> violet cast ring -> 3-orb fan spread volley!
                    Vector2 fig8 = home + new Vector2(Mathf.Sin(clock * 1.6f) * Mathf.Min(1.8f, (maxX - minX) * .45f), Mathf.Sin(clock * 3.2f) * .48f);
                    Drift(phase == 1 ? Vector2.zero : Vector2.ClampMagnitude((fig8 - body.position) * 2.6f, 2.8f));
                    if (phase == 0 && visible && delta.magnitude < 7.5f)
                    {
                        lockedPoint = combat.transform.position;
                        BeginPhase(1, .72f);
                        Telegraph(1.25f);
                        if (arena) arena.EnemyCastRing(body.position, AttackTint, 2.1f, .45f);
                    }
                    else if (phase == 1 && phaseTime <= 0)
                    {
                        strikeFlash = .25f;
                        if (arena)
                        {
                            arena.EnemyCastRing(body.position, new Color(1f, .62f, .32f), 2.6f, .28f);
                            arena.FireEnemySpread(body.position, lockedPoint - body.position, 3, 34f, AttackTint, 5.4f);
                        }
                        Cue();
                        BeginPhase(2, 1.85f);
                    }
                    else if (phase == 2 && phaseTime <= 0) phase = 0;
                    break;

                case 21: // Briar Crawler: hunches low with telegraph -> ferocious thorn-dash across platform!
                    if (phase == 1)
                    {
                        StopHorizontal();
                        if (phaseTime <= 0)
                        {
                            BeginPhase(2, .56f);
                            attackDirection = direction;
                            SpawnStrikeArc(1, 2.3f, 0f, .75f, .05f);
                            Cue();
                        }
                        return;
                    }
                    if (phase == 2)
                    {
                        EmitEcho(.042f);
                        bool wall = (body.position.x <= minX && attackDirection < 0) || (body.position.x >= maxX && attackDirection > 0)
                            || !Physics2D.Raycast(body.position + Vector2.right * attackDirection * .6f, Vector2.down, 1.15f, EclipsePlayer.WalkableMask);
                        body.linearVelocity = new Vector2(wall ? 0 : attackDirection * 8.6f, body.linearVelocity.y);
                        Strike(delta, 1.10f);
                        if (phaseTime <= 0 || wall) { StopHorizontal(); BeginPhase(3, .85f); }
                        return;
                    }
                    if (phase == 3) { StopHorizontal(); if (phaseTime <= 0) phase = 0; return; }
                    if (visible && Mathf.Abs(delta.x) < 4.5f && Mathf.Abs(delta.y) < 1.4f)
                    {
                        BeginPhase(1, .42f);
                        Telegraph(1.1f);
                    }
                    else Walk(visible ? 2.1f : 1.25f);
                    break;

                case 22: // Moonlight Duelist: acrobatic 2-hit crossing sword combo + nimble backstep!
                    if (phase == 1)
                    {
                        StopHorizontal();
                        if (phaseTime <= 0)
                        {
                            comboHitsLeft = 2;
                            BeginPhase(2, .20f);
                            attackDirection = direction;
                            SpawnStrikeArc(0, 2.4f, 0f, .82f, .10f);
                            Cue();
                        }
                        return;
                    }
                    if (phase == 2)
                    {
                        EmitEcho(.04f);
                        Walk(6.4f);
                        Strike(delta, 1.45f);
                        if (phaseTime <= 0)
                        {
                            comboHitsLeft--;
                            if (comboHitsLeft > 0)
                            {
                                direction = delta.x >= 0 ? 1 : -1;
                                BeginPhase(2, .22f);
                                SpawnStrikeArc(2, 2.6f, 0f, .88f, .15f);
                                Cue();
                            }
                            else
                            {
                                // Agile Silksong-style backstep hop!
                                BeginPhase(3, .36f);
                                body.linearVelocity = new Vector2(-direction * 5.2f, 4.4f);
                            }
                        }
                        return;
                    }
                    if (phase == 3)
                    {
                        if (phaseTime <= 0) { StopHorizontal(); BeginPhase(4, .65f); }
                        return;
                    }
                    if (phase == 4) { StopHorizontal(); if (phaseTime <= 0) phase = 0; return; }
                    if (visible && Mathf.Abs(delta.x) < 2.6f && Mathf.Abs(delta.y) < 1.6f)
                    {
                        BeginPhase(1, .34f);
                        Telegraph(1.25f);
                    }
                    else Walk(visible ? 4.2f : 1.4f);
                    break;
            }
        }

        // Unique 4-pattern AI for Final Boss: THE SPIRE SOVEREIGN (variant 18)
        void TickFinalBoss(Vector2 delta, float dt)
        {
            clock += dt; phaseTime -= dt;
            bool nearby = Mathf.Abs(delta.y) < 4.5f && Mathf.Abs(delta.x) < 12.5f;
            if (phase == 0 && nearby) direction = delta.x >= 0 ? 1 : -1;

            // Phase 10/11: Twin Eclipse Crossing Combo
            if (phase == 10)
            {
                StopHorizontal();
                if (phaseTime <= 0)
                {
                    comboHitsLeft = Enraged ? 3 : 2;
                    BeginPhase(11, .22f);
                    SpawnStrikeArc(0, 3.6f, 0f, 1.15f, .25f);
                    Cue();
                }
                return;
            }
            if (phase == 11)
            {
                EmitEcho(.036f);
                Walk(Enraged ? 8.2f : 6.4f);
                Strike(delta, 2.0f);
                if (phaseTime <= 0)
                {
                    comboHitsLeft--;
                    if (comboHitsLeft > 0)
                    {
                        direction = delta.x >= 0 ? 1 : -1;
                        BeginPhase(11, .20f);
                        SpawnStrikeArc(comboHitsLeft == 1 ? 4 : 2, 3.9f, 0f, 1.25f, .25f);
                        if (Enraged && arena) arena.FireEnemyWave(body.position, direction, AttackTint, 9.2f);
                        Cue();
                    }
                    else { StopHorizontal(); BeginPhase(99, Enraged ? .48f : .72f); }
                }
                return;
            }

            // Phase 20/21: Eclipse Barrage (3-orb / 5-orb fan spread!)
            if (phase == 20)
            {
                StopHorizontal();
                if (phaseTime <= 0)
                {
                    strikeFlash = .28f;
                    if (arena)
                    {
                        arena.EnemyCastRing(body.position + Vector2.up * .4f, AttackTint, 3.6f, .34f);
                        arena.FireEnemySpread(body.position + Vector2.up * .4f, delta, Enraged ? 5 : 3, Enraged ? 58f : 38f, AttackTint, Enraged ? 6.6f : 5.8f);
                    }
                    Cue();
                    BeginPhase(99, Enraged ? .55f : .85f);
                }
                return;
            }

            // Phase 30/31/32: Shadow Blink Strike (teleport behind player -> telegraph glint -> wide cleave!)
            if (phase == 30)
            {
                StopHorizontal();
                if (phaseTime <= 0)
                {
                    if (arena) arena.EnemyCastRing(body.position, AttackTint, 2.8f, .30f);
                    Hide(true);
                    BeginPhase(31, .42f);
                }
                return;
            }
            if (phase == 31)
            {
                if (phaseTime <= 0)
                {
                    float behind = combat.transform.position.x - Mathf.Sign(delta.x == 0 ? 1 : delta.x) * 2.1f;
                    if (SafePoint(behind, out var dest)) body.position = dest;
                    Hide(false);
                    direction = (combat.transform.position.x >= body.position.x) ? 1 : -1;
                    if (arena) arena.EnemyCastRing(body.position, AttackTint, 2.8f, .28f);
                    Telegraph(1.65f);
                    BeginPhase(32, Enraged ? .34f : .46f);
                }
                return;
            }
            if (phase == 32)
            {
                StopHorizontal();
                if (phaseTime <= 0)
                {
                    SpawnStrikeArc(4, 4.3f, 0f, 1.3f, .22f);
                    if (arena) arena.FireEnemyWave(body.position, direction, AttackTint, 9.4f);
                    Strike(delta, 2.35f);
                    Cue();
                    BeginPhase(99, Enraged ? .52f : .80f);
                }
                return;
            }

            // Recovery cooldown
            if (phase == 99) { StopHorizontal(); if (phaseTime <= 0) phase = 0; return; }

            if (!nearby) { StopHorizontal(); return; }
            int pick = pattern % 4;
            if (pick == 3 && Mathf.Abs(delta.x) < 7.5f) { BeginSlam(); return; }
            if (pick == 2)
            {
                pattern++;
                BeginPhase(30, .28f);
                Telegraph(1.45f);
                return;
            }
            if (pick == 1)
            {
                pattern++;
                BeginPhase(20, Enraged ? .48f : .64f);
                Telegraph(1.45f);
                if (arena) arena.EnemyCastRing(body.position + Vector2.up * .4f, AttackTint, 2.5f, .42f);
                return;
            }
            if (Mathf.Abs(delta.x) < 3.5f)
            {
                pattern++;
                BeginPhase(10, Enraged ? .30f : .42f);
                Telegraph(1.45f);
                return;
            }
            Walk(Enraged ? 4.4f : 3.2f);
        }

        void TickCreature(Vector2 delta, float dt)
        {
            clock += dt; phaseTime -= dt;
            bool visible = ClearPlayer(delta, variant == 14 ? 10f : 6.5f);
            if (phase == 0 && visible) direction = delta.x >= 0 ? 1 : -1;
            if (phase == 0 && !visible && (body.position.x >= maxX || body.position.x <= minX)) direction = body.position.x >= maxX ? -1 : 1;
            switch (variant)
            {
                case 8: // Marionette: jerky windup -> sudden claw rush with angular slash VFX!
                    if (phase == 1) { StopHorizontal(); if (phaseTime <= 0) { BeginPhase(2, .24f); SpawnStrikeArc(0, 2.1f, 0f, .72f, .10f); Cue(); } return; }
                    if (phase == 2) { EmitEcho(.05f); Walk(5.4f); Strike(delta, 1.3f); if (phaseTime <= 0) BeginPhase(3, .75f); return; }
                    if (phase == 3) { StopHorizontal(); if (phaseTime <= 0) phase = 0; return; }
                    if (visible && delta.magnitude < 2.2f) { BeginPhase(1, .42f); Telegraph(1.1f); } else Walk(Mathf.Repeat(clock, .82f) < .28f ? 3.4f : 0); break;

                case 9: // Worm: pulsing ground burrow tell -> explosive emergence + rising crimson bite arc!
                    StopHorizontal();
                    if (phase == 0 && visible) { lockedPoint = body.position; BeginPhase(1, .55f); Telegraph(1.15f); }
                    else if (phase == 1 && phaseTime <= 0) { if (arena) arena.EnemyCastRing(body.position, AttackTint, 1.8f, .28f); Hide(true); BeginPhase(2, .8f); if (SafePoint(combat.transform.position.x, out var p)) lockedPoint = p; if (burrowTell) { burrowTell.transform.position = lockedPoint + Vector2.down * .32f; burrowTell.enabled = true; } }
                    else if (phase == 2 && phaseTime <= 0) { body.position = lockedPoint; Hide(false); if (burrowTell) burrowTell.enabled = false; if (arena) { arena.EnemyDeathBurst(lockedPoint, AttackTint, false); SpawnStrikeArc(4, 2.4f, 90f * direction, 0f, .45f); } BeginPhase(3, .48f); Cue(); }
                    else if (phase == 3 && phaseTime <= 0) { Strike(delta, 1.55f); BeginPhase(4, 1.25f); }
                    else if (phase == 4 && phaseTime <= 0) phase = 0; break;

                case 10: // Mirror: shimmering decoys + cyan cast ring on orb shot!
                    Drift(Vector2.ClampMagnitude((home + Vector2.up * Mathf.Sin(clock * 2) * .25f - body.position) * 2f, 1.8f));
                    Mirage(phase == 1);
                    if (phase == 0 && visible) { BeginPhase(1, .8f); lockedPoint = combat.transform.position; Telegraph(1.1f); if (arena) arena.EnemyCastRing(body.position, AttackTint, 1.9f, .45f); }
                    else if (phase == 1 && phaseTime <= 0) { strikeFlash = .22f; arena.FireEnemyOrb(body.position, lockedPoint - body.position); Mirage(false); BeginPhase(2, 1.5f); }
                    else if (phase == 2 && phaseTime <= 0) phase = 0; break;

                case 11: // Sentinel: guarded approach -> heavy counter-cleave slash VFX!
                    if (phase == 1) { StopHorizontal(); if (phaseTime <= 0) { BeginPhase(2, .32f); SpawnStrikeArc(4, 2.6f, 0f, .92f, .12f); Cue(); } return; }
                    if (phase == 2) { EmitEcho(.05f); Walk(4.6f); Strike(delta, 1.65f); if (phaseTime <= 0) BeginPhase(3, 1.1f); return; }
                    if (phase == 3) { StopHorizontal(); if (phaseTime <= 0) phase = 0; return; }
                    if (visible && delta.magnitude < 1.45f) { BeginPhase(1, .52f); Telegraph(1.25f); } else Walk(visible ? 1.45f : .65f); break;

                case 12: // Moth: elliptical orbit -> telegraph glint -> angled dive with echoes!
                    if (phase == 1) { Drift(Vector2.zero); if (phaseTime <= 0) { BeginPhase(2, .48f); SpawnStrikeArc(3, 2.0f, Mathf.Atan2(lockedPoint.y - body.position.y, lockedPoint.x - body.position.x) * Mathf.Rad2Deg, .3f, 0f); } return; }
                    if (phase == 2) { EmitEcho(.04f); Drift((lockedPoint - body.position).normalized * 7.0f); Strike(delta, 1.0f); if (phaseTime <= 0) BeginPhase(3, 1.2f); return; }
                    Vector2 orbit = home + new Vector2(Mathf.Sin(clock * 2.1f) * Mathf.Min(1.5f, (maxX - minX) * .5f), Mathf.Cos(clock * 2.1f) * .65f);
                    Drift(Vector2.ClampMagnitude((orbit - body.position) * 3, 3.2f));
                    if (phase == 3 && phaseTime <= 0) phase = 0;
                    if (phase == 0 && visible && delta.magnitude < 4.2f) { lockedPoint = combat.transform.position; BeginPhase(1, .52f); Telegraph(1.15f); } break;

                case 13: // Keeper: golden bell ring when summoning reinforcements or firing!
                    StopHorizontal();
                    if (phase == 0 && visible) { BeginPhase(1, .9f); Telegraph(1.25f); if (arena) arena.EnemyCastRing(body.position + Vector2.up * .3f, AttackTint, 2.5f, .5f); lockedPoint = combat.transform.position; }
                    else if (phase == 1 && phaseTime <= 0) { strikeFlash = .25f; if (summons < 2 && arena.SummonCreature(body.position, minX, maxX, spawnId, summons)) { summons++; EclipseAudio.PlayBell(); } else arena.FireEnemyOrb(body.position, lockedPoint - body.position); BeginPhase(2, 2.8f); }
                    else if (phase == 2 && phaseTime <= 0) phase = 0; break;

                case 14: // Stalker: swift pursuit -> crimson twin-claw lunge slash!
                    if (phase == 1) { StopHorizontal(); if (phaseTime <= 0) { BeginPhase(2, .30f); SpawnStrikeArc(1, 2.4f, 0f, .82f, .05f); Cue(); } return; }
                    if (phase == 2) { EmitEcho(.04f); Walk(5.8f); Strike(delta, 1.38f); if (phaseTime <= 0) BeginPhase(3, .9f); return; }
                    if (phase == 3) { Walk(1.3f); if (phaseTime <= 0) phase = 0; return; }
                    if (visible && delta.magnitude < 1.85f) { BeginPhase(1, .45f); Telegraph(1.2f); } else Walk(visible ? 3.7f : .75f); break;

                case 15: // Spider: wall latch & pounce with fang burst!
                    var wall = Physics2D.Raycast(body.position, Vector2.right * direction, .75f, 1 << 0);
                    if (phase == 0 && wall && visible && Mathf.Abs(delta.y) < 4.5f) { body.gravityScale = 0; BeginPhase(1, .7f); Telegraph(1.1f); }
                    if (phase == 1) { body.linearVelocity = new Vector2(0, Physics2D.Raycast(body.position, Vector2.up, .62f, 1 << 0) ? 0 : 2.1f); if (phaseTime <= 0) { body.gravityScale = 3; BeginPhase(2, .75f); SpawnStrikeArc(0, 2.0f, -25f * direction, .55f, 0f); body.linearVelocity = new Vector2(-direction * 3.3f, 0); } return; }
                    if (phase == 2) { EmitEcho(.055f); Strike(delta, 1.1f); if (phaseTime <= 0) BeginPhase(3, .8f); return; }
                    if (phase == 3) { StopHorizontal(); if (phaseTime <= 0) phase = 0; return; }
                    if (visible && delta.magnitude < 2.5f) { BeginPhase(2, .75f); Telegraph(1.1f); SpawnStrikeArc(0, 1.9f, 0f, .55f, .1f); body.linearVelocity = new Vector2(direction * 3.8f, 6f); } else Walk(1.8f); break;

                case 16: // Guardian: crystalline cast ring + glowing exposed core during recovery!
                    StopHorizontal();
                    if (phase == 0 && visible) { BeginPhase(1, .85f); Telegraph(1.2f); if (arena) arena.EnemyCastRing(body.position, AttackTint, 2.2f, .45f); lockedPoint = combat.transform.position; }
                    else if (phase == 1 && phaseTime <= 0) { strikeFlash = .25f; arena.FireEnemyOrb(body.position, lockedPoint - body.position); BeginPhase(2, 1.55f); }
                    else if (phase == 2 && phaseTime <= 0) { BeginPhase(3, .8f); }
                    else if (phase == 3 && phaseTime <= 0) phase = 0; break;

                case 17: // Phantom: violet ring vanish -> relocate behind player -> phantom scythe slash!
                    if (phase == 0) Drift(Vector2.ClampMagnitude((home + Vector2.up * Mathf.Sin(clock * 2) * .3f - body.position) * 2, 1.5f)); else Drift(Vector2.zero);
                    if (phase == 0 && visible) { BeginPhase(1, .55f); Telegraph(1.15f); if (arena) arena.EnemyCastRing(body.position, AttackTint, 2.0f, .35f); }
                    else if (phase == 1 && phaseTime <= 0) { Hide(true); BeginPhase(2, .62f); }
                    else if (phase == 2 && phaseTime <= 0) { if (SafePoint(combat.transform.position.x - direction * 1.25f, out var phantomPoint)) body.position = phantomPoint + Vector2.up * .45f; Hide(false); direction = combat.transform.position.x >= body.position.x ? 1 : -1; if (arena) arena.EnemyCastRing(body.position, AttackTint, 2.2f, .28f); Telegraph(1.3f); BeginPhase(3, .56f); }
                    else if (phase == 3 && phaseTime <= 0) { SpawnStrikeArc(4, 2.9f, 0f, .95f, .10f); Strike(delta, 1.75f); BeginPhase(4, 1.2f); }
                    else if (phase == 4) { Drift(Vector2.zero); if (phaseTime <= 0) phase = 0; } break;
            }
        }

        public void Setup(EclipseCombat owner, float left, float right, int variant = 0, string id = null)
        {
            combat = owner; this.variant = variant; arena = GetComponentInParent<EclipseArena>(); spawnId = id;
            if (variant == 13 && arena) summons = arena.SummonsUsed(id);
            minX = left; maxX = right; home = transform.position;
            IsFinalBoss = variant == 18;
            IsBoss = variant == 2 || IsFinalBoss;
            MaxHealth = IsFinalBoss ? 78 : IsBoss ? 52
                : variant == 19 ? 12 : variant == 20 ? 8 : variant == 21 ? 10 : variant == 22 ? 13
                : variant == 1 ? 10 : variant == 4 ? 8 : variant == 5 ? 10 : variant == 6 ? 13 : variant == 7 ? 7 : 6;
            if (NewCreature) MaxHealth = new[] { 7, 9, 8, 13, 7, 10, 9, 8, 14, 10 }[variant - 8];
            Health = MaxHealth; bars = MaxHealth <= 8 ? new SpriteRenderer[MaxHealth] : new SpriteRenderer[0];
            gameObject.layer = 2;

            var collider = gameObject.AddComponent<BoxCollider2D>();
            collider.size = IsFinalBoss ? new Vector2(1.65f, 1.45f)
                : IsBoss ? new Vector2(1.55f, 1.26f)
                : variant == 19 ? new Vector2(.92f, 1.12f)
                : variant == 20 ? new Vector2(.86f, .88f)
                : variant == 21 ? new Vector2(1.06f, .72f)
                : variant == 22 ? new Vector2(.84f, 1.08f)
                : new Vector2(.88f, .72f);
            if (NewCreature)
            {
                Vector2[] silhouettes = { new Vector2(.78f, 1.02f), new Vector2(1.08f, .56f), new Vector2(.82f, 1.02f), new Vector2(1.05f, 1.05f), new Vector2(1.08f, .85f), new Vector2(.94f, 1.05f), new Vector2(.90f, 1.05f), new Vector2(1.12f, .84f), new Vector2(.94f, 1.08f), new Vector2(.88f, 1.04f) };
                collider.size = silhouettes[variant - 8];
                if (!Spectral) { transform.position += Vector3.up * (collider.size.y * .5f - .36f); home = transform.position; }
            }
            else if (CustomArchetype && !Spectral)
            {
                transform.position += Vector3.up * (collider.size.y * .5f - .36f);
                home = transform.position;
            }
            creatureBox = collider;
            var playerCollider = owner.GetComponent<CapsuleCollider2D>();
            if (playerCollider) Physics2D.IgnoreCollision(collider, playerCollider);
            body = gameObject.AddComponent<Rigidbody2D>(); body.gravityScale = Flying || Spectral ? 0 : 3; body.freezeRotation = true;
            body.collisionDetectionMode = CollisionDetectionMode2D.Continuous; body.interpolation = RigidbodyInterpolation2D.Interpolate;

            var sprite = new GameObject("Enemy visual"); sprite.transform.SetParent(transform, false);
            sprite.transform.localPosition = new Vector3(0, -collider.size.y * .5f, 0);
            baseScale = IsFinalBoss ? 2.55f : IsBoss ? 2.65f : Shielded ? 1.75f : Hopper ? 1.20f : 1.48f;
            visual = sprite.AddComponent<SpriteRenderer>(); visual.sprite = owner.EnemyIdle; visual.sortingOrder = 7;
            if (owner.Material) visual.sharedMaterial = owner.Material;

            if (Flying) { visual.transform.localPosition = Vector3.zero; baseScale = 1.4f; visual.sprite = arena.CrowFrame(0); }
            if (NewCreature)
            {
                creatureArt = arena.GetComponent<EclipseCreatureArt>(); if (!creatureArt) creatureArt = arena.gameObject.AddComponent<EclipseCreatureArt>();
                visual.sprite = creatureArt.Frame(variant, 0) ?? combat.EnemyIdle;
                visual.transform.localPosition = Spectral ? Vector3.zero : new Vector3(0, -collider.size.y * .5f, 0);
                baseScale = new[] { 1.55f, 1.60f, 1.45f, 1.65f, 1.55f, 1.60f, 1.65f, 1.65f, 1.60f, 1.55f }[variant - 8];
                if (variant == 9) { burrowTell = DrawBar("Burrow warning", 0, 0, new Vector2(1.6f, .13f), new Color(1, .22f, .42f, .88f), 13); burrowTell.enabled = false; }
                creatureAudio = gameObject.AddComponent<AudioSource>(); creatureAudio.playOnAwake = false; creatureAudio.spatialBlend = 0;
                var existingAudio = owner.GetComponent<AudioSource>(); if (existingAudio) { creatureAudio.outputAudioMixerGroup = existingAudio.outputAudioMixerGroup; creatureAudio.volume = existingAudio.volume; }
            }
            else if (EclipseEnemyArt.HasCustomArt(variant))
            {
                customArt = arena.GetComponent<EclipseEnemyArt>(); if (!customArt) customArt = arena.gameObject.AddComponent<EclipseEnemyArt>();
                visual.sprite = customArt.Frame(variant, 0) ?? combat.EnemyIdle;
                visual.transform.localPosition = Spectral ? Vector3.zero : new Vector3(0, -collider.size.y * .5f, 0);
                baseScale = variant == 18 ? 2.65f : variant == 2 ? 2.45f : variant == 19 ? 1.78f : variant == 20 ? 1.52f : variant == 21 ? 1.55f : variant == 22 ? 1.62f : variant == 6 ? 1.72f : 1.58f;
            }
            sprite.transform.localScale = new Vector3(baseScale, baseScale, 1);

            // Soft elliptical ground contact shadow under every enemy to anchor them to the illustrated floor
            var artHost = customArt ?? arena.GetComponent<EclipseEnemyArt>() ?? arena.gameObject.AddComponent<EclipseEnemyArt>();
            var shObj = new GameObject("Enemy contact shadow");
            shObj.transform.SetParent(transform, false);
            groundShadow = shObj.AddComponent<SpriteRenderer>();
            groundShadow.sprite = artHost.ShadowSprite;
            groundShadow.sortingOrder = 1;
            if (owner.Material) groundShadow.sharedMaterial = owner.Material;

            if (Shielded) accessory = DrawIcon("Iron shield crest", WorldIcon.Shield, 0, .74f, .46f, 12);
            if (Charger) accessory = DrawIcon("Ash Charger crest", WorldIcon.Charger, 0, .66f, .48f, 12);
            if (Hopper) accessory = DrawIcon("Grave Hopper crest", WorldIcon.Hopper, 0, .64f, .48f, 12);
            if (Caster) accessory = DrawIcon("Void Acolyte crest", WorldIcon.Caster, 0, .74f, .46f, 12);
            if (IsBoss)
            {
                DrawBar("Stagger frame", 0, 2.05f, new Vector2(2.7f, .10f), new Color(.12f, .08f, .18f), 14);
                poiseBar = DrawBar("Stagger meter", 0, 2.05f, new Vector2(0, .065f), new Color(.65f, .83f, 1), 15);
                marker = DrawBar("Slam warning", 0, 0, new Vector2(3.8f, .14f), IsFinalBoss ? new Color(.78f, .24f, 1f, .82f) : new Color(1, .18f, .32f, .78f), 16);
                marker.enabled = false;
                slamIcon = DrawIcon("Slam danger", WorldIcon.Warning, 0, 0, .55f, 16);
                slamIcon.enabled = false;
            }
            if (MaxHealth <= 8)
            {
                for (int i = 0; i < MaxHealth; i++)
                {
                    float spacing = .24f;
                    float x = (i - (MaxHealth - 1) * .5f) * spacing;
                    float y = (NewCreature || CustomArchetype) ? 1.20f : .97f;
                    DrawBar("Health frame", x, y, new Vector2(spacing * .92f, .105f), new Color(.10f, .02f, .05f), 14);
                    bars[i] = DrawBar("Health pip", x, y, new Vector2(spacing * .74f, .065f), new Color(.96f, .24f, .39f), 15);
                }
            }
            else
            {
                hpBarWidth = IsBoss ? 2.65f : 1.55f;
                float y = IsBoss ? 1.85f : (NewCreature || CustomArchetype) ? 1.22f : 1.00f;
                float bh = IsBoss ? .12f : .09f;
                DrawBar("Health frame", 0, y, new Vector2(hpBarWidth + .08f, bh + .05f), new Color(.08f, .02f, .05f), 14);
                hpFillBar = DrawBar("Health fill", 0, y, new Vector2(hpBarWidth, bh), IsFinalBoss ? new Color(.82f, .24f, 1f) : new Color(.96f, .24f, .39f), 15);
            }
        }

        SpriteRenderer DrawIcon(string label, WorldIcon icon, float x, float y, float size, int order)
        {
            var r = DrawBar(label, x, y, new Vector2(size, size), Color.white, order);
            var atlas = arena.GetComponent<EclipseWorldIcons>();
            r.sprite = atlas ? atlas.Get(icon) : null;
            return r;
        }

        SpriteRenderer DrawBar(string label, float x, float y, Vector2 size, Color color, int order)
        {
            var g = new GameObject(label); g.transform.SetParent(transform, false); g.transform.localPosition = new Vector3(x, y, 0);
            g.transform.localScale = new Vector3(size.x, size.y, 1);
            var r = g.AddComponent<SpriteRenderer>(); r.sprite = combat.Square; r.color = color; r.sortingOrder = order;
            if (combat.Material) r.sharedMaterial = combat.Material; return r;
        }

        void FixedUpdate()
        {
            if (!Alive || !combat || !combat.GetComponent<EclipsePlayer>().enabled) return;
            float dt = Time.fixedDeltaTime;
            if (body.position.y < -10f) { if (NewCreature || IsFinalBoss) { Hide(false); if (burrowTell) burrowTell.enabled = false; phase = 0; body.gravityScale = Spectral ? 0 : 3; Mirage(false); } body.position = home; body.linearVelocity = Vector2.zero; attacking = lunging = hopping = false; slam = 0; if (marker) marker.enabled = false; stun = 0; recovery = .4f; return; }
            if (!Flying && !Spectral && arena && arena.Level && arena.Level.IsWading(body.position)) { Drown(); return; }
            flash = Mathf.Max(0, flash - dt); recovery = Mathf.Max(0, recovery - dt); strikeFlash = Mathf.Max(0, strikeFlash - dt);
            armorCooldown = Mathf.Max(0, armorCooldown - dt);
            poiseDelay = Mathf.Max(0, poiseDelay - dt);
            if (poiseDelay <= 0) poise = Mathf.Max(0, poise - dt * (IsBoss ? 1.6f : 1.8f));
            if (IsBoss)
            {
                if (stagger > 0) { stagger = Mathf.Max(0, stagger - dt); if (stagger <= 0) recovery = .42f; body.linearVelocity = new Vector2(0, body.linearVelocity.y); return; }
                if (slam != 0) { TickSlam(dt); return; }
            }
            if (stun > 0) { stun = Mathf.Max(0, stun - dt); return; }
            Vector2 delta = (Vector2)combat.transform.position - body.position;
            if (IsFinalBoss) { TickFinalBoss(delta, dt); return; }
            if (CustomArchetype) { TickCustomArchetype(delta, dt); return; }
            if (NewCreature) { TickCreature(delta, dt); return; }
            if (Flying) { TickFlight(delta, dt); return; }
            if (Caster) { TickCaster(delta, dt); return; }
            if (Hopper) { TickHopper(delta, dt); return; }

            bool nearby = Mathf.Abs(delta.y) < (IsBoss ? 2.5f : 1.1f) && Mathf.Abs(delta.x) < (IsBoss ? 9f : 5.5f) && !Physics2D.Linecast(body.position, combat.transform.position, 1 << 0);
            if (lunging)
            {
                lungeTime -= dt;
                EmitEcho(.04f);
                bool wall = (body.position.x <= minX && attackDirection < 0) || (body.position.x >= maxX && attackDirection > 0);
                if (Charger && !Physics2D.Raycast(body.position + Vector2.right * attackDirection * .65f, Vector2.down, 1.1f, EclipsePlayer.WalkableMask)) wall = true;
                body.linearVelocity = new Vector2(wall ? 0 : attackDirection * (Charger ? 10f : Enraged ? 8.4f : 6.4f), body.linearVelocity.y);
                if (Mathf.Abs(delta.x) < 1.45f && Mathf.Abs(delta.y) < 1.25f && !Physics2D.Linecast(body.position, combat.transform.position, 1 << 0)) combat.Damage(attackDirection, this, IsBoss && Enraged ? 2 : 1);
                if (lungeTime <= 0 || wall) { lunging = false; recovery = Enraged ? .34f : .54f; body.linearVelocity = new Vector2(0, body.linearVelocity.y); }
                return;
            }
            if (attacking)
            {
                windup -= dt; body.linearVelocity = new Vector2(0, body.linearVelocity.y);
                if (windup <= 0)
                {
                    attacking = false; recovery = Enraged ? .36f : .52f;
                    if (Charger || IsBoss && pattern % 3 == 2)
                    {
                        lunging = true; lungeTime = Charger ? .42f : Enraged ? .43f : .34f;
                        SpawnStrikeArc(3, IsBoss ? 3.4f : 2.3f, 0f, .95f, .10f);
                        return;
                    }
                    SpawnStrikeArc(IsBoss ? 4 : 0, IsBoss ? 3.5f : 2.1f, 0f, IsBoss ? 1.15f : .75f, .12f);
                    if (IsBoss && Enraged && arena) arena.FireEnemyWave(body.position, attackDirection, AttackTint, 9.2f);
                    if (Mathf.Abs(delta.x) < (IsBoss ? 2.0f : 1.3f) && Mathf.Abs(delta.y) < (IsBoss ? 1.35f : .95f) && Mathf.Sign(delta.x) == attackDirection
                        && !Physics2D.Linecast(body.position, combat.transform.position, 1 << 0))
                        combat.Damage(attackDirection, this, IsBoss && Enraged ? 2 : 1);
                }
                return;
            }
            if (recovery > 0) { body.linearVelocity = new Vector2(0, body.linearVelocity.y); return; }
            if (nearby)
            {
                direction = delta.x >= 0 ? 1 : -1;
                if (IsBoss && pattern % 3 == 2 && Mathf.Abs(delta.x) < 5.5f) { BeginSlam(); return; }
                if (Mathf.Abs(delta.x) < (IsBoss ? 2.9f : Charger ? 3.6f : 1.25f))
                {
                    attacking = true; pattern++;
                    windup = IsBoss ? (Enraged ? .28f : .42f) : Charger ? .52f : Shielded ? .56f : MaxHealth > 7 ? .38f : .30f;
                    attackDirection = direction;
                    Telegraph(IsBoss ? 1.55f : 1.15f);
                    body.linearVelocity = new Vector2(0, body.linearVelocity.y); return;
                }
            }
            else
            {
                if (body.position.x <= minX) direction = 1;
                else if (body.position.x >= maxX) direction = -1;
            }
            float speed = nearby ? (IsBoss ? (Enraged ? 4.3f : 3.1f) : MaxHealth > 7 ? 3.2f : 2.5f) : 1.25f;
            if ((body.position.x < minX && direction < 0) || (body.position.x > maxX && direction > 0)) speed = 0;
            Vector2 edge = body.position + new Vector2(direction * (IsBoss ? .85f : .54f), 0);
            bool hasGround = Physics2D.Raycast(edge, Vector2.down, IsBoss ? 1.45f : 1.0f, EclipsePlayer.WalkableMask); if (!hasGround && Mathf.Abs(body.linearVelocity.y) < .15f) { if (!nearby) direction = -direction; speed = 0; }
            body.linearVelocity = new Vector2(direction * speed, body.linearVelocity.y);
        }

        void BeginSlam()
        {
            pattern++; slamX = Mathf.Clamp(combat.transform.position.x, minX + .8f, maxX - .8f);
            var ground = Physics2D.Raycast(new Vector2(slamX, body.position.y + 1f), Vector2.down, 5f, EclipsePlayer.WalkableMask);
            if (!ground) { recovery = .6f; return; }
            target = ground.point; slam = 1; slamTime = IsFinalBoss ? .52f : .60f; marker.enabled = true; marker.transform.position = target + Vector2.up * .07f;
            Telegraph(1.65f);
            body.linearVelocity = new Vector2(0, body.linearVelocity.y);
        }

        void TickSlam(float dt)
        {
            slamTime -= dt; marker.transform.position = target + Vector2.up * .07f;
            if (slam == 1)
            {
                body.linearVelocity = new Vector2(0, body.linearVelocity.y);
                if (slamTime <= 0) { slam = 2; slamTime = .45f; body.linearVelocity = new Vector2(Mathf.Clamp((slamX - body.position.x) / .45f, -10f, 10f), 12.5f); }
            }
            else if (slam == 2)
            {
                EmitEcho(.045f);
                body.linearVelocity = new Vector2(Mathf.Clamp((slamX - body.position.x) / Mathf.Max(.08f, slamTime), -10f, 10f), body.linearVelocity.y);
                if (slamTime <= 0) { slam = 3; slamTime = 1f; body.linearVelocity = new Vector2(0, -16f); }
            }
            else
            {
                EmitEcho(.035f);
                var ground = Physics2D.Raycast(body.position, Vector2.down, .88f, EclipsePlayer.WalkableMask);
                if (ground) { arena.WardenImpact(new Vector2(body.position.x, ground.point.y), IsFinalBoss); combat.Impact(.9f); body.linearVelocity = Vector2.zero; slamTime = 0; }
                if (slamTime <= 0) { slam = 0; marker.enabled = false; recovery = Enraged ? .60f : .95f; }
            }
        }

        void TickFlight(Vector2 delta, float dt)
        {
            if (attacking)
            {
                windup -= dt; body.linearVelocity = Vector2.zero;
                if (windup <= 0) { attacking = false; lunging = true; lungeTime = .5f; target = combat.transform.position; attackDirection = direction; SpawnStrikeArc(3, 1.8f, Mathf.Atan2(target.y - body.position.y, target.x - body.position.x) * Mathf.Rad2Deg, .25f, 0f); }
                return;
            }
            if (lunging)
            {
                lungeTime -= dt; EmitEcho(.045f); Vector2 v = (target - body.position).normalized * 7.2f;
                if (delta.magnitude < .85f && !Physics2D.Linecast(body.position, combat.transform.position, 1 << 0)) combat.Damage(attackDirection, this);
                if (lungeTime <= 0 || Vector2.Distance(body.position, target) < .3f || Physics2D.Raycast(body.position, v.normalized, .55f, 1 << 0)) { lunging = false; recovery = .85f; v = Vector2.zero; }
                body.linearVelocity = v; return;
            }
            bool visible = delta.magnitude < 6f && !Physics2D.Linecast(body.position, combat.transform.position, 1 << 0);
            if (visible) direction = delta.x >= 0 ? 1 : -1;
            if (visible && recovery <= 0 && delta.magnitude < 4f) { attacking = true; windup = .45f; Telegraph(1.05f); return; }
            Vector2 hover = new Vector2(visible ? Mathf.Clamp(combat.transform.position.x, minX, maxX) : home.x, home.y + Mathf.Sin(Time.time * 2f) * .22f);
            Vector2 velocity = Vector2.ClampMagnitude((hover - body.position) * 2f, 2.8f);
            if (velocity.sqrMagnitude > .001f && Physics2D.Raycast(body.position, velocity.normalized, .55f, 1 << 0)) velocity = Vector2.zero;
            body.linearVelocity = velocity;
        }

        void TickCaster(Vector2 delta, float dt)
        {
            body.linearVelocity = new Vector2(0, body.linearVelocity.y);
            if (attacking) { windup -= dt; if (windup <= 0) { attacking = false; strikeFlash = .22f; recovery = 1.55f; if (arena) arena.EnemyCastRing(body.position, AttackTint, 1.8f, .25f); arena.FireEnemyOrb(body.position, target - body.position); } return; }
            if (recovery > 0 || delta.magnitude > 7f || Physics2D.Linecast(body.position, combat.transform.position, 1 << 0)) return;
            direction = delta.x >= 0 ? 1 : -1; target = combat.transform.position; attacking = true; windup = .65f; Telegraph(1.15f);
            if (arena) arena.EnemyCastRing(body.position, AttackTint, 1.7f, .42f);
        }

        void TickHopper(Vector2 delta, float dt)
        {
            if (hopping)
            {
                hopTime -= dt; EmitEcho(.055f);
                if (!Physics2D.Linecast(body.position, combat.transform.position, 1 << 0) && delta.magnitude < .90f) combat.Damage(attackDirection, this);
                bool landed = hopTime < .45f && body.linearVelocity.y <= 0 && Physics2D.Raycast(body.position, Vector2.down, .50f, EclipsePlayer.WalkableMask);
                if (landed || hopTime <= 0) { hopping = false; recovery = 1.1f; body.linearVelocity = new Vector2(0, body.linearVelocity.y); }
                return;
            }
            if (attacking)
            {
                windup -= dt;
                if (windup <= 0)
                {
                    attacking = false; hopping = true; hopTime = .9f;
                    float x = Mathf.Clamp(target.x, minX, maxX);
                    body.linearVelocity = new Vector2(Mathf.Clamp((x - body.position.x) / .65f, -5f, 5f), 9.8f);
                }
                return;
            }
            body.linearVelocity = new Vector2(0, body.linearVelocity.y);
            if (recovery > 0 || delta.magnitude > 4.5f || Physics2D.Linecast(body.position, combat.transform.position, 1 << 0)) return;
            if (!Physics2D.Raycast(body.position, Vector2.down, .60f, EclipsePlayer.WalkableMask)) return;
            direction = delta.x >= 0 ? 1 : -1; attackDirection = direction; target = combat.transform.position;
            attacking = true; windup = .5f; Telegraph(1.05f);
        }

        void LateUpdate()
        {
            if (!visual) return;
            float dt = Time.deltaTime;
            // Unified dramatic death dissolve for ALL enemy types
            if (!Alive)
            {
                if (groundShadow) groundShadow.enabled = false;
                if (!IsBoss)
                {
                    deathClock += dt;
                    float fade = Mathf.Clamp01(1f - deathClock / .34f);
                    visual.color = new Color(1f, .28f, .40f, fade);
                    visual.transform.localRotation = Quaternion.Euler(0, 0, -direction * deathClock * 95f);
                    float shrink = baseScale * (.75f + .35f * fade);
                    visual.transform.localScale = new Vector3(shrink, shrink * (.6f + .4f * fade), 1f);
                }
                return;
            }

            float t = Time.time;
            bool isWindup = attacking || slam == 1 || (NewCreature && phase == 1)
                || (CustomArchetype && phase == 1)
                || (IsFinalBoss && (phase == 10 || phase == 20 || phase == 30 || phase == 32));
            bool isStriking = lunging || hopping || slam >= 2 || strikeFlash > 0f
                || (NewCreature && (phase == 2 && (variant == 8 || variant == 11 || variant == 12 || variant == 14 || variant == 15) || (phase == 3 && (variant == 9 || variant == 17))))
                || (CustomArchetype && phase == 2)
                || (IsFinalBoss && phase == 11);
            bool moving = body && body.linearVelocity.sqrMagnitude > .14f;

            // Procedural 2D kinematic animation (breathing, windup recoil, strike lean-forward, squash & stretch!)
            float targetLean = 0f, targetSquash = 0f;
            if (Staggered) { targetLean = Mathf.Sin(t * 24f) * 10f; targetSquash = .14f; }
            else if (flash > 0f) { targetLean = direction * 16f; targetSquash = .16f; }
            else if (isWindup) { targetLean = direction * 15f; targetSquash = .18f; }
            else if (isStriking) { targetLean = -direction * 20f; targetSquash = -.16f; }
            else if (moving) { targetLean = -direction * 6f; targetSquash = Mathf.Sin(t * 14f) * .06f; }
            else { targetSquash = Mathf.Sin(t * 3.4f + home.x) * .045f; }

            visualLean = Mathf.Lerp(visualLean, targetLean, Mathf.Clamp01(dt * 18f));
            visualSquash = Mathf.Lerp(visualSquash, targetSquash, Mathf.Clamp01(dt * 16f));

            float sx = baseScale * (1f + visualSquash * .75f);
            float sy = baseScale * (1f - visualSquash * .85f);
            visual.transform.localScale = new Vector3(sx, sy, 1f);
            visual.flipX = direction < 0;

            if (groundShadow)
            {
                var hit = !concealed ? Physics2D.Raycast(transform.position, Vector2.down, 4.5f, EclipsePlayer.WalkableMask) : default;
                if (hit)
                {
                    float dist = Mathf.Max(0f, transform.position.y - (creatureBox ? creatureBox.size.y * .5f : .4f) - hit.point.y);
                    float f = Mathf.Clamp01(1f - dist / 3.6f);
                    groundShadow.enabled = f > .05f;
                    groundShadow.transform.position = new Vector3(transform.position.x, hit.point.y + .02f, 0f);
                    float sw = (IsBoss ? 2.15f : creatureBox ? Mathf.Max(.95f, creatureBox.size.x * 1.15f) : 1.0f) * (.85f + .18f * f);
                    groundShadow.transform.localScale = new Vector3(sw, sw * .44f, 1f);
                    groundShadow.color = new Color(1f, 1f, 1f, f * .82f);
                }
                else groundShadow.enabled = false;
            }

            // Wall spider (15 phase 1) latches vertically; all others use smooth kinematic lean
            if (variant == 15 && phase == 1)
                visual.transform.localRotation = Quaternion.Euler(0, 0, -direction * 90f);
            else
                visual.transform.localRotation = Quaternion.Euler(0, 0, visualLean);

            // Sprite selection per category
            if (NewCreature)
            {
                bool attackPose = isWindup || isStriking || (variant == 16 && phase == 2);
                int pose = flash > 0 ? 2 : attackPose ? 3 : (moving || Spectral || variant == 15 && phase == 1) ? 1 + Mathf.FloorToInt(clock * (variant == 12 ? 10f : 6f)) % 2 : 0;
                visual.sprite = creatureArt.Frame(variant, pose) ?? combat.EnemyIdle;
                visual.color = flash > 0 ? new Color(1, .48f, .55f) : isWindup ? new Color(1, .76f, .68f) : isStriking ? new Color(1, .88f, .88f) : Color.white;
                if (variant == 17 && phase == 1) visual.color = new Color(1, 1, 1, Mathf.Max(.22f, phaseTime / .55f));
                if (variant == 16 && phase == 2) visual.color = Color.Lerp(Color.white, new Color(.55f, .96f, 1f), .5f + .5f * Mathf.Sin(t * 16f));
                return;
            }
            if (EclipseEnemyArt.HasCustomArt(variant) && customArt)
            {
                int pose = (isStriking || isWindup || recovery > .52f) ? 3 : moving ? 1 + Mathf.FloorToInt(t * 7f) % 2 : 0;
                visual.sprite = customArt.Frame(variant, pose) ?? combat.EnemyIdle;
                if (accessory && Shielded) accessory.enabled = Alive && !attacking && stun <= 0;
                if (slamIcon) { slamIcon.enabled = Alive && slam != 0; slamIcon.transform.position = target + Vector2.up * .48f; }
                if (poiseBar) { float p = StaggerProgress; poiseBar.transform.localScale = new Vector3(2.65f * p, .065f, 1); poiseBar.transform.localPosition = new Vector3(-1.325f + 1.325f * p, 2.05f, 0); }
                visual.color = Staggered ? new Color(.66f, .70f, .88f)
                    : flash > 0 ? new Color(1f, .52f, .62f)
                    : isWindup ? new Color(1f, .82f, .88f)
                    : Enraged ? Color.Lerp(Color.white, IsFinalBoss ? new Color(1f, .62f, .95f) : new Color(1f, .55f, .60f), .45f + .35f * Mathf.Sin(t * 9f))
                    : Color.white;
                return;
            }

            // Classic enemies & Eclipse Warden
            if (accessory && Shielded)
            {
                accessory.enabled = Alive && !attacking && stun <= 0;
                accessory.transform.localPosition = new Vector3(direction * .53f, 0, 0);
                accessory.transform.localRotation = Quaternion.Euler(0, 0, -direction * 12);
            }
            visual.sprite = Flying ? arena.CrowFrame(Mathf.FloorToInt(t * 12f) % 6) : (isWindup || isStriking || recovery > .52f) ? combat.EnemyAttack : combat.EnemyIdle;
            if (slamIcon) { slamIcon.enabled = Alive && slam != 0; slamIcon.transform.position = target + Vector2.up * .48f; }
            if (poiseBar) { float p = StaggerProgress; poiseBar.transform.localScale = new Vector3(2.65f * p, .065f, 1); poiseBar.transform.localPosition = new Vector3(-1.325f + 1.325f * p, 2.05f, 0); }
            visual.color = Staggered ? new Color(.68f, .72f, .85f) : slam != 0 ? new Color(1, .35f, .40f) : flash > 0 ? new Color(1, .48f, .6f) : attacking ? new Color(1, .76f, .76f) : lunging ? new Color(1, .38f, .46f) : Enraged ? new Color(.95f, .58f, .65f) : IsBoss ? new Color(.72f, .86f, 1) : Flying ? new Color(1, .47f, .57f) : Caster ? new Color(.67f, .55f, 1) : Charger ? new Color(1, .55f, .27f) : Shielded ? new Color(.62f, .75f, .85f) : Hopper ? new Color(.48f, .95f, .71f) : Color.white;
        }

        public bool DiscoverIcon(Camera camera, out WorldIcon icon)
        {
            icon = WorldIcon.Warning;
            if (!Alive) return false;
            if (EclipseFieldNotes.Observe(icon, slamIcon, camera)) return true;
            if (!accessory) return false;
            icon = Shielded ? WorldIcon.Shield : Charger ? WorldIcon.Charger : Hopper ? WorldIcon.Hopper : WorldIcon.Caster;
            return EclipseFieldNotes.Observe(icon, accessory, camera);
        }

        public Color HitTint => IsFinalBoss ? new Color(.80f, .28f, 1f) : IsBoss ? Color.red : CustomArchetype ? AttackTint : Shielded ? Color.cyan : Caster ? new Color(.8f, .35f, 1) : Hopper ? Color.green : Charger ? new Color(1, .5f, .1f) : Flying ? Color.magenta : Color.white;
        public float SparkLength => Shielded || IsBoss || variant == 19 ? .28f : Flying ? .08f : .16f;

        void Drown()
        {
            if (deathPlayed) return;
            deathPlayed = true;
            Health = 0;
            if (hpFillBar) hpFillBar.enabled = false;
            else for (int i = 0; i < bars.Length; i++) if (bars[i]) bars[i].enabled = false;
            if (arena)
            {
                arena.WaterSplash(body.position);
                if (!IsBoss) arena.RecordDefeat(spawnId);
            }
            PrototypeRoom.SpawnPopup((Vector2)transform.position + Vector2.up * .75f, "DROWNED!", new Color(.55f, .95f, 1f));
            body.simulated = false;
            if (creatureBox) creatureBox.enabled = false;
            Mirage(false);
            if (visual) visual.enabled = false;
            foreach (var r in GetComponentsInChildren<SpriteRenderer>()) r.enabled = false;
            Destroy(gameObject, .36f);
        }

        public bool Hit(float away, int damage = 1, int staggerBonus = 0)
        {
            if (!Targetable) return false;
            if (IsFinalBoss && !PrototypeRoom.CreativeMode && arena && arena.RemainingNonBossGuards > 0)
            {
                flash = .12f;
                arena.ArmorImpact((Vector2)transform.position - Vector2.right * away * .45f, away);
                combat.EnemyHitSound();
                combat.DungeonNotice("ECLIPSE WARD / DEFEAT " + arena.RemainingNonBossGuards + " REMAINING SPIRE GUARDIAN(S) FIRST");
                return false;
            }
            if (variant == 11 && phase == 0 && damage == 1 && Mathf.Sign(away) == -direction)
            { BeginPhase(1, .55f); Telegraph(1.25f); combat.DungeonNotice("SENTINEL / Dodge the counter"); return false; }
            if (variant == 16 && phase != 2 && damage == 1)
            { flash = .12f; Cue(); combat.DungeonNotice("CRYSTAL / Strike the open core or use heavy attack"); return false; }
            if ((Shielded || IsBoss) && arena) arena.ArmorImpact((Vector2)transform.position - Vector2.right * away * .38f, away);
            if (Shielded && !attacking && stun <= 0 && damage == 1 && Mathf.Sign(away) == -direction)
            { flash = .12f; combat.EnemyHitSound(); combat.DungeonNotice("SHIELD / Heavy attack or strike from behind"); return false; }

            bool wasEnraged = Enraged;
            int totalDamage = damage + (combat ? combat.BonusDamage : 0);
            Health = Mathf.Max(0, Health - totalDamage);
            if (hpFillBar)
            {
                float ratio = Mathf.Clamp01((float)Health / Mathf.Max(1, MaxHealth));
                float w = hpBarWidth * ratio;
                hpFillBar.enabled = Health > 0;
                hpFillBar.transform.localScale = new Vector3(w, hpFillBar.transform.localScale.y, 1f);
                hpFillBar.transform.localPosition = new Vector3((w - hpBarWidth) * .5f, hpFillBar.transform.localPosition.y, 0f);
            }
            else
            {
                for (int i = 0; i < bars.Length; i++) bars[i].enabled = i < Health;
            }
            PrototypeRoom.SpawnPopup((Vector2)transform.position + Vector2.up * (IsBoss ? 1.45f : .78f), totalDamage >= 3 ? "-" + totalDamage + "!" : "-" + totalDamage, totalDamage >= 3 ? new Color(1f, .82f, .32f) : new Color(1f, .92f, .94f));
            combat.Impact(totalDamage > 1 ? .9f : .45f);
            string bossLabel = IsFinalBoss ? "THE SPIRE SOVEREIGN" : "THE WARDEN";
            if (IsBoss && !wasEnraged && Enraged && Alive)
            {
                combat.DungeonNotice(bossLabel + " AWAKENS / PHASE II");
                if (arena) arena.EnemyCastRing(body.position, AttackTint, 4.4f, .42f);
            }
            if (NewCreature) Cue(); else combat.EnemyHitSound();

            if (Health == 0)
            {
                if (!deathPlayed)
                {
                    deathPlayed = true;
                    if (arena) arena.EnemyDeathBurst(transform.position, AttackTint, IsBoss);
                    if (variant == 20 && arena) arena.FireEnemySpread(transform.position, Vector2.up, 4, 270f, AttackTint, 4.2f); // Cinder Wisp death embers!
                }
                if (arena && !IsBoss) arena.RecordDefeat(spawnId);
                body.simulated = false;
                creatureBox.enabled = false;
                if (IsBoss)
                {
                    combat.DungeonNotice(bossLabel + " DEFEATED");
                    visual.enabled = false;
                    foreach (var renderer in GetComponentsInChildren<SpriteRenderer>()) renderer.enabled = false;
                }
                else
                {
                    Mirage(false);
                    foreach (var renderer in GetComponentsInChildren<SpriteRenderer>()) if (renderer != visual) renderer.enabled = false;
                    Destroy(gameObject, .36f);
                }
                return true;
            }

            if (IsBoss)
            {
                flash = .15f;
                float poiseThreshold = IsFinalBoss ? 18f : 14f;
                if (!Staggered)
                {
                    poise += totalDamage + staggerBonus; poiseDelay = 2.4f;
                    if (poise >= poiseThreshold)
                    {
                        poise = 0; stagger = 1.85f; attacking = lunging = false; slam = 0; phase = 0;
                        if (marker) marker.enabled = false;
                        recovery = .42f; body.linearVelocity = new Vector2(0, body.linearVelocity.y);
                        combat.DungeonNotice(bossLabel + " STAGGERED");
                        PrototypeRoom.SpawnPopup((Vector2)transform.position + Vector2.up * 1.95f, "STAGGERED!", new Color(1f, .90f, .36f));
                    }
                }
                return true;
            }

            flash = .14f;
            bool committed = attacking || lunging || hopping
                || (CustomArchetype && (phase == 1 || phase == 2))
                || (NewCreature && phase >= 1);
            bool heavyInterrupt = damage >= 2 || staggerBonus >= 2;
            if (!heavyInterrupt)
            {
                poise += 1f; poiseDelay = 1.6f;
                // Prevent mindless light-attack stunlock: committed foes finish their swings!
                if (committed || poise < 3f || armorCooldown > 0f)
                {
                    if (!committed) body.linearVelocity = new Vector2(away * 1.8f, body.linearVelocity.y);
                    return true;
                }
                poise = 0f; armorCooldown = 1.6f;
            }

            if (NewCreature) { if (variant == 10) Mirage(false); if (variant == 15) body.gravityScale = 3; if (variant != 16) BeginPhase(0, .38f); else if (phase != 2) BeginPhase(0, .38f); }
            else if (CustomArchetype && phase != 2) BeginPhase(0, .30f);
            attacking = lunging = hopping = false; windup = 0; recovery = .24f; stun = heavyInterrupt ? .22f : .14f;
            body.linearVelocity = new Vector2(away * (heavyInterrupt ? 6.2f : 3.2f), heavyInterrupt ? 3.0f : 1.4f);
            return true;
        }
    }
}
