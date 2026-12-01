using UnityEngine;

namespace Eclipse
{
    public enum BiomeKind { CrimsonHollows, BellSanctum, DrownedAqueduct, SilentSpire, HavenVillage }
    public enum PropKind { Lantern, Pillar, Banner, TreeSilhouette, HangingVine, LightShaft, Stalactite }

    public sealed class BiomePalette
    {
        public Color SkyTop, SkyHorizon, StoneBase, StoneRim, MossAccent, FogTint, LightTint, SilhouetteTint;
        public string PanoramaName;
    }

    public struct BoxDef
    {
        public float X, Y, W, H;
        public bool TopCrust;
        public string Label;
        public BoxDef(float x, float y, float w, float h, bool topCrust = true, string label = "Stone")
        { X = x; Y = y; W = w; H = h; TopCrust = topCrust; Label = label; }
    }

    public struct HazardDef
    {
        public float X, Y, W, H;
        public HazardDef(float x, float y, float w, float h = 0.55f)
        { X = x; Y = y; W = w; H = h; }
    }

    public struct MovingPlatDef
    {
        public float X, Y, W, H;
        public Vector2 Span;
        public float Period;
        public MovingPlatDef(float x, float y, float w, float h, Vector2 span, float period)
        { X = x; Y = y; W = w; H = h; Span = span; Period = period; }
    }

    public struct CrumbleDef
    {
        public float X, Y, W, H;
        public CrumbleDef(float x, float y, float w = 1.6f, float h = 0.32f)
        { X = x; Y = y; W = w; H = h; }
    }

    public struct WaterDef
    {
        public float X, Y, W, H;
        public WaterDef(float x, float y, float w, float h)
        { X = x; Y = y; W = w; H = h; }
    }

    public struct ExitDef
    {
        public Vector2 Position;
        public Vector2 TriggerSize;
        public int TargetRoom;
        public Vector2 ArrivalPosition;
        public float ArrivalFacing;
        public bool Seamless;
        public string Label;
        public string LockKey; // null, "MoonSeal", "Warden", "AqueductShortcut"
    }

    public struct EnemySpawnDef
    {
        public float X, FloorY, MinX, MaxX;
        public int Variant;
        public EnemySpawnDef(float x, float floorY, float minX, float maxX, int variant)
        { X = x; FloorY = floorY; MinX = minX; MaxX = maxX; Variant = variant; }
    }

    public struct PickupDef
    {
        public EclipseWeapon Weapon;
        public float X, Y;
        public PickupDef(EclipseWeapon weapon, float x, float y)
        { Weapon = weapon; X = x; Y = y; }
    }

    public struct ChestDef
    {
        public int Id;
        public float X, Y;
        public bool NeedsLight;
        public ChestDef(int id, float x, float y, bool needsLight = false)
        { Id = id; X = x; Y = y; NeedsLight = needsLight; }
    }

    public struct PropDef
    {
        public PropKind Kind;
        public float X, Y, W, H;
        public PropDef(PropKind kind, float x, float y, float w, float h)
        { Kind = kind; X = x; Y = y; W = w; H = h; }
    }

    public sealed class RoomData
    {
        public int Id;
        public string Name;
        public string Objective;
        public BiomeKind Biome;
        public BiomePalette Palette;
        public Rect Bounds; // Playable camera bounds in world units
        public Vector2 DefaultEntry;
        public Vector2? ShrinePos;
        public Vector2? MemoryPos;
        public BoxDef? BreakableWall;
        public Vector2 MapNode; // Normalized position on the in-game world map (0..1)
        public BoxDef[] Solids;
        public HazardDef[] Hazards;
        public Vector2[] Anchors;
        public MovingPlatDef[] MovingPlatforms;
        public CrumbleDef[] CrumblingFloors;
        public WaterDef[] Waters;
        public ExitDef[] Exits;
        public EnemySpawnDef[] Enemies;
        public PickupDef[] Pickups;
        public ChestDef[] Chests;
        public PropDef[] Props;
    }

    public static class EclipseWorldMap
    {
        public const int RoomCount = 5;

