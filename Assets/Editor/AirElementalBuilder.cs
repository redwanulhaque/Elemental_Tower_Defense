using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

// Builds the Air Elemental tower prefab from code: a hunched figure of storm cloud (soft puffs in white,
// blue-grey and mauve) with dark hollow eyes and mouth, wispy arms, and a whirlwind instead of legs.
// Then hooks it up to the shop's "Air" card. Re-run from Tools > Towers > Build Air Elemental.
// It also builds itself once if the prefab doesn't exist yet.
[InitializeOnLoad]
public static class AirElementalBuilder
{
    private const string Root = "Assets/Towers/AirElemental";
    private const string MatDir = Root + "/Materials";
    private const string TowerPrefabPath = Root + "/AirElemental.prefab";
    private const string PuffMeshPath = "Assets/Environment/Clouds/CloudPuff.asset";
    private const string SoftTexturePath = "Assets/UI/Icons/SoftGlow.png";

    private const string ShopCardName = "Air";
    // Small enough to stand on a cloud.
    private const float ModelScale = 0.5f;

    private static Mesh puff;
    private static Material light, mid, dark, mauve, hollow, bolt, spark;

    static AirElementalBuilder()
    {
        EditorApplication.delayCall += () =>
        {
            if (Application.isBatchMode || EditorApplication.isPlayingOrWillChangePlaymode)
                return;
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(TowerPrefabPath);
            if (prefab == null)
            {
                if (AssetDatabase.LoadAssetAtPath<Mesh>(PuffMeshPath) != null)
                    Build();
            }
            else
            {
                WireShopCard(prefab);
            }
        };
    }

    [MenuItem("Tools/Towers/Build Air Elemental")]
    public static void Build()
    {
        puff = AssetDatabase.LoadAssetAtPath<Mesh>(PuffMeshPath);
        if (puff == null)
        {
            Debug.LogError("Air Elemental needs the cloud puff mesh. Run Tools > Environment > Build Clouds first.");
            return;
        }

        EnsureFolder("Assets/Towers");
        EnsureFolder(Root);
        EnsureFolder(MatDir);
        BuildMaterials();

        var tower = BuildTowerPrefab();
        AssetDatabase.SaveAssets();
        WireShopCard(tower);
        TowerIconRenderer.RenderAirIconIfNeeded();
        Debug.Log("Air Elemental built at " + TowerPrefabPath);
    }

    // ---------------------------------------------------------------- materials

    private static void BuildMaterials()
    {
        light = Lit("AirLight", new Color(0.93f, 0.95f, 1f), 0.15f, new Color(0.3f, 0.32f, 0.38f));
        mid = Lit("AirMid", new Color(0.72f, 0.77f, 0.9f), 0.15f, new Color(0.14f, 0.16f, 0.2f));
        dark = Lit("AirDark", new Color(0.45f, 0.5f, 0.66f), 0.15f, new Color(0.04f, 0.05f, 0.09f));
        mauve = Lit("AirMauve", new Color(0.74f, 0.65f, 0.76f), 0.15f, new Color(0.1f, 0.08f, 0.1f));
        hollow = Lit("AirHollow", new Color(0.12f, 0.13f, 0.26f), 0.7f, Color.black);

        bolt = Additive("Lightning", null);
        spark = Additive("AirSpark", AssetDatabase.LoadAssetAtPath<Texture2D>(SoftTexturePath));
    }

