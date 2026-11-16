using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

// Builds the decorative Lava Pond prefab (glowing pool, crust edge, hot spots, bubbles, jagged rock rim) from code.
// Re-run from Tools > Environment > Build Lava Pond after changing anything here.
public static class LavaPondBuilder
{
    private const string Root = "Assets/Environment/LavaPond";
    private const string PrefabPath = Root + "/LavaPond.prefab";
    private const string RockMeshDir = "Assets/Towers/EarthElemental/Meshes";
    private const string SoftTexturePath = "Assets/UI/Icons/SoftGlow.png";

    // Sized like the Forest Pond: lava ~3.1 x 2.5, rock rim brings it to ~3.8 x 3.2.
    private const float RadiusX = 1.55f;
    private const float RadiusZ = 1.25f;
    private const float LavaHeight = 0.09f;
    private const int OutlinePoints = 32;

    private static Material lava, crust, hot, rock, rockDark, scorch, ember;
    private static float[] outlineNoise;

    [MenuItem("Tools/Environment/Build Lava Pond")]
    public static void Build()
    {
        EnsureFolder("Assets/Environment");
        EnsureFolder(Root);
        BuildMaterials();

        var rng = new System.Random(4242);
        outlineNoise = new float[OutlinePoints];
        for (int i = 0; i < OutlinePoints; i++)
            outlineNoise[i] = 1f + ((float)rng.NextDouble() - 0.5f) * 0.18f;

        var lavaMesh = SaveMesh(Blob(1f, 0f), "LavaSurface");
        var crustMesh = SaveMesh(Blob(1.08f, 0f), "LavaCrust");
        var scorchMesh = SaveMesh(Blob(1.32f, 0f), "LavaScorch");

        var root = new GameObject("Lava Pond");

        Part(root.transform, "Scorched Ground", scorchMesh, scorch, new Vector3(0f, 0.015f, 0f), Vector3.one, Vector3.zero, false);
        Part(root.transform, "Crust", crustMesh, crust, new Vector3(0f, LavaHeight - 0.02f, 0f), Vector3.one, Vector3.zero, false);
        Part(root.transform, "Lava", lavaMesh, lava, new Vector3(0f, LavaHeight, 0f), Vector3.one * 0.94f, Vector3.zero, false);

        // Bright, hotter patches floating on the surface.
        var spots = new[] { new Vector3(-0.45f, 0f, 0.25f), new Vector3(0.35f, 0f, -0.2f), new Vector3(0.6f, 0f, 0.42f), new Vector3(-0.1f, 0f, -0.5f) };
        for (int i = 0; i < spots.Length; i++)
        {
            float s = 0.09f + 0.03f * i;
            Part(root.transform, "Hot Spot", lavaMesh, hot, spots[i] + Vector3.up * (LavaHeight + 0.005f),
                new Vector3(s * 0.9f, 1f, s * 0.7f), new Vector3(0f, i * 47f, 0f), false);
        }

        var rocks = LoadRockMeshes("Rock_", 6);
        var shards = LoadRockMeshes("Shard_", 4);
        AddRim(root.transform, rocks, shards);

        // Bubbles: animated by LavaPond.
        var bubbleRoot = new GameObject("Bubbles").transform;
        bubbleRoot.SetParent(root.transform, false);
        var bubbles = new List<Transform>();
        for (int i = 0; i < 5; i++)
            bubbles.Add(Part(bubbleRoot, "Bubble", rocks.Count > 0 ? rocks[i % rocks.Count] : null, hot, new Vector3(0f, LavaHeight, 0f), Vector3.zero, Vector3.zero, false));

        var lightGo = new GameObject("Lava Glow");
        lightGo.transform.SetParent(root.transform, false);
        lightGo.transform.localPosition = new Vector3(0f, 0.9f, 0f);
        var light = lightGo.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = new Color(1f, 0.45f, 0.12f);
        light.range = 3.5f;
        light.intensity = 3f;
        light.shadows = LightShadows.None;

        AddSparks(root.transform);

        var blocker = root.AddComponent<PlacementBlocker>();
        var bso = new SerializedObject(blocker);
        bso.FindProperty("kind").enumValueIndex = (int)PlacementBlocker.Kind.Lava;
        bso.FindProperty("radius").floatValue = RadiusX * 1.25f;
        // Lava-only towers (Fire Elemental) must stand well inside the lava, not on the rock rim.
        bso.FindProperty("insideMargin").floatValue = 1.05f;
        bso.ApplyModifiedPropertiesWithoutUndo();

        var pond = root.AddComponent<LavaPond>();
        var so = new SerializedObject(pond);
        so.FindProperty("glow").objectReferenceValue = light;
        var arr = so.FindProperty("bubbles");
        arr.arraySize = bubbles.Count;
        for (int i = 0; i < bubbles.Count; i++)
            arr.GetArrayElementAtIndex(i).objectReferenceValue = bubbles[i];
        so.FindProperty("surfaceExtents").vector2Value = new Vector2(RadiusX * 0.9f, RadiusZ * 0.9f);
        so.FindProperty("surfaceHeight").floatValue = LavaHeight;
        so.ApplyModifiedPropertiesWithoutUndo();

        PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        Object.DestroyImmediate(root);
        AssetDatabase.SaveAssets();
        Debug.Log("Lava Pond built at " + PrefabPath);
    }

