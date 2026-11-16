using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

// Builds the Water Elemental tower prefab (a sea creature rising from a twisting wave: ice-spiked back,
// a big crab claw that hurls ice, swaying tentacles), its ice shard, shatter burst and frost effect, from code.
// Then it hooks the prefab up to the shop's "Water" card and makes the water ponds require standing in the water.
// Re-run from Tools > Towers > Build Water Elemental. It also builds itself once if the prefab doesn't exist yet.
[InitializeOnLoad]
public static class WaterElementalBuilder
{
    private const string Root = "Assets/Towers/WaterElemental";
    private const string MatDir = Root + "/Materials";
    private const string TowerPrefabPath = Root + "/WaterElemental.prefab";
    private const string ShardPrefabPath = Root + "/IceShard.prefab";
    private const string ShatterPrefabPath = Root + "/IceShatter.prefab";
    private const string FrostPrefabPath = Root + "/FrostEffect.prefab";

    private const string RockMeshDir = "Assets/Towers/EarthElemental/Meshes";
    private const string BlobMeshPath = "Assets/Towers/FireElemental/Meshes/LavaBlob.asset";
    private const string SoftTexturePath = "Assets/UI/Icons/SoftGlow.png";

    private const string ShopCardName = "Water";
    private const float ModelScale = 0.65f;
    // How far in from a water pond's shore (as a share of its smaller half-size) the elemental must stand.
    private const float PondInsideShare = 0.38f;

    private static List<Mesh> rocks, shards;
    private static Mesh blob;
    private static Material water, waterDeep, foam, ice, eye, waterParticle;

    static WaterElementalBuilder()
    {
        EditorApplication.delayCall += () =>
        {
            if (Application.isBatchMode || EditorApplication.isPlayingOrWillChangePlaymode)
                return;
            if (AssetDatabase.LoadAssetAtPath<GameObject>(TowerPrefabPath) == null)
            {
                if (AssetDatabase.LoadAssetAtPath<Mesh>(RockMeshDir + "/Rock_0.asset") != null)
                    Build();
            }
            else
            {
                // Prefab exists: still make sure the open scene is set up for it.
                SetUpScene(AssetDatabase.LoadAssetAtPath<GameObject>(TowerPrefabPath));
            }
        };
    }

    [MenuItem("Tools/Towers/Build Water Elemental")]
    public static void Build()
    {
        rocks = LoadMeshes("Rock_", 6);
        shards = LoadMeshes("Shard_", 4);
        blob = AssetDatabase.LoadAssetAtPath<Mesh>(BlobMeshPath);
        if (rocks.Count < 6 || shards.Count < 4 || blob == null)
        {
            Debug.LogError("Water Elemental needs the Earth and Fire Elemental meshes. Build those first (Tools > Towers).");
            return;
        }

        EnsureFolder("Assets/Towers");
        EnsureFolder(Root);
        EnsureFolder(MatDir);
        BuildMaterials();

        var frost = BuildFrostPrefab();
        var shatter = BuildShatterPrefab();
        var shard = BuildShardPrefab(shatter);
        var tower = BuildTowerPrefab(shard, frost);

        AssetDatabase.SaveAssets();
        SetUpScene(tower);
        TowerIconRenderer.RenderWaterIconIfNeeded();
        Debug.Log("Water Elemental built at " + TowerPrefabPath);
    }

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

    // ---------------------------------------------------------------- materials

