using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

// Builds the Ghost Demon enemy prefab (teardrop body with a curling tail, curved horns, glowing red eyes,
// fanged grin, stubby arms) from code, starting from a copy of the old Balloon prefab so every other
// setting stays the same. Re-run from Tools > Enemies > Build Ghost Balloon after changing anything here.
public static class GhostBalloonBuilder
{
    private const string Root = "Assets/Enemies/GhostDemon";
    private const string BalloonPrefabPath = "Assets/Prefabs/Balloon.prefab";
    private const string GhostPrefabPath = "Assets/Prefabs/GhostBalloon.prefab";
    private const string PlaceholderBodyMat = "Assets/Materials/BalloonS/Balloon_Round1_Red.mat";

    // Body: egg-shaped dome on top, tapering into a curled tail at the bottom (model faces +Z, feet at y = 0).
    private const float BodyBottom = 0.05f;
    private const float BodyTop = 1.55f;
    private const float MaxRadius = 0.46f;
    private const float WidestAt = 0.62f;   // fraction of the height where the body is widest
    private const float VisualScale = 0.85f;
    private const int Rings = 44;
    private const int Sides = 28;

    private static Material eye, eyeShine, horn, dark, mouth, fang;

    [MenuItem("Tools/Enemies/Build Ghost Balloon")]
    public static void Build()
    {
        EnsureFolder("Assets/Enemies");
        EnsureFolder(Root);
        EnsureFolder(Root + "/Meshes");
        EnsureFolder(Root + "/Materials");
        BuildMaterials();

        var bodyMat = AssetDatabase.LoadAssetAtPath<Material>(PlaceholderBodyMat);
        var body = SaveMesh(BuildBody(), "GhostBody");
        var hornL = SaveMesh(BuildHorn(-1f), "GhostHornLeft");
        var hornR = SaveMesh(BuildHorn(1f), "GhostHornRight");
        var fangMesh = SaveMesh(Tube(new[] { Vector3.zero, Vector3.down * 0.03f, Vector3.down * 0.065f }, new[] { 0.022f, 0.016f, 0f }, 8), "GhostFang");
        var sphere = Builtin(PrimitiveType.Sphere);
        var cube = Builtin(PrimitiveType.Cube);

        // Start from the old balloon so its path-following settings carry over, then swap the visuals.
        var old = AssetDatabase.LoadAssetAtPath<GameObject>(BalloonPrefabPath);
        var root = (GameObject)PrefabUtility.InstantiatePrefab(old);
        PrefabUtility.UnpackPrefabInstance(root, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        root.name = "Ghost Balloon";
        for (int i = root.transform.childCount - 1; i >= 0; i--)
            Object.DestroyImmediate(root.transform.GetChild(i).gameObject);

        var visual = new GameObject("Visual").transform;
        visual.SetParent(root.transform, false);
        // Modelled a bit larger than the old balloon; shrink so it takes up a similar space on the road.
        visual.localScale = Vector3.one * VisualScale;

        var tinted = new List<Renderer>();

        // --- Body (takes the balloon colour).
        tinted.Add(Part(visual, "Body", body, bodyMat, Vector3.zero, Vector3.one, Quaternion.identity, true).GetComponent<Renderer>());

        // --- Arms: stubby nubs on pivots at the shoulders so they can swing.
        Transform[] arms = new Transform[2];
        for (int i = 0; i < 2; i++)
        {
            float side = i == 0 ? -1f : 1f;
            var pivot = new GameObject(i == 0 ? "Arm Left" : "Arm Right").transform;
            pivot.SetParent(visual, false);
            pivot.localPosition = new Vector3(side * 0.40f, 1.0f, 0.12f);
            pivot.localRotation = Quaternion.Euler(-8f, 0f, side * -10f);
            var nub = Part(pivot, "Arm", sphere, bodyMat, new Vector3(side * 0.09f, -0.10f, 0.08f), new Vector3(0.17f, 0.28f, 0.17f),
                Quaternion.Euler(-18f, 0f, side * -18f), true);
            tinted.Add(nub.GetComponent<Renderer>());
            Part(pivot, "Hand", sphere, bodyMat, new Vector3(side * 0.13f, -0.25f, 0.15f), new Vector3(0.15f, 0.13f, 0.14f), Quaternion.identity, true);
            tinted.Add(pivot.Find("Hand").GetComponent<Renderer>());
            arms[i] = pivot;
        }

        // --- Horns.
        Part(visual, "Horn Left", hornL, horn, Vector3.zero, Vector3.one, Quaternion.identity, true);
        Part(visual, "Horn Right", hornR, horn, Vector3.zero, Vector3.one, Quaternion.identity, true);

        // --- Face. Features sit on the body's surface and turn to follow its curve.
        foreach (float side in new[] { -1f, 1f })
        {
            const float eyeY = 1.15f;
            OnFace(visual, "Eye", sphere, eye, side * 0.17f, eyeY, new Vector3(0.21f, 0.15f, 0.07f), side * 22f, -0.005f);
            OnFace(visual, "Eye Shine", sphere, eyeShine, side * 0.17f + side * -0.04f, eyeY + 0.04f, new Vector3(0.05f, 0.05f, 0.03f), 0f, 0.03f);
            OnFace(visual, "Brow", cube, dark, side * 0.17f, eyeY + 0.115f, new Vector3(0.26f, 0.05f, 0.045f), side * 30f, 0.005f);
            OnFace(visual, "Fang", fangMesh, fang, side * 0.05f, 0.955f, Vector3.one, 0f, 0.012f);
        }
        OnFace(visual, "Mouth", sphere, mouth, 0f, 0.93f, new Vector3(0.17f, 0.075f, 0.05f), 0f, -0.005f);

        // --- Behaviour.
        var vis = visual.gameObject.AddComponent<GhostBalloonVisual>();
        var vso = new SerializedObject(vis);
        vso.FindProperty("armLeft").objectReferenceValue = arms[0];
        vso.FindProperty("armRight").objectReferenceValue = arms[1];
        vso.ApplyModifiedPropertiesWithoutUndo();

        var tint = root.AddComponent<BalloonTint>();
        var tso = new SerializedObject(tint);
        var arr = tso.FindProperty("renderers");
        arr.arraySize = tinted.Count;
        for (int i = 0; i < tinted.Count; i++)
            arr.GetArrayElementAtIndex(i).objectReferenceValue = tinted[i];
        tso.ApplyModifiedPropertiesWithoutUndo();

        PrefabUtility.SaveAsPrefabAsset(root, GhostPrefabPath);
        Object.DestroyImmediate(root);
        AssetDatabase.SaveAssets();
        Debug.Log("Ghost Balloon built at " + GhostPrefabPath);
    }

    // ---------------------------------------------------------------- body shape

    private static float Radius(float t)
    {
        if (t >= WidestAt)
        {
            float k = (t - WidestAt) / (1f - WidestAt);
            return MaxRadius * Mathf.Sqrt(Mathf.Max(0f, 1f - k * k));
        }
        float u = t / WidestAt;
        float s = Mathf.SmoothStep(0f, 1f, u);
        return MaxRadius * (0.03f + 0.97f * Mathf.Pow(s, 1.15f));
    }

    // Sideways swing of the tail, so it curls instead of hanging straight down.
    private static float CenterX(float t)
    {
        if (t >= WidestAt)
            return 0f;
        float u = t / WidestAt;
        return 0.34f * Mathf.Pow(1f - u, 2.4f);
    }

    private static Mesh BuildBody()
    {
        var verts = new List<Vector3>();
        var tris = new List<int>();
        for (int k = 0; k <= Rings; k++)
        {
            float t = k / (float)Rings;
            float r = Radius(t), cx = CenterX(t);
            float y = Mathf.Lerp(BodyBottom, BodyTop, t);
            for (int j = 0; j < Sides; j++)
            {
                float a = j * Mathf.PI * 2f / Sides;
                verts.Add(new Vector3(cx + Mathf.Sin(a) * r, y, Mathf.Cos(a) * r));
            }
        }
        for (int k = 0; k < Rings; k++)
            for (int j = 0; j < Sides; j++)
            {
                int a = k * Sides + j, b = k * Sides + (j + 1) % Sides;
                int c = (k + 1) * Sides + j, d = (k + 1) * Sides + (j + 1) % Sides;
                tris.AddRange(new[] { a, b, c, b, d, c });
            }

        var mesh = new Mesh();
        mesh.SetVertices(verts);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    // Curved, tapering horn: leaves the head going outward, then bends up.
    private static Mesh BuildHorn(float side)
    {
        const int segments = 12;
        const float curve = 0.24f;
        var baseP = new Vector3(side * 0.22f, 1.43f, 0.04f);
        var pts = new Vector3[segments + 1];
        var radii = new float[segments + 1];
        for (int i = 0; i <= segments; i++)
        {
            float phi = i / (float)segments * 110f * Mathf.Deg2Rad;
            pts[i] = baseP + new Vector3(side * curve * Mathf.Sin(phi), curve * (1f - Mathf.Cos(phi)), 0f);
            radii[i] = Mathf.Lerp(0.085f, 0.004f, Mathf.Pow(i / (float)segments, 0.85f));
        }
        return Tube(pts, radii, 10);
    }

    // A tube along a path with a radius per point. Used for the horns and fangs.
    private static Mesh Tube(Vector3[] pts, float[] radii, int sides)
    {
        var verts = new List<Vector3>();
        var tris = new List<int>();
        for (int i = 0; i < pts.Length; i++)
        {
            var prev = pts[Mathf.Max(i - 1, 0)];
            var next = pts[Mathf.Min(i + 1, pts.Length - 1)];
            var tangent = (next - prev).normalized;
            var reference = Mathf.Abs(Vector3.Dot(tangent, Vector3.forward)) > 0.9f ? Vector3.right : Vector3.forward;
            var n = Vector3.Cross(tangent, reference).normalized;
            var b = Vector3.Cross(tangent, n).normalized;
            for (int j = 0; j < sides; j++)
            {
                float a = j * Mathf.PI * 2f / sides;
                verts.Add(pts[i] + (Mathf.Cos(a) * n + Mathf.Sin(a) * b) * radii[i]);
            }
        }
        for (int i = 0; i < pts.Length - 1; i++)
            for (int j = 0; j < sides; j++)
            {
                int a = i * sides + j, b = i * sides + (j + 1) % sides;
                int c = (i + 1) * sides + j, d = (i + 1) * sides + (j + 1) % sides;
                tris.AddRange(new[] { a, b, c, b, d, c });
            }

        // Make sure the faces point outward; flip every triangle if the first one points into the tube.
        if (tris.Count >= 3)
        {
            var v0 = verts[tris[0]];
            var normal = Vector3.Cross(verts[tris[1]] - v0, verts[tris[2]] - v0);
            var centre = pts[0];
            if (Vector3.Dot(normal, (v0 + verts[tris[1]] + verts[tris[2]]) / 3f - centre) < 0f)
                for (int i = 0; i + 2 < tris.Count; i += 3)
                    (tris[i + 1], tris[i + 2]) = (tris[i + 2], tris[i + 1]);
        }

        var mesh = new Mesh();
        mesh.SetVertices(verts);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    // ---------------------------------------------------------------- parts

    // Puts a face feature on the body's surface at (x, y), turned to follow the curve; 'push' moves it out/in.
    private static Transform OnFace(Transform parent, string name, Mesh mesh, Material mat, float x, float y, Vector3 size, float tilt, float push)
    {
        float t = (y - BodyBottom) / (BodyTop - BodyBottom);
        float r = Radius(t);
        float z = Mathf.Sqrt(Mathf.Max(0f, r * r - x * x));
        float yaw = Mathf.Atan2(x, z) * Mathf.Rad2Deg;
        var outward = new Vector3(Mathf.Sin(yaw * Mathf.Deg2Rad), 0f, Mathf.Cos(yaw * Mathf.Deg2Rad));
        return Part(parent, name, mesh, mat, new Vector3(x, y, z) + outward * push, size,
            Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(0f, 0f, tilt), false);
    }

    private static Transform Part(Transform parent, string name, Mesh mesh, Material mat, Vector3 pos, Vector3 scale, Quaternion rot, bool castShadows)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localRotation = rot;
        go.transform.localScale = scale;
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var r = go.AddComponent<MeshRenderer>();
        r.sharedMaterial = mat;
        if (!castShadows)
            r.shadowCastingMode = ShadowCastingMode.Off;
        return go.transform;
    }

    private static Mesh Builtin(PrimitiveType type)
    {
        var go = GameObject.CreatePrimitive(type);
        var mesh = go.GetComponent<MeshFilter>().sharedMesh;
        Object.DestroyImmediate(go);
        return mesh;
    }

    // ---------------------------------------------------------------- materials

    private static void BuildMaterials()
    {
        eye = Lit("GhostEye", new Color(0.9f, 0.05f, 0.05f), 0.8f, new Color(3.2f, 0.15f, 0.1f));
        eyeShine = Lit("GhostEyeShine", Color.white, 0.9f, new Color(2f, 2f, 2f));
        horn = Lit("GhostHorn", new Color(0.07f, 0.06f, 0.08f), 0.7f, Color.black);
        dark = Lit("GhostBrow", new Color(0.06f, 0.04f, 0.05f), 0.3f, Color.black);
        mouth = Lit("GhostMouth", new Color(0.2f, 0.02f, 0.04f), 0.2f, Color.black);
        fang = Lit("GhostFang", new Color(0.95f, 0.95f, 0.95f), 0.5f, Color.black);
    }

    private static Material Lit(string name, Color color, float smoothness, Color emission)
    {
        string path = Root + "/Materials/" + name + ".mat";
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
        if (emission.maxColorComponent > 0f)
        {
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", emission);
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        }
        EditorUtility.SetDirty(mat);
        return mat;
    }

    // ---------------------------------------------------------------- helpers

    private static Mesh SaveMesh(Mesh mesh, string name)
    {
        string path = Root + "/Meshes/" + name + ".asset";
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
