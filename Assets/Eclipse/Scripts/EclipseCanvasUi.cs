using UnityEngine;
using UnityEngine.UI;
using System.Collections.Generic;

namespace Eclipse
{
    // Screen-space overlay at actual Game View dimensions. No bitmap text or scaled IMGUI text.
    public sealed class EclipseCanvasUi : MonoBehaviour
    {
        sealed class Slot
        {
            public GameObject go;
            public RawImage image;
            public GameObject imageObject,fallbackObject;
            public UnityEngine.UI.Text fallback;
            public Texture2D latin;
            public string latinValue;
            public bool latinBold;
        }
        static EclipseCanvasUi menu,hud;
        static Font font;
        static bool fontReady;
        static Color32[] latinPixels;
        struct CachedLatin { public Texture2D tex; public int frame; }
        static readonly Dictionary<string, CachedLatin> latinCache = new Dictionary<string, CachedLatin>();
        static readonly List<string> evictKeys = new List<string>();
        static readonly int[][] advances={new int[] {15,19,22,40,31,46,37,13,19,19,24,40,15,17,15,16,31,31,31,31,31,31,31,31,31,31,16,16,40,40,40,25,48,33,33,34,37,30,28,37,36,14,14,31,27,41,36,38,29,38,33,30,29,35,33,47,33,29,33,19,16,19,40,24,24,29,30,26,30,30,17,30,30,13,13,28,13,47,30,29,30,30,20,25,19,30,28,39,28,28,25,31,16,31,40},
            new int[] {17,22,25,40,33,48,42,15,22,22,25,40,18,20,18,18,33,33,33,33,33,33,33,33,33,33,19,19,40,40,40,28,48,37,37,35,40,33,33,39,40,18,18,37,31,48,40,41,35,41,37,35,33,39,37,53,37,35,35,22,18,22,40,24,24,32,34,28,34,33,21,34,34,16,16,32,16,50,34,33,34,34,24,29,23,34,31,44,31,31,28,34,18,34,40}};
        readonly List<Slot> slots=new List<Slot>();
        Canvas canvas;
        int used;
        public static EclipseCanvasUi Menu=>Get(ref menu,"Eclipse Menu Canvas",100);
        public static EclipseCanvasUi Hud=>Get(ref hud,"Eclipse HUD Canvas",90);
        static EclipseCanvasUi Get(ref EclipseCanvasUi instance,string name,int sort)
        {
            if(instance)return instance;
            var go=new GameObject(name,typeof(RectTransform),typeof(Canvas));
            instance=go.AddComponent<EclipseCanvasUi>();
            instance.canvas=go.GetComponent<Canvas>();
            instance.canvas.renderMode=RenderMode.ScreenSpaceOverlay;
            instance.canvas.sortingOrder=sort;
            instance.canvas.pixelPerfect=true;
            instance.canvas.additionalShaderChannels=AdditionalCanvasShaderChannels.TexCoord1;
            return instance;
        }
        static void PrepareFont()
        {
            if(fontReady)return;fontReady=true;
            var names=Font.GetOSInstalledFontNames();
            foreach(var family in new[]{"Segoe UI","Arial","DejaVu Sans"})
            {
                if(System.Array.IndexOf(names,family)<0)continue;
                font=Font.CreateDynamicFontFromOSFont(family,32);break;
            }
            if(!font)font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        }
        public void Begin(){used=0;if(!canvas.enabled)canvas.enabled=true;}
        public void End(){for(int i=used;i<slots.Count;i++)if(slots[i].go.activeSelf)slots[i].go.SetActive(false);}
        public void Hide(){if(canvas&&canvas.enabled)canvas.enabled=false;}
        Slot Next(Rect r)
        {
            Slot slot;
            int index=used;
            if(used<slots.Count)slot=slots[used];
            else
            {
                var go=new GameObject("Draw command "+used,typeof(RectTransform));
                go.transform.SetParent(transform,false);
                var nrt=(RectTransform)go.transform;
                nrt.anchorMin=nrt.anchorMax=new Vector2(0,1);nrt.pivot=new Vector2(0,1);
                slot=new Slot{go=go};slots.Add(slot);
            }
            used++;
            if(!slot.go.activeSelf)slot.go.SetActive(true);
            var rt=(RectTransform)slot.go.transform;
            // Only mutate RectTransform when geometry actually changes to avoid dirtying Canvas every frame!
            Vector2 pos=new Vector2(Mathf.Round(r.x),-Mathf.Round(r.y));
            Vector2 size=new Vector2(Mathf.Max(0,r.width),Mathf.Max(0,r.height));
            if((rt.anchoredPosition-pos).sqrMagnitude>.01f)rt.anchoredPosition=pos;
            if((rt.sizeDelta-size).sqrMagnitude>.01f)rt.sizeDelta=size;
            return slot;
        }
        static GameObject Child(Slot slot,string name)
        {
            var go=new GameObject(name,typeof(RectTransform));go.transform.SetParent(slot.go.transform,false);
            var rt=(RectTransform)go.transform;rt.anchorMin=Vector2.zero;rt.anchorMax=Vector2.one;
            rt.offsetMin=rt.offsetMax=Vector2.zero;return go;
        }
        public void Image(Rect r,Texture tex,Color color,ScaleMode mode,Rect? customUv=null)
        {
            if(!tex||r.width<=0||r.height<=0)return;
            var uv=new Rect(0,0,1,1);
            float a=(float)tex.width/tex.height,b=r.width/r.height;
            if(mode==ScaleMode.ScaleToFit)
            {
                if(a>b){float h=r.width/a;r.y+=(r.height-h)*.5f;r.height=h;}
                else {float w=r.height*a;r.x+=(r.width-w)*.5f;r.width=w;}
            }
            else if(mode==ScaleMode.ScaleAndCrop)
            {
                if(a>b){float w=b/a;uv=new Rect((1-w)*.5f,0,w,1);}
                else{float h=a/b;uv=new Rect(0,(1-h)*.5f,1,h);}
            }
            if(customUv.HasValue)uv=customUv.Value;
            var s=Next(r);
            if(s.fallback&&s.fallback.enabled)s.fallback.enabled=false;
            if(!s.image){s.imageObject=Child(s,"Image");s.image=s.imageObject.AddComponent<RawImage>();s.image.raycastTarget=false;}
            if(!s.image.enabled)s.image.enabled=true;
            if(s.image.texture!=tex)s.image.texture=tex;
            if(s.image.color!=color)s.image.color=color;
            if(s.image.uvRect!=uv)s.image.uvRect=uv;
        }
        static bool LatinReady(string text)
        {
            foreach(char c in text)if(c<32||c>126)return false;
            if(latinPixels!=null)return true;
            var asset=Resources.Load<TextAsset>("Eclipse/EclipseLatinAtlas");if(!asset)return false;
            var tex=new Texture2D(2,2,TextureFormat.RGBA32,false);
            if(!ImageConversion.LoadImage(tex,asset.bytes,false)||tex.width!=1024||tex.height!=768){Destroy(tex);return false;}
            latinPixels=tex.GetPixels32();Destroy(tex);return true;
        }
        static Texture2D RasterLatin(string value,bool bold)
        {
            int style=bold?1:0,width=12;foreach(char c in value)width+=advances[style][c-32];
            var pixels=new Color32[width*64];int pen=6;
            foreach(char c in value){int index=c-32,sx=index%16*64,sy=(11-index/16-style*6)*64;
                for(int y=0;y<64;y++)for(int x=0;x<64;x++){int dx=pen+x-5;if(dx<0||dx>=width)continue;byte alpha=latinPixels[(sy+y)*1024+sx+x].a;int at=y*width+dx;if(alpha>pixels[at].a)pixels[at]=new Color32(255,255,255,alpha);}
                pen+=advances[style][index];}
            var tex=new Texture2D(width,64,TextureFormat.RGBA32,false);tex.SetPixels32(pixels);tex.Apply();tex.filterMode=FilterMode.Bilinear;tex.wrapMode=TextureWrapMode.Clamp;return tex;
        }
        // The caller owns this texture and can sample individual glyph scanlines.
        public static Texture2D CreateLabelTexture(string label)
        {
            return LatinReady(label)?RasterLatin(label,true):null;
        }
        static Texture2D GetCachedLatin(string value,bool bold)
        {
            string key=(bold?"B:":"R:")+value;
            int now=Time.frameCount;
            if(latinCache.TryGetValue(key,out var cached)&&cached.tex)
            {
                cached.frame=now;
                latinCache[key]=cached;
                return cached.tex;
            }
            if(latinCache.Count>256)
            {
                evictKeys.Clear();
                foreach(var kv in latinCache)
                    if(now-kv.Value.frame>2)evictKeys.Add(kv.Key);
                for(int i=0;i<evictKeys.Count;i++)
                {
                    if(latinCache.TryGetValue(evictKeys[i],out var stale)&&stale.tex)Destroy(stale.tex);
                    latinCache.Remove(evictKeys[i]);
                }
            }
            var created=RasterLatin(value,bold);
            latinCache[key]=new CachedLatin{tex=created,frame=now};
            return created;
        }
        void LatinText(Rect r,string value,float size,Color color,bool bold,TextAnchor alignment)
        {
            float width=12;foreach(char c in value)width+=advances[bold?1:0][c-32];
            float scale=Mathf.Min(size/48f,r.width/width,r.height/64f);float w=width*scale,h=64*scale;
            int ax=(int)alignment%3,ay=(int)alignment/3;
            var box=new Rect(r.x+(r.width-w)*ax*.5f,r.y+(r.height-h)*ay*.5f,w,h);
            var s=Next(box);if(s.fallback&&s.fallback.enabled)s.fallback.enabled=false;
            var tex=GetCachedLatin(value,bold);
            if(!s.image){s.imageObject=Child(s,"Raster text");s.image=s.imageObject.AddComponent<RawImage>();s.image.raycastTarget=false;}
            if(!s.image.enabled)s.image.enabled=true;
            if(s.image.texture!=tex)s.image.texture=tex;
            if(s.image.color!=color)s.image.color=color;
            if(s.image.uvRect!=new Rect(0,0,1,1))s.image.uvRect=new Rect(0,0,1,1);
        }
        void OnDestroy()
        {
            foreach(var s in slots)if(s.latin)Destroy(s.latin);
            if(menu==this)menu=null;
            if(hud==this)hud=null;
            if(!menu&&!hud)
            {
                foreach(var entry in latinCache.Values)if(entry.tex)Destroy(entry.tex);
                latinCache.Clear();
            }
        }
        public void Text(Rect r,string value,float size,Color color,bool bold,TextAnchor alignment,Font alternate=null)
        {
            if(string.IsNullOrEmpty(value)||r.width<1||r.height<1)return;
            if(!alternate&&LatinReady(value)){LatinText(r,value,size,color,bold,alignment);return;}
            PrepareFont();
            var s=Next(r);
            if(s.image)s.image.enabled=false;
            // Use the same native Canvas font path that successfully displays the CJK title.
            if(!s.fallback){s.fallbackObject=Child(s,"Native text");s.fallback=s.fallbackObject.AddComponent<UnityEngine.UI.Text>();}
            var t=s.fallback;
            t.enabled=true;t.font=alternate?alternate:font;t.text=value;
            t.fontSize=Mathf.Max(1,Mathf.RoundToInt(size));t.fontStyle=bold?FontStyle.Bold:FontStyle.Normal;
            t.alignment=alignment;t.color=color;t.raycastTarget=false;t.supportRichText=false;
            t.horizontalOverflow=HorizontalWrapMode.Overflow;t.verticalOverflow=VerticalWrapMode.Overflow;
            t.resizeTextForBestFit=false;
            float preferred=t.preferredWidth;
            if(preferred>r.width && preferred>0)t.fontSize=Mathf.Max(8,Mathf.FloorToInt(t.fontSize*r.width/preferred));

        }
    }
}
