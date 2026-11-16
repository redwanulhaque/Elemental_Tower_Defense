using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

// Builds the Fire Elemental tower prefab (molten-rock body, flickering flames, lava glob, lava pool and burn effect) from code,
// then hooks it up to the shop's "Fire" card in the open scene.
// Re-run from Tools > Towers > Build Fire Elemental after changing anything here. It also builds itself once automatically
// if the prefab doesn't exist yet.
[InitializeOnLoad]
public static class FireElementalBuilder
{
    private const string Root = "Assets/Towers/FireElemental";
    private const string MeshDir = Root + "/Meshes";
    private const string MatDir = Root + "/Materials";
    private const string TowerPrefabPath = Root + "/FireElemental.prefab";
    private const string GlobPrefabPath = Root + "/LavaGlob.prefab";
    private const string PuddlePrefabPath = Root + "/LavaPuddle.prefab";
    private const string BurnPrefabPath = Root + "/BurningEffect.prefab";

    // Shared assets made by the Earth Elemental and Lava Pond builders.
    private const string RockMeshDir = "Assets/Towers/EarthElemental/Meshes";
    private const string LavaDir = "Assets/Environment/LavaPond";
    private const string SoftTexturePath = "Assets/UI/Icons/SoftGlow.png";

    private const string ShopCardName = "Fire";
    private const float ModelScale = 0.65f;
    private const float PuddleRadius = 0.7f;

    private static List<Mesh> rocks;
    private static List<Mesh> shards;
    private static Mesh blob;
    private static Material crust, magmaRock, magmaCore, flameOuter, flameCore, fireParticle;
    private static Material lava, lavaHot, lavaCrust;

    static FireElementalBuilder()
    {
        EditorApplication.delayCall += BuildIfMissing;
    }

    private static void BuildIfMissing()
    {
        if (Application.isBatchMode || EditorApplication.isPlayingOrWillChangePlaymode)
            return;
        if (AssetDatabase.LoadAssetAtPath<GameObject>(TowerPrefabPath) != null)
            return;
        if (AssetDatabase.LoadAssetAtPath<Mesh>(RockMeshDir + "/Rock_0.asset") == null)
            return; // Earth Elemental meshes not imported yet; the menu item will report it properly.
        Build();
    }

    [MenuItem("Tools/Towers/Build Fire Elemental")]
    public static void Build()
    {
        rocks = LoadMeshes("Rock_", 6);
        shards = LoadMeshes("Shard_", 4);
        if (rocks.Count < 6 || shards.Count < 4)
        {
            Debug.LogError("Fire Elemental needs the Earth Elemental rock meshes. Run Tools > Towers > Build Earth Elemental first.");
            return;
        }

        EnsureFolder("Assets/Towers");
        EnsureFolder(Root);
        EnsureFolder(MeshDir);
        EnsureFolder(MatDir);

        blob = SaveMesh(MakeBlob(1234), "LavaBlob");
        BuildMaterials();

        var burnFx = BuildBurnEffectPrefab();
        var puddle = BuildPuddlePrefab();
        var glob = BuildGlobPrefab();
        var tower = BuildTowerPrefab(glob, puddle, burnFx);

        AssetDatabase.SaveAssets();
        WireShopCard(tower);
        Debug.Log("Fire Elemental built at " + TowerPrefabPath);
    }

    // ---------------------------------------------------------------- meshes

    private static List<Mesh> LoadMeshes(string prefix, int count)
    {
        var list = new List<Mesh>();
        for (int i = 0; i < count; i++)
        {
            var m = AssetDatabase.LoadAssetAtPath<Mesh>(RockMeshDir + "/" + prefix + i + ".asset");
            if (m != null) list.Add(m);
        }
        return list;
    }

