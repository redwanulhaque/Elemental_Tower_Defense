using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// Builds the Earth Elemental tower prefab (meshes, materials, rig) from code.
// Re-run from Tools > Towers > Build Earth Elemental after changing anything here.
public static class EarthElementalBuilder
{
    private const string Root = "Assets/Towers/EarthElemental";
    private const string MeshDir = Root + "/Meshes";
    private const string MatDir = Root + "/Materials";
    private const string TowerPrefabPath = Root + "/EarthElemental.prefab";
    private const string BoulderPrefabPath = Root + "/Boulder.prefab";

    private const float ModelScale = 0.65f;
    private const int RockVariants = 6;
    private const int ShardVariants = 4;

    private static Mesh[] rocks;
    private static Mesh[] shards;
    private static Material stone, stoneDark, mossStone, moss, runeGlow, soil;

    [MenuItem("Tools/Towers/Build Earth Elemental")]
    public static void Build()
    {
        EnsureFolder("Assets/Towers");
        EnsureFolder(Root);
        EnsureFolder(MeshDir);
        EnsureFolder(MatDir);

        BuildMeshes();
        BuildMaterials();
        var boulder = BuildBoulderPrefab();
        BuildTowerPrefab(boulder);

        AssetDatabase.SaveAssets();
        Debug.Log("Earth Elemental built at " + TowerPrefabPath);
    }

    // ---------------------------------------------------------------- meshes

    private static void BuildMeshes()
    {
        rocks = new Mesh[RockVariants];
        for (int i = 0; i < RockVariants; i++)
            rocks[i] = SaveMesh(MakeRock(100 + i, 0f), "Rock_" + i);

        shards = new Mesh[ShardVariants];
        for (int i = 0; i < ShardVariants; i++)
            shards[i] = SaveMesh(MakeRock(200 + i, 0.8f), "Shard_" + i);
    }

    private static Mesh SaveMesh(Mesh mesh, string name)
    {
        string path = MeshDir + "/" + name + ".asset";
        var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (existing != null)
        {
            existing.Clear();
            EditorUtility.CopySerialized(mesh, existing);
            existing.name = name;
            Object.DestroyImmediate(mesh);
            return existing;
        }
        mesh.name = name;
        AssetDatabase.CreateAsset(mesh, path);
        return mesh;
    }

    // A chiseled, flat-shaded stone: a subdivided icosahedron with radial noise,
    // then sliced by a few random planes so it gets broad flat faces like cut rock.
    // taper > 0 narrows the top into a shard.
    private static Mesh MakeRock(int seed, float taper)
    {
        var rng = new System.Random(seed);
        float R() => (float)rng.NextDouble();

        var verts = new List<Vector3>();
        var tris = new List<int>();
        Icosphere(verts, tris);

        for (int i = 0; i < verts.Count; i++)
            verts[i] *= 1f + (R() - 0.5f) * 0.3f;

        // Many deep cuts give big flat facets and hard edges instead of a pebble.
        int cuts = 8 + rng.Next(4);
        for (int c = 0; c < cuts; c++)
        {
            var n = new Vector3(R() * 2f - 1f, R() * 2f - 1f, R() * 2f - 1f).normalized;
            float d = 0.48f + R() * 0.22f;
            for (int i = 0; i < verts.Count; i++)
            {
                float k = Vector3.Dot(verts[i], n);
                if (k > d)
                    verts[i] -= n * (k - d);
            }
        }

        // Cuts shave the rock down; stretch it back to fill a unit box so part sizes stay predictable.
        var min = Vector3.one * float.MaxValue;
        var max = Vector3.one * float.MinValue;
        foreach (var v in verts) { min = Vector3.Min(min, v); max = Vector3.Max(max, v); }
        var center = (min + max) * 0.5f;
        var size = max - min;
        for (int i = 0; i < verts.Count; i++)
        {
            var v = verts[i] - center;
            verts[i] = new Vector3(v.x * 2f / size.x, v.y * 2f / size.y, v.z * 2f / size.z);
        }

        if (taper > 0f)
        {
            for (int i = 0; i < verts.Count; i++)
            {
                var v = verts[i];
                float up = Mathf.Clamp01((v.y + 1f) * 0.5f);
                float s = Mathf.Lerp(1f, 1f - taper, up * up);
                verts[i] = new Vector3(v.x * s, v.y, v.z * s);
            }
        }

        // Unweld so every face has its own normal (faceted look).
        var flatVerts = new Vector3[tris.Count];
        var flatTris = new int[tris.Count];
        for (int i = 0; i < tris.Count; i++)
        {
            flatVerts[i] = verts[tris[i]] * 0.5f;
            flatTris[i] = i;
        }

        var mesh = new Mesh { vertices = flatVerts, triangles = flatTris };
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        mesh.RecalculateTangents();
        return mesh;
    }