        public static BiomePalette PaletteFor(BiomeKind biome)
        {
            switch (biome)
            {
                case BiomeKind.CrimsonHollows:
                    return new BiomePalette
                    {
                        SkyTop = new Color(.035f, .016f, .042f),
                        SkyHorizon = new Color(.36f, .095f, .18f),
                        StoneBase = new Color(.095f, .052f, .078f),
                        StoneRim = new Color(.34f, .16f, .24f),
                        MossAccent = new Color(.58f, .14f, .26f),
                        FogTint = new Color(.52f, .16f, .26f, .26f),
                        LightTint = new Color(1f, .52f, .62f, .16f),
                        SilhouetteTint = new Color(.025f, .012f, .032f, .92f),
                        PanoramaName = "CrimsonForestHD"
                    };
                case BiomeKind.BellSanctum:
                    return new BiomePalette
                    {
                        SkyTop = new Color(.03f, .028f, .055f),
                        SkyHorizon = new Color(.22f, .19f, .34f),
                        StoneBase = new Color(.10f, .095f, .145f),
                        StoneRim = new Color(.36f, .35f, .48f),
                        MossAccent = new Color(.65f, .66f, .84f),
                        FogTint = new Color(.32f, .30f, .48f, .24f),
                        LightTint = new Color(.78f, .82f, 1f, .17f),
                        SilhouetteTint = new Color(.024f, .022f, .044f, .92f),
                        PanoramaName = "RuinedShrineHD"
                    };
                case BiomeKind.DrownedAqueduct:
                    return new BiomePalette
                    {
                        SkyTop = new Color(.018f, .038f, .052f),
                        SkyHorizon = new Color(.10f, .26f, .31f),
                        StoneBase = new Color(.065f, .115f, .135f),
                        StoneRim = new Color(.20f, .38f, .42f),
                        MossAccent = new Color(.22f, .64f, .68f),
                        FogTint = new Color(.18f, .48f, .54f, .25f),
                        LightTint = new Color(.45f, .92f, 1f, .16f),
                        SilhouetteTint = new Color(.016f, .032f, .045f, .92f),
                        PanoramaName = "DrownedAqueductHD"
                    };
                case BiomeKind.SilentSpire:
                    return new BiomePalette
                    {
                        SkyTop = new Color(.032f, .018f, .052f),
                        SkyHorizon = new Color(.28f, .14f, .36f),
                        StoneBase = new Color(.095f, .068f, .135f),
                        StoneRim = new Color(.34f, .25f, .48f),
                        MossAccent = new Color(.66f, .42f, .88f),
                        FogTint = new Color(.42f, .22f, .56f, .24f),
                        LightTint = new Color(.84f, .62f, 1f, .17f),
                        SilhouetteTint = new Color(.025f, .015f, .042f, .92f),
                        PanoramaName = "SilentArchiveHD"
                    };
                default: // HavenVillage
                    return new BiomePalette
                    {
                        SkyTop = new Color(.045f, .028f, .048f),
                        SkyHorizon = new Color(.38f, .22f, .24f),
                        StoneBase = new Color(.115f, .082f, .095f),
                        StoneRim = new Color(.42f, .28f, .26f),
                        MossAccent = new Color(.88f, .58f, .42f),
                        FogTint = new Color(.65f, .38f, .34f, .22f),
                        LightTint = new Color(1f, .78f, .52f, .20f),
                        SilhouetteTint = new Color(.032f, .018f, .028f, .92f),
                        PanoramaName = "ForsakenVillageHD"
                    };
            }
        }

        public static int NormalizeRoom(int room)
        {
            if (room <= 1) return 1;
            if (room > RoomCount) return 5;
            return room;
        }

        public static RoomData Get(int room)
        {
            switch (NormalizeRoom(room))
            {
                case 1: return BuildCrimsonHollows();
                case 2: return BuildBellSanctum();
                case 3: return BuildDrownedAqueduct();
                case 4: return BuildSilentSpire();
                default: return BuildHavenVillage();
            }
        }

