using UnityEngine;
namespace Eclipse
{
    public static class EclipseGlyphText
    {
        public static bool Draw(Rect r,string text,float size,Color color,bool bold=true,TextAnchor align=TextAnchor.MiddleLeft)
        {
            if(Event.current.type==EventType.Repaint)EclipseCanvasUi.Hud.Text(r,text,size,color,bold,align);
            return true;
        }
    }
}
