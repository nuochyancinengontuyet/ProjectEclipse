using UnityEngine;
using UnityEngine.UI;
using TMPro;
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
            public GameObject imageObject,tmpObject,fallbackObject;
            public TextMeshProUGUI tmp;
            public UnityEngine.UI.Text fallback;
        }
        static EclipseCanvasUi menu,hud;
        static Font font;
        static TMP_FontAsset sdf;
        static bool fontReady;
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
            // TMP ships with UGUI 2.x. Missing essential resources must not blank the menu.
            if(font&&(Shader.Find("TextMeshPro/Distance Field")||Shader.Find("TextMeshPro/Mobile/Distance Field")))
            {
                try{sdf=TMP_FontAsset.CreateFontAsset(font);}
                catch(System.Exception e){Debug.LogWarning("Eclipse font fallback: "+e.Message);}
            }
        }
        public void Begin(){used=0;canvas.enabled=true;}
        public void End(){for(int i=used;i<slots.Count;i++)slots[i].go.SetActive(false);}
        public void Hide(){if(canvas)canvas.enabled=false;}
        Slot Next(Rect r)
        {
            Slot slot;
            if(used<slots.Count)slot=slots[used];
            else
            {
                var go=new GameObject("Draw command "+used,typeof(RectTransform));
                go.transform.SetParent(transform,false);
                slot=new Slot{go=go};slots.Add(slot);
            }
            used++;
            slot.go.SetActive(true);slot.go.transform.SetAsLastSibling();
            var rt=(RectTransform)slot.go.transform;
            rt.anchorMin=rt.anchorMax=new Vector2(0,1);rt.pivot=new Vector2(0,1);
            rt.anchoredPosition=new Vector2(Mathf.Round(r.x),-Mathf.Round(r.y));
            rt.sizeDelta=new Vector2(Mathf.Max(0,r.width),Mathf.Max(0,r.height));
            return slot;
        }
        static GameObject Child(Slot slot,string name)
        {
            var go=new GameObject(name,typeof(RectTransform));go.transform.SetParent(slot.go.transform,false);
            var rt=(RectTransform)go.transform;rt.anchorMin=Vector2.zero;rt.anchorMax=Vector2.one;
            rt.offsetMin=rt.offsetMax=Vector2.zero;return go;
        }
        public void Image(Rect r,Texture tex,Color color,ScaleMode mode)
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
            var s=Next(r);
            if(s.tmp)s.tmp.enabled=false;if(s.fallback)s.fallback.enabled=false;
            if(!s.image){s.imageObject=Child(s,"Image");s.image=s.imageObject.AddComponent<RawImage>();}
            s.image.enabled=true;s.image.texture=tex;s.image.color=color;s.image.uvRect=uv;s.image.raycastTarget=false;
        }
        public void Text(Rect r,string value,float size,Color color,bool bold,TextAnchor alignment,Font alternate=null)
        {
            if(string.IsNullOrEmpty(value)||r.width<1||r.height<1)return;
            PrepareFont();
            var s=Next(r);
            if(s.image)s.image.enabled=false;
            if(sdf&&!alternate)
            {
                if(s.fallback)s.fallback.enabled=false;
                if(!s.tmp){s.tmpObject=Child(s,"SDF text");s.tmp=s.tmpObject.AddComponent<TextMeshProUGUI>();}
                var t=s.tmp;t.enabled=true;t.font=sdf;t.text=value;t.fontSize=size;t.fontStyle=bold?FontStyles.Bold:FontStyles.Normal;
                t.color=color;t.raycastTarget=false;t.richText=false;t.textWrappingMode=TextWrappingModes.NoWrap;
                t.overflowMode=TextOverflowModes.Overflow;
                t.alignment=alignment==TextAnchor.MiddleCenter?TextAlignmentOptions.Center:alignment==TextAnchor.MiddleRight?TextAlignmentOptions.Right:TextAlignmentOptions.Left;
                t.enableAutoSizing=false;
                // Shrink only long labels that would otherwise extend past the available width.
                var preferred=t.GetPreferredValues(value,0,0);
                if(preferred.x>r.width)t.fontSize=Mathf.Max(8,size*r.width/preferred.x);
            }
            else
            {
                if(s.tmp)s.tmp.enabled=false;
                if(!s.fallback){s.fallbackObject=Child(s,"Vector text fallback");s.fallback=s.fallbackObject.AddComponent<UnityEngine.UI.Text>();}
                var t=s.fallback;t.enabled=true;t.font=alternate?alternate:font;t.text=value;
                t.fontSize=Mathf.Max(1,Mathf.RoundToInt(size));t.fontStyle=bold?FontStyle.Bold:FontStyle.Normal;
                t.alignment=alignment;t.color=color;t.raycastTarget=false;t.supportRichText=false;t.horizontalOverflow=HorizontalWrapMode.Overflow;
                t.verticalOverflow=VerticalWrapMode.Overflow;
            }
        }
    }
}
