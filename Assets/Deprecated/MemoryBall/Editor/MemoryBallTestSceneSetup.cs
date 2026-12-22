using System;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public static class MemoryBallTestSceneSetup
{
    private const string Folder = "Assets/Memories/MemoryBall";
    private const string PrefabFolder = Folder + "/Prefabs";
    private const string MaterialFolder = Folder + "/Materials";
    private const string MeshFolder = Folder + "/Meshes";
    private const string SetupFolder = Folder + "/Setup";
    private const string Scene = "Assets/Deprecated/Scenes/MemoryBallTest.unity";

    [MenuItem("Tools/Memory Ball/Set Up Test Scene")]
    public static void Install()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        var scene = EditorSceneManager.OpenScene(Scene);
        Material coreMaterial = Material("Core", "Universal Render Pipeline/Lit");
        coreMaterial.EnableKeyword("_EMISSION");
        coreMaterial.SetColor("_BaseColor", new Color(0.03f, 0.45f, 1f));
        coreMaterial.SetColor("_EmissionColor", new Color(0.03f, 0.45f, 1f));
        coreMaterial.SetFloat("_Smoothness", 0.85f);
        Material ringMaterial = Material("Rings", "Universal Render Pipeline/Unlit");
        ringMaterial.SetColor("_BaseColor", new Color(0.03f, 0.45f, 1f));
        Material sparkleMaterial = Material("Sparkles", "Universal Render Pipeline/Particles/Unlit");
        EditorUtility.SetDirty(coreMaterial);
        EditorUtility.SetDirty(ringMaterial);

        string prefabPath = PrefabFolder + "/MemoryBall.prefab";
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        if (prefab == null)
        {
            var ball = new GameObject("MemoryBall");
            var pickup = ball.AddComponent<MemoryBallPickup>();
            var zone = ball.GetComponent<SphereCollider>();
            zone.isTrigger = true;
            zone.radius = 1.1f;

            var interactable = ball.AddComponent<Interactable>();
            string interactionPath = SetupFolder + "/MemoryBallInteraction.asset";
            var interaction = AssetDatabase.LoadAssetAtPath<InteractionData>(interactionPath);
            if (interaction == null)
            {
                interaction = ScriptableObject.CreateInstance<InteractionData>();
                AssetDatabase.CreateAsset(interaction, interactionPath);
            }
            interaction.name = "MemoryBallInteraction";
            EditorUtility.SetDirty(interaction);
            interactable.interaction = interaction;
            interactable.zone = zone;
            interactable.interactOnlyOnce = true;
            interactable.onInteracted = new UnityEngine.Events.UnityEvent();
            UnityEventTools.AddPersistentListener(interactable.onInteracted, pickup.Collect);

            var visual = new GameObject("Floating Visual").transform;
            visual.SetParent(ball.transform, false);
            var sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            sphere.name = "Glowing Core";
            sphere.transform.SetParent(visual, false);
            sphere.transform.localScale = Vector3.one * 0.42f;
            UnityEngine.Object.DestroyImmediate(sphere.GetComponent<Collider>());
            var core = sphere.GetComponent<Renderer>();
            core.sharedMaterial = coreMaterial;

            var rings = new[]
            {
                Ring(visual, ringMaterial, "Inner Ring", 0.30f, 0.012f, new Vector3(24f, 0f, 20f)),
                Ring(visual, ringMaterial, "Outer Ring", 0.38f, 0.008f, new Vector3(65f, 0f, -32f))
            };
            var light = new GameObject("Blue Glow").AddComponent<Light>();
            light.transform.SetParent(visual, false);
            light.type = LightType.Point;
            light.color = new Color(0.03f, 0.45f, 1f);
            light.range = 2.2f;
            light.intensity = 1f;

            var effect = ball.AddComponent<MemoryBallVisual>();
            var settings = new SerializedObject(effect);
            settings.FindProperty("floatingVisual").objectReferenceValue = visual;
            settings.FindProperty("core").objectReferenceValue = core;
            var ringSettings = settings.FindProperty("rings");
            ringSettings.arraySize = rings.Length;
            for (int i = 0; i < rings.Length; i++)
                ringSettings.GetArrayElementAtIndex(i).objectReferenceValue = rings[i];
            settings.FindProperty("motes").objectReferenceValue = Particles(visual, sparkleMaterial, false);
            settings.FindProperty("burst").objectReferenceValue = Particles(ball.transform, sparkleMaterial, true);
            settings.FindProperty("glow").objectReferenceValue = light;
            settings.ApplyModifiedPropertiesWithoutUndo();

            var pickupSettings = new SerializedObject(pickup);
            pickupSettings.FindProperty("visual").objectReferenceValue = effect;
            pickupSettings.ApplyModifiedPropertiesWithoutUndo();

            prefab = PrefabUtility.SaveAsPrefabAsset(ball, prefabPath);
            UnityEngine.Object.DestroyImmediate(ball);
            if (prefab == null) throw new InvalidOperationException("Could not save MemoryBall.");
        }

        ConfigurePickupPrefab(prefabPath);
        EnsureSceneBall("MemoryBall", prefab, scene, new Vector3(0f, 0.85f, 1.2f));

        CreateDreamBallIfMissing(scene, sparkleMaterial);

        if (UnityEngine.Object.FindFirstObjectByType<PlayerController>() == null)
        {
            var player = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/PF_Player.prefab");
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(player, scene);
            instance.transform.position = new Vector3(0f, 0.1f, -2.2f);
        }

        if (GameObject.Find("Test Floor") == null)
        {
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.name = "Test Floor";
            floor.transform.position = Vector3.down * 0.15f;
            floor.transform.localScale = new Vector3(12f, 0.3f, 12f);
            floor.layer = 0;
        }

        Camera camera = Camera.main;
        if (camera != null)
        {
            camera.transform.position = new Vector3(0f, 2.8f, -5.6f);
            camera.transform.LookAt(new Vector3(0f, 0.6f, 0f));
            camera.GetUniversalAdditionalCameraData().renderPostProcessing = true;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.035f, 0.045f, 0.075f);
        }

        string profilePath = SetupFolder + "/MemoryBallTestBloom.asset";
        var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(profilePath);
        if (profile == null)
        {
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, profilePath);
            var bloom = profile.Add<Bloom>();
            bloom.intensity.Override(0.42f);
            bloom.threshold.Override(0.8f);
            AssetDatabase.AddObjectToAsset(bloom, profile);
        }

        profile.name = "MemoryBallTestBloom";
        EditorUtility.SetDirty(profile);

        var volumeObject = GameObject.Find("Memory Ball Bloom");
        if (volumeObject == null)
        {
            volumeObject = new GameObject("Memory Ball Bloom");
        }
        var volume = volumeObject.GetComponent<Volume>();
        if (volume == null) volume = volumeObject.AddComponent<Volume>();
        volume.isGlobal = true;
        volume.sharedProfile = profile;

        AssetDatabase.SaveAssets();
        if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save MemoryBallTest.");
        Debug.Log("MemoryBall prefab and test scene saved.");
    }

    private static void CreateDreamBallIfMissing(UnityEngine.SceneManagement.Scene scene, Material sparkleMaterial)
    {
        const string prefabPath = PrefabFolder + "/DreamMemoryBall.prefab";
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        if (prefab == null)
        {
            Material coreMaterial = Material("DreamCore", "Universal Render Pipeline/Lit");
            Color violetBlue = new Color(0.35f, 0.16f, 1f);
            coreMaterial.EnableKeyword("_EMISSION");
            coreMaterial.SetColor("_BaseColor", violetBlue);
            coreMaterial.SetColor("_EmissionColor", violetBlue * 1.8f);
            coreMaterial.SetFloat("_Smoothness", 0.95f);
            EditorUtility.SetDirty(coreMaterial);

            Material goldRingMaterial = Material("DreamGoldRings", "Universal Render Pipeline/Unlit");
            Color gold = new Color(1.35f, 0.78f, 0.22f);
            goldRingMaterial.SetColor("_BaseColor", gold);
            EditorUtility.SetDirty(goldRingMaterial);

            Material crackMaterial = Material("DreamCracks", "Universal Render Pipeline/Unlit");
            crackMaterial.SetColor("_BaseColor", Color.white);
            EditorUtility.SetDirty(crackMaterial);

            Mesh crystalMesh = CreateCrystalMesh();
            var ball = new GameObject("DreamMemoryBall");
            var pickup = ball.AddComponent<MemoryBallPickup>();
            var zone = ball.GetComponent<SphereCollider>();
            zone.isTrigger = true;
            zone.radius = 1.1f;

            var interaction = AssetDatabase.LoadAssetAtPath<InteractionData>(SetupFolder + "/MemoryBallInteraction.asset");
            var interactable = ball.AddComponent<Interactable>();
            interactable.interaction = interaction;
            interactable.zone = zone;
            interactable.interactOnlyOnce = true;
            interactable.onInteracted = new UnityEngine.Events.UnityEvent();
            UnityEventTools.AddPersistentListener(interactable.onInteracted, pickup.Collect);

            var visual = new GameObject("Dreamlike Crystal").transform;
            visual.SetParent(ball.transform, false);
            var crystal = new GameObject("Amethyst Crystal");
            crystal.transform.SetParent(visual, false);
            crystal.transform.localScale = Vector3.one * 0.52f;
            var filter = crystal.AddComponent<MeshFilter>();
            filter.sharedMesh = crystalMesh;
            var core = crystal.AddComponent<MeshRenderer>();
            core.sharedMaterial = coreMaterial;

            var rings = new[]
            {
                Ring(visual, goldRingMaterial, "Golden Orbit", 0.65f, 0.045f, new Vector3(24f, 0f, 20f)),
                Ring(visual, goldRingMaterial, "Second Orbit", 0.74f, 0.035f, new Vector3(65f, 0f, -32f))
            };

            var shard = GameObject.CreatePrimitive(PrimitiveType.Cube);
            shard.name = "Orbiting Gold Shard";
            shard.transform.SetParent(rings[1].transform, false);
            shard.transform.localPosition = new Vector3(0.41f, 0f, 0f);
            shard.transform.localScale = Vector3.one * 0.055f;
            shard.transform.localRotation = Quaternion.Euler(45f, 45f, 45f);
            UnityEngine.Object.DestroyImmediate(shard.GetComponent<Collider>());
            shard.GetComponent<Renderer>().sharedMaterial = goldRingMaterial;

            LineRenderer[] cracks = CreateCracks(crystal.transform, crackMaterial);
            var light = new GameObject("Violet Inner Glow").AddComponent<Light>();
            light.transform.SetParent(visual, false);
            light.type = LightType.Point;
            light.color = new Color(0.48f, 0.24f, 1f);
            light.range = 2.6f;
            light.intensity = 0.8f;

            var effect = ball.AddComponent<MemoryBallVisual>();
            var effectSettings = new SerializedObject(effect);
            effectSettings.FindProperty("glowColor").colorValue = new Color(0.38f, 0.22f, 1f);
            effectSettings.FindProperty("floatingVisual").objectReferenceValue = visual;
            effectSettings.FindProperty("core").objectReferenceValue = core;
            var ringSettings = effectSettings.FindProperty("rings");
            ringSettings.arraySize = rings.Length;
            for (int i = 0; i < rings.Length; i++)
                ringSettings.GetArrayElementAtIndex(i).objectReferenceValue = rings[i];
            var crackSettings = effectSettings.FindProperty("cracks");
            crackSettings.arraySize = cracks.Length;
            for (int i = 0; i < cracks.Length; i++)
                crackSettings.GetArrayElementAtIndex(i).objectReferenceValue = cracks[i];
            effectSettings.FindProperty("crackColor").colorValue = new Color(0.62f, 0.35f, 1f);
            effectSettings.FindProperty("motes").objectReferenceValue = Particles(visual, sparkleMaterial, false);
            effectSettings.FindProperty("burst").objectReferenceValue = Particles(ball.transform, sparkleMaterial, true);
            effectSettings.FindProperty("glow").objectReferenceValue = light;
            effectSettings.ApplyModifiedPropertiesWithoutUndo();

            var pickupSettings = new SerializedObject(pickup);
            pickupSettings.FindProperty("visual").objectReferenceValue = effect;
            pickupSettings.ApplyModifiedPropertiesWithoutUndo();

            prefab = PrefabUtility.SaveAsPrefabAsset(ball, prefabPath);
            UnityEngine.Object.DestroyImmediate(ball);
            if (prefab == null) throw new InvalidOperationException("Could not save DreamMemoryBall.");
        }

        UpdateDreamBallPrefab(prefabPath);
        ConfigurePickupPrefab(prefabPath);
        EnsureSceneBall("DreamMemoryBall", prefab, scene, new Vector3(2.45f, 0.85f, 1.2f));
    }

    private static void EnsureSceneBall(string objectName, GameObject prefab, UnityEngine.SceneManagement.Scene scene, Vector3 position)
    {
        var instance = GameObject.Find(objectName);
        if (instance == null)
        {
            instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            instance.transform.position = position;
        }

        var pickup = instance.GetComponent<MemoryBallPickup>();
        if (pickup == null) pickup = instance.AddComponent<MemoryBallPickup>();

        var pickupSettings = new SerializedObject(pickup);
        pickupSettings.FindProperty("visual").objectReferenceValue = instance.GetComponent<MemoryBallVisual>();
        pickupSettings.ApplyModifiedPropertiesWithoutUndo();

        var interactable = instance.GetComponent<Interactable>();
        var zone = instance.GetComponent<Collider>();
        var interaction = AssetDatabase.LoadAssetAtPath<InteractionData>(SetupFolder + "/MemoryBallInteraction.asset");
        interactable.interaction = interaction;
        interactable.zone = zone;
        interactable.interactOnlyOnce = true;
        interactable.onInteracted = new UnityEngine.Events.UnityEvent();
        UnityEventTools.AddPersistentListener(interactable.onInteracted, pickup.Collect);

        PrefabUtility.RecordPrefabInstancePropertyModifications(pickup);
        PrefabUtility.RecordPrefabInstancePropertyModifications(interactable);
        EditorUtility.SetDirty(instance);
        EditorSceneManager.MarkSceneDirty(scene);
    }

    private static void ConfigurePickupPrefab(string prefabPath)
    {
        var root = PrefabUtility.LoadPrefabContents(prefabPath);
        if (prefabPath == PrefabFolder + "/MemoryBall.prefab")
        {
            var outerRing = root.transform.Find("Floating Visual/Outer Ring");
            if (outerRing != null) outerRing.localScale = Vector3.one * 0.9f;
        }

        var pickup = root.GetComponent<MemoryBallPickup>();
        if (pickup == null) pickup = root.AddComponent<MemoryBallPickup>();

        var visual = root.GetComponent<MemoryBallVisual>();
        var pickupSettings = new SerializedObject(pickup);
        pickupSettings.FindProperty("visual").objectReferenceValue = visual;
        pickupSettings.ApplyModifiedPropertiesWithoutUndo();

        var interactable = root.GetComponent<Interactable>();
        var zone = root.GetComponent<Collider>();
        var interaction = AssetDatabase.LoadAssetAtPath<InteractionData>(SetupFolder + "/MemoryBallInteraction.asset");
        if (interactable == null) interactable = root.AddComponent<Interactable>();
        interactable.interaction = interaction;
        interactable.zone = zone;
        interactable.interactOnlyOnce = true;
        interactable.onInteracted = new UnityEngine.Events.UnityEvent();
        UnityEventTools.AddPersistentListener(interactable.onInteracted, pickup.Collect);

        PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
        PrefabUtility.UnloadPrefabContents(root);
    }

    private static void UpdateDreamBallPrefab(string prefabPath)
    {
        Material crackMaterial = Material("DreamCracks", "Universal Render Pipeline/Unlit");
        crackMaterial.SetColor("_BaseColor", Color.white);
        EditorUtility.SetDirty(crackMaterial);

        var root = PrefabUtility.LoadPrefabContents(prefabPath);
        ConfigureDreamBallLines(root);
        PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
        PrefabUtility.UnloadPrefabContents(root);
    }

    private static void ConfigureDreamBallLines(GameObject root)
    {
        Material crackMaterial = AssetDatabase.LoadAssetAtPath<Material>(MaterialFolder + "/DreamCracks.mat");
        foreach (LineRenderer line in root.GetComponentsInChildren<LineRenderer>(true))
        {
            string objectName = line.gameObject.name;
            if (objectName == "Golden Orbit")
            {
                line.transform.localScale = Vector3.one;
                line.widthCurve = AnimationCurve.Constant(0f, 1f, 1f);
                line.widthMultiplier = 0.045f;
                SetOrbitRadius(line, 0.65f);
            }
            else if (objectName == "Second Orbit")
            {
                line.transform.localScale = Vector3.one;
                line.widthCurve = AnimationCurve.Constant(0f, 1f, 1f);
                line.widthMultiplier = 0.035f;
                SetOrbitRadius(line, 0.74f);
            }
            else if (objectName.StartsWith("Glowing Crack "))
            {
                line.widthCurve = new AnimationCurve(new Keyframe(0f, 0.012f), new Keyframe(1f, 0.028f));
                line.widthMultiplier = 1f;
                line.sharedMaterial = crackMaterial;
            }
            EditorUtility.SetDirty(line);
            EditorUtility.SetDirty(line.transform);
        }
    }

    private static void SetOrbitRadius(LineRenderer line, float radius)
    {
        for (int point = 0; point < line.positionCount; point++)
        {
            float radians = point * 2f * Mathf.PI / line.positionCount;
            line.SetPosition(point, new Vector3(Mathf.Cos(radians) * radius, 0f, Mathf.Sin(radians) * radius));
        }
    }
    private static Mesh CreateCrystalMesh()
    {
        const string meshPath = MeshFolder + "/DreamCrystalMesh.asset";
        var existing = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
        if (existing != null) return existing;

        float t = (1f + Mathf.Sqrt(5f)) / 2f;
        Vector3[] sourceVertices =
        {
            new Vector3(-1, t, 0), new Vector3(1, t, 0), new Vector3(-1, -t, 0), new Vector3(1, -t, 0),
            new Vector3(0, -1, t), new Vector3(0, 1, t), new Vector3(0, -1, -t), new Vector3(0, 1, -t),
            new Vector3(t, 0, -1), new Vector3(t, 0, 1), new Vector3(-t, 0, -1), new Vector3(-t, 0, 1)
        };
        int[] faces =
        {
            0,11,5, 0,5,1, 0,1,7, 0,7,10, 0,10,11,
            1,5,9, 5,11,4, 11,10,2, 10,7,6, 7,1,8,
            3,9,4, 3,4,2, 3,2,6, 3,6,8, 3,8,9,
            4,9,5, 2,4,11, 6,2,10, 8,6,7, 9,8,1
        };
        var vertices = new Vector3[faces.Length];
        var triangles = new int[faces.Length];
        for (int i = 0; i < faces.Length; i++)
        {
            vertices[i] = sourceVertices[faces[i]].normalized;
            triangles[i] = i;
        }

        var mesh = new Mesh { name = "Dream Crystal Facets" };
        mesh.vertices = vertices;
        mesh.triangles = triangles;
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        AssetDatabase.CreateAsset(mesh, meshPath);
        return mesh;
    }

    private static LineRenderer[] CreateCracks(Transform crystal, Material material)
    {
        var lines = new LineRenderer[8];
        const float radius = 0.505f;
        for (int crackIndex = 0; crackIndex < lines.Length; crackIndex++)
        {
            var line = new GameObject("Glowing Crack " + (crackIndex + 1)).AddComponent<LineRenderer>();
            line.transform.SetParent(crystal, false);
            line.useWorldSpace = false;
            line.sharedMaterial = material;
            line.positionCount = 5;
            line.startWidth = 0.009f;
            line.endWidth = 0.02f;
            line.widthMultiplier = 0f;
            line.numCapVertices = 2;

            float angle = crackIndex * Mathf.PI / 4f;
            for (int point = 0; point < line.positionCount; point++)
            {
                float distance = (point / 4f) * 0.47f;
                float bend = point == 2 ? (crackIndex % 2 == 0 ? 0.035f : -0.035f) : 0f;
                float x = Mathf.Cos(angle) * distance - Mathf.Sin(angle) * bend;
                float y = Mathf.Sin(angle) * distance + Mathf.Cos(angle) * bend;
                float z = -Mathf.Sqrt(Mathf.Max(0.001f, radius * radius - x * x - y * y)) - 0.004f;
                line.SetPosition(point, new Vector3(x, y, z));
            }
            lines[crackIndex] = line;
        }
        return lines;
    }

    private static Material Material(string name, string shaderName)
    {
        string path = MaterialFolder + "/" + name + ".mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material != null) return material;
        var shader = Shader.Find(shaderName);
        if (shader == null) throw new InvalidOperationException("Missing shader " + shaderName);
        material = new Material(shader);
        AssetDatabase.CreateAsset(material, path);
        return material;
    }

    private static LineRenderer Ring(Transform parent, Material material, string name, float radius, float width, Vector3 angle)
    {
        var ring = new GameObject(name).AddComponent<LineRenderer>();
        ring.transform.SetParent(parent, false);
        ring.transform.localEulerAngles = angle;
        ring.useWorldSpace = false;
        ring.loop = true;
        ring.widthMultiplier = width;
        ring.sharedMaterial = material;
        ring.positionCount = 64;
        for (int point = 0; point < ring.positionCount; point++)
        {
            float radians = point * 2f * Mathf.PI / ring.positionCount;
            ring.SetPosition(point, new Vector3(Mathf.Cos(radians) * radius, 0f, Mathf.Sin(radians) * radius));
        }
        return ring;
    }

    private static ParticleSystem Particles(Transform parent, Material material, bool burst)
    {
        var obj = new GameObject(burst ? "Collection Burst" : "Drifting Sparkles");
        obj.transform.SetParent(parent, false);
        var particles = obj.AddComponent<ParticleSystem>();
        var main = particles.main;
        main.playOnAwake = !burst;
        main.loop = !burst;
        main.duration = burst ? 0.2f : 3f;
        main.startLifetime = burst ? new ParticleSystem.MinMaxCurve(0.35f, 0.8f) : new ParticleSystem.MinMaxCurve(0.9f, 1.7f);
        main.startSpeed = burst ? new ParticleSystem.MinMaxCurve(0.45f, 1.6f) : new ParticleSystem.MinMaxCurve(0.04f, 0.15f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.013f, 0.035f);
        main.startColor = new Color(0.1f, 0.65f, 1f);
        main.maxParticles = 64;
        var shape = particles.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = burst ? 0.08f : 0.34f;
        var emission = particles.emission;
        emission.rateOverTime = burst ? 0f : 13f;
        if (burst) emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)36) });
        var size = particles.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0f));
        particles.GetComponent<ParticleSystemRenderer>().sharedMaterial = material;
        return particles;
    }
}