    private static Material Lit(string name, Color color, float smoothness, Color emission)
    {
        var mat = LoadOrCreate(MatDir + "/" + name + ".mat", "Universal Render Pipeline/Lit");
        mat.SetColor("_BaseColor", color);
        mat.SetFloat("_Smoothness", smoothness);
        mat.SetFloat("_Metallic", 0f);
        mat.enableInstancing = true;
        if (emission.maxColorComponent > 0f)
        {
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", emission);
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        }
        else
        {
            mat.DisableKeyword("_EMISSION");
        }
        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static Material Additive(string name, Texture2D texture)
    {
        var mat = LoadOrCreate(MatDir + "/" + name + ".mat", "Universal Render Pipeline/Particles/Unlit");
        mat.SetTexture("_BaseMap", texture);
        mat.SetColor("_BaseColor", Color.white);
        mat.SetFloat("_Surface", 1f);
        mat.SetFloat("_Blend", 2f);
        mat.SetOverrideTag("RenderType", "Transparent");
        mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
        mat.SetInt("_DstBlend", (int)BlendMode.One);
        mat.SetInt("_ZWrite", 0);
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.renderQueue = (int)RenderQueue.Transparent;
        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static Material LoadOrCreate(string path, string shader)
    {
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(Shader.Find(shader));
            AssetDatabase.CreateAsset(mat, path);
        }
        return mat;
    }

    // ---------------------------------------------------------------- the elemental

    private static GameObject BuildTowerPrefab()
    {
        var root = new GameObject("Air Elemental");
        var rng = new System.Random(31);
        float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
        var wisps = new List<Transform>();
        var rings = new List<Transform>();

        var rig = new GameObject("Rig").transform;
        rig.SetParent(root.transform, false);

        // --- Whirlwind tail: rings of puffs that widen as they rise and spin at different speeds.
        var tail = Pivot(rig, "Whirlwind", Vector3.zero);
        for (int r = 0; r < 4; r++)
        {
            var ring = Pivot(tail, "Ring", new Vector3(0f, 0.12f + r * 0.24f, -0.04f * r));
            float radius = 0.08f + r * 0.08f;
            int count = 4 + r;
            for (int i = 0; i < count; i++)
            {
                float a = i / (float)count * Mathf.PI * 2f;
                float s = 0.16f + r * 0.05f;
                Part(ring, puff, r % 2 == 0 ? dark : mid, new Vector3(Mathf.Cos(a) * radius, R(-0.04f, 0.04f), Mathf.Sin(a) * radius),
                    new Vector3(s * 1.3f, s * 0.8f, s), new Vector3(0f, -a * Mathf.Rad2Deg, 0f));
            }
            rings.Add(ring);
        }

        // --- Body: hunched forward, darker underneath, light on the shoulders.
        var body = Pivot(rig, "Body", new Vector3(0f, 0.95f, 0f));
        body.localRotation = Quaternion.Euler(14f, 0f, 0f);
        Part(body, puff, dark, new Vector3(0f, 0.05f, 0.02f), new Vector3(0.55f, 0.5f, 0.45f), Vector3.zero);
        Part(body, puff, mid, new Vector3(0f, 0.38f, 0.04f), new Vector3(0.8f, 0.65f, 0.6f), new Vector3(0f, 30f, 0f));
        Part(body, puff, mauve, new Vector3(-0.18f, 0.3f, 0.2f), new Vector3(0.35f, 0.3f, 0.25f), Vector3.zero);
        Part(body, puff, dark, new Vector3(0.12f, 0.22f, 0.24f), new Vector3(0.3f, 0.28f, 0.22f), Vector3.zero);
        Part(body, puff, light, new Vector3(-0.3f, 0.62f, -0.02f), new Vector3(0.42f, 0.36f, 0.4f), Vector3.zero);
        Part(body, puff, light, new Vector3(0.3f, 0.64f, 0f), new Vector3(0.44f, 0.36f, 0.4f), Vector3.zero);
        Part(body, puff, light, new Vector3(0f, 0.6f, -0.2f), new Vector3(0.6f, 0.4f, 0.45f), Vector3.zero);

        // Head: pale, set forward, with dark hollow eyes and a wailing open mouth.
        var head = Pivot(body, "Head", new Vector3(0.04f, 0.88f, 0.22f));
        head.localRotation = Quaternion.Euler(-10f, 0f, 0f);
        Part(head, puff, light, Vector3.zero, new Vector3(0.48f, 0.44f, 0.44f), Vector3.zero);
        Part(head, puff, light, new Vector3(0f, -0.12f, 0.08f), new Vector3(0.36f, 0.26f, 0.34f), Vector3.zero);
        Part(head, puff, hollow, new Vector3(-0.1f, 0.05f, 0.19f), new Vector3(0.09f, 0.07f, 0.05f), Vector3.zero);
        Part(head, puff, hollow, new Vector3(0.11f, 0.06f, 0.19f), new Vector3(0.08f, 0.065f, 0.05f), Vector3.zero);
        Part(head, puff, hollow, new Vector3(0.02f, -0.14f, 0.2f), new Vector3(0.14f, 0.11f, 0.06f), new Vector3(0f, 0f, 12f));
        // Hair of mist streaming up and back.
        for (int i = 0; i < 4; i++)
        {
            var w = Part(head, puff, i % 2 == 0 ? light : mid, new Vector3(R(-0.15f, 0.15f), 0.18f + i * 0.05f, -0.12f - i * 0.1f),
                new Vector3(0.22f, 0.12f, 0.3f) * (1f - i * 0.15f), new Vector3(-20f, R(-20, 20), 0f));
            wisps.Add(w);
        }

        // Arms: loose trails of puffs hanging from the shoulders, ending in soft hands.
        Transform Arm(string name, float side)
        {
            var arm = Pivot(body, name, new Vector3(0.42f * side, 0.62f, 0.04f));
            arm.localRotation = Quaternion.Euler(0f, 0f, 18f * side);
            for (int i = 0; i < 4; i++)
            {
                float s = Mathf.Lerp(0.3f, 0.2f, i / 3f);
                Part(arm, puff, i % 2 == 0 ? mid : light, new Vector3(0.03f * side * i, -0.12f - i * 0.17f, 0.03f * i), new Vector3(s, s * 1.2f, s), new Vector3(0f, R(0, 360), 0f));
            }
            Part(arm, puff, light, new Vector3(0.12f * side, -0.82f, 0.12f), new Vector3(0.26f, 0.2f, 0.24f), Vector3.zero);
            // Wisps trailing off the forearm.
            for (int i = 0; i < 2; i++)
            {
                var w = Part(arm, puff, light, new Vector3(0.14f * side, -0.45f - i * 0.2f, -0.12f), new Vector3(0.12f, 0.08f, 0.22f), new Vector3(0f, 20f * side, 0f));
                wisps.Add(w);
            }
            return arm;
        }
        var armL = Arm("Arm L", -1f);
        var armR = Arm("Arm R", 1f);

        // Mist trailing off the back.
        for (int i = 0; i < 5; i++)
        {
            var w = Part(body, puff, i % 2 == 0 ? light : mauve, new Vector3(R(-0.3f, 0.3f), R(0.1f, 0.7f), -0.35f - R(0f, 0.25f)),
                new Vector3(0.2f, 0.14f, 0.3f) * R(0.8f, 1.2f), new Vector3(R(-20, 20), R(-30, 30), 0f));
            wisps.Add(w);
        }

        var origin = Pivot(body, "Bolt Origin", new Vector3(0f, 1.35f, 0.15f));

        // Crackling static around it.
        var sparks = new GameObject("Static").AddComponent<ParticleSystem>();
        sparks.transform.SetParent(root.transform, false);
        sparks.transform.localPosition = new Vector3(0f, 1.2f, 0f);
        sparks.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = sparks.main;
        main.loop = true;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.scalingMode = ParticleSystemScalingMode.Hierarchy;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.15f, 0.35f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.2f, 0.8f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.16f);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.75f, 0.9f, 1f), new Color(0.55f, 0.65f, 1f));
        main.maxParticles = 30;
        var emission = sparks.emission;
        emission.rateOverTime = 8f;
        var shape = sparks.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.7f;
        var pr = sparks.GetComponent<ParticleSystemRenderer>();
        pr.sharedMaterial = spark;
        pr.shadowCastingMode = ShadowCastingMode.Off;
        pr.receiveShadows = false;

        var lightGo = new GameObject("Storm Glow");
        lightGo.transform.SetParent(root.transform, false);
        lightGo.transform.localPosition = new Vector3(0f, 1.5f, 0.3f);
        var glow = lightGo.AddComponent<Light>();
        glow.type = LightType.Point;
        glow.color = new Color(0.7f, 0.8f, 1f);
        glow.range = 2.5f;
        glow.intensity = 0.8f;
        glow.shadows = LightShadows.None;

        // --- Behaviour
        var tower = root.AddComponent<AirElementalTower>();
        var so = new SerializedObject(tower);
        so.FindProperty("rig").objectReferenceValue = rig;
        so.FindProperty("body").objectReferenceValue = body;
        so.FindProperty("armLeft").objectReferenceValue = armL;
        so.FindProperty("armRight").objectReferenceValue = armR;
        so.FindProperty("glow").objectReferenceValue = glow;
        so.FindProperty("boltOrigin").objectReferenceValue = origin;
        so.FindProperty("boltMaterial").objectReferenceValue = bolt;
        var rArr = so.FindProperty("tailRings");
        rArr.arraySize = rings.Count;
        for (int i = 0; i < rings.Count; i++)
            rArr.GetArrayElementAtIndex(i).objectReferenceValue = rings[i];
        var wArr = so.FindProperty("wisps");
        wArr.arraySize = wisps.Count;
        for (int i = 0; i < wisps.Count; i++)
            wArr.GetArrayElementAtIndex(i).objectReferenceValue = wisps[i];
        so.ApplyModifiedPropertiesWithoutUndo();

        root.transform.localScale = Vector3.one * ModelScale;
        var prefab = PrefabUtility.SaveAsPrefabAsset(root, TowerPrefabPath);
        Object.DestroyImmediate(root);
        return prefab;
    }

    // ---------------------------------------------------------------- shop

    private static void WireShopCard(GameObject prefab)
    {
        if (prefab == null)
            return;
        for (int s = 0; s < SceneManager.sceneCount; s++)
        {
            var scene = SceneManager.GetSceneAt(s);
            if (!scene.isLoaded)
                continue;
            bool changed = false;
            foreach (var go in scene.GetRootGameObjects())
            {
                foreach (var shop in go.GetComponentsInChildren<TowerShopPanel>(true))
                {
                    var so = new SerializedObject(shop);
                    var cards = so.FindProperty("cards");
                    for (int i = 0; i < cards.arraySize; i++)
                    {
                        var card = cards.GetArrayElementAtIndex(i);
                        if (card.FindPropertyRelative("displayName").stringValue != ShopCardName)
                            continue;
                        var slot = card.FindPropertyRelative("towerPrefab");
                        if (slot.objectReferenceValue == null)
                        {
                            slot.objectReferenceValue = prefab;
                            changed = true;
                        }
                    }
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
            }
            if (changed)
            {
                EditorSceneManager.MarkSceneDirty(scene);
                Debug.Log("Air Elemental assigned to the shop's Air card in " + scene.name + ". Save the scene to keep it.");
            }
        }
    }

    // ---------------------------------------------------------------- helpers

    private static Transform Pivot(Transform parent, string name, Vector3 localPos)
    {
        var t = new GameObject(name).transform;
        t.SetParent(parent, false);
        t.localPosition = localPos;
        return t;
    }

    private static Transform Part(Transform parent, Mesh mesh, Material mat, Vector3 localPos, Vector3 localScale, Vector3 euler)
    {
        var go = new GameObject("Puff");
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localRotation = Quaternion.Euler(euler);
        go.transform.localScale = localScale;
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var r = go.AddComponent<MeshRenderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = ShadowCastingMode.Off;
        return go.transform;
    }

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path))
            return;
        int slash = path.LastIndexOf('/');
        AssetDatabase.CreateFolder(path.Substring(0, slash), path.Substring(slash + 1));
    }
}