    // ---------------------------------------------------------------- shape

    // Irregular pond outline (local XZ), scaled by 'grow'.
    private static Vector3 Outline(float angle, float grow)
    {
        float f = angle / (Mathf.PI * 2f) * OutlinePoints;
        int i0 = Mathf.FloorToInt(f) % OutlinePoints, i1 = (i0 + 1) % OutlinePoints;
        float n = Mathf.Lerp(outlineNoise[i0], outlineNoise[i1], f - Mathf.Floor(f));
        return new Vector3(Mathf.Cos(angle) * RadiusX * n * grow, 0f, Mathf.Sin(angle) * RadiusZ * n * grow);
    }

    private static Mesh Blob(float grow, float y)
    {
        var verts = new List<Vector3> { new Vector3(0f, y, 0f) };
        var tris = new List<int>();
        for (int i = 0; i < OutlinePoints; i++)
        {
            var p = Outline(i * Mathf.PI * 2f / OutlinePoints, grow);
            p.y = y;
            verts.Add(p);
        }
        for (int i = 0; i < OutlinePoints; i++)
        {
            int a = 1 + i, b = 1 + (i + 1) % OutlinePoints;
            tris.Add(0); tris.Add(b); tris.Add(a);
        }
        var mesh = new Mesh();
        mesh.SetVertices(verts);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    // Jagged ring of rock slabs leaning outward, plus a few broken chunks scattered outside.
    private static void AddRim(Transform parent, List<Mesh> rocks, List<Mesh> shards)
    {
        if (rocks.Count == 0)
            return;

        var rng = new System.Random(77);
        float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
        var rim = new GameObject("Rock Rim").transform;
        rim.SetParent(parent, false);

        const int count = 18;
        for (int i = 0; i < count; i++)
        {
            float a = i * Mathf.PI * 2f / count + R(-0.08f, 0.08f);
            var p = Outline(a, 1.12f);
            float yaw = -a * Mathf.Rad2Deg + 90f;
            bool tall = i % 4 == 1 || i % 7 == 3;
            float h = tall ? R(0.45f, 0.7f) : R(0.22f, 0.4f);
            var mesh = tall && shards.Count > 0 ? shards[i % shards.Count] : rocks[i % rocks.Count];
            var mat = i % 3 == 0 ? rockDark : rock;
            // Lean outward a little, like the rim was pushed up by the lava.
            Part(rim, "Slab", mesh, mat, new Vector3(p.x, h * 0.35f, p.z),
                new Vector3(R(0.32f, 0.5f), h, R(0.22f, 0.34f)), new Vector3(R(-12f, -2f), yaw, R(-18f, 18f)), true);
        }

        for (int i = 0; i < 6; i++)
        {
            float a = R(0f, Mathf.PI * 2f);
            var p = Outline(a, R(1.3f, 1.5f));
            float s = R(0.1f, 0.2f);
            Part(rim, "Broken Chunk", rocks[(i + 2) % rocks.Count], i % 2 == 0 ? rock : rockDark, new Vector3(p.x, s * 0.4f, p.z),
                new Vector3(s * 1.3f, s, s), new Vector3(R(0, 360), R(0, 360), R(0, 360)), true);
        }
    }

    private static void AddSparks(Transform parent)
    {
        var go = new GameObject("Sparks");
        go.transform.SetParent(parent, false);
        go.transform.localPosition = new Vector3(0f, LavaHeight, 0f);
        go.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.loop = true;
        main.prewarm = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(1.2f, 2.2f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.4f, 0.9f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.1f);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.8f, 0.3f), new Color(1f, 0.4f, 0.08f));
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.scalingMode = ParticleSystemScalingMode.Hierarchy;
        main.maxParticles = 30;

