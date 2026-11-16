using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

// Spreads small low-poly clouds all around the ghost path of the open scene (a "Clouds" object with a CloudField):
// evenly spaced along the whole road, alternating sides, never too close to each other.
// Runs automatically if the scene has no clouds yet, or once after BuildVersion is bumped;
// re-run any time from Tools > Environment > Build Clouds to regenerate them.
[InitializeOnLoad]
public static class CloudBuilder
{
    private const string Root = "Assets/Environment/Clouds";
    private const string MeshPath = Root + "/CloudPuff.asset";
    private const string MatPath = Root + "/Cloud.mat";

    private const int CloudCount = 12;
    private static readonly Vector2 HeightRange = new Vector2(3.4f, 4.4f);
    // How far to the side of the road's centre line a cloud sits (the road is ~1.6 wide).
    private static readonly Vector2 SideOffset = new Vector2(1.7f, 2.4f);
    // Clouds never closer than this to each other (where the road loops back on itself).
    private const float MinGap = 2.4f;

    // Bump to rebuild every scene's clouds once on the next script reload.
    private const int BuildVersion = 3;
    private const string VersionKey = "CloudBuilder.BuildVersion";

    static CloudBuilder()
    {
        EditorApplication.delayCall += () =>
        {
            if (Application.isBatchMode || EditorApplication.isPlayingOrWillChangePlaymode)
                return;
            if (FindInOpenScenes<WaveSpawner>() == null)
                return;
            if (FindInOpenScenes<CloudField>() == null || EditorPrefs.GetInt(VersionKey, 0) < BuildVersion)
            {
                Build();
                EditorPrefs.SetInt(VersionKey, BuildVersion);
            }
        };
    }

    [MenuItem("Tools/Environment/Build Clouds")]
    public static void Build()
    {
        var spawner = FindInOpenScenes<WaveSpawner>();
        var waypointsRoot = spawner != null ? new SerializedObject(spawner).FindProperty("waypointsRoot").objectReferenceValue as Transform : null;
        if (waypointsRoot == null || waypointsRoot.childCount < 2)
        {
            Debug.LogError("Build Clouds: open the game scene first (clouds are laid out along the WaveSpawner's path).");
            return;
        }

        EnsureFolder("Assets/Environment");
        EnsureFolder(Root);
        var mesh = SavePuffMesh();
        var mat = BuildMaterial();

        var path = new List<Vector3>();
        foreach (Transform w in waypointsRoot)
            path.Add(new Vector3(w.position.x, 0f, w.position.z));
        var spots = LayOutAlongPath(path, new System.Random(808 + BuildVersion));

        // Replace any earlier clouds.
        var old = FindInOpenScenes<CloudField>();
        if (old != null)
            Object.DestroyImmediate(old.gameObject);

        var root = new GameObject("Clouds");
        SceneManager.MoveGameObjectToScene(root, spawner.gameObject.scene);
        var rng = new System.Random(909 + BuildVersion);
        float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
        foreach (var spot in spots)
        {
            var cloud = BuildCloud(root.transform, mesh, mat, rng);
            cloud.position = new Vector3(spot.x, R(HeightRange.x, HeightRange.y), spot.z);
            cloud.rotation = Quaternion.Euler(0f, R(0f, 360f), 0f);
            cloud.localScale = Vector3.one * R(0.8f, 1.2f);
        }
        root.AddComponent<CloudField>();

        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(root.scene);
        Debug.Log("Built " + spots.Count + " clouds around the path. Save the scene to keep them.");
    }

    // Evenly spaced points along the path, alternating left/right of the road, kept MinGap apart.
    private static List<Vector3> LayOutAlongPath(List<Vector3> path, System.Random rng)
    {
        float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);

        var cumulative = new List<float> { 0f };
        for (int i = 1; i < path.Count; i++)
            cumulative.Add(cumulative[i - 1] + Vector3.Distance(path[i - 1], path[i]));
        float total = cumulative[cumulative.Count - 1];

        // Point and direction at distance 's' along the path.
        void Sample(float s, out Vector3 point, out Vector3 dir)
        {
            int i = 1;
            while (i < path.Count - 1 && cumulative[i] < s)
                i++;
            float leg = Mathf.Max(0.0001f, cumulative[i] - cumulative[i - 1]);
            point = Vector3.Lerp(path[i - 1], path[i], Mathf.Clamp01((s - cumulative[i - 1]) / leg));
            dir = (path[i] - path[i - 1]).normalized;
        }

        float ClearanceTo(List<Vector3> placed, Vector3 p)
        {
            float d = float.MaxValue;
            foreach (var q in placed)
                d = Mathf.Min(d, Vector3.Distance(p, q));
            return d;
        }

