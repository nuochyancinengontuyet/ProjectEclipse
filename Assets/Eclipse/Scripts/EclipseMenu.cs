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
        Texture2D homePoster, lilyHomePoster, lilyGreyPoster, lilySelectionPoster;
        Texture2D poster, greyPoster, softPoster, strip, cursor;
        readonly List<Texture2D> owned=new List<Texture2D>();
        readonly Dictionary<string,Texture2D> gallery=new Dictionary<string,Texture2D>();
        float intro, pageAge, wipe=-1, volume;
        float displaySelection, archiveSelection;
        bool starting, continuing, pausedGame, fullscreen;
        bool started;
        int tab, galleryPage;
        int menuIndex,controlsIndex,settingsIndex;
        EclipseHero chosenHero;
        bool switchingHero;
        int captureIndex=-1,captureFrame;
        float bindingNoticeTime;
        string bindingNotice="";
        const int ControlRows=13;
        bool capturePad,controllerFocus;
        static readonly EclipseAction[] Actions=(EclipseAction[])System.Enum.GetValues(typeof(EclipseAction));
        string expanded;
        Font uiFont;
        float uiScale=1, uiX, uiY;
        string hoveredKey="";
        float hoverStart;
        static readonly Color SignalRed=new Color32(255,47,88,255), SignalGreen=new Color32(75,255,161,255);
        public bool Visible {get;private set;}
        public void Setup(PrototypeRoom owner)
        {
            room=owner;
            poster=Load("MenuPoster");
            if(poster)
            {
                homePoster=poster;
                // Compose the graphic mask in memory; the original poster asset is unchanged.
                poster=BuildMenuPosterMask(poster);
                softPoster=BuildGlassTexture(poster);
            }
            var lilyArtwork=Load("LilyArtwork");
            if(lilyArtwork)
            {
                // Preserve Lily's face and the eclipse: crop at the top rather than the center.
                int cropWidth=Mathf.RoundToInt(lilyArtwork.width*.60f);
                int height=Mathf.Min(lilyArtwork.height,Mathf.RoundToInt(cropWidth*720f/620f));
                int x=Mathf.Clamp(Mathf.RoundToInt(lilyArtwork.width*.28f),0,lilyArtwork.width-cropWidth);
                int y=Mathf.Clamp(lilyArtwork.height-height-Mathf.RoundToInt(lilyArtwork.height*.012f),0,lilyArtwork.height-height);
                lilyHomePoster=new Texture2D(cropWidth,height,TextureFormat.RGBA32,false);
                lilyHomePoster.SetPixels(lilyArtwork.GetPixels(x,y,cropWidth,height));
                lilyHomePoster.Apply();lilyHomePoster.filterMode=FilterMode.Bilinear;lilyHomePoster.wrapMode=TextureWrapMode.Clamp;
                owned.Add(lilyHomePoster);lilyGreyPoster=CopyTint(lilyHomePoster);
                gallery["LilyArtwork"]=lilyArtwork;
                // Character cards use the same 380 x 230 composition, with a portrait crop
                // anchored at the top so Lily's face is not lost in a landscape frame.
                int cardHeight=Mathf.Min(lilyArtwork.height,Mathf.RoundToInt(lilyArtwork.width*230f/380f));
                lilySelectionPoster=new Texture2D(lilyArtwork.width,cardHeight,TextureFormat.RGBA32,false);
                lilySelectionPoster.SetPixels(lilyArtwork.GetPixels(0,lilyArtwork.height-cardHeight,lilyArtwork.width,cardHeight));
                lilySelectionPoster.Apply();lilySelectionPoster.filterMode=FilterMode.Bilinear;lilySelectionPoster.wrapMode=TextureWrapMode.Clamp;
                owned.Add(lilySelectionPoster);
            }
            if(homePoster)greyPoster=CopyTint(homePoster);
            strip=new Texture2D(128,1,TextureFormat.RGBA32,false);
            for(int x=0;x<128;x++)strip.SetPixel(x,0,new Color(1,1,1,.89f*Mathf.SmoothStep(1,0,x/127f)));
            strip.Apply();strip.filterMode=FilterMode.Bilinear;owned.Add(strip);
            cursor=new Texture2D(24,24,TextureFormat.RGBA32,false);
            for(int y=0;y<24;y++)for(int x=0;x<24;x++)
            {
                int fromTop=23-y;
                bool fill=fromTop<20&&x<=fromTop*.60f&&x<12;
                bool tail=fromTop>11&&fromTop<22&&x>=4&&x<=7;
                cursor.SetPixel(x,y,fill||tail?Salmon:Color.clear);
            }
            cursor.Apply();owned.Add(cursor);
            string[] installed=Font.GetOSInstalledFontNames();
            foreach(var family in new[]{"Segoe UI","Arial","Noto Sans","DejaVu Sans"})
            {
                if(System.Array.IndexOf(installed,family)<0)continue;
                uiFont=Font.CreateDynamicFontFromOSFont(family,24);break;
            }
            volume=PlayerPrefs.GetFloat("Eclipse.Volume",.8f);AudioListener.volume=volume;
            fullscreen=Screen.fullScreen;
            displaySelection=fullscreen?1f:0f;archiveSelection=tab==1?1f:0f;
            Open(false);
        }
        Texture2D Load(string name)
        {
            var bytes=Resources.Load<TextAsset>("Eclipse/"+name);if(!bytes)return null;
            var t=new Texture2D(2,2,TextureFormat.RGBA32,false);
            if(!ImageConversion.LoadImage(t,bytes.bytes,false)){Destroy(t);return null;}
            t.filterMode=FilterMode.Bilinear;t.wrapMode=TextureWrapMode.Clamp;owned.Add(t);return t;
        }
        // Borrow the paper grain from the dark area beside the lantern.
        Texture2D BuildMenuPosterMask(Texture2D source)
        {
            int w=source.width,h=source.height;
            float aspect=(float)w/h;
            float u=Mathf.Min(1f,(1280f/720f)/aspect);
            float v=Mathf.Min(1f,aspect/(1280f/720f));
            var paper=source.GetPixels32();
            var pixels=(Color32[])paper.Clone();
            for(int py=0;py<h;py++)
            {
                float y=(1f-((py+.5f)/h-(1f-v)*.5f)/v)*720f;
                if(y<136f||y>534f)continue;
                for(int px=0;px<w;px++)
                {
                    float x=((px+.5f)/w-(1f-u)*.5f)/u*1280f;
                    if(x<330f||x>652f)continue;
                    // Follow the diagonal from the raised wrist down to the lantern.
                    float center=Mathf.Lerp(522f,463f,Mathf.InverseLerp(245f,420f,y));
                    float dx=(x-center)/107f,dy=(y-349f)/162f;
                    float distance=Mathf.Sqrt(dx*dx+dy*dy);
                    float blend=1f-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.82f,1.14f,distance));
                    if(blend<=0f)continue;
                    int sampleX=px-Mathf.RoundToInt(285f*w*u/1280f);
                    int at=py*w+px;
                    pixels[at]=Color.Lerp(paper[at],paper[py*w+Mathf.Clamp(sampleX,0,w-1)],blend);
                }
            }
            var result=new Texture2D(w,h,TextureFormat.RGBA32,false);
            result.SetPixels32(pixels);result.Apply();
            result.filterMode=FilterMode.Bilinear;result.wrapMode=TextureWrapMode.Clamp;
            owned.Add(result);return result;
        }
        // A moderate separable blur, sampled only inside the glass panels.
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
        void Glass(Rect r)
        {
            if(Event.current.type!=EventType.Repaint)return;
            if(softPoster)
            {
                // Match the same centered crop as the sharp 1280x720 background.
                float aspect=(float)poster.width/poster.height, target=1280f/720;
                float u=Mathf.Min(1,target/aspect),v=Mathf.Min(1,aspect/target);
                var uv=new Rect((1-u)*.5f+r.x/1280*u,
                    (1-v)*.5f+(1-r.yMax/720)*v,r.width/1280*u,r.height/720*v);
                EclipseCanvasUi.Menu.Image(NativeRect(r),softPoster,Color.white,ScaleMode.StretchToFill,uv);
            }
            Fill(r,new Color(.055f,.045f,.10f,.60f));
            Fill(new Rect(r.x,r.y,r.width,1),new Color(1,.8f,.83f,.58f));
            Fill(new Rect(r.x,r.yMax-1,r.width,1),new Color(1,.55f,.65f,.29f));
            Fill(new Rect(r.x,r.y,1,r.height),new Color(1,.7f,.8f,.34f));
            Fill(new Rect(r.xMax-1,r.y,1,r.height),new Color(1,.7f,.8f,.34f));
            Fill(new Rect(r.x,r.y,28,2),Salmon);
            Fill(new Rect(r.xMax-28,r.yMax-2,28,2),Salmon);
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
        void Open(bool pause)
        {
            pausedGame=pause;Visible=true;page=Page.Home;menuIndex=0;captureIndex=-1;pageAge=0;intro=pause?2f:0;
            room.SetMenuPaused(true);Cursor.visible=false;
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
            displaySelection=Mathf.MoveTowards(displaySelection,fullscreen?1f:0f,dt/.22f);
            archiveSelection=Mathf.MoveTowards(archiveSelection,tab==1?1f:0f,dt/.22f);
            if(captureIndex>=0)
            {
                if(k!=null&&k.escapeKey.wasPressedThisFrame&&(capturePad||Actions[captureIndex]!=EclipseAction.Pause))captureIndex=-1;
                else if(Time.frameCount>captureFrame&&EclipseInput.Capture(Actions[captureIndex],capturePad)){bindingNotice="Binding saved / conflicts automatically swapped";bindingNoticeTime=3f;captureIndex=-1;}
                return;
            }
            if(page==Page.Controls&&k!=null&&wipe<0)
            {
                if(k.tabKey.wasPressedThisFrame){controlsIndex=(controlsIndex+((k.leftShiftKey.isPressed||k.rightShiftKey.isPressed)?-1:1)+Actions.Length)%Actions.Length;controllerFocus=true;}
                if(k.enterKey.wasPressedThisFrame){BeginCapture(controlsIndex,false);return;}
            }
            var pad=Gamepad.current;
            if(pad!=null&&wipe<0&&intro>.65f)
            {
                int vertical=(pad.dpad.down.wasPressedThisFrame?1:0)-(pad.dpad.up.wasPressedThisFrame?1:0);
                int horizontal=(pad.dpad.right.wasPressedThisFrame?1:0)-(pad.dpad.left.wasPressedThisFrame?1:0);
                if(vertical!=0||horizontal!=0||pad.buttonSouth.wasPressedThisFrame)controllerFocus=true;
                if(page==Page.Home)
                {
                    int homeCount=pausedGame?7:6;
                    menuIndex=(menuIndex+vertical+homeCount)%homeCount;
                    if(vertical!=0&&menuIndex==1&&PlayerPrefs.GetInt("Eclipse.Save",0)!=1)menuIndex+=vertical;
                    if(pad.buttonSouth.wasPressedThisFrame)ActivateHome(menuIndex);
                }
                else if(page==Page.Characters)
                {
                    if(horizontal!=0)chosenHero=horizontal>0?EclipseHero.Lily:EclipseHero.Noa;
                    if(pad.buttonSouth.wasPressedThisFrame)ConfirmHero();
                }
                else if(page==Page.Settings)
                {
                    settingsIndex=(settingsIndex+vertical+3)%3;
                    if(settingsIndex==0&&horizontal!=0){fullscreen=horizontal>0;Screen.fullScreenMode=fullscreen?FullScreenMode.FullScreenWindow:FullScreenMode.Windowed;}
                    if(settingsIndex==1&&horizontal!=0){volume=Mathf.Clamp01(volume+horizontal*.05f);AudioListener.volume=volume;PlayerPrefs.SetFloat("Eclipse.Volume",volume);PlayerPrefs.Save();}
                    if(settingsIndex==2&&pad.buttonSouth.wasPressedThisFrame)Go(Page.Controls);
                }
                else if(page==Page.Controls)
                {
                    controlsIndex=(controlsIndex+vertical+horizontal*ControlRows+Actions.Length)%Actions.Length;
                    if(pad.buttonSouth.wasPressedThisFrame){BeginCapture(controlsIndex,true);return;}
                    if(pad.buttonNorth.wasPressedThisFrame){EclipseInput.Reset();bindingNotice="Default bindings restored";bindingNoticeTime=3f;}
                }
                if(pad.buttonEast.wasPressedThisFrame){if(page==Page.Controls)Go(Page.Settings);else if(page!=Page.Home)Go(Page.Home);else if(pausedGame)BeginGame(false,true);}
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
                    else room.SetMenuPaused(false);
                    started=true; room.SetMenuPaused(true);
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
        void Go(Page p){if(wipe>=0)return;next=p;starting=false;wipe=0;}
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
                // Keep Noa in the original right-hand composition; Lily replaces only the left banner.
                Image(canvas,intro<.65f?greyPoster:homePoster);
                Rect banner=new Rect(0,0,620,720);
                if(lilyHomePoster)
                {
                    Image(banner,intro<.65f?lilyGreyPoster:lilyHomePoster);
                    // A translucent navy wash maintains readable menu text without hiding Lily.
                    Fill(banner,new Color(.05f,.065f,.12f,.30f));
                }
                else Fill(banner,new Color32(19,23,48,255));
                for(int i=10;i>=2;i--)
                    Fill(new Rect(banner.xMax-i*.5f,0,i,720),new Color(1,1,1,.018f));
                Fill(new Rect(banner.xMax-1,0,2,720),new Color(1,.98f,.98f,.95f));
                if(intro>.65f)Home();
            }
            else
            {
                Image(canvas,poster);
                Glass(page==Page.Controls?new Rect(160,170,960,515):page==Page.Memories?new Rect(205,170,870,465):new Rect(205,190,870,435));
                Glass(new Rect(205,22,870,145));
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
            Image(new Rect(m.x,m.y,24,24),cursor,ScaleMode.StretchToFill);
            GUI.matrix=old;
            if(Event.current.type==EventType.Repaint)EclipseCanvasUi.Menu.End();
        }
        void Home()
        {
            float t=Time.unscaledTime;
            var logo=new Rect(80,100,390,68);
            float jitter=intro<1.0f||Mathf.Repeat(t,4.2f)<.08f?Mathf.Sin(t*80)*3:0;
            Text(new Rect(logo.x-3+jitter,logo.y,logo.width,logo.height),"ECLIPSE",62,Blue);
            Text(new Rect(logo.x+3-jitter,logo.y,logo.width,logo.height),"ECLIPSE",62,Salmon);
            Text(logo,"ECLIPSE",62,Paper);
            Text(new Rect(80,164,400,28),"THE  /  CRIMSON  /  AFTERIMAGE",12,Salmon);
            string[] labels=pausedGame?new[]{"Resume","Continue","Settings","Fleeting Memories","Backers","Exit","Switch heroine"}:new[]{"Begin journey","Continue","Settings","Fleeting Memories","Backers","Exit"};
            for(int i=0;i<labels.Length;i++)
            {
                var r=new Rect(72,247+i*(pausedGame?49:54),405,pausedGame?43:46);
                bool enabled=i!=1||PlayerPrefs.GetInt("Eclipse.Save",0)==1;
                if(MenuButton(r,labels[i],enabled))ActivateHome(i);
                if(controllerFocus&&menuIndex==i)Fill(new Rect(r.x-9,r.y,4,r.height),Salmon);
            }
            Text(new Rect(74,642,460,30),"PROJECT ECLIPSE   /   DEVELOPMENT BUILD",12,Paper,false);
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
        bool MenuButton(Rect r,string label,bool enabled=true)
        {
            bool hover=enabled&&wipe<0&&r.Contains(Event.current.mousePosition);
            if(hover&&hoveredKey!=label){hoveredKey=label;hoverStart=Time.unscaledTime;}
            else if(!hover&&hoveredKey==label)hoveredKey="";
            float t=Time.unscaledTime;
            if(hover)
            {
                // Soft colored bloom outside the strip, strongest at entry.
                for(int i=8;i>=1;i--)
                {
                    float a=.022f*(9-i);
                    Fill(new Rect(r.x-i,r.y-i,r.width*.8f+i*2,r.height+i*2),new Color(SignalRed.r,SignalRed.g,SignalRed.b,a));
                    Fill(new Rect(r.x+r.width*.52f-i,r.y-i,r.width*.32f+i*2,r.height+i*2),new Color(SignalGreen.r,SignalGreen.g,SignalGreen.b,a*.48f));
                }
            }
            Image(r,strip,ScaleMode.StretchToFill);
            Fill(new Rect(r.x,r.y+r.height-1,r.width*.89f,1),new Color(Paper.r,Paper.g,Paper.b,.38f));
            for(int i=0;i<3;i++)Fill(new Rect(r.x+8+i*11,r.y+5+i*11,r.width*.75f-i*18,1),new Color(Blue.r,Blue.g,Blue.b,.11f));
            Rect textRect=new Rect(r.x+20,r.y,r.width-20,r.height);
            if(!hover)Text(textRect,label,27,enabled?Navy:new Color(.43f,.44f,.5f));
            else
            {
                float age=t-hoverStart;
                float burst=age<.23f?1:Mathf.Repeat(t,1.7f)<.09f ? .65f : .20f;
                float dx=(1.0f+burst*3)*Mathf.Sin(t*83);
                // Color-channel separation is beneath a stable, crisp primary label.
                Text(new Rect(textRect.x-2-dx,textRect.y-1,textRect.width,textRect.height),label,23,new Color(SignalGreen.r,SignalGreen.g,SignalGreen.b,.84f));
                Text(new Rect(textRect.x+2+dx,textRect.y+1,textRect.width,textRect.height),label,23,new Color(SignalRed.r,SignalRed.g,SignalRed.b,.86f));
                Text(textRect,label,23,Navy);
                Fill(new Rect(r.x,r.y,3,r.height),SignalRed);
                Fill(new Rect(r.x+4,r.y+r.height-2,r.width*.69f,2),SignalGreen);
                float scan=Mathf.Repeat(age*1.45f,1);
                Fill(new Rect(r.x+scan*r.width*.72f,r.y,2,r.height),new Color(SignalGreen.r,SignalGreen.g,SignalGreen.b,.72f));
                for(int i=0;i<6;i++)
                {
                    float x=r.x+20+Mathf.Repeat(i*.173f+t*(.17f+i*.015f),1)*r.width*.88f;
                    float y=r.y+4+Mathf.Repeat(i*.31f+t*.53f,1)*(r.height-8);
                    float w=i%3==0?18:5;
                    Color color=i%3==0?SignalRed:i%3==1?SignalGreen:Paper;
                    Fill(new Rect(x,y,w,2+(i%2)*3),new Color(color.r,color.g,color.b,.42f+burst*.35f));
                }
                for(int i=0;i<4;i++)
                {
                    float x=r.x+r.width-45+i*10+Mathf.Sin(t*4+i)*5;
                    float y=r.y+9+Mathf.Cos(t*3+i)*12;
                    Fill(new Rect(x,y,i==0?9:5,i==0?9:5),i%2==0?SignalRed:SignalGreen);
                }
            }
            return enabled&&wipe<0&&Hit(r);
        }
        void SubHeader()
        {
            string title=page==Page.Settings?"Settings":page==Page.Controls?"Controls":page==Page.Memories?"Fleeting Memories":page==Page.Characters?"Choose your heroine":"Backers";
            Text(new Rect(0,54,1280,64),title.ToUpperInvariant(),46,Paper,true,TextAnchor.MiddleCenter);
            Text(new Rect(0,25,1280,34),"[ ECLIPSE ARCHIVE ]",15,Salmon,true,TextAnchor.MiddleCenter);
            float width=760*Mathf.SmoothStep(0,1,Mathf.Clamp01(pageAge/.4f));
            Fill(new Rect(640-width*.5f,125,width,2),Salmon);
            string a=page==Page.Controls?"Choose your own rhythm.":page==Page.Settings?(Mathf.Repeat(pageAge,8)<4?"Make the world your own.":"Everything has its own rhythm."):page==Page.Memories?"Fragments from the crimson world.":page==Page.Characters?"Two souls beneath one eclipse.":"The people behind the moon.";
            int n=Mathf.Min(a.Length,Mathf.FloorToInt((page==Page.Settings?Mathf.Repeat(pageAge,4):pageAge)*28));
            Text(new Rect(0,131,1280,34),a.Substring(0,n),20,Paper,false,TextAnchor.MiddleCenter);
            var r=new Rect(1090,32,145,42);
            if(expanded==null&&QuietButton(r,"RETURN /")){captureIndex=-1;Go(page==Page.Controls?Page.Settings:Page.Home);}
        }
        void Settings()
        {
            float y=215;
            Text(new Rect(220,y,350,42),"DISPLAY MODE",25,Paper);
            int mode=ChoicePair(new Rect(570,y,447,42),"Windowed","Fullscreen",displaySelection);
            if(mode==0&&fullscreen){Screen.fullScreenMode=FullScreenMode.Windowed;fullscreen=false;}
            if(mode==1&&!fullscreen){Screen.fullScreenMode=FullScreenMode.FullScreenWindow;fullscreen=true;}
            y+=85;Fill(new Rect(220,y-15,800,1),new Color(1,1,1,.25f));
            Text(new Rect(220,y,350,42),"MASTER VOLUME",25,Paper);
            var track=new Rect(580,y+18,370,8);
            bool volumeHover=wipe<0&&new Rect(track.x-10,track.y-15,track.width+20,38).Contains(Event.current.mousePosition);
            Fill(track,new Color(.75f,.70f,.78f,.38f));
            Fill(new Rect(track.x,track.y,track.width*volume,track.height),Salmon);
            float knob=track.x+track.width*volume;
            Fill(new Rect(knob-7,track.y-6,14,20),volumeHover?Salmon:Paper);
            Text(new Rect(971,y,100,42),Mathf.RoundToInt(volume*100)+"%",18,Paper);
            var e=Event.current;
            if(wipe<0&&new Rect(track.x-10,track.y-15,track.width+20,38).Contains(e.mousePosition)&&(e.type==EventType.MouseDown||e.type==EventType.MouseDrag)&&e.button==0)
            {volume=Mathf.Clamp01((e.mousePosition.x-track.x)/track.width);AudioListener.volume=volume;PlayerPrefs.SetFloat("Eclipse.Volume",volume);PlayerPrefs.Save();e.Use();}
            y+=85;Fill(new Rect(220,y-15,800,1),new Color(1,1,1,.25f));
            Text(new Rect(220,y,800,42),"CONTROLS",25,Paper);
            if(QuietButton(new Rect(220,y+48,800,57),"CUSTOMIZE CONTROLS / KEY BINDINGS")){controlsIndex=0;Go(Page.Controls);}
            Text(new Rect(220,y+110,800,38),"Gamepad: D-Pad to navigate / A confirm / B back",18,Paper,false);
            if(controllerFocus)Fill(new Rect(207,215+settingsIndex*85,4,44),Salmon);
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
                float x=180+(i/ControlRows)*475,y=198+(i%ControlRows)*29;
                var a=Actions[i];
                Text(new Rect(x,y,143,27),EclipseInput.ActionLabel(a),14,Paper);
                if(QuietButton(new Rect(x+145,y,126,27),captureIndex==i&&!capturePad?"PRESS KEY":EclipseInput.KeyLabel(a)))BeginCapture(i,false);
                if(QuietButton(new Rect(x+276,y,181,27),captureIndex==i&&capturePad?"PRESS BUTTON":EclipseInput.PadLabel(a)))BeginCapture(i,true);
                if(controllerFocus&&controlsIndex==i)Fill(new Rect(x-7,y,4,27),Salmon);
            }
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
            Fill(r,new Color(.8f,.65f,.85f,.07f));
            Fill(new Rect(r.x,r.yMax-1,r.width,1),new Color(1,.8f,.85f,.28f));
            Fill(new Rect(r.x+half,r.y+8,1,r.height-16),new Color(1,.8f,.85f,.19f));
            var active=new Rect(r.x+half*slide+3,r.y+3,half-6,r.height-6);
            Fill(active,new Color(Salmon.r,Salmon.g,Salmon.b,.17f));
            Fill(new Rect(active.x,r.yMax-3,active.width,3),Salmon);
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
            Fill(r,new Color(.8f,.65f,.85f,hover?.14f:.06f));
            Fill(new Rect(r.x,r.yMax-2,r.width,2),hover?Salmon:new Color(1,.8f,.85f,.25f));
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
                Fill(card,new Color(.07f,.09f,.16f,.9f));
                Fill(new Rect(card.x,card.y,card.width,1),new Color(1,.8f,.85f,.35f));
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
            for(int i=0;i<2;i++)
            {
                var hero=(EclipseHero)i;
                var rect=new Rect(245+i*410,207,380,322);
                bool selected=chosenHero==hero;
                Fill(new Rect(rect.x-2,rect.y-2,rect.width+4,rect.height+4),selected?Salmon:Paper*.38f);
                Fill(rect,Navy);
                Image(new Rect(rect.x,rect.y,rect.width,230),i==0?Gallery("MenuPoster"):lilySelectionPoster?lilySelectionPoster:Gallery("LilyArtwork"),ScaleMode.ScaleAndCrop);
                Text(new Rect(rect.x+12,rect.y+231,rect.width-24,34),hero.ToString().ToUpperInvariant(),26,Paper,true,TextAnchor.MiddleCenter);
                Text(new Rect(rect.x+12,rect.y+266,rect.width-24,25),i==0?"CRIMSON ECLIPSE / Burst damage":"SOLAR BLOOM / Damage + ward",16,i==0?Salmon:new Color(1f,.82f,.3f),true,TextAnchor.MiddleCenter);
                Text(new Rect(rect.x+12,rect.y+291,rect.width-24,25),"30% energy / "+(i==0?"12s":"15s")+" cooldown",14,Paper,false,TextAnchor.MiddleCenter);
                if(wipe<0&&Hit(rect))chosenHero=hero;
            }
            if(QuietButton(new Rect(430,555,420,48),(switchingHero?"SWITCH TO ":"BEGIN AS ")+chosenHero.ToString().ToUpperInvariant()))ConfirmHero();
        }
        void Memories()
        {
            if(expanded!=null)
            {
                Fill(new Rect(0,0,1280,720),new Color(0,0,0,.86f));
                Image(new Rect(100,75,1080,585),Gallery(expanded),ScaleMode.ScaleToFit);
                if(QuietButton(new Rect(1060,25,180,38),"CLOSE / ESC")||Hit(new Rect(0,0,1280,720)))expanded=null;
                return;
            }
            int archive=ChoicePair(new Rect(385,179,510,38),"Illustrations","Field notes",archiveSelection);
            if(archive>=0&&archive!=tab){tab=archive;galleryPage=0;}
            if(tab==1){FieldNotes();return;}
            string[] keys={
                "MenuPoster","CrimsonForestArtwork","CrimsonForestSky","CrimsonShrine",
                "EclipseRoomPaintings","EclipseRuinsDecor","CrimsonForestHD","RuinedShrineHD","DrownedAqueductHD","SilentArchiveHD","ForsakenVillageHD","MirrorCavernsHD","EclipseCitadelHD",
                "NoaAnimation","NoaAttacks","NoaSwordCombo","NoaAxeCombo",
                "NoaBowCombo","NoaStarCombo","NoaScytheCombo","CombatSprites",
                "CrowFlight","OpenedChest","BlackChestReward",
                "EclipseEquipmentIcons","EclipseWorldIcons","LilyArtwork","LilyAnimation","LilyCombat","LilyExtra","LilyGrace","LilySwordCombo","LilyStarCombo","LilyAxeCombo","LilyBowCombo","LilyScytheCombo","NoaSignature"
            };
            int pages=Mathf.Max(1,Mathf.CeilToInt(keys.Length/6f));
            galleryPage=Mathf.Clamp(galleryPage,0,pages-1);
            for(int i=0;i<6;i++)
            {
                int index=galleryPage*6+i;var r=new Rect(235+(i%3)*275,235+(i/3)*161,260,145);
                bool hover=index<keys.Length&&wipe<0&&r.Contains(Event.current.mousePosition);
                Fill(new Rect(r.x-2,r.y-2,r.width+4,r.height+4),hover?Salmon:new Color(1,1,1,.34f));Fill(r,Navy);
                if(index<keys.Length)
                {
                    Image(r,Gallery(keys[index]),ScaleMode.ScaleToFit);
                    if(hover)Fill(new Rect(r.x,r.yMax-3,r.width,3),Salmon);
                    if(wipe<0&&Hit(r))expanded=keys[index];
                }
                else Text(r,"UNRECOVERED",15,Salmon,true,TextAnchor.MiddleCenter);
            }
            Text(new Rect(0,582,1280,42),(galleryPage+1)+" / "+pages,20,Paper,true,TextAnchor.MiddleCenter);
            var prev=new Rect(520,582,60,42);var forward=new Rect(700,582,60,42);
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
