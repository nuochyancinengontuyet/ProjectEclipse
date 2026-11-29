using UnityEngine;

namespace Eclipse
{
    // High-resolution antialiased glyphs, sampled directly at the final viewport size.
    public static class EclipseGlyphText
    {
        static Texture2D atlas;
        static readonly float[] Advance={17.8f,22.45f,25.77f,46.92f,35.62f,53.22f,43.67f,15.39f,21.84f,21.84f,28f,46.92f,17.8f,20.2f,17.8f,18.88f,35.62f,35.62f,35.62f,35.62f,35.62f,35.62f,35.62f,35.62f,35.62f,35.62f,18.88f,18.88f,46.92f,46.92f,46.92f,29.72f,56f,38.31f,38.42f,39.11f,43.12f,35.39f,32.22f,43.39f,42.11f,16.52f,16.52f,36.72f,31.2f,48.31f,41.89f,44.08f,33.77f,44.08f,38.91f,35.55f,34.2f,40.98f,38.31f,55.38f,38.36f,34.2f,38.36f,21.84f,18.88f,21.84f,46.92f,28f,28f,34.31f,35.55f,30.8f,35.55f,34.45f,19.72f,35.55f,35.5f,15.56f,15.56f,32.44f,15.56f,54.55f,35.5f,34.27f,35.55f,35.55f,23.03f,29.17f,21.95f,35.5f,33.14f,45.8f,33.14f,33.14f,29.39f,35.62f,18.88f,35.62f,46.92f,46.92f,17.8f,19.5f,25.55f,29.17f,46.92f,38.97f,56.11f,48.84f,17.14f,25.59f,25.59f,29.28f,46.92f,21.28f,23.25f,21.28f,20.45f,38.97f,38.97f,38.97f,38.97f,38.97f,38.97f,38.97f,38.97f,38.97f,38.97f,22.39f,22.39f,46.92f,46.92f,46.92f,32.48f,56f,43.34f,42.69f,41.09f,46.48f,38.25f,38.25f,45.97f,46.88f,20.84f,20.84f,43.39f,35.69f,55.73f,46.88f,47.61f,41.05f,47.61f,43.12f,40.33f,38.2f,45.47f,43.34f,61.77f,43.17f,40.55f,40.61f,25.59f,20.45f,25.59f,46.92f,28f,28f,37.8f,40.09f,33.2f,40.09f,37.98f,24.36f,40.09f,39.88f,19.2f,19.2f,37.25f,19.2f,58.36f,39.88f,38.47f,40.09f,40.09f,27.62f,33.33f,26.77f,39.88f,36.5f,51.73f,36.12f,36.5f,32.59f,39.88f,20.45f,39.88f,46.92f,46.92f,21.28f};
        static int Index(char c)=>c>=' '&&c<='~'?c-32:c=='×'?95:c=='·'?96:-1;
        static Color32[] source;
        static readonly System.Collections.Generic.Dictionary<string,Texture2D> cache=new System.Collections.Generic.Dictionary<string,Texture2D>();
        static readonly System.Collections.Generic.Queue<string> order=new System.Collections.Generic.Queue<string>();
        static bool Load()
        {
            if(atlas&&source!=null)return true;
            var bytes=Resources.Load<TextAsset>("Eclipse/UiGlyphs");
            if(!bytes)return false;
            atlas=new Texture2D(2,2,TextureFormat.RGBA32,false);
            if(!ImageConversion.LoadImage(atlas,bytes.bytes,false)){Object.Destroy(atlas);atlas=null;return false;}
            atlas.filterMode=FilterMode.Point;atlas.wrapMode=TextureWrapMode.Clamp;
            source=atlas.GetPixels32();
            cache.Clear();order.Clear();return true;
        }
        static Texture2D Raster(string value,int size,bool bold)
        {
            string key=(bold?"B":"R")+size+":"+value;
            if(cache.TryGetValue(key,out var previous)&&previous)return previous;
            int style=bold?1:0;
            float k=size/56f,total=0;
            foreach(char c in value)total+=Advance[style*97+Index(c)]*k;
            int w=Mathf.Max(1,Mathf.CeilToInt(total+6*k)),h=Mathf.Max(1,Mathf.CeilToInt(80*k));
            var pixels=new Color32[w*h];
            float pen=2*k;
            // Supersample high resolution glyph coverage directly into an exact-size label.
            // No texture resizing, mipmap selection or fractional rect is used when drawing.
            foreach(char c in value)
            {
                int i=Index(c),row=i/16+style*7,col=i%16;
                if(c!=' ')
                {
                    int from=Mathf.Max(0,Mathf.FloorToInt(pen-2*k));
                    int to=Mathf.Min(w,Mathf.CeilToInt(pen+66*k));
                    for(int y=0;y<h;y++)for(int x=from;x<to;x++)
                    {
                        float coverage=0;
                        for(int sy=0;sy<4;sy++)for(int sx=0;sx<4;sx++)
                        {
                            int gx=Mathf.FloorToInt((x+(sx+.5f)/4f-(pen-2*k))/k);
                            int gy=Mathf.FloorToInt((y+(sy+.5f)/4f)/k);
                            if(gx<0||gx>=68||gy<0||gy>=80)continue;
                            int ix=col*68+gx, iy=atlas.height-1-(row*80+gy);
                            coverage+=source[iy*atlas.width+ix].a;
                        }
                        byte alpha=(byte)Mathf.Clamp(Mathf.RoundToInt(255*Mathf.Pow(coverage/(16*255f),.89f)),0,255);
                        int pos=(h-1-y)*w+x;
                        if(alpha>pixels[pos].a)pixels[pos]=new Color32(255,255,255,alpha);
                    }
                }
                pen+=Advance[style*97+i]*k;
            }
            var result=new Texture2D(w,h,TextureFormat.RGBA32,false);
            result.SetPixels32(pixels);result.Apply();result.filterMode=FilterMode.Point;result.wrapMode=TextureWrapMode.Clamp;
            cache[key]=result;order.Enqueue(key);
            while(order.Count>180){string old=order.Dequeue();if(cache.TryGetValue(old,out var tex)){if(tex)Object.Destroy(tex);cache.Remove(old);}}
            return result;
        }
        public static bool Draw(Rect r,string text,float size,Color color,bool bold=true,TextAnchor align=TextAnchor.MiddleLeft)
        {
            if(string.IsNullOrEmpty(text))return true;
            foreach(char c in text)if(Index(c)<0)return false;
            if(Event.current.type!=EventType.Repaint)return true;
            if(!Load())return false;
            int px=Mathf.Max(1,Mathf.RoundToInt(size)),style=bold?1:0;
            float advance=0;foreach(char c in text)advance+=Advance[style*97+Index(c)];
            if(advance>0)px=Mathf.Max(1,Mathf.Min(px,Mathf.FloorToInt(r.width*56f/(advance+6f))));
            var texture=Raster(text,px,bold);
            float x=r.x;
            if(align==TextAnchor.MiddleCenter)x+=(r.width-texture.width)*.5f;
            else if(align==TextAnchor.MiddleRight)x+=r.width-texture.width;
            float y=r.center.y-texture.height*.5f;
            var old=GUI.color;GUI.color=color;
            GUI.DrawTexture(new Rect(Mathf.Round(x),Mathf.Round(y),texture.width,texture.height),texture,ScaleMode.StretchToFill,true);
            GUI.color=old;return true;
        }
    }
}
