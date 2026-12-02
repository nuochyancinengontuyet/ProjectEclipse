using UnityEngine;

namespace Eclipse
{
    public enum WorldIcon { Shield, Charger, Hopper, Grapple, Checkpoint, Memory, Warning, Caster }

    public static class EclipseFieldNotes
    {
        const string SaveKey="Eclipse.FieldNotes";
        public static int Count=>8;
        static readonly string[] titles={
            "Iron Sentinel","Ash Charger","Grave Hopper","Grapple Anchor",
            "Checkpoint","Hidden Memory","Warden Slam","Void Acolyte"
        };
        static readonly string[][] descriptions={
            new[]{"Blocks light strikes from the front.","Use a heavy strike or attack from behind."},
            new[]{"Winds up, then rushes along the ground.","Jump over it and strike during recovery."},
            new[]{"Leaps toward the hunter in an arc.","Move aside and strike after it lands."},
            new[]{"A golden ring for the grapple thread.","Face it and use the Grapple action."},
            new[]{"Stand nearby to register a respawn point.","Return here after falling or dying."},
            new[]{"Hidden memories respond to lantern light.","Equip and activate the lantern nearby."},
            new[]{"Marks the Warden's incoming ground slam.","Leave the marked area before impact."},
            new[]{"Casts hostile magic projectiles.","Dodge the shots and close the distance."}
        };
        public static string Title(WorldIcon icon)=>titles[(int)icon];
        public static string[] Description(WorldIcon icon)=>descriptions[(int)icon];
        public static bool Known(WorldIcon icon)=>PrototypeRoom.CreativeMode||(PlayerPrefs.GetInt(SaveKey,0)&(1<<(int)icon))!=0;
        public static bool Observe(WorldIcon icon,SpriteRenderer marker,Camera camera)
        {
            if(Known(icon)||!marker||!marker.enabled||!marker.gameObject.activeInHierarchy||!camera)return false;
            Vector3 screen=camera.WorldToViewportPoint(marker.bounds.center);
            if(screen.z<=0||screen.x<0||screen.x>1||screen.y<0||screen.y>1)return false;
            PlayerPrefs.SetInt(SaveKey,PlayerPrefs.GetInt(SaveKey,0)|(1<<(int)icon));
            PlayerPrefs.Save();
            return true;
        }
    }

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