        static RoomData BuildCrimsonHollows()
        {
            return new RoomData
            {
                Id = 1,
                Name = "Crimson Hollows",
                Objective = "Claim the Moon Seal in the western canopy and cross east",
                Biome = BiomeKind.CrimsonHollows,
                Palette = PaletteFor(BiomeKind.CrimsonHollows),
                Bounds = new Rect(-26f, -7f, 62f, 24f),
                DefaultEntry = new Vector2(-21f, 0f),
                ShrinePos = new Vector2(2f, 0f),
                MapNode = new Vector2(0.18f, 0.56f),
                Solids = new[]
                {
                    // West entry forest floor & western wall
                    new BoxDef(-17.5f, -3.5f, 17f, 7f, true, "West Glade"),
                    // Upper west canopy ledges leading to Moon Seal Chest
                    new BoxDef(-13.5f, 3.2f, 4.8f, 0.9f, true, "Mossy Bough"),
                    new BoxDef(-19.5f, 6.4f, 6.4f, 1.1f, true, "Moon Seal Terrace"),
                    new BoxDef(-11.0f, 8.2f, 5.2f, 0.9f, true, "High Watch Branch"),
                    // Sunken thorn gorge stepping pillars (pogo or jump across)
                    new BoxDef(-5.0f, -3.5f, 2.8f, 5.2f, true, "Gorge Pillar A"),
                    new BoxDef(2.5f, -3.5f, 8.0f, 7f, true, "Shrine Clearing"),
                    // Eastern forest ruins & dual-tier path
                    new BoxDef(12.5f, -3.5f, 4.2f, 5.8f, true, "Broken Pier"),
                    new BoxDef(24.5f, -3.5f, 19f, 7f, true, "Eastern Causeway"),
                    // Upper canopy shortcut & Village arch balcony
                    new BoxDef(8.0f, 4.0f, 4.6f, 0.9f, true, "Suspended Arch"),
                    new BoxDef(15.0f, 6.5f, 5.4f, 0.9f, true, "Overlook Bridge"),
                    new BoxDef(23.0f, 8.6f, 6.5f, 1.0f, true, "Belfry Trail Balcony"),
                    // Abyss bed beneath the thorn gorges
                    new BoxDef(-5.0f, -6.6f, 8.5f, 1.2f, false, "West Gorge Bed"),
                    new BoxDef(10.8f, -6.6f, 9.5f, 1.2f, false, "East Gorge Bed"),
                },
                Hazards = new[]
                {
                    new HazardDef(-5.0f, -5.75f, 8.2f, 0.55f),
                    new HazardDef(10.8f, -5.75f, 9.2f, 0.55f),
                    // Pogo-able surface thorn patch on eastern causeway
                    new HazardDef(21.5f, 0.25f, 2.4f, 0.50f),
                },
                Anchors = new[]
                {
                    new Vector2(-5.0f, 3.2f),
                    new Vector2(12.5f, 4.2f),
                    new Vector2(19.0f, 8.8f),
                },
                MovingPlatforms = new MovingPlatDef[0],
                CrumblingFloors = new[]
                {
                    new CrumbleDef(8.6f, -0.4f, 1.8f, 0.32f),
                },
                Waters = new WaterDef[0],
                Exits = new[]
                {
                    new ExitDef
                    {
                        Position = new Vector2(33.2f, 1.4f),
                        TriggerSize = new Vector2(1.4f, 4.5f),
                        TargetRoom = 2,
                        ArrivalPosition = new Vector2(-19.5f, 0f),
                        ArrivalFacing = 1f,
                        Seamless = true,
                        Label = "Bell Sanctum",
                        LockKey = "MoonSeal"
                    },
                    new ExitDef
                    {
                        Position = new Vector2(23.5f, 10.2f),
                        TriggerSize = new Vector2(2.0f, 2.8f),
                        TargetRoom = 5,
                        ArrivalPosition = new Vector2(-13.5f, 0f),
                        ArrivalFacing = 1f,
                        Seamless = false,
                        Label = "Haven Village",
                        LockKey = null
                    }
                },
                Enemies = new[]
                {
                    new EnemySpawnDef(-12.5f, 0f, -15.5f, -9.8f, 8),  // Hollow Marionette
                    new EnemySpawnDef(-5.0f, 2.2f, -8.5f, -1.5f, 12), // Crimson Moth
                    new EnemySpawnDef(18.0f, 0f, 15.6f, 19.8f, 5),    // Ash Charger
                    new EnemySpawnDef(27.5f, 0f, 24.0f, 30.8f, 1),    // Shrine Hunter
                    new EnemySpawnDef(15.0f, 6.95f, 12.8f, 17.2f, 3), // Crimson Raven
                },
                Pickups = new[]
                {
                    new PickupDef(EclipseWeapon.Knife, -16.5f, 0.65f),
                    new PickupDef(EclipseWeapon.Axe, -11.0f, 9.2f),
                    new PickupDef(EclipseWeapon.Star, 15.0f, 7.6f),
                },
                Chests = new[]
                {
                    new ChestDef(0, -20.5f, 6.95f, false), // Moon Seal main chest
                    new ChestDef(1, 24.8f, 9.1f, false),   // Canopy reliquary
                },
                Props = new[]
                {
                    new PropDef(PropKind.LightShaft, -17f, 8f, 5.5f, 16f),
                    new PropDef(PropKind.LightShaft, 2f, 8f, 6.0f, 16f),
                    new PropDef(PropKind.LightShaft, 25f, 8f, 5.5f, 16f),
                    new PropDef(PropKind.Lantern, -18.5f, 1.8f, 0.9f, 1.4f),
                    new PropDef(PropKind.Lantern, 2.0f, 2.4f, 1.1f, 1.6f),
                    new PropDef(PropKind.Lantern, 29.5f, 1.8f, 0.9f, 1.4f),
                    new PropDef(PropKind.TreeSilhouette, -22f, 4f, 4.5f, 16f),
                    new PropDef(PropKind.TreeSilhouette, -2f, 4f, 4.0f, 16f),
                    new PropDef(PropKind.TreeSilhouette, 18f, 4f, 4.8f, 16f),
                    new PropDef(PropKind.TreeSilhouette, 34f, 4f, 4.5f, 16f),
                    new PropDef(PropKind.HangingVine, -12f, 14f, 2.8f, 6.5f),
                    new PropDef(PropKind.HangingVine, 9f, 14f, 3.2f, 7.0f),
                    new PropDef(PropKind.HangingVine, 26f, 14f, 2.8f, 6.0f),
                }
            };
        }