        var emission = ps.emission;
        emission.rateOverTime = 6f;

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(RadiusX * 1.4f, RadiusZ * 1.4f, 0.05f);

        var noise = ps.noise;
        noise.enabled = true;
        noise.strength = 0.25f;
        noise.frequency = 0.8f;

        var col = ps.colorOverLifetime;
        col.enabled = true;
        var g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(new Color(1f, 0.9f, 0.5f), 0f), new GradientColorKey(new Color(1f, 0.3f, 0.05f), 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0f, 1f) });
        col.color = g;

        var r = go.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = ember;
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;
    }

    // ---------------------------------------------------------------- materials

    private static void BuildMaterials()
    {
        lava = Lit("Lava", new Color(1f, 0.42f, 0.06f), 0.7f, new Color(2.2f, 0.62f, 0.06f));
        crust = Lit("LavaCrust", new Color(0.75f, 0.2f, 0.04f), 0.3f, new Color(0.9f, 0.16f, 0.02f));
        hot = Lit("LavaHot", new Color(1f, 0.82f, 0.3f), 0.8f, new Color(2.6f, 1.7f, 0.4f));
        rock = Lit("LavaRock", new Color(0.36f, 0.18f, 0.19f), 0.1f, Color.black);
        rockDark = Lit("LavaRockDark", new Color(0.22f, 0.11f, 0.13f), 0.1f, Color.black);
        scorch = Lit("ScorchedGround", new Color(0.2f, 0.13f, 0.11f), 0.05f, Color.black);

        ember = LoadOrCreate("LavaSpark", "Universal Render Pipeline/Particles/Unlit");
        ember.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(SoftTexturePath));
        ember.SetColor("_BaseColor", Color.white);
        ember.SetFloat("_Surface", 1f);
        ember.SetFloat("_Blend", 2f);
        ember.SetOverrideTag("RenderType", "Transparent");
        ember.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
        ember.SetInt("_DstBlend", (int)BlendMode.One);
        ember.SetInt("_ZWrite", 0);
        ember.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        ember.renderQueue = (int)RenderQueue.Transparent;

        foreach (var m in new[] { lava, crust, hot, rock, rockDark, scorch, ember })
            EditorUtility.SetDirty(m);
    }

    private static Material Lit(string name, Color color, float smoothness, Color emission)
    {
        var mat = LoadOrCreate(name, "Universal Render Pipeline/Lit");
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
        return mat;
    }

    private static Material LoadOrCreate(string name, string shader)
    {
        string path = Root + "/" + name + ".mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(Shader.Find(shader));
            AssetDatabase.CreateAsset(mat, path);
        }
        return mat;
    }

    // ---------------------------------------------------------------- helpers

    private static List<Mesh> LoadRockMeshes(string prefix, int count)
    {
        var list = new List<Mesh>();
        for (int i = 0; i < count; i++)
        {
            var m = AssetDatabase.LoadAssetAtPath<Mesh>(RockMeshDir + "/" + prefix + i + ".asset");
            if (m != null) list.Add(m);
        }
        return list;
    }

    private static Transform Part(Transform parent, string name, Mesh mesh, Material mat, Vector3 pos, Vector3 scale, Vector3 euler, bool castShadows)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localRotation = Quaternion.Euler(euler);
        go.transform.localScale = scale;
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var r = go.AddComponent<MeshRenderer>();
        r.sharedMaterial = mat;
        if (!castShadows)
            r.shadowCastingMode = ShadowCastingMode.Off;
        return go.transform;
    }

    private static Mesh SaveMesh(Mesh mesh, string name)
    {
        string path = Root + "/" + name + ".asset";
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

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path))
            return;
        int slash = path.LastIndexOf('/');
        AssetDatabase.CreateFolder(path.Substring(0, slash), path.Substring(slash + 1));
    }
}
