using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Puts the "?" (How to Play) button into the HUD, just left of the compass, so it's part of the scene and visible
// in the editor. It's a copy of the compass button (same frame and size) with the question-mark icon, and the
// round counter beside it slides left to make room. Runs after each script reload (only changes a scene once);
// save the scene afterwards to keep it.
[InitializeOnLoad]
public static class HelpButtonInstaller
{
    private const string ButtonName = "Help Button";
    private const string IconPath = "Assets/Resources/UI/HelpIcon.png";
    private const float Gap = 10f;

    static HelpButtonInstaller()
    {
        EditorApplication.delayCall += () =>
        {
            if (!Application.isBatchMode && !EditorApplication.isPlayingOrWillChangePlaymode)
                Install();
        };
    }

    [MenuItem("Tools/UI/Install Help Button")]
    public static void Install()
    {
        for (int s = 0; s < SceneManager.sceneCount; s++)
        {
            var scene = SceneManager.GetSceneAt(s);
            if (!scene.isLoaded)
                continue;

            Button compass = null;
            bool hasHelp = false;
            foreach (var root in scene.GetRootGameObjects())
            {
                if (root.GetComponentInChildren<HelpButton>(true) != null)
                    hasHelp = true;
                foreach (var b in root.GetComponentsInChildren<Button>(true))
                    if (compass == null && IsCompass(b))
                        compass = b;
            }

            if (hasHelp || compass == null)
                continue;

            AddHelpButton(compass);
            EditorSceneManager.MarkSceneDirty(scene);
            Debug.Log("HelpButtonInstaller: added the ? button next to the compass in '" + scene.name + "'. Save the scene to keep it.");
        }
    }

    private static bool IsCompass(Button b)
    {
        for (int i = 0; i < b.onClick.GetPersistentEventCount(); i++)
            if (b.onClick.GetPersistentMethodName(i) == "ResetView")
                return true;
        return b.name.ToLowerInvariant().Contains("compass");
    }

    private static void AddHelpButton(Button compass)
    {
        var compassRect = (RectTransform)compass.transform;
        var parent = (RectTransform)compassRect.parent;
        float step = compassRect.sizeDelta.x + Gap;

        var help = Object.Instantiate(compass.gameObject, parent, false);
        help.name = ButtonName;
        var helpRect = (RectTransform)help.transform;
        helpRect.SetSiblingIndex(compassRect.GetSiblingIndex() + 1);
        helpRect.anchoredPosition = compassRect.anchoredPosition - new Vector2(step, 0f);

        // Drop the copied "reset camera" click; HelpButton opens the menu instead.
        var button = help.GetComponent<Button>();
        for (int i = button.onClick.GetPersistentEventCount() - 1; i >= 0; i--)
            UnityEventTools.RemovePersistentListener(button.onClick, i);
        help.AddComponent<HelpButton>();

        var icon = FindIconImage(help, button);
        var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(IconPath);
        if (icon != null && sprite != null)
        {
            icon.sprite = sprite;
            icon.preserveAspect = true;
            icon.color = Color.white;
            icon.name = "Icon";
        }
        else
        {
            Debug.LogWarning("HelpButtonInstaller: couldn't set the ? icon (is " + IconPath + " imported as a Sprite?).");
        }

        // Slide the round counter left so the new button doesn't cover it.
        foreach (var name in new[] { "Round Label", "Round Value" })
        {
            var t = parent.Find(name) as RectTransform;
            if (t != null)
                t.anchoredPosition -= new Vector2(step, 0f);
        }
        parent.sizeDelta += new Vector2(step, 0f);
    }

    private static Image FindIconImage(GameObject button, Button b)
    {
        var icon = button.transform.Find("Icon");
        if (icon != null && icon.GetComponent<Image>() != null)
            return icon.GetComponent<Image>();
        Image best = null;
        foreach (var image in button.GetComponentsInChildren<Image>(true))
        {
            if (image.gameObject == button || image == b.targetGraphic || image.sprite == null)
                continue;
            if (image.sprite.name.ToLowerInvariant().Contains("compass"))
                return image;
            best = image;
        }
        return best;
    }
}