        static RoomData BuildBellSanctum()
        {
            return new RoomData
            {
                Id = 2,
                Name = "Ruined Bell Sanctum",
                Objective = "Ascend the bell shaft and defeat the Eclipse Warden",
                Biome = BiomeKind.BellSanctum,
                Palette = PaletteFor(BiomeKind.BellSanctum),
                Bounds = new Rect(-23f, -6f, 63f, 24f),
                DefaultEntry = new Vector2(-19.5f, 0f),
                ShrinePos = new Vector2(-14.5f, 0f),
                MemoryPos = new Vector2(-1.5f, 11.4f),
                MapNode = new Vector2(0.46f, 0.56f),
                Solids = new[]
                {
                    // Cathedral floor & roof framing
                    new BoxDef(-15.5f, -3.5f, 15f, 7f, true, "West Vestibule"),
                    new BoxDef(0f, -3.5f, 16f, 7f, true, "Bell Nave Floor"),
                    // Vertical wall-jump chimney walls (left and right of central shaft)
                    new BoxDef(-5.8f, 6.8f, 1.8f, 7.6f, true, "West Bell Pillar"),
                    new BoxDef(2.8f, 6.8f, 1.8f, 7.6f, true, "East Bell Pillar"),
                    // High Sanctuary Altar above the shaft
                    new BoxDef(-1.5f, 10.6f, 7.0f, 0.9f, true, "Bell Choir Altar"),
                    new BoxDef(-12.0f, 5.2f, 4.6f, 0.9f, true, "Vestibule Balcony"),
                    // Boss Arena floor & vaulted ceiling
                    new BoxDef(23.5f, -3.5f, 33f, 7f, true, "Warden Arena Floor"),
                    new BoxDef(23.5f, 15.8f, 36f, 3.5f, false, "Cathedral Vault"),
                    // Arena side perches for aerial recovery
                    new BoxDef(13.5f, 4.2f, 3.6f, 0.7f, true, "West Arena Perch"),
                    new BoxDef(30.5f, 4.2f, 3.6f, 0.7f, true, "East Arena Perch"),
                },
                Hazards = new[]
                {
                    new HazardDef(-8.0f, 0.25f, 1.8f, 0.45f),
                },
                Anchors = new[]
                {
                    new Vector2(-1.5f, 6.5f),
                    new Vector2(22.0f, 7.2f),
                },
                MovingPlatforms = new MovingPlatDef[0],
                CrumblingFloors = new CrumbleDef[0],
                Waters = new WaterDef[0],
                Exits = new[]
                {
                    new ExitDef
                    {
                        Position = new Vector2(-22.0f, 1.4f),
                        TriggerSize = new Vector2(1.4f, 4.5f),
                        TargetRoom = 1,
                        ArrivalPosition = new Vector2(31.2f, 0f),
                        ArrivalFacing = -1f,
                        Seamless = true,
                        Label = "Crimson Hollows",
                        LockKey = null
                    },
                    new ExitDef
                    {
                        Position = new Vector2(38.6f, 1.4f),
                        TriggerSize = new Vector2(1.4f, 4.5f),
                        TargetRoom = 3,
                        ArrivalPosition = new Vector2(-19.5f, 4.5f),
                        ArrivalFacing = 1f,
                        Seamless = true,
                        Label = "Drowned Aqueduct",
                        LockKey = "Warden"
                    }
                },
                Enemies = new[]
                {
                    new EnemySpawnDef(-1.5f, 0f, -4.4f, 1.4f, 11),  // Iron Sentinel
                    new EnemySpawnDef(-12.0f, 5.65f, -14.0f, -10.0f, 10), // Mirror Spirit
                    new EnemySpawnDef(24.0f, 0f, 11.0f, 34.5f, 2),  // THE ECLIPSE WARDEN (Boss)
                },
                Pickups = new[]
                {
                    new PickupDef(EclipseWeapon.Bow, -12.0f, 6.2f),
                },
                Chests = new[]
                {
                    new ChestDef(2, 6.2f, 0f, false),
                    new ChestDef(3, -1.5f, 11.05f, true), // Lantern secret chest
                },
                Props = new[]
                {
                    new PropDef(PropKind.LightShaft, -14f, 8f, 4.5f, 16f),
                    new PropDef(PropKind.LightShaft, -1.5f, 10f, 5.0f, 18f),
                    new PropDef(PropKind.LightShaft, 22f, 8f, 7.5f, 16f),
                    new PropDef(PropKind.Pillar, -17f, 6f, 2.2f, 14f),
                    new PropDef(PropKind.Pillar, 9f, 6f, 2.2f, 14f),
                    new PropDef(PropKind.Pillar, 35f, 6f, 2.2f, 14f),
                    new PropDef(PropKind.Lantern, -14.5f, 2.4f, 1.1f, 1.6f),
                    new PropDef(PropKind.Lantern, 13.5f, 6.4f, 1.0f, 1.5f),
                    new PropDef(PropKind.Lantern, 30.5f, 6.4f, 1.0f, 1.5f),
                    new PropDef(PropKind.Banner, 17f, 10f, 1.8f, 5.5f),
                    new PropDef(PropKind.Banner, 27f, 10f, 1.8f, 5.5f),
                }
            };
        }

