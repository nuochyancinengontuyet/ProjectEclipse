using UnityEngine;
using System.Collections.Generic;

namespace Eclipse
{
    // Original illustrated enemy atlases. Four hand-painted-style poses per creature,
    // with a stable ground or airborne pivot and shared texture per sheet.
    public sealed class EclipseCreatureArt : MonoBehaviour
    {
        internal static readonly string[] Names={"Hollow Marionette","Abyss Worm","Mirror Spirit","Iron Sentinel","Crimson Moth","Bell Keeper","Shadow Stalker","Ruin Spider","Crystal Guardian","Eclipse Phantom"};
        readonly Dictionary<int,Sprite[]> frames=new Dictionary<int,Sprite[]>();
        readonly Dictionary<int,AudioClip> calls=new Dictionary<int,AudioClip>();
        readonly List<Texture2D> textures=new List<Texture2D>();
        const int Cell=256;
        readonly Texture2D[] sheets=new Texture2D[2];
        internal Sprite Frame(int variant,int pose)
        {
            int k=variant-8, sheet=k/5, row=k%5;
            if(!frames.TryGetValue(k,out var set))
            {
                if(!sheets[sheet])
                {
                    var asset=Resources.Load<TextAsset>("Eclipse/CreatureAtlas"+(sheet+1));
                    if(!asset)return null;
                    var texture=new Texture2D(2,2,TextureFormat.RGBA32,false);
                    if(!ImageConversion.LoadImage(texture,asset.bytes,false)||texture.width!=1024||texture.height!=1280){Destroy(texture);return null;}
                    texture.filterMode=FilterMode.Bilinear;texture.wrapMode=TextureWrapMode.Clamp;
                    sheets[sheet]=texture;textures.Add(texture);
                }
                bool flying=variant==10||variant==12||variant==17;
                Vector2 pivot=new Vector2(.5f,flying?.5f:12f/256f);
                set=new Sprite[4];
                for(int i=0;i<4;i++)set[i]=Sprite.Create(sheets[sheet],new Rect(i*Cell,(4-row)*Cell,Cell,Cell),pivot,Cell,0,SpriteMeshType.FullRect);
                frames.Add(k,set);
            }
            return set[Mathf.Clamp(pose,0,3)];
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
