using System.Collections.Generic;
using UnityEngine;

namespace Eclipse
{
    public sealed class EclipseAnchor : MonoBehaviour
    {
        static readonly List<EclipseAnchor> active=new List<EclipseAnchor>();
        void OnEnable(){active.Add(this);}
        void OnDisable(){active.Remove(this);}
        public static bool Find(Vector2 from,float facing,out Vector2 point)
        {
            point=Vector2.zero;float best=7.5f;bool found=false;
            foreach(var a in active)
            {
                if(!a)continue;Vector2 p=a.transform.position,d=p-from;
                float distance=d.magnitude;
                if(distance<.75f||distance>=best||d.y<-.6f||d.x*facing<-.7f||Physics2D.Linecast(from,p,1<<0))continue;
                best=distance;point=p;found=true;
            }
            return found;
        }
    }
}
