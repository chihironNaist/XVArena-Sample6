using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using XVArena;

namespace XVArenaIntegration.Editor
{
    public static class ArenaIntegrationMenu
    {
        public const string MainScenePath = "Assets/XVArenaIntegration/Scenes/Main.unity";

        [MenuItem("XV Arena Integration/Open Sample6 Main")]
        public static void OpenMain()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene(MainScenePath);
        }

        [MenuItem("XV Arena Integration/Create Floor RenderTexture")]
        public static void CreateTexture()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            var controllers = Object.FindObjectsByType<ArenaPrototype>(FindObjectsSortMode.None);
            var controller = Selection.activeGameObject != null
                ? Selection.activeGameObject.GetComponentInParent<ArenaPrototype>() : null;
            if (controller == null && controllers.Length == 1) controller = controllers[0];
            if (controller == null)
            { Debug.LogWarning("Select a StarHarvestRoot in the scene before creating a floor output."); return; }
            string path = AssetDatabase.GenerateUniqueAssetPath(
                "Assets/XVArenaIntegration/Projection/FloorOutput.renderTexture");
            var texture = new RenderTexture(2048, 2048, 24) { name = "FloorOutput", antiAliasing = 1 };
            AssetDatabase.CreateAsset(texture, path);
            Undo.RecordObject(controller, "Assign floor output");
            controller.floorOutput = texture;
            PrefabUtility.RecordPrefabInstancePropertyModifications(controller);
            EditorSceneManager.MarkSceneDirty(controller.gameObject.scene);
            AssetDatabase.SaveAssets();
            Selection.activeObject = texture;
            Debug.Log("Created floor output at " + path + ". Assign it to the site's projection input separately.");
        }
    }
}
