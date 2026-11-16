using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Makes sure the WaveSpawner in the open scene knows every ghost colour (with its material and icon).
// Missing colours are appended; existing entries are left alone (so tuning done in the Inspector is kept),
// except that an empty material or icon slot is filled in. Runs after each script reload, or from the menu.
// It also applies each balance pass (health / pop reward per colour) once, tracked by the spawner's balanceVersion.
[InitializeOnLoad]
public static class GhostTypesInstaller
{
    private const string MatDir = "Assets/Materials/BalloonS/";
    private const string IconDir = "Assets/UI/Icons/";

    private struct Def
    {
        public string name, material, icon;
        public int health, lives;
        public float speed, scale;
    }

    // Colours 6-10. Each is tougher than the last; Black is a slow, huge-health tank.
    private static readonly Def[] Extra =
    {
        new Def { name = "Orange", health = 24, speed = 3.10f, lives = 6,  scale = 1.38f, material = "Balloon_Round6_Orange",  icon = "Ghost_Orange" },
        new Def { name = "Pink",   health = 35, speed = 3.20f, lives = 7,  scale = 1.44f, material = "Balloon_Round7_Pink",    icon = "Ghost_Pink" },
        new Def { name = "Cyan",   health = 50, speed = 3.30f, lives = 8,  scale = 1.50f, material = "Balloon_Round8_Cyan",    icon = "Ghost_Cyan" },
        new Def { name = "White",  health = 70, speed = 3.40f, lives = 9,  scale = 1.56f, material = "Balloon_Round9_White",   icon = "Ghost_White" },
        new Def { name = "Black",  health = 120, speed = 2.70f, lives = 12, scale = 1.70f, material = "Balloon_Round10_Black",  icon = "Ghost_Black" },
    };

    // Balance pass 1: harder ghosts whose reward grows slower than their health.
    private const int BalanceVersion = 1;
    private static readonly (string name, int health, int reward)[] Balance =
    {
        ("Red", 1, 4), ("Blue", 2, 6), ("Green", 5, 10), ("Yellow", 9, 15), ("Purple", 15, 21),
        ("Orange", 24, 28), ("Pink", 35, 36), ("Cyan", 50, 46), ("White", 70, 58), ("Black", 120, 80),
    };

    static GhostTypesInstaller()
    {
        EditorApplication.delayCall += () =>
        {
            if (!Application.isBatchMode && !EditorApplication.isPlayingOrWillChangePlaymode)
                Install();
        };
    }

    [MenuItem("Tools/Enemies/Install Ghost Colours")]
    public static void Install()
    {
        for (int s = 0; s < SceneManager.sceneCount; s++)
        {
            var scene = SceneManager.GetSceneAt(s);
            if (!scene.isLoaded)
                continue;

            bool changed = false;
            foreach (var root in scene.GetRootGameObjects())
                foreach (var spawner in root.GetComponentsInChildren<WaveSpawner>(true))
                    changed |= InstallInto(spawner);

            if (changed)
            {
                EditorSceneManager.MarkSceneDirty(scene);
                Debug.Log("Ghost colours added to the WaveSpawner in " + scene.name + ". Save the scene to keep them.");
            }
        }
    }

    private static bool InstallInto(WaveSpawner spawner)
    {
        var so = new SerializedObject(spawner);
        var types = so.FindProperty("balloonTypes");
        bool changed = false;

        foreach (var def in Extra)
        {
            SerializedProperty entry = null;
            for (int i = 0; i < types.arraySize; i++)
                if (types.GetArrayElementAtIndex(i).FindPropertyRelative("name").stringValue == def.name)
                    entry = types.GetArrayElementAtIndex(i);

            if (entry == null)
            {
                types.arraySize++;
                entry = types.GetArrayElementAtIndex(types.arraySize - 1);
                entry.FindPropertyRelative("name").stringValue = def.name;
                entry.FindPropertyRelative("health").intValue = def.health;
                entry.FindPropertyRelative("speed").floatValue = def.speed;
                entry.FindPropertyRelative("livesCostPerEscape").intValue = def.lives;
                entry.FindPropertyRelative("scale").floatValue = def.scale;
                entry.FindPropertyRelative("material").objectReferenceValue = null;
                entry.FindPropertyRelative("icon").objectReferenceValue = null;
                changed = true;
            }

            var mat = entry.FindPropertyRelative("material");
            if (mat.objectReferenceValue == null)
            {
                var m = AssetDatabase.LoadAssetAtPath<Material>(MatDir + def.material + ".mat");
                if (m != null) { mat.objectReferenceValue = m; changed = true; }
            }

            var icon = entry.FindPropertyRelative("icon");
            if (icon.objectReferenceValue == null)
            {
                var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(IconDir + def.icon + ".png");
                if (sprite != null) { icon.objectReferenceValue = sprite; changed = true; }
            }
        }

        var version = so.FindProperty("balanceVersion");
        if (version != null && version.intValue < BalanceVersion)
        {
            foreach (var (name, health, reward) in Balance)
            {
                for (int i = 0; i < types.arraySize; i++)
                {
                    var entry = types.GetArrayElementAtIndex(i);
                    if (entry.FindPropertyRelative("name").stringValue != name)
                        continue;
                    entry.FindPropertyRelative("health").intValue = health;
                    entry.FindPropertyRelative("popReward").intValue = reward;
                }
            }
            version.intValue = BalanceVersion;
            changed = true;
        }

        if (changed)
            so.ApplyModifiedPropertiesWithoutUndo();
        return changed;
    }
}
