using UnityEngine;
using System.Collections.Generic;

namespace Eclipse
{
    [DefaultExecutionOrder(110)]
    public sealed class EclipseIllustratedLevel : MonoBehaviour
    {
        public static Rect ActiveBounds { get; private set; } = new Rect(-26f, -7f, 62f, 24f);
        public static float LeftBound => ActiveBounds.xMin;
        public static float RightBound => ActiveBounds.xMax;
        public static float BottomBound => ActiveBounds.yMin;
        public static float TopBound => ActiveBounds.yMax;

        public RoomData CurrentRoom { get; private set; }

        sealed class ChestView
        {
            public int id;
            public Vector2 position;
            public bool opened, claimed, needsLight, discovered;
            public float reveal, starAge;
            public SpriteRenderer box, reward;
        }

        sealed class PogoBellView
        {
            public Vector2 position;
            public SpriteRenderer sr, halo;
            public float swing;
        }

        sealed class BreakableView
        {
            public Vector2 position;
            public BreakableKind kind;
            public SpriteRenderer sr, halo;
            public bool broken;
        }

        readonly List<ChestView> chests = new List<ChestView>();
        readonly List<PogoBellView> pogoBells = new List<PogoBellView>();
        readonly List<BreakableView> breakables = new List<BreakableView>();
        readonly List<SpriteRenderer> grappleMarkers = new List<SpriteRenderer>();
        readonly List<SpriteRenderer> driftingDust = new List<SpriteRenderer>();
        readonly List<Vector2> dustOrigins = new List<Vector2>();
        readonly List<SpriteRenderer> fogLayers = new List<SpriteRenderer>();
        readonly List<Vector2> fogOrigins = new List<Vector2>();
        readonly List<SpriteRenderer> swayingProps = new List<SpriteRenderer>();
        readonly List<Sprite> ownedSprites = new List<Sprite>();
        readonly List<Texture2D> ownedTextures = new List<Texture2D>();

        SpriteRenderer shrineBeacon, memoryMarker;
        GameObject crackedWall;
        EclipseWorldIcons worldIcons;
        Camera view;
        Transform focus, darkness, edgeShade, skyLayer, farLayer, midLayer, foreLayer;
        Sprite stoneSprite, topCrustSprite, slabShadeSprite, glowSprite;
        Sprite platformLedgeSprite, groundCapSprite, cliffEdgeSprite, grassTuftSprite;
        Sprite propLampSprite, propBenchSprite, propBellSprite, propUrnSprite;
        Sprite ruinDoorSprite, ruinColumnSprite, ruinTotemSprite, ruinWaystoneSprite;
        Sprite chestClosed, chestOpen, starSprite;
        float skyAspect = 16f / 9f;
        Material material;
        bool lanternActive;
        float lanternBlend;

        public static int ChestStars(int id) => id == 0 ? 1 : id % 3 == 0 ? 2 : 1;
        public static int ChestEnergy(int id) => id == 0 ? 0 : id % 3 == 0 ? 35 : 20;

        public void SetGrappleAvailable(bool available)
        {
            foreach (var marker in grappleMarkers) if (marker) marker.enabled = available;
        }

        public void LightCheckpoint()
        {
            if (shrineBeacon) shrineBeacon.color = new Color(.65f, 1f, .86f);
        }

        public void RemoveCrackedWall()
        {
            if (crackedWall) crackedWall.SetActive(false);
        }

        public bool DiscoverIcon(Camera camera, out WorldIcon icon)
        {
            icon = WorldIcon.Grapple;
            foreach (var marker in grappleMarkers)
                if (EclipseFieldNotes.Observe(icon, marker, camera)) return true;
            icon = WorldIcon.Checkpoint;
            if (EclipseFieldNotes.Observe(icon, shrineBeacon, camera)) return true;
            icon = WorldIcon.Memory;
            return EclipseFieldNotes.Observe(icon, memoryMarker, camera);
        }

        public void Build(Camera camera, Material shared, int room = 1)
        {
            view = camera;
            material = shared;
            CurrentRoom = EclipseWorldMap.Get(room);
            ActiveBounds = CurrentRoom.Bounds;
            worldIcons = gameObject.AddComponent<EclipseWorldIcons>();

            BuildTextures(CurrentRoom.Palette);
            BuildBackdropAndParallax(CurrentRoom);
            BuildGeometry(CurrentRoom);
            BuildPropsAndAtmosphere(CurrentRoom);
            BuildBoundsWalls(CurrentRoom.Bounds);

            if (CurrentRoom.Biome == BiomeKind.CrimsonHollows)
                gameObject.AddComponent<EclipseCrowFlock>().Build(camera, material);

            // Soft, breathable atmospheric lighting — never claustrophobic.
            var spot = MakeMask(256, (u, v) =>
            {
                float r = Mathf.Sqrt(u * u + v * v);
                float a = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((r - .48f) / .52f));
                return new Color(.018f, .012f, .028f, a * .22f);
            });
            darkness = Draw("Ambient shadow", spot, Vector2.zero, new Vector2(24, 18), 25).transform;