        static RoomData BuildDrownedAqueduct()
        {
            return new RoomData
            {
                Id = 3,
                Name = "Drowned Aqueduct",
                Objective = "Cross the flooded sluices and reach the Silent Spire",
                Biome = BiomeKind.DrownedAqueduct,
                Palette = PaletteFor(BiomeKind.DrownedAqueduct),
                Bounds = new Rect(-23f, -8f, 61f, 24f),
                DefaultEntry = new Vector2(-19.5f, 4.5f),
                ShrinePos = new Vector2(18.5f, 4.0f),
                MapNode = new Vector2(0.74f, 0.56f),
                BreakableWall = new BoxDef(13.5f, -1.2f, 1.1f, 4.2f, false, "Fractured Seal"),
                Solids = new[]
                {
                    // Enclosed cavern ceiling
                    new BoxDef(7.5f, 15.6f, 62f, 3.2f, false, "Aqueduct Vault"),
                    // West entry terrace
                    new BoxDef(-18.5f, 0.5f, 10f, 7f, true, "West Sluice"),
                    // Lower flooded basin floor & secret vault behind breakable wall
                    new BoxDef(4.0f, -5.8f, 38f, 4.6f, true, "Flooded Basin Floor"),
                    // Upper aqueduct bridge piers & pogo channel
                    new BoxDef(-6.0f, 3.6f, 4.4f, 1.0f, true, "Aqueduct Pier 1"),
                    new BoxDef(3.5f, 4.8f, 4.6f, 1.0f, true, "Aqueduct Pier 2"),
                    new BoxDef(18.5f, 0.5f, 8.0f, 7f, true, "Shrine Cistern"),
                    // Shortcut balcony up to Haven Village
                    new BoxDef(6.0f, 9.6f, 5.8f, 0.9f, true, "Village Drain Balcony"),
                    // East spire approach
                    new BoxDef(31.5f, 0.5f, 13f, 7f, true, "Spire Causeway"),
                },
                Hazards = new[]
                {
                    // Thorn channels under the crumbling bridge (great for pogo!)
                    new HazardDef(-1.2f, -3.25f, 4.2f, 0.50f),
                    new HazardDef(10.5f, -3.25f, 3.2f, 0.50f),
                    new HazardDef(23.8f, -3.25f, 3.6f, 0.50f),
                },
                Anchors = new[]
                {
                    new Vector2(-1.2f, 7.2f),
                    new Vector2(11.0f, 7.5f),
                    new Vector2(24.0f, 7.2f),
                },
                MovingPlatforms = new[]
                {
                    new MovingPlatDef(-11.2f, 1.2f, 2.4f, 0.36f, new Vector2(0f, 3.4f), 4.0f),
                },
                CrumblingFloors = new[]
                {
                    new CrumbleDef(-1.2f, 4.1f, 1.8f, 0.32f),
                    new CrumbleDef(10.5f, 4.4f, 1.8f, 0.32f),
                    new CrumbleDef(23.8f, 4.2f, 1.8f, 0.32f),
                },
                Waters = new[]
                {
                    new WaterDef(2.0f, -2.5f, 24.0f, 2.2f),
                },
                Exits = new[]
                {
                    new ExitDef
                    {
                        Position = new Vector2(-22.0f, 5.4f),
                        TriggerSize = new Vector2(1.4f, 4.5f),
                        TargetRoom = 2,
                        ArrivalPosition = new Vector2(36.2f, 0f),
                        ArrivalFacing = -1f,
                        Seamless = true,
                        Label = "Bell Sanctum",
                        LockKey = null
                    },
                    new ExitDef
                    {
                        Position = new Vector2(6.0f, 11.2f),
                        TriggerSize = new Vector2(2.0f, 2.8f),
                        TargetRoom = 5,
                        ArrivalPosition = new Vector2(13.5f, 0f),
                        ArrivalFacing = -1f,
                        Seamless = false,
                        Label = "Haven Village",
                        LockKey = null
                    },
                    new ExitDef
                    {
                        Position = new Vector2(36.8f, 5.4f),
                        TriggerSize = new Vector2(1.4f, 4.5f),
                        TargetRoom = 4,
                        ArrivalPosition = new Vector2(-13.5f, 0f),
                        ArrivalFacing = 1f,
                        Seamless = true,
                        Label = "Silent Spire",
                        LockKey = null
                    }
                },
                Enemies = new[]
                {
                    new EnemySpawnDef(-6.0f, 4.1f, -8.0f, -4.0f, 14),  // Shadow Stalker
                    new EnemySpawnDef(3.5f, 5.3f, 1.5f, 5.5f, 4),      // Void Acolyte
                    new EnemySpawnDef(4.0f, -3.5f, -5.0f, 10.5f, 15),  // Ruin Spider
                    new EnemySpawnDef(30.0f, 4.0f, 26.0f, 34.0f, 6),   // Shielded Guard
                },
                Pickups = new PickupDef[0],
                Chests = new[]
                {
                    new ChestDef(4, 17.5f, -3.5f, false), // Secret chest behind breakable wall
                    new ChestDef(5, 6.0f, 10.05f, true),  // Lantern chest
                },
                Props = new[]
                {
                    new PropDef(PropKind.LightShaft, -16f, 8f, 4.5f, 16f),
                    new PropDef(PropKind.LightShaft, 3f, 8f, 5.5f, 16f),
                    new PropDef(PropKind.LightShaft, 18.5f, 8f, 4.5f, 16f),
                    new PropDef(PropKind.Stalactite, -10f, 13.4f, 3.0f, 3.5f),
                    new PropDef(PropKind.Stalactite, 12f, 13.4f, 3.5f, 4.0f),
                    new PropDef(PropKind.Stalactite, 26f, 13.4f, 3.0f, 3.2f),
                    new PropDef(PropKind.Lantern, -17.5f, 6.2f, 0.9f, 1.4f),
                    new PropDef(PropKind.Lantern, 18.5f, 6.2f, 1.1f, 1.6f),
                    new PropDef(PropKind.Lantern, 33.0f, 6.2f, 0.9f, 1.4f),
                }
            };
        }

