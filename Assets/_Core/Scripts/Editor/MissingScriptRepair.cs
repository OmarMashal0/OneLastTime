#if UNITY_EDITOR
using System.IO;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace OneLastTime.EditorTools
{
    [InitializeOnLoad]
    public static class MissingScriptRepair
    {
        private const string Report = "Temp/MissingScriptRepair.txt";

        static MissingScriptRepair()
        {
            if (!SessionState.GetBool("MuseumMissingScriptRepair", false))
                EditorApplication.delayCall += Repair;
        }

        [MenuItem("Tools/One Last Time/Repair Missing Scripts")]
        public static void Repair()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                EditorApplication.delayCall += Repair;
                return;
            }
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            SessionState.SetBool("MuseumMissingScriptRepair", true);
            Directory.CreateDirectory("Temp");
            File.WriteAllText(Report, "");
            int removed = 0;
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                Scene scene = SceneManager.GetSceneAt(i);
                if (!scene.isLoaded || !scene.path.StartsWith("Assets/Level1_Museum/")) continue;
                bool wasDirty = scene.isDirty;
                bool ready = true;
                foreach (Match match in Regex.Matches(File.ReadAllText(scene.path),
                    @"m_Script: \{fileID: 11500000, guid: (\w+)"))
                {
                    string path = AssetDatabase.GUIDToAssetPath(match.Groups[1].Value);
                    var script = AssetDatabase.LoadAssetAtPath<MonoScript>(path);
                    if (script != null && script.GetClass() != null) continue;
                    ready = false;
                    if (!string.IsNullOrEmpty(path))
                        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
                    File.AppendAllText(Report, "Script import needs refresh: " + path + "\n");
                }
                if (!ready) continue;
                int sceneRemoved = 0;
                foreach (var root in scene.GetRootGameObjects())
                {
                    foreach (var child in root.GetComponentsInChildren<Transform>(true))
                    {
                        int count = GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(child.gameObject);
                        if (count == 0) continue;
                        Undo.RegisterCompleteObjectUndo(child.gameObject, "Remove missing scripts");
                        GameObjectUtility.RemoveMonoBehavioursWithMissingScript(child.gameObject);
                        sceneRemoved += count;
                        File.AppendAllText(Report, child.name + ": removed " + count + " missing script(s)\n");
                    }
                }
                if (sceneRemoved == 0) continue;
                removed += sceneRemoved;
                EditorSceneManager.MarkSceneDirty(scene);
                if (!wasDirty) EditorSceneManager.SaveScene(scene);
            }
            File.AppendAllText(Report, "Removed missing components: " + removed + "\n");
            Debug.Log("Missing-script check complete. Removed " + removed + " broken component(s).");
        }
    }
}
#endif
