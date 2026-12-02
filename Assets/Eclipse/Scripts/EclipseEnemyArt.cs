using System.Collections.Generic;
using UnityEngine;

namespace Eclipse
{
    // Provides crisp 4-pose hand-illustrated gothic artwork (sourced & palette-remapped from
    // CreatureAtlas1/2 so ZERO enemies ever appear as geometric blocks or placeholders),
    // plus shared manga telegraph glint and ground contact shadow sprites.
    public sealed class EclipseEnemyArt : MonoBehaviour
    {
        public static readonly string[] CustomNames =
        {
            "The Spire Sovereign",
            "Blood Lancer",
            "Cinder Wisp",
            "Briar Crawler",
            "Moonlight Duelist"
        };

        public static bool HasCustomArt(int variant) =>
            variant == 2 || variant == 4 || variant == 6 || (variant >= 18 && variant <= 22);

        const int Cell = 256;
        readonly Dictionary<int, Sprite[]> cache = new Dictionary<int, Sprite[]>();
        readonly List<Texture2D> textures = new List<Texture2D>();
        readonly Texture2D[] sourceAtlases = new Texture2D[2];
        Sprite glintSprite, shadowSprite;
        Texture2D glintTex, shadowTex;

        public Sprite GlintSprite
        {
            get
            {
                if (glintSprite) return glintSprite;
                const int n = 64;
                glintTex = new Texture2D(n, n, TextureFormat.RGBA32, false);
                var px = new Color[n * n];
                for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
                {
                    float u = (x + .5f) / n * 2f - 1f, v = (y + .5f) / n * 2f - 1f;
                    float horiz = Mathf.Exp(-Mathf.Abs(v) * 18f) * Mathf.Clamp01(1f - Mathf.Abs(u));
                    float vert = Mathf.Exp(-Mathf.Abs(u) * 18f) * Mathf.Clamp01(1f - Mathf.Abs(v));
                    float core = Mathf.Exp(-(u * u + v * v) * 28f);
                    float a = Mathf.Clamp01(Mathf.Max(horiz, vert) * 1.15f + core);
                    px[y * n + x] = new Color(1f, 1f, 1f, a);
                }
                glintTex.SetPixels(px); glintTex.Apply();
                glintTex.filterMode = FilterMode.Bilinear; glintTex.wrapMode = TextureWrapMode.Clamp;
                glintSprite = Sprite.Create(glintTex, new Rect(0, 0, n, n), new Vector2(.5f, .5f), n);
                return glintSprite;
            }
        }

        public Sprite ShadowSprite
        {
            get
            {
                if (shadowSprite) return shadowSprite;
                shadowTex = new Texture2D(64, 32, TextureFormat.RGBA32, false);
                var px = new Color[64 * 32];
                for (int y = 0; y < 32; y++) for (int x = 0; x < 64; x++)
                {
                    float u = (x + .5f) / 64f * 2f - 1f, v = (y + .5f) / 32f * 2f - 1f;
                    float r = Mathf.Sqrt(u * u + v * v);
                    px[y * 64 + x] = new Color(.02f, .008f, .03f, Mathf.Pow(Mathf.Clamp01(1f - r), 1.8f) * .56f);
                }
                shadowTex.SetPixels(px); shadowTex.Apply();
                shadowTex.filterMode = FilterMode.Bilinear; shadowTex.wrapMode = TextureWrapMode.Clamp;
                shadowSprite = Sprite.Create(shadowTex, new Rect(0, 0, 64, 32), new Vector2(.5f, .5f), 64f);
                return shadowSprite;
            }
        }

        Texture2D LoadAtlas(int sheetIndex)
        {
            if (sourceAtlases[sheetIndex]) return sourceAtlases[sheetIndex];
            var asset = Resources.Load<TextAsset>("Eclipse/CreatureAtlas" + (sheetIndex + 1));
            if (!asset) return null;
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            if (!ImageConversion.LoadImage(tex, asset.bytes, false) || tex.width != 1024 || tex.height != 1280)
            {
                Destroy(tex);
                return null;
            }
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;
            sourceAtlases[sheetIndex] = tex;
            textures.Add(tex);
            return tex;
        }

        public Sprite Frame(int variant, int pose)
        {
            if (!HasCustomArt(variant)) return null;
            if (!cache.TryGetValue(variant, out var set))
            {
                set = BuildRemappedRow(variant);
                cache[variant] = set;
            }
            if (set == null || set.Length == 0) return null;
            return set[Mathf.Clamp(pose, 0, set.Length - 1)];
        }

