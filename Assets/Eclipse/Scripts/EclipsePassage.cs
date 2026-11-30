using UnityEngine;

namespace Eclipse
{
    public sealed class EclipsePassage
    {
        public readonly int A,B;
        public readonly Vector2 West,East;
        public EclipsePassage(int a,int x,int y,int b,int u,int v)
        {
            A=a; West=new Vector2(x,y); B=b; East=new Vector2(u,v);
        }
        public bool Includes(int room)=>room==A||room==B;
        public Vector2 Door(int room)=>room==A?West:East;
        public int Other(int room)=>room==A?B:A;
        public static readonly EclipsePassage[] All={
            new EclipsePassage(1,1180,500,5,160,727),
            new EclipsePassage(5,1190,430,6,140,727),
            new EclipsePassage(6,1250,310,4,915,340),
            new EclipsePassage(4,1450,585,7,150,727),
            new EclipsePassage(7,1400,400,1,1460,615),
            new EclipsePassage(3,1100,485,5,1450,727)
        };
    }
}
