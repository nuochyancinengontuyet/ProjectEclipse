using UnityEngine;

namespace Eclipse
{
    public enum WorldIcon { Shield, Charger, Hopper, Grapple, Checkpoint, Memory, Warning, Caster }

    // One atlas per room, shared by the level and every enemy.
    public sealed class EclipseWorldIcons : MonoBehaviour
    {
        Texture2D atlas;
        Sprite[] icons;

        public Sprite Get(WorldIcon key)
        {
            if(icons == null)
            {
                var asset = Resources.Load<TextAsset>("Eclipse/EclipseWorldIcons");
                atlas = new Texture2D(2,2,TextureFormat.RGBA32,false);
                if(!asset || !ImageConversion.LoadImage(atlas,asset.bytes) || atlas.width!=1024 || atlas.height!=512)
                {
                    Destroy(atlas);
                    return null;
                }
                atlas.filterMode = FilterMode.Bilinear;
                atlas.wrapMode = TextureWrapMode.Clamp;
                icons = new Sprite[8];
                for(int i=0;i<icons.Length;i++)
                    icons[i] = Sprite.Create(atlas,new Rect(i%4*256,(1-i/4)*256,256,256),new Vector2(.5f,.5f),256);
            }
            return icons[(int)key];
        }

        void OnDestroy()
        {
            if(icons!=null)foreach(var icon in icons)if(icon)Destroy(icon);
            if(atlas)Destroy(atlas);
        }
    }
}