        static RoomData BuildSilentSpire()
        {
            return new RoomData
            {
                Id = 4,
                Name = "Silent Spire",
                Objective = "Scale the moonlit tower and claim the Eclipse Scythe",
                Biome = BiomeKind.SilentSpire,
                Palette = PaletteFor(BiomeKind.SilentSpire),
                Bounds = new Rect(-17f, -4f, 36f, 36f),
                DefaultEntry = new Vector2(-13.5f, 0f),
                ShrinePos = new Vector2(1.0f, 24.5f),
                MemoryPos = new Vector2(1.0f, 25.5f),
                MapNode = new Vector2(0.74f, 0.24f),
                Solids = new[]
                {
                    // Base floor
                    new BoxDef(1.0f, -2.5f, 36f, 5f, true, "Spire Lobby"),
                    // Vertical tower tiers
                    new BoxDef(-8.5f, 4.0f, 6.5f, 0.9f, true, "Archive Tier 1W"),
                    new BoxDef(9.0f, 7.2f, 6.5f, 0.9f, true, "Archive Tier 1E"),
                    // Central wall-jump chimney
                    new BoxDef(-2.6f, 13.0f, 1.6f, 8.2f, true, "Inner Shaft West"),
                    new BoxDef(4.6f, 13.0f, 1.6f, 8.2f, true, "Inner Shaft East"),
                    // Upper galleries
                    new BoxDef(-10.0f, 14.2f, 5.5f, 0.9f, true, "Archive Tier 2W"),
                    new BoxDef(11.0f, 18.0f, 5.5f, 0.9f, true, "Archive Tier 2E"),
                    new BoxDef(-7.5f, 21.2f, 5.5f, 0.9f, true, "Bell Gallery W"),
                    // Summit Sanctum
                    new BoxDef(1.0f, 24.0f, 10.5f, 1.1f, true, "Eclipse Summit"),
                },
                Hazards = new[]
                {
                    new HazardDef(1.0f, 0.25f, 4.2f, 0.50f),
                },
                Anchors = new[]
                {
                    new Vector2(1.0f, 5.8f),
                    new Vector2(1.0f, 13.5f),
                    new Vector2(1.0f, 20.5f),
                    new Vector2(-4.5f, 18.2f),
                    new Vector2(6.5f, 21.8f),
                },
                MovingPlatforms = new[]
                {
                    new MovingPlatDef(-12.5f, 9.2f, 2.4f, 0.36f, new Vector2(0f, 4.4f), 4.2f),
                },
                CrumblingFloors = new[]
                {
                    new CrumbleDef(1.0f, 9.5f, 2.0f, 0.32f),
                },
                Waters = new WaterDef[0],
                Exits = new[]
                {
                    new ExitDef
                    {
                        Position = new Vector2(-15.8f, 1.4f),
                        TriggerSize = new Vector2(1.4f, 4.5f),
                        TargetRoom = 3,
                        ArrivalPosition = new Vector2(34.2f, 4.5f),
                        ArrivalFacing = -1f,
                        Seamless = true,
                        Label = "Drowned Aqueduct",
                        LockKey = null
                    }
                },
                Enemies = new[]
                {
                    new EnemySpawnDef(8.5f, 0f, 4.5f, 13.5f, 16),     // Crystal Guardian
                    new EnemySpawnDef(-8.5f, 4.45f, -11.0f, -6.0f, 17), // Eclipse Phantom
                    new EnemySpawnDef(9.0f, 7.65f, 6.2f, 11.8f, 13),  // Bell Keeper
                    new EnemySpawnDef(11.0f, 18.45f, 8.6f, 13.4f, 12), // Crimson Moth
                },
                Pickups = new[]
                {
                    new PickupDef(EclipseWeapon.Scythe, 3.8f, 25.4f),
                },
                Chests = new[]
                {
                    new ChestDef(6, -10.5f, 14.65f, false),
                    new ChestDef(7, -1.8f, 24.55f, true),
                },
                Props = new[]
                {
                    new PropDef(PropKind.LightShaft, 1.0f, 18f, 7.0f, 26f),
                    new PropDef(PropKind.Pillar, -13.5f, 12f, 2.0f, 26f),
                    new PropDef(PropKind.Pillar, 15.5f, 12f, 2.0f, 26f),
                    new PropDef(PropKind.Lantern, -8.5f, 6.0f, 0.9f, 1.4f),
                    new PropDef(PropKind.Lantern, 9.0f, 9.2f, 0.9f, 1.4f),
                    new PropDef(PropKind.Lantern, 1.0f, 26.8f, 1.2f, 1.8f),
                    new PropDef(PropKind.Banner, -7.5f, 25.0f, 1.6f, 4.8f),
                    new PropDef(PropKind.Banner, 9.5f, 25.0f, 1.6f, 4.8f),
                }
            };
        }

