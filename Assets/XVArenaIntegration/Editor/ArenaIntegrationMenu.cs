using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using XVArena;

namespace XVArenaIntegration.Editor
{
    public static class ArenaIntegrationMenu
    {
        public const string MainScenePath = "Assets/XVArenaIntegration/Scenes/Main.unity";

        [MenuItem("XV Arena Integration/Set Up VICON Feet")]
        public static void CreateFootRig()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            var games=Object.FindObjectsByType<ArenaPrototype>(FindObjectsSortMode.None);
            if (games.Length!=1 || games[0].gameObject.scene!=UnityEngine.SceneManagement.SceneManager.GetActiveScene())
            { Debug.LogWarning("Open the target scene with exactly one active StarHarvestRoot."); return; }
            var game=games[0];
            if (game.footSource!=null || Object.FindFirstObjectByType<ViconInputManager>(FindObjectsInactive.Include)!=null)
            { Debug.LogWarning("A foot source already exists. Check the current rig before adding another."); return; }
            Undo.IncrementCurrentGroup();
            int group=Undo.GetCurrentGroup();
            var rig=new GameObject("ViconPlayers");
            var source=rig.AddComponent<ViconInputManager>();
            source.floorOrigin=game.transform;
            source.p1Left=NewFoot(rig.transform,"P1_LeftFoot");
            source.p1Right=NewFoot(rig.transform,"P1_RightFoot");
            source.p2Left=NewFoot(rig.transform,"P2_LeftFoot");
            source.p2Right=NewFoot(rig.transform,"P2_RightFoot");
            Undo.RegisterCreatedObjectUndo(rig,"Create foot tracking rig");
            Undo.RecordObject(game,"Assign foot tracking rig");
            game.footSource=source;
            game.inputMode=ArenaInputMode.VICON;
            PrefabUtility.RecordPrefabInstancePropertyModifications(game);
            EditorSceneManager.MarkSceneDirty(game.gameObject.scene);
            Undo.CollapseUndoOperations(group);
            Selection.activeGameObject=rig;
            Debug.Log("Added four tracking targets. Assign live RBScript receivers, verify floor origin, then press C with both players standing.");
        }

        private static Transform NewFoot(Transform parent,string name)
        {
            var foot=new GameObject(name).transform;
            foot.SetParent(parent,false);
            return foot;
        }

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