    private static void BuildMaterials()
    {
        water = Lit("Water", new Color(0.18f, 0.6f, 0.85f), 0.92f, new Color(0.02f, 0.12f, 0.2f));
        waterDeep = Lit("WaterDeep", new Color(0.07f, 0.34f, 0.62f), 0.9f, new Color(0f, 0.05f, 0.12f));
        foam = Lit("Foam", new Color(0.82f, 0.95f, 1f), 0.55f, new Color(0.05f, 0.1f, 0.14f));
        ice = Lit("Ice", new Color(0.72f, 0.92f, 1f), 0.96f, new Color(0.25f, 0.55f, 0.85f));
        eye = Lit("WaterEye", new Color(1f, 0.3f, 0.65f), 0.6f, new Color(2.2f, 0.4f, 1.2f));

        waterParticle = LoadOrCreate(MatDir + "/WaterParticle.mat", "Universal Render Pipeline/Particles/Unlit");
        waterParticle.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(SoftTexturePath));
        waterParticle.SetColor("_BaseColor", Color.white);
        waterParticle.SetFloat("_Surface", 1f);
        waterParticle.SetFloat("_Blend", 2f); // additive
        waterParticle.SetOverrideTag("RenderType", "Transparent");
        waterParticle.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
        waterParticle.SetInt("_DstBlend", (int)BlendMode.One);
        waterParticle.SetInt("_ZWrite", 0);
        waterParticle.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        waterParticle.renderQueue = (int)RenderQueue.Transparent;
        EditorUtility.SetDirty(waterParticle);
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

    // Ice crystals clinging to a frozen ghost, with a few snowflakes drifting off.
    private static GameObject BuildFrostPrefab()
    {
        var go = new GameObject("Frost Effect");
        for (int i = 0; i < 6; i++)
        {
            float a = i / 6f * 360f;
            var pivot = Pivot(go.transform, "Crystal", Quaternion.Euler(0f, a, 0f) * new Vector3(0f, (i % 2) * 0.12f - 0.05f, 0.32f));
            pivot.localRotation = Quaternion.Euler(0f, a, 0f) * Quaternion.Euler(55f + (i % 3) * 10f, 0f, 0f);
            float h = 0.22f + (i % 3) * 0.06f;
            Part(pivot, "Ice", shards[i % shards.Count], ice, new Vector3(0f, h * 0.5f, 0f), new Vector3(0.08f, h, 0.08f), Vector3.zero, false);
        }

        var snow = Particles(go.transform, "Snow", Vector3.zero, Quaternion.Euler(-90f, 0f, 0f));
        var main = snow.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.1f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.15f, 0.4f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.1f);
        main.gravityModifier = 0.05f;
        main.maxParticles = 20;
        var emission = snow.emission;
        emission.rateOverTime = 10f;
        var shape = snow.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.35f;
        IceColors(snow);