        static RoomData BuildHavenVillage()
        {
            return new RoomData
            {
                Id = 5,
                Name = "Haven Village",
                Objective = "Rest at the lantern shrine and travel between shortcuts",
                Biome = BiomeKind.HavenVillage,
                Palette = PaletteFor(BiomeKind.HavenVillage),
                Bounds = new Rect(-19f, -5f, 38f, 19f),
                DefaultEntry = new Vector2(-13.5f, 0f),
                ShrinePos = new Vector2(0f, 0f),
                MapNode = new Vector2(0.46f, 0.24f),
                Solids = new[]
                {
                    new BoxDef(0f, -3.0f, 38f, 6f, true, "Village Plaza"),
                    new BoxDef(-7.5f, 4.2f, 5.2f, 0.9f, true, "Lantern Terrace W"),
                    new BoxDef(7.5f, 4.2f, 5.2f, 0.9f, true, "Lantern Terrace E"),
                    new BoxDef(0f, 7.6f, 7.2f, 1.0f, true, "Belfry Overlook"),
                },
                Hazards = new HazardDef[0],
                Anchors = new[]
                {
                    new Vector2(0f, 10.6f),
                },
                MovingPlatforms = new MovingPlatDef[0],
                CrumblingFloors = new CrumbleDef[0],
                Waters = new WaterDef[0],
                Exits = new[]
                {
                    new ExitDef
                    {
                        Position = new Vector2(-14.5f, 1.4f),
                        TriggerSize = new Vector2(2.0f, 3.0f),
                        TargetRoom = 1,
                        ArrivalPosition = new Vector2(23.5f, 9.2f),
                        ArrivalFacing = -1f,
                        Seamless = false,
                        Label = "Crimson Hollows",
                        LockKey = null
                    },
                    new ExitDef
                    {
                        Position = new Vector2(14.5f, 1.4f),
                        TriggerSize = new Vector2(2.0f, 3.0f),
                        TargetRoom = 3,
                        ArrivalPosition = new Vector2(6.0f, 10.2f),
                        ArrivalFacing = 1f,
                        Seamless = false,
                        Label = "Drowned Aqueduct",
                        LockKey = "AqueductShortcut"
                    }
                },
                Enemies = new EnemySpawnDef[0],
                Pickups = new PickupDef[0],
                Chests = new[]
                {
                    new ChestDef(8, 0f, 8.1f, false),
                },
                Props = new[]
                {
                    new PropDef(PropKind.LightShaft, 0f, 7f, 6.5f, 15f),
                    new PropDef(PropKind.Lantern, -11f, 2.2f, 1.0f, 1.5f),
                    new PropDef(PropKind.Lantern, 0f, 2.6f, 1.2f, 1.8f),
                    new PropDef(PropKind.Lantern, 11f, 2.2f, 1.0f, 1.5f),
                    new PropDef(PropKind.TreeSilhouette, -17f, 4f, 4.2f, 14f),
                    new PropDef(PropKind.TreeSilhouette, 17f, 4f, 4.2f, 14f),
                    new PropDef(PropKind.Banner, -4.5f, 6f, 1.5f, 4.2f),
                    new PropDef(PropKind.Banner, 4.5f, 6f, 1.5f, 4.2f),
                }
            };
        }
    }
}
