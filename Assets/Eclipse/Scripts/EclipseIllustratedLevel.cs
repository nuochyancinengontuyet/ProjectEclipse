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
        struct FlickerLight { public SpriteRenderer sr; public float baseAlpha, baseScale, phase; }
        readonly List<FlickerLight> flickerLights = new List<FlickerLight>();
        readonly List<SpriteRenderer> swayingProps = new List<SpriteRenderer>();
        readonly List<SpriteRenderer> waterLayers = new List<SpriteRenderer>();
        readonly List<SpriteRenderer> waterfallLayers = new List<SpriteRenderer>();
        readonly List<Vector3> waterfallOrigins = new List<Vector3>();
        readonly List<Sprite> ownedSprites = new List<Sprite>();
        readonly List<Texture2D> ownedTextures = new List<Texture2D>();
        static readonly Dictionary<string, Texture2D> sharedLayerCache = new Dictionary<string, Texture2D>();

        SpriteRenderer shrineBeacon, shrineFlame, memoryMarker;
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
            if (shrineBeacon) shrineBeacon.color = Color.white;
            if (shrineFlame) shrineFlame.color = new Color(1f, .92f, .46f, 1f);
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

            // Soft, breathable atmospheric lighting — low-res bilinear radial masks (zero visual loss, 16x faster build).
            var spot = MakeMask(64, (u, v) =>
            {
                float r = Mathf.Sqrt(u * u + v * v);
                float a = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((r - .48f) / .52f));
                return new Color(.018f, .012f, .028f, a * .22f);
            });
            darkness = Draw("Ambient shadow", spot, Vector2.zero, new Vector2(24, 18), 25).transform;

            var frame = MakeMask(64, (u, v) =>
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
            // Hand-inked dark gothic ashlar stone blocks with recessed ink mortar, weathered cracks & beveled top rims.
            stoneSprite = MakeMask(256, (u, v) =>
            {
                float x = (u + 1f) * .5f, y = (v + 1f) * .5f;
                float row = Mathf.Floor(y * 4f);
                float brickX = Mathf.Repeat(x * 4f + (row % 2f) * .5f, 1f);
                float brickY = Mathf.Repeat(y * 4f, 1f);
                float blockHash = Mathf.PerlinNoise(Mathf.Floor(x * 4f + (row % 2f) * .5f) * 3.1f, row * 5.7f);
                float mortarX = Mathf.Min(brickX, 1f - brickX);
                float mortarY = Mathf.Min(brickY, 1f - brickY);
                float mortar = Mathf.Min(mortarX, mortarY);
                float grain = Mathf.PerlinNoise(x * 18f + 2.3f, y * 18f + 4.1f) * .60f
                            + Mathf.PerlinNoise(x * 42f, y * 42f) * .40f;
                Color blockTint = Color.Lerp(pal.StoneBase * .64f, pal.StoneBase * 1.28f, .35f + blockHash * .45f + (grain - .5f) * .42f);
                // Crisp dark ink mortar groove + bottom underside shadow + pale beveled top rim
                if (mortar < .032f) blockTint = Color.Lerp(new Color(.018f, .009f, .026f), blockTint, mortar / .032f * .45f);
                else
                {
                    if (brickY > .84f) blockTint = Color.Lerp(blockTint, pal.StoneRim, Mathf.SmoothStep(.84f, .96f, brickY) * .42f);
                    else if (brickY < .14f) blockTint *= Mathf.Lerp(.68f, 1f, brickY / .14f);
                    // Subtle hand-inked hairline crack inside select stones
                    float crack = Mathf.Abs(Mathf.PerlinNoise(x * 11f + 9f, y * 11f + 3f) - .5f);
                    if (crack < .014f && blockHash > .58f) blockTint *= .58f;
                }
                blockTint.a = 1f;
                return blockTint;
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

            // Hand-inked arching gothic grass & briar fern tufts along ground tops
            grassTuftSprite = MakeMask(128, (u, v) =>
            {
                float y = (v + 1f) * .5f;
                if (y < .02f) return Color.clear;
                // Dark mossy root clump at base
                float clumpDist = Mathf.Sqrt((u * 1.15f) * (u * 1.15f) + ((y - .04f) * 3.8f) * ((y - .04f) * 3.8f));
                bool inClump = clumpDist < .52f && y < .22f;

                float bestBlade = 0f, bestEdge = 0f, bestH = 0f;
                float[] roots  = { -.44f, -.28f, -.13f,  .01f,  .15f,  .30f,  .45f };
                float[] bends  = { -.58f, -.36f, -.18f,  .08f,  .22f,  .40f,  .56f };
                float[] heights= {  .48f,  .74f,  .88f,  .94f,  .82f,  .68f,  .46f };
                for (int b = 0; b < roots.Length; b++)
                {
                    float h = heights[b];
                    if (y > h) continue;
                    float t = y / h;
                    // Graceful outward quadratic arch
                    float cx = roots[b] + bends[b] * (t * t * 1.15f + t * .20f);
                    float halfW = (1f - Mathf.Pow(t, .85f)) * .072f + .008f;
                    float d = Mathf.Abs(u - cx);
                    if (d < halfW)
                    {
                        float cov = Mathf.Clamp01((halfW - d) / .018f);
                        float rim = Mathf.Clamp01((d - (halfW - .022f)) / .018f);
                        if (cov > bestBlade) { bestBlade = cov; bestEdge = rim; bestH = t; }
                    }
                }
                if (bestBlade <= .01f && !inClump) return Color.clear;
                Color ink = new Color(.035f, .018f, .048f, 1f);
                if (bestBlade > .01f)
                {
                    Color body = Color.Lerp(pal.StoneBase * .75f, pal.MossAccent, .28f + bestH * .68f);
                    body = Color.Lerp(body, Color.Lerp(pal.LightTint, Color.white, .35f), Mathf.Pow(bestH, 3f) * .35f);
                    Color finalCol = Color.Lerp(body, ink, bestEdge * .82f);
                    finalCol.a = bestBlade * .95f;
                    return finalCol;
                }
                Color rootCol = Color.Lerp(ink, pal.StoneBase * .8f, Mathf.Clamp01(1f - clumpDist / .52f));
                rootCol.a = Mathf.Clamp01((.52f - clumpDist) / .08f) * .92f;
                return rootCol;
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

        void BuildMidgroundParallax(RoomData data)
        {
            // Translucent biome-specific gothic midground silhouettes for true Silksong parallax depth (never solid black bars!)
            var pal = data.Palette;
            var b = data.Bounds;
            Color mistTint = Color.Lerp(pal.SkyTop, pal.SkyHorizon, .48f);
            Sprite midSilhouette = MakeMask(256, (u, v) =>
            {
                float x = (u + 1f) * .5f, y = (v + 1f) * .5f;
                float ridge = 0f;
                if (data.Biome == BiomeKind.CrimsonHollows)
                {
                    // Distant misty hills + slender organic dead-tree silhouettes & gnarled boughs
                    ridge = .26f + Mathf.Sin(x * Mathf.PI * 2f) * .06f + Mathf.PerlinNoise(x * 5f + 1.3f, .7f) * .12f;
                    float treeCell = Mathf.Repeat(x * 3f + .18f, 1f) - .5f;
                    float trunkW = Mathf.Lerp(.028f, .008f, Mathf.Clamp01((y - ridge) / .55f));
                    float bend = Mathf.Sin((y - ridge) * 10f) * .025f;
                    bool trunk = y >= ridge && y < ridge + .48f && Mathf.Abs(treeCell - bend) < trunkW;
                    bool bough = y > ridge + .20f && y < ridge + .46f && Mathf.Abs(Mathf.Abs(treeCell - bend) - (y - ridge - .20f) * .62f) < .012f;
                    if (!trunk && !bough && y > ridge) return Color.clear;
                }
                else if (data.Biome == BiomeKind.BellSanctum || data.Biome == BiomeKind.SilentSpire)
                {
                    // Receding gothic pointed cathedral arches & distant lancet spires
                    float cell = Mathf.Repeat(x * 3f, 1f) - .5f;
                    float spire = .34f + Mathf.Clamp01(1f - Mathf.Abs(cell) * 5.2f) * .42f;
                    bool window = Mathf.Abs(cell) < .16f && y > .18f && y < .48f - Mathf.Abs(cell) * .9f;
                    if (y > spire || window) return Color.clear;
                }
                else if (data.Biome == BiomeKind.DrownedAqueduct)
                {
                    // Distant vaulted subterranean aqueduct piers & misty arch cutouts
                    float cell = Mathf.Repeat(x * 2f, 1f) - .5f;
                    float arch = .42f - cell * cell * 1.45f;
                    bool cutout = Mathf.Abs(cell) < .30f && y < arch;
                    if (y > .54f || cutout) return Color.clear;
                }
                else
                {
                    // Haven Village: distant steep gothic roofs & warm faint cottage window glints
                    float cell = Mathf.Repeat(x * 3f, 1f) - .5f;
                    float roof = .28f + Mathf.Clamp01(1f - Mathf.Abs(cell) * 2.6f) * .28f;
                    if (y > roof) return Color.clear;
                    bool win = Mathf.Abs(cell) < .045f && y > .16f && y < .23f;
                    if (win) return new Color(1f, .86f, .48f, .42f);
                }
                float fadeTop = Mathf.SmoothStep(.88f, .16f, y);
                return new Color(mistTint.r, mistTint.g, mistTint.b, .34f * fadeTop);
            });
            midSilhouette.texture.wrapMode = TextureWrapMode.Repeat;
            float span = Mathf.Max(34f, b.width * 1.15f);
            float tileW = 20f;
            var sr = Draw("Midground parallax silhouettes", midSilhouette, new Vector2(b.center.x, b.yMin + 7.5f), new Vector2(tileW, 14f), -22);
            sr.drawMode = SpriteDrawMode.Tiled;
            sr.size = new Vector2(span / tileW, 1f);
            sr.transform.SetParent(midLayer, true);
        }

        void BuildBackdropAndParallax(RoomData data)
        {
            var pal = data.Palette;
            var b = data.Bounds;

            farLayer = new GameObject("Far parallax layer").transform;
            farLayer.SetParent(transform, false);
            midLayer = new GameObject("Midground parallax layer").transform;
            midLayer.SetParent(transform, false);
            foreLayer = new GameObject("Foreground parallax layer").transform;
            foreLayer.SetParent(transform, false);

            // Load each biome's dedicated HD backdrop (CrimsonHollows keeps BloodMoonBackdrop; others load pal.PanoramaName with fallback).
            string layerName = data.Biome == BiomeKind.CrimsonHollows || string.IsNullOrEmpty(pal.PanoramaName)
                ? "BloodMoonBackdrop"
                : pal.PanoramaName;
            var painting = LoadLayer(layerName) ?? LoadLayer("BloodMoonBackdrop");
            if (painting)
            {
                var bg = Sprite.Create(painting, new Rect(0, 0, painting.width, painting.height), new Vector2(.5f, .5f), painting.width, 0, SpriteMeshType.FullRect);
                ownedSprites.Add(bg);
                skyAspect = (float)painting.width / painting.height;
                var sr = Draw(layerName + " 2D backdrop", bg, b.center, Vector2.one, -40);
                sr.color = data.Biome == BiomeKind.CrimsonHollows
                    ? new Color(.94f, .90f, .92f, 1f)
                    : Color.Lerp(Color.white, pal.SkyHorizon * 2.1f, .24f);
                skyLayer = sr.transform;
                BuildMidgroundParallax(data);
                UpdatePanorama();
                return;
            }

            // Fallback sky gradient only if backdrop is missing
            var skyGrad = MakeMask(64, (u, v) =>
            {
                float t = Mathf.Clamp01((v + 1f) * .5f);
                float horizonGlow = Mathf.Exp(-Mathf.Pow((t - .34f) * 2.5f, 2f));
                Color c = Color.Lerp(pal.SkyHorizon, pal.SkyTop, Mathf.SmoothStep(.10f, .92f, t));
                c = Color.Lerp(c, pal.LightTint, horizonGlow * .16f);
                c.a = 1f;
                return c;
            });
            Draw("Sky gradient", skyGrad, b.center, new Vector2(b.width + 44f, b.height + 34f), -42);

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

            // Flowing river pools with curved spill-over crest & dramatic cascading waterfall into the abyss
            if (data.Waters != null && data.Waters.Length > 0)
            {
                var waterTex = MakeMask(128, (u, v) =>
                {
                    float x = (u + 1f) * .5f, y = (v + 1f) * .5f;
                    // Curve the left cliff spill lip downward organically instead of a sharp 90-deg cube corner
                    float lipCurve = x < .07f ? Mathf.Pow((.07f - x) / .07f, 2f) * .36f : 0f;
                    float wave = Mathf.Sin(x * Mathf.PI * 10f) * .022f + Mathf.Cos(x * Mathf.PI * 18f) * .010f;
                    float surface = .92f + wave - lipCurve;
                    if (y > surface) return Color.clear;
                    float foam = Mathf.Clamp01((y - (surface - .14f)) / .14f);
                    float current = Mathf.Pow(.5f + .5f * Mathf.Sin(x * Mathf.PI * 14f + y * 8f), 3f) * .22f * y;
                    float rightTaper = x > .96f ? Mathf.Clamp01((1f - x) / .04f) : 1f;
                    Color deep = new Color(.025f, .14f, .22f, .72f);
                    Color mid = new Color(.08f, .34f, .44f, .80f);
                    Color crest = new Color(.68f, .97f, 1f, .92f);
                    Color c = Color.Lerp(deep, mid, Mathf.Clamp01(y * 1.15f));
                    c = Color.Lerp(c, crest, foam * .85f + current);
                    if (y > surface - .028f) c = Color.Lerp(c, Color.white, .72f);
                    c.a *= rightTaper;
                    return c;
                });
                var waterfallTex = MakeMask(128, (u, v) =>
                {
                    float x = (u + 1f) * .5f, y = (v + 1f) * .5f;
                    // Organic curved waterfall stream that widens slightly as it plunges into the abyss
                    float center = .56f - (1f - y) * .12f;
                    float halfW = .28f + (1f - y) * .14f + Mathf.Sin(y * 16f) * .03f;
                    float dist = Mathf.Abs(x - center) / Mathf.Max(.05f, halfW);
                    if (dist >= 1f) return Color.clear;
                    float edge = Mathf.SmoothStep(1f, .18f, dist);
                    float streak1 = Mathf.Pow(.5f + .5f * Mathf.Sin(x * 46f + y * 9f), 2.5f);
                    float streak2 = Mathf.Pow(.5f + .5f * Mathf.Sin(x * 78f - y * 14f), 3f);
                    float topLip = Mathf.SmoothStep(1f, .86f, y);
                    float botFade = Mathf.SmoothStep(0f, .24f, y);
                    Color baseCol = Color.Lerp(new Color(.12f, .46f, .58f, .68f), new Color(.78f, .98f, 1f, .92f), streak1 * .65f + streak2 * .45f);
                    if (y > .86f) baseCol = Color.Lerp(baseCol, Color.white, (1f - topLip) * .65f);
                    baseCol.a *= edge * botFade;
                    return baseCol;
                });
                var sprayTex = MakeMask(64, (u, v) =>
                {
                    float d = Mathf.Sqrt(u * u + v * v);
                    if (d >= 1f) return Color.clear;
                    float a = Mathf.Pow(1f - d, 1.8f) * .62f;
                    return new Color(.75f, .97f, 1f, a);
                });
                foreach (var w in data.Waters)
                {
                    waterLayers.Add(Draw("Shimmering river", waterTex, new Vector2(w.X, w.Y), new Vector2(w.W, w.H), 14));
                    float leftX = w.X - w.W * .5f;
                    float topY = w.Y + w.H * .5f;
                    float fallH = 8.6f;
                    // Cascading waterfall pouring off the left cliff lip straight down into the abyss
                    var fallA = Draw("Abyss waterfall main", waterfallTex, new Vector2(leftX - .55f, topY - fallH * .5f - .15f), new Vector2(2.6f, fallH), 13);
                    waterfallLayers.Add(fallA); waterfallOrigins.Add(fallA.transform.position);
                    var fallB = Draw("Abyss waterfall foam", waterfallTex, new Vector2(leftX - .72f, topY - fallH * .5f - .45f), new Vector2(2.1f, fallH * .92f), 15);
                    fallB.color = new Color(.88f, .99f, 1f, .68f);
                    waterfallLayers.Add(fallB); waterfallOrigins.Add(fallB.transform.position);
                    // Mist plumes at the spill lip and deep abyss plunge
                    var lipSpray = Draw("Waterfall lip spray", sprayTex, new Vector2(leftX - .15f, topY - .35f), new Vector2(2.4f, 1.4f), 16);
                    waterLayers.Add(lipSpray);
                    var abyssSpray = Draw("Waterfall abyss mist", sprayTex, new Vector2(leftX - .95f, topY - fallH + 1.1f), new Vector2(4.6f, 2.6f), 16);
                    waterLayers.Add(abyssSpray);
                }
            }

            // Hand-inked gothic wrought-iron & crimson briar thorn hazards (pogo-able!)
            if (data.Hazards != null && data.Hazards.Length > 0)
            {
                var spike = MakeMask(256, (u, v) =>
                {
                    float x = (u + 1f) * .5f, y = (v + 1f) * .5f;
                    Color ink = new Color(.03f, .012f, .035f, 1f);
                    Color ironDark = new Color(.11f, .065f, .12f, 1f);
                    Color ironMid = new Color(.28f, .15f, .24f, 1f);
                    Color crimsonDark = new Color(.48f, .06f, .15f, 1f);
                    Color crimsonBright = new Color(.98f, .24f, .38f, 1f);
                    Color rimLight = new Color(1f, .86f, .90f, 1f);

                    // 5 varied asymmetric curved gothic blades per tile (seamless horizontal repeat)
                    float[] centers = { .10f, .30f, .51f, .72f, .91f };
                    float[] heights = { .84f, .96f, .76f, .94f, .82f };
                    float[] leans   = { -.035f, .028f, -.022f, .032f, -.018f };
                    float[] widths  = { .095f, .108f, .088f, .104f, .092f };

                    // Back row of darker smaller thorns for depth
                    bool inBack = false;
                    float backH = 0f;
                    for (int i = 0; i < 5; i++)
                    {
                        float bx = Mathf.Repeat(centers[i] + .10f, 1f);
                        float dx = Mathf.DeltaAngle(x * 360f, bx * 360f) / 360f;
                        float h = .58f + (i % 2) * .12f;
                        if (y < h)
                        {
                            float t = y / h;
                            float w = (1f - Mathf.Pow(t, .80f)) * .078f;
                            if (Mathf.Abs(dx) < w) { inBack = true; backH = t; break; }
                        }
                    }

                    // Front row of bold hand-inked gothic spikes with metallic bevel & blood-crimson tips
                    for (int i = 0; i < 5; i++)
                    {
                        float h = heights[i];
                        if (y > h) continue;
                        float t = y / h;
                        float curveX = centers[i] + leans[i] * t * t;
                        float dx = Mathf.DeltaAngle(curveX * 360f, x * 360f) / 360f;
                        // Concave sword-like taper with subtle thorny barb notch at mid-height
                        float barb = (t > .34f && t < .44f) ? Mathf.Sin((t - .34f) / .10f * Mathf.PI) * .022f : 0f;
                        float halfW = Mathf.Pow(1f - t, 1.18f) * widths[i] + barb + .004f;
                        float adx = Mathf.Abs(dx);
                        if (adx <= halfW)
                        {
                            float outline = .018f;
                            if (adx > halfW - outline || t > .96f) return ink;
                            // Faceted blade shading: dark left facet, bright crimson-steel right bevel
                            float facet = dx / Mathf.Max(.005f, halfW);
                            Color baseBlade = facet < 0f
                                ? Color.Lerp(ironDark, crimsonDark, Mathf.SmoothStep(.28f, .88f, t))
                                : Color.Lerp(ironMid, crimsonBright, Mathf.SmoothStep(.22f, .82f, t));
                            // Crisp center ridge & razor specular highlight on right edge
                            float ridge = Mathf.Clamp01(1f - Mathf.Abs(facet) * 4.5f) * .28f;
                            float spec = facet > .52f ? Mathf.SmoothStep(.52f, .82f, facet) * (.35f + .55f * t) : 0f;
                            Color c = Color.Lerp(baseBlade, rimLight, Mathf.Clamp01(ridge + spec));
                            return c;
                        }
                    }

                    // Wrought-iron base rail with rivets & thorny briar vine
                    if (y < .17f)
                    {
                        if (y > .145f) return ink;
                        float rivet = Mathf.Abs(Mathf.Repeat(x * 5f, 1f) - .5f);
                        bool isRivet = rivet < .09f && Mathf.Abs(y - .085f) < .032f;
                        if (isRivet) return Color.Lerp(ironMid, rimLight, .45f);
                        return Color.Lerp(ink, ironDark, Mathf.Clamp01(y / .14f));
                    }

                    // Intertwined dark briar vine arcing between spikes near the base
                    float vineY = .20f + Mathf.Sin(x * Mathf.PI * 6f) * .055f;
                    if (Mathf.Abs(y - vineY) < .024f) return ink;
                    if (Mathf.Abs(y - vineY) < .014f) return crimsonDark;

                    if (inBack) return Color.Lerp(ink, new Color(.22f, .05f, .11f, .94f), backH * .65f);
                    return Color.clear;
                });
                spike.texture.wrapMode = TextureWrapMode.Repeat;
                foreach (var h in data.Hazards)
                {
                    float tileW = 1.85f;
                    float visualH = Mathf.Max(h.H * 1.45f, .76f);
                    var sr = Draw("Thorn hazard", spike, new Vector2(h.X, h.Y + (visualH - h.H) * .35f), new Vector2(tileW, visualH), 5);
                    sr.drawMode = SpriteDrawMode.Tiled;
                    sr.size = new Vector2(Mathf.Max(1f, h.W / tileW), 1f);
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
                var nodeSprite = MakeCrystalClusterSprite(pal, 128, true);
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

            // Hand-inked gothic Rest Shrine lantern pedestal & spirit flame
            if (data.ShrinePos.HasValue)
            {
                Vector2 sp = data.ShrinePos.Value;
                var shrineSprite = MakeMask(128, (u, v) =>
                {
                    float ax = Mathf.Abs(u), y = (v + 1f) * .5f;
                    Color ink = new Color(.03f, .016f, .042f, 1f);
                    Color stoneDark = Color.Lerp(pal.StoneBase, ink, .32f);
                    Color stoneRim = Color.Lerp(pal.StoneRim, Color.white, .18f);
                    // Stepped stone plinth
                    bool plinth1 = y < .09f && ax < .52f;
                    bool plinth2 = y >= .09f && y < .17f && ax < .40f;
                    // Gothic arch pillars & pointed canopy roof
                    bool pillars = y >= .17f && y < .62f && ax > .18f && ax < .32f;
                    float roofT = Mathf.Clamp01((y - .60f) / .34f);
                    float roofW = (1f - Mathf.Pow(roofT, .85f)) * .44f;
                    bool roof = y >= .60f && y < .94f && ax <= roofW;
                    // Hollow inner arch niche
                    bool niche = y >= .22f && y < .60f && ax <= .18f;
                    if (plinth1 || plinth2 || pillars || roof)
                    {
                        float maxW = plinth1 ? .52f : plinth2 ? .40f : roof ? roofW : .32f;
                        bool edge = ax > maxW - .035f || (pillars && ax < .21f) || (roof && roofT > .92f) || (plinth1 && y < .025f);
                        if (edge) return ink;
                        return u > 0 ? Color.Lerp(stoneDark, stoneRim, .55f) : stoneDark;
                    }
                    if (niche) return new Color(.06f, .03f, .08f, .78f);
                    return Color.clear;
                });
                var flameSprite = MakeMask(64, (u, v) =>
                {
                    float y = (v + 1f) * .5f;
                    float w = Mathf.Sin(Mathf.Clamp01(y) * Mathf.PI) * (1f - y * .45f) * .52f;
                    float d = Mathf.Abs(u) / Mathf.Max(.01f, w);
                    if (y < .06f || y > .96f || d > 1f) return Color.clear;
                    Color c = Color.Lerp(Color.white, new Color(1f, .46f, .58f), Mathf.Clamp01(d * .85f + (1f - y) * .25f));
                    c.a = Mathf.Clamp01((1f - d) * 1.4f);
                    return c;
                });
                var halo = Draw("Shrine aura", glowSprite, sp + Vector2.up * 1.0f, new Vector2(4.8f, 4.8f), -6);
                halo.color = new Color(pal.LightTint.r, pal.LightTint.g, pal.LightTint.b, .36f);
                flickerLights.Add(new FlickerLight { sr = halo, baseAlpha = .36f, baseScale = 4.8f, phase = sp.x * .7f });
                shrineBeacon = Draw("Rest Shrine", shrineSprite, sp + Vector2.up * 1.15f, new Vector2(2.3f, 2.3f), 3);
                shrineBeacon.color = new Color(1f, .96f, .94f);
                shrineFlame = Draw("Shrine flame", flameSprite, sp + Vector2.up * .92f, new Vector2(.58f, .78f), 4);
                shrineFlame.color = new Color(1f, .76f, .82f, .85f);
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
                            swayingProps.Add(tuft);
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

            // Tattered hand-inked gothic heraldic banner
            var bannerSprite = MakeMask(128, (u, v) =>
            {
                float x = Mathf.Abs(u), y = (v + 1f) * .5f;
                Color ink = new Color(.035f, .02f, .05f, 1f);
                // Top wrought-iron crossbar & finials
                if (y > .90f && y < .96f && x < .62f)
                    return (x > .55f || y > .945f || y < .915f) ? ink : new Color(.30f, .24f, .34f, 1f);
                // Swallowtail & ragged hem at bottom
                float hem = .16f + (1f - x / .46f) * .16f + Mathf.Sin(u * 26f) * .025f;
                if (x > .46f || y > .91f || y < hem) return Color.clear;
                // Bold ink outline & gold/rose inner border trim
                if (x > .42f || y < hem + .03f) return ink;
                Color cloth = Color.Lerp(pal.StoneBase * 1.15f, pal.MossAccent, .52f);
                // Vertical drapery folds
                cloth *= .82f + .18f * Mathf.Sin(u * 22f);
                if (x > .35f && x < .385f) cloth = Color.Lerp(cloth, pal.LightTint, .65f);
                // Central Eclipse crescent emblem
                float er = Mathf.Sqrt(u * u + (y - .58f) * (y - .58f) * 2.1f);
                float eCut = Mathf.Sqrt((u - .05f) * (u - .05f) + (y - .60f) * (y - .60f) * 2.1f);
                if (er < .16f && eCut > .12f) cloth = Color.Lerp(pal.LightTint, Color.white, .55f);
                cloth.a = .92f;
                return cloth;
            });

            // Craggy multi-spike hand-inked gothic stalactite cluster
            var stalactiteSprite = MakeMask(128, (u, v) =>
            {
                float y = (v + 1f) * .5f; // y = 1 is ceiling top, y = 0 is hanging tip
                Color ink = new Color(.03f, .018f, .04f, 1f);
                float[] sx = { -.36f, .04f, .42f };
                float[] len = { .62f, .94f, .54f };
                float[] wid = { .22f, .28f, .19f };
                for (int i = 0; i < 3; i++)
                {
                    float t = 1f - y; // 0 at ceiling, 1 at bottom
                    if (t > len[i]) continue;
                    float f = t / len[i];
                    float jag = Mathf.Sin(f * 18f + i * 2.1f) * .025f * (1f - f);
                    float hw = (1f - Mathf.Pow(f, .88f)) * wid[i] + jag;
                    float dx = u - sx[i];
                    if (Mathf.Abs(dx) <= hw)
                    {
                        if (Mathf.Abs(dx) > hw - .032f || f > .94f) return ink;
                        float facet = dx / Mathf.Max(.02f, hw);
                        Color stone = facet < 0f ? pal.StoneBase * .65f : Color.Lerp(pal.StoneBase, pal.StoneRim, .42f * (1f - f));
                        return new Color(stone.r, stone.g, stone.b, .96f);
                    }
                }
                return Color.clear;
            });

            // Ornate hand-inked wrought-iron gothic lamp post
            var lampPostSprite = MakeMask(128, (u, v) =>
            {
                float x = Mathf.Abs(u), y = (v + 1f) * .5f;
                Color ink = new Color(.025f, .015f, .035f, 1f);
                Color iron = new Color(.14f, .10f, .18f, 1f);
                Color rim = new Color(.44f, .36f, .52f, 1f);
                // Fluted stepped base
                bool baseFoot = (y < .07f && x < .28f) || (y < .13f && x < .16f);
                // Tapered pole with decorative collars
                float poleW = Mathf.Lerp(.058f, .036f, y);
                bool collar = (Mathf.Abs(y - .26f) < .022f || Mathf.Abs(y - .72f) < .022f) && x < .085f;
                bool pole = y < .88f && (x < poleW || collar);
                // Arched scrollwork bracket arm
                float armT = Mathf.Clamp01((u + .03f) / .38f);
                float armY = .85f + Mathf.Sin(armT * Mathf.PI) * .085f;
                bool hook = u >= -.03f && u <= .36f && Mathf.Abs(y - armY) < .026f;
                // Pointed gothic lantern housing + warm glowing core
                float lx = Mathf.Abs(u - .30f);
                bool roof = y >= .78f && y <= .86f && lx < (1f - (y - .78f) / .08f) * .13f;
                bool glass = y >= .63f && y < .78f && lx < Mathf.Lerp(.085f, .115f, (y - .63f) / .15f);
                if (glass)
                {
                    if (lx > .082f || y < .65f) return ink;
                    float core = 1f - Mathf.Clamp01(lx / .085f);
                    return Color.Lerp(pal.LightTint, Color.white, .45f + core * .50f);
                }
                if (roof || baseFoot || pole || hook)
                {
                    bool edge = (pole && x > poleW - .015f && !collar) || (baseFoot && y > .055f && x > .16f);
                    return edge ? rim : Color.Lerp(ink, iron, u > 0 ? .65f : .25f);
                }
                return Color.clear;
            });

            // Hand-inked carved gothic iron & stone Shrine Bench
            var benchSprite = MakeMask(128, (u, v) =>
            {
                float x = Mathf.Abs(u), y = (v + 1f) * .5f;
                Color ink = new Color(.03f, .018f, .04f, 1f);
                bool legs = y < .36f && (Mathf.Abs(x - .72f) < .065f || Mathf.Abs(x - .36f) < .042f);
                bool seat = y >= .33f && y <= .44f && x < .86f;
                bool arm = y >= .44f && y <= .56f && x > .70f && x < .84f;
                // Arched gothic filigree backrest
                float archH = .82f - x * x * .26f;
                bool backFrame = y >= .44f && y <= archH && x < .74f && (y > archH - .065f || x > .66f);
                bool backBars = y >= .44f && y <= archH && x < .66f && (Mathf.Abs(Mathf.Repeat(u * 4.5f + 4.5f, 1f) - .5f) < .10f);
                if (legs || seat || arm || backFrame || backBars)
                {
                    bool isOutline = (seat && (y > .42f || y < .345f || x > .83f)) || (backFrame && y > archH - .022f);
                    if (isOutline) return ink;
                    Color body = Color.Lerp(pal.StoneBase * .75f, pal.StoneRim, seat ? .58f : .30f);
                    if (seat && y > .395f) body = Color.Lerp(body, Color.white, .16f);
                    return new Color(body.r, body.g, body.b, .98f);
                }
                return Color.clear;
            });

            // Hand-inked faceted biome crystal cluster prop
            var crystalSprite = MakeCrystalClusterSprite(pal, 128, false);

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
                            var glow = Draw("Lantern glow", glowSprite, pos, new Vector2(p.W * 4.6f, p.W * 4.6f), -6);
                            glow.color = new Color(pal.LightTint.r, pal.LightTint.g, pal.LightTint.b, .38f);
                            flickerLights.Add(new FlickerLight { sr = glow, baseAlpha = .38f, baseScale = p.W * 4.6f, phase = pos.x * 1.3f });
                            var core = Draw("Lantern core", glowSprite, pos, new Vector2(.55f, .65f), 2);
                            core.color = Color.Lerp(pal.LightTint, Color.white, .65f);
                            break;
                        case PropKind.LampPost:
                            if (propLampSprite)
                            {
                                Draw("Gothic lamppost", propLampSprite, pos, new Vector2(p.H * 1.15f, p.H * 1.15f), -2).color = BiomePropTint(pal, 1.25f);
                                var lGlow = Draw("Lamp halo", glowSprite, pos + new Vector2(.34f, p.H * .72f), new Vector2(4.6f, 4.6f), -6);
                                lGlow.color = new Color(pal.LightTint.r, pal.LightTint.g, pal.LightTint.b, .40f);
                                flickerLights.Add(new FlickerLight { sr = lGlow, baseAlpha = .40f, baseScale = 4.6f, phase = pos.x * .9f });
                            }
                            else
                            {
                                Draw("Gothic lamppost", lampPostSprite, pos + Vector2.up * (p.H * .5f), new Vector2(p.W * 1.4f, p.H), -2);
                                var lGlow = Draw("Lamp halo", glowSprite, pos + new Vector2(.28f, p.H * .75f), new Vector2(4.4f, 4.4f), -6);
                                lGlow.color = new Color(pal.LightTint.r, pal.LightTint.g, pal.LightTint.b, .38f);
                                flickerLights.Add(new FlickerLight { sr = lGlow, baseAlpha = .38f, baseScale = 4.4f, phase = pos.x * .9f });
                            }
                            // Soft warm candlelight pool bouncing on the stone floor beneath each lamp post
                            var pool = Draw("Lamp floor reflection", glowSprite, pos + new Vector2(.28f, .08f), new Vector2(3.6f, .62f), -1);
                            pool.color = new Color(pal.LightTint.r, pal.LightTint.g, pal.LightTint.b, .22f);
                            break;
                        case PropKind.Bench:
                            if (propBenchSprite)
                                Draw("Shrine bench", propBenchSprite, pos, new Vector2(p.W * 1.35f, p.W * 1.35f), -1).color = BiomePropTint(pal, 1.05f);
                            else
                                Draw("Shrine bench", benchSprite, pos + Vector2.up * (p.H * .48f), new Vector2(p.W, p.H), -1);
                            break;
                        case PropKind.CrystalCluster:
                            var cGlow = Draw("Crystal glow", glowSprite, pos + Vector2.up * (p.H * .45f), new Vector2(p.W * 2.8f, p.H * 2.8f), -6);
                            cGlow.color = new Color(pal.MossAccent.r, pal.MossAccent.g, pal.MossAccent.b, .32f);
                            flickerLights.Add(new FlickerLight { sr = cGlow, baseAlpha = .32f, baseScale = p.W * 2.8f, phase = pos.x * 1.7f });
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

            // Optimized atmospheric crimson mist (sương đỏ) & black ground fog (sương đen) with reduced GPU fill-rate overdraw
            var crimsonFog = MakeMask(64, (u, v) =>
            {
                float a = Mathf.Pow(Mathf.Clamp01(1f - Mathf.Abs(v)), 2.2f) * Mathf.Clamp01(1f - Mathf.Abs(u));
                float wisps = .42f + .58f * Mathf.PerlinNoise(u * 3.4f + 7f, v * 2.4f + 5f);
                return new Color(pal.FogTint.r, pal.FogTint.g, pal.FogTint.b, a * wisps * Mathf.Max(.36f, pal.FogTint.a));
            });
            var darkFog = MakeMask(64, (u, v) =>
            {
                float a = Mathf.Pow(Mathf.Clamp01(1f - Mathf.Abs(v)), 2.0f) * Mathf.Clamp01(1f - Mathf.Abs(u));
                float wisps = .45f + .55f * Mathf.PerlinNoise(u * 2.8f + 13f, v * 2.2f + 9f);
                return new Color(.02f, .005f, .012f, a * wisps * .58f);
            });
            for (float x = b.xMin + 4f; x <= b.xMax + 4f; x += 17.5f)
            {
                Vector2 darkPos = new Vector2(x, b.yMin + 3.0f + Mathf.Abs(Mathf.Sin(x * .4f)) * 2.2f);
                fogOrigins.Add(darkPos);
                fogLayers.Add(Draw("Black ground fog", darkFog, darkPos, new Vector2(18f, 4.8f), 6));

                Vector2 redPos = new Vector2(x + 7f, b.yMin + 6.8f + Mathf.Abs(Mathf.Cos(x * .35f)) * 3.8f);
                fogOrigins.Add(redPos);
                fogLayers.Add(Draw("Crimson blood mist", crimsonFog, redPos, new Vector2(19f, 4.6f), -10));
            }

            // Tailored biome atmospheric particles (blood-moon petals, aqueduct cave-rain, lunar starlight, village fireflies)
            var random = new System.Random(data.Id * 271);
            int moteCount = data.Biome == BiomeKind.DrownedAqueduct ? 34 : 28;
            for (int i = 0; i < moteCount; i++)
            {
                Vector2 p = new Vector2(
                    Mathf.Lerp(b.xMin, b.xMax, (float)random.NextDouble()),
                    Mathf.Lerp(b.yMin + 1f, b.yMax - 1f, (float)random.NextDouble()));
                float size = .08f + (float)random.NextDouble() * .15f;
                dustOrigins.Add(p);
                Vector2 dims = data.Biome == BiomeKind.DrownedAqueduct ? new Vector2(.032f, .42f)
                    : data.Biome == BiomeKind.CrimsonHollows ? new Vector2(size * 1.55f, size * .72f)
                    : new Vector2(size, size);
                var mote = Draw("Ambient mote", glowSprite, p, dims, 15);
                if (data.Biome == BiomeKind.DrownedAqueduct)
                {
                    mote.transform.rotation = Quaternion.Euler(0, 0, -14f);
                    mote.color = new Color(.62f, .92f, 1f, .48f);
                }
                else if (data.Biome == BiomeKind.HavenVillage)
                    mote.color = new Color(1f, .86f, .42f, .78f);
                else if (data.Biome == BiomeKind.SilentSpire || data.Biome == BiomeKind.BellSanctum)
                    mote.color = Color.Lerp(pal.LightTint, Color.white, .45f);
                else
                    mote.color = i % 3 != 0 ? Color.Lerp(pal.LightTint, new Color(1f, .22f, .34f), .58f) : new Color(.14f, .04f, .09f, .78f);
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
            bool isRain = CurrentRoom != null && CurrentRoom.Biome == BiomeKind.DrownedAqueduct;
            bool isPetals = CurrentRoom != null && CurrentRoom.Biome == BiomeKind.CrimsonHollows;
            for (int i = 0; i < driftingDust.Count; i++)
            {
                var sr = driftingDust[i];
                if (!sr) continue;
                float phase = t * .45f + i * 1.7f;
                if (isRain)
                {
                    float fall = Mathf.Repeat(t * 6.5f + i * 1.37f, 12f);
                    sr.transform.position = dustOrigins[i] + new Vector2(-fall * .24f, 6f - fall);
                    var c = sr.color; c.a = .25f + .32f * Mathf.Sin(fall / 12f * Mathf.PI); sr.color = c;
                }
                else if (isPetals)
                {
                    sr.transform.position = dustOrigins[i] + new Vector2(Mathf.Sin(phase * 1.1f) * .95f, Mathf.Cos(phase * .65f) * .55f);
                    sr.transform.rotation = Quaternion.Euler(0, 0, Mathf.Sin(phase * 2.2f) * 32f);
                    var c = sr.color; c.a = .36f + .34f * Mathf.Sin(phase); sr.color = c;
                }
                else
                {
                    sr.transform.position = dustOrigins[i] + new Vector2(Mathf.Sin(phase) * .62f, Mathf.Cos(phase * .75f) * .42f);
                    var c = sr.color; c.a = .32f + .34f * Mathf.Sin(phase * 1.4f); sr.color = c;
                }
            }
            for (int i = 0; i < flickerLights.Count; i++)
            {
                var fl = flickerLights[i];
                if (!fl.sr) continue;
                float f = .88f + .08f * Mathf.Sin(t * 5.2f + fl.phase) + .04f * Mathf.Sin(t * 13.7f + fl.phase * 2.1f);
                var c = fl.sr.color; c.a = fl.baseAlpha * f; fl.sr.color = c;
                float sc = fl.baseScale * (.96f + .05f * f);
                fl.sr.transform.localScale = new Vector3(sc, sc, 1f);
            }
            for (int i = 0; i < swayingProps.Count; i++)
            {
                var sr = swayingProps[i];
                if (sr) sr.transform.rotation = Quaternion.Euler(0, 0, Mathf.Sin(t * 1.25f + i * 1.3f) * 2.8f);
            }
            for (int i = 0; i < waterLayers.Count; i++)
            {
                var w = waterLayers[i];
                if (!w) continue;
                var wc = w.color;
                wc.a = .84f + .12f * Mathf.Sin(t * 2.8f + i * 1.5f);
                w.color = wc;
            }
            for (int i = 0; i < waterfallLayers.Count; i++)
            {
                var wf = waterfallLayers[i];
                if (!wf) continue;
                float cycle = Mathf.Repeat(t * (2.6f + (i % 2) * .9f) + i * .37f, 1f);
                wf.transform.position = waterfallOrigins[i] + Vector3.down * (cycle * .38f);
                var c = wf.color;
                c.a = (.68f + .24f * Mathf.Sin(t * 6.5f + i * 2.1f)) * (1f - cycle * .18f);
                wf.color = c;
            }
            if (shrineFlame)
            {
                float pulse = 1f + .12f * Mathf.Sin(t * 7.5f) + .05f * Mathf.Sin(t * 16f);
                shrineFlame.transform.localScale = new Vector3(.58f * pulse, .78f * (2f - pulse * .88f), 1f);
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
            if (sharedLayerCache.TryGetValue(name, out var cached) && cached) return cached;
            var bytes = Resources.Load<TextAsset>("Eclipse/" + name);
            if (!bytes) return null;
            var t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            if (!ImageConversion.LoadImage(t, bytes.bytes, false)) { Destroy(t); return null; }
            t.filterMode = FilterMode.Bilinear;
            t.wrapMode = TextureWrapMode.Clamp;
            sharedLayerCache[name] = t;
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

        Sprite MakeCrystalClusterSprite(BiomePalette pal, int size, bool brightCore)
        {
            // 5 faceted hexagonal-tipped crystal spires with bold ink outlines and cel-shaded specular ridges
            return MakeMask(size, (u, v) =>
            {
                float y = (v + 1f) * .5f;
                if (y < .03f) return Color.clear;
                Color ink = new Color(.035f, .016f, .055f, 1f);
                Color baseTint = brightCore ? Color.Lerp(pal.MossAccent, new Color(.98f, .36f, .62f), .45f) : pal.MossAccent;
                Color darkFacet = Color.Lerp(pal.StoneBase, baseTint, .45f);
                Color midFacet = Color.Lerp(baseTint, Color.white, .26f);
                Color brightFacet = Color.Lerp(baseTint, Color.white, .76f);

                float[] rx = { -.36f,  .38f, -.18f,  .22f,  .01f };
                float[] ln = { -.30f,  .28f, -.16f,  .15f,  .03f };
                float[] ht = {  .46f,  .44f,  .70f,  .66f,  .93f };
                float[] hw = {  .11f,  .11f,  .14f,  .135f, .165f };

                Color result = Color.clear;
                for (int i = 0; i < 5; i++)
                {
                    float h = ht[i];
                    if (y > h) continue;
                    float t = y / h;
                    float cx = rx[i] + ln[i] * t;
                    float w = t < .74f
                        ? hw[i] * Mathf.Lerp(.82f, 1.0f, t / .74f)
                        : hw[i] * Mathf.Clamp01((1f - t) / .26f);
                    float dx = u - cx;
                    float adx = Mathf.Abs(dx);
                    if (adx <= w)
                    {
                        float outline = .026f;
                        if (adx > w - outline || (t > .74f && t > .96f))
                            result = ink;
                        else
                        {
                            float f = dx / Mathf.Max(.01f, w);
                            Color col = f < -.18f ? darkFacet
                                      : f <  .32f ? Color.Lerp(midFacet, brightFacet, t * .45f)
                                                  : Color.Lerp(brightFacet, Color.white, .32f + t * .48f);
                            if (Mathf.Abs(f - .32f) < .07f && t > .20f && t < .82f) col = Color.white;
                            col.a = .96f;
                            result = col;
                        }
                    }
                }

                float mound = Mathf.Sqrt((u * 1.15f) * (u * 1.15f) + ((y - .03f) * 3.8f) * ((y - .03f) * 3.8f));
                if (mound < .56f && y < .17f)
                {
                    if (mound > .49f) return ink;
                    return Color.Lerp(ink, pal.StoneBase * 1.1f, Mathf.Clamp01(1f - mound / .56f));
                }
                return result;
            });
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
