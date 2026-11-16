using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// One-off settings changes applied to the open scene from code (so they work even while the scene has unsaved
// edits in the editor). Each tweak runs once per machine, tracked by TweakVersion; afterwards the values can be
// changed freely in the Inspector.
[InitializeOnLoad]
public static class SceneTweaks
{
    private const int TweakVersion = 2; // 2: starting lives 40 -> 20
    private const string VersionKey = "SceneTweaks.Version";

    private const int StartingLives = 20;

    static SceneTweaks()
    {
        EditorApplication.delayCall += () =>
        {
            if (Application.isBatchMode || EditorApplication.isPlayingOrWillChangePlaymode)
                return;
            if (EditorPrefs.GetInt(VersionKey, 0) >= TweakVersion)
                return;
            if (Apply())
                EditorPrefs.SetInt(VersionKey, TweakVersion);
        };
    }

    // Returns true once the tweaks have been applied to a scene that has the game in it.
    private static bool Apply()
    {
        bool applied = false;
        for (int s = 0; s < SceneManager.sceneCount; s++)
        {
            var scene = SceneManager.GetSceneAt(s);
            if (!scene.isLoaded)
                continue;

            foreach (var root in scene.GetRootGameObjects())
            {
                foreach (var lives in root.GetComponentsInChildren<PlayerLives>(true))
                {
                    var so = new SerializedObject(lives);
                    so.FindProperty("startingLives").intValue = StartingLives;
                    so.ApplyModifiedPropertiesWithoutUndo();
                    applied = true;
                }
            }

            if (applied)
            {
                EditorSceneManager.MarkSceneDirty(scene);
                Debug.Log("Starting lives set to " + StartingLives + " in " + scene.name + ". Save the scene to keep it.");
            }
        }
        return applied;
    }
}
