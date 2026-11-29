using UnityEngine;

namespace Eclipse
{
    public sealed class PrototypeRoom : MonoBehaviour
    {
        Sprite square, moonSprite;
        Texture2D moonTexture;
        Transform distant, middle;
        Camera sceneCamera;
        Material material;
        EclipsePlayer player;
        static Color Ink => new Color(0.10f, 0.08f, 0.17f);
        static Color Rose => new Color(0.95f, 0.57f, 0.72f);

        void Awake()
        {
            square = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, Texture2D.whiteTexture.width,
                Texture2D.whiteTexture.height), new Vector2(0.5f, 0.5f), Texture2D.whiteTexture.width);
            Shader shader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
            if (!shader) shader = Shader.Find("Sprites/Default");
            if (shader) material = new Material(shader);

            var camera = new GameObject("Camera").AddComponent<Camera>();
            camera.tag = "MainCamera";
            camera.orthographic = true;
            camera.orthographicSize = 5.5f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.15f, 0.10f, 0.23f);
            sceneCamera = camera;
            distant = new GameObject("Far skyline / parallax").transform;
            middle = new GameObject("Near skyline / parallax").transform;
            BuildSky();
            camera.transform.position = new Vector3(0, 0, -10);
            camera.gameObject.AddComponent<AudioListener>();

            // Original, abstract placeholder scenery; replace with production art later.
            for (int i = 0; i < 18; i++)
            {
                float x = i * 3.3f - 12;
                var tower = Shape("Distant silhouette", new Vector2(x, -0.5f),
                    new Vector2(1.6f, 4 + Mathf.Sin(i * 2.3f) * 2),
                    new Color(0.17f, 0.13f, 0.25f), -5);
                tower.transform.rotation = Quaternion.Euler(0, 0, Mathf.Sin(i) * 5);
                tower.transform.SetParent(middle, true);
                var spire = Shape("Spire", new Vector2(x, 1.8f + Mathf.Sin(i * 2.3f)), new Vector2(.16f, 2.2f), new Color(.17f,.13f,.25f), -5);
                spire.transform.SetParent(middle,true);
            }
            Ground(-2, -3, 13, 1);
            Ground(10, -3, 8, 1);
            Ground(20, -3, 9, 1);
            Ground(31, -3, 10, 1);
            Ground(5, -0.9f, 3, 0.4f);
            Ground(9, 0.7f, 3, 0.4f);
            Ground(13, 2.1f, 3, 0.4f);
            Ground(19, -0.8f, 4, 0.4f);
            Ground(25, 0.8f, 3.5f, 0.4f);
            Ground(30, 2, 3, 0.4f);

            var actor = Shape("Player", new Vector2(-3, -1.5f), new Vector2(1, 1), Rose, 3);
            actor.layer = 2; // Ignore Raycast; ground cast explicitly checks terrain layer 0.
            var sr = actor.GetComponent<SpriteRenderer>();
            sr.drawMode = SpriteDrawMode.Simple;
            actor.transform.localScale = Vector3.one;
            sr.enabled = false;
            var box = actor.AddComponent<BoxCollider2D>();
            box.size = new Vector2(0.65f, 1.05f);
            var body = actor.AddComponent<Rigidbody2D>();
            body.gravityScale = 3;
            body.freezeRotation = true;
            body.interpolation = RigidbodyInterpolation2D.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            player = actor.AddComponent<EclipsePlayer>();
            actor.AddComponent<EclipseCharacterArt>().Build(material);
            actor.AddComponent<EclipseLandingFX>().Setup(square, material);
            camera.gameObject.AddComponent<EclipseCamera>().target = actor.transform;
        }

        void BuildSky()
        {
            var random = new System.Random(74);
            for (int i=0;i<90;i++)
            {
                float x=(float)random.NextDouble()*65-16, y=(float)random.NextDouble()*8-1;
                float s=.025f+(float)random.NextDouble()*.055f;
                Shape("Distant star",new Vector2(x,y),new Vector2(s,s),new Color(.75f,.57f,.8f,.65f),-12).transform.SetParent(distant,true);
            }
            const int size=128;
            moonTexture=new Texture2D(size,size,TextureFormat.RGBA32,false);
            moonTexture.filterMode=FilterMode.Bilinear;
            var pixels=new Color32[size*size];
            for(int y=0;y<size;y++)for(int x=0;x<size;x++)
            {
                float d=Vector2.Distance(new Vector2(x+.5f,y+.5f),new Vector2(64,64));
                float shadow=Vector2.Distance(new Vector2(x+.5f,y+.5f),new Vector2(76,71));
                float a=Mathf.Clamp01((61-d)*.85f);
                Color c=shadow<49?new Color(.25f,.17f,.35f):new Color(.97f,.70f,.78f);
                c.a=a; pixels[y*size+x]=c;
            }
            moonTexture.SetPixels32(pixels); moonTexture.Apply();
            moonSprite=Sprite.Create(moonTexture,new Rect(0,0,size,size),new Vector2(.5f,.5f),size);
            var moon=Shape("Eclipse",new Vector2(4,2.6f),new Vector2(3.6f,3.6f),Color.white,-10);
            moon.GetComponent<SpriteRenderer>().sprite=moonSprite;
            moon.transform.SetParent(distant,true);
            for(int i=0;i<15;i++)
            {
                float x=i*4.8f-15;
                Shape("Far tower",new Vector2(x,-1.2f),new Vector2(2.7f,5+Mathf.Sin(i*1.9f)*2),new Color(.22f,.16f,.32f),-8).transform.SetParent(distant,true);
            }
        }
        void LateUpdate()
        {
            if(!sceneCamera)return;
            float x=sceneCamera.transform.position.x;
            distant.position=new Vector3(x*.73f,0,0);
            middle.position=new Vector3(x*.32f,0,0);
        }

        GameObject Shape(string label, Vector2 position, Vector2 size, Color color, int order)
        {
            var obj = new GameObject(label);
            obj.transform.position = position;
            obj.transform.localScale = new Vector3(size.x, size.y, 1);
            var renderer = obj.AddComponent<SpriteRenderer>();
            renderer.sprite = square;
            renderer.color = color;
            renderer.sortingOrder = order;
            if (material) renderer.sharedMaterial = material;
            return obj;
        }

        void Ground(float x, float y, float width, float height)
        {
            var ground = Shape("Platform", new Vector2(x, y), new Vector2(width, height), Ink, 0);
            ground.AddComponent<BoxCollider2D>().size = Vector2.one;
            Shape("Platform edge", new Vector2(x, y + height / 2), new Vector2(width, 0.045f), Rose, 1);
        }

        void OnGUI()
        {
            var style = new GUIStyle(GUI.skin.label) { fontSize = 20 };
            style.normal.textColor = Rose;
            GUI.Label(new Rect(24, 18, 420, 30), "E C L I P S E    /    02", style);
            style.fontSize = 13;
            style.normal.textColor = Color.white;
            GUI.Label(new Rect(24, 50, 600, 30), "A/D or arrows  ·  Space: jump  ·  Shift: dash  ·  R: restart", style);
            if (player && player.Dashing) GUI.Label(new Rect(24, 78, 250, 30), "PHASE SHIFT", style);
        }

        void OnDestroy()
        {
            if (square) Destroy(square);
            if (moonSprite) Destroy(moonSprite);
            if (moonTexture) Destroy(moonTexture);
            if (material) Destroy(material);
        }
    }
}