        var prefab = PrefabUtility.SaveAsPrefabAsset(go, FrostPrefabPath);
        Object.DestroyImmediate(go);
        return prefab;
    }

    private static ParticleSystem BuildShatterPrefab()
    {
        var go = new GameObject("Ice Shatter");
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.loop = false;
        main.duration = 0.2f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.6f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(1.5f, 3.2f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.14f);
        main.gravityModifier = 0.8f;
        main.maxParticles = 20;
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.85f, 0.97f, 1f), new Color(0.4f, 0.8f, 1f));
        var emission = ps.emission;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)14) });
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.1f;
        IceColors(ps);
        var r = go.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = waterParticle;
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;

        var prefab = PrefabUtility.SaveAsPrefabAsset(go, ShatterPrefabPath);
        Object.DestroyImmediate(go);
        return prefab.GetComponent<ParticleSystem>();
    }

    private static IceShardProjectile BuildShardPrefab(ParticleSystem shatter)
    {
        var go = new GameObject("Ice Shard");
        // The shard mesh points up (+Y); tip it forward so it flies point-first along +Z.
        var visual = Pivot(go.transform, "Visual", Vector3.zero);
        visual.localRotation = Quaternion.Euler(90f, 0f, 0f);
        Part(visual, "Shard", shards[1], ice, Vector3.zero, new Vector3(0.12f, 0.42f, 0.12f), Vector3.zero, false);
        Part(visual, "Back Shard", shards[3], ice, new Vector3(0f, -0.12f, 0.03f), new Vector3(0.08f, 0.22f, 0.08f), new Vector3(0f, 0f, 25f), false);

        var trail = Particles(go.transform, "Frost Trail", Vector3.zero, Quaternion.identity);
        var main = trail.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.25f, 0.45f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0f, 0.2f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.1f, 0.2f);
        main.maxParticles = 60;
        var emission = trail.emission;
        emission.rateOverTime = 50f;
        var shape = trail.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.05f;
        IceColors(trail);

        var proj = go.AddComponent<IceShardProjectile>();
        var so = new SerializedObject(proj);
        so.FindProperty("visual").objectReferenceValue = visual;
        so.FindProperty("trail").objectReferenceValue = trail;
        so.FindProperty("shatterPrefab").objectReferenceValue = shatter;
        so.ApplyModifiedPropertiesWithoutUndo();

        var prefab = PrefabUtility.SaveAsPrefabAsset(go, ShardPrefabPath);
        Object.DestroyImmediate(go);
        return prefab.GetComponent<IceShardProjectile>();
    }

    // ---------------------------------------------------------------- the elemental

    private static GameObject BuildTowerPrefab(IceShardProjectile shard, GameObject frost)
    {
        var root = new GameObject("Water Elemental");
        var rng = new System.Random(23);
        float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
        var crests = new List<Transform>();
        var tentacles = new List<Transform>();

        // A curling wave crest: pivot at its base so it can swell; foam on the tip.
        void Crest(Transform parent, Vector3 pos, float height, float width, Vector3 euler, Material mat)
        {
            var pivot = Pivot(parent, "Wave Crest", pos);
            pivot.localRotation = Quaternion.Euler(euler);
            pivot.localScale = new Vector3(width, height, width * 0.6f);
            Part(pivot, "Water", shards[crests.Count % shards.Count], mat, new Vector3(0f, 0.5f, 0f), Vector3.one, new Vector3(0f, R(0, 360), 0f), true);
            Part(pivot, "Foam", rocks[crests.Count % rocks.Count], foam, new Vector3(0f, 0.92f, 0.08f), new Vector3(0.7f, 0.18f, 0.9f), new Vector3(30f, 0f, 0f), false);
            crests.Add(pivot);
        }

        // --- Swirling water and foam at the base.
        var baseRoot = new GameObject("Base").transform;
        baseRoot.SetParent(root.transform, false);
        Part(baseRoot, "Swirl", blob, waterDeep, new Vector3(0f, 0.12f, 0f), new Vector3(1.05f, 1f, 0.95f), Vector3.zero, false);
        Part(baseRoot, "Swirl Light", blob, water, new Vector3(0f, 0.135f, 0f), new Vector3(0.75f, 1f, 0.68f), new Vector3(0f, 50f, 0f), false);
        for (int i = 0; i < 10; i++)
        {
            float a = i / 10f * Mathf.PI * 2f + R(-0.15f, 0.15f);
            float r = R(0.78f, 0.95f);
            Part(baseRoot, "Foam", rocks[i % rocks.Count], foam, new Vector3(Mathf.Cos(a) * r, 0.14f, Mathf.Sin(a) * r),
                new Vector3(R(0.16f, 0.26f), R(0.05f, 0.09f), R(0.14f, 0.22f)), new Vector3(0f, R(0, 360), 0f), false);
        }

        // --- Rig: everything that turns to face the target.
        var rig = new GameObject("Rig").transform;
        rig.SetParent(root.transform, false);

        // The wave column sways from its base.
        var body = Pivot(rig, "Body", new Vector3(0f, 0.12f, 0f));
        const int segments = 8;
        for (int i = 0; i < segments; i++)
        {
            float t = i / (segments - 1f);
            // Leans back, then curls forward under the creature, like a breaking wave.
            var pos = new Vector3(Mathf.Sin(t * 3f) * 0.06f, 0.1f + t * 1.55f, -Mathf.Sin(t * Mathf.PI) * 0.28f + t * 0.12f);
            float w = Mathf.Lerp(0.95f, 0.5f, t);
            Part(body, "Column", rocks[i % rocks.Count], i % 2 == 0 ? water : waterDeep, pos,
                new Vector3(w, 0.5f, w * 0.85f), new Vector3(R(-6, 6), i * 32f, R(-6, 6)), true);
            if (i < segments - 1)
            {
                float side = i % 2 == 0 ? 1f : -1f;
                Crest(body, pos + new Vector3(side * w * 0.35f, -0.05f, -w * 0.2f), R(0.45f, 0.7f) * Mathf.Lerp(1.2f, 0.7f, t), 0.32f,
                    new Vector3(45f + R(-8, 8), side * 25f, -side * R(20f, 35f)), i % 3 == 0 ? waterDeep : water);
            }
        }
        // Low breaking waves around the foot.
        for (int i = 0; i < 4; i++)
        {
            float a = i * 90f + 45f;
            var dir = Quaternion.Euler(0f, a, 0f) * Vector3.forward;
            Crest(body, dir * 0.45f, 0.5f, 0.38f, new Vector3(0f, a, 0f) * 1f + new Vector3(50f, 0f, 0f), water);
        }

        // Upper body sits on top of the column, leaning forward.
        var torso = Pivot(body, "Torso", new Vector3(0f, 1.75f, 0.12f));
        torso.localRotation = Quaternion.Euler(18f, 0f, 0f);
        Part(torso, "Chest", rocks[0], water, Vector3.zero, new Vector3(0.95f, 0.7f, 0.85f), new Vector3(0, 15, 0), true);
        Part(torso, "Belly", rocks[2], waterDeep, new Vector3(0f, -0.25f, 0.1f), new Vector3(0.7f, 0.45f, 0.6f), new Vector3(0, -20, 0), true);
        // Ice armour and the ridge of ice spikes down the back.
        Part(torso, "Ice Plate", rocks[4], ice, new Vector3(0.32f, 0.2f, -0.05f), new Vector3(0.45f, 0.3f, 0.5f), new Vector3(10, 30, -15), true);
        Part(torso, "Ice Plate", rocks[1], ice, new Vector3(-0.2f, 0.25f, -0.15f), new Vector3(0.4f, 0.26f, 0.45f), new Vector3(-10, -20, 15), true);
        for (int i = 0; i < 7; i++)
        {
            float u = i / 6f;
            var p = new Vector3(Mathf.Lerp(0.3f, -0.25f, u) + R(-0.05f, 0.05f), 0.3f + Mathf.Sin(u * Mathf.PI) * 0.08f, Mathf.Lerp(0.25f, -0.35f, u));
            float h = R(0.28f, 0.45f) * (1f - Mathf.Abs(u - 0.4f) * 0.6f);
            var spike = Pivot(torso, "Ice Spike", p);
            spike.localRotation = Quaternion.Euler(-25f + R(-10, 10), R(-20, 20), R(-15, 15));
            Part(spike, "Ice", shards[i % shards.Count], ice, new Vector3(0f, h * 0.5f, 0f), new Vector3(h * 0.4f, h, h * 0.4f), Vector3.zero, true);
        }

        // Head: long, pale, shark-like snout with glowing pink eyes and a fin on top.
        var head = Pivot(torso, "Head", new Vector3(0.05f, 0.18f, 0.55f));
        head.localRotation = Quaternion.Euler(-12f, 0f, 0f);
        Part(head, "Skull", rocks[3], foam, Vector3.zero, new Vector3(0.34f, 0.3f, 0.55f), new Vector3(0, 0, 0), true);
        Part(head, "Snout", rocks[5], foam, new Vector3(0f, -0.02f, 0.25f), new Vector3(0.24f, 0.18f, 0.32f), new Vector3(8, 0, 0), true);
        Part(head, "Jaw", rocks[1], waterDeep, new Vector3(0f, -0.14f, 0.16f), new Vector3(0.26f, 0.1f, 0.4f), new Vector3(12, 0, 0), true);
        for (int i = 0; i < 4; i++)
            Part(head, "Tooth", shards[i % shards.Count], foam, new Vector3((i - 1.5f) * 0.05f, -0.1f, 0.3f), new Vector3(0.03f, 0.07f, 0.03f), new Vector3(180f, 0f, 0f), false);
        Part(head, "Eye L", rocks[0], eye, new Vector3(-0.13f, 0.06f, 0.18f), new Vector3(0.07f, 0.04f, 0.05f), new Vector3(0, -20, -15), false);
        Part(head, "Eye R", rocks[1], eye, new Vector3(0.13f, 0.06f, 0.18f), new Vector3(0.07f, 0.04f, 0.05f), new Vector3(0, 20, 15), false);
        Part(head, "Fin", shards[2], ice, new Vector3(0f, 0.18f, -0.05f), new Vector3(0.06f, 0.3f, 0.22f), new Vector3(-35f, 0, 0), true);

        // Big crab claw on the right: it forms the ice and hurls it.
        var arm = Pivot(torso, "Claw Arm", new Vector3(0.55f, 0.05f, 0.1f));
        Part(arm, "Upper", rocks[2], water, new Vector3(0.08f, -0.25f, 0f), new Vector3(0.32f, 0.45f, 0.32f), new Vector3(0, 20, -8), true);
        Part(arm, "Forearm", rocks[5], waterDeep, new Vector3(0.12f, -0.6f, 0.04f), new Vector3(0.36f, 0.42f, 0.36f), new Vector3(0, -15, 0), true);
        Part(arm, "Forearm Ice", rocks[4], ice, new Vector3(0.2f, -0.58f, 0.1f), new Vector3(0.24f, 0.3f, 0.2f), new Vector3(0, 30, 10), true);
        Part(arm, "Claw Palm", rocks[3], foam, new Vector3(0.14f, -0.92f, 0.08f), new Vector3(0.5f, 0.55f, 0.42f), new Vector3(0, 10, 0), true);
        var upper = Pivot(arm, "Pincer Upper", new Vector3(0.05f, -1.12f, 0.12f));
        upper.localRotation = Quaternion.Euler(165f, 0f, 18f);
        Part(upper, "Ice", shards[0], ice, new Vector3(0f, 0.22f, 0f), new Vector3(0.16f, 0.48f, 0.16f), Vector3.zero, true);
        var lower = Pivot(arm, "Pincer Lower", new Vector3(0.24f, -1.1f, 0.1f));
        lower.localRotation = Quaternion.Euler(165f, 0f, -22f);
        Part(lower, "Ice", shards[2], foam, new Vector3(0f, 0.18f, 0f), new Vector3(0.13f, 0.38f, 0.13f), Vector3.zero, true);
        var held = Pivot(arm, "Held Shard", new Vector3(0.14f, -1.22f, 0.16f));
        Part(held, "Ice", shards[1], ice, Vector3.zero, new Vector3(0.12f, 0.42f, 0.12f), new Vector3(90f, 0f, 0f), false);

        // Tentacles on the left, curling out and up.
        for (int k = 0; k < 4; k++)
        {
            var parent = Pivot(torso, "Tentacle", new Vector3(-0.42f, 0.1f - k * 0.12f, 0.15f - k * 0.08f));
            parent.localRotation = Quaternion.Euler(R(-25f, 25f) + k * 12f, R(-30f, 30f), 55f + k * 12f);
            float curl = (k % 2 == 0 ? 1f : -1f) * R(18f, 28f);
            float len = R(0.17f, 0.22f) * (k == 0 ? 1.2f : 1f);
            var seg = parent;
            for (int i = 0; i < 6; i++)
            {
                float w = Mathf.Lerp(0.16f, 0.06f, i / 5f);
                var next = Pivot(seg, "Segment", i == 0 ? Vector3.zero : new Vector3(0f, len, 0f));
                next.localRotation = Quaternion.Euler(R(-6f, 6f), 0f, curl);
                Part(next, "Flesh", rocks[(k + i) % rocks.Count], i % 2 == 0 ? water : waterDeep, new Vector3(0f, len * 0.5f, 0f), new Vector3(w, len * 1.25f, w), Vector3.zero, true);
                tentacles.Add(next);
                seg = next;
            }
            Part(seg, "Tip", shards[k % shards.Count], water, new Vector3(0f, len + 0.08f, 0f), new Vector3(0.06f, 0.18f, 0.06f), Vector3.zero, false);
        }

        // Spray and droplets around the base.
        var spray = Particles(root.transform, "Spray", new Vector3(0f, 0.2f, 0f), Quaternion.Euler(-90f, 0f, 0f));
        var main = spray.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 0.9f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.8f, 1.6f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.12f);
        main.gravityModifier = 0.9f;
        main.maxParticles = 40;
        var emission = spray.emission;
        emission.rateOverTime = 14f;
        var shape = spray.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 35f;
        shape.radius = 0.7f;
        IceColors(spray);

        var lightGo = new GameObject("Water Glow");
        lightGo.transform.SetParent(root.transform, false);
        lightGo.transform.localPosition = new Vector3(0f, 1.6f, 0.4f);
        var light = lightGo.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = new Color(0.4f, 0.8f, 1f);
        light.range = 3f;
        light.intensity = 1.2f;
        light.shadows = LightShadows.None;

        // --- Behaviour
        var tower = root.AddComponent<WaterElementalTower>();
        var so = new SerializedObject(tower);
        so.FindProperty("shardPrefab").objectReferenceValue = shard;
        so.FindProperty("frostEffectPrefab").objectReferenceValue = frost;
        so.FindProperty("rig").objectReferenceValue = rig;
        so.FindProperty("body").objectReferenceValue = body;
        so.FindProperty("throwArm").objectReferenceValue = arm;
        so.FindProperty("heldShard").objectReferenceValue = held;
        var tArr = so.FindProperty("tentacleSegments");
        tArr.arraySize = tentacles.Count;
        for (int i = 0; i < tentacles.Count; i++)
            tArr.GetArrayElementAtIndex(i).objectReferenceValue = tentacles[i];
        var cArr = so.FindProperty("waveCrests");
        cArr.arraySize = crests.Count;
        for (int i = 0; i < crests.Count; i++)
            cArr.GetArrayElementAtIndex(i).objectReferenceValue = crests[i];
        so.ApplyModifiedPropertiesWithoutUndo();

        root.transform.localScale = Vector3.one * ModelScale;

        var prefab = PrefabUtility.SaveAsPrefabAsset(root, TowerPrefabPath);
        Object.DestroyImmediate(root);
        return prefab;
    }

    // ---------------------------------------------------------------- scene

    // Points the shop's Water card at the prefab and makes water ponds require standing in the water.
    private static void SetUpScene(GameObject prefab)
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

                foreach (var blocker in go.GetComponentsInChildren<PlacementBlocker>(true))
                {
                    if (blocker.AreaKind != PlacementBlocker.Kind.Water)
                        continue;
                    var so = new SerializedObject(blocker);
                    var margin = so.FindProperty("insideMargin");
                    if (margin.floatValue > 0f)
                        continue; // already set (by hand or by an earlier run)

                    var source = so.FindProperty("boundsSource").objectReferenceValue as Renderer;
                    float halfSize = source != null
                        ? Mathf.Min(source.bounds.extents.x, source.bounds.extents.z)
                        : blocker.WorldRadius;
                    margin.floatValue = Mathf.Max(0.2f, halfSize * PondInsideShare);
                    so.ApplyModifiedPropertiesWithoutUndo();
                    changed = true;
                }
            }

            if (changed)
            {
                EditorSceneManager.MarkSceneDirty(scene);
                Debug.Log("Water Elemental set up in " + scene.name + " (shop card, pond shore margins). Save the scene to keep it.");
            }
        }
    }

    // ---------------------------------------------------------------- helpers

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
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.85f, 0.97f, 1f), new Color(0.35f, 0.75f, 1f));

        var r = go.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = waterParticle;
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;
        return ps;
    }

    private static void IceColors(ParticleSystem ps)
    {
        var col = ps.colorOverLifetime;
        col.enabled = true;
        var g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(new Color(0.95f, 1f, 1f), 0f), new GradientColorKey(new Color(0.4f, 0.8f, 1f), 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.9f, 0.1f), new GradientAlphaKey(0f, 1f) });
        col.color = g;
    }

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