    private static void Icosphere(List<Vector3> verts, List<int> tris)
    {
        float t = (1f + Mathf.Sqrt(5f)) / 2f;
        Vector3[] v =
        {
            new Vector3(-1, t, 0), new Vector3(1, t, 0), new Vector3(-1, -t, 0), new Vector3(1, -t, 0),
            new Vector3(0, -1, t), new Vector3(0, 1, t), new Vector3(0, -1, -t), new Vector3(0, 1, -t),
            new Vector3(t, 0, -1), new Vector3(t, 0, 1), new Vector3(-t, 0, -1), new Vector3(-t, 0, 1),
        };
        int[] f =
        {
            0,11,5, 0,5,1, 0,1,7, 0,7,10, 0,10,11, 1,5,9, 5,11,4, 11,10,2, 10,7,6, 7,1,8,
            3,9,4, 3,4,2, 3,2,6, 3,6,8, 3,8,9, 4,9,5, 2,4,11, 6,2,10, 8,6,7, 9,8,1,
        };
        foreach (var p in v) verts.Add(p.normalized);

        // One subdivision step.
        var cache = new Dictionary<long, int>();
        int Mid(int a, int b)
        {
            long key = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
            if (cache.TryGetValue(key, out int idx)) return idx;
            verts.Add(((verts[a] + verts[b]) * 0.5f).normalized);
            cache[key] = verts.Count - 1;
            return verts.Count - 1;
        }
        for (int i = 0; i < f.Length; i += 3)
        {
            int a = f[i], b = f[i + 1], c = f[i + 2];
            int ab = Mid(a, b), bc = Mid(b, c), ca = Mid(c, a);
            tris.AddRange(new[] { a, ab, ca, b, bc, ab, c, ca, bc, ab, bc, ca });
        }
    }

    // ---------------------------------------------------------------- materials

    private static void BuildMaterials()
    {
        stone = Mat("ElementalStone", new Color(0.52f, 0.54f, 0.6f), 0.12f);
        stoneDark = Mat("ElementalStoneDark", new Color(0.3f, 0.31f, 0.4f), 0.08f);
        mossStone = Mat("ElementalMossStone", new Color(0.44f, 0.5f, 0.38f), 0.1f);
        moss = Mat("ElementalMoss", new Color(0.36f, 0.52f, 0.16f), 0.05f);
        soil = Mat("ElementalSoil", new Color(0.33f, 0.26f, 0.2f), 0.05f);
        runeGlow = Mat("ElementalRuneGlow", new Color(0.35f, 0.75f, 1f), 0.5f);
        runeGlow.EnableKeyword("_EMISSION");
        runeGlow.SetColor("_EmissionColor", new Color(0.25f, 0.85f, 1.6f) * 2.2f);
        runeGlow.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        EditorUtility.SetDirty(runeGlow);
    }

