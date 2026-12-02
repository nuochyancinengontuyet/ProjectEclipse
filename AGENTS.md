# ProjectEclipse — Project Rules & Learned Preferences

## 1. Gameplay Direction (Hollow Knight: Silksong)
- Target fast, responsive, acrobatic 2D Metroidvania gameplay inspired by *Hollow Knight: Silksong*.
- **Movement:** Snappy horizontal acceleration/deceleration, Swift Step (Dash -> hold Dash to Sprint), Hornet-style Diagonal Down-Air Dive + Pogo (works on enemies, thorns, hostile projectiles, and hanging Pogo Bells).
- **Attack Lunge (User Preference):** Keep the forward step/lunge (`BeginStrike`) on melee combos (Knife 4-hit combo including 3.4f thrust on hit 4, Axe, Scythe) — do NOT remove it.
- **Jump Rule (User Preference):** Do **NOT** add variable jump height / jump-cut damping when releasing Jump early. Because Double Jump already exists, every jump must have a consistent, predictable height.
- **Enemy Persistence (User Preference):** Defeated enemies must **stay dead permanently** (`Eclipse.ClearedEnemies`) and must NOT respawn when re-entering rooms.
- **Camera Comfort:** Keep a wide, comfortable viewport (`orthographicSize >= 6.8f`) with horizontal/vertical deadzones, smooth damping, and restrained screen shake to avoid motion sickness.

## 2. Map & Environment Art Direction
- Keep the existing character concepts (**Noa** and **Lily**).
- Avoid generic/noisy AI-looking textures, flat 90-degree square blocks, or solid black vertical bars over the background.
- Maintain a **brooding Blood Moon Forest ("Rừng Huyết Nguyệt")** mood: hand-inked 2D indie silhouettes, sculpted platforms with organic edges, rolling **crimson mist (`sương đỏ`) + black ground fog (`sương đen`)**, and biome-harmonized prop tinting (`BiomePropTint`) so statues/columns/props never look out-of-place.
- Place doorway arches **only at actual room exits**, never as decorative filler on platforms.

## 3. Character Key-Art Direction (Pending Redraw — Preview First!)
- **Always show newly generated character artwork to the user for approval before replacing files in `Assets/Eclipse/Resources/Eclipse/`.**
- **Required Art Style:** High-contrast stylized Japanese indie manga / psychological-gothic pop art in the style of ***The NOexistenceN of you AND me* (Lilith)**:
  - Crisp, bold black graphic ink linework with expressive anime proportions and an eerie psychological-gothic vibe.
  - **Hard-edged cel shadows** (NO soft watercolor shading, NO glossy generic AI anime lighting, NO realistic western Castlevania-style faces).
  - Ultra-limited 3–4 color palette: **deep ink black, white / cool slate-grey, and vivid glowing crimson-red** accents (eyes, ribbons, shattered geometric background motifs).
- **Pending Artwork Tasks (when image generation quota is available):**
  - Redraw **Noa** key-art (`MenuPoster.bytes`), **Lily** key-art (`LilyArtwork.bytes`), and a combined 16:9 Main Menu poster in this exact *NOexistenceN* high-contrast manga style, and send previews to the user first.
  - Optionally generate a dedicated bespoke `CreatureAtlas3.bytes` (1024×1280, matching `CreatureAtlas1`/`2` rose-and-mask style) for `The Spire Sovereign`, `Blood Lancer`, `Cinder Wisp`, `Briar Crawler`, and `Moonlight Duelist` (currently using crisp palette-remapped 4-pose art from `CreatureAtlas1`/`2` so zero placeholder/blocky art exists).

## 4. Weapon & Skill VFX Direction (User-Approved Style)
- Use the **10-frame grow-and-chase angular ribbon slash style** (frames 0–4 extend tail → tip, frames 5–9 tail chases tip and snaps cleanly out), inspired by `Eclipse-Slash-FX.zip` (`01-Cut`, `02-Backhand`, `03-Return`, `04-Pierce`) but **sharper and more angular** (`EvalAngularCurve`, diamond-kite needle tips, crisp manga facet notches).
- Keep the **4 distinct Sword (`Knife`) combo shapes**: Hit 1 = diagonal cut, Hit 2 = low U-curve horizontal backhand, Hit 3 = high arch horizontal return, Hit 4 = straight piercing thrust.
- Preserve each weapon's **signature primary color** (Sword = crimson red, Axe = fiery orange, Scythe = neon violet, Bow = cyan, Star = rose pink) with a **crisp white-cream center core** and dual-contour layered blade body.
- **No blurry outer glow halo** around weapon slashes, and **no giant filled white bloom orbs** (`pickupGlow` discs) on swings or skills. Keep URP Bloom restrained (`threshold >= 1.25f`, `intensity <= 0.22f`) so blade edges stay razor-sharp.

## 5. Menu Effects & Visuals (Strict User Rule — DO NOT MODIFY)
- **Never alter, simplify, or refactor the menu hover/focus/transition visual effects** in `EclipseMenu.cs` (sliced RGB glyphs, settling corner tiles, held focus tile motion, ribbon distortion, fading RGB afterimages, etc.). The user invested significant effort crafting these effects and wants them preserved intact.
- When adding new menu options (e.g., Settings toggles), plug cleanly into the existing menu option layout without touching any animation/rendering effect code.


