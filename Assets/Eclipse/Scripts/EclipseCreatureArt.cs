using UnityEngine;
using System.Collections.Generic;

namespace Eclipse
{
    // Original, hand-authored procedural silhouettes. Four poses per creature,
    // rasterized once per arena, with independent anatomy and a three-tone palette.
    public sealed class EclipseCreatureArt : MonoBehaviour
    {
        internal static readonly string[] Names={"Hollow Marionette","Abyss Worm","Mirror Spirit","Iron Sentinel","Crimson Moth","Bell Keeper","Shadow Stalker","Ruin Spider","Crystal Guardian","Eclipse Phantom"};
        readonly Dictionary<int,Sprite[]> frames=new Dictionary<int,Sprite[]>();
        readonly Dictionary<int,AudioClip> calls=new Dictionary<int,AudioClip>();
        readonly List<Texture2D> textures=new List<Texture2D>();
        const int N=128;
        Color32[] pixels;
        static readonly Color32 Ink=new Color32(19,22,42,255), Bone=new Color32(230,222,216,255);
        static readonly Color32[] Colors={new Color32(189,113,121,255),new Color32(151,98,143,255),new Color32(128,210,226,255),new Color32(120,150,181,255),new Color32(232,77,104,255),new Color32(208,169,106,255),new Color32(113,112,171,255),new Color32(101,169,147,255),new Color32(143,181,246,255),new Color32(178,124,226,255)};
        void Dot(int x,int y,Color32 c){if(x>=0&&x<N&&y>=0&&y<N)pixels[y*N+x]=c;}
        void Oval(float x,float y,float rx,float ry,Color32 c)
        {
            for(int j=Mathf.FloorToInt(y-ry);j<=y+ry;j++)for(int i=Mathf.FloorToInt(x-rx);i<=x+rx;i++)
            {float a=(i-x)/rx,b=(j-y)/ry; if(a*a+b*b<=1)Dot(i,j,c);}
        }
        void Line(float x,float y,float a,float b,float w,Color32 c)
        {
            int steps=Mathf.Max(1,Mathf.CeilToInt(Vector2.Distance(new Vector2(x,y),new Vector2(a,b))));
            for(int i=0;i<=steps;i++){float t=i/(float)steps;Oval(Mathf.Lerp(x,a,t),Mathf.Lerp(y,b,t),w,w,c);}
        }
        void Poly(Color32 c,params float[] p)
        {
            for(int y=0;y<N;y++)for(int x=0;x<N;x++)
            {
                bool inside=false;for(int i=0,j=p.Length-2;i<p.Length;j=i,i+=2)
                    if((p[i+1]>y)!=(p[j+1]>y)&&x<(p[j]-p[i])*(y-p[i+1])/(p[j+1]-p[i+1])+p[i])inside=!inside;
                if(inside)Dot(x,y,c);
            }
        }
        void Eye(float x,float y,Color32 c){Oval(x,y,6,4,Ink);Oval(x+2,y,3,2,c);}
        Sprite Draw(int k,int f)
        {
            pixels=new Color32[N*N];Color32 a=Colors[k];float q=f==1?7:f==2?-7:f==3?12:0;
            switch(k)
            {
                case 0: // articulated porcelain puppet and broken strings
                    for(int s=-1;s<=1;s+=2){Line(64+s*14,75,64+s*32,49+q*s,5,Ink);Oval(64+s*32,49+q*s,6,6,a);Line(64+s*32,49+q*s,64+s*39,31,4,Bone);Line(64+s*10,43,64+s*16,24+q*s*.3f,6,Ink);Line(64+s*16,24+q*s*.3f,64+s*23,8,5,Bone);Line(64+s*32,55,64+s*22,120,1,a);}
                    Poly(Ink,43,84,83,84,77,44,52,40);Poly(a,49,80,77,80,71,49,55,47);Oval(64,97,19,22,Ink);Oval(64,97,15,18,Bone);Eye(69,99,a);Line(65,114,60,99,1.5f,Ink);break;
                case 1: // segmented burrower, hinged jaw
                    for(int i=0;i<6;i++){float x=22+i*15,y=25+Mathf.Sin(i*.65f+f*.8f)*8+(i==5?q:0);Oval(x,y,17,15,Ink);Oval(x,y+2,13,10,a);Line(x-7,y+6,x+7,y+6,2,Bone);}
                    Poly(Ink,87,47+q,118,61+q,110,28+q,121,9,92,18);Poly(Bone,94,44+q,112,54+q,105,35+q);Eye(102,40+q,a);break;
                case 2: // floating shattered mirror
                    Poly(Ink,64,118,98,82,88,35,64,9,31,42,28,82);Poly(a,64,109,91,80,82,40,64,19,38,45,36,80);Poly(Bone,64,103,73,77,63,67,82,43,64,24,59,52,41,71);Line(65,105,57,70,2,Ink);Line(57,70,79,57,2,Ink);Eye(70,78,Ink);for(int s=-1;s<=1;s+=2)Poly(a,64+s*40,80+q,64+s*51,57,64+s*40,44-q);break;
                case 3: // broad plated knight with integrated shield
                    Poly(Ink,33,96,82,96,97,60,82,13,68,13,62,38,51,12,32,12,23,58);Poly(a,39,87,78,87,85,55,63,39,39,55);Oval(61,99,24,22,Ink);Poly(Bone,43,111,79,111,77,92,47,92);Eye(68,100,a);Poly(Ink,83,80+q,117,69,112,25,87,17,76,47);Poly(a,87,75+q,110,65,106,31,90,23,82,48);Line(96,67,95,33,3,Bone);break;
                case 4: // moth, scalloped articulated wings
                    for(int s=-1;s<=1;s+=2){Poly(Ink,64,72,64+s*39,112-q,64+s*57,91,64+s*43,59,64+s*51,35+q,64+s*18,27,64,55);Poly(a,64,69,64+s*39,105-q,64+s*49,90,64+s*30,59,64+s*42,37+q,64+s*18,35);Oval(64+s*34,76-q*.5f,8,11,Ink);Oval(64+s*34,76-q*.5f,4,6,Bone);Line(64+s*4,91,64+s*19,113,2,Bone);}
                    Oval(64,59,12,32,Ink);Oval(64,81,12,13,Bone);Eye(66,84,a);break;
                case 5: // hooded bell bearer
                    Poly(Ink,64,121,31,83,39,64,18,13,102,13,89,64,96,83);Poly(a,64,110,39,80,47,64,30,20,90,20,80,64,88,80);Oval(64,83,15,15,Ink);Eye(68,84,Bone);Line(66,57,103,73+q,5,Ink);Poly(Ink,88,76+q,111,76+q,123,40+q,76,40+q);Poly(a,93,72+q,106,72+q,115,45+q,84,45+q);Oval(99,37+q,6,5,Bone);break;
                case 6: // long-limbed shadow with torn mantle
                    Poly(Ink,44,106,72,119,86,93,79,65,102,16,76,31,64,10,45,28,16,9,31,62);Poly(a,46,98,70,109,78,89,65,72,49,78);Eye(65,92,Bone);for(int s=-1;s<=1;s+=2){Line(64+s*16,75,64+s*34,49+q*s,5,Ink);Line(64+s*34,49+q*s,64+s*45,22,4,a);Line(64+s*45,22,64+s*49,10,2,Bone);}break;
                case 7: // eight jointed legs
                    for(int s=-1;s<=1;s+=2)for(int i=0;i<4;i++){float y=39+i*12;Line(64+s*12,y,64+s*(28+i*4),y+16+q*s,5,Ink);Line(64+s*(28+i*4),y+16+q*s,64+s*(49+i*2),y-14,4,a);}
                    Oval(64,66,26,31,Ink);Oval(64,69,20,25,a);Poly(Bone,64,90,72,72,64,56,56,72);Oval(64,38,20,17,Ink);Eye(55,39,a);Eye(73,39,a);break;
                case 8: // asymmetric crystal golem, exposed bright core
                    Poly(Ink,20,34,26,85,49,113,61,88,82,122,105,77,114,33,91,12,68,22,45,9);Poly(a,27,38,34,80,49,104,61,76,82,111,97,73,106,38,88,20,68,30,45,17);Poly(Bone,49,104,53,60,34,80);Poly(Bone,82,111,82,66,97,73);Poly(Ink,64,78,82,54,64,35,46,54);Poly(f==3?Bone:a,64,72,76,54,64,41,52,54);break;
                case 9: // crescent mask and tapering spectral ribbons
                    Poly(Ink,64,120,92,98,86,69,108,28,71,44+q,55,8,45,42,17,25,37,74,35,100);Poly(a,64,112,84,96,79,70,96,38,68,52+q,56,22,48,53,29,38,45,76,43,96);Oval(63,91,19,22,Bone);Oval(70,96,15,17,Ink);Eye(67,90,a);break;
            }
            var t=new Texture2D(N,N,TextureFormat.RGBA32,false);t.SetPixels32(pixels);t.Apply(false,false);t.filterMode=FilterMode.Bilinear;textures.Add(t);
            return Sprite.Create(t,new Rect(0,0,N,N),new Vector2(.5f,.5f),N,0,SpriteMeshType.FullRect);
        }
        internal Sprite Frame(int variant,int pose)
        {
            int k=variant-8;if(!frames.TryGetValue(k,out var set)){set=new Sprite[4];for(int i=0;i<4;i++)set[i]=Draw(k,i);frames.Add(k,set);}return set[Mathf.Clamp(pose,0,3)];
        }
        internal AudioClip Call(int variant)
        {
            int k=variant-8;if(calls.TryGetValue(k,out var clip))return clip;
            const int rate=22050;float duration=k==5?.72f:.25f+k*.025f;var data=new float[Mathf.RoundToInt(rate*duration)];
            float[] pitch={175,65,720,105,530,285,95,240,880,390};
            for(int i=0;i<data.Length;i++){float t=i/(float)rate,u=t/duration;float phase=2*Mathf.PI*pitch[k]*t*(1+(k%2==0?.7f:-.35f)*u);float mod=Mathf.Sin(phase+Mathf.Sin(t*(k+2)*23)*1.5f);float harmonic=Mathf.Sin(phase*(k==5?2.76f:1.5f));data[i]=(mod*.6f+harmonic*.25f)*Mathf.Min(1,u*18) * Mathf.Exp(-u*4)*.4f;}
            // Separate attack onset and decay; no looping or shared warning clip.
            clip=AudioClip.Create(Names[k]+" call",data.Length,1,rate,false);clip.SetData(data,0);calls.Add(k,clip);return clip;
        }
        void OnDestroy(){foreach(var set in frames.Values)foreach(var p in set)if(p)Destroy(p);foreach(var t in textures)if(t)Destroy(t);foreach(var c in calls.Values)if(c)Destroy(c);}
    }
}