    private static Material Mat(string name, Color color, float smoothness)
    {
        string path = MatDir + "/" + name + ".mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(mat, path);
        }
        mat.SetColor("_BaseColor", color);
        mat.SetFloat("_Smoothness", smoothness);
        mat.SetFloat("_Metallic", 0f);
        mat.enableInstancing = true;
        EditorUtility.SetDirty(mat);
        return mat;
    }

    // ---------------------------------------------------------------- prefabs

    private static BoulderProjectile BuildBoulderPrefab()
    {
        var go = new GameObject("Boulder");
        var visual = Part(go.transform, "Visual", rocks[2], mossStone, Vector3.zero, Vector3.one, Vector3.zero);
        Part(visual, "Moss", rocks[4], moss, new Vector3(0f, 0.28f, 0.05f), new Vector3(0.75f, 0.35f, 0.7f), new Vector3(0, 30, 0));

        var proj = go.AddComponent<BoulderProjectile>();
        var so = new SerializedObject(proj);
        so.FindProperty("visual").objectReferenceValue = visual;
        so.FindProperty("debrisMesh").objectReferenceValue = rocks[5];
        so.FindProperty("debrisMaterial").objectReferenceValue = stone;
        so.ApplyModifiedPropertiesWithoutUndo();

        var prefab = PrefabUtility.SaveAsPrefabAsset(go, BoulderPrefabPath);
        Object.DestroyImmediate(go);
        return prefab.GetComponent<BoulderProjectile>();
    }

    private static void BuildTowerPrefab(BoulderProjectile boulder)
    {
        var root = new GameObject("Earth Elemental");
        var rng = new System.Random(7);
        float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);

        // --- Cracked-earth base the elemental stands on.
        var baseRoot = new GameObject("Base").transform;
        baseRoot.SetParent(root.transform, false);
        Part(baseRoot, "Soil", rocks[0], soil, new Vector3(0f, 0.02f, 0f), new Vector3(2.1f, 0.12f, 2.1f), Vector3.zero);
        for (int i = 0; i < 9; i++)
        {
            float a = i / 9f * Mathf.PI * 2f + R(-0.15f, 0.15f);
            float r = R(0.78f, 0.98f);
            var pos = new Vector3(Mathf.Cos(a) * r, 0.06f, Mathf.Sin(a) * r);
            var mat = i % 3 == 0 ? mossStone : stoneDark;
            Part(baseRoot, "Edge Stone", rocks[i % RockVariants], mat, pos,
                new Vector3(R(0.32f, 0.48f), R(0.14f, 0.24f), R(0.3f, 0.44f)), new Vector3(R(-8, 8), a * -Mathf.Rad2Deg, R(-8, 8)));
        }
        for (int i = 0; i < 4; i++)
        {
            float a = i * 1.7f + 0.4f;
            Part(baseRoot, "Grass Tuft", shards[i % ShardVariants], moss,
                new Vector3(Mathf.Cos(a) * 0.62f, 0.1f, Mathf.Sin(a) * 0.62f), new Vector3(0.08f, 0.22f, 0.08f), new Vector3(R(-15, 15), 0, R(-15, 15)));
        }

        // --- Rig: everything that turns to face the target.
        var rig = new GameObject("Rig").transform;
        rig.SetParent(root.transform, false);

        // Legs: short and thick, slightly apart.
        foreach (float side in new[] { -1f, 1f })
        {
            var leg = Pivot(rig, side < 0 ? "Leg L" : "Leg R", new Vector3(0.42f * side, 0.82f, -0.05f));
            Part(leg, "Thigh", rocks[1], stone, new Vector3(0f, -0.18f, 0f), new Vector3(0.52f, 0.52f, 0.5f), new Vector3(0, 20 * side, 6 * side));
            Part(leg, "Shin", rocks[3], stoneDark, new Vector3(0.04f * side, -0.5f, 0.03f), new Vector3(0.48f, 0.44f, 0.48f), new Vector3(0, -15 * side, 0));
            Part(leg, "Foot", rocks[5], mossStone, new Vector3(0.06f * side, -0.72f, 0.12f), new Vector3(0.62f, 0.26f, 0.74f), new Vector3(0, 10 * side, 0));
            Part(leg, "Toe Moss", rocks[4], moss, new Vector3(0.06f * side, -0.6f, 0.2f), new Vector3(0.3f, 0.08f, 0.3f), Vector3.zero);
        }

        // Body pivots at the hips; hunched forward like a gorilla.
        var body = Pivot(rig, "Body", new Vector3(0f, 0.82f, 0f));
        body.localRotation = Quaternion.Euler(14f, 0f, 0f);

        Part(body, "Pelvis", rocks[2], stoneDark, new Vector3(0f, 0.1f, 0f), new Vector3(0.78f, 0.42f, 0.55f), new Vector3(0, 25, 0));
        Part(body, "Torso Core", rocks[0], stoneDark, new Vector3(0f, 0.62f, 0f), new Vector3(1.3f, 1.0f, 0.9f), new Vector3(5, 10, 0));

        // Glowing heart, half hidden behind the chest plates so light leaks through the cracks.
        Part(body, "Rune Core", rocks[3], runeGlow, new Vector3(0f, 0.6f, 0.32f), new Vector3(0.36f, 0.42f, 0.2f), new Vector3(0, 0, 20));

        // Chest and belly plates.
        var plates = new (Vector3 p, Vector3 s, Vector3 r, Material m)[]
        {
            (new Vector3(-0.27f, 0.78f, 0.36f), new Vector3(0.5f, 0.46f, 0.26f), new Vector3(-10, 20, 8), stone),
            (new Vector3(0.28f, 0.8f, 0.35f), new Vector3(0.52f, 0.44f, 0.26f), new Vector3(-8, -18, -6), mossStone),
            (new Vector3(-0.15f, 0.38f, 0.34f), new Vector3(0.42f, 0.34f, 0.24f), new Vector3(6, 12, 15), stone),
            (new Vector3(0.18f, 0.36f, 0.33f), new Vector3(0.4f, 0.32f, 0.24f), new Vector3(4, -10, -12), stone),
            (new Vector3(0f, 0.12f, 0.24f), new Vector3(0.44f, 0.26f, 0.24f), new Vector3(0, 0, 4), mossStone),
        };
        for (int i = 0; i < plates.Length; i++)
            Part(body, "Plate", rocks[(i + 1) % RockVariants], plates[i].m, plates[i].p, plates[i].s, plates[i].r);

        // Head: small and sunk low between the shoulders, with a heavy brow over glowing eyes.
        var head = Pivot(body, "Head", new Vector3(0f, 1.0f, 0.42f));
        Part(head, "Skull", rocks[4], stone, Vector3.zero, new Vector3(0.46f, 0.38f, 0.42f), new Vector3(0, 15, 0));
        Part(head, "Jaw", rocks[1], stoneDark, new Vector3(0f, -0.14f, 0.06f), new Vector3(0.38f, 0.18f, 0.32f), new Vector3(10, 0, 0));
        Part(head, "Brow", shards[0], stone, new Vector3(0f, 0.1f, 0.17f), new Vector3(0.18f, 0.52f, 0.16f), new Vector3(0, 0, 90));
        Part(head, "Eye L", rocks[0], runeGlow, new Vector3(-0.1f, 0.03f, 0.2f), new Vector3(0.08f, 0.05f, 0.05f), Vector3.zero);
        Part(head, "Eye R", rocks[1], runeGlow, new Vector3(0.1f, 0.03f, 0.2f), new Vector3(0.08f, 0.05f, 0.05f), Vector3.zero);

        // Crown of shards fanning up and back from the shoulders, the silhouette's signature.
        var crown = Pivot(body, "Shard Crown", new Vector3(0f, 1.0f, -0.12f));
        for (int i = 0; i < 9; i++)
        {
            float u = i / 8f * 2f - 1f;               // -1..1 across the back
            float tilt = u * 48f + R(-6, 6);          // fan sideways
            float back = -22f - Mathf.Abs(u) * 10f + R(-8, 8);
            float len = Mathf.Lerp(0.95f, 0.55f, Mathf.Abs(u)) * R(0.85f, 1.1f);
            var mat = i % 3 == 1 ? mossStone : (i % 4 == 0 ? stoneDark : stone);
            var shard = Pivot(crown, "Shard", new Vector3(u * 0.42f, 0f, R(-0.08f, 0.08f)));
            shard.localRotation = Quaternion.Euler(back, R(-20, 20), -tilt);
            Part(shard, "Rock", shards[i % ShardVariants], mat, new Vector3(0f, len * 0.5f, 0f), new Vector3(len * 0.38f, len, len * 0.32f), new Vector3(0, R(0, 360), 0));
        }

        // Shoulders: big boulders with moss growing on top.
        foreach (float side in new[] { -1f, 1f })
        {
            float big = side > 0 ? 1.15f : 1f;
            var p = new Vector3(0.78f * side, 1.0f, 0.04f);
            Part(body, "Shoulder", rocks[side > 0 ? 5 : 2], stone, p, new Vector3(0.6f, 0.55f, 0.6f) * big, new Vector3(10, 40 * side, 15 * side));
            Part(body, "Shoulder Moss", rocks[4], moss, p + new Vector3(0.03f * side, 0.2f * big, 0f), new Vector3(0.4f, 0.14f, 0.38f) * big, new Vector3(0, 20 * side, 8 * side));
        }

        // Arms hang almost to the ground. The right arm is the oversized thrower.
        var armL = Pivot(body, "Arm L", new Vector3(-0.95f, 0.92f, 0.06f));
        Part(armL, "Upper", rocks[1], stone, new Vector3(-0.08f, -0.32f, 0f), new Vector3(0.38f, 0.52f, 0.38f), new Vector3(0, 20, -5));
        Part(armL, "Forearm", rocks[3], mossStone, new Vector3(-0.1f, -0.72f, 0.06f), new Vector3(0.42f, 0.48f, 0.42f), new Vector3(8, -15, 0));
        Part(armL, "Fist", rocks[0], stone, new Vector3(-0.1f, -1.06f, 0.1f), new Vector3(0.48f, 0.4f, 0.48f), new Vector3(0, 30, 0));
        Part(armL, "Vine", shards[1], moss, new Vector3(-0.28f, -0.6f, 0.05f), new Vector3(0.05f, 0.42f, 0.05f), new Vector3(180, 0, 6));

        var armR = Pivot(body, "Arm R", new Vector3(1.05f, 0.94f, 0.06f));
        Part(armR, "Upper", rocks[2], stone, new Vector3(0.1f, -0.34f, 0f), new Vector3(0.46f, 0.58f, 0.46f), new Vector3(0, -20, 5));
        Part(armR, "Forearm", rocks[5], stone, new Vector3(0.14f, -0.78f, 0.06f), new Vector3(0.6f, 0.58f, 0.6f), new Vector3(-6, 25, 0));
        Part(armR, "Forearm Moss", rocks[4], moss, new Vector3(0.2f, -0.68f, 0.22f), new Vector3(0.36f, 0.3f, 0.2f), new Vector3(0, 10, 0));
        Part(armR, "Fist", rocks[1], mossStone, new Vector3(0.16f, -1.18f, 0.1f), new Vector3(0.72f, 0.56f, 0.66f), new Vector3(0, -20, 0));
        Part(armR, "Knuckles", rocks[3], stone, new Vector3(0.16f, -1.26f, 0.32f), new Vector3(0.5f, 0.28f, 0.26f), new Vector3(0, 0, 0));
        Part(armR, "Rune Band", rocks[0], runeGlow, new Vector3(0.14f, -0.54f, 0.02f), new Vector3(0.5f, 0.06f, 0.5f), new Vector3(0, 20, 0));

        // The boulder it is about to throw, shown in the fist during the wind-up.
        var held = Part(armR, "Held Boulder", rocks[2], mossStone, new Vector3(0.16f, -1.5f, 0.12f), Vector3.one * 0.5f, new Vector3(20, 40, 0));

        // Pebbles floating around the elemental.
        var orbit = Pivot(root.transform, "Orbiting Stones", new Vector3(0f, 1.55f, 0f));
        for (int i = 0; i < 5; i++)
        {
            float a = i / 5f * Mathf.PI * 2f;
            float r = R(1.05f, 1.3f);
            var mat = i == 2 ? mossStone : stone;
            Part(orbit, "Stone", rocks[i % RockVariants], mat, new Vector3(Mathf.Cos(a) * r, R(-0.35f, 0.45f), Mathf.Sin(a) * r),
                Vector3.one * R(0.12f, 0.22f), new Vector3(R(0, 360), R(0, 360), R(0, 360)));
        }

        // --- Behaviour
        var tower = root.AddComponent<EarthElementalTower>();
        var so = new SerializedObject(tower);
        so.FindProperty("boulderPrefab").objectReferenceValue = boulder;
        so.FindProperty("rig").objectReferenceValue = rig;
        so.FindProperty("body").objectReferenceValue = body;
        so.FindProperty("throwArm").objectReferenceValue = armR;
        so.FindProperty("otherArm").objectReferenceValue = armL;
        so.FindProperty("heldBoulder").objectReferenceValue = held;
        so.FindProperty("orbitRoot").objectReferenceValue = orbit;
        so.ApplyModifiedPropertiesWithoutUndo();

        // Modelled at ~2.6 units tall; shrink to stand a little taller than a balloon on this map.
        root.transform.localScale = Vector3.one * ModelScale;

        PrefabUtility.SaveAsPrefabAsset(root, TowerPrefabPath);
        Object.DestroyImmediate(root);
    }

    // ---------------------------------------------------------------- helpers

    private static Transform Pivot(Transform parent, string name, Vector3 localPos)
    {
        var t = new GameObject(name).transform;
        t.SetParent(parent, false);
        t.localPosition = localPos;
        return t;
    }

    private static Transform Part(Transform parent, string name, Mesh mesh, Material mat, Vector3 localPos, Vector3 localScale, Vector3 euler)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localRotation = Quaternion.Euler(euler);
        go.transform.localScale = localScale;
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = mat;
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
