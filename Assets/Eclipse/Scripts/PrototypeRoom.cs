using UnityEngine;

namespace Eclipse
{
    public sealed class PrototypeRoom : MonoBehaviour
    {
        Sprite square;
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
            camera.backgroundColor = new Color(0.23f, 0.18f, 0.32f);
            camera.transform.position = new Vector3(0, 0, -10);
            camera.gameObject.AddComponent<AudioListener>();

            // Original, abstract placeholder scenery; replace with production art later.
            for (int i = 0; i < 18; i++)
            {
                float x = i * 3.3f - 12;
                var tower = Shape("Distant silhouette", new Vector2(x, -0.5f),
                    new Vector2(1.6f, 4 + Mathf.Sin(i * 2.3f) * 2),
                    new Color(0.17f, 0.13f, 0.25f), -5);
                tower.transform.rotation = Quaternion.Euler(0, 0, Mathf.Sin(i) * 8);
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
            var visual = Shape("Body", Vector2.zero, new Vector2(0.65f, 1.05f), Rose, 4);
            visual.transform.SetParent(actor.transform, false);
            var visor = Shape("Visor", new Vector2(0, 0.24f), new Vector2(0.49f, 0.15f), Ink, 5);
            visor.transform.SetParent(actor.transform, false);
            var box = actor.AddComponent<BoxCollider2D>();
            box.size = new Vector2(0.65f, 1.05f);
            var body = actor.AddComponent<Rigidbody2D>();
            body.gravityScale = 3;
            body.freezeRotation = true;
            body.interpolation = RigidbodyInterpolation2D.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            player = actor.AddComponent<EclipsePlayer>();
            camera.gameObject.AddComponent<EclipseCamera>().target = actor.transform;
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
            GUI.Label(new Rect(24, 18, 420, 30), "E C L I P S E    /    01", style);
            style.fontSize = 13;
            style.normal.textColor = Color.white;
            GUI.Label(new Rect(24, 50, 600, 30), "A/D or arrows  ·  Space: jump  ·  Shift: dash  ·  R: restart", style);
            if (player && player.Dashing) GUI.Label(new Rect(24, 78, 250, 30), "PHASE SHIFT", style);
        }

        void OnDestroy()
        {
            if (square) Destroy(square);
            if (material) Destroy(material);
        }
    }
}
