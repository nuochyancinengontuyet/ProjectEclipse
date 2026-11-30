using UnityEngine;
using System.Collections.Generic;
using UnityEngine.InputSystem;

namespace Eclipse
{
    public sealed class PrototypeRoom : MonoBehaviour
    {
        Sprite square;
        Material material;
        EclipsePlayer player;
        EclipseCombat combat;
        EclipseMenu menu;
        Camera view;
        EclipseCamera follow;
        EclipseIllustratedLevel level;
        EclipseArena arena;
        bool wardenCleared, memoryClaimed, memoryRevealed, archiveClaimed;
        float lanternTime, lanternCooldown;
        GameObject roomRoot;
        readonly HashSet<string> clearedEnemies=new HashSet<string>();
        const string EnemySaveKey="Eclipse.ClearedEnemies";
        void LoadEnemyProgress(bool resume)
        {
            clearedEnemies.Clear();
            if(resume){foreach(string id in PlayerPrefs.GetString(EnemySaveKey,"").Split(';'))if(id.Length>0)clearedEnemies.Add(id);}
            else {PlayerPrefs.DeleteKey(EnemySaveKey);PlayerPrefs.Save();}
        }
        internal bool EnemyCleared(string id)=>clearedEnemies.Contains(id);
        internal void RecordEnemyProgress(string id)
        {
            if(string.IsNullOrEmpty(id)||!clearedEnemies.Add(id))return;
            PlayerPrefs.SetString(EnemySaveKey,string.Join(";",clearedEnemies));PlayerPrefs.Save();
        }
        bool villageShortcut,vaultBroken;
        int roomNumber=1, pendingRoom;
        int furthestRoom=1;
        bool pendingForward;
        Vector2 pendingArrival;
        RigidbodyInterpolation2D previousInterpolation;
        bool expeditionCheckpoint;
        bool shrineCheckpoint;
        const string CheckpointRoomKey = "Eclipse.CheckpointRoom";
        bool chestOpened, chestStarClaimed, transitioning, switched;
        int secretOpenedMask,secretClaimedMask;
        public int CharacterStars {get;private set;}
        public EclipseHero Hero=>combat?combat.Hero:EclipseHero.Noa;
        public void SetHero(EclipseHero hero)
        {
            if(combat.Hero==hero)return;
            combat.SelectHero(hero);
            var animated=player.GetComponent<EclipseSpriteCharacter>();
            if(animated) animated.Reload(material);
        }
        float transitionTime;
        string notice="";
        float noticeTime;
        int lastAirJump;
        float jumpFlash;
        static Color Ink => new Color(0.025f, 0.012f, 0.025f);
        static Color Rose => new Color(0.95f, 0.57f, 0.72f);

        void Awake()
        {
            square = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, Texture2D.whiteTexture.width,
                Texture2D.whiteTexture.height), new Vector2(0.5f, 0.5f), Texture2D.whiteTexture.width);
            Shader shader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
            if (!shader) shader = Shader.Find("Sprites/Default");
            if (shader) material = new Material(shader);

