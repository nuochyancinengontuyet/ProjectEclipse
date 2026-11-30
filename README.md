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
