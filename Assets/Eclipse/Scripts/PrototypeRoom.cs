using UnityEngine;
using System.Collections.Generic;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Eclipse
{
    public sealed class PrototypeRoom : MonoBehaviour
    {
        Sprite square;
        Material material, glowMaterial;
        VolumeProfile bloomProfile;
        EclipsePlayer player;
        EclipseCombat combat;
        EclipseMenu menu;
        Camera view;
        EclipseCamera follow;
        EclipseIllustratedLevel level;
        EclipseArena arena;
        RoomData currentRoom;
        bool wardenCleared, sovereignCleared, memoryClaimed, memoryRevealed, archiveClaimed;
        float lanternTime, lanternCooldown, lockNoticeCooldown;
        GameObject roomRoot;
        readonly HashSet<string> clearedEnemies = new HashSet<string>();
        const string EnemySaveKey = "Eclipse.ClearedEnemies";
        int visitedRoomsMask = 1;
        bool mapOpen, shopOpen, victoryOpen;
        bool creditsActive;
        float creditsTime, creditsScroll;
        bool inShrineZone;
        float shrineAutoCooldown;
        int vitalityLevel, focusLevel, edgeLevel;
        static readonly Vector2 StarAltarPos = new Vector2(-4.2f, 0f);
        static readonly int[] VitalityCosts = { 2, 3, 4 };
        static readonly int[] FocusCosts = { 2, 3 };
        static readonly int[] EdgeCosts = { 3, 5 };
        bool villageShortcut, vaultBroken;
        int roomNumber = 1, pendingRoom;
        int furthestRoom = 1;
        float pendingFacing = 1f;
        Vector2 pendingArrival;
        RigidbodyInterpolation2D previousInterpolation;
        int checkpointRoom;
        const string CheckpointRoomKey = "Eclipse.CheckpointRoom";
        const string CreativeModeKey = "Eclipse.CreativeMode";
        public static bool CreativeMode => PlayerPrefs.GetInt(CreativeModeKey, 0) == 1;
        bool chestOpened, chestStarClaimed, transitioning, switched;
        int secretOpenedMask, secretClaimedMask;
        public int CharacterStars { get; private set; }
        public EclipseHero Hero => combat ? combat.Hero : EclipseHero.Noa;

        public void SetCreativeMode(bool enabled)
        {
            PlayerPrefs.SetInt(CreativeModeKey, enabled ? 1 : 0);
            PlayerPrefs.Save();
            if (!combat || !player) return;
            if (enabled)
            {
                combat.SetUpgrades(3, 2, 2, true);
                combat.RestoreInventory(true, true, combat.Weapon == EclipseWeapon.None ? EclipseWeapon.Knife : combat.Weapon,
                    combat.MaxHealth, true, true, true, EclipseCombat.MaxEnergy);
                visitedRoomsMask = 0b11111;
                CharacterStars = Mathf.Max(CharacterStars, 20);
            }
            else
            {
                bool hasSave = PlayerPrefs.GetInt("Eclipse.Save", 0) == 1;
                vitalityLevel = hasSave ? PlayerPrefs.GetInt("Eclipse.Vitality", 0) : 0;
                focusLevel = hasSave ? PlayerPrefs.GetInt("Eclipse.Focus", 0) : 0;
                edgeLevel = hasSave ? PlayerPrefs.GetInt("Eclipse.Edge", 0) : 0;
                combat.SetUpgrades(vitalityLevel, focusLevel, edgeLevel);
                visitedRoomsMask = hasSave ? Mathf.Max(1, PlayerPrefs.GetInt("Eclipse.VisitedRooms", 1)) : (1 << (roomNumber - 1));
                CharacterStars = hasSave ? Mathf.Max(0, PlayerPrefs.GetInt("Eclipse.CharacterStars", 0)) : 0;
                combat.RestoreInventory(
                    hasSave && PlayerPrefs.GetInt("Eclipse.Knife", 0) == 1,
                    hasSave && PlayerPrefs.GetInt("Eclipse.Star", 0) == 1,
                    hasSave ? (EclipseWeapon)PlayerPrefs.GetInt("Eclipse.Weapon", 0) : EclipseWeapon.None,
                    hasSave ? PlayerPrefs.GetInt("Eclipse.Health", combat.MaxHealth) : combat.MaxHealth,
                    hasSave && PlayerPrefs.GetInt("Eclipse.Axe", 0) == 1,
                    hasSave && PlayerPrefs.GetInt("Eclipse.Bow", 0) == 1,
                    hasSave && PlayerPrefs.GetInt("Eclipse.Scythe", 0) == 1,
                    hasSave ? PlayerPrefs.GetInt("Eclipse.Energy", 0) : 0);
            }
            RefreshTraversal();
            Notify(enabled ? "CREATIVE MODE ON / ALL WEAPONS, ABILITIES & ACHIEVEMENTS UNLOCKED" : "CREATIVE MODE OFF / NORMAL PROGRESSION RESTORED");
        }

        public void SetHero(EclipseHero hero)
        {
            if (combat.Hero == hero) return;
            combat.SelectHero(hero);
            var animated = player.GetComponent<EclipseSpriteCharacter>();
            if (animated) animated.Reload(material);
        }

        float transitionTime;
        string notice = "";
        float noticeTime;
        int lastAirJump, lastDamageSeq;
        float jumpFlash, hurtFlash;
        static Color Rose => new Color(0.95f, 0.57f, 0.72f);

        struct FloatingPopup { public Vector2 worldPos; public string text; public Color color; public float age, duration; }
        static readonly List<FloatingPopup> popups = new List<FloatingPopup>();

        public static void SpawnPopup(Vector2 worldPos, string text, Color color)
        {
            if (string.IsNullOrEmpty(text)) return;
            if (popups.Count > 24) popups.RemoveAt(0);
            popups.Add(new FloatingPopup { worldPos = worldPos, text = text, color = color, age = 0f, duration = .78f });
        }

        void LoadEnemyProgress(bool resume)
        {
            clearedEnemies.Clear();
            if (resume)
            {
                foreach (string id in PlayerPrefs.GetString(EnemySaveKey, "").Split(';'))
                    if (id.Length > 0) clearedEnemies.Add(id);
            }
            else
            {
                PlayerPrefs.DeleteKey(EnemySaveKey);
                PlayerPrefs.Save();
            }
        }

        // Defeated enemies stay defeated and do not respawn.
        internal bool EnemyCleared(string id) => !string.IsNullOrEmpty(id) && clearedEnemies.Contains(id);
        internal void RecordEnemyProgress(string id)
        {
            if (string.IsNullOrEmpty(id) || !clearedEnemies.Add(id)) return;
            PlayerPrefs.SetString(EnemySaveKey, string.Join(";", clearedEnemies));
            PlayerPrefs.Save();
        }

        void Awake()
        {
            square = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, Texture2D.whiteTexture.width,
                Texture2D.whiteTexture.height), new Vector2(0.5f, 0.5f), Texture2D.whiteTexture.width);
            Shader shader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
            if (!shader) shader = Shader.Find("Sprites/Default");
            if (shader) material = new Material(shader);
            Shader glowShader = Shader.Find("Eclipse/WeaponAdditive");
            if (!glowShader) glowShader = Resources.Load<Shader>("Eclipse/EclipseAdditive");
            if (glowShader) glowMaterial = new Material(glowShader);

            var camera = new GameObject("Camera").AddComponent<Camera>();
            camera.tag = "MainCamera";
            camera.orthographic = true;
            camera.orthographicSize = 6.8f;
            camera.allowHDR = true;
            var camData = camera.GetUniversalAdditionalCameraData();
            if (camData) camData.renderPostProcessing = true;
            var volObj = new GameObject("Eclipse Bloom Volume");
            volObj.transform.SetParent(transform, false);
            var vol = volObj.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.priority = 10f;
            bloomProfile = ScriptableObject.CreateInstance<VolumeProfile>();
            var bloom = bloomProfile.Add<Bloom>(true);
            bloom.threshold.Override(1.25f);
            bloom.intensity.Override(0.22f);
            bloom.scatter.Override(0.35f);
            bloom.highQualityFiltering.Override(false);
            bloom.maxIterations.Override(4);
            vol.sharedProfile = bloomProfile;
            view = camera;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.025f, 0.005f, 0.015f);
            camera.transform.position = new Vector3(0, 0, -10);
            camera.gameObject.AddComponent<AudioListener>();

            BuildRoom(1);

            Vector2 startPos = currentRoom.DefaultEntry + Vector2.up * EclipsePlayer.SpawnLift;
            var actor = Shape("Player", startPos, new Vector2(1, 1), Rose, 3);
            actor.layer = 2; // Ignore Raycast; ground cast explicitly checks terrain layer 0.
            var sr = actor.GetComponent<SpriteRenderer>();
            sr.drawMode = SpriteDrawMode.Simple;
            actor.transform.localScale = Vector3.one;
            sr.enabled = false;
            var box = actor.AddComponent<CapsuleCollider2D>();
            box.size = new Vector2(EclipsePlayer.BodyWidth, EclipsePlayer.BodyHeight);
            var frictionless = new PhysicsMaterial2D("Noa - low friction") { friction = 0, bounciness = 0 };
            box.sharedMaterial = frictionless;
            var body = actor.AddComponent<Rigidbody2D>();
            body.gravityScale = 3;
            body.freezeRotation = true;
            body.interpolation = RigidbodyInterpolation2D.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            player = actor.AddComponent<EclipsePlayer>();
            combat = actor.AddComponent<EclipseCombat>();
            combat.Setup(square, material);
            combat.GlowMaterial = glowMaterial;
            combat.InventoryChanged += SaveProgress;
            BuildArena();
            RefreshTraversal();
            var animatedArt = actor.AddComponent<EclipseSpriteCharacter>();
            if (!animatedArt.Build(material))
            {
                Debug.LogWarning("Noa sprite sheet unavailable; using previous character temporarily.");
                actor.AddComponent<EclipseCharacterArt>().Build(material);
            }
            actor.AddComponent<EclipseLandingFX>().Setup(square, material);
            follow = camera.gameObject.AddComponent<EclipseCamera>();
            follow.target = actor.transform;
            level.Focus(actor.transform);
            gameObject.AddComponent<EclipseAudio>();
            menu = gameObject.AddComponent<EclipseMenu>();
            menu.Setup(this);
            UpdateAudioMood();
        }

        bool InBossEncounter => arena && arena.BossHealth > 0 && player
            && ((roomNumber == 2 && player.transform.position.x > 8f)
                || (roomNumber == 4 && player.transform.position.y > 21f));

        void UpdateAudioMood()
        {
            if (!EclipseAudio.Instance) return;
            if (creditsActive) { EclipseAudio.Instance.SetMood(EclipseMood.Credits); return; }
            if (menu && menu.Visible) { EclipseAudio.Instance.SetMood(EclipseMood.Menu); return; }
            if (InBossEncounter) { EclipseAudio.Instance.SetMood(EclipseMood.Boss); return; }
            var biome = currentRoom != null ? currentRoom.Biome : BiomeKind.CrimsonHollows;
            EclipseAudio.Instance.SetMood(
                biome == BiomeKind.BellSanctum ? EclipseMood.BellSanctum :
                biome == BiomeKind.DrownedAqueduct ? EclipseMood.DrownedAqueduct :
                biome == BiomeKind.SilentSpire ? EclipseMood.SilentSpire :
                biome == BiomeKind.HavenVillage ? EclipseMood.HavenVillage :
                EclipseMood.CrimsonHollows);
        }

        public bool CanPause => !transitioning;

        public void SetMenuPaused(bool paused)
        {
            if (combat) combat.ClearHitStop();
            player.enabled = !paused;
            Time.timeScale = paused ? 0 : 1;
            if (paused) { mapOpen = false; shopOpen = false; victoryOpen = false; creditsActive = false; }
        }

        public void SaveProgress()
        {
            if (!combat) return;
            // Creative Mode never overwrites normal progression save data.
            if (CreativeMode) return;
            PlayerPrefs.SetInt("Eclipse.VillageShortcut", villageShortcut ? 1 : 0);
            PlayerPrefs.SetInt("Eclipse.VaultBroken", vaultBroken ? 1 : 0);
            PlayerPrefs.SetInt("Eclipse.Save", 1);
            PlayerPrefs.SetInt("Eclipse.Hero", (int)Hero);
            PlayerPrefs.SetInt("Eclipse.Room", roomNumber);
            PlayerPrefs.SetInt(CheckpointRoomKey, checkpointRoom);
            PlayerPrefs.SetInt("Eclipse.FurthestRoom", furthestRoom);
            PlayerPrefs.SetInt("Eclipse.VisitedRooms", visitedRoomsMask);
            PlayerPrefs.SetInt("Eclipse.Chest", chestOpened ? 1 : 0);
            PlayerPrefs.SetInt("Eclipse.ChestStarClaimed", chestStarClaimed ? 1 : 0);
            PlayerPrefs.SetInt("Eclipse.SecretOpened", secretOpenedMask);
            PlayerPrefs.SetInt("Eclipse.SecretClaimed", secretClaimedMask);
            PlayerPrefs.SetInt("Eclipse.CharacterStars", CharacterStars);
            PlayerPrefs.SetInt("Eclipse.WardenCleared", wardenCleared ? 1 : 0);
            PlayerPrefs.SetInt("Eclipse.SovereignCleared", sovereignCleared ? 1 : 0);
            PlayerPrefs.SetInt("Eclipse.Vitality", vitalityLevel);
            PlayerPrefs.SetInt("Eclipse.Focus", focusLevel);
            PlayerPrefs.SetInt("Eclipse.Edge", edgeLevel);
            PlayerPrefs.SetInt("Eclipse.MemoryClaimed", memoryClaimed ? 1 : 0);
            PlayerPrefs.SetInt("Eclipse.ArchiveClaimed", archiveClaimed ? 1 : 0);
            PlayerPrefs.SetInt("Eclipse.Knife", combat.HasKnife ? 1 : 0);
            PlayerPrefs.SetInt("Eclipse.Star", combat.HasStar ? 1 : 0);
            PlayerPrefs.SetInt("Eclipse.Axe", combat.HasAxe ? 1 : 0);
            PlayerPrefs.SetInt("Eclipse.Bow", combat.HasBow ? 1 : 0);
            PlayerPrefs.SetInt("Eclipse.Scythe", combat.HasScythe ? 1 : 0);
            PlayerPrefs.SetInt("Eclipse.Energy", combat.EclipseEnergy);
            PlayerPrefs.SetInt("Eclipse.Weapon", (int)combat.Weapon);
            PlayerPrefs.SetInt("Eclipse.Health", combat.Health);
            PlayerPrefs.Save();
        }

        public void StartFromMenu(bool resume, EclipseHero chosen = EclipseHero.Noa)
        {
            bool creative = CreativeMode;
            LoadEnemyProgress(resume);
            mapOpen = false;
            shopOpen = false;
            victoryOpen = false;
            creditsActive = false;
            creditsTime = 0f;
            creditsScroll = 0f;
            inShrineZone = false;
            shrineAutoCooldown = 0f;
            SetHero(resume ? (EclipseHero)Mathf.Clamp(PlayerPrefs.GetInt("Eclipse.Hero", 0), 0, 1) : chosen);
            int number = resume ? EclipseWorldMap.NormalizeRoom(PlayerPrefs.GetInt("Eclipse.Room", 1)) : 1;
            villageShortcut = resume && PlayerPrefs.GetInt("Eclipse.VillageShortcut") == 1;
            vaultBroken = resume && PlayerPrefs.GetInt("Eclipse.VaultBroken") == 1;
            furthestRoom = creative ? 5 : (resume ? Mathf.Max(number <= 4 ? number : 1, PlayerPrefs.GetInt("Eclipse.FurthestRoom", number)) : 1);
            visitedRoomsMask = creative ? 0b11111 : (resume ? Mathf.Max(1, PlayerPrefs.GetInt("Eclipse.VisitedRooms", 1)) : 1);
            chestOpened = resume && PlayerPrefs.GetInt("Eclipse.Chest", 0) == 1;
            chestStarClaimed = resume && PlayerPrefs.GetInt("Eclipse.ChestStarClaimed", 0) == 1;
            secretOpenedMask = resume ? PlayerPrefs.GetInt("Eclipse.SecretOpened", 0) : 0;
            secretClaimedMask = resume ? PlayerPrefs.GetInt("Eclipse.SecretClaimed", 0) : 0;
            secretOpenedMask |= secretClaimedMask;
            CharacterStars = creative ? Mathf.Max(20, resume ? PlayerPrefs.GetInt("Eclipse.CharacterStars", 0) : 0) : (resume ? Mathf.Max(0, PlayerPrefs.GetInt("Eclipse.CharacterStars", 0)) : 0);
            wardenCleared = resume && PlayerPrefs.GetInt("Eclipse.WardenCleared", 0) == 1;
            sovereignCleared = resume && PlayerPrefs.GetInt("Eclipse.SovereignCleared", 0) == 1;
            vitalityLevel = resume ? PlayerPrefs.GetInt("Eclipse.Vitality", 0) : 0;
            focusLevel = resume ? PlayerPrefs.GetInt("Eclipse.Focus", 0) : 0;
            edgeLevel = resume ? PlayerPrefs.GetInt("Eclipse.Edge", 0) : 0;
            combat.SetUpgrades(creative ? 3 : vitalityLevel, creative ? 2 : focusLevel, creative ? 2 : edgeLevel);
            memoryClaimed = resume && PlayerPrefs.GetInt("Eclipse.MemoryClaimed", 0) == 1;
            archiveClaimed = resume && PlayerPrefs.GetInt("Eclipse.ArchiveClaimed", 0) == 1;
            lanternTime = lanternCooldown = 0;
            EclipseWeapon startWeapon = resume ? (EclipseWeapon)PlayerPrefs.GetInt("Eclipse.Weapon", 0) : (creative ? EclipseWeapon.Knife : EclipseWeapon.None);
            if (creative && startWeapon == EclipseWeapon.None) startWeapon = EclipseWeapon.Knife;
            combat.RestoreInventory(
                creative || (resume && PlayerPrefs.GetInt("Eclipse.Knife", 0) == 1),
                creative || (resume && PlayerPrefs.GetInt("Eclipse.Star", 0) == 1),
                startWeapon,
                creative ? combat.MaxHealth : (resume ? PlayerPrefs.GetInt("Eclipse.Health", combat.MaxHealth) : combat.MaxHealth),
                creative || (resume && PlayerPrefs.GetInt("Eclipse.Axe", 0) == 1),
                creative || (resume && PlayerPrefs.GetInt("Eclipse.Bow", 0) == 1),
                creative || (resume && PlayerPrefs.GetInt("Eclipse.Scythe", 0) == 1),
                creative ? EclipseCombat.MaxEnergy : (resume ? PlayerPrefs.GetInt("Eclipse.Energy", 0) : 0));
            roomRoot.SetActive(false);
            Destroy(roomRoot);
            BuildRoom(number);
            checkpointRoom = resume ? PlayerPrefs.GetInt(CheckpointRoomKey, 0) : 0;
            Vector2 spawnPos = currentRoom.DefaultEntry;
            if (number == checkpointRoom && currentRoom.ShrinePos.HasValue)
            {
                level.LightCheckpoint();
                spawnPos = currentRoom.ShrinePos.Value;
            }
            player.SetCheckpoint(spawnPos + Vector2.up * EclipsePlayer.SpawnLift);
            level.Focus(player.transform);
            follow.SnapNextFrame();
            SetMenuPaused(false);
            SaveProgress();
        }

        void BuildRoom(int number)
        {
            roomNumber = EclipseWorldMap.NormalizeRoom(number);
            if (roomNumber <= 4) furthestRoom = Mathf.Max(furthestRoom, roomNumber);
            visitedRoomsMask |= 1 << (roomNumber - 1);
            memoryRevealed = false;
            lanternTime = 0;
            currentRoom = EclipseWorldMap.Get(roomNumber);
            roomRoot = new GameObject(roomNumber.ToString("00") + " - " + currentRoom.Name);
            roomRoot.transform.SetParent(transform, false);
            level = roomRoot.AddComponent<EclipseIllustratedLevel>();
            level.Build(view, material, roomNumber);
            if (vaultBroken && roomNumber == 3) level.RemoveCrackedWall();
            level.ConfigureChests(roomNumber, chestOpened, chestStarClaimed, secretOpenedMask, secretClaimedMask);
            if (combat) BuildArena();
            if (roomNumber == 5)
            {
                BuildStarAltarVisual();
            }
            RefreshTraversal();
        }

        void RefreshTraversal()
        {
            bool creative = CreativeMode;
            if (player)
                player.SetTraversalUnlocks(
                    creative || chestOpened || furthestRoom >= 2,
                    creative || chestOpened || furthestRoom >= 2,
                    creative || furthestRoom >= 2,
                    creative || chestOpened || furthestRoom >= 2 || wardenCleared);
            if (level && player) level.SetGrappleAvailable(player.GrappleUnlocked);
        }

        void BuildArena()
        {
            arena = roomRoot.AddComponent<EclipseArena>();
            bool roomBossCleared = roomNumber == 4 ? sovereignCleared : wardenCleared;
            arena.Build(combat, roomNumber, roomBossCleared, this);
            combat.SetArena(arena);
        }

        bool NearWorld(Vector2 point, float dx = 1.6f, float dy = 1.8f)
        {
            Vector2 pos = player.transform.position;
            return Mathf.Abs(pos.x - point.x) < dx && Mathf.Abs(pos.y - point.y) < dy;
        }

        void Notify(string text) { notice = text; noticeTime = 3.2f; }

        string CheckExitLock(ExitDef ex)
        {
            if (CreativeMode || string.IsNullOrEmpty(ex.LockKey)) return null;
            if (ex.LockKey == "MoonSeal" || ex.LockKey == "HollowsGate")
            {
                if (!chestOpened) return "Claim the Moon Seal in the western canopy first.";
                if (arena && arena.RemainingGuards > 0) return "Defeat " + arena.RemainingGuards + " remaining foe(s) in Crimson Hollows to unseal the gate.";
            }
            if (ex.LockKey == "HollowsVillage")
            {
                if (!chestOpened) return "Claim the Moon Seal in the western canopy first.";
                if (!ChestOpened(1)) return "Claim the Canopy Reliquary on the Belfry Balcony first.";
                if (arena && arena.RemainingGuards > 0) return "Defeat " + arena.RemainingGuards + " remaining foe(s) in Crimson Hollows first.";
            }
            if (ex.LockKey == "Warden")
            {
                if (!wardenCleared) return "Defeat the Eclipse Warden to unseal this gate.";
                if (arena && arena.RemainingNonBossGuards > 0) return "Defeat " + arena.RemainingNonBossGuards + " remaining Sanctum guard(s) first.";
            }
            if (ex.LockKey == "AqueductGate")
            {
                if (!vaultBroken) return "Shatter the Fractured Seal in the lower flooded basin first.";
                if (!ChestOpened(4)) return "Claim the Sunken Vault Reliquary behind the Fractured Seal first.";
                if (arena && arena.RemainingGuards > 0) return "Defeat " + arena.RemainingGuards + " remaining Aqueduct foe(s) to unseal Silent Spire.";
            }
            if (ex.LockKey == "AqueductShortcutGate" && !vaultBroken) return "Shatter the Fractured Seal in the flooded basin to unbar this shortcut.";
            if (ex.LockKey == "AqueductShortcut" && !villageShortcut) return "Unbar this shortcut from the Drowned Aqueduct.";
            return null;
        }

        bool TryFindExit(out ExitDef found, bool seamlessOnly)
        {
            found = default;
            if (currentRoom == null || currentRoom.Exits == null) return false;
            Vector2 pos = player.transform.position;
            foreach (var ex in currentRoom.Exits)
            {
                if (seamlessOnly && !ex.Seamless) continue;
                if (Mathf.Abs(pos.x - ex.Position.x) < ex.TriggerSize.x * .5f
                    && Mathf.Abs(pos.y - ex.Position.y) < ex.TriggerSize.y * .5f)
                {
                    found = ex;
                    return true;
                }
            }
            return false;
        }

        void Update()
        {
            UpdateAudioMood();
            if (!player || (menu && menu.Visible)) return;
            float dt = Time.unscaledDeltaTime;
            noticeTime = Mathf.Max(0, noticeTime - dt);
            lockNoticeCooldown = Mathf.Max(0, lockNoticeCooldown - dt);
            jumpFlash = Mathf.Max(0, jumpFlash - dt);
            hurtFlash = Mathf.Max(0, hurtFlash - dt);
            if (lastAirJump != player.AirJumpSequence) { lastAirJump = player.AirJumpSequence; jumpFlash = .28f; }
            if (combat && lastDamageSeq != combat.DamageSequence) { lastDamageSeq = combat.DamageSequence; hurtFlash = .36f; }
            for (int i = popups.Count - 1; i >= 0; i--)
            {
                var p = popups[i];
                p.age += dt;
                p.worldPos.y += dt * 1.15f;
                if (p.age >= p.duration) popups.RemoveAt(i);
                else popups[i] = p;
            }

            // Handle Final Boss fade-to-black & scrolling English credits
            if (creditsActive)
            {
                creditsTime += dt;
                if (creditsTime >= 2.4f)
                {
                    if (player && player.enabled)
                    {
                        player.enabled = false;
                        var rb = player.GetComponent<Rigidbody2D>();
                        if (rb) rb.linearVelocity = Vector2.zero;
                    }
                    var kbc = Keyboard.current;
                    bool fast = (kbc != null && (kbc.spaceKey.isPressed || kbc.downArrowKey.isPressed || kbc.sKey.isPressed))
                        || (Mouse.current != null && Mouse.current.leftButton.isPressed)
                        || (Gamepad.current != null && Gamepad.current.buttonSouth.isPressed);
                    float hudScale = Mathf.Clamp(Screen.height / 720f, .75f, 1.25f);
                    creditsScroll += dt * (fast ? 155f : 56f) * hudScale;
                    bool skip = (kbc != null && kbc.escapeKey.wasPressedThisFrame)
                        || (Gamepad.current != null && Gamepad.current.buttonEast.wasPressedThisFrame);
                    if (skip || creditsScroll > 1950f * hudScale + Screen.height)
                    {
                        creditsActive = false;
                        if (player) player.enabled = true;
                        if (menu) menu.ReturnToTitle();
                    }
                }
                return;
            }

            // Handle Victory overlay dismissal
            if (victoryOpen)
            {
                var kbv = Keyboard.current;
                if (kbv != null && (kbv.enterKey.wasPressedThisFrame || kbv.spaceKey.wasPressedThisFrame || kbv.escapeKey.wasPressedThisFrame))
                    victoryOpen = false;
                return;
            }

            // Handle Haven Village Star Reliquary modal
            if (shopOpen)
            {
                var kbs = Keyboard.current;
                if (kbs != null)
                {
                    if (kbs.escapeKey.wasPressedThisFrame || EclipseInput.Pressed(EclipseAction.Interact) || EclipseInput.Pressed(EclipseAction.Map))
                    { shopOpen = false; return; }
                    if (kbs.digit1Key.wasPressedThisFrame) TryPurchaseUpgrade(0);
                    else if (kbs.digit2Key.wasPressedThisFrame) TryPurchaseUpgrade(1);
                    else if (kbs.digit3Key.wasPressedThisFrame) TryPurchaseUpgrade(2);
                }
                return;
            }

            // Toggle Silksong-style In-Game World Map via configurable EclipseInput action (M / Tab / Gamepad).
            if (!transitioning && EclipseInput.Pressed(EclipseAction.Map))
            {
                mapOpen = !mapOpen;
                EclipseAudio.PlayMap(mapOpen);
            }

            // Fast Travel shortcuts [1..5] while World Map is open
            if (mapOpen && !transitioning)
            {
                var kbm = Keyboard.current;
                if (kbm != null)
                {
                    if (kbm.digit1Key.wasPressedThisFrame) TryFastTravel(1);
                    else if (kbm.digit2Key.wasPressedThisFrame) TryFastTravel(2);
                    else if (kbm.digit3Key.wasPressedThisFrame) TryFastTravel(3);
                    else if (kbm.digit4Key.wasPressedThisFrame) TryFastTravel(4);
                    else if (kbm.digit5Key.wasPressedThisFrame) TryFastTravel(5);
                }
            }

            if (transitioning)
            {
                transitionTime += dt;
                if (!switched && transitionTime >= .22f)
                {
                    switched = true;
                    roomRoot.SetActive(false);
                    Destroy(roomRoot);
                    BuildRoom(pendingRoom);
                    player.ArriveAtGate(pendingArrival, pendingFacing);
                    level.Focus(player.transform);
                    follow.SnapNextFrame();
                    Notify(pendingRoom == 2 && furthestRoom == 2 ? "RUINED BELL SANCTUM / SLIDE UNLOCKED" : currentRoom.Name.ToUpperInvariant());
                    SaveProgress();
                }
                if (transitionTime >= .44f)
                {
                    var rigid = player.GetComponent<Rigidbody2D>();
                    rigid.simulated = true;
                    player.ArriveAtGate(pendingArrival, pendingFacing);
                    rigid.interpolation = previousInterpolation;
                    follow.SnapNextFrame();
                    transitioning = false;
                    player.enabled = true;
                }
                return;
            }

            WorldIcon discovered = default;
            if ((arena && arena.DiscoverIcon(view, out discovered)) ||
                (level && level.DiscoverIcon(view, out discovered)))
            {
                if (noticeTime <= 0)
                    Notify("FIELD NOTE UNLOCKED / " + EclipseFieldNotes.Title(discovered) + " / Memories");
            }

            // Seamless edge transitions (just walk through unlocked passages!)
            if (TryFindExit(out var seamlessExit, true))
            {
                string locked = CheckExitLock(seamlessExit);
                if (locked == null)
                {
                    BeginTransition(seamlessExit);
                    return;
                }
                if (lockNoticeCooldown <= 0)
                {
                    Notify(locked);
                    lockNoticeCooldown = 2.0f;
                }
            }

            if (level.TouchesThorn(player.transform.position))
            {
                float away = player.Facing > 0 ? -1 : 1;
                combat.Damage(away);
            }

            if (archiveClaimed && !combat.HasScythe) { combat.Collect(EclipseWeapon.Scythe); SaveProgress(); }
            if (arena && arena.BossDefeated)
            {
                if (roomNumber == 2 && !wardenCleared)
                {
                    wardenCleared = true;
                    CharacterStars += 3;
                    RefreshTraversal();
                    SaveProgress();
                    EclipseAudio.PlayShrine();
                    Notify("WARDEN DEFEATED / AQUEDUCT UNSEALED / +3 STARS");
                }
                else if (roomNumber == 4 && !sovereignCleared)
                {
                    sovereignCleared = true;
                    CharacterStars += 5;
                    SaveProgress();
                    EclipseAudio.PlayShrine();
                    creditsActive = true;
                    creditsTime = 0f;
                    creditsScroll = 0f;
                }
            }

            lanternTime = Mathf.Max(0, lanternTime - Time.deltaTime);
            lanternCooldown = Mathf.Max(0, lanternCooldown - Time.deltaTime);
            if (combat.Weapon != EclipseWeapon.Lantern)
            {
                lanternTime = 0;
                if (EclipseInput.Pressed(EclipseAction.Lantern)) Notify("Equip the lantern with 6 first.");
            }
            if ((EclipseInput.Pressed(EclipseAction.Lantern) || EclipseInput.Pressed(EclipseAction.Attack)) && combat.Weapon == EclipseWeapon.Lantern && lanternCooldown <= 0)
            {
                lanternTime = 4f;
                lanternCooldown = 7f;
                Notify("LANTERN / Hidden memories respond to light.");
            }

            if (currentRoom.MemoryPos.HasValue)
            {
                bool alreadyClaimed = roomNumber == 2 ? memoryClaimed : roomNumber == 4 && archiveClaimed;
                if (!alreadyClaimed && lanternTime > 0 && NearWorld(currentRoom.MemoryPos.Value, 3.2f, 3.2f))
                    memoryRevealed = true;
                level.SetLantern(lanternTime > 0, memoryRevealed && !alreadyClaimed);
            }
            else
            {
                level.SetLantern(lanternTime > 0, false);
            }

            player.Wading = level.IsWading(player.transform.position);

            // Breakable fractured wall in Drowned Aqueduct
            if (roomNumber == 3 && !vaultBroken && currentRoom.BreakableWall.HasValue
                && combat.Attacking && combat.PoseFrame == 2 && EclipseCombat.IsMelee(combat.ActiveWeapon))
            {
                var bw = currentRoom.BreakableWall.Value;
                Vector2 wallPos = new Vector2(bw.X, bw.Y);
                if (NearWorld(wallPos, 2.2f, 2.4f) && (wallPos.x - player.transform.position.x) * combat.AttackFacing >= 0)
                {
                    vaultBroken = true;
                    level.RemoveCrackedWall();
                    SaveProgress();
                    Notify("The fractured seal shatters open.");
                }
            }

            // Auto-activate Save Point Shrine on walk-past (heals & saves automatically!)
            shrineAutoCooldown = Mathf.Max(0f, shrineAutoCooldown - Time.deltaTime);
            if (currentRoom.ShrinePos.HasValue)
            {
                bool nearShrine = NearWorld(currentRoom.ShrinePos.Value, 1.8f, 2.0f);
                if (nearShrine && !inShrineZone && shrineAutoCooldown <= 0f)
                {
                    inShrineZone = true;
                    shrineAutoCooldown = 3.0f;
                    bool needsHeal = combat && combat.Health < combat.MaxHealth;
                    bool newCheckpoint = checkpointRoom != roomNumber;
                    checkpointRoom = roomNumber;
                    player.RememberCheckpoint(currentRoom.ShrinePos.Value + Vector2.up * EclipsePlayer.SpawnLift);
                    level.LightCheckpoint();
                    combat.RestAtShrine();
                    EclipseAudio.PlayShrine();
                    SaveProgress();
                    if (newCheckpoint || needsHeal)
                        Notify("SHRINE LIT / HEALTH RESTORED & PROGRESS SAVED");
                    else
                        Notify("PROGRESS SAVED");
                }
                else if (!nearShrine && !NearWorld(currentRoom.ShrinePos.Value, 2.5f, 2.6f))
                {
                    inShrineZone = false;
                }
            }
            else inShrineZone = false;

            // Auto-recover revealed hidden memories on walk-past
            if (currentRoom.MemoryPos.HasValue && memoryRevealed && NearWorld(currentRoom.MemoryPos.Value, 2.0f, 2.0f))
            {
                if (roomNumber == 2 && !memoryClaimed)
                {
                    memoryClaimed = true; CharacterStars++;
                    level.SetLantern(lanternTime > 0, false);
                    EclipseAudio.PlayChest();
                    SaveProgress();
                    Notify("SANCTUM MEMORY RECOVERED / CHARACTER STAR +1");
                }
                else if (roomNumber == 4 && !archiveClaimed)
                {
                    archiveClaimed = true; CharacterStars++;
                    if (!combat.HasScythe) combat.Collect(EclipseWeapon.Scythe);
                    level.SetLantern(lanternTime > 0, false);
                    EclipseAudio.PlayChest();
                    SaveProgress();
                    Notify("SPIRE MEMORY RECOVERED / CHARACTER STAR +1");
                }
            }

            // Auto-open & collect chests on walk-past
            int autoChest = level.NearbyChest();
            if (autoChest >= 0) CollectChestAuto(autoChest);

            if (!EclipseInput.Pressed(EclipseAction.Interact)) return;

            // Manual doorway / hub arch transitions
            if (TryFindExit(out var doorExit, false))
            {
                string locked = CheckExitLock(doorExit);
                if (locked != null) { Notify(locked); return; }
                if (roomNumber == 3 && doorExit.TargetRoom == 5) villageShortcut = true;
                BeginTransition(doorExit);
                return;
            }

            // Open Star Reliquary Upgrade Altar in Haven Village
            if (roomNumber == 5 && NearWorld(StarAltarPos, 1.8f, 2.0f))
            {
                shopOpen = true;
                mapOpen = false;
                EclipseAudio.PlayMap(true);
                return;
            }
        }

        bool ChestOpened(int id) => id == 0 ? chestOpened : (secretOpenedMask & (1 << (id - 1))) != 0;

        void CollectChestAuto(int id)
        {
            bool unlockedMoonSeal = false;
            if (!ChestOpened(id))
            {
                if (id == 0) { chestOpened = true; RefreshTraversal(); unlockedMoonSeal = true; }
                else secretOpenedMask |= 1 << (id - 1);
                EclipseAudio.PlayChest();
            }
            bool newlyClaimed = false;
            if (id == 0) { if (!chestStarClaimed) { chestStarClaimed = true; newlyClaimed = true; } }
            else
            {
                int flag = 1 << (id - 1);
                if ((secretClaimedMask & flag) == 0) { secretClaimedMask |= flag; newlyClaimed = true; }
            }
            if (!unlockedMoonSeal && !newlyClaimed) return;
            int stars = newlyClaimed ? EclipseIllustratedLevel.ChestStars(id) : 0;
            int energy = newlyClaimed ? EclipseIllustratedLevel.ChestEnergy(id) : 0;
            if (stars > 0) CharacterStars += stars;
            if (energy > 0) combat.GainEnergy(energy);
            level.SetChestState(id, true, true);
            SaveProgress();
            if (unlockedMoonSeal)
                Notify("MOON SEAL / SPRINT + LEDGE + GRAPPLE UNLOCKED / +" + stars + " STARS");
            else
                Notify("RELIQUARY CLAIMED / CHARACTER STARS +" + stars + (energy > 0 ? " / ENERGY +" + energy : ""));
        }

        void TryPurchaseUpgrade(int slot)
        {
            if (CreativeMode) { Notify("CREATIVE MODE / All upgrades already at MAX."); return; }
            if (slot == 0)
            {
                if (vitalityLevel >= VitalityCosts.Length) { Notify("VITALITY VESSEL ALREADY MAXED"); return; }
                int cost = VitalityCosts[vitalityLevel];
                if (CharacterStars < cost) { Notify("NEED " + cost + " CHARACTER STARS"); return; }
                CharacterStars -= cost;
                vitalityLevel++;
                combat.SetUpgrades(vitalityLevel, focusLevel, edgeLevel, true);
                EclipseAudio.PlayChest();
                SaveProgress();
                Notify("VITALITY VESSEL LV." + vitalityLevel + " / MAX HP " + combat.MaxHealth);
            }
            else if (slot == 1)
            {
                if (focusLevel >= FocusCosts.Length) { Notify("ECLIPSE FOCUS ALREADY MAXED"); return; }
                int cost = FocusCosts[focusLevel];
                if (CharacterStars < cost) { Notify("NEED " + cost + " CHARACTER STARS"); return; }
                CharacterStars -= cost;
                focusLevel++;
                combat.SetUpgrades(vitalityLevel, focusLevel, edgeLevel);
                EclipseAudio.PlayChest();
                SaveProgress();
                Notify("ECLIPSE FOCUS LV." + focusLevel + " / +" + (focusLevel * 25) + "% ENERGY GAIN");
            }
            else if (slot == 2)
            {
                if (edgeLevel >= EdgeCosts.Length) { Notify("CRIMSON EDGE ALREADY MAXED"); return; }
                int cost = EdgeCosts[edgeLevel];
                if (CharacterStars < cost) { Notify("NEED " + cost + " CHARACTER STARS"); return; }
                CharacterStars -= cost;
                edgeLevel++;
                combat.SetUpgrades(vitalityLevel, focusLevel, edgeLevel);
                EclipseAudio.PlayChest();
                SaveProgress();
                Notify("CRIMSON EDGE LV." + edgeLevel + " / +" + edgeLevel + " WEAPON DAMAGE");
            }
        }

        void TryFastTravel(int targetRoom)
        {
            if (transitioning || targetRoom < 1 || targetRoom > EclipseWorldMap.RoomCount) return;
            bool visited = CreativeMode || (visitedRoomsMask & (1 << (targetRoom - 1))) != 0;
            if (!visited) { Notify("DISCOVER THIS BIOME BEFORE FAST TRAVELING"); return; }
            var dest = EclipseWorldMap.Get(targetRoom);
            if (!dest.ShrinePos.HasValue) return;
            mapOpen = false;
            checkpointRoom = targetRoom;
            combat.RestAtShrine();
            EclipseAudio.PlayShrine();
            if (targetRoom == roomNumber)
            {
                player.SetCheckpoint(dest.ShrinePos.Value + Vector2.up * EclipsePlayer.SpawnLift);
                level.LightCheckpoint();
                SaveProgress();
                Notify("RETURNED TO " + dest.Name.ToUpperInvariant() + " SHRINE");
                return;
            }
            BeginTransition(new ExitDef
            {
                TargetRoom = targetRoom,
                ArrivalPosition = dest.ShrinePos.Value,
                ArrivalFacing = 1f,
                Label = dest.Name
            });
        }

        void BeginTransition(ExitDef exit)
        {
            if (transitioning) return;
            mapOpen = false;
            player.ShowPose(NoaPose.Door, .24f);
            pendingRoom = exit.TargetRoom;
            pendingFacing = exit.ArrivalFacing;
            pendingArrival = exit.ArrivalPosition + Vector2.up * EclipsePlayer.SpawnLift;
            transitioning = true;
            switched = false;
            transitionTime = 0;
            combat.SetArena(null);
            player.enabled = false;
            var rigid = player.GetComponent<Rigidbody2D>();
            previousInterpolation = rigid.interpolation;
            rigid.interpolation = RigidbodyInterpolation2D.None;
            rigid.linearVelocity = Vector2.zero;
            rigid.simulated = false;
        }

        Sprite starAltarSprite;
        Texture2D starAltarTex;

        void BuildStarAltarVisual()
        {
            if (!starAltarSprite)
            {
                const int n = 128;
                starAltarTex = new Texture2D(n, n, TextureFormat.RGBA32, false);
                var px = new Color[n * n];
                Color ink = new Color(.035f, .02f, .05f, 1f);
                Color stoneDark = new Color(.13f, .10f, .19f, 1f);
                Color stoneRim = new Color(.36f, .30f, .46f, 1f);
                Color gold = new Color(1f, .82f, .30f, 1f);
                Color goldGlow = new Color(1f, .94f, .68f, 1f);
                for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
                {
                    float u = (x + .5f) / n * 2f - 1f, v = (y + .5f) / n;
                    float ax = Mathf.Abs(u);
                    Color c = Color.clear;
                    // Stepped gothic stone pedestal with carved bowl
                    bool step1 = v < .10f && ax < .52f;
                    bool step2 = v >= .10f && v < .19f && ax < .38f;
                    bool pillar = v >= .19f && v < .48f && ax < Mathf.Lerp(.24f, .17f, (v - .19f) / .29f);
                    bool bowl = v >= .46f && v < .56f && ax < Mathf.Lerp(.20f, .36f, (v - .46f) / .10f);
                    if (step1 || step2 || pillar || bowl)
                    {
                        float maxW = step1 ? .52f : step2 ? .38f : bowl ? Mathf.Lerp(.20f, .36f, (v - .46f) / .10f) : Mathf.Lerp(.24f, .17f, (v - .19f) / .29f);
                        bool edge = ax > maxW - .035f || (bowl && v > .535f) || (step1 && v < .025f);
                        c = edge ? ink : (u > .04f ? Color.Lerp(stoneDark, stoneRim, .55f) : stoneDark);
                    }
                    // Floating 4-point golden Eclipse Star above the pedestal + soft golden aura
                    float sy = v - .74f;
                    float r = Mathf.Sqrt(u * u + sy * sy);
                    float starDist = Mathf.Pow(Mathf.Abs(u), .65f) + Mathf.Pow(Mathf.Abs(sy), .65f);
                    if (starDist < .34f)
                    {
                        c = starDist > .29f ? ink : Color.Lerp(goldGlow, gold, starDist / .29f);
                    }
                    else if (r < .38f && c.a < .01f)
                    {
                        float halo = Mathf.Pow(Mathf.Clamp01(1f - r / .38f), 2.2f) * .38f;
                        c = new Color(1f, .82f, .32f, halo);
                    }
                    px[y * n + x] = c;
                }
                starAltarTex.SetPixels(px); starAltarTex.Apply();
                starAltarTex.filterMode = FilterMode.Bilinear; starAltarTex.wrapMode = TextureWrapMode.Clamp;
                starAltarSprite = Sprite.Create(starAltarTex, new Rect(0, 0, n, n), new Vector2(.5f, 0f), n);
            }
            var obj = new GameObject("Star Reliquary Altar");
            obj.transform.SetParent(roomRoot.transform, false);
            obj.transform.position = StarAltarPos;
            obj.transform.localScale = new Vector3(2.2f, 2.2f, 1f);
            var sr = obj.AddComponent<SpriteRenderer>();
            sr.sprite = starAltarSprite;
            sr.sortingOrder = 3;
            if (material) sr.sharedMaterial = material;
        }

        GameObject Shape(string label, Vector2 position, Vector2 size, Color color, int order)
        {
            var obj = new GameObject(label);
            obj.transform.position = position;
            obj.transform.localScale = new Vector3(size.x, size.y, 1);
            var renderer = obj.AddComponent<SpriteRenderer>();
            renderer.sprite = square;
            renderer.color = color;
            renderer.sortingOrder = order;
            if (material) renderer.sharedMaterial = material;
            return obj;
        }

        void DrawWorldMap(float hudScale)
        {
            if (Event.current.type != EventType.Repaint) return;
            var ui = EclipseCanvasUi.Hud;
            var white = Texture2D.whiteTexture;
            float mw = Mathf.Min(Screen.width * .72f, 640f * hudScale);
            float mh = Mathf.Min(Screen.height * .62f, 360f * hudScale);
            float mx = (Screen.width - mw) * .5f, my = (Screen.height - mh) * .5f;

            // Panel backdrop & border
            ui.Image(new Rect(mx, my, mw, mh), white, new Color(.035f, .025f, .055f, .92f), ScaleMode.StretchToFill);
            ui.Image(new Rect(mx, my, mw, 2), white, Rose, ScaleMode.StretchToFill);
            ui.Image(new Rect(mx, my + mh - 2, mw, 2), white, Rose, ScaleMode.StretchToFill);
            ui.Image(new Rect(mx, my, 2, mh), white, Rose, ScaleMode.StretchToFill);
            ui.Image(new Rect(mx + mw - 2, my, 2, mh), white, Rose, ScaleMode.StretchToFill);

            ui.Text(new Rect(mx + 14, my + 10, mw - 28, 28), "ECLIPSE WORLD MAP   [ " + EclipseInput.KeyLabel(EclipseAction.Map) + " ]", 17 * hudScale, Rose, true, TextAnchor.MiddleCenter);

            // Connection lines between rooms: (1-2), (2-3), (3-4), (1-5), (5-3)
            int[,] links = { { 1, 2 }, { 2, 3 }, { 3, 4 }, { 1, 5 }, { 5, 3 } };
            for (int i = 0; i < links.GetLength(0); i++)
            {
                var ra = EclipseWorldMap.Get(links[i, 0]);
                var rb = EclipseWorldMap.Get(links[i, 1]);
                Vector2 pa = new Vector2(mx + ra.MapNode.x * mw, my + ra.MapNode.y * mh);
                Vector2 pb = new Vector2(mx + rb.MapNode.x * mw, my + rb.MapNode.y * mh);
                Vector2 minP = Vector2.Min(pa, pb);
                float dx = Mathf.Abs(pb.x - pa.x), dy = Mathf.Abs(pb.y - pa.y);
                if (dx > dy)
                    ui.Image(new Rect(minP.x, (pa.y + pb.y) * .5f - 1.5f, dx, 3f), white, new Color(.75f, .62f, .82f, .45f), ScaleMode.StretchToFill);
                else
                    ui.Image(new Rect((pa.x + pb.x) * .5f - 1.5f, minP.y, 3f, dy), white, new Color(.75f, .62f, .82f, .45f), ScaleMode.StretchToFill);
            }

            bool mouseClicked = Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;
            Vector2 clickGui = mouseClicked
                ? new Vector2(Mouse.current.position.ReadValue().x, Screen.height - Mouse.current.position.ReadValue().y)
                : new Vector2(-1000f, -1000f);

            // Room nodes
            for (int r = 1; r <= EclipseWorldMap.RoomCount; r++)
            {
                var data = EclipseWorldMap.Get(r);
                bool visited = CreativeMode || (visitedRoomsMask & (1 << (r - 1))) != 0;
                bool current = r == roomNumber;
                float nw = 132f * hudScale, nh = 52f * hudScale;
                float nx = mx + data.MapNode.x * mw - nw * .5f;
                float ny = my + data.MapNode.y * mh - nh * .5f;
                Rect nodeRect = new Rect(nx, ny, nw, nh);
                if (mouseClicked && visited && nodeRect.Contains(clickGui)) TryFastTravel(r);
                Color fill = current ? new Color(.55f, .18f, .34f, .92f)
                           : visited ? new Color(.14f, .12f, .22f, .92f)
                           : new Color(.07f, .06f, .10f, .75f);
                Color border = current ? new Color(1f, .82f, .88f, 1f) : visited ? Rose : new Color(.45f, .42f, .52f, .5f);
                ui.Image(nodeRect, white, fill, ScaleMode.StretchToFill);
                ui.Image(new Rect(nx, ny, nw, 2), white, border, ScaleMode.StretchToFill);
                ui.Image(new Rect(nx, ny + nh - 2, nw, 2), white, border, ScaleMode.StretchToFill);
                ui.Image(new Rect(nx, ny, 2, nh), white, border, ScaleMode.StretchToFill);
                ui.Image(new Rect(nx + nw - 2, ny, 2, nh), white, border, ScaleMode.StretchToFill);

                string label = visited ? "[" + r + "] " + data.Name.ToUpperInvariant() : "???";
                ui.Text(new Rect(nx + 4, ny + 4, nw - 8, nh - 14), label, 11 * hudScale, current ? Color.white : visited ? Rose : new Color(.55f, .55f, .65f), true, TextAnchor.MiddleCenter);

                // Shrine / Boss markers on visited rooms
                if (visited && data.ShrinePos.HasValue)
                {
                    float dot = 5f * hudScale;
                    Color shrineCol = r == checkpointRoom ? new Color(1f, .88f, .35f, 1f) : new Color(.95f, .72f, .82f, .75f);
                    ui.Image(new Rect(nx + 6 * hudScale, ny + nh - dot - 5 * hudScale, dot, dot), white, shrineCol, ScaleMode.StretchToFill);
                }
                if (visited && ((r == 2 && !wardenCleared) || (r == 4 && !sovereignCleared)))
                {
                    float dot = 6f * hudScale;
                    ui.Image(new Rect(nx + nw - dot - 6 * hudScale, ny + nh - dot - 5 * hudScale, dot, dot), white, new Color(1f, .20f, .28f, .95f), ScaleMode.StretchToFill);
                }

                // Pulsing player location dot inside current room
                if (current && player)
                {
                    float px = Mathf.Clamp01((player.transform.position.x - data.Bounds.xMin) / Mathf.Max(1f, data.Bounds.width));
                    float dot = (6f + 1.5f * Mathf.Sin(Time.unscaledTime * 7f)) * hudScale;
                    float dxPos = nx + 10 * hudScale + px * (nw - 20 * hudScale) - dot * .5f;
                    float dyPos = ny + nh - dot - 4 * hudScale;
                    ui.Image(new Rect(dxPos - 1, dyPos - 1, dot + 2, dot + 2), white, new Color(.08f, .02f, .05f, .9f), ScaleMode.StretchToFill);
                    ui.Image(new Rect(dxPos, dyPos, dot, dot), white, Color.white, ScaleMode.StretchToFill);
                }
            }

            ui.Text(new Rect(mx + 14, my + mh - 32, mw - 28, 22), "CLICK ROOM OR PRESS [1-5] TO FAST TRAVEL   /   GOLD: SHRINE   RED: BOSS", 11 * hudScale, new Color(1, 1, 1, .84f), false, TextAnchor.MiddleCenter);
        }

        void DrawStarShop(float hudScale)
        {
            if (Event.current.type != EventType.Repaint) return;
            var ui = EclipseCanvasUi.Hud;
            var white = Texture2D.whiteTexture;
            float pw = Mathf.Min(Screen.width * .68f, 560f * hudScale);
            float ph = 300f * hudScale;
            float px = (Screen.width - pw) * .5f, py = (Screen.height - ph) * .5f;

            ui.Image(new Rect(px, py, pw, ph), white, new Color(.04f, .025f, .065f, .94f), ScaleMode.StretchToFill);
            ui.Image(new Rect(px, py, pw, 2), white, new Color(1f, .84f, .36f, .95f), ScaleMode.StretchToFill);
            ui.Image(new Rect(px, py + ph - 2, pw, 2), white, Rose, ScaleMode.StretchToFill);
            ui.Text(new Rect(px + 16, py + 12, pw - 32, 30), "STAR RELIQUARY  /  " + CharacterStars + " STARS AVAILABLE", 18 * hudScale, new Color(1f, .86f, .42f), true, TextAnchor.MiddleCenter);

            bool clicked = Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;
            Vector2 clickGui = clicked
                ? new Vector2(Mouse.current.position.ReadValue().x, Screen.height - Mouse.current.position.ReadValue().y)
                : new Vector2(-1000f, -1000f);

            int vLv = CreativeMode ? 3 : vitalityLevel;
            int fLv = CreativeMode ? 2 : focusLevel;
            int eLv = CreativeMode ? 2 : edgeLevel;
            string[] names = {
                "[1] VITALITY VESSEL (+2 MAX HP)",
                "[2] ECLIPSE FOCUS (+25% ENERGY GAIN)",
                "[3] CRIMSON EDGE (+1 WEAPON DMG)"
            };
            int[] levels = { vLv, fLv, eLv };
            int[] maxLevels = { VitalityCosts.Length, FocusCosts.Length, EdgeCosts.Length };
            int[][] costTable = { VitalityCosts, FocusCosts, EdgeCosts };

            for (int i = 0; i < 3; i++)
            {
                float ry = py + 58 * hudScale + i * 64 * hudScale;
                Rect rowRect = new Rect(px + 20 * hudScale, ry, pw - 40 * hudScale, 52 * hudScale);
                bool maxed = levels[i] >= maxLevels[i];
                int cost = maxed ? 0 : costTable[i][levels[i]];
                bool canBuy = !CreativeMode && !maxed && CharacterStars >= cost;
                if (clicked && rowRect.Contains(clickGui)) TryPurchaseUpgrade(i);
                ui.Image(rowRect, white, canBuy ? new Color(.22f, .10f, .20f, .92f) : new Color(.10f, .08f, .14f, .85f), ScaleMode.StretchToFill);
                ui.Image(new Rect(rowRect.x, rowRect.y, rowRect.width, 1.5f), white, canBuy ? Rose : new Color(.5f, .45f, .6f, .4f), ScaleMode.StretchToFill);
                ui.Text(new Rect(rowRect.x + 12, rowRect.y + 4, rowRect.width * .68f, rowRect.height - 8), names[i] + "  LV." + levels[i] + "/" + maxLevels[i], 13 * hudScale, Color.white, true, TextAnchor.MiddleLeft);
                string tag = maxed ? "MAXED" : cost + " STARS";
                ui.Text(new Rect(rowRect.x + rowRect.width * .68f, rowRect.y + 4, rowRect.width * .30f, rowRect.height - 8), tag, 14 * hudScale, maxed ? new Color(1f, .86f, .42f) : canBuy ? Rose : new Color(.6f, .55f, .65f), true, TextAnchor.MiddleRight);
            }
            ui.Text(new Rect(px + 16, py + ph - 34, pw - 32, 24), "PRESS [1-3] OR CLICK TO UPGRADE   /   [ESC / E] CLOSE", 12 * hudScale, new Color(1, 1, 1, .8f), false, TextAnchor.MiddleCenter);
        }

        void DrawVictoryScreen(float hudScale)
        {
            if (Event.current.type != EventType.Repaint) return;
            var ui = EclipseCanvasUi.Hud;
            var white = Texture2D.whiteTexture;
            ui.Image(new Rect(0, 0, Screen.width, Screen.height), white, new Color(.02f, .01f, .04f, .76f), ScaleMode.StretchToFill);
            float vw = Mathf.Min(Screen.width * .66f, 540f * hudScale);
            float vh = 320f * hudScale;
            float vx = (Screen.width - vw) * .5f, vy = (Screen.height - vh) * .5f;
            ui.Image(new Rect(vx, vy, vw, vh), white, new Color(.06f, .03f, .09f, .96f), ScaleMode.StretchToFill);
            ui.Image(new Rect(vx, vy, vw, 2.5f), white, new Color(1f, .84f, .36f, 1f), ScaleMode.StretchToFill);
            ui.Image(new Rect(vx, vy + vh - 2.5f, vw, 2.5f), white, Rose, ScaleMode.StretchToFill);

            int explored = 0;
            for (int i = 0; i < EclipseWorldMap.RoomCount; i++) if ((visitedRoomsMask & (1 << i)) != 0) explored++;
            int bosses = (wardenCleared ? 1 : 0) + (sovereignCleared ? 1 : 0);

            ui.Text(new Rect(vx, vy + 22 * hudScale, vw, 38 * hudScale), "ECLIPSE CONQUERED", 28 * hudScale, new Color(1f, .88f, .46f), true, TextAnchor.MiddleCenter);
            ui.Text(new Rect(vx, vy + 66 * hudScale, vw, 24 * hudScale), "THE SPIRE SOVEREIGN HAS FALLEN BENEATH THE BLOOD MOON", 13 * hudScale, Rose, false, TextAnchor.MiddleCenter);
            ui.Text(new Rect(vx + 36, vy + 114 * hudScale, vw - 72, 26 * hudScale), "HEROINE: " + combat.HeroName.ToUpperInvariant() + "   /   MODE: " + (CreativeMode ? "CREATIVE" : "NORMAL"), 15 * hudScale, Color.white, true, TextAnchor.MiddleCenter);
            ui.Text(new Rect(vx + 36, vy + 148 * hudScale, vw - 72, 26 * hudScale), "BIOMES EXPLORED: " + explored + " / " + EclipseWorldMap.RoomCount + "   (" + Mathf.RoundToInt(explored * 100f / EclipseWorldMap.RoomCount) + "%)", 15 * hudScale, Color.white, false, TextAnchor.MiddleCenter);
            ui.Text(new Rect(vx + 36, vy + 180 * hudScale, vw - 72, 26 * hudScale), "BOSSES VANQUISHED: " + bosses + " / 2   /   STARS: " + CharacterStars, 15 * hudScale, Color.white, false, TextAnchor.MiddleCenter);
            ui.Text(new Rect(vx + 36, vy + 212 * hudScale, vw - 72, 26 * hudScale), "MAX HP: " + combat.MaxHealth + "   /   BONUS DMG: +" + combat.BonusDamage, 14 * hudScale, Rose, false, TextAnchor.MiddleCenter);

            Rect contRect = new Rect(vx + vw * .22f, vy + vh - 58 * hudScale, vw * .56f, 38 * hudScale);
            ui.Image(contRect, white, new Color(.55f, .18f, .34f, .92f), ScaleMode.StretchToFill);
            ui.Text(contRect, "[ ENTER / CLICK ] CONTINUE EXPLORING", 14 * hudScale, Color.white, true, TextAnchor.MiddleCenter);
            if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
            {
                Vector2 clickGui = new Vector2(Mouse.current.position.ReadValue().x, Screen.height - Mouse.current.position.ReadValue().y);
                if (contRect.Contains(clickGui)) victoryOpen = false;
            }
        }

        void DrawCreditsScreen(float hudScale)
        {
            if (Event.current.type != EventType.Repaint) return;
            var ui = EclipseCanvasUi.Hud;
            var white = Texture2D.whiteTexture;
            float fade = Mathf.SmoothStep(0f, 1f, (creditsTime - 0.7f) / 1.7f);
            ui.Image(new Rect(0, 0, Screen.width, Screen.height), white, new Color(0f, 0f, 0f, fade), ScaleMode.StretchToFill);
            if (creditsTime < 2.2f) return;

            float textFade = Mathf.SmoothStep(0f, 1f, (creditsTime - 2.2f) / 0.8f);
            int explored = 0;
            for (int i = 0; i < EclipseWorldMap.RoomCount; i++) if ((visitedRoomsMask & (1 << i)) != 0) explored++;
            Color gold = new Color(1f, .86f, .44f, textFade);
            Color crimson = new Color(Rose.r, Rose.g, Rose.b, textFade);
            Color paper = new Color(1f, 1f, 1f, textFade * .92f);
            Color muted = new Color(.74f, .76f, .84f, textFade * .80f);

            float y = Screen.height + 40f * hudScale - creditsScroll;
            void Line(string text, float size, Color color, bool bold, float gap)
            {
                float h = (size + 14f) * hudScale;
                if (y + h > -40f && y < Screen.height + 40f)
                    ui.Text(new Rect(0, y, Screen.width, h), text, size * hudScale, color, bold, TextAnchor.MiddleCenter);
                y += gap * hudScale;
            }

            Line("PROJECT ECLIPSE", 44f, crimson, true, 58f);
            Line("THE CRIMSON AFTERIMAGE", 17f, gold, false, 110f);

            Line("CREATED & DIRECTED BY", 14f, muted, false, 28f);
            Line("doanduc", 30f, paper, true, 88f);

            Line("GAME DESIGN & PROGRAMMING", 14f, muted, false, 28f);
            Line("doanduc", 24f, paper, true, 78f);

            Line("ART DIRECTION & WORLD DESIGN", 14f, muted, false, 28f);
            Line("doanduc", 24f, paper, true, 78f);

            Line("COMBAT & LEVEL DESIGN", 14f, muted, false, 28f);
            Line("doanduc", 24f, paper, true, 78f);

            Line("SOUND & ATMOSPHERE", 14f, muted, false, 28f);
            Line("doanduc", 24f, paper, true, 108f);

            Line("STARRING", 14f, muted, false, 32f);
            Line("NOA  —  THE CRIMSON ECLIPSE", 19f, crimson, true, 36f);
            Line("LILY  —  THE SOLAR BLOOM", 19f, gold, true, 108f);

            Line("YOUR JOURNEY", 14f, muted, false, 32f);
            Line("HEROINE: " + (combat ? combat.HeroName.ToUpperInvariant() : "NOA"), 17f, paper, false, 30f);
            Line("BIOMES EXPLORED: " + explored + " / " + EclipseWorldMap.RoomCount, 17f, paper, false, 30f);
            Line("CHARACTER STARS: " + CharacterStars, 17f, gold, false, 120f);

            Line("THANK YOU FOR PLAYING", 26f, gold, true, 46f);
            Line("Beneath the Blood Moon, every shadow remembers.", 16f, muted, false, 96f);
            Line("© doanduc", 16f, paper, true, 80f);

            ui.Text(new Rect(0, Screen.height - 34f * hudScale, Screen.width - 20f * hudScale, 24f * hudScale),
                "[ HOLD SPACE / CLICK ] FAST FORWARD   /   [ ESC ] RETURN TO MENU",
                12f * hudScale, new Color(1f, 1f, 1f, .45f * textFade), false, TextAnchor.MiddleRight);
        }

        void DrawEquipmentBar()
        {
            if (!combat || !arena || Event.current.type != EventType.Repaint) return;
            var ui = EclipseCanvasUi.Hud;
            var white = Texture2D.whiteTexture;
            float hudScale = Mathf.Clamp(Screen.height / 720f, .75f, 1.25f);
            float scale = Mathf.Min(hudScale * .48f, (Screen.width - 28f) / 820f);
            float slot = 73 * scale, gap = 7 * scale;
            const int slotCount = 6;
            float width = slot * slotCount + gap * (slotCount - 1), x = Screen.width - width - 12 * hudScale, y = 81 * hudScale + 5;
            for (int i = 0; i < slotCount; i++)
            {
                bool lantern = i == 5, empty = false;
                var weapon = i < 5 ? (EclipseWeapon)(i + 1) : EclipseWeapon.None;
                bool unlocked = lantern || (!empty && combat.Owns(weapon));
                bool selected = lantern ? combat.Weapon == EclipseWeapon.Lantern : !empty && combat.Weapon == weapon && weapon != EclipseWeapon.None;
                Rect r = new Rect(x + i * (slot + gap), y, slot, slot);
                float edge = selected ? 1.5f : 1f;
                Color border = selected ? new Color(Rose.r, Rose.g, Rose.b, .85f) : new Color(.78f, .85f, 1, empty ? .15f : .32f);
                ui.Image(r, white, selected ? new Color(.65f, .25f, .45f, .09f) : new Color(.70f, .85f, 1, .035f), ScaleMode.StretchToFill);
                ui.Image(new Rect(r.x, r.y, r.width, edge), white, border, ScaleMode.StretchToFill);
                ui.Image(new Rect(r.x, r.yMax - edge, r.width, edge), white, border, ScaleMode.StretchToFill);
                ui.Image(new Rect(r.x, r.y + edge, edge, r.height - 2 * edge), white, border, ScaleMode.StretchToFill);
                ui.Image(new Rect(r.xMax - edge, r.y + edge, edge, r.height - 2 * edge), white, border, ScaleMode.StretchToFill);
                var icon = empty ? null : arena.WeaponIcon(lantern ? EclipseWeapon.Lantern : weapon);
                if (icon)
                {
                    Rect uv = icon.rect;
                    uv = new Rect(uv.x / icon.texture.width, uv.y / icon.texture.height, uv.width / icon.texture.width, uv.height / icon.texture.height);
                    ui.Image(new Rect(r.x + 13 * scale, r.y + 13 * scale, 47 * scale, 47 * scale), icon.texture, unlocked ? Color.white : new Color(.65f, .65f, .75f, .22f), ScaleMode.StretchToFill, uv);
                }
                ui.Text(new Rect(r.x + 4 * scale, r.y + 3 * scale, 18 * scale, 18 * scale), ((i + 1) % 10).ToString(), 16 * scale, selected ? Rose : Color.white, true, TextAnchor.MiddleLeft);
                if (lantern && lanternCooldown > 0) ui.Text(new Rect(r.x + 2 * scale, r.y + 25 * scale, r.width - 4 * scale, 15 * scale), lanternTime > 0 ? "ON" : lanternCooldown.ToString("0.0") + "s", 10 * scale, Rose, true, TextAnchor.MiddleCenter);
                if (!unlocked && !empty) ui.Text(new Rect(r.x + 3 * scale, r.y + 52 * scale, r.width - 6 * scale, 18 * scale), "LOCKED", 12 * scale, new Color(.91f, .64f, .72f), true, TextAnchor.MiddleCenter);
            }
        }

        void OnGUI()
        {
            if (Event.current.type != EventType.Repaint) return;
            if (!player || (menu && menu.Visible)) { EclipseCanvasUi.Hud.Hide(); return; }
            EclipseCanvasUi.Hud.Begin();
            float hudScale = Mathf.Clamp(Screen.height / 720f, .75f, 1.25f);
            float margin = 12 * hudScale, width = Screen.width - 2 * margin;
            float row = 23 * hudScale;
            var hud = EclipseCanvasUi.Hud;
            Color glassText = new Color(1, 1, 1, .86f);
            Color glassRose = new Color(Rose.r, Rose.g, Rose.b, .91f);
            if (Event.current.type == EventType.Repaint)
            {
                hud.Image(new Rect(margin, margin, width, row * 3), Texture2D.whiteTexture, new Color(.045f, .055f, .09f, .16f), ScaleMode.StretchToFill);
                hud.Image(new Rect(margin, margin, width, 1), Texture2D.whiteTexture, new Color(.8f, .86f, 1, .28f), ScaleMode.StretchToFill);
            }
            string objective = currentRoom != null ? currentRoom.Objective : "";
            if (!CreativeMode && arena && roomNumber != 5)
            {
                int rem = roomNumber == 4 ? arena.RemainingNonBossGuards : arena.RemainingGuards;
                if (rem > 0) objective += "  [" + rem + " FOES LEFT]";
            }
            EclipseGlyphText.Draw(new Rect(margin + 6, margin, width * .30f - 10, row), currentRoom.Name.ToUpperInvariant(), 16 * hudScale, glassRose);
            EclipseGlyphText.Draw(new Rect(margin + width * .30f, margin, width * .49f, row), objective, 14 * hudScale, glassText, false, TextAnchor.MiddleCenter);
            string heroBadge = (CreativeMode ? "[CREATIVE] " : "") + combat.HeroName.ToUpperInvariant() + " / " + CharacterStars + " STARS";
            EclipseGlyphText.Draw(new Rect(margin + width * .74f, margin, width * .26f - 6, row), heroBadge, 15 * hudScale, glassRose, true, TextAnchor.MiddleRight);
            if (combat)
            {
                float healthWidth = width * .19f, pip = healthWidth / Mathf.Max(1, combat.MaxHealth);
                for (int i = 0; i < combat.MaxHealth; i++)
                {
                    float x = margin + 6 + i * pip;
                    float py = margin + row + row * .26f, ph = row * .48f, pw = Mathf.Max(2f, pip - 2.5f);
                    bool full = i < combat.Health;
                    hud.Image(new Rect(x, py, pw, ph), Texture2D.whiteTexture, full ? new Color(.98f, .24f, .44f, .94f) : new Color(.20f, .06f, .12f, .62f), ScaleMode.StretchToFill);
                    if (full) hud.Image(new Rect(x, py, pw, Mathf.Max(1.5f, ph * .28f)), Texture2D.whiteTexture, new Color(1f, .86f, .92f, .42f), ScaleMode.StretchToFill);
                }
                EclipseGlyphText.Draw(new Rect(margin + width * .21f, margin + row, width * .20f, row), combat.Health + "/" + combat.MaxHealth + "  " + (combat.Weapon == EclipseWeapon.None ? "Unarmed" : EclipseCombat.WeaponName(combat.Weapon)), 14 * hudScale, glassText);

                // Visual Eclipse Energy gauge with 30% (Hero Skill) & 50% (Bind) threshold notches
                float ex = margin + width * .42f, ey = margin + row + row * .26f, ew = width * .16f, eh = row * .48f;
                float eRatio = Mathf.Clamp01(combat.EclipseEnergy / (float)EclipseCombat.MaxEnergy);
                hud.Image(new Rect(ex - 1, ey - 1, ew + 2, eh + 2), Texture2D.whiteTexture, new Color(.14f, .05f, .12f, .78f), ScaleMode.StretchToFill);
                Color eColor = combat.EclipseEnergy >= EclipseCombat.BindCost ? new Color(1f, .48f, .76f, .96f) : new Color(.74f, .32f, .64f, .88f);
                if (eRatio > 0f) hud.Image(new Rect(ex, ey, ew * eRatio, eh), Texture2D.whiteTexture, eColor, ScaleMode.StretchToFill);
                hud.Image(new Rect(ex + ew * .30f, ey - 1, 1.5f, eh + 2), Texture2D.whiteTexture, new Color(1f, .90f, .55f, .75f), ScaleMode.StretchToFill);
                hud.Image(new Rect(ex + ew * (EclipseCombat.BindCost / (float)EclipseCombat.MaxEnergy), ey - 1, 1.5f, eh + 2), Texture2D.whiteTexture, new Color(1f, 1f, 1f, .85f), ScaleMode.StretchToFill);

                string bindState = combat.Health >= combat.MaxHealth ? "FULL" : combat.EclipseEnergy >= EclipseCombat.BindCost ? "BIND READY" : "BIND " + EclipseCombat.BindCost + "%";
                EclipseGlyphText.Draw(new Rect(margin + width * .59f, margin + row, width * .18f, row), combat.EclipseEnergy + "% / " + EclipseInput.KeyLabel(EclipseAction.Bind) + " " + bindState, 13 * hudScale, glassRose);
                EclipseGlyphText.Draw(new Rect(margin + width * .77f, margin + row, width * .23f - 6, row), "SKILL / " + (combat.SkillRemaining > 0 ? combat.SkillRemaining.ToString("0.0") + "s" : "READY"), 14 * hudScale, glassRose, true, TextAnchor.MiddleRight);
            }
            string lanternState = lanternTime > 0 ? "ACTIVE " + lanternTime.ToString("0.0") + "s" : lanternCooldown > 0 ? lanternCooldown.ToString("0.0") + "s" : "READY";
            EclipseGlyphText.Draw(new Rect(margin + 6, margin + row * 2, width * .52f - 6, row), EclipseInput.KeyLabel(EclipseAction.Left) + "/" + EclipseInput.KeyLabel(EclipseAction.Right) + " MOVE  " + EclipseInput.KeyLabel(EclipseAction.Jump) + " JUMP  " + EclipseInput.KeyLabel(EclipseAction.Down) + " FAST FALL  " + EclipseInput.KeyLabel(EclipseAction.Dash) + " DASH  " + EclipseInput.KeyLabel(EclipseAction.Attack) + " ATK  " + EclipseInput.KeyLabel(EclipseAction.Map) + " MAP", 12.5f * hudScale, glassText, false);
            EclipseGlyphText.Draw(new Rect(margin + width * .53f, margin + row * 2, width * .24f, row), EclipseInput.KeyLabel(EclipseAction.EquipLantern) + " / " + EclipseInput.KeyLabel(EclipseAction.Lantern) + " LANTERN " + lanternState, 13 * hudScale, glassText, false);
            string traversal = (player.SprintUnlocked ? "SPRINT" : "SPRINT LOCKED") + " / " + (player.LedgeUnlocked ? "LEDGE" : "LEDGE LOCKED") + " / " + (player.GrappleUnlocked ? "GRAPPLE" : "GRAPPLE LOCKED");
            EclipseGlyphText.Draw(new Rect(margin + width * .77f, margin + row * 2, width * .23f - 6, row), traversal, 12 * hudScale, glassRose, true, TextAnchor.MiddleRight);
            if (combat)
                EclipseGlyphText.Draw(new Rect(margin, margin + row * 3, width, row), EclipseInput.KeyLabel(EclipseAction.CharacterSkill) + "  " + combat.SignatureName + " / " + (combat.SignatureRemaining > 0 ? combat.SignatureRemaining.ToString("0.0") + "s" : combat.EclipseEnergy >= 30 ? "READY" : "NEED 30%") + (combat.ShieldRemaining > 0 ? "  /  SHIELD " + combat.ShieldRemaining.ToString("0.0") + "s" : ""), 14 * hudScale, combat.IsLily ? new Color(1f, .83f, .35f) : glassRose, true);
            if (jumpFlash > 0) EclipseGlyphText.Draw(new Rect(margin, margin + row * 4, width, row), "AIR STEP", 15 * hudScale, glassRose);
            if (combat && combat.ChargingBow) EclipseGlyphText.Draw(new Rect(Screen.width * .35f, Screen.height * .70f, Screen.width * .30f, 28), "BOW CHARGE / " + Mathf.RoundToInt(combat.BowCharge * 100) + "%", 18, Rose, true, TextAnchor.MiddleCenter);
            if (combat && combat.Binding)
            {
                float bw = 220f, bh = 10f, bx = (Screen.width - bw) * .5f, by = Screen.height * .68f;
                if (Event.current.type == EventType.Repaint)
                {
                    EclipseCanvasUi.Hud.Image(new Rect(bx - 2, by - 2, bw + 4, bh + 4), Texture2D.whiteTexture, new Color(.15f, .05f, .12f, .9f), ScaleMode.StretchToFill);
                    EclipseCanvasUi.Hud.Image(new Rect(bx, by, bw * combat.BindProgress, bh), Texture2D.whiteTexture, Rose, ScaleMode.StretchToFill);
                }
                EclipseGlyphText.Draw(new Rect(0, by - 26, Screen.width, 24), "BINDING  /  +" + EclipseCombat.BindHealAmount + " HP", 16, Rose, true, TextAnchor.MiddleCenter);
            }
            if (InBossEncounter)
            {
                float bScale = Mathf.Clamp(Screen.height / 720f, .75f, 1.35f);
                float bw = Mathf.Min(Screen.width * .56f, 480f * bScale);
                float bh = 13f * bScale;
                float bx = (Screen.width - bw) * .5f;
                float by = Screen.height - 82f * bScale;
                float hpRatio = Mathf.Clamp01((float)arena.BossHealth / Mathf.Max(1, arena.BossMaxHealth));
                bool enraged = hpRatio <= .5f;
                Color hpColor = enraged
                    ? Color.Lerp(new Color(.96f, .14f, .24f, .96f), new Color(1f, .42f, .48f, 1f), .5f + .5f * Mathf.Sin(Time.unscaledTime * 8f))
                    : new Color(.88f, .18f, .34f, .94f);
                var wTex = Texture2D.whiteTexture;
                hud.Image(new Rect(bx - 3, by - 3, bw + 6, bh + 13 * bScale), wTex, new Color(.04f, .02f, .06f, .86f), ScaleMode.StretchToFill);
                hud.Image(new Rect(bx - 3, by - 3, bw + 6, 1.5f), wTex, enraged ? new Color(1f, .35f, .42f, .95f) : Rose, ScaleMode.StretchToFill);
                hud.Image(new Rect(bx - 3, by + bh + 10 * bScale - 1.5f, bw + 6, 1.5f), wTex, new Color(Rose.r, Rose.g, Rose.b, .45f), ScaleMode.StretchToFill);
                hud.Image(new Rect(bx, by, bw, bh), wTex, new Color(.16f, .05f, .10f, .85f), ScaleMode.StretchToFill);
                hud.Image(new Rect(bx, by, bw * hpRatio, bh), wTex, hpColor, ScaleMode.StretchToFill);
                hud.Image(new Rect(bx, by, bw * hpRatio, Mathf.Max(1.5f, bh * .22f)), wTex, new Color(1f, .88f, .92f, .32f), ScaleMode.StretchToFill);
                // Stagger bar underneath HP
                float sy = by + bh + 4f * bScale, sh = 4.5f * bScale;
                float stag = arena.BossStaggered ? 1f : Mathf.Clamp01(arena.BossStaggerProgress);
                hud.Image(new Rect(bx, sy, bw, sh), wTex, new Color(.14f, .11f, .06f, .82f), ScaleMode.StretchToFill);
                hud.Image(new Rect(bx, sy, bw * stag, sh), wTex, arena.BossStaggered ? new Color(1f, .92f, .42f, 1f) : new Color(.95f, .68f, .24f, .92f), ScaleMode.StretchToFill);
                string bossTitle = arena.BossName + (enraged ? "  /  ENRAGED" : "") + (arena.BossStaggered ? "  /  STAGGERED" : "");
                EclipseGlyphText.Draw(new Rect(bx, by - 26f * bScale, bw * .74f, 24f * bScale), bossTitle, 16 * bScale, arena.BossStaggered ? new Color(1f, .90f, .40f) : Rose, true, TextAnchor.MiddleLeft);
                EclipseGlyphText.Draw(new Rect(bx + bw * .74f, by - 26f * bScale, bw * .26f, 24f * bScale), arena.BossHealth + " / " + arena.BossMaxHealth, 15 * bScale, Color.white, true, TextAnchor.MiddleRight);
            }

            string prompt = "";
            if (TryFindExit(out var nearExit, false) && !nearExit.Seamless)
                prompt = "[ E ] " + (CheckExitLock(nearExit) ?? ("Enter " + nearExit.Label));
            else if (roomNumber == 5 && NearWorld(StarAltarPos, 1.8f, 2.0f))
                prompt = "[ E ] Star Reliquary (Upgrades)";
            else if (currentRoom.MemoryPos.HasValue)
            {
                bool claimed = roomNumber == 2 ? memoryClaimed : roomNumber == 4 && archiveClaimed;
                if (!claimed && !memoryRevealed && NearWorld(currentRoom.MemoryPos.Value, 3.2f, 3.2f))
                    prompt = "[ 6, F ] Illuminate the altar";
            }
            if (prompt.Length == 0 && roomNumber == 3 && !vaultBroken && currentRoom.BreakableWall.HasValue
                && NearWorld(new Vector2(currentRoom.BreakableWall.Value.X, currentRoom.BreakableWall.Value.Y), 2.8f, 2.6f))
                prompt = "Strike the fractured seal";
            if (prompt.Length == 0 && player.GrappleUnlocked && !player.Grappling && EclipseAnchor.Find(player.transform.position, player.Facing, out _))
                prompt = "[ " + EclipseInput.KeyLabel(EclipseAction.Grapple) + " / " + EclipseInput.PadLabel(EclipseAction.Grapple) + " ] Grapple to the golden anchor";
            if (prompt.Length == 0 && level.NearbySealedChest()) prompt = "A faint glimmer / Illuminate with the lantern";

            if (prompt.Length > 0)
            {
                prompt = prompt.Replace("[ E ]", "[ " + EclipseInput.KeyLabel(EclipseAction.Interact) + " / " + EclipseInput.PadLabel(EclipseAction.Interact) + " ]")
                               .Replace("[ 6, F ]", "[ " + EclipseInput.KeyLabel(EclipseAction.EquipLantern) + ", " + EclipseInput.KeyLabel(EclipseAction.Lantern) + " ]");
                EclipseGlyphText.Draw(new Rect(0, Screen.height - 48 * Mathf.Clamp(Screen.height / 720f, .75f, 1.5f), Screen.width, 35), prompt, 18, Rose, true, TextAnchor.MiddleCenter);
            }
            if (combat && combat.NoticeTime > 0) EclipseGlyphText.Draw(new Rect(0, Screen.height * .32f, Screen.width, 40), combat.Notice, 18, Rose, true, TextAnchor.MiddleCenter);
            if (noticeTime > 0) EclipseGlyphText.Draw(new Rect(0, Screen.height * .25f, Screen.width, 40), notice, 18, Rose, true, TextAnchor.MiddleCenter);
            // Hurt flash & Low-HP crimson edge vignette
            float lowHpPulse = combat && combat.Health <= 2 ? (.10f + .08f * Mathf.Sin(Time.unscaledTime * 6f)) : 0f;
            float dangerAlpha = Mathf.Max(lowHpPulse, hurtFlash > 0f ? (hurtFlash / .36f) * .32f : 0f);
            if (dangerAlpha > .005f)
            {
                Color dc = new Color(.85f, .04f, .16f, dangerAlpha);
                float border = Mathf.Max(14f, Screen.height * .035f);
                hud.Image(new Rect(0, 0, Screen.width, border), Texture2D.whiteTexture, dc, ScaleMode.StretchToFill);
                hud.Image(new Rect(0, Screen.height - border, Screen.width, border), Texture2D.whiteTexture, dc, ScaleMode.StretchToFill);
                hud.Image(new Rect(0, border, border, Screen.height - border * 2f), Texture2D.whiteTexture, dc, ScaleMode.StretchToFill);
                hud.Image(new Rect(Screen.width - border, border, border, Screen.height - border * 2f), Texture2D.whiteTexture, dc, ScaleMode.StretchToFill);
            }

            // World-anchored floating combat damage & status popups
            if (view && popups.Count > 0)
            {
                for (int i = 0; i < popups.Count; i++)
                {
                    var p = popups[i];
                    Vector3 sp = view.WorldToScreenPoint(p.worldPos);
                    if (sp.z <= 0f) continue;
                    float fade = Mathf.Clamp01(1f - Mathf.Pow(p.age / p.duration, 1.8f));
                    Color pc = p.color; pc.a *= fade;
                    float gx = sp.x - 64f * hudScale;
                    float gy = (Screen.height - sp.y) - 14f * hudScale;
                    EclipseGlyphText.Draw(new Rect(gx, gy, 128f * hudScale, 28f * hudScale), p.text, 17 * hudScale, pc, true, TextAnchor.MiddleCenter);
                }
            }

            DrawEquipmentBar();
            if (mapOpen) DrawWorldMap(hudScale);
            if (shopOpen) DrawStarShop(hudScale);
            if (victoryOpen) DrawVictoryScreen(hudScale);
            if (creditsActive) DrawCreditsScreen(hudScale);
            if (transitioning)
            {
                float alpha = transitionTime < .22f ? transitionTime / .22f : 1 - (transitionTime - .22f) / .22f;
                var old = GUI.color;
                GUI.color = new Color(0, 0, 0, Mathf.Clamp01(alpha));
                if (Event.current.type == EventType.Repaint) EclipseCanvasUi.Hud.Image(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture, GUI.color, ScaleMode.StretchToFill);
                GUI.color = old;
            }
            if (Event.current.type == EventType.Repaint) EclipseCanvasUi.Hud.End();
        }

        void OnApplicationQuit()
        {
            if (PlayerPrefs.GetInt("Eclipse.Save", 0) == 1 && (!menu || !menu.Visible)) SaveProgress();
        }

        void OnDestroy()
        {
            Time.timeScale = 1;
            if (square) Destroy(square);
            if (material) Destroy(material);
            if (glowMaterial) Destroy(glowMaterial);
            if (bloomProfile) Destroy(bloomProfile);
            if (starAltarSprite) Destroy(starAltarSprite);
            if (starAltarTex) Destroy(starAltarTex);
        }
    }
}