            var camera = new GameObject("Camera").AddComponent<Camera>();
            camera.tag = "MainCamera";
            camera.orthographic = true;
            camera.orthographicSize = 5.25f;
            view=camera;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.025f, 0.005f, 0.015f);
            camera.transform.position = new Vector3(0, 0, -10);
            camera.gameObject.AddComponent<AudioListener>();

            BuildRoom(1);

            var actor = Shape("Player", new Vector2(-13.6f, -1.49f), new Vector2(1, 1), Rose, 3);
            actor.layer = 2; // Ignore Raycast; ground cast explicitly checks terrain layer 0.
            var sr = actor.GetComponent<SpriteRenderer>();
            sr.drawMode = SpriteDrawMode.Simple;
            actor.transform.localScale = Vector3.one;
            sr.enabled = false;
            var box = actor.AddComponent<CapsuleCollider2D>();
            box.size = new Vector2(EclipsePlayer.BodyWidth, EclipsePlayer.BodyHeight);
            var frictionless = new PhysicsMaterial2D("Noa - low friction") {friction=0,bounciness=0};
            box.sharedMaterial=frictionless;
            var body = actor.AddComponent<Rigidbody2D>();
            body.gravityScale = 3;
            body.freezeRotation = true;
            body.interpolation = RigidbodyInterpolation2D.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            player = actor.AddComponent<EclipsePlayer>();
            combat=actor.AddComponent<EclipseCombat>();combat.Setup(square,material);combat.InventoryChanged+=SaveProgress;
            BuildArena();RefreshTraversal();
            var animatedArt=actor.AddComponent<EclipseSpriteCharacter>();
            if(!animatedArt.Build(material))
            {
                Debug.LogWarning("Noa sprite sheet unavailable; using previous character temporarily.");
                actor.AddComponent<EclipseCharacterArt>().Build(material);
            }
            actor.AddComponent<EclipseLandingFX>().Setup(square, material);
            follow=camera.gameObject.AddComponent<EclipseCamera>();
            follow.target=actor.transform;
            level.Focus(actor.transform);
            menu=gameObject.AddComponent<EclipseMenu>();
            menu.Setup(this);
        }

        public bool CanPause => !transitioning;
        public void SetMenuPaused(bool paused)
        {
            player.enabled=!paused;
            Time.timeScale=paused?0:1;
        }
        public void SaveProgress()
        {
            if(!combat)return;
            PlayerPrefs.SetInt("Eclipse.VillageShortcut",villageShortcut?1:0);
            PlayerPrefs.SetInt("Eclipse.VaultBroken",vaultBroken?1:0);
            PlayerPrefs.SetInt("Eclipse.Save",1);
            PlayerPrefs.SetInt("Eclipse.Hero",(int)Hero);
            PlayerPrefs.SetInt("Eclipse.Room",roomNumber);
            PlayerPrefs.SetInt(CheckpointRoomKey, expeditionCheckpoint || shrineCheckpoint ? roomNumber : 0);
            PlayerPrefs.SetInt("Eclipse.FurthestRoom",furthestRoom);
            PlayerPrefs.SetInt("Eclipse.Chest",chestOpened?1:0);
            PlayerPrefs.SetInt("Eclipse.ChestStarClaimed",chestStarClaimed?1:0);
            PlayerPrefs.SetInt("Eclipse.SecretOpened",secretOpenedMask);
            PlayerPrefs.SetInt("Eclipse.SecretClaimed",secretClaimedMask);
            PlayerPrefs.SetInt("Eclipse.CharacterStars",CharacterStars);
            PlayerPrefs.SetInt("Eclipse.WardenCleared",wardenCleared?1:0);
            PlayerPrefs.SetInt("Eclipse.MemoryClaimed",memoryClaimed?1:0);
            PlayerPrefs.SetInt("Eclipse.ArchiveClaimed",archiveClaimed?1:0);
            PlayerPrefs.SetInt("Eclipse.Knife",combat.HasKnife?1:0);
            PlayerPrefs.SetInt("Eclipse.Star",combat.HasStar?1:0);
            PlayerPrefs.SetInt("Eclipse.Axe",combat.HasAxe?1:0);PlayerPrefs.SetInt("Eclipse.Bow",combat.HasBow?1:0);PlayerPrefs.SetInt("Eclipse.Scythe",combat.HasScythe?1:0);PlayerPrefs.SetInt("Eclipse.Energy",combat.EclipseEnergy);
            PlayerPrefs.SetInt("Eclipse.Weapon",(int)combat.Weapon);
            PlayerPrefs.SetInt("Eclipse.Health",combat.Health);
            PlayerPrefs.Save();
        }
        public void StartFromMenu(bool resume,EclipseHero chosen=EclipseHero.Noa)
        {
            LoadEnemyProgress(resume);
            SetHero(resume?(EclipseHero)Mathf.Clamp(PlayerPrefs.GetInt("Eclipse.Hero",0),0,1):chosen);
            int number=resume?Mathf.Clamp(PlayerPrefs.GetInt("Eclipse.Room",1),1,7):1;
            villageShortcut=resume&&PlayerPrefs.GetInt("Eclipse.VillageShortcut")==1;
            vaultBroken=resume&&PlayerPrefs.GetInt("Eclipse.VaultBroken")==1;
            furthestRoom=resume?Mathf.Max(number<=4?number:1,PlayerPrefs.GetInt("Eclipse.FurthestRoom",number)):1;
            chestOpened=resume&&PlayerPrefs.GetInt("Eclipse.Chest",0)==1;
            chestStarClaimed=resume&&PlayerPrefs.GetInt("Eclipse.ChestStarClaimed",0)==1;
            secretOpenedMask=resume?PlayerPrefs.GetInt("Eclipse.SecretOpened",0):0;
            secretClaimedMask=resume?PlayerPrefs.GetInt("Eclipse.SecretClaimed",0):0;
            secretOpenedMask|=secretClaimedMask;
            CharacterStars=resume?Mathf.Max(0,PlayerPrefs.GetInt("Eclipse.CharacterStars",0)):0;
            wardenCleared=resume&&PlayerPrefs.GetInt("Eclipse.WardenCleared",0)==1;
            memoryClaimed=resume&&PlayerPrefs.GetInt("Eclipse.MemoryClaimed",0)==1;
            archiveClaimed=resume&&PlayerPrefs.GetInt("Eclipse.ArchiveClaimed",0)==1;
            lanternTime=lanternCooldown=0;
            combat.RestoreInventory(resume&&PlayerPrefs.GetInt("Eclipse.Knife",0)==1,
                resume&&PlayerPrefs.GetInt("Eclipse.Star",0)==1,
                resume?(EclipseWeapon)PlayerPrefs.GetInt("Eclipse.Weapon",0):EclipseWeapon.None,
                resume?PlayerPrefs.GetInt("Eclipse.Health",10):10,resume&&PlayerPrefs.GetInt("Eclipse.Axe",0)==1,resume&&PlayerPrefs.GetInt("Eclipse.Bow",0)==1,resume&&PlayerPrefs.GetInt("Eclipse.Scythe",0)==1,resume?PlayerPrefs.GetInt("Eclipse.Energy",0):0);
            roomRoot.SetActive(false);Destroy(roomRoot);
            BuildRoom(number);
            int savedCheckpoint = resume ? PlayerPrefs.GetInt(CheckpointRoomKey, 0) : 0;
            Vector2 spawnPixel = RestoreCheckpointPixel(number, savedCheckpoint);
            Vector2 spawn = GatePosition(spawnPixel) + Vector2.up * EclipsePlayer.SpawnLift;
            player.SetCheckpoint(spawn);level.Focus(player.transform);follow.SnapNextFrame();
            SetMenuPaused(false);SaveProgress();
        }

        Vector2 RestoreCheckpointPixel(int room, int savedRoom)
        {
            if (room == savedRoom && room >= 1 && room <= 4)
            {
                expeditionCheckpoint = true;
                level.LightCheckpoint();
                return EclipseIllustratedLevel.CheckpointPixel(room);
            }
            if (room == savedRoom && room == 5)
            {
                shrineCheckpoint = true;
                return VillageShrinePixel;
            }
            return EclipseIllustratedLevel.EntryPixel(room);
        }
        static readonly Vector2 VillageShrinePixel = new Vector2(390, 727);

        static string RoomName(int number)=>number==1?"Crimson Forest":number==2?"Ruined Shrine":number==3?"Drowned Aqueduct":number==4?"Silent Archive":number==5?"Forsaken Village":number==6?"Mirror Caverns":"Eclipse Citadel";
        void BuildRoom(int number)
        {
            roomNumber=number;if(number<=4)furthestRoom=Mathf.Max(furthestRoom,number);expeditionCheckpoint=false;shrineCheckpoint=false;memoryRevealed=false;lanternTime=0;
            roomRoot=new GameObject(number.ToString("00")+" - "+RoomName(number));
            roomRoot.transform.SetParent(transform,false);
            level=roomRoot.AddComponent<EclipseIllustratedLevel>();
            level.Build(view,material,number);
            if(vaultBroken)level.RemoveCrackedWall();
            level.ConfigureChests(number,chestOpened,chestStarClaimed,secretOpenedMask,secretClaimedMask);
            if(combat)BuildArena();
            RefreshTraversal();
        }
        void RefreshTraversal()
        {
            if(player)player.SetTraversalUnlocks(chestOpened||furthestRoom>=2,chestOpened||furthestRoom>=2,furthestRoom>=2,chestOpened||furthestRoom>=2||wardenCleared);
            if(level&&player)level.SetGrappleAvailable(player.GrappleUnlocked);
        }
        void BuildArena()
        {
            arena=roomRoot.AddComponent<EclipseArena>();
            arena.Build(combat,roomNumber,wardenCleared,this);
            combat.SetArena(arena);
        }
        static Vector2 GatePosition(Vector2 pixel)=>EclipseIllustratedLevel.Pixel(pixel.x,pixel.y);
        bool NearEntry()=>NearGate(EclipseIllustratedLevel.EntryPixel(roomNumber));
        bool NearExit()=>NearGate(EclipseIllustratedLevel.ExitPixel(roomNumber));
        bool NearGate(Vector2 p)=>Near(p.x,p.y,1.15f,1.55f);
        bool Near(float pixelX,float pixelY,float dx=1.35f,float dy=1.60f)
        {
            Vector2 point=EclipseIllustratedLevel.Pixel(pixelX,pixelY);
            Vector2 pos=player.transform.position;
            return Mathf.Abs(pos.x-point.x)<dx&&Mathf.Abs(pos.y-point.y)<dy;
        }
        void Notify(string text){notice=text;noticeTime=3.2f;}
        void Update()
        {
            if(!player || (menu && menu.Visible))return;
            float dt=Time.unscaledDeltaTime;
            noticeTime=Mathf.Max(0,noticeTime-dt);
            jumpFlash=Mathf.Max(0,jumpFlash-dt);
            if(lastAirJump!=player.AirJumpSequence){lastAirJump=player.AirJumpSequence;jumpFlash=.28f;}
            if(transitioning)
            {
                transitionTime+=dt;
                if(!switched&&transitionTime>=.24f)
                {
                    switched=true;
                    roomRoot.SetActive(false);Destroy(roomRoot);
                    BuildRoom(pendingRoom);
                    player.ArriveAtGate(pendingArrival,pendingForward?1f:-1f);
                    level.Focus(player.transform);
                    follow.SnapNextFrame();
                    Notify(pendingRoom==2&&pendingForward?"RUINED SHRINE / SLIDE UNLOCKED":RoomName(pendingRoom));
                    SaveProgress();
                }
                if(transitionTime>=.48f)
                {
                    var rigid=player.GetComponent<Rigidbody2D>();
                    rigid.simulated=true;
                    // Reapply the arrival after physics is enabled so no old-room pose survives.
                    player.ArriveAtGate(pendingArrival,pendingForward?1f:-1f);
                    rigid.interpolation=previousInterpolation;
                    follow.SnapNextFrame();
                    transitioning=false;player.enabled=true;
                }
                return;
            }
            WorldIcon discovered=default;
            if((arena&&arena.DiscoverIcon(view,out discovered))||
                (level&&level.DiscoverIcon(view,out discovered)))
            {
                if(noticeTime<=0)
                    Notify("FIELD NOTE UNLOCKED / "+EclipseFieldNotes.Title(discovered)+" / Memories");
            }
            Vector2 checkpoint=EclipseIllustratedLevel.CheckpointPixel(roomNumber);
            if(roomNumber<=4&&!expeditionCheckpoint&&Near(checkpoint.x,checkpoint.y,.8f,1.5f)&&player.Grounded)
            {
                expeditionCheckpoint=true;player.RememberCheckpoint(GatePosition(checkpoint)+Vector2.up*EclipsePlayer.SpawnLift);level.LightCheckpoint();SaveProgress();Notify("EXPEDITION CHECKPOINT / Activated");
            }
            if(level.TouchesThorn(player.transform.position))
            {
                float away=player.Facing>0?-1:1;
                combat.Damage(away);
            }
            if(archiveClaimed&&!combat.HasScythe){combat.Collect(EclipseWeapon.Scythe);SaveProgress();}
            if(arena&&arena.BossDefeated&&!wardenCleared){wardenCleared=true;CharacterStars++;RefreshTraversal();SaveProgress();Notify("WARDEN DEFEATED / CHARACTER STAR +1");}
            lanternTime=Mathf.Max(0,lanternTime-Time.deltaTime);lanternCooldown=Mathf.Max(0,lanternCooldown-Time.deltaTime);
            if(combat.Weapon!=EclipseWeapon.Lantern){lanternTime=0;if(EclipseInput.Pressed(EclipseAction.Lantern))Notify("Equip the lantern with 6 first.");}
            if((EclipseInput.Pressed(EclipseAction.Lantern)||EclipseInput.Pressed(EclipseAction.Attack))&&combat.Weapon==EclipseWeapon.Lantern&&lanternCooldown<=0)
            {
                lanternTime=4f;lanternCooldown=7f;Notify("LANTERN / Hidden memories respond to light.");
            }
            if(roomNumber==2&&!memoryClaimed&&lanternTime>0&&Near(855,594,3f,3f))memoryRevealed=true;
            if(roomNumber==4&&!archiveClaimed&&lanternTime>0&&Near(825,340,3f,3f))memoryRevealed=true;
            level.SetLantern(lanternTime>0,memoryRevealed&&(roomNumber==2&&!memoryClaimed||roomNumber==4&&!archiveClaimed));
            player.Wading=roomNumber==6&&Near(625,707,4.15f,.99f);
            if(roomNumber==6&&!vaultBroken&&combat.Attacking&&combat.PoseFrame==2&&EclipseCombat.IsMelee(combat.ActiveWeapon)&&Near(1000,664,1.7f,1.4f)
                &&(GatePosition(new Vector2(1000,664)).x-player.transform.position.x)*combat.AttackFacing>=0)
            {vaultBroken=true;level.RemoveCrackedWall();SaveProgress();Notify("The fractured seal gives way.");}
            if(!EclipseInput.Pressed(EclipseAction.Interact))return;
            var branch=NearbyPassage();
            if(branch!=null)
            {
                string locked=PassageLock(branch);
                if(locked!=null){Notify(locked);return;}
                if(roomNumber==3&&branch.Other(3)==5)villageShortcut=true;
                int destination=branch.Other(roomNumber);
                BeginTransition(destination,roomNumber==branch.A,branch.Door(destination));return;
            }
            if(roomNumber==5&&Near(VillageShrinePixel.x,VillageShrinePixel.y)){shrineCheckpoint=true;player.RememberCheckpoint(GatePosition(VillageShrinePixel)+Vector2.up*EclipsePlayer.SpawnLift);combat.RestAtShrine();Notify("Rested at the village shrine");SaveProgress();return;}
            int chest=level.NearbyChest();
            if(chest>=0){InteractChest(chest);return;}
            if(roomNumber>=5)return;
            if(roomNumber==1)
            {
                if(NearExit())
                {
                    if(chestOpened)BeginTransition(2,true);
                    else Notify("The Moon Seal rests somewhere above the western ruins.");
                }
            }
            else if(roomNumber==2)
            {
                if(NearEntry())BeginTransition(1,false);
                else if(memoryRevealed&&!memoryClaimed&&Near(855,594)){memoryClaimed=true;CharacterStars++;level.SetLantern(lanternTime>0,false);SaveProgress();Notify("Hidden memory recovered / Character Star +1");}
                else if(NearExit()){if(wardenCleared)BeginTransition(3,true);else Notify("Defeat the Eclipse Warden first.");}
            }
            else if(roomNumber==3)
            {
                if(NearEntry())BeginTransition(2,false);
                else if(NearExit())BeginTransition(4,true);
            }
            else
            {
                if(NearEntry())BeginTransition(3,false);
                else if(memoryRevealed&&!archiveClaimed&&Near(825,340)){archiveClaimed=true;CharacterStars++;combat.Collect(EclipseWeapon.Scythe);level.SetLantern(lanternTime>0,false);SaveProgress();Notify("Archive memory recovered / Character Star +1");}
                else if(NearExit())Notify(archiveClaimed?"Archive complete / To be continued":"Find the memory above the archive.");
            }
        }
        bool ChestOpened(int id)=>id==0?chestOpened:(secretOpenedMask&(1<<(id-1)))!=0;
        void InteractChest(int id)
        {
            if(id==14&&!ChestOpened(id)&&arena.GuardsRemain){Notify("Defeat the battlement guards to unseal the chest.");return;}
            if(!ChestOpened(id))
            {
                if(id==0){chestOpened=true;RefreshTraversal();Notify("MOON SEAL / SPRINT + LEDGE + GRAPPLE UNLOCKED");}
                else{secretOpenedMask|=1<<(id-1);Notify("SECRET RELIQUARY DISCOVERED / Collect reward");}
                player.ShowPose(NoaPose.OpenChest,.3f);
                level.SetChestState(id,true,false);SaveProgress();return;
            }
            if(id==0){if(chestStarClaimed)return;chestStarClaimed=true;}
            else
            {
                int flag=1<<(id-1);if((secretClaimedMask&flag)!=0)return;secretClaimedMask|=flag;
            }
            player.ShowPose(NoaPose.Pickup,.22f);
            int stars=EclipseIllustratedLevel.ChestStars(id),energy=EclipseIllustratedLevel.ChestEnergy(id);
            CharacterStars+=stars;if(energy>0)combat.GainEnergy(energy);
            level.SetChestState(id,true,true);SaveProgress();
            Notify("CHARACTER STARS +"+stars+(energy>0?" / ENERGY +"+energy:""));
        }
        EclipsePassage NearbyPassage()
        {
            foreach(var passage in EclipsePassage.All)
                if(passage.Includes(roomNumber)&&NearGate(passage.Door(roomNumber)))return passage;
            return null;
        }
        string PassageLock(EclipsePassage passage)
        {
            if(passage.A==3&&roomNumber==5&&!villageShortcut)return "Unbar this passage from the aqueduct.";
            if(passage.A==5&&!player.GrappleUnlocked)return "A grapple thread is needed.";
            if(passage.A==7&&!wardenCleared)return "The Warden seals the citadel gate.";
            return null;
        }
        void BeginTransition(int next,bool forward,Vector2? entrance=null)
        {
            if(transitioning||(!entrance.HasValue&&next!=roomNumber+(forward?1:-1)))return;
            player.ShowPose(NoaPose.Door,.28f);
            pendingForward=forward;
            Vector2 gate=entrance??(forward?EclipseIllustratedLevel.EntryPixel(next):EclipseIllustratedLevel.ExitPixel(next));
            pendingArrival=GatePosition(gate)+Vector2.up*EclipsePlayer.SpawnLift;
            transitioning=true;switched=false;transitionTime=0;pendingRoom=next;
            combat.SetArena(null);
            player.enabled=false;
            var rigid=player.GetComponent<Rigidbody2D>();
            previousInterpolation=rigid.interpolation;rigid.interpolation=RigidbodyInterpolation2D.None;
            rigid.linearVelocity=Vector2.zero;rigid.simulated=false;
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

        void Ground(float x, float y, float width, float height)
        {
            var ground = Shape("Platform", new Vector2(x, y), new Vector2(width, height), Ink, 0);
            ground.AddComponent<BoxCollider2D>().size = Vector2.one;
            Shape("Platform edge", new Vector2(x, y + height / 2), new Vector2(width, 0.035f), new Color(.37f,.09f,.17f), 1);
        }

        void DrawEquipmentBar()
        {
            if(!combat||!arena||Event.current.type!=EventType.Repaint)return;
            var ui=EclipseCanvasUi.Hud;var white=Texture2D.whiteTexture;
            float hudScale=Mathf.Clamp(Screen.height/720f,.75f,1.25f);
            float scale=Mathf.Min(hudScale*.48f,(Screen.width-28f)/820f);
            float slot=73*scale,gap=7*scale;
            float width=slot*10+gap*9,x=Screen.width-width-12*hudScale,y=81*hudScale+5;
            for(int i=0;i<10;i++){
                bool lantern=i==5,empty=i>5;var weapon=i<5?(EclipseWeapon)(i+1):EclipseWeapon.None;bool unlocked=lantern||(!empty&&combat.Owns(weapon)),selected=lantern?combat.Weapon==EclipseWeapon.Lantern:!empty&&combat.Weapon==weapon&&weapon!=EclipseWeapon.None;
                Rect r=new Rect(x+i*(slot+gap),y,slot,slot);
                float edge=selected?1.5f:1f;
                Color border=selected?new Color(Rose.r,Rose.g,Rose.b,.85f):new Color(.78f,.85f,1,empty?.15f:.32f);
                ui.Image(r,white,selected?new Color(.65f,.25f,.45f,.09f):new Color(.70f,.85f,1,.035f),ScaleMode.StretchToFill);
                ui.Image(new Rect(r.x,r.y,r.width,edge),white,border,ScaleMode.StretchToFill);
                ui.Image(new Rect(r.x,r.yMax-edge,r.width,edge),white,border,ScaleMode.StretchToFill);
                ui.Image(new Rect(r.x,r.y+edge,edge,r.height-2*edge),white,border,ScaleMode.StretchToFill);
                ui.Image(new Rect(r.xMax-edge,r.y+edge,edge,r.height-2*edge),white,border,ScaleMode.StretchToFill);
                var icon=empty?null:arena.WeaponIcon(lantern?EclipseWeapon.Lantern:weapon);
                if(icon){Rect uv=icon.rect;uv=new Rect(uv.x/icon.texture.width,uv.y/icon.texture.height,uv.width/icon.texture.width,uv.height/icon.texture.height);ui.Image(new Rect(r.x+13*scale,r.y+13*scale,47*scale,47*scale),icon.texture,unlocked?Color.white:new Color(.65f,.65f,.75f,.22f),ScaleMode.StretchToFill,uv);}
                ui.Text(new Rect(r.x+4*scale,r.y+3*scale,18*scale,18*scale),((i+1)%10).ToString(),16*scale,selected?Rose:Color.white,true,TextAnchor.MiddleLeft);
                if(lantern&&lanternCooldown>0)ui.Text(new Rect(r.x+2*scale,r.y+25*scale,r.width-4*scale,15*scale),lanternTime>0?"ON":lanternCooldown.ToString("0.0")+"s",10*scale,Rose,true,TextAnchor.MiddleCenter);
                if(!unlocked&&!empty)ui.Text(new Rect(r.x+3*scale,r.y+52*scale,r.width-6*scale,18*scale),"LOCKED",12*scale,new Color(.91f,.64f,.72f),true,TextAnchor.MiddleCenter);
            }
        }
        void OnGUI()
        {
            if(!player || (menu && menu.Visible)){if(Event.current.type==EventType.Repaint)EclipseCanvasUi.Hud.Hide();return;}
            if(Event.current.type==EventType.Repaint)EclipseCanvasUi.Hud.Begin();
            float hudScale=Mathf.Clamp(Screen.height/720f,.75f,1.25f);
            float margin=12*hudScale, width=Screen.width-2*margin;
            float row=23*hudScale;
            var hud=EclipseCanvasUi.Hud;
            Color glassText=new Color(1,1,1,.86f);
            Color glassRose=new Color(Rose.r,Rose.g,Rose.b,.91f);
            if(Event.current.type==EventType.Repaint)
            {
                hud.Image(new Rect(margin,margin,width,row*3),Texture2D.whiteTexture,new Color(.045f,.055f,.09f,.12f),ScaleMode.StretchToFill);
                hud.Image(new Rect(margin,margin,width,1),Texture2D.whiteTexture,new Color(.8f,.86f,1,.28f),ScaleMode.StretchToFill);
            }
            string objective=roomNumber==1?(chestOpened?"Cross the eastern ruins":"Seek the Moon Seal"):roomNumber==2?"Defeat the Warden":roomNumber==3?"Cross the ruined aqueduct":roomNumber==4?"Recover the archive memory":roomNumber==5?"Explore the village belfry":roomNumber==6?"Explore the flooded vault":"Cross the broken battlements";
            EclipseGlyphText.Draw(new Rect(margin+6,margin,width*.30f-10,row),RoomName(roomNumber).ToUpperInvariant(),16*hudScale,glassRose);
            EclipseGlyphText.Draw(new Rect(margin+width*.30f,margin,width*.49f,row),objective,14*hudScale,glassText,false,TextAnchor.MiddleCenter);
            EclipseGlyphText.Draw(new Rect(margin+width*.80f,margin,width*.20f-6,row),combat.HeroName.ToUpperInvariant()+" / "+CharacterStars+" STARS",15*hudScale,glassRose,true,TextAnchor.MiddleRight);
            if(combat)
            {
                float healthWidth=width*.19f, pip=healthWidth/EclipseCombat.MaxHealth;
                if(Event.current.type==EventType.Repaint)
                    for(int i=0;i<EclipseCombat.MaxHealth;i++)
                    {
                        float x=margin+6+i*pip;
                        hud.Image(new Rect(x,margin+row+row*.32f,Mathf.Max(1,pip-3),row*.36f),Texture2D.whiteTexture,i<combat.Health?new Color(.98f,.35f,.50f,.88f):new Color(.22f,.07f,.13f,.58f),ScaleMode.StretchToFill);
                    }
                EclipseGlyphText.Draw(new Rect(margin+width*.21f,margin+row,width*.26f,row),combat.Health+" / 10   "+(combat.Weapon==EclipseWeapon.None?"Unarmed":EclipseCombat.WeaponName(combat.Weapon)),14*hudScale,glassText);
                string bindState=combat.Health>=EclipseCombat.MaxHealth?"FULL HP":combat.EclipseEnergy>=EclipseCombat.BindCost?"READY":"NEED 50%";
                EclipseGlyphText.Draw(new Rect(margin+width*.48f,margin+row,width*.28f,row),"ENERGY "+combat.EclipseEnergy+"% / "+EclipseInput.KeyLabel(EclipseAction.Bind)+" BIND "+bindState,14*hudScale,glassRose);
                EclipseGlyphText.Draw(new Rect(margin+width*.77f,margin+row,width*.23f-6,row),"SKILL / "+(combat.SkillRemaining>0?combat.SkillRemaining.ToString("0.0")+"s":"READY"),14*hudScale,glassRose,true,TextAnchor.MiddleRight);
            }
            string lanternState=lanternTime>0?"ACTIVE "+lanternTime.ToString("0.0")+"s":lanternCooldown>0?lanternCooldown.ToString("0.0")+"s":"READY";
            EclipseGlyphText.Draw(new Rect(margin+6,margin+row*2,width*.49f-6,row),EclipseInput.KeyLabel(EclipseAction.Left)+"/"+EclipseInput.KeyLabel(EclipseAction.Right)+" MOVE   "+EclipseInput.KeyLabel(EclipseAction.Jump)+" JUMP   "+EclipseInput.KeyLabel(EclipseAction.Dash)+" DASH   "+EclipseInput.KeyLabel(EclipseAction.Attack)+" ATTACK   "+EclipseInput.KeyLabel(EclipseAction.Heavy)+" HEAVY   "+EclipseInput.KeyLabel(EclipseAction.Skill)+" SKILL",13*hudScale,glassText,false);
            EclipseGlyphText.Draw(new Rect(margin+width*.50f,margin+row*2,width*.26f,row),EclipseInput.KeyLabel(EclipseAction.EquipLantern)+" EQUIP / "+EclipseInput.KeyLabel(EclipseAction.Lantern)+" LANTERN "+lanternState,13*hudScale,glassText,false);
            string traversal=(player.SprintUnlocked?"SPRINT":"SPRINT LOCKED")+" / "+(player.LedgeUnlocked?"LEDGE":"LEDGE LOCKED")+" / "+(player.SlideUnlocked?"SLIDE":"SLIDE LOCKED")+" / "+(player.GrappleUnlocked?"GRAPPLE":"GRAPPLE LOCKED");
            EclipseGlyphText.Draw(new Rect(margin+width*.77f,margin+row*2,width*.23f-6,row),traversal,12*hudScale,glassRose,true,TextAnchor.MiddleRight);
            if(combat)
                EclipseGlyphText.Draw(new Rect(margin,margin+row*3,width,row),EclipseInput.KeyLabel(EclipseAction.CharacterSkill)+"  "+combat.SignatureName+" / "+(combat.SignatureRemaining>0?combat.SignatureRemaining.ToString("0.0")+"s":combat.EclipseEnergy>=30?"READY":"NEED 30%")+(combat.ShieldRemaining>0?"  /  SHIELD "+combat.ShieldRemaining.ToString("0.0")+"s":""),14*hudScale,combat.IsLily?new Color(1f,.83f,.35f):glassRose,true);
            if(jumpFlash>0)EclipseGlyphText.Draw(new Rect(margin,margin+row*4,width,row),"AIR STEP",15*hudScale,glassRose);
            if(combat&&combat.ChargingBow)EclipseGlyphText.Draw(new Rect(Screen.width*.35f,Screen.height*.70f,Screen.width*.30f,28),"BOW CHARGE / "+Mathf.RoundToInt(combat.BowCharge*100)+"%",18,Rose,true,TextAnchor.MiddleCenter);
            if(combat&&combat.Binding)
            {
                float bw=220f,bh=10f,bx=(Screen.width-bw)*.5f,by=Screen.height*.68f;
                if(Event.current.type==EventType.Repaint)
                {
                    EclipseCanvasUi.Hud.Image(new Rect(bx-2,by-2,bw+4,bh+4),Texture2D.whiteTexture,new Color(.15f,.05f,.12f,.9f),ScaleMode.StretchToFill);
                    EclipseCanvasUi.Hud.Image(new Rect(bx,by,bw*combat.BindProgress,bh),Texture2D.whiteTexture,Rose,ScaleMode.StretchToFill);
                }
                EclipseGlyphText.Draw(new Rect(0,by-26,Screen.width,24),"BINDING  /  +"+EclipseCombat.BindHealAmount+" HP",16,Rose,true,TextAnchor.MiddleCenter);
            }
            if(roomNumber==2&&arena&&arena.BossHealth>0&&Mathf.Abs(player.transform.position.x-9.6f)<8f)
                EclipseGlyphText.Draw(new Rect(0,Screen.height-200*Mathf.Clamp(Screen.height/720f,.75f,1.5f),Screen.width,32),"THE ECLIPSE WARDEN  /  "+arena.BossHealth+" / "+arena.BossMaxHealth+(arena.BossStaggered?"  /  STAGGERED":"  /  STAGGER "+Mathf.RoundToInt(arena.BossStaggerProgress*100)+"%"),19,Rose,true,TextAnchor.MiddleCenter);
            string prompt="";
            if(roomNumber==1)
            {
                if(NearExit())prompt=chestOpened?"[ E ] Enter Ruined Shrine":"[ E ] Locked gate";
                else if(chestOpened&&player.transform.position.x<-13.2f&&player.transform.position.y<0)
                    prompt="Explore the broken terraces or follow the lower passage.";
            }
            else if(roomNumber==2)
            {
                if(NearEntry())prompt="[ E ] Return to Crimson Forest";
                else if(memoryRevealed&&!memoryClaimed&&Near(855,594))prompt="[ E ] Recover hidden memory";
                else if(!memoryClaimed&&!memoryRevealed&&Near(855,594,3f,3f))prompt="[ 6, F ] Illuminate the shrine";
                else if(NearExit())prompt=wardenCleared?"[ E ] Enter Drowned Aqueduct":"[ E ] Inspect sealed passage";
            }
            else if(roomNumber==3)
            {
                if(NearEntry())prompt="[ E ] Return to Ruined Shrine";
                else if(NearExit())prompt="[ E ] Enter Silent Archive";
            }
            else
            {
                if(NearEntry())prompt="[ E ] Return to Drowned Aqueduct";
                else if(memoryRevealed&&!archiveClaimed&&Near(825,340))prompt="[ E ] Recover archive memory";
                else if(!archiveClaimed&&!memoryRevealed&&Near(825,340,3f,3f))prompt="[ 6, F ] Illuminate the archive";
                else if(NearExit())prompt="[ E ] Inspect archive exit";
            }
            if(roomNumber>=5)prompt=roomNumber==5&&Near(390,727)?"[ E ] Rest at the shrine":roomNumber==6&&!vaultBroken&&Near(1000,664,2,2)?"Strike the fractured seal":"";
            var passage=NearbyPassage();
            if(passage!=null)prompt="[ E ] "+(PassageLock(passage)??RoomName(passage.Other(roomNumber)));
            if(prompt.Length==0&&player.GrappleUnlocked&&!player.Grappling&&EclipseAnchor.Find(player.transform.position,player.Facing,out _))
                prompt="[ "+EclipseInput.KeyLabel(EclipseAction.Grapple)+" / "+EclipseInput.PadLabel(EclipseAction.Grapple)+" ] Grapple to the golden anchor";
            int nearbyChest=level.NearbyChest();
            if(nearbyChest>=0)prompt=ChestOpened(nearbyChest)?"[ E ] Claim reliquary reward":"[ E ] Open hidden reliquary";
            else if(level.NearbySealedChest())prompt="A faint glimmer / Illuminate with the lantern";
            var center=new GUIStyle(GUI.skin.label){fontSize=16,alignment=TextAnchor.MiddleCenter};
            center.normal.textColor=Rose;
            if(prompt.Length>0)prompt=prompt.Replace("[ E ]","[ "+EclipseInput.KeyLabel(EclipseAction.Interact)+" / "+EclipseInput.PadLabel(EclipseAction.Interact)+" ]").Replace("[ 6, F ]","[ "+EclipseInput.KeyLabel(EclipseAction.EquipLantern)+", "+EclipseInput.KeyLabel(EclipseAction.Lantern)+" ]");
            if(prompt.Length>0)EclipseGlyphText.Draw(new Rect(0,Screen.height-48*Mathf.Clamp(Screen.height/720f,.75f,1.5f),Screen.width,35),prompt,18,Rose,true,TextAnchor.MiddleCenter);
            if(combat && combat.NoticeTime>0)EclipseGlyphText.Draw(new Rect(0,Screen.height*.32f,Screen.width,40),combat.Notice,18,Rose,true,TextAnchor.MiddleCenter);
            if(noticeTime>0)EclipseGlyphText.Draw(new Rect(0,Screen.height*.25f,Screen.width,40),notice,18,Rose,true,TextAnchor.MiddleCenter);
            DrawEquipmentBar();
            if(transitioning)
            {
                float alpha=transitionTime<.24f?transitionTime/.24f:1-(transitionTime-.24f)/.24f;
                var old=GUI.color;GUI.color=new Color(0,0,0,Mathf.Clamp01(alpha));
                if(Event.current.type==EventType.Repaint)EclipseCanvasUi.Hud.Image(new Rect(0,0,Screen.width,Screen.height),Texture2D.whiteTexture,GUI.color,ScaleMode.StretchToFill);
                GUI.color=old;
            }
            if(Event.current.type==EventType.Repaint)EclipseCanvasUi.Hud.End();
        }

        void OnApplicationQuit()
        {
            if(PlayerPrefs.GetInt("Eclipse.Save",0)==1 && (!menu || !menu.Visible))SaveProgress();
        }
        void OnDestroy()
        {
            Time.timeScale=1;
            if (square) Destroy(square);
            if (material) Destroy(material);
        }
    }
}