            var frame = MakeMask(256, (u, v) =>
            {
                float vertical = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((Mathf.Abs(v) - .88f) / .12f));
                float side = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((Mathf.Abs(u) - .92f) / .08f));
                float alpha = (1f - (1f - vertical) * (1f - side)) * .30f;
                return new Color(.015f, .01f, .025f, alpha);
            });
            edgeShade = Draw("Subtle vignette", frame, Vector2.zero, Vector2.one, 26).transform;
        }

        void BuildTextures(BiomePalette pal)
        {
            // Dark gothic stone blocks with subtle beveled edges and recessed mortar.
            stoneSprite = MakeMask(256, (u, v) =>
            {
                float x = (u + 1f) * .5f, y = (v + 1f) * .5f;
                float row = Mathf.Floor(y * 4f);
                float brick = Mathf.Repeat(x * 5f + (row % 2f) * .5f, 1f);
                float mortarX = Mathf.Min(brick, 1f - brick);
                float mortarY = Mathf.Min(Mathf.Repeat(y * 4f, 1f), 1f - Mathf.Repeat(y * 4f, 1f));
                float mortar = Mathf.Min(mortarX, mortarY);
                float grain = Mathf.PerlinNoise(x * 16f + 2.3f, y * 16f + 4.1f) * .65f
                            + Mathf.PerlinNoise(x * 38f, y * 38f) * .35f;
                Color c = Color.Lerp(pal.StoneBase * .72f, pal.StoneBase * 1.32f, grain);
                if (mortar < .042f) c *= Mathf.Lerp(.38f, 1f, mortar / .042f);
                else if (Mathf.Repeat(y * 4f, 1f) > .87f) c = Color.Lerp(c, pal.StoneRim, .22f);
                c.a = 1f;
                return c;
            });
            stoneSprite.texture.wrapMode = TextureWrapMode.Repeat;

            // Organic sculpted stone + biome moss/foliage overhang for platform tops.
            topCrustSprite = MakeMask(256, (u, v) =>
            {
                float x = (u + 1f) * .5f, y = (v + 1f) * .5f;
                float overhang = Mathf.PerlinNoise(x * 12f, 1.9f) * .34f + Mathf.Sin(x * 18.85f) * .07f;
                float topEdge = .95f - Mathf.PerlinNoise(x * 24f, 6.2f) * .08f;
                float botEdge = .14f + overhang;
                if (y > topEdge || y < botEdge) return Color.clear;
                float t = (y - botEdge) / Mathf.Max(.05f, topEdge - botEdge);
                float softTop = Mathf.Clamp01((topEdge - y) / .08f);
                float softBot = Mathf.Clamp01((y - botEdge) / .14f);
                Color baseRim = Color.Lerp(pal.StoneRim, pal.MossAccent, Mathf.SmoothStep(.30f, .92f, t));
                if (t > .78f) baseRim = Color.Lerp(baseRim, Color.white, .16f);
                baseRim.a = softTop * softBot;
                return baseRim;
            });
            topCrustSprite.texture.wrapMode = TextureWrapMode.Repeat;

            // Vertical shadow gradient so deep platforms melt into gothic darkness.
            slabShadeSprite = MakeMask(64, (u, v) =>
            {
                float y = (v + 1f) * .5f;
                float shade = Mathf.Pow(1f - y, 1.4f) * .76f;
                return new Color(.012f, .008f, .02f, shade);
            });

            // Soft radial glow for lanterns, shrines, and ambient light.
            glowSprite = MakeMask(128, (u, v) =>
            {
                float r = Mathf.Sqrt(u * u + v * v);
                float a = Mathf.Pow(Mathf.Clamp01(1f - r), 2.1f);
                return new Color(1f, 1f, 1f, a);
            });

            // Organic weathered vertical cliff edge overlay (breaks sharp 90-degree ground corners)
            cliffEdgeSprite = MakeMask(64, (u, v) =>
            {
                float x = (u + 1f) * .5f, y = (v + 1f) * .5f;
                float jag = .45f + Mathf.PerlinNoise(y * 9f, 3.7f) * .42f + Mathf.Sin(y * 19f) * .08f;
                if (x > jag) return Color.clear;
                float shade = Mathf.Lerp(.55f, 1f, x / Mathf.Max(.05f, jag));
                Color c = pal.StoneBase * shade * Mathf.Lerp(.35f, 1f, Mathf.Pow(y, .65f));
                c.a = Mathf.Clamp01((jag - x) / .08f);
                return c;
            });

            // Delicate overhanging grass/fern/rose tufts along ground tops
            grassTuftSprite = MakeMask(96, (u, v) =>
            {
                float y = (v + 1f) * .5f;
                if (y < .04f) return Color.clear;
                float blades = 0f;
                for (int b = -2; b <= 2; b++)
                {
                    float bx = b * .24f + y * y * (b * .16f);
                    float h = .62f + (2 - Mathf.Abs(b)) * .16f;
                    if (y < h)
                    {
                        float w = (1f - y / h) * .085f;
                        float d = Mathf.Abs(u - bx);
                        if (d < w) blades = Mathf.Max(blades, Mathf.Clamp01((w - d) / .025f));
                    }
                }
                if (blades <= .01f) return Color.clear;
                Color c = Color.Lerp(pal.StoneBase * 1.1f, pal.MossAccent, .35f + y * .65f);
                c.a = blades * .92f;
                return c;
            });

            // Load hand-painted Gothic Platform Ledge & Ground Cap art
            var ledgeTex = LoadLayer("GothicPlatformLedge");
            if (ledgeTex)
            {
                platformLedgeSprite = Sprite.Create(ledgeTex, new Rect(0, 0, ledgeTex.width, ledgeTex.height), new Vector2(.5f, .96f), ledgeTex.width, 0, SpriteMeshType.FullRect);
                ownedSprites.Add(platformLedgeSprite);
            }
            var capTex = LoadLayer("GothicGroundCap");
            if (capTex)
            {
                capTex.wrapMode = TextureWrapMode.Repeat;
                groundCapSprite = Sprite.Create(capTex, new Rect(0, 0, capTex.width, capTex.height), new Vector2(.5f, .88f), capTex.width, 0, SpriteMeshType.FullRect);
                ownedSprites.Add(groundCapSprite);
            }
            // Load hand-painted 2x2 Gothic Props Atlas (LampPost, Bench, PogoBell, SilkUrn)
            var propsTex = LoadLayer("GothicPropsAtlas");
            if (propsTex && propsTex.width == 1024 && propsTex.height == 1024)
            {
                propLampSprite = Sprite.Create(propsTex, new Rect(0, 512, 512, 512), new Vector2(.5f, 16f / 512f), 512, 0, SpriteMeshType.FullRect);
                propBenchSprite = Sprite.Create(propsTex, new Rect(512, 512, 512, 512), new Vector2(.5f, 16f / 512f), 512, 0, SpriteMeshType.FullRect);
                propBellSprite = Sprite.Create(propsTex, new Rect(0, 0, 512, 512), new Vector2(.5f, 496f / 512f), 512, 0, SpriteMeshType.FullRect);
                propUrnSprite = Sprite.Create(propsTex, new Rect(512, 0, 512, 512), new Vector2(.5f, 16f / 512f), 512, 0, SpriteMeshType.FullRect);
                ownedSprites.Add(propLampSprite);
                ownedSprites.Add(propBenchSprite);
                ownedSprites.Add(propBellSprite);
                ownedSprites.Add(propUrnSprite);
            }
            // Load hand-inked 2x2 Gothic Ruins & Doorway Atlas (Door, Column, Totem, Waystone)
            var ruinsTex = LoadLayer("GothicRuinsAtlas");
            if (ruinsTex && ruinsTex.width == 1024 && ruinsTex.height == 1024)
            {
                ruinDoorSprite = Sprite.Create(ruinsTex, new Rect(0, 512, 512, 512), new Vector2(.5f, 16f / 512f), 512, 0, SpriteMeshType.FullRect);
                ruinColumnSprite = Sprite.Create(ruinsTex, new Rect(512, 512, 512, 512), new Vector2(.5f, 16f / 512f), 512, 0, SpriteMeshType.FullRect);
                ruinTotemSprite = Sprite.Create(ruinsTex, new Rect(0, 0, 512, 512), new Vector2(.5f, 16f / 512f), 512, 0, SpriteMeshType.FullRect);
                ruinWaystoneSprite = Sprite.Create(ruinsTex, new Rect(512, 0, 512, 512), new Vector2(.5f, 16f / 512f), 512, 0, SpriteMeshType.FullRect);
                ownedSprites.Add(ruinDoorSprite);
                ownedSprites.Add(ruinColumnSprite);
                ownedSprites.Add(ruinTotemSprite);
                ownedSprites.Add(ruinWaystoneSprite);
            }
        }

        void BuildBackdropAndParallax(RoomData data)
        {
            var pal = data.Palette;
            var b = data.Bounds;

            // 1. Clean painterly twilight sky gradient (Hollow Knight / Silksong calm atmosphere)
            var skyGrad = MakeMask(256, (u, v) =>
            {
                float t = Mathf.Clamp01((v + 1f) * .5f);
                float horizonGlow = Mathf.Exp(-Mathf.Pow((t - .34f) * 2.5f, 2f));
                Color c = Color.Lerp(pal.SkyHorizon, pal.SkyTop, Mathf.SmoothStep(.10f, .92f, t));
                c = Color.Lerp(c, pal.LightTint, horizonGlow * .16f);
                c.a = 1f;
                return c;
            });
            Draw("Sky gradient", skyGrad, b.center, new Vector2(b.width + 44f, b.height + 34f), -42);

            farLayer = new GameObject("Far parallax layer").transform;
            farLayer.SetParent(transform, false);
            midLayer = new GameObject("Midground parallax layer").transform;
            midLayer.SetParent(transform, false);
            foreLayer = new GameObject("Foreground parallax layer").transform;
            foreLayer.SetParent(transform, false);

            // 2. Load our hand-inked 2D Blood Moon Dead Forest backdrop (tinted per biome for mood)
            var painting = LoadLayer("BloodMoonBackdrop");
            if (painting)
            {
                var bg = Sprite.Create(painting, new Rect(0, 0, painting.width, painting.height), new Vector2(.5f, .5f), painting.width, 0, SpriteMeshType.FullRect);
                ownedSprites.Add(bg);
                skyAspect = (float)painting.width / painting.height;
                var sr = Draw("Blood Moon 2D backdrop", bg, b.center, Vector2.one, -40);
                sr.color = data.Biome == BiomeKind.CrimsonHollows
                    ? new Color(.94f, .90f, .92f, 1f)
                    : Color.Lerp(Color.white, pal.SkyHorizon * 2.4f, .52f);
                skyLayer = sr.transform;
                UpdatePanorama();
                return;
            }

            // Fallback procedural moon if backdrop is missing
            if (data.Biome == BiomeKind.CrimsonHollows || data.Biome == BiomeKind.SilentSpire || data.Biome == BiomeKind.HavenVillage)
            {
                var moonSprite = MakeMask(256, (u, v) =>
                {
                    float r = Mathf.Sqrt(u * u + v * v);
                    float halo = Mathf.Pow(Mathf.Clamp01(1f - r), 2.2f) * .35f;
                    float disc = Mathf.Clamp01((.42f - r) / .025f);
                    float eclipseCut = Mathf.Clamp01((Mathf.Sqrt((u - .10f) * (u - .10f) + (v - .06f) * (v - .06f)) - .35f) / .03f);
                    float crescent = disc * eclipseCut;
                    float ring = Mathf.Clamp01(1f - Mathf.Abs(r - .42f) / .022f) * .55f;
                    Color moonCol = Color.Lerp(pal.LightTint, Color.white, .65f);
                    return new Color(moonCol.r, moonCol.g, moonCol.b, Mathf.Clamp01(halo + crescent * .92f + ring));
                });
                var moon = Draw("Eclipse moon", moonSprite, new Vector2(b.center.x + 4f, b.yMax - 6.5f), new Vector2(10.5f, 10.5f), -38);
                moon.transform.SetParent(farLayer, true);
            }

            // 3. Far Parallax Layer — clean, uncluttered biome silhouettes in soft atmospheric mist
            Color farCol = Color.Lerp(pal.SkyHorizon, pal.SkyTop, .52f);
            Sprite farSilhouette;
            if (data.Biome == BiomeKind.BellSanctum || data.Biome == BiomeKind.SilentSpire)
            {
                // Tall pointed gothic cathedral lancet arches
                farSilhouette = MakeMask(256, (u, v) =>
                {
                    float x = (u + 1f) * .5f, y = (v + 1f) * .5f;
                    float cell = Mathf.Repeat(x * 3f, 1f) - .5f;
                    float archTop = .62f - Mathf.Abs(cell) * .72f;
                    bool window = Mathf.Abs(cell) < .24f && y > .12f && y < archTop;
                    float fade = Mathf.SmoothStep(0f, .25f, y) * Mathf.SmoothStep(1f, .78f, y);
                    return new Color(farCol.r, farCol.g, farCol.b, (!window && y < .92f) ? .48f * fade : 0f);
                });
            }
            else if (data.Biome == BiomeKind.DrownedAqueduct)
            {
                // Wide clean semicircular stone aqueduct arches
                farSilhouette = MakeMask(256, (u, v) =>
                {
                    float x = (u + 1f) * .5f, y = (v + 1f) * .5f;
                    float cell = Mathf.Repeat(x * 2f, 1f) - .5f;
                    bool arch = y < .44f ? Mathf.Abs(cell) < .30f : Mathf.Sqrt(cell * cell + Mathf.Pow((y - .44f) * 1.35f, 2f)) < .30f;
                    float fade = Mathf.SmoothStep(0f, .22f, y);
                    return new Color(farCol.r, farCol.g, farCol.b, (!arch && y < .84f) ? .52f * fade : 0f);
                });
            }
            else
            {
                // Rolling misty gothic hills & distant cathedral spires / silhouettes
                farSilhouette = MakeMask(256, (u, v) =>
                {
                    float x = (u + 1f) * .5f, y = (v + 1f) * .5f;
                    float hill = .34f + Mathf.Sin(x * Mathf.PI * 2f) * .11f + Mathf.Sin(x * Mathf.PI * 4f + 1.2f) * .05f;
                    float spire1 = Mathf.Abs(x - .28f) < .035f ? .72f - Mathf.Abs(x - .28f) * 8.5f : 0f;
                    float spire2 = Mathf.Abs(x - .74f) < .028f ? .64f - Mathf.Abs(x - .74f) * 9.0f : 0f;
                    float skyline = Mathf.Max(hill, Mathf.Max(spire1, spire2));
                    float mask = Mathf.Clamp01((skyline - y) / .018f);
                    float bottomFade = Mathf.SmoothStep(0f, .18f, y);
                    return new Color(farCol.r, farCol.g, farCol.b, mask * .58f * bottomFade);
                });
            }
            farSilhouette.texture.wrapMode = TextureWrapMode.Repeat;
            var farSr = Draw("Far horizon silhouette", farSilhouette, new Vector2(b.center.x, b.yMin + b.height * .46f), new Vector2(26f, b.height * .85f), -32);
            farSr.drawMode = SpriteDrawMode.Tiled;
            farSr.size = new Vector2((b.width + 44f) / 26f, 1f);
            farSr.transform.SetParent(farLayer, true);

            // 4. Midground Parallax Layer — soft low gothic ruins ridge (never blocking foreground!)
            Color midCol = Color.Lerp(pal.StoneBase, pal.SkyHorizon, .38f);
            var midRidge = MakeMask(256, (u, v) =>
            {
                float x = (u + 1f) * .5f, y = (v + 1f) * .5f;
                float ridge = .26f + Mathf.Sin(x * Mathf.PI * 2f + 2.1f) * .08f + Mathf.Sin(x * Mathf.PI * 6f) * .03f;
                float ruinCell = Mathf.Repeat(x * 4f, 1f) - .5f;
                bool lowArch = y < .48f && Mathf.Abs(ruinCell) < .16f && Mathf.Abs(ruinCell) > .08f;
                float mask = Mathf.Clamp01((ridge - y) / .016f);
                if (lowArch) mask = Mathf.Max(mask, .72f * Mathf.SmoothStep(.50f, .24f, y));
                float bottomFade = Mathf.SmoothStep(0f, .20f, y);
                return new Color(midCol.r, midCol.g, midCol.b, mask * .55f * bottomFade);
            });
            midRidge.texture.wrapMode = TextureWrapMode.Repeat;
            var midSr = Draw("Midground misty ridge", midRidge, new Vector2(b.center.x, b.yMin + b.height * .32f), new Vector2(20f, b.height * .62f), -22);
            midSr.drawMode = SpriteDrawMode.Tiled;
            midSr.size = new Vector2((b.width + 44f) / 20f, 1f);
            midSr.transform.SetParent(midLayer, true);
        }

        Color BiomePropTint(BiomePalette pal, float brightness = 1f)
        {
            // Harmonize cool grey-slate sprites into each biome's gothic ambient light (e.g. Blood Moon crimson-obsidian).
            Color ambient = Color.Lerp(pal.StoneRim * 2.15f, pal.LightTint, .24f);
            ambient.r = Mathf.Clamp(ambient.r * brightness, .22f, .92f);
            ambient.g = Mathf.Clamp(ambient.g * brightness, .18f, .88f);
            ambient.b = Mathf.Clamp(ambient.b * brightness, .20f, .92f);
            ambient.a = 1f;
            return ambient;
        }

        void BuildGeometry(RoomData data)
        {
            var pal = data.Palette;

            // Solid platforms & walls
            if (data.Solids != null)
                foreach (var s in data.Solids)
                    BuildSlab(s);

            // Breakable fractured wall
            if (data.BreakableWall.HasValue)
            {
                var bw = data.BreakableWall.Value;
                var sr = Draw(bw.Label, stoneSprite, new Vector2(bw.X, bw.Y), new Vector2(bw.W, bw.H), -2);
                sr.color = Color.Lerp(pal.MossAccent, Color.white, .35f);
                sr.gameObject.layer = 0;
                sr.gameObject.AddComponent<BoxCollider2D>().size = Vector2.one;
                crackedWall = sr.gameObject;
            }

            // Moving platforms
            if (data.MovingPlatforms != null)
            {
                foreach (var mp in data.MovingPlatforms)
                {
                    float artW = mp.W + .45f;
                    var plat = Draw("Moving platform", platformLedgeSprite ? platformLedgeSprite : stoneSprite, new Vector2(mp.X, mp.Y + .15f), platformLedgeSprite ? new Vector2(artW, artW) : new Vector2(mp.W, mp.H), -3);
                    plat.color = Color.Lerp(Color.white, pal.MossAccent, .22f);
                    plat.gameObject.layer = 0;
                    var col = plat.gameObject.AddComponent<BoxCollider2D>();
                    if (platformLedgeSprite) { col.size = new Vector2(mp.W / artW, mp.H / artW); col.offset = new Vector2(0, -.05f); }
                    else col.size = Vector2.one;
                    plat.gameObject.AddComponent<EclipseMovingPlatform>().Setup(mp.Span, mp.Period);
                }
            }

            // Crumbling floors
            if (data.CrumblingFloors != null)
            {
                foreach (var cf in data.CrumblingFloors)
                {
                    float artW = cf.W + .40f;
                    var tread = Draw("Crumbling stone", platformLedgeSprite ? platformLedgeSprite : stoneSprite, new Vector2(cf.X, cf.Y + .15f), platformLedgeSprite ? new Vector2(artW, artW) : new Vector2(cf.W, cf.H), -3);
                    tread.color = Color.Lerp(Color.white, new Color(1f, .76f, .68f), .25f);
                    tread.gameObject.layer = 0;
                    var col = tread.gameObject.AddComponent<BoxCollider2D>();
                    if (platformLedgeSprite) { col.size = new Vector2(cf.W / artW, cf.H / artW); col.offset = new Vector2(0, -.05f); }
                    else col.size = Vector2.one;
                    tread.gameObject.AddComponent<EclipseCrumblingFloor>();
                }
            }

            // Water pools (translucent shimmer)
            if (data.Waters != null)
            {
                var waterTex = MakeMask(128, (u, v) =>
                {
                    float y = (v + 1f) * .5f;
                    float foam = Mathf.Clamp01((y - .86f) / .14f);
                    Color c = Color.Lerp(new Color(.04f, .24f, .32f, .52f), new Color(.55f, .96f, 1f, .75f), foam);
                    return c;
                });
                foreach (var w in data.Waters)
                    Draw("Shimmering water", waterTex, new Vector2(w.X, w.Y), new Vector2(w.W, w.H), 14);
            }

            // Sharp crimson thorn hazards (pogo-able!)
            if (data.Hazards != null && data.Hazards.Length > 0)
            {
                var spike = MakeMask(128, (u, v) =>
                {
                    float x = (u + 1f) * .5f, y = (v + 1f) * .5f;
                    float tooth = 1f - Mathf.Abs(Mathf.Repeat(x * 5f, 1f) * 2f - 1f);
                    return y < tooth ? Color.Lerp(new Color(.12f, .025f, .06f), new Color(.98f, .28f, .42f), y) : Color.clear;
                });
                spike.texture.wrapMode = TextureWrapMode.Repeat;
                foreach (var h in data.Hazards)
                {
                    var sr = Draw("Thorn hazard", spike, new Vector2(h.X, h.Y), new Vector2(1.4f, h.H), 5);
                    sr.drawMode = SpriteDrawMode.Tiled;
                    sr.size = new Vector2(h.W / 1.4f, 1f);
                }
            }

            // Grapple anchors
            if (data.Anchors != null)
            {
                var anchorSprite = worldIcons.Get(WorldIcon.Grapple);
                foreach (var a in data.Anchors)
                {
                    var marker = Draw("Grapple anchor", anchorSprite, a, new Vector2(.85f, .85f), 12);
                    marker.gameObject.AddComponent<EclipseAnchor>();
                    grappleMarkers.Add(marker);
                    marker.enabled = false;
                }
            }

            // Hanging Silksong-style Pogo Bells (ring & bounce when slashed!)
            if (data.PogoBells != null && data.PogoBells.Length > 0)
            {
                Sprite bellArt = propBellSprite;
                if (!bellArt)
                {
                    bellArt = MakeMask(96, (u, v) =>
                    {
                        float x = Mathf.Abs(u), y = (v + 1f) * .5f;
                        if (y > .72f) return x < .045f ? new Color(.55f, .50f, .58f, .85f) : Color.clear;
                        float t = Mathf.Clamp01((y - .16f) / .56f);
                        float width = Mathf.Lerp(.46f, .18f, Mathf.Pow(t, .7f));
                        if (y < .16f || x > width) return Color.clear;
                        return Color.Lerp(new Color(.52f, .24f, .28f), new Color(1f, .78f, .52f), 1f - t * .5f);
                    });
                }
                foreach (var bp in data.PogoBells)
                {
                    var halo = Draw("Pogo bell aura", glowSprite, bp + Vector2.down * .55f, new Vector2(2.2f, 2.2f), 10);
                    halo.color = new Color(1f, .68f, .46f, .26f);
                    var sr = Draw("Pogo bell", bellArt, bp + Vector2.up * .25f, new Vector2(1.45f, 1.45f), 11);
                    pogoBells.Add(new PogoBellView { position = bp + Vector2.down * .45f, sr = sr, halo = halo });
                }
            }

            // Interactive breakable Silk Urns & Crystal Nodes (+Eclipse Energy when smashed)
            if (data.Breakables != null && data.Breakables.Length > 0)
            {
                Sprite urnArt = propUrnSprite;
                if (!urnArt)
                {
                    urnArt = MakeMask(96, (u, v) =>
                    {
                        float x = Mathf.Abs(u), y = (v + 1f) * .5f;
                        float bodyW = Mathf.Sin(Mathf.Clamp01(y) * Mathf.PI) * .42f;
                        if (y < .06f || y > .92f || x > bodyW) return Color.clear;
                        return pal.StoneRim;
                    });
                }
                var nodeSprite = MakeMask(96, (u, v) =>
                {
                    float y = (v + 1f) * .5f;
                    if (y < .05f) return Color.clear;
                    bool s1 = Mathf.Abs(u) < (1f - y) * .30f && y < .95f;
                    bool s2 = Mathf.Abs(u + .26f - y * .22f) < (.75f - y) * .28f && y < .72f;
                    bool s3 = Mathf.Abs(u - .26f + y * .20f) < (.70f - y) * .26f && y < .68f;
                    if (!s1 && !s2 && !s3) return Color.clear;
                    Color c = Color.Lerp(pal.MossAccent, Color.white, .25f + y * .45f);
                    c.a = .92f;
                    return c;
                });
                foreach (var br in data.Breakables)
                {
                    bool isNode = br.Kind == BreakableKind.CrystalNode;
                    Vector2 basePos = new Vector2(br.X, br.Y);
                    Vector2 hitCenter = basePos + Vector2.up * .55f;
                    var halo = Draw("Breakable glow", glowSprite, hitCenter, new Vector2(1.7f, 1.7f), 2);
                    halo.color = new Color(pal.LightTint.r, pal.LightTint.g, pal.LightTint.b, isNode ? .32f : .20f);
                    var sr = Draw(isNode ? "Crystal node" : "Silk urn",
                        isNode ? nodeSprite : urnArt,
                        isNode ? hitCenter : basePos,
                        isNode ? new Vector2(.95f, .95f) : new Vector2(1.15f, 1.15f), 3);
                    if (!isNode) sr.color = BiomePropTint(pal, 1.15f);
                    breakables.Add(new BreakableView { position = hitCenter, kind = br.Kind, sr = sr, halo = halo });
                }
            }

            // Shrine / Bench beacon
            if (data.ShrinePos.HasValue)
            {
                Vector2 sp = data.ShrinePos.Value;
                var halo = Draw("Shrine aura", glowSprite, sp + Vector2.up * .85f, new Vector2(4.4f, 4.4f), -6);
                halo.color = new Color(pal.LightTint.r, pal.LightTint.g, pal.LightTint.b, .34f);
                shrineBeacon = Draw("Rest Shrine", worldIcons.Get(WorldIcon.Checkpoint), sp + Vector2.up * .75f, new Vector2(1.2f, 1.2f), 4);
                shrineBeacon.color = new Color(1f, .92f, .85f);
            }

            // Exit doorways / seamless arches using our clean hand-inked Hollow Knight archway
            if (data.Exits != null)
            {
                foreach (var ex in data.Exits)
                {
                    Vector2 basePos = new Vector2(ex.Position.x, ex.Position.y - 1.4f);
                    if (ruinDoorSprite)
                        Draw("Passage arch " + ex.Label, ruinDoorSprite, basePos, new Vector2(3.5f, 3.5f), -6).color = BiomePropTint(pal, .92f);
                    var portalGlow = Draw("Passage glow", glowSprite, ex.Position, new Vector2(2.6f, 3.4f), -7);
                    portalGlow.color = new Color(pal.LightTint.r, pal.LightTint.g, pal.LightTint.b, .24f);
                }
            }
        }

        void BuildSlab(BoxDef s)
        {
            Vector2 center = new Vector2(s.X, s.Y);
            float topY = s.Y + s.H * .5f;
            var pal = CurrentRoom.Palette;

            // Floating ledges use the hand-painted sculpted gothic stone ledge with craggy underside & roots!
            bool isFloatingLedge = s.TopCrust && s.H <= 1.5f && s.W >= 2.0f && platformLedgeSprite != null;
            if (isFloatingLedge)
            {
                float artW = s.W + .65f;
                var ledge = Draw(s.Label + " sculpted ledge", platformLedgeSprite, new Vector2(s.X, topY + .08f), new Vector2(artW, artW), -4);
                ledge.color = Color.Lerp(Color.white, pal.StoneRim, .20f);
            }
            else
            {
                var masonry = Draw(s.Label, stoneSprite, center, new Vector2(2.8f, 2.2f), -5);
                masonry.drawMode = SpriteDrawMode.Tiled;
                masonry.size = new Vector2(s.W / 2.8f, s.H / 2.2f);
                Draw(s.Label + " shade", slabShadeSprite, center, new Vector2(s.W, s.H), -4);

                // Weathered craggy cliff edges on left & right so ground blocks never look like rigid boxes
                if (cliffEdgeSprite && s.H > 1.5f)
                {
                    var leftEdge = Draw(s.Label + " cliff L", cliffEdgeSprite, new Vector2(s.X - s.W * .5f - .18f, s.Y), new Vector2(.85f, s.H), -4);
                    leftEdge.flipX = true;
                    Draw(s.Label + " cliff R", cliffEdgeSprite, new Vector2(s.X + s.W * .5f + .18f, s.Y), new Vector2(.85f, s.H), -4);
                }

                // Hand-painted carved gothic flagstone cornice & moss cap along the top edge
                if (s.TopCrust)
                {
                    if (groundCapSprite)
                    {
                        float tileW = 6.2f;
                        float nativeH = groundCapSprite.rect.height / groundCapSprite.pixelsPerUnit;
                        var cap = Draw(s.Label + " carved cap", groundCapSprite, new Vector2(s.X, topY + .06f), new Vector2(tileW, tileW), -3);
                        cap.drawMode = SpriteDrawMode.Tiled;
                        cap.size = new Vector2((s.W + .40f) / tileW, nativeH);
                        cap.color = Color.Lerp(Color.white, pal.StoneRim, .18f);
                    }
                    else
                    {
                        float crustH = Mathf.Min(.36f, s.H * .6f);
                        var crust = Draw(s.Label + " crust", topCrustSprite, new Vector2(s.X, topY - crustH * .38f), new Vector2(2.6f, crustH), -3);
                        crust.drawMode = SpriteDrawMode.Tiled;
                        crust.size = new Vector2(s.W / 2.6f, 1f);
                    }

                    // Organic grass/fern tufts sprouting along the top surface
                    if (grassTuftSprite && s.W >= 3.0f)
                    {
                        float step = 2.6f;
                        for (float gx = s.X - s.W * .44f; gx <= s.X + s.W * .44f; gx += step)
                        {
                            float jitter = Mathf.Sin(gx * 3.7f) * .45f;
                            float size = .55f + Mathf.Abs(Mathf.Cos(gx * 2.1f)) * .35f;
                            var tuft = Draw("Surface tuft", grassTuftSprite, new Vector2(gx + jitter, topY + size * .36f), new Vector2(size * 1.25f, size), -2);
                            tuft.flipX = Mathf.Sin(gx * 5.3f) > 0;
                        }
                    }
                }
            }

            var block = new GameObject(s.Label + " collider");
            block.transform.SetParent(transform, false);
            block.layer = 0;
            block.transform.position = center;
            block.AddComponent<BoxCollider2D>().size = new Vector2(s.W, s.H);
        }

        void BuildPropsAndAtmosphere(RoomData data)
        {
            var pal = data.Palette;
            var b = data.Bounds;

            var shaftSprite = MakeMask(64, (u, v) =>
            {
                float x = Mathf.Abs(u), y = (v + 1f) * .5f;
                float beam = Mathf.Pow(Mathf.Clamp01(1f - x), 3.0f);
                float vert = Mathf.SmoothStep(0f, .35f, y) * Mathf.SmoothStep(1f, .65f, y);
                return new Color(pal.LightTint.r, pal.LightTint.g, pal.LightTint.b, beam * vert * pal.LightTint.a * .55f);
            });

            var bannerSprite = MakeMask(64, (u, v) =>
            {
                float x = Mathf.Abs(u), y = (v + 1f) * .5f;
                float cut = y < .22f ? Mathf.Abs(u) * .35f : 0f;
                bool body = x < .42f && y > cut;
                Color c = Color.Lerp(pal.StoneRim, pal.MossAccent, .6f);
                return body ? new Color(c.r, c.g, c.b, .78f) : Color.clear;
            });

            var stalactiteSprite = MakeMask(64, (u, v) =>
            {
                float x = Mathf.Abs(u), y = (v + 1f) * .5f;
                bool body = x < y * .48f;
                return body ? pal.StoneBase * .85f : Color.clear;
            });

            // Gothic wrought-iron lamp post
            var lampPostSprite = MakeMask(96, (u, v) =>
            {
                float x = Mathf.Abs(u), y = (v + 1f) * .5f;
                bool baseFoot = y < .08f && x < .24f;
                bool pole = y < .86f && x < .045f;
                bool hook = y >= .82f && y <= .94f && u >= -.05f && u <= .32f && Mathf.Abs(y - (.86f + Mathf.Sin(Mathf.Clamp01(u / .32f) * Mathf.PI) * .06f)) < .03f;
                bool lamp = y >= .66f && y <= .83f && Mathf.Abs(u - .26f) < .10f;
                if (lamp) return Color.Lerp(pal.LightTint, Color.white, .75f);
                if (baseFoot || pole || hook) return new Color(.08f, .06f, .10f, .96f);
                return Color.clear;
            });

            // Gothic iron & stone Shrine Bench
            var benchSprite = MakeMask(128, (u, v) =>
            {
                float x = Mathf.Abs(u), y = (v + 1f) * .5f;
                bool legs = y < .38f && (Mathf.Abs(x - .68f) < .06f || Mathf.Abs(x - .32f) < .04f);
                bool seat = y >= .34f && y <= .45f && x < .82f;
                bool back = y >= .45f && y <= .78f && x < .74f && (y > .70f || Mathf.Repeat(u * 4f + 4f, 1f) < .24f || x > .66f);
                if (legs || seat || back) return Color.Lerp(pal.StoneBase * .7f, pal.StoneRim, seat ? .45f : .22f);
                return Color.clear;
            });

            // Glowing biome crystal cluster
            var crystalSprite = MakeMask(96, (u, v) =>
            {
                float y = (v + 1f) * .5f;
                bool c1 = Mathf.Abs(u) < (.92f - y) * .26f && y < .92f;
                bool c2 = Mathf.Abs(u + .28f - y * .22f) < (.70f - y) * .24f && y < .70f;
                bool c3 = Mathf.Abs(u - .25f + y * .18f) < (.64f - y) * .22f && y < .64f;
                if (!c1 && !c2 && !c3) return Color.clear;
                Color c = Color.Lerp(pal.MossAccent, Color.white, .22f + y * .45f);
                c.a = .85f;
                return c;
            });

            // Map ruin decor props ONLY to columns, totems, and waystones (never extra doors!)
            Sprite[] handInkedRuins = { ruinColumnSprite, ruinTotemSprite, ruinWaystoneSprite };

            if (data.Props != null)
            {
                foreach (var p in data.Props)
                {
                    Vector2 pos = new Vector2(p.X, p.Y);
                    switch (p.Kind)
                    {
                        case PropKind.LightShaft:
                            var shaft = Draw("Light shaft", shaftSprite, pos, new Vector2(p.W, p.H), -9);
                            shaft.transform.rotation = Quaternion.Euler(0, 0, -14f);
                            break;
                        case PropKind.Lantern:
                            var glow = Draw("Lantern glow", glowSprite, pos, new Vector2(p.W * 4.5f, p.W * 4.5f), -6);
                            glow.color = new Color(pal.LightTint.r, pal.LightTint.g, pal.LightTint.b, .35f);
                            var core = Draw("Lantern core", glowSprite, pos, new Vector2(.55f, .65f), 2);
                            core.color = Color.Lerp(pal.LightTint, Color.white, .65f);
                            break;
                        case PropKind.LampPost:
                            if (propLampSprite)
                            {
                                Draw("Gothic lamppost", propLampSprite, pos, new Vector2(p.H * 1.15f, p.H * 1.15f), -2).color = BiomePropTint(pal, 1.25f);
                                var lGlow = Draw("Lamp halo", glowSprite, pos + new Vector2(.34f, p.H * .72f), new Vector2(4.4f, 4.4f), -6);
                                lGlow.color = new Color(pal.LightTint.r, pal.LightTint.g, pal.LightTint.b, .36f);
                            }
                            else
                            {
                                Draw("Gothic lamppost", lampPostSprite, pos + Vector2.up * (p.H * .5f), new Vector2(p.W * 1.4f, p.H), -2);
                                var lGlow = Draw("Lamp halo", glowSprite, pos + new Vector2(.28f, p.H * .75f), new Vector2(4.2f, 4.2f), -6);
                                lGlow.color = new Color(pal.LightTint.r, pal.LightTint.g, pal.LightTint.b, .34f);
                            }
                            break;
                        case PropKind.Bench:
                            if (propBenchSprite)
                                Draw("Shrine bench", propBenchSprite, pos, new Vector2(p.W * 1.35f, p.W * 1.35f), -1).color = BiomePropTint(pal, 1.05f);
                            else
                                Draw("Shrine bench", benchSprite, pos + Vector2.up * (p.H * .48f), new Vector2(p.W, p.H), -1);
                            break;
                        case PropKind.CrystalCluster:
                            var cGlow = Draw("Crystal glow", glowSprite, pos + Vector2.up * (p.H * .45f), new Vector2(p.W * 2.5f, p.H * 2.5f), -6);
                            cGlow.color = new Color(pal.MossAccent.r, pal.MossAccent.g, pal.MossAccent.b, .28f);
                            Draw("Crystal cluster", crystalSprite, pos + Vector2.up * (p.H * .48f), new Vector2(p.W, p.H), -2);
                            break;
                        case PropKind.Banner:
                            var ban = Draw("Gothic banner", bannerSprite, pos, new Vector2(p.W, p.H), -8);
                            swayingProps.Add(ban);
                            break;
                        case PropKind.Stalactite:
                            Draw("Stalactite", stalactiteSprite, pos, new Vector2(p.W, p.H), -6);
                            break;
                        case PropKind.Decor0:
                        case PropKind.Decor1:
                        case PropKind.Decor2:
                        case PropKind.Decor3:
                        case PropKind.Decor4:
                        case PropKind.Decor5:
                        case PropKind.Decor6:
                        case PropKind.Decor7:
                            {
                                int idx = ((int)p.Kind - (int)PropKind.Decor0) % handInkedRuins.Length;
                                var sp = handInkedRuins[idx];
                                if (sp)
                                {
                                    float uniform = Mathf.Clamp((p.W + p.H) * .45f, 1.9f, 3.6f);
                                    var d = Draw("Gothic ruin prop " + idx, sp, pos, new Vector2(uniform, uniform), -7);
                                    d.color = BiomePropTint(pal, .90f);
                                    if (((int)p.Kind) % 2 == 1) d.flipX = true;
                                }
                            }
                            break;
                    }
                }
            }

            // Atmospheric drifting crimson mist (sương đỏ) & brooding black ground fog (sương đen)
            var crimsonFog = MakeMask(128, (u, v) =>
            {
                float a = Mathf.Pow(Mathf.Clamp01(1f - Mathf.Abs(v)), 2.2f) * Mathf.Clamp01(1f - Mathf.Abs(u));
                float wisps = .42f + .58f * Mathf.PerlinNoise(u * 3.4f + 7f, v * 2.4f + 5f);
                return new Color(pal.FogTint.r, pal.FogTint.g, pal.FogTint.b, a * wisps * Mathf.Max(.36f, pal.FogTint.a));
            });
            var darkFog = MakeMask(128, (u, v) =>
            {
                float a = Mathf.Pow(Mathf.Clamp01(1f - Mathf.Abs(v)), 2.0f) * Mathf.Clamp01(1f - Mathf.Abs(u));
                float wisps = .45f + .55f * Mathf.PerlinNoise(u * 2.8f + 13f, v * 2.2f + 9f);
                return new Color(.02f, .005f, .012f, a * wisps * .62f);
            });
            for (float x = b.xMin + 2f; x <= b.xMax + 4f; x += 10.5f)
            {
                // Low rolling black fog along the floor & gorges (in front of ground at order 6, behind UI)
                Vector2 darkPos = new Vector2(x, b.yMin + 3.2f + Mathf.Abs(Mathf.Sin(x * .4f)) * 2.6f);
                fogOrigins.Add(darkPos);
                fogLayers.Add(Draw("Black ground fog", darkFog, darkPos, new Vector2(19f, 5.8f), 6));

                // Mid-height eerie crimson mist drifting behind foreground platforms
                Vector2 redPos = new Vector2(x + 4f, b.yMin + 7.2f + Mathf.Abs(Mathf.Cos(x * .35f)) * 4.5f);
                fogOrigins.Add(redPos);
                fogLayers.Add(Draw("Crimson blood mist", crimsonFog, redPos, new Vector2(21f, 5.2f), -10));

                // Subtle foreground crimson haze wisps floating gently across the scene
                if (((int)Mathf.Abs(x)) % 2 == 0)
                {
                    Vector2 fgRed = new Vector2(x - 2f, b.yMin + 5.5f + Mathf.Abs(Mathf.Sin(x * .7f)) * 3.0f);
                    fogOrigins.Add(fgRed);
                    var fgSr = Draw("Foreground crimson mist", crimsonFog, fgRed, new Vector2(15f, 3.8f), 19);
                    fgSr.color = new Color(1f, 1f, 1f, .48f);
                    fogLayers.Add(fgSr);
                }
            }

            // Floating crimson blood-moon embers & dark ash motes
            var random = new System.Random(data.Id * 271);
            for (int i = 0; i < 65; i++)
            {
                Vector2 p = new Vector2(
                    Mathf.Lerp(b.xMin, b.xMax, (float)random.NextDouble()),
                    Mathf.Lerp(b.yMin + 1f, b.yMax - 1f, (float)random.NextDouble()));
                float size = .08f + (float)random.NextDouble() * .15f;
                dustOrigins.Add(p);
                var mote = Draw("Ambient mote", glowSprite, p, new Vector2(size, size), 15);
                bool crimsonSpark = i % 3 != 0;
                mote.color = crimsonSpark ? Color.Lerp(pal.LightTint, new Color(1f, .25f, .35f), .5f) : new Color(.12f, .04f, .08f, .75f);
                driftingDust.Add(mote);
            }
        }

        void BuildBoundsWalls(Rect b)
        {
            MakeBoundary("West bound", new Vector2(b.xMin - .5f, b.center.y), new Vector2(1f, b.height + 16f));
            MakeBoundary("East bound", new Vector2(b.xMax + .5f, b.center.y), new Vector2(1f, b.height + 16f));
        }

        void MakeBoundary(string label, Vector2 pos, Vector2 size)
        {
            var g = new GameObject(label);
            g.transform.SetParent(transform, false);
            g.layer = 0;
            g.transform.position = pos;
            g.AddComponent<BoxCollider2D>().size = size;
        }

        public bool TouchesThorn(Vector2 playerPosition)
        {
            if (CurrentRoom == null || CurrentRoom.Hazards == null) return false;
            foreach (var h in CurrentRoom.Hazards)
            {
                float halfW = h.W * .5f + .16f;
                float bot = h.Y - h.H * .5f;
                float top = h.Y + h.H * .5f + .52f;
                if (Mathf.Abs(playerPosition.x - h.X) < halfW && playerPosition.y > bot && playerPosition.y < top)
                    return true;
            }
            return false;
        }

        public bool SlashHitsThorn(Vector2 center, float radius, out Vector2 hitPoint)
        {
            hitPoint = Vector2.zero;
            if (CurrentRoom == null || CurrentRoom.Hazards == null) return false;
            float sqRadius = radius * radius;
            foreach (var h in CurrentRoom.Hazards)
            {
                Vector2 clamped = new Vector2(
                    Mathf.Clamp(center.x, h.X - h.W * .5f, h.X + h.W * .5f),
                    Mathf.Clamp(center.y, h.Y - h.H * .5f, h.Y + h.H * .5f));
                if ((clamped - center).sqrMagnitude <= sqRadius)
                {
                    hitPoint = clamped;
                    return true;
                }
            }
            return false;
        }

        public bool SlashHitsPogoBell(Vector2 center, float radius, out Vector2 hitPoint)
        {
            hitPoint = Vector2.zero;
            float sq = (radius + .42f) * (radius + .42f);
            foreach (var b in pogoBells)
            {
                if ((b.position - center).sqrMagnitude <= sq)
                {
                    hitPoint = b.position;
                    b.swing = 1f;
                    return true;
                }
            }
            return false;
        }

        public bool SlashHitsBreakable(Vector2 center, float radius, out Vector2 hitPoint, out int energyReward)
        {
            hitPoint = Vector2.zero;
            energyReward = 0;
            float sq = (radius + .45f) * (radius + .45f);
            foreach (var br in breakables)
            {
                if (br.broken) continue;
                if ((br.position - center).sqrMagnitude <= sq)
                {
                    br.broken = true;
                    if (br.sr) br.sr.enabled = false;
                    if (br.halo) br.halo.enabled = false;
                    hitPoint = br.position;
                    energyReward = br.kind == BreakableKind.CrystalNode ? 15 : 12;
                    return true;
                }
            }
            return false;
        }

        public bool IsWading(Vector2 pos)
        {
            if (CurrentRoom == null || CurrentRoom.Waters == null) return false;
            foreach (var w in CurrentRoom.Waters)
            {
                if (Mathf.Abs(pos.x - w.X) < w.W * .5f && Mathf.Abs(pos.y - w.Y) < w.H * .5f + .35f)
                    return true;
            }
            return false;
        }

        public void Focus(Transform actor)
        {
            focus = actor;
            UpdateMasks();
        }

        public void SetLantern(bool active, bool reveal)
        {
            lanternActive = active;
            if (reveal && !memoryMarker && CurrentRoom != null && CurrentRoom.MemoryPos.HasValue)
            {
                var sprite = worldIcons.Get(WorldIcon.Memory);
                memoryMarker = Draw("Hidden memory crystal", sprite, CurrentRoom.MemoryPos.Value + Vector2.up * .55f, new Vector2(.95f, .95f), 16);
            }
            if (memoryMarker) memoryMarker.enabled = reveal;
        }

        public void ConfigureChests(int room, bool mainOpened, bool mainClaimed, int openedMask, int claimedMask)
        {
            var t = LoadLayer("BlackChestReward");
            if (!t || t.width != 768 || t.height != 256) return;
            chestClosed = Sprite.Create(t, new Rect(0, 0, 256, 256), new Vector2(.5f, 16f / 256f), 90f, 0, SpriteMeshType.FullRect);
            chestOpen = Sprite.Create(t, new Rect(256, 0, 256, 256), new Vector2(.5f, 16f / 256f), 90f, 0, SpriteMeshType.FullRect);
            starSprite = Sprite.Create(t, new Rect(512, 0, 256, 256), new Vector2(.5f, .5f), 256f, 0, SpriteMeshType.FullRect);
            ownedSprites.Add(chestClosed); ownedSprites.Add(chestOpen); ownedSprites.Add(starSprite);

            if (CurrentRoom == null || CurrentRoom.Chests == null) return;
            foreach (var c in CurrentRoom.Chests)
            {
                bool opened = c.Id == 0 ? mainOpened : (openedMask & (1 << (c.Id - 1))) != 0;
                bool claimed = c.Id == 0 ? mainClaimed : (claimedMask & (1 << (c.Id - 1))) != 0;
                AddChest(c.Id, new Vector2(c.X, c.Y), c.NeedsLight, opened, claimed);
            }
        }

        void AddChest(int id, Vector2 position, bool needsLight, bool opened, bool claimed)
        {
            var c = new ChestView { id = id, position = position, opened = opened, claimed = claimed, needsLight = needsLight, discovered = opened || !needsLight };
            c.box = Draw(id == 0 ? "Moon Seal reliquary" : "Reliquary " + id, opened ? chestOpen : chestClosed, position, new Vector2(.28f, .28f), 2);
            c.reward = Draw("Reliquary reward " + id, starSprite, position + Vector2.up * .65f, Vector2.one, 16);
            c.box.enabled = c.discovered;
            c.reward.enabled = false;
            chests.Add(c);
        }

        public void SetChestState(int id, bool opened, bool claimed)
        {
            foreach (var c in chests)
            {
                if (c.id != id) continue;
                if (opened && !c.opened) c.starAge = 0;
                c.opened = opened; c.claimed = claimed; c.discovered |= opened;
                c.box.sprite = opened ? chestOpen : chestClosed;
                if (claimed) c.reward.enabled = false;
                break;
            }
        }

        bool ChestInSight(ChestView c, float distance)
        {
            return focus && Vector2.Distance(focus.position, c.position + Vector2.up * .4f) < distance
                && !Physics2D.Linecast(focus.position, c.position + Vector2.up * .4f, 1 << 0);
        }

        public int NearbyChest()
        {
            foreach (var c in chests)
                if (!c.claimed && c.discovered && ChestInSight(c, 1.55f)) return c.id;
            return -1;
        }

        public bool NearbySealedChest()
        {
            foreach (var c in chests)
                if (c.needsLight && !c.discovered && ChestInSight(c, 1.6f)) return true;
            return false;
        }

        void UpdateChests()
        {
            foreach (var c in chests)
            {
                if (!c.discovered && ChestInSight(c, 2.5f) && (!c.needsLight || lanternActive)) c.discovered = true;
                float target = c.discovered ? 1f : 0f;
                c.reveal = Mathf.MoveTowards(c.reveal, target, Time.deltaTime * 5f);
                c.box.enabled = c.reveal > .01f;
                c.box.color = new Color(1, 1, 1, c.reveal);
                c.reward.enabled = c.opened && !c.claimed && c.reveal > .01f;
                if (c.reward.enabled)
                {
                    c.starAge += Time.deltaTime;
                    float rise = Mathf.SmoothStep(0, 1, Mathf.Clamp01(c.starAge / .65f));
                    c.reward.transform.position = c.position + Vector2.up * (.6f + rise * .65f + Mathf.Sin(c.starAge * 3f) * .10f);
                    float size = .46f + .06f * Mathf.Sin(c.starAge * 4f);
                    c.reward.transform.localScale = new Vector3(size, size, 1);
                    c.reward.color = new Color(1, 1, 1, Mathf.Clamp01(c.starAge * 4f) * c.reveal);
                }
            }
        }

        void LateUpdate()
        {
            UpdatePanorama();
            float t = Time.time;
            for (int i = 0; i < fogLayers.Count; i++)
            {
                var sr = fogLayers[i];
                if (sr) sr.transform.position = fogOrigins[i] + new Vector2(Mathf.Sin(t * .16f + i) * 2.2f, Mathf.Sin(t * .22f + i) * .30f);
            }
            for (int i = 0; i < driftingDust.Count; i++)
            {
                var sr = driftingDust[i];
                if (!sr) continue;
                float phase = t * .45f + i * 1.7f;
                sr.transform.position = dustOrigins[i] + new Vector2(Mathf.Sin(phase) * .55f, Mathf.Cos(phase * .7f) * .35f);
                var c = sr.color; c.a = .30f + .26f * Mathf.Sin(phase); sr.color = c;
            }
            for (int i = 0; i < swayingProps.Count; i++)
            {
                var sr = swayingProps[i];
                if (sr) sr.transform.rotation = Quaternion.Euler(0, 0, Mathf.Sin(t * 1.1f + i * 1.3f) * 3.2f);
            }
            for (int i = 0; i < pogoBells.Count; i++)
            {
                var b = pogoBells[i];
                if (!b.sr) continue;
                b.swing = Mathf.MoveTowards(b.swing, 0f, Time.deltaTime * 2.2f);
                float angle = Mathf.Sin(t * 18f) * 22f * b.swing + Mathf.Sin(t * 1.8f + i) * 3f;
                b.sr.transform.rotation = Quaternion.Euler(0, 0, angle);
            }
            if (focus) UpdateChests();
            lanternBlend = Mathf.MoveTowards(lanternBlend, lanternActive ? 1f : 0f, Time.deltaTime * 4f);
            if (memoryMarker && memoryMarker.enabled && CurrentRoom != null && CurrentRoom.MemoryPos.HasValue)
                memoryMarker.transform.position = CurrentRoom.MemoryPos.Value + Vector2.up * (.55f + .09f * Mathf.Sin(t * 3f));
            UpdateMasks();
        }

        void UpdatePanorama()
        {
            if (!view) return;
            Vector3 camPos = view.transform.position;
            Vector2 center = ActiveBounds.center;
            Vector2 delta = new Vector2(camPos.x - center.x, camPos.y - center.y);

            if (farLayer) farLayer.position = new Vector3(delta.x * .62f, delta.y * .45f, 0f);
            if (midLayer) midLayer.position = new Vector3(delta.x * .35f, delta.y * .22f, 0f);
            if (foreLayer) foreLayer.position = new Vector3(-delta.x * .14f, -delta.y * .06f, 0f);

            if (!skyLayer) return;
            float h = view.orthographicSize * 2f, w = h * view.aspect;
            float width = Mathf.Max(w * 1.15f, h * skyAspect * 1.15f);
            float height = width / skyAspect;
            float xProgress = Mathf.InverseLerp(LeftBound, RightBound, camPos.x);
            float yProgress = Mathf.InverseLerp(BottomBound, TopBound, camPos.y);
            float shiftX = (.5f - xProgress) * (width - w) * .45f;
            float shiftY = (.5f - yProgress) * (height - h) * .35f;
            skyLayer.position = new Vector3(camPos.x + shiftX, camPos.y + shiftY, 0);
            skyLayer.localScale = new Vector3(width, width, 1);
        }

        void UpdateMasks()
        {
            if (!view || !focus) return;
            darkness.position = new Vector3(focus.position.x, focus.position.y + .30f, 0);
            float h = view.orthographicSize * 2f;
            float w = h * view.aspect;
            float expansion = Mathf.Lerp(1f, 1.85f, lanternBlend);
            darkness.localScale = new Vector3(Mathf.Max(20f, w * 2.0f) * expansion, Mathf.Max(16f, h * 2.0f) * expansion, 1);
            edgeShade.position = new Vector3(view.transform.position.x, view.transform.position.y, 0);
            edgeShade.localScale = new Vector3(w * 1.02f, h * 1.02f, 1);
        }

        Texture2D LoadLayer(string name)
        {
            var bytes = Resources.Load<TextAsset>("Eclipse/" + name);
            if (!bytes) return null;
            var t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            if (!ImageConversion.LoadImage(t, bytes.bytes, false)) { Destroy(t); return null; }
            t.filterMode = FilterMode.Bilinear;
            t.wrapMode = TextureWrapMode.Clamp;
            ownedTextures.Add(t);
            return t;
        }

        SpriteRenderer Draw(string name, Sprite sprite, Vector2 position, Vector2 scale, int order)
        {
            var g = new GameObject(name);
            g.transform.SetParent(transform, false);
            g.transform.position = position;
            g.transform.localScale = new Vector3(scale.x, scale.y, 1);
            var sr = g.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingOrder = order;
            if (material) sr.sharedMaterial = material;
            return sr;
        }

        Sprite MakeMask(int n, System.Func<float, float, Color> sample)
        {
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false);
            var pixels = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                    pixels[y * n + x] = sample(x / (n - 1f) * 2f - 1f, y / (n - 1f) * 2f - 1f);
            t.SetPixels32(pixels);
            t.filterMode = FilterMode.Bilinear;
            t.wrapMode = TextureWrapMode.Clamp;
            t.Apply();
            var s = Sprite.Create(t, new Rect(0, 0, n, n), new Vector2(.5f, .5f), n);
            ownedTextures.Add(t);
            ownedSprites.Add(s);
            return s;
        }

        void OnDestroy()
        {
            foreach (var s in ownedSprites) if (s) Destroy(s);
            foreach (var t in ownedTextures) if (t) Destroy(t);
        }
    }
}
