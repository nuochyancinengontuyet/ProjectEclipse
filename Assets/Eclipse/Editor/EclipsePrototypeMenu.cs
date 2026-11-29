using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Eclipse
{
    public static class EclipsePrototypeMenu
    {
        const string Path = "Assets/Scenes/EclipsePrototype.unity";

        [MenuItem("Eclipse/Open Movement Prototype")]
        public static void Open()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(Path))
            {
                EditorSceneManager.OpenScene(Path);
                return;
            }
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            new GameObject("Eclipse Prototype").AddComponent<PrototypeRoom>();
            EditorSceneManager.SaveScene(scene, Path);
            Debug.Log("Eclipse prototype ready. Press Play.");
        }
    }
}