        var spots = new List<Vector3>();
        float step = total / CloudCount;
        for (int k = 0; k < CloudCount; k++)
        {
            float side = k % 2 == 0 ? 1f : -1f;
            Vector3 best = default;
            float bestClear = -1f;
            // Try both sides of the road and a little up/down the path; keep the roomiest spot.
            foreach (float shift in new[] { 0f, 0.3f, -0.3f, 0.45f, -0.45f })
            {
                Sample(Mathf.Clamp((k + 0.5f + shift) * step, 0f, total), out var p, out var dir);
                var normal = new Vector3(-dir.z, 0f, dir.x);
                foreach (float s in new[] { side, -side })
                {
                    var candidate = p + normal * s * R(SideOffset.x, SideOffset.y);
                    float clear = ClearanceTo(spots, candidate);
                    if (clear > bestClear)
                    {
                        bestClear = clear;
                        best = candidate;
                    }
                    if (clear >= MinGap)
                        goto Found;
                }
            }
            Found:
            spots.Add(best);
        }
        return spots;
    }

    // One cloud: a flat-bottomed cluster of 4-6 puffs, biggest in the middle.
    private static Transform BuildCloud(Transform parent, Mesh mesh, Material mat, System.Random rng)
    {
        float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
        var cloud = new GameObject("Cloud").transform;
        cloud.SetParent(parent, false);

        int puffs = 4 + rng.Next(3);
        float length = R(0.9f, 1.3f);
        for (int i = 0; i < puffs; i++)
        {
            float u = puffs == 1 ? 0f : i / (puffs - 1f) * 2f - 1f; // -1..1 along the cloud
            float s = Mathf.Lerp(0.75f, 0.4f, Mathf.Abs(u)) * R(0.85f, 1.15f);
            var pos = new Vector3(u * length * 0.5f, s * 0.25f, R(-0.15f, 0.15f));
            Part(cloud, mesh, mat, pos, new Vector3(s, s * 0.8f, s * R(0.8f, 1f)), new Vector3(0f, R(0, 360), 0f));
        }
        // A smaller puff on top for a little height.
        Part(cloud, mesh, mat, new Vector3(R(-0.15f, 0.15f), 0.4f, 0f), Vector3.one * R(0.4f, 0.5f), new Vector3(0f, R(0, 360), 0f));
        return cloud;
    }

    private static void Part(Transform parent, Mesh mesh, Material mat, Vector3 pos, Vector3 scale, Vector3 euler)
    {
        var go = new GameObject("Puff");
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localScale = scale;
        go.transform.localRotation = Quaternion.Euler(euler);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var r = go.AddComponent<MeshRenderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;
    }

    // Low-poly puff: a once-subdivided icosphere, flat-shaded, slightly squashed at the bottom.
    private static Mesh SavePuffMesh()
    {
        float t = (1f + Mathf.Sqrt(5f)) / 2f;
        var verts = new List<Vector3>
        {
            new Vector3(-1, t, 0), new Vector3(1, t, 0), new Vector3(-1, -t, 0), new Vector3(1, -t, 0),
            new Vector3(0, -1, t), new Vector3(0, 1, t), new Vector3(0, -1, -t), new Vector3(0, 1, -t),
            new Vector3(t, 0, -1), new Vector3(t, 0, 1), new Vector3(-t, 0, -1), new Vector3(-t, 0, 1),
        };
        for (int i = 0; i < verts.Count; i++) verts[i] = verts[i].normalized;
        int[] f =
        {
            0,11,5, 0,5,1, 0,1,7, 0,7,10, 0,10,11, 1,5,9, 5,11,4, 11,10,2, 10,7,6, 7,1,8,
            3,9,4, 3,4,2, 3,2,6, 3,6,8, 3,8,9, 4,9,5, 2,4,11, 6,2,10, 8,6,7, 9,8,1,
        };
        var tris = new List<int>();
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

        var flat = new Vector3[tris.Count];
        var idxs = new int[tris.Count];
        for (int i = 0; i < tris.Count; i++)
        {
            var v = verts[tris[i]] * 0.5f;
            if (v.y < -0.2f) v.y = -0.2f + (v.y + 0.2f) * 0.3f; // flatter underside
            flat[i] = v;
            idxs[i] = i;
        }
        var mesh = new Mesh { name = "CloudPuff", vertices = flat, triangles = idxs };
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();

        var existing = AssetDatabase.LoadAssetAtPath<Mesh>(MeshPath);
        if (existing != null)
        {
            existing.Clear();
            EditorUtility.CopySerialized(mesh, existing);
            existing.name = "CloudPuff";
            Object.DestroyImmediate(mesh);
            return existing;
        }
        AssetDatabase.CreateAsset(mesh, MeshPath);
        return mesh;
    }

    private static Material BuildMaterial()
    {
        var mat = AssetDatabase.LoadAssetAtPath<Material>(MatPath);
        if (mat == null)
        {
            mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(mat, MatPath);
        }
        mat.SetColor("_BaseColor", new Color(0.97f, 0.98f, 1f));
        mat.SetFloat("_Smoothness", 0.15f);
        mat.SetFloat("_Metallic", 0f);
        // A little self-light so the shaded side stays soft and bright, like a cartoon cloud.
        mat.EnableKeyword("_EMISSION");
        mat.SetColor("_EmissionColor", new Color(0.32f, 0.34f, 0.38f));
        mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        mat.enableInstancing = true;
        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static T FindInOpenScenes<T>() where T : Component
    {
        for (int s = 0; s < SceneManager.sceneCount; s++)
        {
            var scene = SceneManager.GetSceneAt(s);
            if (!scene.isLoaded)
                continue;
            foreach (var root in scene.GetRootGameObjects())
            {
                var found = root.GetComponentInChildren<T>(true);
                if (found != null)
                    return found;
            }
        }
        return null;
    }

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path))
            return;
        int slash = path.LastIndexOf('/');
        AssetDatabase.CreateFolder(path.Substring(0, slash), path.Substring(slash + 1));
    }
}