    // Flat irregular disc of radius ~1, for lava pools and the swirl at the elemental's feet.
    private static Mesh MakeBlob(int seed)
    {
        const int points = 28;
        var rng = new System.Random(seed);
        var verts = new List<Vector3> { Vector3.zero };
        var tris = new List<int>();
        for (int i = 0; i < points; i++)
        {
            float a = i * Mathf.PI * 2f / points;
            float r = 1f + ((float)rng.NextDouble() - 0.5f) * 0.22f;
            verts.Add(new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r));
        }
        for (int i = 0; i < points; i++)
        {
            tris.Add(0);
            tris.Add(1 + (i + 1) % points);
            tris.Add(1 + i);
        }
        var mesh = new Mesh();
        mesh.SetVertices(verts);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    private static Mesh SaveMesh(Mesh mesh, string name)
    {
        string path = MeshDir + "/" + name + ".asset";
        var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        mesh.name = name;
        if (existing != null)
        {
            existing.Clear();
            EditorUtility.CopySerialized(mesh, existing);
            Object.DestroyImmediate(mesh);
            return existing;
        }
        AssetDatabase.CreateAsset(mesh, path);
        return mesh;
    }

    // ---------------------------------------------------------------- materials

    private static void BuildMaterials()
    {
        crust = Lit("MagmaCrust", new Color(0.26f, 0.08f, 0.05f), 0.15f, new Color(0.25f, 0.04f, 0f));
        magmaRock = Lit("MagmaRock", new Color(0.62f, 0.2f, 0.07f), 0.25f, new Color(0.9f, 0.22f, 0.02f));
        magmaCore = Lit("MagmaCore", new Color(1f, 0.6f, 0.2f), 0.6f, new Color(3.2f, 1.25f, 0.18f));
        flameOuter = Lit("FlameOuter", new Color(1f, 0.4f, 0.06f), 0.5f, new Color(3f, 0.85f, 0.06f));
        flameCore = Lit("FlameCore", new Color(1f, 0.9f, 0.5f), 0.5f, new Color(4f, 2.8f, 0.9f));

        fireParticle = LoadOrCreate(MatDir + "/FireParticle.mat", "Universal Render Pipeline/Particles/Unlit");
        fireParticle.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(SoftTexturePath));
        fireParticle.SetColor("_BaseColor", Color.white);
        fireParticle.SetFloat("_Surface", 1f);
        fireParticle.SetFloat("_Blend", 2f); // additive
        fireParticle.SetOverrideTag("RenderType", "Transparent");
        fireParticle.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
        fireParticle.SetInt("_DstBlend", (int)BlendMode.One);
        fireParticle.SetInt("_ZWrite", 0);
        fireParticle.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        fireParticle.renderQueue = (int)RenderQueue.Transparent;
        EditorUtility.SetDirty(fireParticle);

