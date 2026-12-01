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

        readonly List<ChestView> chests = new List<ChestView>();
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
        }

        void BuildBackdropAndParallax(RoomData data)
        {
            var pal = data.Palette;
            var b = data.Bounds;

            // 1. Atmospheric gradient backdrop
            var skyGrad = MakeMask(256, (u, v) =>
            {
                float t = Mathf.Clamp01((v + 1f) * .5f);
                float horizonGlow = Mathf.Exp(-Mathf.Pow((t - .35f) * 2.4f, 2f));
                Color c = Color.Lerp(pal.SkyHorizon, pal.SkyTop, Mathf.SmoothStep(.15f, .95f, t));
                c = Color.Lerp(c, pal.LightTint, horizonGlow * .14f);
                c.a = 1f;
                return c;
            });
            Draw("Sky gradient", skyGrad, b.center, new Vector2(b.width + 36f, b.height + 26f), -42);

            // 2. Existing HD painted panorama (if available) with calm parallax
            var painting = LoadLayer(pal.PanoramaName);
            if (painting)
            {
                var bg = Sprite.Create(painting, new Rect(0, 0, painting.width, painting.height), new Vector2(.5f, .5f), painting.width, 0, SpriteMeshType.FullRect);
                ownedSprites.Add(bg);
                skyAspect = (float)painting.width / painting.height;
                var sr = Draw("Painted panorama", bg, b.center, Vector2.one, -40);
                sr.color = Color.Lerp(Color.white, pal.SkyHorizon, .22f);
                skyLayer = sr.transform;
                UpdatePanorama();
            }

            // 3. Far Parallax Layer (0.18x) — distant gothic arches / spires
            farLayer = new GameObject("Far parallax layer").transform;
            farLayer.SetParent(transform, false);
            var farArch = MakeMask(256, (u, v) =>
            {
                float x = (u + 1f) * .5f, y = (v + 1f) * .5f;
                float cell = Mathf.Repeat(x * 3f, 1f) - .5f;
                bool arch = y < .52f ? Mathf.Abs(cell) < .26f : Mathf.Sqrt(cell * cell + Mathf.Pow((y - .52f) * 1.7f, 2f)) < .26f;
                float roof = .86f + Mathf.Sin(x * 31f) * .03f;
                bool body = y < roof && !arch;
                float fade = Mathf.SmoothStep(0f, 1f, y * 1.3f);
                Color c = Color.Lerp(pal.SkyTop, pal.SkyHorizon, .45f);
                return new Color(c.r, c.g, c.b, body ? .42f * fade : 0f);
            });
            for (float x = b.xMin - 12f; x <= b.xMax + 12f; x += 22f)
            {
                var sr = Draw("Far spire arcade", farArch, new Vector2(x, b.yMin + b.height * .48f), new Vector2(22f, b.height * .95f), -30);
                sr.transform.SetParent(farLayer, true);
            }

            // 4. Midground Parallax Layer (0.36x) — gothic colonnades / ruined pillars
            midLayer = new GameObject("Midground parallax layer").transform;
            midLayer.SetParent(transform, false);
            var midCol = MakeMask(128, (u, v) =>
            {
                float x = Mathf.Abs(u), y = (v + 1f) * .5f;
                float w = y < .12f || y > .88f ? .42f : .26f + Mathf.Sin(y * 18f) * .02f;
                bool body = x < w;
                float shade = Mathf.Lerp(.65f, 1f, 1f - x / Mathf.Max(.05f, w));
                Color c = pal.StoneBase * .85f * shade;
                return new Color(c.r, c.g, c.b, body ? .62f : 0f);
            });
            for (float x = b.xMin - 8f; x <= b.xMax + 8f; x += 11f)
            {
                var sr = Draw("Midground pillar", midCol, new Vector2(x, b.center.y), new Vector2(3.6f, b.height * 1.15f), -20);
                sr.transform.SetParent(midLayer, true);
            }

            // 5. Near Foreground Parallax Layer (1.14x) — dark silhouettes framing the world
            foreLayer = new GameObject("Foreground parallax layer").transform;
            foreLayer.SetParent(transform, false);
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
                    var plat = Draw("Moving platform", stoneSprite, new Vector2(mp.X, mp.Y), new Vector2(mp.W, mp.H), -3);
                    plat.color = Color.Lerp(pal.StoneRim, pal.MossAccent, .35f);
                    plat.gameObject.layer = 0;
                    plat.gameObject.AddComponent<BoxCollider2D>().size = Vector2.one;
                    plat.gameObject.AddComponent<EclipseMovingPlatform>().Setup(mp.Span, mp.Period);
                }
            }

            // Crumbling floors
            if (data.CrumblingFloors != null)
            {
                foreach (var cf in data.CrumblingFloors)
                {
                    var tread = Draw("Crumbling stone", stoneSprite, new Vector2(cf.X, cf.Y), new Vector2(cf.W, cf.H), -3);
                    tread.color = Color.Lerp(pal.StoneRim, new Color(1f, .72f, .62f), .28f);
                    tread.gameObject.layer = 0;
                    tread.gameObject.AddComponent<BoxCollider2D>().size = Vector2.one;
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

            // Shrine / Bench beacon
            if (data.ShrinePos.HasValue)
            {
                Vector2 sp = data.ShrinePos.Value;
                var halo = Draw("Shrine aura", glowSprite, sp + Vector2.up * .85f, new Vector2(4.4f, 4.4f), -6);
                halo.color = new Color(pal.LightTint.r, pal.LightTint.g, pal.LightTint.b, .34f);
                shrineBeacon = Draw("Rest Shrine", worldIcons.Get(WorldIcon.Checkpoint), sp + Vector2.up * .75f, new Vector2(1.2f, 1.2f), 4);
                shrineBeacon.color = new Color(1f, .92f, .85f);
            }

            // Exit doorways / seamless arches
            var doorAtlas = LoadLayer("EclipseRuinsDecor");
            Sprite archSprite = null;
            if (doorAtlas && doorAtlas.width == 1024 && doorAtlas.height == 512)
            {
                archSprite = Sprite.Create(doorAtlas, new Rect(0, 256, 256, 256), new Vector2(.5f, 16f / 256f), 256, 0, SpriteMeshType.FullRect);
                ownedSprites.Add(archSprite);
            }
            if (data.Exits != null)
            {
                foreach (var ex in data.Exits)
                {
                    Vector2 basePos = new Vector2(ex.Position.x, ex.Position.y - 1.4f);
                    if (archSprite)
                        Draw("Passage arch " + ex.Label, archSprite, basePos, new Vector2(2.6f, 3.4f), -6).color = Color.Lerp(Color.white, pal.StoneRim, .35f);
                    var portalGlow = Draw("Passage glow", glowSprite, ex.Position, new Vector2(2.6f, 3.6f), -7);
                    portalGlow.color = new Color(pal.LightTint.r, pal.LightTint.g, pal.LightTint.b, .28f);
                }
            }
        }

        void BuildSlab(BoxDef s)
        {
            Vector2 center = new Vector2(s.X, s.Y);
            var masonry = Draw(s.Label, stoneSprite, center, new Vector2(2.8f, 2.2f), -5);
            masonry.drawMode = SpriteDrawMode.Tiled;
            masonry.size = new Vector2(s.W / 2.8f, s.H / 2.2f);

            Draw(s.Label + " shade", slabShadeSprite, center, new Vector2(s.W, s.H), -4);

            if (s.TopCrust)
            {
                float crustH = Mathf.Min(.36f, s.H * .6f);
                float topY = s.Y + s.H * .5f;
                var crust = Draw(s.Label + " crust", topCrustSprite, new Vector2(s.X, topY - crustH * .38f), new Vector2(2.6f, crustH), -3);
                crust.drawMode = SpriteDrawMode.Tiled;
                crust.size = new Vector2(s.W / 2.6f, 1f);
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
                float beam = Mathf.Pow(Mathf.Clamp01(1f - x), 1.8f);
                float vert = Mathf.SmoothStep(0f, .25f, y) * Mathf.SmoothStep(1f, .75f, y);
                return new Color(pal.LightTint.r, pal.LightTint.g, pal.LightTint.b, beam * vert * pal.LightTint.a);
            });

            var silhouetteSprite = MakeMask(128, (u, v) =>
            {
                float x = Mathf.Abs(u), y = (v + 1f) * .5f;
                float trunk = .28f + (1f - y) * .16f + Mathf.Sin(y * 12f) * .04f;
                bool body = x < trunk;
                return body ? pal.SilhouetteTint : Color.clear;
            });

            var vineSprite = MakeMask(64, (u, v) =>
            {
                float y = (v + 1f) * .5f;
                float sway = Mathf.Sin(y * 14f) * .18f;
                float dist = Mathf.Abs(u - sway);
                float w = .14f * y;
                return dist < w ? pal.SilhouetteTint : Color.clear;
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
                        case PropKind.TreeSilhouette:
                            var tree = Draw("Foreground tree", silhouetteSprite, pos, new Vector2(p.W, p.H), 21);
                            tree.transform.SetParent(foreLayer, true);
                            break;
                        case PropKind.HangingVine:
                            var vine = Draw("Hanging vine", vineSprite, pos, new Vector2(p.W, p.H), 21);
                            vine.transform.SetParent(foreLayer, true);
                            swayingProps.Add(vine);
                            break;
                        case PropKind.Pillar:
                            var pil = Draw("Cathedral pillar", silhouetteSprite, pos, new Vector2(p.W, p.H), -12);
                            pil.color = new Color(pal.StoneBase.r * .9f, pal.StoneBase.g * .9f, pal.StoneBase.b * .9f, .78f);
                            break;
                        case PropKind.Banner:
                            var ban = Draw("Gothic banner", bannerSprite, pos, new Vector2(p.W, p.H), -8);
                            swayingProps.Add(ban);
                            break;
                        case PropKind.Stalactite:
                            Draw("Stalactite", stalactiteSprite, pos, new Vector2(p.W, p.H), -6);
                            break;
                    }
                }
            }

            // Atmospheric drifting mist ribbons
            var fog = MakeMask(128, (u, v) =>
            {
                float a = Mathf.Pow(Mathf.Clamp01(1f - Mathf.Abs(v)), 2.6f) * Mathf.Clamp01(1f - Mathf.Abs(u));
                a *= .5f + .5f * Mathf.PerlinNoise(u * 3f + 7f, v * 2f + 5f);
                return new Color(pal.FogTint.r, pal.FogTint.g, pal.FogTint.b, a * pal.FogTint.a);
            });
            for (float x = b.xMin + 6f; x < b.xMax; x += 14f)
            {
                Vector2 p = new Vector2(x, b.yMin + 4.5f + Mathf.Abs(Mathf.Sin(x)) * 3.5f);
                fogOrigins.Add(p);
                fogLayers.Add(Draw("Atmospheric mist", fog, p, new Vector2(18f, 4.2f), -11));
            }

            // Floating motes / fireflies
            var random = new System.Random(data.Id * 271);
            for (int i = 0; i < 45; i++)
            {
                Vector2 p = new Vector2(
                    Mathf.Lerp(b.xMin, b.xMax, (float)random.NextDouble()),
                    Mathf.Lerp(b.yMin + 1f, b.yMax - 1f, (float)random.NextDouble()));
                float size = .07f + (float)random.NextDouble() * .13f;
                dustOrigins.Add(p);
                var mote = Draw("Ambient mote", glowSprite, p, new Vector2(size, size), 15);
                mote.color = Color.Lerp(pal.LightTint, Color.white, .5f);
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
