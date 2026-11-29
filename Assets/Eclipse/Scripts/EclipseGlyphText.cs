using UnityEngine;

namespace Eclipse
{
    // High-resolution antialiased glyphs, sampled directly at the final viewport size.
    public static class EclipseGlyphText
    {
        static Texture2D atlas;
        static readonly float[] Advance={17.8f,22.45f,25.77f,46.92f,35.62f,53.22f,43.67f,15.39f,21.84f,21.84f,28f,46.92f,17.8f,20.2f,17.8f,18.88f,35.62f,35.62f,35.62f,35.62f,35.62f,35.62f,35.62f,35.62f,35.62f,35.62f,18.88f,18.88f,46.92f,46.92f,46.92f,29.72f,56f,38.31f,38.42f,39.11f,43.12f,35.39f,32.22f,43.39f,42.11f,16.52f,16.52f,36.72f,31.2f,48.31f,41.89f,44.08f,33.77f,44.08f,38.91f,35.55f,34.2f,40.98f,38.31f,55.38f,38.36f,34.2f,38.36f,21.84f,18.88f,21.84f,46.92f,28f,28f,34.31f,35.55f,30.8f,35.55f,34.45f,19.72f,35.55f,35.5f,15.56f,15.56f,32.44f,15.56f,54.55f,35.5f,34.27f,35.55f,35.55f,23.03f,29.17f,21.95f,35.5f,33.14f,45.8f,33.14f,33.14f,29.39f,35.62f,18.88f,35.62f,46.92f,46.92f,17.8f,19.5f,25.55f,29.17f,46.92f,38.97f,56.11f,48.84f,17.14f,25.59f,25.59f,29.28f,46.92f,21.28f,23.25f,21.28f,20.45f,38.97f,38.97f,38.97f,38.97f,38.97f,38.97f,38.97f,38.97f,38.97f,38.97f,22.39f,22.39f,46.92f,46.92f,46.92f,32.48f,56f,43.34f,42.69f,41.09f,46.48f,38.25f,38.25f,45.97f,46.88f,20.84f,20.84f,43.39f,35.69f,55.73f,46.88f,47.61f,41.05f,47.61f,43.12f,40.33f,38.2f,45.47f,43.34f,61.77f,43.17f,40.55f,40.61f,25.59f,20.45f,25.59f,46.92f,28f,28f,37.8f,40.09f,33.2f,40.09f,37.98f,24.36f,40.09f,39.88f,19.2f,19.2f,37.25f,19.2f,58.36f,39.88f,38.47f,40.09f,40.09f,27.62f,33.33f,26.77f,39.88f,36.5f,51.73f,36.12f,36.5f,32.59f,39.88f,20.45f,39.88f,46.92f,46.92f,21.28f};
        static int Index(char c)=>c>=' '&&c<='~'?c-32:c=='×'?95:c=='·'?96:-1;
        public static bool Draw(Rect r,string text,float size,Color color,bool bold=true,TextAnchor align=TextAnchor.MiddleLeft)
        {
            if(string.IsNullOrEmpty(text))return true;
            foreach(char c in text)if(Index(c)<0)return false;
            if(Event.current.type!=EventType.Repaint)return true;
            if(!atlas)
            {
                var bytes=Resources.Load<TextAsset>("Eclipse/UiGlyphs");
                if(!bytes)return false;
                atlas=new Texture2D(2,2,TextureFormat.RGBA32,true);
                if(!ImageConversion.LoadImage(atlas,bytes.bytes,false)){Object.Destroy(atlas);atlas=null;return false;}
                atlas.filterMode=FilterMode.Trilinear;atlas.wrapMode=TextureWrapMode.Clamp;
            }
            int style=bold?1:0;float k=size/56f,total=0;
            foreach(char c in text)total+=Advance[style*97+Index(c)]*k;
            if(total>r.width&&total>0){k*=r.width/total;total=r.width;}
            float x=r.x;
            if(align==TextAnchor.MiddleCenter)x+=(r.width-total)*.5f;
            else if(align==TextAnchor.MiddleRight)x+=r.width-total;
            float y=r.center.y-40*k;
            var old=GUI.color;GUI.color=color;
            foreach(char c in text)
            {
                int i=Index(c),row=i/16+style*7,col=i%16;
                if(c!=' ')
                {
                    var uv=new Rect(col/16f,1-(row+1)/14f,1/16f,1/14f);
                    GUI.DrawTextureWithTexCoords(new Rect(x-2*k,y,68*k,80*k),atlas,uv,true);
                }
                x+=Advance[style*97+i]*k;
            }
            GUI.color=old;return true;
        }
    }
}