        Sprite[] BuildRemappedRow(int variant)
        {
            // Map each variant to a matching hand-illustrated 4-pose row from CreatureAtlas1/2
            // (sheet 0 = CreatureAtlas1, sheet 1 = CreatureAtlas2; row 0 = top .. 4 = bottom)
            int sheet, row;
            bool floating = false;
            Color accentColor, armorTint;
            float contrast = 1.0f;

            switch (variant)
            {
                case 2: // The Eclipse Warden (Boss) — Armored Crystal Golem-Knight in volcanic crimson
                    sheet = 1; row = 3;
                    accentColor = new Color(1.00f, .16f, .24f);
                    armorTint = new Color(.78f, .76f, .86f);
                    contrast = 1.08f;
                    break;
                case 4: // Void Acolyte — Hooded Bell-Cultist in midnight void violet
                    sheet = 1; row = 0;
                    accentColor = new Color(.68f, .26f, 1.00f);
                    armorTint = new Color(.84f, .80f, .96f);
                    break;
                case 6: // Shielded Guard — Armored Shield Knight in weathered cyan-steel
                    sheet = 0; row = 3;
                    accentColor = new Color(.22f, .78f, .96f);
                    armorTint = new Color(.84f, .92f, .98f);
                    break;
                case 18: // The Spire Sovereign (Final Boss) — Crescent-Crowned Eclipse Monarch in royal amethyst & gold
                    sheet = 1; row = 4;
                    accentColor = new Color(.82f, .22f, 1.00f);
                    armorTint = new Color(1.02f, .94f, .82f); // Warm gilded bone crescent crown
                    contrast = 1.12f;
                    break;
                case 19: // Blood Lancer — Armored Knight in blackened iron & vivid blood-scarlet
                    sheet = 0; row = 3;
                    accentColor = new Color(1.00f, .08f, .18f);
                    armorTint = new Color(.72f, .66f, .72f);
                    contrast = 1.10f;
                    break;
                case 20: // Cinder Wisp — Floating Masked Relic in blazing molten amber & ember-gold
                    sheet = 0; row = 2; floating = true;
                    accentColor = new Color(1.00f, .48f, .12f);
                    armorTint = new Color(1.04f, .92f, .78f);
                    contrast = 1.08f;
                    break;
                case 21: // Briar Crawler — Armored Rose-Thorn Arachnid in obsidian iron & crimson thorns
                    sheet = 1; row = 2;
                    accentColor = new Color(1.00f, .14f, .34f);
                    armorTint = new Color(.74f, .68f, .76f);
                    contrast = 1.10f;
                    break;
                default: // 22: Moonlight Duelist — Porcelain-Masked Gothic Duelist in pale lunar silver & sapphire
                    sheet = 0; row = 0;
                    accentColor = new Color(.36f, .66f, 1.00f);
                    armorTint = new Color(.94f, .97f, 1.05f);
                    break;
            }

            var src = LoadAtlas(sheet);
            if (!src) return null;

            int srcY = (4 - row) * Cell;
            var rowTex = new Texture2D(Cell * 4, Cell, TextureFormat.RGBA32, false);
            var px = src.GetPixels(0, srcY, Cell * 4, Cell);
            for (int i = 0; i < px.Length; i++)
            {
                Color c = px[i];
                if (c.a < .04f) { px[i] = Color.clear; continue; }

                // Selective hue remap: preserve crisp pitch-black ink outlines & ivory bone masks,
                // while shifting crimson fabric/roses/crystals cleanly into each variant's signature palette!
                float redness = c.r - Mathf.Max(c.g, c.b);
                float lum = c.r * .30f + c.g * .59f + c.b * .11f;
                if (redness > .07f)
                {
                    float strength = Mathf.Clamp01(redness / .32f);
                    Color remapped = accentColor * Mathf.Lerp(.42f, 1.25f, lum);
                    c.r = Mathf.Lerp(c.r, remapped.r, strength * .86f);
                    c.g = Mathf.Lerp(c.g, remapped.g, strength * .86f);
                    c.b = Mathf.Lerp(c.b, remapped.b, strength * .86f);
                }
                else if (lum > .10f)
                {
                    // Gently tint neutral armor/fabric without washing out pale bone masks or ink outlines
                    float neutralMask = Mathf.Clamp01((lum - .10f) / .45f) * (1f - Mathf.Clamp01((lum - .72f) / .28f) * .6f);
                    c.r *= Mathf.Lerp(1f, armorTint.r, neutralMask);
                    c.g *= Mathf.Lerp(1f, armorTint.g, neutralMask);
                    c.b *= Mathf.Lerp(1f, armorTint.b, neutralMask);
                }

                if (contrast != 1f)
                {
                    c.r = Mathf.Clamp01((c.r - .5f) * contrast + .5f);
                    c.g = Mathf.Clamp01((c.g - .5f) * contrast + .5f);
                    c.b = Mathf.Clamp01((c.b - .5f) * contrast + .5f);
                }
                px[i] = c;
            }
            rowTex.SetPixels(px);
            rowTex.Apply();
            rowTex.filterMode = FilterMode.Bilinear;
            rowTex.wrapMode = TextureWrapMode.Clamp;
            textures.Add(rowTex);

            Vector2 pivot = new Vector2(.5f, floating ? .5f : 12f / 256f);
            var set = new Sprite[4];
            for (int i = 0; i < 4; i++)
                set[i] = Sprite.Create(rowTex, new Rect(i * Cell, 0, Cell, Cell), pivot, Cell, 0, SpriteMeshType.FullRect);
            return set;
        }

        void OnDestroy()
        {
            foreach (var arr in cache.Values)
                if (arr != null) foreach (var s in arr) if (s) Destroy(s);
            cache.Clear();
            foreach (var t in textures) if (t) Destroy(t);
            textures.Clear();
            if (glintSprite) Destroy(glintSprite);
            if (glintTex) Destroy(glintTex);
            if (shadowSprite) Destroy(shadowSprite);
            if (shadowTex) Destroy(shadowTex);
        }
    }
}