        // The pools on the road use the Lava Pond's materials so they look like the same lava.
        lava = AssetDatabase.LoadAssetAtPath<Material>(LavaDir + "/Lava.mat") ?? magmaRock;
        lavaHot = AssetDatabase.LoadAssetAtPath<Material>(LavaDir + "/LavaHot.mat") ?? magmaCore;
        lavaCrust = AssetDatabase.LoadAssetAtPath<Material>(LavaDir + "/LavaCrust.mat") ?? crust;
    }

    private static Material Lit(string name, Color color, float smoothness, Color emission)
    {
        var mat = LoadOrCreate(MatDir + "/" + name + ".mat", "Universal Render Pipeline/Lit");
        mat.SetColor("_BaseColor", color);
        mat.SetFloat("_Smoothness", smoothness);
        mat.SetFloat("_Metallic", 0f);
        mat.enableInstancing = true;
        mat.EnableKeyword("_EMISSION");
        mat.SetColor("_EmissionColor", emission);
        mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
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

    // ---------------------------------------------------------------- small prefabs

    private static GameObject BuildBurnEffectPrefab()
    {
        var go = new GameObject("Burning Effect");
        Fire(go.transform, "Flames", Vector3.zero, 0.28f, 26f, new Vector2(0.18f, 0.34f), new Vector2(0.5f, 1.1f), new Vector2(0.3f, 0.55f));
        var prefab = PrefabUtility.SaveAsPrefabAsset(go, BurnPrefabPath);
        Object.DestroyImmediate(go);
        return prefab;
    }

    private static LavaPuddle BuildPuddlePrefab()
    {
        var go = new GameObject("Lava Puddle");

        var visual = new GameObject("Visual").transform;
        visual.SetParent(go.transform, false);
        visual.localScale = new Vector3(PuddleRadius, 1f, PuddleRadius);
        Part(visual, "Crust", blob, lavaCrust, new Vector3(0f, 0f, 0f), new Vector3(1.12f, 1f, 1.12f), Vector3.zero, false);
        Part(visual, "Lava", blob, lava, new Vector3(0f, 0.008f, 0f), Vector3.one, new Vector3(0f, 40f, 0f), false);
        var spots = new[] { new Vector3(-0.35f, 0f, 0.2f), new Vector3(0.3f, 0f, -0.25f), new Vector3(0.1f, 0f, 0.45f) };
        for (int i = 0; i < spots.Length; i++)
            Part(visual, "Hot Spot", blob, lavaHot, spots[i] + Vector3.up * 0.014f, new Vector3(0.22f + i * 0.05f, 1f, 0.16f + i * 0.04f), new Vector3(0f, i * 60f, 0f), false);

        // A splash when the glob lands, then a few embers rising off the pool.
        var splash = Particles(go.transform, "Splash", new Vector3(0f, 0.05f, 0f), Quaternion.Euler(-90f, 0f, 0f));
        var main = splash.main;
        main.loop = false;
        main.duration = 0.3f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.8f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(1.5f, 3f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.16f);
        main.gravityModifier = 0.9f;
        main.maxParticles = 24;
        var emission = splash.emission;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)16) });
        var shape = splash.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 50f;
        shape.radius = 0.2f;
        FireColors(splash);

        var embers = Particles(go.transform, "Embers", new Vector3(0f, 0.05f, 0f), Quaternion.Euler(-90f, 0f, 0f));
        main = embers.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.4f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.3f, 0.7f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.08f);
        main.maxParticles = 20;
        emission = embers.emission;
        emission.rateOverTime = 5f;
        shape = embers.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = PuddleRadius * 0.8f;
        FireColors(embers);

        var puddle = go.AddComponent<LavaPuddle>();
        var so = new SerializedObject(puddle);
        so.FindProperty("visual").objectReferenceValue = visual;
        so.FindProperty("radius").floatValue = PuddleRadius;
        so.ApplyModifiedPropertiesWithoutUndo();

        var prefab = PrefabUtility.SaveAsPrefabAsset(go, PuddlePrefabPath);
        Object.DestroyImmediate(go);
        return prefab.GetComponent<LavaPuddle>();
    }

    private static LavaGlobProjectile BuildGlobPrefab()
    {
        var go = new GameObject("Lava Glob");
        var visual = Part(go.transform, "Visual", rocks[2], magmaCore, Vector3.zero, Vector3.one, Vector3.zero, false);
        Part(visual, "Crust A", rocks[4], crust, new Vector3(0.25f, 0.2f, 0f), new Vector3(0.5f, 0.35f, 0.5f), new Vector3(0, 30, 20), false);
        Part(visual, "Crust B", rocks[1], crust, new Vector3(-0.2f, -0.25f, 0.1f), new Vector3(0.45f, 0.3f, 0.45f), new Vector3(10, 0, -25), false);

        var trail = Fire(go.transform, "Trail", Vector3.zero, 0.3f, 45f, new Vector2(0.9f, 1.5f), new Vector2(0.1f, 0.4f), new Vector2(0.2f, 0.35f));

        var proj = go.AddComponent<LavaGlobProjectile>();
        var so = new SerializedObject(proj);
        so.FindProperty("visual").objectReferenceValue = visual;
        so.FindProperty("trail").objectReferenceValue = trail;
        so.ApplyModifiedPropertiesWithoutUndo();

        var prefab = PrefabUtility.SaveAsPrefabAsset(go, GlobPrefabPath);
        Object.DestroyImmediate(go);
        return prefab.GetComponent<LavaGlobProjectile>();
    }

    // ---------------------------------------------------------------- the elemental

    private static GameObject BuildTowerPrefab(LavaGlobProjectile glob, LavaPuddle puddle, GameObject burnFx)
    {
        var root = new GameObject("Fire Elemental");
        var rng = new System.Random(11);
        float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
        var flames = new List<Transform>();

        // Flame tongue: pivot at its base so flickering stretches it upward. An inner, hotter core sits inside.
        Transform Flame(Transform parent, Vector3 pos, float height, float width, Vector3 euler)
        {
            var pivot = Pivot(parent, "Flame", pos);
            pivot.localRotation = Quaternion.Euler(euler);
            pivot.localScale = new Vector3(width, height, width);
            var mesh = shards[flames.Count % shards.Count];
            Part(pivot, "Outer", mesh, flameOuter, new Vector3(0f, 0.5f, 0f), Vector3.one, new Vector3(0f, R(0, 360), 0f), false);
            Part(pivot, "Core", mesh, flameCore, new Vector3(0f, 0.38f, 0f), new Vector3(0.55f, 0.7f, 0.55f), new Vector3(0f, R(0, 360), 0f), false);
            flames.Add(pivot);
            return pivot;
        }

        // --- Swirling lava at its feet, where it rises out of the pond.
        var baseRoot = new GameObject("Base").transform;
        baseRoot.SetParent(root.transform, false);
        Part(baseRoot, "Crust Ring", blob, lavaCrust, new Vector3(0f, 0.15f, 0f), new Vector3(0.95f, 1f, 0.85f), Vector3.zero, false);
        Part(baseRoot, "Molten Swirl", blob, lavaHot, new Vector3(0f, 0.17f, 0f), new Vector3(0.7f, 1f, 0.62f), new Vector3(0f, 70f, 0f), false);
        for (int i = 0; i < 6; i++)
        {
            float a = i / 6f * Mathf.PI * 2f + R(-0.2f, 0.2f);
            float r = R(0.7f, 0.85f);
            Part(baseRoot, "Cooling Chunk", rocks[i % rocks.Count], crust, new Vector3(Mathf.Cos(a) * r, 0.16f, Mathf.Sin(a) * r),
                new Vector3(R(0.18f, 0.3f), R(0.08f, 0.14f), R(0.16f, 0.26f)), new Vector3(R(-10, 10), R(0, 360), R(-10, 10)), true);
        }

        // --- Rig: everything that turns to face the target.
        var rig = new GameObject("Rig").transform;
        rig.SetParent(root.transform, false);

        // Legs: thick and bowed, feet sunk into the lava.
        foreach (float side in new[] { -1f, 1f })
        {
            var leg = Pivot(rig, side < 0 ? "Leg L" : "Leg R", new Vector3(0.4f * side, 0.82f, -0.05f));
            leg.localRotation = Quaternion.Euler(0f, 0f, 8f * side);
            Part(leg, "Thigh", rocks[1], magmaRock, new Vector3(0f, -0.16f, 0f), new Vector3(0.5f, 0.55f, 0.5f), new Vector3(0, 20 * side, 6 * side), true);
            Part(leg, "Knee Glow", rocks[3], magmaCore, new Vector3(0.02f * side, -0.36f, 0.06f), new Vector3(0.36f, 0.14f, 0.36f), Vector3.zero, false);
            Part(leg, "Shin", rocks[3], crust, new Vector3(0.03f * side, -0.5f, 0.03f), new Vector3(0.46f, 0.42f, 0.46f), new Vector3(0, -15 * side, 0), true);
            Part(leg, "Foot", rocks[5], crust, new Vector3(0.05f * side, -0.68f, 0.1f), new Vector3(0.54f, 0.22f, 0.62f), new Vector3(0, 10 * side, 0), true);
            Flame(leg, new Vector3(0.18f * side, -0.12f, -0.1f), 0.3f, 0.12f, new Vector3(-20f, 0f, -25f * side));
        }

        // Body pivots at the hips; hunched forward and menacing.
        var body = Pivot(rig, "Body", new Vector3(0f, 0.82f, 0f));
        body.localRotation = Quaternion.Euler(16f, 0f, 0f);

        Part(body, "Pelvis", rocks[2], crust, new Vector3(0f, 0.1f, 0f), new Vector3(0.75f, 0.4f, 0.55f), new Vector3(0, 25, 0), true);
        // Molten core: shows through the gaps between the crust plates like the cracks in cooling lava.
        Part(body, "Molten Core", rocks[0], magmaCore, new Vector3(0f, 0.62f, 0f), new Vector3(1.12f, 0.95f, 0.8f), new Vector3(5, 10, 0), false);

        // Crust plates leave a glowing V down the middle of the chest.
        var plates = new (Vector3 p, Vector3 s, Vector3 r, Material m)[]
        {
            (new Vector3(-0.32f, 0.82f, 0.3f), new Vector3(0.48f, 0.44f, 0.26f), new Vector3(-10, 22, 10), magmaRock),
            (new Vector3(0.33f, 0.83f, 0.3f), new Vector3(0.5f, 0.42f, 0.26f), new Vector3(-8, -20, -8), magmaRock),
            (new Vector3(-0.26f, 0.42f, 0.3f), new Vector3(0.36f, 0.34f, 0.24f), new Vector3(6, 14, 18), crust),
            (new Vector3(0.27f, 0.41f, 0.3f), new Vector3(0.36f, 0.32f, 0.24f), new Vector3(4, -12, -16), crust),
            (new Vector3(-0.42f, 0.6f, 0.08f), new Vector3(0.32f, 0.5f, 0.5f), new Vector3(0, 0, 12), crust),
            (new Vector3(0.43f, 0.6f, 0.08f), new Vector3(0.32f, 0.5f, 0.5f), new Vector3(0, 0, -12), crust),
            (new Vector3(-0.22f, 0.7f, -0.32f), new Vector3(0.5f, 0.6f, 0.26f), new Vector3(10, 15, 5), crust),
            (new Vector3(0.24f, 0.72f, -0.32f), new Vector3(0.5f, 0.58f, 0.26f), new Vector3(8, -15, -5), magmaRock),
            (new Vector3(0f, 0.12f, 0.22f), new Vector3(0.36f, 0.22f, 0.22f), new Vector3(0, 0, 4), magmaRock),
        };
        for (int i = 0; i < plates.Length; i++)
            Part(body, "Plate", rocks[(i + 1) % rocks.Count], plates[i].m, plates[i].p, plates[i].s, plates[i].r, true);

        // Head: sunk low between the shoulders, glowing eyes and mouth, crowned with fire.
        var head = Pivot(body, "Head", new Vector3(0f, 1.02f, 0.38f));
        Part(head, "Skull", rocks[4], crust, Vector3.zero, new Vector3(0.42f, 0.36f, 0.4f), new Vector3(0, 15, 0), true);
        Part(head, "Jaw", rocks[1], magmaRock, new Vector3(0f, -0.13f, 0.05f), new Vector3(0.34f, 0.16f, 0.3f), new Vector3(10, 0, 0), true);
        Part(head, "Mouth", rocks[0], magmaCore, new Vector3(0f, -0.07f, 0.17f), new Vector3(0.2f, 0.05f, 0.06f), Vector3.zero, false);
        Part(head, "Brow", shards[0], crust, new Vector3(0f, 0.09f, 0.16f), new Vector3(0.16f, 0.48f, 0.14f), new Vector3(0, 0, 90), true);
        Part(head, "Eye L", rocks[0], flameCore, new Vector3(-0.09f, 0.03f, 0.19f), new Vector3(0.09f, 0.05f, 0.05f), new Vector3(0, 0, -12), false);
        Part(head, "Eye R", rocks[1], flameCore, new Vector3(0.09f, 0.03f, 0.19f), new Vector3(0.09f, 0.05f, 0.05f), new Vector3(0, 0, 12), false);

        // Fire crown sweeping up and back from the head: the silhouette's signature.
        for (int i = 0; i < 7; i++)
        {
            float u = i / 6f * 2f - 1f;
            float h = Mathf.Lerp(1.05f, 0.55f, Mathf.Abs(u)) * R(0.85f, 1.1f);
            Flame(head, new Vector3(u * 0.17f, 0.12f, R(-0.1f, 0.04f)), h, h * 0.36f, new Vector3(-28f - Mathf.Abs(u) * 8f + R(-6, 6), 0f, -u * 30f));
        }
        Fire(head, "Head Fire", new Vector3(0f, 0.25f, -0.05f), 0.18f, 22f, new Vector2(0.3f, 0.55f), new Vector2(0.8f, 1.4f), new Vector2(0.4f, 0.75f));

        // Shoulders: big molten rocks with flames licking off them.
        foreach (float side in new[] { -1f, 1f })
        {
            var p = new Vector3(0.75f * side, 1.0f, 0.04f);
            Part(body, "Shoulder", rocks[side > 0 ? 5 : 2], magmaRock, p, new Vector3(0.56f, 0.5f, 0.56f), new Vector3(10, 40 * side, 15 * side), true);
            Part(body, "Shoulder Crack", rocks[3], magmaCore, p + new Vector3(0.05f * side, -0.05f, 0.18f), new Vector3(0.3f, 0.1f, 0.2f), new Vector3(0, 30 * side, 0), false);
            for (int k = 0; k < 3; k++)
                Flame(body, p + new Vector3(R(-0.12f, 0.12f), 0.18f, R(-0.15f, 0.05f)), R(0.45f, 0.75f), 0.2f, new Vector3(-25f + R(-8, 8), 0f, -side * R(5f, 25f)));
        }
        Fire(body, "Back Fire", new Vector3(0f, 1.0f, -0.2f), 0.45f, 18f, new Vector2(0.3f, 0.5f), new Vector2(0.6f, 1.1f), new Vector2(0.35f, 0.6f));

        // Long arms ending in big clawed hands. The right arm flings the lava.
        Transform Arm(string name, float side, float bulk)
        {
            var arm = Pivot(body, name, new Vector3(0.95f * side, 0.93f, 0.06f));
            Part(arm, "Upper", rocks[side > 0 ? 2 : 1], magmaRock, new Vector3(0.08f * side, -0.32f, 0f), new Vector3(0.4f, 0.54f, 0.4f) * bulk, new Vector3(0, 20 * side, -5 * side), true);
            Part(arm, "Elbow Glow", rocks[3], magmaCore, new Vector3(0.1f * side, -0.56f, 0.04f), new Vector3(0.32f, 0.12f, 0.32f) * bulk, Vector3.zero, false);
            Part(arm, "Forearm", rocks[5], crust, new Vector3(0.12f * side, -0.76f, 0.06f), new Vector3(0.48f, 0.5f, 0.48f) * bulk, new Vector3(-6, 25 * side, 0), true);
            Part(arm, "Hand", rocks[1], magmaRock, new Vector3(0.14f * side, -1.1f, 0.1f), new Vector3(0.58f, 0.42f, 0.54f) * bulk, new Vector3(0, -20 * side, 0), true);
            // Claws curl down and forward.
            for (int c = 0; c < 4; c++)
            {
                float x = (c - 1.5f) * 0.13f * bulk;
                Part(arm, "Claw", shards[c % shards.Count], crust, new Vector3(0.14f * side + x, -1.38f, 0.22f),
                    new Vector3(0.09f, 0.34f, 0.09f) * bulk, new Vector3(150f + R(-10, 10), 0f, x * 60f), true);
            }
            Flame(arm, new Vector3(0.2f * side, -0.7f, -0.12f), 0.4f, 0.15f, new Vector3(-30f, 0f, -20f * side));
            Flame(arm, new Vector3(0.05f * side, -0.3f, -0.12f), 0.3f, 0.12f, new Vector3(-30f, 0f, -15f * side));
            Fire(arm, "Hand Fire", new Vector3(0.14f * side, -1.15f, 0.1f), 0.2f, 10f, new Vector2(0.2f, 0.35f), new Vector2(0.5f, 0.9f), new Vector2(0.3f, 0.5f));
            return arm;
        }
        var armL = Arm("Arm L", -1f, 1f);
        var armR = Arm("Arm R", 1f, 1.12f);

        // The glob it is about to throw, swelling in the right hand during the wind-up.
        var held = Part(armR, "Held Glob", rocks[2], magmaCore, new Vector3(0.16f, -1.5f, 0.14f), Vector3.one * 0.42f, new Vector3(20, 40, 0), false);
        Part(held, "Crust", rocks[4], crust, new Vector3(0.25f, 0.2f, 0f), new Vector3(0.5f, 0.35f, 0.5f), new Vector3(0, 30, 20), false);

        // Warm light it throws on the pond and the ground around it.
        var lightGo = new GameObject("Fire Glow");
        lightGo.transform.SetParent(root.transform, false);
        lightGo.transform.localPosition = new Vector3(0f, 1.7f, 0.3f);
        var light = lightGo.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = new Color(1f, 0.5f, 0.15f);
        light.range = 4f;
        light.intensity = 2.5f;
        light.shadows = LightShadows.None;

        var embers = Particles(root.transform, "Embers", new Vector3(0f, 1.2f, 0f), Quaternion.Euler(-90f, 0f, 0f));
        var main = embers.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(1f, 1.8f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.4f, 0.9f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.1f);
        main.maxParticles = 30;
        var emission = embers.emission;
        emission.rateOverTime = 7f;
        var shape = embers.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.9f;
        FireColors(embers);

        // --- Behaviour
        var tower = root.AddComponent<FireElementalTower>();
        var so = new SerializedObject(tower);
        so.FindProperty("globPrefab").objectReferenceValue = glob;
        so.FindProperty("puddlePrefab").objectReferenceValue = puddle;
        so.FindProperty("burnEffectPrefab").objectReferenceValue = burnFx;
        so.FindProperty("rig").objectReferenceValue = rig;
        so.FindProperty("body").objectReferenceValue = body;
        so.FindProperty("throwArm").objectReferenceValue = armR;
        so.FindProperty("otherArm").objectReferenceValue = armL;
        so.FindProperty("heldGlob").objectReferenceValue = held;
        so.FindProperty("glow").objectReferenceValue = light;
        var arr = so.FindProperty("flames");
        arr.arraySize = flames.Count;
        for (int i = 0; i < flames.Count; i++)
            arr.GetArrayElementAtIndex(i).objectReferenceValue = flames[i];
        so.ApplyModifiedPropertiesWithoutUndo();

        // Modelled at ~2.8 units tall (with flames); shrink to match the Earth Elemental.
        root.transform.localScale = Vector3.one * ModelScale;

        var prefab = PrefabUtility.SaveAsPrefabAsset(root, TowerPrefabPath);
        Object.DestroyImmediate(root);
        return prefab;
    }

    // ---------------------------------------------------------------- shop

    // Points the shop's "Fire" card at the new prefab in every open scene that has a shop.
    private static void WireShopCard(GameObject prefab)
    {
        for (int s = 0; s < SceneManager.sceneCount; s++)
        {
            var scene = SceneManager.GetSceneAt(s);
            if (!scene.isLoaded)
                continue;

            bool wasDirty = scene.isDirty;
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
                        if (slot.objectReferenceValue == prefab)
                            continue;
                        slot.objectReferenceValue = prefab;
                        changed = true;
                    }
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
            }

            if (!changed)
                continue;
            EditorSceneManager.MarkSceneDirty(scene);
            // Only save when nothing else was pending, so we never commit someone's unsaved edits for them.
            if (!wasDirty && !string.IsNullOrEmpty(scene.path))
                EditorSceneManager.SaveScene(scene);
            Debug.Log("Fire Elemental assigned to the shop's Fire card in " + scene.name + (wasDirty ? " (save the scene to keep it)." : "."));
        }
    }

    // ---------------------------------------------------------------- particles

    private static ParticleSystem Particles(Transform parent, string name, Vector3 localPos, Quaternion localRot)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localRotation = localRot;
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.loop = true;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.scalingMode = ParticleSystemScalingMode.Hierarchy;
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.85f, 0.4f), new Color(1f, 0.45f, 0.1f));

        var r = go.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = fireParticle;
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;
        return ps;
    }

    // Rising tongues of fire: an upward cone in world space, so the flames trail when the parent moves.
    private static ParticleSystem Fire(Transform parent, string name, Vector3 localPos, float radius, float rate,
        Vector2 size, Vector2 speed, Vector2 lifetime)
    {
        // Point the cone straight up in world terms, whatever the parent's rotation.
        var ps = Particles(parent, name, localPos, Quaternion.identity);
        ps.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);

        var main = ps.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(lifetime.x, lifetime.y);
        main.startSpeed = new ParticleSystem.MinMaxCurve(speed.x, speed.y);
        main.startSize = new ParticleSystem.MinMaxCurve(size.x, size.y);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.gravityModifier = -0.15f;
        main.maxParticles = 80;

        var emission = ps.emission;
        emission.rateOverTime = rate;

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 12f;
        shape.radius = radius;

        var noise = ps.noise;
        noise.enabled = true;
        noise.strength = 0.3f;
        noise.frequency = 1.5f;

        var sizeOverLife = ps.sizeOverLifetime;
        sizeOverLife.enabled = true;
        sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.6f), new Keyframe(0.25f, 1f), new Keyframe(1f, 0.1f)));

        FireColors(ps);
        return ps;
    }

    private static void FireColors(ParticleSystem ps)
    {
        var col = ps.colorOverLifetime;
        col.enabled = true;
        var g = new Gradient();
        g.SetKeys(
            new[]
            {
                new GradientColorKey(new Color(1f, 0.95f, 0.6f), 0f),
                new GradientColorKey(new Color(1f, 0.55f, 0.1f), 0.35f),
                new GradientColorKey(new Color(0.8f, 0.15f, 0.03f), 1f),
            },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.1f), new GradientAlphaKey(0.6f, 0.6f), new GradientAlphaKey(0f, 1f) });
        col.color = g;
    }

    // ---------------------------------------------------------------- helpers

    private static Transform Pivot(Transform parent, string name, Vector3 localPos)
    {
        var t = new GameObject(name).transform;
        t.SetParent(parent, false);
        t.localPosition = localPos;
        return t;
    }

    private static Transform Part(Transform parent, string name, Mesh mesh, Material mat, Vector3 localPos, Vector3 localScale, Vector3 euler, bool castShadows)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localRotation = Quaternion.Euler(euler);
        go.transform.localScale = localScale;
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var r = go.AddComponent<MeshRenderer>();
        r.sharedMaterial = mat;
        if (!castShadows)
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
