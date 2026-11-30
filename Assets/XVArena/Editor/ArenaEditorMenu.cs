using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace XVArena.Editor
{
    public static class ArenaEditorMenu
    {
        public const string ScenePath = "Assets/XVArena/Scenes/StarHarvest.unity";
        public const string PrefabPath = "Assets/XVArena/Prefabs/StarHarvestRoot.prefab";
        [MenuItem("XV Arena/Open Prototype Scene")]
        public static void OpenScene()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode) return;
            if(!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene(ScenePath);
        }

        [MenuItem("XV Arena/Create Prototype In Current Scene")]
        public static void Create()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode) return;
            if(Object.FindFirstObjectByType<ArenaPrototype>()!=null)
            { Debug.Log("ArenaPrototype is already in this scene.");return; }
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if(prefab==null) { Debug.LogError("Missing prefab: "+PrefabPath);return; }
            var root=(GameObject)PrefabUtility.InstantiatePrefab(prefab);
            Undo.RegisterCreatedObjectUndo(root,"Create XV prototype");
            Selection.activeGameObject=root;
        }

        [MenuItem("XV Arena/Export Game Package")]
        public static void Export()
        {
            string path=EditorUtility.SaveFilePanel("Export portable Star Harvest","","StarHarvest","unitypackage");
            if(string.IsNullOrEmpty(path)) return;
            // Recurse only. Do not pull vendor/equipment assets via IncludeDependencies.
            AssetDatabase.ExportPackage("Assets/XVArena",path,ExportPackageOptions.Recurse);
            Debug.Log("Exported game assets: "+path);
        }

        [MenuItem("XV Arena/Run Core Checks")]
        public static void Check()
        { Debug.Log(Diagnostics.ArenaCoreChecks.RunAll()); }

        [MenuItem("XV Arena/Open Logs Folder")]
        public static void OpenLogs()
        {
            string path=Path.Combine(Application.persistentDataPath,"Logs");
            Directory.CreateDirectory(path);EditorUtility.RevealInFinder(path);
        }

        [MenuItem("XV Arena/Build Windows x64")]
        public static void BuildWindows()
        {
            string path=EditorUtility.SaveFilePanel("Build Windows prototype","Builds","XVStarHarvest","exe");
            if(string.IsNullOrEmpty(path))return;
            var result=BuildPipeline.BuildPlayer(new[] {ScenePath},path,
                BuildTarget.StandaloneWindows64,BuildOptions.None);
            Debug.Log("Build result: "+result.summary.result);
        }
    }
}
