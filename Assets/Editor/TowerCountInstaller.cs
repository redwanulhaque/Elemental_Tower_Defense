using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Side panel elemental counter: puts "0/20" (elementals placed / maximum) under the "Elemental Towers" title, making the heading
// bar a little taller and shifting the tower grid and Next Wave box down to make room. Also removes the older
// separate "Tower Count" box if a scene still has it. Runs after each script reload (only changes a scene once).
[InitializeOnLoad]
public static class TowerCountInstaller
{
    private const string TitleText = "Elemental Towers";
    private const string CounterName = "Elemental Count";
    private const string OldBoxName = "Tower Count";
    private const float ExtraHeight = 18f;
    private const string Format = "{0}/{1}";
    private const int FontSize = 25;

    // Bump to re-apply the counter's text style (format, size) to scenes that already have it.
    private const int StyleVersion = 3;
    private const string StyleKey = "TowerCountInstaller.StyleVersion";

    static TowerCountInstaller()
    {
        EditorApplication.delayCall += () =>
        {
            if (!Application.isBatchMode && !EditorApplication.isPlayingOrWillChangePlaymode)
                Install();
        };
    }

    [MenuItem("Tools/UI/Install Elemental Counter")]
    public static void Install()
    {
        for (int s = 0; s < SceneManager.sceneCount; s++)
        {
            var scene = SceneManager.GetSceneAt(s);
            if (!scene.isLoaded)
                continue;

            bool changed = false;
            Text title = null;
            TowerPlacer placer = null;
            WaveInfoPanel wavePanel = null;
            bool hasCounter = false;
            foreach (var root in scene.GetRootGameObjects())
            {
                foreach (var display in root.GetComponentsInChildren<TowerCountDisplay>(true))
                {
                    if (display == null)
                        continue;
                    if (display.gameObject.name == OldBoxName)
                    {
                        Object.DestroyImmediate(display.gameObject);
                        changed = true;
                    }
                    else
                    {
                        hasCounter = true;
                        if (EditorPrefs.GetInt(StyleKey, 0) < StyleVersion)
                        {
                            ApplyStyle(display);
                            changed = true;
                        }
                    }
                }
                foreach (var t in root.GetComponentsInChildren<Text>(true))
                    if (title == null && t.text == TitleText)
                        title = t;
                placer = placer != null ? placer : root.GetComponentInChildren<TowerPlacer>(true);
                wavePanel = wavePanel != null ? wavePanel : root.GetComponentInChildren<WaveInfoPanel>(true);
            }

            if (!hasCounter && title != null && placer != null && title.transform.parent is RectTransform header)
            {
                AddCounter(header, title, placer, wavePanel);
                changed = true;
            }

            EditorPrefs.SetInt(StyleKey, StyleVersion);
            if (changed)
            {
                EditorSceneManager.MarkSceneDirty(scene);
                Debug.Log("Elemental counter set up in " + scene.name + ". Save the scene to keep it.");
            }
        }
    }

    // Just the numbers ("0/20"), a little larger than before.
    private static void ApplyStyle(TowerCountDisplay display)
    {
        var so = new SerializedObject(display);
        so.FindProperty("format").stringValue = Format;
        var text = so.FindProperty("countText").objectReferenceValue as Text;
        so.ApplyModifiedPropertiesWithoutUndo();
        if (text == null)
            return;
        text.fontSize = FontSize;
        var rt = text.rectTransform;
        rt.anchoredPosition = new Vector2(rt.anchoredPosition.x, 3f);
        rt.sizeDelta = new Vector2(rt.sizeDelta.x, 30f);
        text.text = string.Format(Format, 0, 20);
        EditorUtility.SetDirty(text);
        EditorUtility.SetDirty(rt);
    }

    private static void AddCounter(RectTransform header, Text title, TowerPlacer placer, WaveInfoPanel wavePanel)
    {
        // Make room: taller heading bar, and everything below it in the panel moves down by the same amount.
        var panel = header.parent as RectTransform;
        float headerBottom = header.anchoredPosition.y - header.sizeDelta.y;
        header.sizeDelta += new Vector2(0f, ExtraHeight);
        if (panel != null)
        {
            foreach (RectTransform sibling in panel)
            {
                if (sibling == header || sibling.anchorMin.y < 1f || sibling.anchorMax.y < 1f)
                    continue; // only top-anchored items stacked under the heading
                if (sibling.anchoredPosition.y <= headerBottom)
                    sibling.anchoredPosition -= new Vector2(0f, ExtraHeight);
            }
        }

        var go = new GameObject(CounterName, typeof(RectTransform));
        go.transform.SetParent(header, false);
        var rt = (RectTransform)go.transform;
        rt.anchorMin = new Vector2(0f, 0f);
        rt.anchorMax = new Vector2(1f, 0f);
        rt.pivot = new Vector2(0.5f, 0f);
        rt.anchoredPosition = new Vector2(0f, 3f);
        rt.sizeDelta = new Vector2(0f, 30f);

        var text = go.AddComponent<Text>();
        text.font = title.font;
        text.fontSize = FontSize;
        text.fontStyle = FontStyle.Bold;
        text.alignment = TextAnchor.MiddleCenter;
        text.raycastTarget = false;
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        text.text = string.Format(Format, 0, placer.MaxTowers);

        // Same soft shadow as the title, if it has one.
        var titleShadow = title.GetComponent<Shadow>();
        if (titleShadow != null)
        {
            var shadow = go.AddComponent<Shadow>();
            shadow.effectColor = titleShadow.effectColor;
            shadow.effectDistance = titleShadow.effectDistance * 0.7f;
        }

        var display = go.AddComponent<TowerCountDisplay>();
        var so = new SerializedObject(display);
        so.FindProperty("placer").objectReferenceValue = placer;
        so.FindProperty("countText").objectReferenceValue = text;
        so.FindProperty("format").stringValue = Format;
        so.FindProperty("normalColor").colorValue = new Color(1f, 0.82f, 0.31f); // same gold as NEXT WAVE
        so.ApplyModifiedPropertiesWithoutUndo();
    }
}
