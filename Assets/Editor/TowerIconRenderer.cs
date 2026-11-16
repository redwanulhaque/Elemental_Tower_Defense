using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;

// Renders a tower prefab to a transparent 512x512 PNG for its shop card.
// The PNG overwrites the existing icon file so its GUID (and every card using it) is kept.
[InitializeOnLoad]
public static class TowerIconRenderer
{
    private const int Size = 512;
    private const string FirePrefab = "Assets/Towers/FireElemental/FireElemental.prefab";
    private const string FireIcon = "Assets/UI/Icons/Tower_Fire.png";
    private const string FireBackup = "Assets/UI/Icons/Tower_Fire_Castle.png";
    // Bump to re-render the icon automatically after changing how it is rendered.
    private const int FireIconVersion = 2;
    private const string VersionKey = "TowerIconRenderer.FireIconVersion";

    private const string WaterPrefab = "Assets/Towers/WaterElemental/WaterElemental.prefab";
    private const string WaterIcon = "Assets/UI/Icons/Tower_Water.png";
    private const string WaterBackup = "Assets/UI/Icons/Tower_Water_Castle.png";
    private const int WaterIconVersion = 1;
    private const string WaterVersionKey = "TowerIconRenderer.WaterIconVersion";

    private const string AirPrefab = "Assets/Towers/AirElemental/AirElemental.prefab";
    private const string AirIcon = "Assets/UI/Icons/Tower_Air.png";
    private const string AirBackup = "Assets/UI/Icons/Tower_Air_Castle.png";
    private const int AirIconVersion = 1;
    private const string AirVersionKey = "TowerIconRenderer.AirIconVersion";

    static TowerIconRenderer()
    {
        EditorApplication.delayCall += () =>
        {
            // One-shot: the first time, keep the old castle art and replace the icon with the elemental.
            if (Application.isBatchMode || EditorApplication.isPlayingOrWillChangePlaymode)
                return;
            if (EditorPrefs.GetInt(VersionKey, 0) < FireIconVersion && AssetDatabase.LoadAssetAtPath<GameObject>(FirePrefab) != null)
            {
                RenderFireIcon();
                EditorPrefs.SetInt(VersionKey, FireIconVersion);
            }
            RenderWaterIconIfNeeded();
            RenderAirIconIfNeeded();
        };
    }

    // Renders the Water card icon once (keeping the old castle art as a backup), when the prefab exists.
    public static void RenderWaterIconIfNeeded()
    {
        if (EditorPrefs.GetInt(WaterVersionKey, 0) >= WaterIconVersion || AssetDatabase.LoadAssetAtPath<GameObject>(WaterPrefab) == null)
            return;
        RenderWaterIcon();
        EditorPrefs.SetInt(WaterVersionKey, WaterIconVersion);
    }

    [MenuItem("Tools/Towers/Render Water Elemental Icon")]
    public static void RenderWaterIcon()
    {
        if (!File.Exists(WaterBackup) && File.Exists(WaterIcon))
        {
            File.Copy(WaterIcon, WaterBackup);
            AssetDatabase.ImportAsset(WaterBackup);
        }
        // Its claw is on its right (+X), so view from that side.
        Render(WaterPrefab, WaterIcon, new Vector3(0.55f, 0.3f, 1f));
    }

    [MenuItem("Tools/Towers/Render Fire Elemental Icon")]
    public static void RenderFireIcon()
    {
        if (!File.Exists(FireBackup) && File.Exists(FireIcon))
        {
            File.Copy(FireIcon, FireBackup);
            AssetDatabase.ImportAsset(FireBackup);
        }
        Render(FirePrefab, FireIcon, new Vector3(-0.5f, 0.32f, 1f));
    }

    public static void RenderAirIconIfNeeded()
    {
        if (EditorPrefs.GetInt(AirVersionKey, 0) >= AirIconVersion || AssetDatabase.LoadAssetAtPath<GameObject>(AirPrefab) == null)
            return;
        RenderAirIcon();
        EditorPrefs.SetInt(AirVersionKey, AirIconVersion);
    }

    [MenuItem("Tools/Towers/Render Air Elemental Icon")]
    public static void RenderAirIcon()
    {
        if (!File.Exists(AirBackup) && File.Exists(AirIcon))
        {
            File.Copy(AirIcon, AirBackup);
            AssetDatabase.ImportAsset(AirBackup);
        }
        Render(AirPrefab, AirIcon, new Vector3(0.45f, 0.25f, 1f));
    }

    // 'viewDir' points from the model towards the camera (model faces +Z).
    public static void Render(string prefabPath, string pngPath, Vector3 viewDir)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        if (prefab == null)
        {
            Debug.LogError("Can't render icon: no prefab at " + prefabPath);
            return;
        }

        var scene = EditorSceneManager.NewPreviewScene();
        var rt = RenderTexture.GetTemporary(new RenderTextureDescriptor(Size, Size, RenderTextureFormat.ARGB32, 24) { msaaSamples = 8 });
        try
        {
            var model = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            model.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);

            // Additive particles smear on a transparent background; the flame meshes carry the look on their own.
            foreach (var ps in model.GetComponentsInChildren<ParticleSystemRenderer>())
                ps.enabled = false;

            var bounds = new Bounds(model.transform.position + Vector3.up, Vector3.zero);
            foreach (var r in model.GetComponentsInChildren<MeshRenderer>())
                bounds.Encapsulate(r.bounds);

            var lightGo = new GameObject("Key Light");
            SceneManager_Move(lightGo, scene);
            var key = lightGo.AddComponent<Light>();
            key.type = LightType.Directional;
            key.intensity = 1.3f;
            key.color = new Color(1f, 0.96f, 0.9f);
            lightGo.transform.rotation = Quaternion.LookRotation(-viewDir.normalized + new Vector3(0.3f, -0.6f, 0f));

            var camGo = new GameObject("Icon Camera");
            SceneManager_Move(camGo, scene);
            var cam = camGo.AddComponent<Camera>();
            cam.scene = scene;
            cam.enabled = false;
            cam.orthographic = true;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
            cam.allowHDR = false;
            cam.targetTexture = rt;
            var data = camGo.AddComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = false;

            float radius = bounds.extents.magnitude;
            var dir = viewDir.normalized;
            cam.transform.position = bounds.center + dir * radius * 3f;
            cam.transform.LookAt(bounds.center);
            cam.nearClipPlane = 0.01f;
            cam.farClipPlane = radius * 6f;
            cam.orthographicSize = Mathf.Max(bounds.extents.y, bounds.extents.x, bounds.extents.z) * 1.02f;

            cam.Render();

            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(Size, Size, TextureFormat.RGBA32, false);
            tex.ReadPixels(new Rect(0, 0, Size, Size), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;

            File.WriteAllBytes(pngPath, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(pngPath, ImportAssetOptions.ForceUpdate);
            Debug.Log("Rendered tower icon " + pngPath);
        }
        finally
        {
            RenderTexture.ReleaseTemporary(rt);
            EditorSceneManager.ClosePreviewScene(scene);
        }
    }

    private static void SceneManager_Move(GameObject go, UnityEngine.SceneManagement.Scene scene) =>
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go, scene);
}
