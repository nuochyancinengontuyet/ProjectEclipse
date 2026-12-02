using System.Collections.Generic;
using UnityEngine;

namespace Eclipse
{
    // Hand-inked 4-pose gothic sprites (0=Idle, 1=Move, 2=Windup/Telegraph, 3=Strike)
    // for the Spire Sovereign Final Boss (18) and the 4 new enemy archetypes (19..22).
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

        public static bool HasCustomArt(int variant) => variant >= 18 && variant <= 22;

        readonly Dictionary<int, Sprite[]> cache = new Dictionary<int, Sprite[]>();
        readonly List<Texture2D> textures = new List<Texture2D>();
        Sprite glintSprite, shadowSprite;
        Texture2D glintTex, shadowTex;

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
                    // Razor-sharp 4-point manga eye/blade telegraph glint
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

        public Sprite Frame(int variant, int pose)
        {
            if (!HasCustomArt(variant)) return null;
            if (!cache.TryGetValue(variant, out var set))
            {
                set = new Sprite[4];
                for (int p = 0; p < 4; p++)
                    set[p] = BuildPose(variant, p);
                cache[variant] = set;
            }
            return set[Mathf.Clamp(pose, 0, 3)];
        }

        Sprite BuildPose(int variant, int pose)
        {
            const int n = 128;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
            var px = new Color[n * n];
            Color ink = new Color(.03f, .012f, .04f, 1f);
            Color obsidian = new Color(.11f, .07f, .16f, 1f);
            Color slate = new Color(.28f, .24f, .36f, 1f);
            Color silver = new Color(.84f, .86f, .92f, 1f);
            Color crimson = new Color(.95f, .16f, .30f, 1f);
            Color violet = new Color(.70f, .22f, .98f, 1f);
            Color gold = new Color(1f, .84f, .36f, 1f);

            bool floating = variant == 20 || (variant == 21 && pose == 3);
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
            {
                float u = (x + .5f) / n * 2f - 1f;
                float v = (y + .5f) / n; // 0 = ground, 1 = top
                Color c = Color.clear;

                if (variant == 18) // THE SPIRE SOVEREIGN (Crowned Eclipse Monarch Boss)
                {
                    float sway = pose == 1 ? .04f : pose == 2 ? -.10f : pose == 3 ? .14f : 0f;
                    float cu = u - sway;
                    // Eclipse halo crown behind head
                    float hr = Mathf.Sqrt(cu * cu + (v - .76f) * (v - .76f) * 1.1f);
                    if (Mathf.Abs(hr - .25f) < .032f && v > .62f) c = Color.Lerp(violet, gold, .42f);
                    // Tall gothic ragged mantle/cloak
                    float cloakW = Mathf.Lerp(.42f, .16f, Mathf.Clamp01((v - .04f) / .70f));
                    float hem = .05f + Mathf.Abs(Mathf.Sin(cu * 22f)) * .05f;
                    if (v >= hem && v < .74f && Mathf.Abs(cu) < cloakW)
                    {
                        bool edge = Mathf.Abs(cu) > cloakW - .038f || v < hem + .028f;
                        c = edge ? ink : (cu > .04f ? Color.Lerp(obsidian, new Color(.28f, .10f, .38f), .55f) : obsidian);
                        if (!edge && Mathf.Abs(cu) < .055f && v > .22f && v < .64f) c = crimson;
                    }
                    // Crowned horned mask & burning eyes
                    float headR = Mathf.Sqrt(cu * cu * 1.3f + (v - .76f) * (v - .76f) * 2.1f);
                    bool crownSpikes = v > .82f && v < .96f && Mathf.Abs(cu) < .24f && Mathf.Abs(Mathf.Repeat((cu + .24f) * 6.5f, 1f) - .5f) < (1f - (v - .82f) / .14f) * .35f;
                    if (headR < .16f || crownSpikes)
                    {
                        c = (headR > .13f && !crownSpikes) ? ink : crownSpikes ? gold : slate;
                        if (Mathf.Abs(v - .75f) < .024f && (Mathf.Abs(cu - .05f) < .035f || Mathf.Abs(cu + .05f) < .025f)) c = crimson;
                    }
                    // Great Eclipse Scythe blade (drawn back on pose 2, sweeping wide on pose 3)
                    Vector2 p0 = pose == 2 ? new Vector2(-.45f, .62f) : pose == 3 ? new Vector2(-.15f, .38f) : new Vector2(-.28f, .24f);
                    Vector2 p1 = pose == 2 ? new Vector2(-.12f, .92f) : pose == 3 ? new Vector2(.92f, .52f) : new Vector2(.56f, .80f);
                    float dShaft = DistSeg(new Vector2(u, v), p0, p1);
                    if (dShaft < .026f) c = dShaft > .016f ? ink : silver;
                    Vector2 tip = p1;
                    Vector2 arcTip = pose == 3 ? new Vector2(.68f, .18f) : pose == 2 ? new Vector2(-.58f, .86f) : new Vector2(.82f, .54f);
                    float dBlade = DistSeg(new Vector2(u, v), tip, arcTip);
                    if (dBlade < .055f) c = dBlade > .036f ? ink : Color.Lerp(crimson, Color.white, .35f);
                }
                else if (variant == 19) // BLOOD LANCER (Horned Spear Knight)
                {
                    float lean = pose == 1 ? .06f : pose == 2 ? -.12f : pose == 3 ? .18f : 0f;
                    float cu = u - lean;
                    // Flowing crimson scarf trailing behind
                    float scarfY = .62f + Mathf.Sin((u + .4f) * 9f + pose * 1.4f) * .05f;
                    if (u < cu - .08f && u > cu - .58f && Mathf.Abs(v - scarfY) < .055f)
                        c = Mathf.Abs(v - scarfY) > .036f ? ink : crimson;
                    // Armored torso & greaves
                    float bodyW = v < .30f ? .18f : Mathf.Lerp(.20f, .24f, (v - .30f) / .38f);
                    if (v > .04f && v < .68f && Mathf.Abs(cu) < bodyW)
                    {
                        bool legGap = v < .28f && Mathf.Abs(cu) < .04f;
                        if (!legGap)
                        {
                            bool edge = Mathf.Abs(cu) > bodyW - .035f;
                            c = edge ? ink : (cu > 0 ? slate : obsidian);
                        }
                    }
                    // Horned gothic helm + glowing crimson visor
                    if (v >= .66f && v < .86f && Mathf.Abs(cu) < .16f)
                    {
                        bool edge = Mathf.Abs(cu) > .13f || v > .83f;
                        c = edge ? ink : silver * .78f;
                        if (Mathf.Abs(v - .74f) < .024f && cu > 0f && cu < .11f) c = crimson;
                    }
                    // Tall twin horns
                    if (v >= .82f && v < .96f && Mathf.Abs(Mathf.Abs(cu) - (.09f + (v - .82f) * .45f)) < .032f) c = ink;
                    // Long gleaming Blood Lance (coiled back in pose 2, extended far right in pose 3)
                    float lx0 = pose == 2 ? -.72f : pose == 3 ? -.10f : -.45f;
                    float lx1 = pose == 2 ? .42f : pose == 3 ? .98f : .72f;
                    float ly = pose == 2 ? .38f : pose == 3 ? .46f : .44f;
                    if (u >= lx0 && u <= lx1 && Mathf.Abs(v - ly) < (u > lx1 - .24f ? .065f * ((lx1 - u) / .24f) + .012f : .022f))
                    {
                        bool tipZone = u > lx1 - .24f;
                        c = Mathf.Abs(v - ly) > (tipZone ? .042f : .014f) ? ink : tipZone ? Color.Lerp(crimson, Color.white, .4f) : silver;
                    }
                }
                else if (variant == 20) // CINDER WISP (Floating Ghost Censer-Skull)
                {
                    float bob = pose == 1 ? .04f : pose == 2 ? .08f : 0f;
                    float cv = v - .46f - bob;
                    // Licking gothic ghost flames above
                    float flameW = Mathf.Clamp01(1f - (cv - .08f) / .42f) * (pose >= 2 ? .40f : .28f);
                    float wave = Mathf.Sin((cv * 18f) + pose * 2f) * .06f;
                    if (cv > .05f && cv < .46f && Mathf.Abs(u - wave) < flameW)
                    {
                        float d = Mathf.Abs(u - wave) / Mathf.Max(.01f, flameW);
                        c = Color.Lerp(pose == 3 ? gold : crimson, violet, d);
                        if (d > .82f) c = ink;
                    }
                    // Wrought-iron censer skull cage
                    float r = Mathf.Sqrt(u * u + cv * cv);
                    float rad = pose == 2 ? .28f : .25f;
                    if (r < rad)
                    {
                        if (r > rad - .038f) c = ink;
                        else c = Color.Lerp(obsidian, slate, Mathf.Clamp01((u + .2f) * 2f));
                        // Glowing eye sockets
                        if (Mathf.Abs(cv + .01f) < .042f && (Mathf.Abs(u - .09f) < .042f || Mathf.Abs(u + .05f) < .036f))
                            c = pose >= 2 ? gold : crimson;
                    }
                    // Orbiting rune shards
                    for (int s = 0; s < 2; s++)
                    {
                        float ang = pose * 1.1f + s * Mathf.PI;
                        Vector2 sp = new Vector2(Mathf.Cos(ang) * .42f, Mathf.Sin(ang) * .22f);
                        if (Vector2.Distance(new Vector2(u, cv), sp) < .06f) c = s == 0 ? crimson : violet;
                    }
                }
                else if (variant == 21) // BRIAR CRAWLER (Spiked Carapace Beetle / Rolling Thorn Wheel)
                {
                    if (pose == 3) // Curled spinning spiked wheel (centered for smooth rotation!)
                    {
                        float cv = v - .50f;
                        float r = Mathf.Sqrt(u * u + cv * cv);
                        float ang = Mathf.Atan2(cv, u);
                        float spikes = .30f + Mathf.Pow(Mathf.Abs(Mathf.Sin(ang * 4f)), 2f) * .18f;
                        if (r < spikes)
                        {
                            if (r > spikes - .040f) c = ink;
                            else if (r > .28f) c = crimson;
                            else c = Color.Lerp(obsidian, slate, Mathf.Clamp01(r / .28f));
                        }
                    }
                    else
                    {
                        float crouch = pose == 2 ? .80f : 1f;
                        float cv = (v - .08f) / crouch;
                        float arch = Mathf.Sqrt((u * 1.1f) * (u * 1.1f) + (cv * 2.2f) * (cv * 2.2f));
                        // Dorsal jagged crimson spikes along shell
                        float thornH = .38f + Mathf.Max(0f, Mathf.Sin((u + .45f) * 14f)) * .16f;
                        bool spikeBand = cv > .20f && cv < thornH && Mathf.Abs(u) < .46f;
                        if (spikeBand && arch > .42f && arch < .68f) c = arch > .62f ? ink : crimson;
                        if (cv >= 0f && arch < .50f)
                        {
                            c = arch > .43f ? ink : (cv > .18f ? slate : obsidian);
                            if (u > .18f && u < .30f && Mathf.Abs(cv - .16f) < .04f) c = crimson;
                        }
                        // Scuttling iron legs
                        if (v < .14f && Mathf.Abs(u) < .44f && Mathf.Abs(Mathf.Repeat(u * 6f + pose * .3f, 1f) - .5f) < .16f) c = ink;
                    }
                }
                else if (variant == 22) // MOONLIGHT DUELIST (Acrobatic Hooded Gothic Fencer)
                {
                    float lean = pose == 1 ? .08f : pose == 2 ? -.16f : pose == 3 ? .22f : 0f;
                    float cu = u - lean;
                    // Flowing split cloak behind
                    if (v > .12f && v < .66f && u < cu && u > cu - .48f * (1.1f - v))
                        c = (u < cu - .42f * (1.1f - v)) ? ink : obsidian;
                    // Slender fencer body & pale silver mask
                    float bodyW = v < .34f ? .13f : .15f;
                    if (v > .04f && v < .68f && Mathf.Abs(cu) < bodyW)
                    {
                        bool edge = Mathf.Abs(cu) > bodyW - .03f;
                        c = edge ? ink : (cu > 0 ? Color.Lerp(obsidian, silver, .30f) : obsidian);
                    }
                    // Hooded pale-silver mask + glowing eye
                    float headR = Mathf.Sqrt(cu * cu * 1.3f + (v - .76f) * (v - .76f) * 1.9f);
                    if (headR < .145f)
                    {
                        c = headR > .115f ? ink : (cu > -.02f ? silver : obsidian);
                        if (cu > .03f && cu < .09f && Mathf.Abs(v - .76f) < .022f) c = crimson;
                    }
                    // Fine silver-crimson rapier (coiled low in pose 2, lunging wide in pose 3)
                    Vector2 r0 = pose == 2 ? new Vector2(-.25f, .44f) : pose == 3 ? new Vector2(.18f, .48f) : new Vector2(.08f, .46f);
                    Vector2 r1 = pose == 2 ? new Vector2(-.72f, .64f) : pose == 3 ? new Vector2(.96f, .52f) : new Vector2(.76f, .66f);
                    float dr = DistSeg(new Vector2(u, v), r0, r1);
                    if (dr < .022f) c = dr > .013f ? ink : Color.Lerp(silver, crimson, pose == 3 ? .45f : .15f);
                }

                px[y * n + x] = c;
            }

            tex.SetPixels(px); tex.Apply();
            tex.filterMode = FilterMode.Bilinear; tex.wrapMode = TextureWrapMode.Clamp;
            textures.Add(tex);
            return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(.5f, floating ? .5f : .04f), n, 0, SpriteMeshType.FullRect);
        }

        static float DistSeg(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 d = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, d) / Mathf.Max(.0001f, d.sqrMagnitude));
            return Vector2.Distance(p, a + d * t);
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
