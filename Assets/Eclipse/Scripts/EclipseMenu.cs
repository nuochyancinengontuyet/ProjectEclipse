using UnityEngine;
using UnityEngine.InputSystem;
using System.Collections.Generic;

namespace Eclipse
{
    // Original poster-inspired front end. All animation uses unscaled time.
    [DefaultExecutionOrder(-100)]
    public sealed class EclipseMenu : MonoBehaviour
    {
        enum Page { Home, Settings, Controls, Memories, Backers, Characters }
        static readonly Color Salmon=new Color32(255,117,130,255), Navy=new Color32(15,20,43,255),
            Blue=new Color32(77,102,175,255), Paper=new Color32(249,245,243,255);
        Page page, next;
        PrototypeRoom room;
        Texture2D homePoster, noaSelectionPoster, lilySelectionPoster;
        Texture2D greyPoster, softPoster, strip, cursor, circleMask;
        readonly List<Texture2D> owned=new List<Texture2D>();
        readonly Dictionary<string,Texture2D> gallery=new Dictionary<string,Texture2D>();
        float intro, pageAge, wipe=-1, volume;
        float archiveSelection;
        float heroSelectSlide, displayModeSlide, creativeModeSlide, musicModeSlide;
        float settingsCursorY=215f;
        Vector2 controlsCursorPos=new Vector2(173f,198f), galleryCursorPos=new Vector2(108f,210f);
        string settingsHover, settingsHint;
        float settingsHoverStart, settingsHintStart;
        const string CreativePasscode="109070";
        bool creativePassModal;
        string creativePassInput="";
        float creativePassError;
        bool draggingVolume;
        bool starting, continuing, pausedGame, fullscreen;
        int tab, galleryPage;
        int menuIndex,controlsIndex,settingsIndex;
        EclipseHero chosenHero;
        bool switchingHero;
        int captureIndex=-1,captureFrame;
        float bindingNoticeTime;
        string bindingNotice="";
        const int ControlRows=14;
        bool capturePad,controllerFocus;
        static readonly EclipseAction[] Actions=(EclipseAction[])System.Enum.GetValues(typeof(EclipseAction));
        string expanded;
        Font uiFont;
        float uiScale=1, uiX, uiY;
        readonly float[] hoverAmount=new float[7];
        readonly float[] hoverBegan=new float[7];
        readonly bool[] rowFocused=new bool[7];
        readonly Dictionary<string,Texture2D> homeLabels=new Dictionary<string,Texture2D>();
        readonly Texture2D[] squareMasks=new Texture2D[13];
        static readonly Color HoverPink=new Color32(255,157,162,255);
        static readonly Color TileRed=new Color32(229,78,71,255);
        public bool Visible {get;private set;}
        public void Setup(PrototypeRoom owner)
        {
            room=owner;
            var noa=Load("MenuPoster");
            var lilyArtwork=Load("LilyArtwork");
            noaSelectionPoster=Load("NoaSelectSplash");
            lilySelectionPoster=Load("LilySelectSplash");
            if(noa)gallery["MenuPoster"]=noa;
            if(noaSelectionPoster)gallery["NoaSelectSplash"]=noaSelectionPoster;
            if(lilySelectionPoster)gallery["LilySelectSplash"]=lilySelectionPoster;
            homePoster=noa?noa:lilyArtwork;
            if(homePoster)softPoster=BuildGlassTexture(homePoster);
            if(lilyArtwork)
            {
                gallery["LilyArtwork"]=lilyArtwork;
                if(!lilySelectionPoster)
                {
                    // Character cards use the same 380 x 230 composition, with a portrait crop
                    // anchored at the top so Lily's face is not lost in a landscape frame.
                    int cardHeight=Mathf.Min(lilyArtwork.height,Mathf.RoundToInt(lilyArtwork.width*230f/380f));
                    lilySelectionPoster=new Texture2D(lilyArtwork.width,cardHeight,TextureFormat.RGBA32,false);
                    lilySelectionPoster.SetPixels(lilyArtwork.GetPixels(0,lilyArtwork.height-cardHeight,lilyArtwork.width,cardHeight));
                    lilySelectionPoster.Apply();lilySelectionPoster.filterMode=FilterMode.Bilinear;lilySelectionPoster.wrapMode=TextureWrapMode.Clamp;
                    owned.Add(lilySelectionPoster);
                }
            }
            if(homePoster)
            {
                greyPoster=CopyTint(homePoster);
                BuildInterferenceStrips(homePoster);
            }
            strip=new Texture2D(128,1,TextureFormat.RGBA32,false);
            for(int x=0;x<128;x++)strip.SetPixel(x,0,new Color(1,1,1,.89f*Mathf.SmoothStep(1,0,Mathf.Abs(x/127f*2-1))));
            strip.wrapMode=TextureWrapMode.Clamp;strip.Apply();strip.filterMode=FilterMode.Bilinear;owned.Add(strip);
            cursor=Load("GameCursor");
            if(!cursor)
            {
                cursor=new Texture2D(24,24,TextureFormat.RGBA32,false);
                for(int y=0;y<24;y++)for(int x=0;x<24;x++)
                {
                    int fromTop=23-y;
                    bool fill=fromTop<20&&x<=fromTop*.60f&&x<12;
                    bool tail=fromTop>11&&fromTop<22&&x>=4&&x<=7;
                    cursor.SetPixel(x,y,fill||tail?Salmon:Color.clear);
                }
                cursor.Apply();owned.Add(cursor);
            }
            string[] installed=Font.GetOSInstalledFontNames();
            foreach(var family in new[]{"Segoe UI","Arial","Noto Sans","DejaVu Sans"})
            {
                if(System.Array.IndexOf(installed,family)<0)continue;
                uiFont=Font.CreateDynamicFontFromOSFont(family,24);break;
            }
            volume=PlayerPrefs.GetFloat("Eclipse.Volume",.8f);AudioListener.volume=volume;
            if(PlayerPrefs.HasKey("Eclipse.Fullscreen"))
            {
                fullscreen=PlayerPrefs.GetInt("Eclipse.Fullscreen",0)==1;
                Screen.fullScreenMode=fullscreen?FullScreenMode.FullScreenWindow:FullScreenMode.Windowed;
            }
            else fullscreen=Screen.fullScreen;
            archiveSelection=tab==1?1f:0f;
            displayModeSlide=fullscreen?1f:0f;
            creativeModeSlide=PrototypeRoom.CreativeMode?1f:0f;
            musicModeSlide=EclipseAudio.MusicEnabled?1f:0f;
            heroSelectSlide=chosenHero==EclipseHero.Lily?1f:0f;
            Open(false);
        }
        Texture2D Load(string name)
        {
            var bytes=Resources.Load<TextAsset>("Eclipse/"+name);if(!bytes)return null;
            var t=new Texture2D(2,2,TextureFormat.RGBA32,false);
            if(!ImageConversion.LoadImage(t,bytes.bytes,false)){Destroy(t);return null;}
            t.filterMode=FilterMode.Bilinear;t.wrapMode=TextureWrapMode.Clamp;owned.Add(t);return t;
        }
        Texture2D ComposeHome(Texture2D noa,Texture2D lily)
        {
            // Anchor Lily at the top and feather her portrait into Noa's navy sky.
            int w=noa.width,h=noa.height;
            var pixels=noa.GetPixels32();
            int edge=Mathf.RoundToInt(w*.51f);
            float heightUV=Mathf.Min(1f,(float)h*lily.width/(edge*lily.height));
            for(int x=0;x<edge;x++)
            {
                float u=(x+.5f)/edge;
                float opacity=1f-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.50f,1f,u));
                for(int y=0;y<h;y++)
                {
                    Color sample=lily.GetPixelBilinear(u,1f-heightUV+(y+.5f)/h*heightUV);
                    int i=y*w+x;
                    pixels[i]=Color.Lerp(pixels[i],sample,opacity);
                }
            }
            var result=new Texture2D(w,h,TextureFormat.RGBA32,false);
            result.SetPixels32(pixels);result.Apply();result.wrapMode=TextureWrapMode.Clamp;
            owned.Add(result);return result;
        }
        Texture2D BuildGlassTexture(Texture2D source)
        {
            int w=Mathf.Min(960,source.width),h=Mathf.Max(1,Mathf.RoundToInt(w*(float)source.height/source.width));
            var a=new Color[w*h];var b=new Color[w*h];
            for(int y=0;y<h;y++)for(int x=0;x<w;x++)
                a[y*w+x]=source.GetPixelBilinear((x+.5f)/w,(y+.5f)/h);
            int[] weights={1,4,6,4,1};
            for(int pass=0;pass<2;pass++)
            {
                for(int y=0;y<h;y++)for(int x=0;x<w;x++)
                {
                    Color sum=Color.clear;
                    for(int k=-2;k<=2;k++)
                    {
                        int sx=Mathf.Clamp(x+(pass==0?k*2:0),0,w-1);
                        int sy=Mathf.Clamp(y+(pass==1?k*2:0),0,h-1);
                        sum+=a[sy*w+sx]*weights[k+2];
                    }
                    b[y*w+x]=sum/16f;
                }
                var swap=a;a=b;b=swap;
            }
            var tex=new Texture2D(w,h,TextureFormat.RGBA32,false);
            tex.SetPixels(a);tex.Apply();tex.filterMode=FilterMode.Bilinear;
            tex.wrapMode=TextureWrapMode.Clamp;owned.Add(tex);return tex;
        }
        Texture2D CopyTint(Texture2D source)
        {
            var t=new Texture2D(source.width,source.height,TextureFormat.RGBA32,false);
            var px=source.GetPixels32();
            for(int i=0;i<px.Length;i++)
            {
                var c=px[i];float v=(c.r*.25f+c.g*.55f+c.b*.20f)*.58f;
                px[i]=new Color32((byte)v,(byte)v,(byte)v,255);
            }
            // Retain the eye accents in their original color during the desaturated opening.
            int w=source.width,h=source.height;
            for(int y=(int)(h*.72f);y<(int)(h*.86f);y++)for(int x=(int)(w*.65f);x<(int)(w*.75f);x++)
            {
                var c=source.GetPixel(x,y);
                if(c.r>c.g*1.5f&&c.r>c.b*1.35f)px[y*w+x]=c;
            }
            t.SetPixels32(px);t.Apply();t.filterMode=FilterMode.Bilinear;owned.Add(t);return t;
        }
        public void ReturnToTitle() => Open(false);
        void Open(bool pause)
        {
            pausedGame=pause;Visible=true;page=Page.Home;menuIndex=0;captureIndex=-1;pageAge=0;intro=pause?2f:0;creativePassModal=false;creativePassInput="";creativePassError=0f;
            room.SetMenuPaused(true);Cursor.visible=false;
        }
        void OpenCreativePasscode()
        {
            creativePassModal=true;creativePassInput="";creativePassError=0f;
            EclipseAudio.PlayMenuTick();
        }
        void TrySubmitCreativePasscode()
        {
            if(creativePassInput==CreativePasscode)
            {
                creativePassModal=false;creativePassInput="";creativePassError=0f;
                room.SetCreativeMode(true);
                EclipseAudio.PlayChest();
            }
            else
            {
                creativePassError=1.8f;creativePassInput="";
                EclipseAudio.PlayMenuTick();
            }
        }
        void AppendPassDigit(char d)
        {
            if(creativePassInput.Length>=6)return;
            creativePassInput+=d;
            EclipseAudio.PlayMenuTick();
            if(creativePassInput.Length==6)TrySubmitCreativePasscode();
        }
        void Update()
        {
            var k=Keyboard.current;
            if(!Visible)
            {
                if(EclipseInput.Pressed(EclipseAction.Pause)&&room.CanPause){room.SaveProgress();Open(true);}
                return;
            }
            float dt=Time.unscaledDeltaTime;intro+=dt;pageAge+=dt;bindingNoticeTime=Mathf.Max(0,bindingNoticeTime-dt);
            creativePassError=Mathf.Max(0f,creativePassError-dt);
            float smooth=1f-Mathf.Exp(-16f*dt);
            archiveSelection=Mathf.Lerp(archiveSelection,tab==1?1f:0f,smooth);
            heroSelectSlide=Mathf.Lerp(heroSelectSlide,chosenHero==EclipseHero.Lily?1f:0f,smooth);
            displayModeSlide=Mathf.Lerp(displayModeSlide,fullscreen?1f:0f,smooth);
            creativeModeSlide=Mathf.Lerp(creativeModeSlide,PrototypeRoom.CreativeMode?1f:0f,smooth);
            musicModeSlide=Mathf.Lerp(musicModeSlide,EclipseAudio.MusicEnabled?1f:0f,smooth);
            float targetSettingsY=settingsIndex==0?215f:settingsIndex==1?281f:settingsIndex==2?340f:settingsIndex==3?405f:470f;
            settingsCursorY=Mathf.Lerp(settingsCursorY,targetSettingsY,smooth);
            var targetCtrl=new Vector2(173f+(controlsIndex/ControlRows)*475f,198f+(controlsIndex%ControlRows)*27f);
            controlsCursorPos=Vector2.Lerp(controlsCursorPos,targetCtrl,smooth);
            var targetGallery=new Vector2(108f+(gallerySlot%3)*372f,210f+(gallerySlot/3)*230f);
            galleryCursorPos=Vector2.Lerp(galleryCursorPos,targetGallery,smooth);
            if(captureIndex>=0)
            {
                if(k!=null&&k.escapeKey.wasPressedThisFrame&&(capturePad||Actions[captureIndex]!=EclipseAction.Pause))captureIndex=-1;
                else if(Time.frameCount>captureFrame&&EclipseInput.Capture(Actions[captureIndex],capturePad)){bindingNotice="Binding saved / conflicts automatically swapped";bindingNoticeTime=3f;captureIndex=-1;}
                return;
            }
            if(creativePassModal)
            {
                if(k!=null)
                {
                    if(k.escapeKey.wasPressedThisFrame){creativePassModal=false;creativePassInput="";return;}
                    if(k.backspaceKey.wasPressedThisFrame&&creativePassInput.Length>0){creativePassInput=creativePassInput.Substring(0,creativePassInput.Length-1);EclipseAudio.PlayMenuTick();}
                    if(k.enterKey.wasPressedThisFrame||k.numpadEnterKey.wasPressedThisFrame)TrySubmitCreativePasscode();
                    Key[] digits={Key.Digit0,Key.Digit1,Key.Digit2,Key.Digit3,Key.Digit4,Key.Digit5,Key.Digit6,Key.Digit7,Key.Digit8,Key.Digit9};
                    Key[] numpad={Key.Numpad0,Key.Numpad1,Key.Numpad2,Key.Numpad3,Key.Numpad4,Key.Numpad5,Key.Numpad6,Key.Numpad7,Key.Numpad8,Key.Numpad9};
                    for(int d=0;d<10;d++)if(k[digits[d]].wasPressedThisFrame||k[numpad[d]].wasPressedThisFrame)AppendPassDigit((char)('0'+d));
                }
                if(Gamepad.current!=null&&Gamepad.current.buttonEast.wasPressedThisFrame){creativePassModal=false;creativePassInput="";}
                return;
            }
            if(page==Page.Controls&&k!=null&&wipe<0)
            {
                if(k.tabKey.wasPressedThisFrame){controlsIndex=(controlsIndex+((k.leftShiftKey.isPressed||k.rightShiftKey.isPressed)?-1:1)+Actions.Length)%Actions.Length;controllerFocus=true;}
                if(k.enterKey.wasPressedThisFrame){BeginCapture(controlsIndex,false);return;}
            }
            if(Mouse.current!=null&&(Mouse.current.delta.ReadValue()!=Vector2.zero||Mouse.current.leftButton.wasPressedThisFrame))controllerFocus=false;
            var pad=Gamepad.current;
            if(wipe<0&&intro>.65f&&(pad!=null||k!=null))
            {
                int vertical=(pad!=null&&pad.dpad.down.wasPressedThisFrame?1:0)-(pad!=null&&pad.dpad.up.wasPressedThisFrame?1:0);
                int horizontal=(pad!=null&&pad.dpad.right.wasPressedThisFrame?1:0)-(pad!=null&&pad.dpad.left.wasPressedThisFrame?1:0);
                bool confirm=pad!=null&&pad.buttonSouth.wasPressedThisFrame;
                bool altAction=pad!=null&&pad.buttonNorth.wasPressedThisFrame;
                if(k!=null&&page!=Page.Controls)
                {
                    int kv=(k.downArrowKey.wasPressedThisFrame||k.sKey.wasPressedThisFrame?1:0)-(k.upArrowKey.wasPressedThisFrame||k.wKey.wasPressedThisFrame?1:0);
                    int kh=(k.rightArrowKey.wasPressedThisFrame||k.dKey.wasPressedThisFrame?1:0)-(k.leftArrowKey.wasPressedThisFrame||k.aKey.wasPressedThisFrame?1:0);
                    if(kv!=0)vertical=kv;
                    if(kh!=0)horizontal=kh;
                    if(k.enterKey.wasPressedThisFrame||k.spaceKey.wasPressedThisFrame)confirm=true;
                    if(k.tabKey.wasPressedThisFrame)altAction=true;
                }
                if(vertical!=0||horizontal!=0||confirm)
                {
                    controllerFocus=true;
                    if(vertical!=0||horizontal!=0)EclipseAudio.PlayMenuTick();
                }
                if(page==Page.Home)
                {
                    int homeCount=pausedGame?7:6;
                    menuIndex=(menuIndex+vertical+homeCount)%homeCount;
                    if(vertical!=0&&menuIndex==1&&PlayerPrefs.GetInt("Eclipse.Save",0)!=1)menuIndex+=vertical;
                    if(confirm)ActivateHome(menuIndex);
                }
                else if(page==Page.Characters)
                {
                    if(horizontal!=0)chosenHero=horizontal>0?EclipseHero.Lily:EclipseHero.Noa;
                    if(confirm)ConfirmHero();
                }
                else if(page==Page.Settings)
                {
                    settingsIndex=(settingsIndex+vertical+5)%5;
                    if(settingsIndex==0&&horizontal!=0){fullscreen=horizontal>0;Screen.fullScreenMode=fullscreen?FullScreenMode.FullScreenWindow:FullScreenMode.Windowed;PlayerPrefs.SetInt("Eclipse.Fullscreen",fullscreen?1:0);PlayerPrefs.Save();}
                    if(settingsIndex==1&&horizontal!=0){volume=Mathf.Clamp01(volume+horizontal*.05f);AudioListener.volume=volume;PlayerPrefs.SetFloat("Eclipse.Volume",volume);PlayerPrefs.Save();}
                    if(settingsIndex==2&&confirm)Go(Page.Controls);
                    if(settingsIndex==3&&horizontal!=0)
                    {
                        if(horizontal>0&&!PrototypeRoom.CreativeMode)OpenCreativePasscode();
                        else if(horizontal<0&&PrototypeRoom.CreativeMode)room.SetCreativeMode(false);
                    }
                    if(settingsIndex==4&&horizontal!=0)EclipseAudio.SetMusicEnabled(horizontal>0);
                }
                else if(page==Page.Memories&&expanded==null)
                {
                    if(altAction){tab=1-tab;galleryPage=0;gallerySlot=0;}
                    if(tab==0&&(horizontal!=0||vertical!=0||confirm))
                    {
                        int index=Mathf.Clamp(galleryPage*6+gallerySlot,0,ArtKeys.Length-1);
                        index=Mathf.Clamp(index+horizontal+vertical*3,0,ArtKeys.Length-1);
                        galleryPage=index/6;gallerySlot=index%6;
                        if(confirm)expanded=ArtKeys[index];
                    }
                    else if(tab==1)galleryPage=Mathf.Clamp(galleryPage+horizontal,0,1);
                }
                else if(page==Page.Controls&&pad!=null)
                {
                    controlsIndex=(controlsIndex+vertical+horizontal*ControlRows+Actions.Length)%Actions.Length;
                    if(pad.buttonSouth.wasPressedThisFrame){BeginCapture(controlsIndex,true);return;}
                    if(pad.buttonNorth.wasPressedThisFrame){EclipseInput.Reset();bindingNotice="Default bindings restored";bindingNoticeTime=3f;}
                }
                if(pad!=null&&pad.buttonEast.wasPressedThisFrame){if(expanded!=null)expanded=null;else if(page==Page.Controls)Go(Page.Settings);else if(page!=Page.Home)Go(Page.Home);else if(pausedGame)BeginGame(false,true);}
            }
            if((k!=null&&k.escapeKey.wasPressedThisFrame||pad!=null&&pad.startButton.wasPressedThisFrame)&&wipe<0)
            {
                if(expanded!=null)expanded=null;
                else if(page==Page.Controls)Go(Page.Settings);
                else if(page!=Page.Home)Go(Page.Home);
                else if(pausedGame)BeginGame(false,true);
            }
            if(wipe<0)return;
            wipe+=dt;
            if(wipe>=.30f&&wipe-dt<.30f)
            {
                if(starting)
                {
                    if(!pausedGame||!continuing)room.StartFromMenu(continuing,chosenHero);
                    room.SetMenuPaused(true);
                }
                else {page=next;pageAge=0;expanded=null;}
            }
            if(wipe>=.60f)
            {
                wipe=-1;
                if(starting)
                {
                    starting=false;Visible=false;pausedGame=false;
                    room.SetMenuPaused(false);Cursor.visible=true;
                }
            }
        }
        void Go(Page p)
        {
            if(wipe>=0)return;
            settingsHover=null;
            settingsHint=null;
            if(draggingVolume)
            {
                GUIUtility.hotControl=0;
                draggingVolume=false;
                PlayerPrefs.Save();
            }
            next=p;starting=false;wipe=0;
        }
        void BeginGame(bool resume,bool keepSession=false)
        {
            if(wipe>=0)return;
            starting=true;continuing=resume||keepSession;
            if(!keepSession)pausedGame=false;
            wipe=0;
        }
        GUIStyle Label(int size,Color color,bool bold=true,TextAnchor align=TextAnchor.MiddleLeft)
        {
            var s=new GUIStyle(GUI.skin.label){fontSize=size,fontStyle=bold?FontStyle.Bold:FontStyle.Normal,alignment=align};
            s.normal.textColor=color;if(uiFont)s.font=uiFont;return s;
        }
        Rect NativeRect(Rect r)
        {
            Vector3 pos=GUI.matrix.MultiplyPoint3x4(new Vector3(r.x,r.y,0));
            Vector3 end=GUI.matrix.MultiplyPoint3x4(new Vector3(r.xMax,r.yMax,0));
            return new Rect(pos.x,pos.y,end.x-pos.x,end.y-pos.y);
        }
        void Fill(Rect r,Color c)
        {
            if(Event.current.type==EventType.Repaint)EclipseCanvasUi.Menu.Image(NativeRect(r),Texture2D.whiteTexture,c,ScaleMode.StretchToFill);
        }
        void Image(Rect r,Texture texture,ScaleMode mode=ScaleMode.ScaleAndCrop)
        {
            if(Event.current.type==EventType.Repaint)EclipseCanvasUi.Menu.Image(NativeRect(r),texture,Color.white,mode);
        }
        bool Hit(Rect r)=>GUI.Button(r,GUIContent.none,GUIStyle.none);
        // Draw glyphs in actual render-target pixels, not as a scaled small GUI font.
        void Text(Rect r,string s,int size,Color c,bool bold=true,TextAnchor align=TextAnchor.MiddleLeft)
        {
            NativeText(r,s,size,c,bold,align,null);
        }
        void NativeText(Rect r,string value,int size,Color color,bool bold,TextAnchor align,Font overrideFont)
        {
            if(Event.current.type!=EventType.Repaint)return;
            EclipseCanvasUi.Menu.Text(NativeRect(r),value,Mathf.Max(14,size*uiScale),color,bold,align,overrideFont);
        }
        void OnGUI()
        {
            if(!Visible){if(Event.current.type==EventType.Repaint)EclipseCanvasUi.Menu.Hide();return;}
            if(Event.current.type==EventType.Repaint)EclipseCanvasUi.Menu.Begin();
            Matrix4x4 old=GUI.matrix;
            float scale=Mathf.Min(Screen.width/1280f,Screen.height/720f);
            float ox=(Screen.width-1280*scale)*.5f,oy=(Screen.height-720*scale)*.5f;
            uiScale=scale;uiX=ox;uiY=oy;
            Fill(new Rect(0,0,Screen.width,Screen.height),Navy);
            GUI.matrix=Matrix4x4.TRS(new Vector3(ox,oy,0),Quaternion.identity,new Vector3(scale,scale,1));
            var canvas=new Rect(0,0,1280,720);
            Fill(canvas,Navy);
            if(page==Page.Home)
            {
                bool ambient=Event.current.type==EventType.Repaint && intro>=1f && wipe<0;
                Image(canvas,intro<.65f?greyPoster:homePoster);
                if(ambient && homePoster)DrawHomeInterference();
                if(intro>.65f)Home();
            }
            else
            {
                Image(canvas,page==Page.Memories?softPoster:homePoster);
                Fill(canvas,new Color(0,0,0,page==Page.Memories?.82f:.76f));
                if(page==Page.Settings)UpdateSettingsFocus();
                SubHeader();
                if(page==Page.Settings)Settings();
                if(page==Page.Controls)Controls();
                if(page==Page.Memories)Memories();
                if(page==Page.Backers)Backers();
                if(page==Page.Characters)Characters();
            }
            if(wipe>=0)
            {
                float progress=wipe/.30f;
                if(progress<1)
                {
                    float y=720*progress;
                    Fill(new Rect(0,0,1280,y),Navy);Fill(new Rect(0,y-12,1280,12),Salmon);
                }
                else
                {
                    float reveal=720*Mathf.Clamp01(progress-1);
                    Fill(new Rect(0,reveal,1280,720-reveal),Navy);Fill(new Rect(0,reveal,1280,8),Salmon);
                }
            }
            var m=Event.current.mousePosition;
            // The cursor is drawn last, above the transition and all menu controls.
            Image(new Rect(m.x-3,m.y-2,28,28),cursor,ScaleMode.StretchToFill);
            GUI.matrix=old;
            if(Event.current.type==EventType.Repaint)EclipseCanvasUi.Menu.End();
        }
        void Home()
        {
            float t=Time.unscaledTime;
            var logo=new Rect(54,110,408,75);
            float jitter=intro<1f ? Mathf.Sin(t*80)*3f : 0f;
            if(intro>=1f && wipe<0)
            {
                float phase=Mathf.Repeat(pageAge,3.1f);
                // Step the two colored outlines apart, then briefly swap sides.
                if(phase<.10f)jitter=-7f;
                else if(phase<.17f)jitter=8f;
            }
            Text(new Rect(logo.x-3+jitter,logo.y,logo.width,logo.height),"ECLIPSE",62,Blue,true,TextAnchor.MiddleCenter);
            Text(new Rect(logo.x+3-jitter,logo.y,logo.width,logo.height),"ECLIPSE",62,Salmon,true,TextAnchor.MiddleCenter);
            Text(logo,"ECLIPSE",62,Paper,true,TextAnchor.MiddleCenter);
            Text(new Rect(54,184,408,28),"THE  /  CRIMSON  /  AFTERIMAGE",14,Paper,true,TextAnchor.MiddleCenter);
            string[] labels=pausedGame?new[]{"Resume","Continue","Settings","Fleeting Memories","Backers","Exit","Switch heroine"}:new[]{"Begin journey","Continue","Settings","Fleeting Memories","Backers","Exit"};
            for(int i=0;i<labels.Length;i++)
            {
                var r=new Rect(62,280+i*(pausedGame?58:70),392,48);
                bool enabled=i!=1||PlayerPrefs.GetInt("Eclipse.Save",0)==1;
                if(MenuButton(r,labels[i],i,enabled))ActivateHome(i);
            }

            if(intro<1.0f)
            {
                float y=Mathf.Repeat(intro*1300,720);
                Fill(new Rect(0,y,1280,5),new Color(Salmon.r,Salmon.g,Salmon.b,.7f));
            }
        }
        void ActivateHome(int i)
        {
            if(i==0){if(pausedGame)BeginGame(false,true);else{switchingHero=false;chosenHero=EclipseHero.Noa;Go(Page.Characters);}}
            else if(i==1&&PlayerPrefs.GetInt("Eclipse.Save",0)==1)BeginGame(true);
            else if(i==2){settingsIndex=0;Go(Page.Settings);}
            else if(i==3)Go(Page.Memories);
            else if(i==4)Go(Page.Backers);
            else if(i==5)Application.Quit();
            else if(i==6&&pausedGame){switchingHero=true;chosenHero=room.Hero;Go(Page.Characters);}
        }
        bool MenuButton(Rect r,string label,int index,bool enabled)
        {
            if(Event.current.type==EventType.Repaint)
            {
                bool focused=enabled&&wipe<0&&(controllerFocus?menuIndex==index:r.Contains(Event.current.mousePosition));
                float now=Time.unscaledTime;
                if(focused&&!rowFocused[index]){hoverBegan[index]=now;if(!controllerFocus)EclipseAudio.PlayMenuTick();}
                rowFocused[index]=focused;
                float amount=Mathf.MoveTowards(hoverAmount[index],focused?1f:0f,
                    Time.unscaledDeltaTime/(focused?.09f:.22f));
                hoverAmount[index]=amount;
                var ribbon=r;
                ribbon.xMin-=amount*10;
                ribbon.xMax+=amount*10;
                ribbon.yMin-=amount*4;
                ribbon.yMax+=amount*4;
                float age=now-hoverBegan[index];
                float tear=focused?1f-Mathf.SmoothStep(0,1,age/.22f):Mathf.Sin(amount*Mathf.PI);
                if(amount>0&&tear>.025f)DistortRibbonBackground(ribbon,age,tear);
                Image(ribbon,strip,ScaleMode.StretchToFill);
                var rule=new Color(.15f,.15f,.18f,.50f);
                Fill(new Rect(ribbon.x+24,ribbon.y,ribbon.width-48,1.5f),rule);
                Fill(new Rect(ribbon.x+24,ribbon.yMax-1.5f,ribbon.width-48,1.5f),rule);
                Color idle=enabled?Navy:new Color(.42f,.43f,.46f);
                if(amount>0)
                    DrawOptionHover(ribbon,label,age,amount,tear,focused,idle);
                else Text(r,label,27,idle,true,TextAnchor.MiddleCenter);
            }
            return enabled&&wipe<0&&Hit(r);
        }
        void DistortRibbonBackground(Rect row,float age,float tear)
        {
            if(!homePoster)return;
            int tick=Mathf.FloorToInt(age*30);
            for(int band=0;band<12;band++)
            {
                float height=row.height/12;
                var dest=new Rect(row.x,row.y+band*height,row.width,height);
                float shift=Mathf.Sin(band*3.7f+tick*2.1f)*18*tear;
                PosterSlice(dest,shift,tear);
            }
        }

        void PosterSlice(Rect dest,float shift,float opacity)
        {
            float aspect=(float)homePoster.width/homePoster.height;
            float u=Mathf.Min(1f,(1280f/720)/aspect),v=Mathf.Min(1f,aspect/(1280f/720));
            var uv=new Rect((1-u)*.5f+(dest.x+shift)*u/1280,
                (1-v)*.5f+(720-dest.yMax)*v/720,dest.width*u/1280,dest.height*v/720);
            EclipseCanvasUi.Menu.Image(NativeRect(dest),homePoster,new Color(1,1,1,opacity),ScaleMode.StretchToFill,uv);
        }

        // In menu coordinates, each strip crosses an illustrated edge so the split is visible.
        static readonly Rect[] interferenceAreas={
            new Rect(586,280,305,20), new Rect(784,157,272,16),
            new Rect(423,490,280,18), new Rect(886,410,299,21)
        };
        readonly Texture2D[] interferenceStrips=new Texture2D[interferenceAreas.Length];

        void BuildInterferenceStrips(Texture2D poster)
        {
            float pixelsPerUnit=Mathf.Min(poster.width/1280f,poster.height/720f);
            float left=(poster.width-1280*pixelsPerUnit)*.5f;
            float bottom=(poster.height-720*pixelsPerUnit)*.5f;
            for(int i=0;i<interferenceAreas.Length;i++)
            {
                Rect area=interferenceAreas[i];
                int w=(int)area.width,h=(int)area.height;
                var pixels=new Color32[w*h];
                for(int y=0;y<h;y++)
                {
                    int band=y*3/h;
                    float offset=band==1?-6f:3f;
                    float v=(bottom+(720-area.yMax+y+.5f)*pixelsPerUnit)/poster.height;
                    for(int x=0;x<w;x++)
                    {
                        float u=(left+(area.x+x+.5f+offset)*pixelsPerUnit)/poster.width;
                        float split=5f*pixelsPerUnit/poster.width;
                        Color c=poster.GetPixelBilinear(u,v);
                        c.r=poster.GetPixelBilinear(u+split,v).r;
                        c.b=poster.GetPixelBilinear(u-split,v).b;
                        c.a=1f;
                        pixels[y*w+x]=c;
                    }
                }
                var tex=new Texture2D(w,h,TextureFormat.RGBA32,false);
                tex.wrapMode=TextureWrapMode.Clamp;
                tex.SetPixels32(pixels);
                tex.Apply(false,true);
                interferenceStrips[i]=tex;
                owned.Add(tex);
            }
        }

        void DrawHomeInterference()
        {
            const float interval=.94f;
            if(Mathf.Repeat(pageAge,interval)>=.22f)return;
            int index=Mathf.FloorToInt(pageAge/interval)%interferenceAreas.Length;
            Image(interferenceAreas[index],interferenceStrips[index],ScaleMode.StretchToFill);
        }

        void DrawOptionHover(Rect row,string label,float age,float amount,float tear,bool focused,Color idle)
        {
            if(!homeLabels.TryGetValue(label,out var glyphs))
            {
                glyphs=EclipseCanvasUi.CreateLabelTexture(label);
                homeLabels[label]=glyphs;
                if(glyphs)owned.Add(glyphs);
            }

            // The reference settles into a pink label on the original pale strip.
            // Both entering and leaving briefly displace horizontal pieces of the lettering.
            Color face=Color.Lerp(idle,HoverPink,amount);
            if(glyphs)
            {
                float scale=Mathf.Min(Mathf.Lerp(27,31,amount)/48f,(row.width-74)/glyphs.width);
                var box=new Rect(row.center.x-glyphs.width*scale*.5f,row.center.y-glyphs.height*scale*.5f,
                    glyphs.width*scale,glyphs.height*scale);
                var canvas=EclipseCanvasUi.Menu;
                if(tear>.025f)
                {
                    int tick=Mathf.FloorToInt(age*30);
                    for(int band=0;band<10;band++)
                    {
                        float noise=Mathf.Sin(band*7.13f+tick*2.31f);
                        var slice=new Rect(box.x+noise*tear*12,box.y+band*box.height/10,box.width,box.height/10);
                        var uv=new Rect(0,(9-band)/10f,1,.1f);
                        float split=(3+5*Mathf.Abs(noise))*tear;
                        slice.x-=split;
                        canvas.Image(NativeRect(slice),glyphs,new Color(1,.13f,.48f,tear),ScaleMode.StretchToFill,uv);
                        slice.x+=2*split;
                        canvas.Image(NativeRect(slice),glyphs,new Color(.03f,.91f,1,tear),ScaleMode.StretchToFill,uv);
                        slice.x-=split;
                        canvas.Image(NativeRect(slice),glyphs,face,ScaleMode.StretchToFill,uv);
                    }
                    for(int i=0;i<4;i++)
                    {
                        float x=row.x+row.width*(.19f+i*.17f);
                        float y=row.y+3+Mathf.Repeat(i*11+tick*7,row.height-6);
                        Fill(new Rect(x,y,(24+i*9)*tear,2),new Color(.08f,.08f,.14f,.55f*tear));
                    }
                }
                else canvas.Image(NativeRect(box),glyphs,face,ScaleMode.StretchToFill);
            }
            else Text(row,label,30,face,true,TextAnchor.MiddleCenter);

            float turn=Mathf.Clamp01(age/.32f);
            float angle=focused?Mathf.Sin(turn*Mathf.PI)*44f:(1-amount)*45f;
            float size=amount*(.58f+.42f*Mathf.SmoothStep(0,1,turn));
            // During a stationary hover the black tile turns again roughly every two seconds.
            float phase=Mathf.Repeat(Mathf.Max(0,age-.42f),2f);
            float spin=focused?90f*Mathf.SmoothStep(0,1,Mathf.Clamp01(phase/.27f)):0;
            float drift=focused?Mathf.Sin(age*3f)*3f*turn:0;
            float rearAngle=Mathf.Repeat(angle+spin+45,90)-45;
            float left=row.x+80+drift;
            HoverSquare(left+14,row.y-6,26*size,rearAngle,Color.black,Paper,amount);
            HoverSquare(left,row.y+16,39*size,-angle,TileRed,Paper,amount);
            HoverSquare(row.xMax-86-drift,row.yMax,26*size,angle,Paper,Navy,amount);
        }

        void HoverSquare(float x,float y,float side,float angle,Color inside,Color border,float alpha)
        {
            // Cache antialiased square silhouettes at small angular increments.
            // A square is symmetric at +/-45 degrees and repeats every 90 degrees.
            int step=Mathf.Clamp(Mathf.RoundToInt((angle+45)/7.5f),0,12);
            var mask=squareMasks[step];
            if(!mask)
            {
                const int resolution=64;
                mask=new Texture2D(resolution,resolution,TextureFormat.RGBA32,false);
                float radians=(step*7.5f-45)*Mathf.Deg2Rad;
                float c=Mathf.Cos(radians),s=Mathf.Sin(radians);
                var pixels=new Color32[resolution*resolution];
                for(int py=0;py<resolution;py++)for(int px=0;px<resolution;px++)
                {
                    float u=px+.5f-resolution*.5f,v=py+.5f-resolution*.5f;
                    float distance=Mathf.Max(Mathf.Abs(u*c-v*s),Mathf.Abs(u*s+v*c));
                    pixels[py*resolution+px]=new Color(1,1,1,Mathf.Clamp01(22.5f-distance));
                }
                mask.SetPixels32(pixels);mask.Apply(false,true);mask.wrapMode=TextureWrapMode.Clamp;
                squareMasks[step]=mask;owned.Add(mask);
            }
            float extent=side*64/44;
            border.a=inside.a=alpha;
            var canvas=EclipseCanvasUi.Menu;
            canvas.Image(NativeRect(new Rect(x-extent/2,y-extent/2,extent,extent)),mask,border,ScaleMode.StretchToFill);
            extent*=.80f;
            canvas.Image(NativeRect(new Rect(x-extent/2,y-extent/2,extent,extent)),mask,inside,ScaleMode.StretchToFill);
        }
        void SubHeader()
        {
            string title=page==Page.Settings?"Settings":page==Page.Controls?"Controls":page==Page.Memories?"Fleeting Memories":page==Page.Characters?"Choose your heroine":"Backers";
            if(page==Page.Settings)
            {
                Text(new Rect(245,22,365,82),"[ECLIPSE]",50,Salmon,true,TextAnchor.MiddleRight);
                Text(new Rect(640,22,390,82),title,50,Paper);
            }
            else Text(new Rect(0,17,1280,74),title,48,Paper,true,TextAnchor.MiddleCenter);
            Fill(new Rect(108,120,1064,2),Paper);
            string a=page==Page.Controls?"Choose your own rhythm.":page==Page.Settings?settingsHint:page==Page.Memories?"Fragments from the crimson world.":page==Page.Characters?"Two souls beneath one eclipse.":"The people behind the moon.";
            int n=Mathf.Min(a.Length,Mathf.FloorToInt((page==Page.Settings?Mathf.Max(0,pageAge-settingsHintStart):pageAge)*28));
            Text(new Rect(0,page==Page.Settings?135:88,1280,30),a.Substring(0,n),20,Paper,false,TextAnchor.MiddleCenter);
            var r=new Rect(1030,52,142,60);
            if(expanded==null&&HeaderReturn(r)){captureIndex=-1;Go(page==Page.Controls?Page.Settings:Page.Home);}
        }
        bool HeaderReturn(Rect r)
        {
            Text(r,"Return",32,!creativePassModal&&r.Contains(Event.current.mousePosition)?Salmon:Paper,true,TextAnchor.MiddleRight);
            return !creativePassModal&&wipe<0&&Hit(r);
        }
        static readonly Rect WindowOption=new Rect(350,215,178,36);
        static readonly Rect FullOption=new Rect(540,215,178,36);
        static readonly Rect VolumeTrack=new Rect(350,281,546,34);
        static readonly Rect BindingsOption=new Rect(350,340,320,36);
        static readonly Rect CreativeOffOption=new Rect(350,405,178,36);
        static readonly Rect CreativeOnOption=new Rect(540,405,178,36);
        static readonly Rect MusicOffOption=new Rect(350,470,178,36);
        static readonly Rect MusicOnOption=new Rect(540,470,178,36);

        void UpdateSettingsFocus()
        {
            var mouse=Event.current.mousePosition;
            string target=null;
            if(wipe<0)
            {
                if(controllerFocus)
                    target=settingsIndex==0?(fullscreen?"Fullscreen":"Windowed"):settingsIndex==1?"Volume":settingsIndex==2?"Customize controls":settingsIndex==3?(PrototypeRoom.CreativeMode?"CreativeOn":"CreativeOff"):(EclipseAudio.MusicEnabled?"MusicOn":"MusicOff");
                else if(WindowOption.Contains(mouse))target="Windowed";
                else if(FullOption.Contains(mouse))target="Fullscreen";
                else if(draggingVolume||VolumeTrack.Contains(mouse))target="Volume";
                else if(BindingsOption.Contains(mouse))target="Customize controls";
                else if(CreativeOffOption.Contains(mouse))target="CreativeOff";
                else if(CreativeOnOption.Contains(mouse))target="CreativeOn";
                else if(MusicOffOption.Contains(mouse))target="MusicOff";
                else if(MusicOnOption.Contains(mouse))target="MusicOn";
            }
            if(target!=settingsHover)
            {
                settingsHover=target;
                settingsHoverStart=Time.unscaledTime;
                if(target!=null)EclipseAudio.PlayMenuTick();
            }
            string hint="Make the world your own.";
            if(target=="Windowed"||target=="Fullscreen")hint="How would you like your world to unfold before you?";
            else if(target=="Volume")hint="How loud should the world sound?";
            else if(target=="Customize controls")hint="Choose your own rhythm.";
            else if(target=="CreativeOff"||target=="CreativeOn")hint="Sandbox mode: all weapons, abilities, doors & achievements unlocked.";
            else if(target=="MusicOff"||target=="MusicOn")hint="Toggle ambient gothic soundtrack while keeping sound effects.";
            if(hint!=settingsHint){settingsHint=hint;settingsHintStart=pageAge;}
        }

        void EnsureRoundedMasks()
        {
            if(circleMask)return;
            const int n=64;
            circleMask=new Texture2D(n,n,TextureFormat.RGBA32,false);
            var fillPx=new Color32[n*n];
            float half=n*.5f, radius=half-1f;
            for(int y=0;y<n;y++)for(int x=0;x<n;x++)
            {
                float d=Mathf.Sqrt((x+.5f-half)*(x+.5f-half)+(y+.5f-half)*(y+.5f-half));
                byte fa=(byte)Mathf.RoundToInt(Mathf.Clamp01(radius-d+1f)*255f);
                fillPx[y*n+x]=new Color32(255,255,255,fa);
            }
            circleMask.SetPixels32(fillPx);circleMask.Apply(false,true);circleMask.filterMode=FilterMode.Bilinear;circleMask.wrapMode=TextureWrapMode.Clamp;
            owned.Add(circleMask);
        }

        void FillRounded(Rect r,Color color,float radius)
        {
            if(r.width<=0||r.height<=0)return;
            EnsureRoundedMasks();
            float rad=Mathf.Min(radius,r.width*.5f,r.height*.5f);
            if(rad<1f){Fill(r,color);return;}
            var canvas=EclipseCanvasUi.Menu;
            canvas.Image(NativeRect(new Rect(r.x,r.y,rad,rad)),circleMask,color,ScaleMode.StretchToFill,new Rect(0f,.5f,.5f,.5f));
            canvas.Image(NativeRect(new Rect(r.xMax-rad,r.y,rad,rad)),circleMask,color,ScaleMode.StretchToFill,new Rect(.5f,.5f,.5f,.5f));
            canvas.Image(NativeRect(new Rect(r.x,r.yMax-rad,rad,rad)),circleMask,color,ScaleMode.StretchToFill,new Rect(0f,0f,.5f,.5f));
            canvas.Image(NativeRect(new Rect(r.xMax-rad,r.yMax-rad,rad,rad)),circleMask,color,ScaleMode.StretchToFill,new Rect(.5f,0f,.5f,.5f));
            float innerW=r.width-rad*2f;
            if(innerW>0)
            {
                Fill(new Rect(r.x+rad,r.y,innerW,rad),color);
                Fill(new Rect(r.x+rad,r.yMax-rad,innerW,rad),color);
            }
            float innerH=r.height-rad*2f;
            if(innerH>0)Fill(new Rect(r.x,r.y+rad,r.width,innerH),color);
        }

        void DrawSettingsInterference(Rect bounds)
        {
            if(Event.current.type!=EventType.Repaint)return;
            float progress=Mathf.Clamp01((Time.unscaledTime-settingsHoverStart)/.24f);
            if(progress>=1f)return;
            float alpha=.38f*Mathf.Sin(progress*Mathf.PI);
            float x=Mathf.Lerp(bounds.x+12,bounds.xMax-38,progress);
            Fill(new Rect(x,bounds.y+7,22,2),new Color(Salmon.r,Salmon.g,Salmon.b,alpha));
            Fill(new Rect(x+9,bounds.y+10,13,1),new Color(Paper.r,Paper.g,Paper.b,alpha));
            Fill(new Rect(x+4,bounds.yMax-8,26,2),new Color(Blue.r,Blue.g,Blue.b,alpha));
        }

        bool SettingsOption(Rect bounds,string label,bool selected=false,string focusKey=null)
        {
            bool hover=settingsHover==(focusKey??label);
            FillRounded(bounds,new Color(.8f,.65f,.85f,hover?.14f:.06f),9f);
            if(hover)DrawSettingsInterference(bounds);
            // The selection marker survives a hover on another choice.
            if(selected)FillRounded(new Rect(bounds.x,bounds.y,12,bounds.height),Paper,6f);
            Text(new Rect(bounds.x+17,bounds.y,bounds.width-17,bounds.height),label,27,hover?HoverPink:Paper);
            return !creativePassModal&&wipe<0&&Hit(bounds);
        }

        void Settings()
        {
            Text(new Rect(55,212,255,42),"Display Mode",27,Paper,true,TextAnchor.MiddleRight);
            if(SettingsOption(WindowOption,"Windowed",false)&&fullscreen)
            {Screen.fullScreenMode=FullScreenMode.Windowed;fullscreen=false;PlayerPrefs.SetInt("Eclipse.Fullscreen",0);PlayerPrefs.Save();}
            if(SettingsOption(FullOption,"Fullscreen",false)&&!fullscreen)
            {Screen.fullScreenMode=FullScreenMode.FullScreenWindow;fullscreen=true;PlayerPrefs.SetInt("Eclipse.Fullscreen",1);PlayerPrefs.Save();}
            FillRounded(new Rect(Mathf.Lerp(WindowOption.x,FullOption.x,displayModeSlide),WindowOption.y,12,WindowOption.height),Paper,6f);

            Text(new Rect(55,277,255,42),"Master Volume",27,Paper,true,TextAnchor.MiddleRight);
            var track=VolumeTrack;
            float offset=(track.width-16)*volume;
            FillRounded(track,new Color(.56f,.56f,.56f,1),9f);
            FillRounded(new Rect(track.x,track.y,offset+8,track.height),Color.white,9f);
            if(settingsHover=="Volume")DrawSettingsInterference(track);
            var thumb=new Rect(track.x+offset,track.y,16,track.height);
            FillRounded(thumb,Paper,6f);
            FillRounded(new Rect(thumb.x+1,thumb.y+1,14,thumb.height-2),Color.black,5f);
            Text(new Rect(930,277,100,42),Mathf.RoundToInt(volume*100)+"%",18,Paper);
            var e=Event.current;
            int sliderId=GUIUtility.GetControlID(FocusType.Passive);
            if(!creativePassModal&&wipe<0&&e.type==EventType.MouseDown&&e.button==0&&track.Contains(e.mousePosition))
            {GUIUtility.hotControl=sliderId;draggingVolume=true;}
            if(draggingVolume&&GUIUtility.hotControl==sliderId&&
                (e.type==EventType.MouseDown||e.type==EventType.MouseDrag||e.type==EventType.MouseUp))
            {
                volume=Mathf.Clamp01((e.mousePosition.x-track.x-8)/(track.width-16));
                AudioListener.volume=volume;
                PlayerPrefs.SetFloat("Eclipse.Volume",volume);
                if(e.type==EventType.MouseUp){GUIUtility.hotControl=0;draggingVolume=false;PlayerPrefs.Save();}
                e.Use();
            }
            Text(new Rect(55,337,255,42),"Controls",27,Paper,true,TextAnchor.MiddleRight);
            if(SettingsOption(BindingsOption,"Customize controls")){controlsIndex=0;Go(Page.Controls);}
            bool creative=PrototypeRoom.CreativeMode;
            Text(new Rect(55,402,255,42),"Creative Mode",27,Paper,true,TextAnchor.MiddleRight);
            if(SettingsOption(CreativeOffOption,"Off",false,"CreativeOff")&&creative)room.SetCreativeMode(false);
            if(SettingsOption(CreativeOnOption,"On",false,"CreativeOn")&&!creative)OpenCreativePasscode();
            FillRounded(new Rect(Mathf.Lerp(CreativeOffOption.x,CreativeOnOption.x,creativeModeSlide),CreativeOffOption.y,12,CreativeOffOption.height),Paper,6f);
            bool musicOn=EclipseAudio.MusicEnabled;
            Text(new Rect(55,467,255,42),"Ambient Music",27,Paper,true,TextAnchor.MiddleRight);
            if(SettingsOption(MusicOffOption,"Off",false,"MusicOff")&&musicOn)EclipseAudio.SetMusicEnabled(false);
            if(SettingsOption(MusicOnOption,"On",false,"MusicOn")&&!musicOn)EclipseAudio.SetMusicEnabled(true);
            FillRounded(new Rect(Mathf.Lerp(MusicOffOption.x,MusicOnOption.x,musicModeSlide),MusicOffOption.y,12,MusicOffOption.height),Paper,6f);
            Text(new Rect(350,536,800,38),"Keyboard: Arrows / WASD + Enter   /   Gamepad: D-Pad + A / B",17,Paper,false);
            if(controllerFocus&&!creativePassModal)FillRounded(new Rect(track.x-11,settingsCursorY,4,36),HoverPink,2f);
            if(creativePassModal)DrawCreativePassModal();
        }
        void DrawCreativePassModal()
        {
            Fill(new Rect(0,0,1280,720),new Color(.015f,.01f,.03f,.78f));
            var box=new Rect(420,150,440,420);
            FillRounded(new Rect(box.x-2,box.y-2,box.width+4,box.height+4),creativePassError>0?TileRed:Salmon,16f);
            FillRounded(box,new Color(.05f,.055f,.11f,.97f),14f);
            Text(new Rect(box.x,box.y+18,box.width,34),"CREATIVE MODE LOCKED",24,Paper,true,TextAnchor.MiddleCenter);
            Text(new Rect(box.x,box.y+52,box.width,24),creativePassError>0?"INCORRECT PASSCODE — TRY AGAIN":"Enter 6-digit passcode (0-9)",15,creativePassError>0?TileRed:HoverPink,creativePassError>0,TextAnchor.MiddleCenter);
            for(int i=0;i<6;i++)
            {
                var slot=new Rect(box.x+56+i*56,box.y+92,46,52);
                bool filled=i<creativePassInput.Length;
                FillRounded(slot,new Color(.12f,.13f,.22f,.95f),9f);
                FillRounded(new Rect(slot.x+8,slot.yMax-3,slot.width-16,3),filled?Salmon:new Color(1,1,1,.22f),1.5f);
                if(filled)Text(slot,creativePassInput[i].ToString(),26,Paper,true,TextAnchor.MiddleCenter);
            }
            string[] keys={"1","2","3","4","5","6","7","8","9","CLR","0","DEL"};
            for(int i=0;i<12;i++)
            {
                int col=i%3,row=i/3;
                var kr=new Rect(box.x+65+col*106,box.y+162+row*48,96,40);
                if(QuietButton(kr,keys[i]))
                {
                    if(keys[i]=="CLR"){creativePassInput="";EclipseAudio.PlayMenuTick();}
                    else if(keys[i]=="DEL"){if(creativePassInput.Length>0){creativePassInput=creativePassInput.Substring(0,creativePassInput.Length-1);EclipseAudio.PlayMenuTick();}}
                    else AppendPassDigit(keys[i][0]);
                }
            }
            if(QuietButton(new Rect(box.x+65,box.y+360,150,40),"UNLOCK"))TrySubmitCreativePasscode();
            if(QuietButton(new Rect(box.x+225,box.y+360,150,40),"CANCEL")){creativePassModal=false;creativePassInput="";}
        }
        void BeginCapture(int index,bool pad)
        {
            captureIndex=index;capturePad=pad;captureFrame=Time.frameCount;
        }
        void Controls()
        {
            Text(new Rect(180,173,455,23),"ACTION                       KEYBOARD                 GAMEPAD",12,Salmon,false);
            Text(new Rect(655,173,455,23),"ACTION                       KEYBOARD                 GAMEPAD",12,Salmon,false);
            for(int i=0;i<Actions.Length;i++)
            {
                float x=180+(i/ControlRows)*475,y=198+(i%ControlRows)*27;
                var a=Actions[i];
                Text(new Rect(x,y,143,25),EclipseInput.ActionLabel(a),14,Paper);
                if(QuietButton(new Rect(x+145,y,126,25),captureIndex==i&&!capturePad?"PRESS KEY":EclipseInput.KeyLabel(a)))BeginCapture(i,false);
                if(QuietButton(new Rect(x+276,y,181,25),captureIndex==i&&capturePad?"PRESS BUTTON":EclipseInput.PadLabel(a)))BeginCapture(i,true);
            }
            if(controllerFocus)FillRounded(new Rect(controlsCursorPos.x,controlsCursorPos.y,4,25),Salmon,2f);
            string hint=captureIndex>=0?"PRESS A NEW INPUT / ESC CANCEL":bindingNoticeTime>0?bindingNotice:"Click to change / Tab + Enter: keyboard / D-pad + A: gamepad";
            Text(new Rect(185,582,960,30),hint,16,Paper,false);
            Text(new Rect(185,608,960,22),"Duplicate bindings swap / Auto-save / Gamepad Y: reset defaults.",13,Paper,false);
            if(QuietButton(new Rect(350,638,280,37),"RESET DEFAULTS")){captureIndex=-1;EclipseInput.Reset();bindingNotice="Default bindings restored";bindingNoticeTime=3f;}
            if(QuietButton(new Rect(650,638,280,37),"RETURN")){captureIndex=-1;Go(Page.Settings);}
        }
        // Submenu controls stay calm: a single sliding selection indicator and no glitch.
        int ChoicePair(Rect r,string left,string right,float selection)
        {
            float half=r.width*.5f;
            float slide=Mathf.SmoothStep(0,1,selection);
            var a=new Rect(r.x,r.y,half,r.height);
            var b=new Rect(r.x+half,r.y,half,r.height);
            FillRounded(new Rect(r.x+half*slide+12,r.y+8,6,r.height-16),Paper,3f);
            Color muted=new Color(Paper.r,Paper.g,Paper.b,.67f);
            Text(a,left,22,Color.Lerp(Paper,muted,slide),true,TextAnchor.MiddleCenter);
            Text(b,right,22,Color.Lerp(muted,Paper,slide),true,TextAnchor.MiddleCenter);
            if(wipe<0&&Hit(a))return 0;
            if(wipe<0&&Hit(b))return 1;
            return -1;
        }
        bool QuietButton(Rect r,string label,bool enabled=true)
        {
            bool hover=enabled&&wipe<0&&r.Contains(Event.current.mousePosition);
            float rad=Mathf.Min(10f,r.height*.35f);
            FillRounded(r,new Color(.8f,.65f,.85f,hover?.16f:.07f),rad);
            float barPad=Mathf.Min(14f,r.width*.18f);
            FillRounded(new Rect(r.x+barPad,r.yMax-3,r.width-barPad*2f,3),hover?Salmon:new Color(1,.8f,.85f,.25f),1.5f);
            Text(r,label,20,enabled?Paper:new Color(Paper.r,Paper.g,Paper.b,.35f),true,TextAnchor.MiddleCenter);
            return enabled&&wipe<0&&Hit(r);
        }
        Texture2D Gallery(string key)
        {
            if(!gallery.TryGetValue(key,out var t)){t=Load(key);gallery[key]=t;}
            return t;
        }
        readonly Texture2D[] fieldIcons=new Texture2D[8];
        Texture2D FieldIcon(int index)
        {
            if(fieldIcons[index])return fieldIcons[index];
            var atlas=Gallery("EclipseWorldIcons");
            if(!atlas)return null;
            var texture=new Texture2D(256,256,TextureFormat.RGBA32,false);
            texture.SetPixels(atlas.GetPixels(index%4*256,(1-index/4)*256,256,256));
            texture.Apply();
            texture.filterMode=FilterMode.Bilinear;
            owned.Add(texture);
            return fieldIcons[index]=texture;
        }
        void FieldNotes()
        {
            for(int i=0;i<4;i++)
            {
                int index=galleryPage*4+i;
                var icon=(WorldIcon)index;
                bool known=EclipseFieldNotes.Known(icon);
                var card=new Rect(235+(i%2)*405,235+(i/2)*165,395,150);
                FillRounded(card,new Color(.07f,.09f,.16f,.9f),12f);
                FillRounded(new Rect(card.x+14,card.y,card.width-28,2),new Color(1,.8f,.85f,.35f),1f);
                if(!known)
                {
                    Text(card,"UNDISCOVERED",18,new Color(.65f,.66f,.74f),true,TextAnchor.MiddleCenter);
                    continue;
                }
                Image(new Rect(card.x+10,card.y+24,82,98),FieldIcon(index),ScaleMode.ScaleToFit);
                Text(new Rect(card.x+100,card.y+15,285,30),EclipseFieldNotes.Title(icon),19,Salmon);
                string[] description=EclipseFieldNotes.Description(icon);
                for(int line=0;line<description.Length;line++)
                    Text(new Rect(card.x+100,card.y+54+line*25,285,24),description[line],14,Paper,false);
            }
            Text(new Rect(0,582,1280,42),(galleryPage+1)+" / 2",20,Paper,true,TextAnchor.MiddleCenter);
            if(QuietButton(new Rect(520,582,60,42),"<",galleryPage>0))galleryPage--;
            if(QuietButton(new Rect(700,582,60,42),">",galleryPage<1))galleryPage++;
        }
        void ConfirmHero()
        {
            if(wipe>=0)return;
            if(switchingHero){room.SetHero(chosenHero);room.SaveProgress();BeginGame(false,true);}
            else BeginGame(false);
        }
        void Characters()
        {
            var slideRect=new Rect(Mathf.Lerp(245f,655f,heroSelectSlide),207,380,322);
            var slideColor=Color.Lerp(Salmon,new Color(1f,.82f,.3f),heroSelectSlide);
            FillRounded(new Rect(slideRect.x-4,slideRect.y-4,slideRect.width+8,slideRect.height+8),slideColor,14f);
            for(int i=0;i<2;i++)
            {
                var hero=(EclipseHero)i;
                var rect=new Rect(245+i*410,207,380,322);
                bool selected=chosenHero==hero;
                if(!selected)FillRounded(new Rect(rect.x-2,rect.y-2,rect.width+4,rect.height+4),Paper*.32f,13f);
                FillRounded(rect,Navy,11f);
                Image(new Rect(rect.x+4,rect.y+4,rect.width-8,224),i==0?(noaSelectionPoster?noaSelectionPoster:Gallery("MenuPoster")):(lilySelectionPoster?lilySelectionPoster:Gallery("LilyArtwork")),ScaleMode.ScaleAndCrop);
                Text(new Rect(rect.x+12,rect.y+231,rect.width-24,34),hero.ToString().ToUpperInvariant(),26,Paper,true,TextAnchor.MiddleCenter);
                Text(new Rect(rect.x+12,rect.y+266,rect.width-24,25),i==0?"CRIMSON ECLIPSE / Burst damage":"SOLAR BLOOM / Damage + ward",16,i==0?Salmon:new Color(1f,.82f,.3f),true,TextAnchor.MiddleCenter);
                Text(new Rect(rect.x+12,rect.y+291,rect.width-24,25),"30% energy / "+(i==0?"12s":"15s")+" cooldown",14,Paper,false,TextAnchor.MiddleCenter);
                if(wipe<0&&Hit(rect))chosenHero=hero;
            }
            if(QuietButton(new Rect(430,555,420,48),(switchingHero?"SWITCH TO ":"BEGIN AS ")+chosenHero.ToString().ToUpperInvariant()))ConfirmHero();
        }
        static readonly string[] ArtKeys={
                "MenuPoster","CrimsonForestArtwork","CrimsonForestSky","CrimsonShrine",
                "EclipseRoomPaintings","EclipseRuinsDecor","CrimsonForestHD","RuinedShrineHD","DrownedAqueductHD","SilentArchiveHD","ForsakenVillageHD","MirrorCavernsHD","EclipseCitadelHD",
                "NoaAnimation","NoaAttacks","NoaSwordCombo","NoaAxeCombo",
                "NoaBowCombo","NoaStarCombo","NoaScytheCombo","CombatSprites",
                "CrowFlight","OpenedChest","BlackChestReward",
                "EclipseEquipmentIcons","EclipseWorldIcons","LilyArtwork","LilyAnimation","LilyCombat","LilyExtra","LilyGrace","LilySwordCombo","LilyStarCombo","LilyAxeCombo","LilyBowCombo","LilyScytheCombo","NoaSignature"
        };
        int gallerySlot;
        void Memories()
        {
            if(expanded!=null)
            {
                Fill(new Rect(0,0,1280,720),new Color(0,0,0,.86f));
                Image(new Rect(100,75,1080,585),Gallery(expanded),ScaleMode.ScaleToFit);
                if(QuietButton(new Rect(1060,25,180,38),"CLOSE / ESC")||Hit(new Rect(0,0,1280,720)))expanded=null;
                return;
            }
            int archive=ChoicePair(new Rect(385,133,510,42),"Illustrations","Field notes",archiveSelection);
            if(archive>=0&&archive!=tab){tab=archive;galleryPage=0;}
            if(tab==1){FieldNotes();return;}
            int pages=Mathf.Max(1,Mathf.CeilToInt(ArtKeys.Length/6f));
            galleryPage=Mathf.Clamp(galleryPage,0,pages-1);
            if(controllerFocus)FillRounded(new Rect(galleryCursorPos.x-4,galleryCursorPos.y-4,328,188),Paper,12f);
            for(int i=0;i<6;i++)
            {
                int index=galleryPage*6+i;var r=new Rect(108+(i%3)*372,210+(i/3)*230,320,180);
                bool hover=index<ArtKeys.Length&&wipe<0&&(controllerFocus?gallerySlot==i:r.Contains(Event.current.mousePosition));
                if(!controllerFocus||gallerySlot!=i)FillRounded(new Rect(r.x-2,r.y-2,r.width+4,r.height+4),hover?Paper:new Color(1,1,1,.34f),11f);
                FillRounded(r,Navy,9f);
                if(index<ArtKeys.Length)
                {
                    Image(r,Gallery(ArtKeys[index]),ScaleMode.ScaleToFit);
                    if(!hover)Fill(r,new Color(0,0,0,.58f));
                    if(wipe<0&&Hit(r))expanded=ArtKeys[index];
                }
                else Text(r,"UNRECOVERED",15,Salmon,true,TextAnchor.MiddleCenter);
            }
            Text(new Rect(0,660,1280,42),(galleryPage+1)+" / "+pages,20,Paper,true,TextAnchor.MiddleCenter);
            var prev=new Rect(520,660,60,42);var forward=new Rect(700,660,60,42);
            if(QuietButton(prev,"<",galleryPage>0))galleryPage--;
            if(QuietButton(forward,">",galleryPage<pages-1))galleryPage++;
        }
        void Backers()
        {
            Text(new Rect(0,245,1280,60),"A world in the making.",32,Paper,true,TextAnchor.MiddleCenter);
            Text(new Rect(0,330,1280,48),"Project Eclipse  /  Independent development",22,Salmon,true,TextAnchor.MiddleCenter);
            Text(new Rect(0,390,1280,48),"No supporters listed yet.",18,Paper,false,TextAnchor.MiddleCenter);
        }
        void OnDestroy()
        {
            Cursor.visible=true;Time.timeScale=1f;
            foreach(var t in owned)if(t)Destroy(t);
            if(uiFont)Destroy(uiFont);
        }
    }
}
