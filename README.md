# ProjectEclipse

Original 2D psychological Metroidvania, built in Unity 6.6 (6000.6.11f1), URP 2D.

## v0.2 — Gothic character prototype

1. In GitHub Desktop, Fetch origin and Pull origin.
2. Open the project in Unity and wait for scripts to compile.
3. Select **Eclipse > Open Movement Prototype** in the top menu.
4. Press Play and focus the Game tab.

| Key | Action |
| --- | --- |
| A/D or arrows | Move |
| Space | Jump |
| Shift | Dash (one per airborne period) |
| R | Reset position |

The original SampleScene is untouched. The menu creates a separate prototype scene locally. The room is built at Play time. v0.2 introduces Noa, an original illustrated gothic prototype with procedural idle, run, air and dash poses, hair/cape motion, dash echoes and a layered parallax sky. These are draft visuals, not finished frame-by-frame animation. Movement remains unchanged.

## Next
Refine art and animation, menu UI, combat and interconnected rooms.

## Movement and input
- Base movement: A/D (arrows), Space (jump/double jump/wall jump), Shift (dash).
- Open the first black chest to unlock sprint (hold C) and ledge grab (move toward a ledge, Space or W to climb, S to drop).
- Enter Ruined Shrine to unlock slide (Left Ctrl). Defeat the Warden to unlock grapple (G, face a visible gold anchor).
- Existing saves restore unlocks from chest/boss progress and furthest room. The new skills are optional for the original routes.
- Gamepad: left stick moves/aims; south jump, east dash, west attack, north heavy, left shoulder sprint, right shoulder skill, left trigger slide, right trigger grapple, D-pad left/right cycle equipment, D-pad up lantern, D-pad down bind, right stick press interact, select lantern, start pause, left stick press respawn.
- Settings > Controls: select a keyboard or gamepad binding, press the new input, or reset defaults. D-pad and south/east navigate the menu. Keyboard 1–5 remain quick equipment shortcuts.

### Playable heroines
- Begin Journey opens the selection screen for **Noa** and **Lily**. Existing saves default to Noa; Continue restores the selected heroine. Pause > Switch heroine changes the active heroine without resetting room, inventory, health or energy.
- Lily has a dedicated illustration, locomotion/interactions atlas and weapon-specific combo sheets for sword, throwing star, axe, bow and scythe. Illustrations are also visible in Fleeting Memories.
- **T** (or hold LB and press RB on a controller) activates the character skill independently of the weapon skill (L). Both cost 30% Eclipse energy and can be remapped in Controls.
- **Noa / Crimson Eclipse:** 4 damage in a 4-unit radius, 12-second cooldown. **Lily / Solar Bloom:** 2 damage in a 3-unit radius and a golden ward that blocks the next hit within 4 seconds, 15-second cooldown. Terrain blocks both area attacks. The cooldown is shared when switching heroines, preventing immediate skill chaining.
- Test in Unity: begin as Lily, move/jump/dash, collect and equip each weapon, try each normal/heavy/skill sequence and aiming, charge and release bow, bind, use T after collecting 30 energy, take a hit with the ward active, switch to Noa, save and Continue. Check Memories and remapping.

### Enemy roster expansion
Ten original creatures now appear on the existing expedition terraces in rooms 1–4 without increasing the normal encounter count. The seven previous normal variants and the Warden are retained.
- Room 1: Hollow Marionette (rhythmic rush), Abyss Worm (marked burrow emergence), Crimson Moth (elliptical flight and dive).
- Room 2: Mirror Spirit (visual decoys and a locked shot), Iron Sentinel (frontal light-hit guard and counter), Bell Keeper (up to two reinforcements per lifetime).
- Room 3: Shadow Stalker (fast pursuit within its territory), Ruin Spider (wall latch and pounce).
- Room 4: Crystal Guardian (exposed core after casting; heavy hits penetrate), Eclipse Phantom (fade, relocate, materialize before striking).

The creature art uses two original illustrated 4 × 5 sprite atlases (40 poses total), with stable pivots and separate idle, locomotion and attack frames, plus ten synthesized audio motifs. Hit reactions and death fading are state-driven. Hidden enemies are excluded from all player attack targeting but remain alive for guard objectives. The Bell Keeper has a finite summon budget and checks terrain and nearby colliders before spawning.

Playtest checklist: encounter each type, verify its warning and recovery, strike from point blank with every weapon, check the worm warning at its destination, check that a hidden phantom cannot absorb a projectile, interrupt the spider during its climb, and verify that the keeper cannot exceed two successful summons.

Movement collision hardening: full player collider sweeps now guard normal motion, dash, slide, grapple and ledge traversal; the old ceiling-corner teleport has been removed. Continuous collision detection stays enabled. Runtime playtest required for narrow shafts, ceilings, bridges and moving platforms.
