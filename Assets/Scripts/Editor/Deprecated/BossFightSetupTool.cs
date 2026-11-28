using System.Collections.Generic;   // gives us List
using Unity.Cinemachine;            // gives us CinemachineCamera and CinemachineBrain (the intro camera)
using UnityEditor;                  // gives us MenuItem, PrefabUtility, AssetDatabase, EditorBuildSettings (Editor only)
using UnityEditor.SceneManagement;  // gives us EditorSceneManager (to mark the scene as changed)
using UnityEngine;                  // gives us access to Unity classes (GameObject, Vector3, etc.)

// BOSS FIGHT SETUP TOOL (Editor only, never in the built game)
// Builds a ready-to-play PLACEHOLDER boss fight in the scene that is open now, with grey boxes you can later
// swap for real models. Open "Boss Level", then click:  Tools > Boss Fight > Create Placeholder Setup
//
// What it creates:
//   - The platform prefab (Assets/Prefabs Boss/BossPlatform.prefab), only if it doesn't exist yet.
//   - A start ledge, a dark "ground" far below (just a picture, no collider) and the boss on a pedestal.
//   - 3 rounds, each harder:  Round 1 gentle climb, Round 2 steeper climb whose platforms sink again,
//     Round 3 a higher zig-zag climbing path with faster platforms.
//   - An intro camera (Cinemachine) that looks at the boss for 3 seconds.
//   - The Player and GameManager prefabs if the scene has none, and a CinemachineBrain on the Main Camera.
//   - Adds the open scene to the Build Profiles scene list, so Level 3's portal can load it.
// It never deletes or overwrites anything that already exists.

public static class BossFightSetupTool // "static" = only holds functions, it is never put on an object
{
    private const string PrefabFolder = "Assets/Prefabs Boss";
    private const string PlatformPrefabPath = PrefabFolder + "/BossPlatform.prefab";
    private const string PlayerPrefabPath = "Assets/Prefabs Player/Player.prefab";
    private const string GameManagerPrefabPath = "Assets/Prefabs Player/GameManager.prefab";

    // The menu entry. Unity calls this when it is clicked.
    [MenuItem("Tools/Boss Fight/Create Placeholder Setup")]
    private static void CreateSetup()
    {
        if (Object.FindAnyObjectByType<BossRoundFight>() != null)
        {
            EditorUtility.DisplayDialog("Boss Fight", "This scene already has a BossRoundFight. Nothing was created.", "OK");
            return;
        }

        RisingPlatform platformPrefab = GetOrCreatePlatformPrefab();

        // ---- The level ------------------------------------------------------------
        GameObject root = new GameObject("Boss Fight");
        Undo.RegisterCreatedObjectUndo(root, "Create Boss Fight"); // Ctrl+Z removes everything again

        // Start ledge: the player starts on it. Its top is at height 0.
        GameObject startLedge = CreateBox("Start Ledge", root.transform, new Vector3(0f, -0.5f, -1.5f), new Vector3(5f, 1f, 5f));
        // The "ground" the platforms rise out of: only a picture (no collider), so falling still restarts the round.
        GameObject ground = CreateBox("Ground (visual only)", root.transform, new Vector3(0f, -4f, 15f), new Vector3(30f, 0.2f, 40f));
        Object.DestroyImmediate(ground.GetComponent<Collider>());
        SetColor(ground, new Color(0.12f, 0.1f, 0.15f));

        // ---- Paths (one per round) ------------------------------------------------
        Vector3 pathStart = new Vector3(0f, 0f, 1f); // just in front of the start ledge
        // Every round climbs (Sinem: two flat levels in a row would feel the same). Each round the boss stands higher.
        // To make a round flat instead, set its path's Step Height to 0 and press Generate Points.
        BossPlatformPath path1 = CreatePath("Path Round 1 (gentle climb)", root.transform, pathStart, 5, 2.6f, 0.5f, 0f);
        BossPlatformPath path2 = CreatePath("Path Round 2 (climbing)", root.transform, pathStart, 6, 2.4f, 0.8f, 0f);
        BossPlatformPath path3 = CreatePath("Path Round 3 (climbing zig-zag)", root.transform, pathStart, 7, 2.3f, 1f, 2f);

        // ---- Points ---------------------------------------------------------------
        Transform playerStart = CreatePoint("Player Start", root.transform, new Vector3(0f, 0.05f, -2f));
        Transform boss1 = CreatePoint("Boss Point Round 1", root.transform, LastPoint(path1) + new Vector3(0f, 0f, 3f));
        Transform boss2 = CreatePoint("Boss Point Round 2", root.transform, LastPoint(path2) + new Vector3(0f, 0f, 3f));
        Transform boss3 = CreatePoint("Boss Point Round 3", root.transform, LastPoint(path3) + new Vector3(0f, 0f, 3f));
        // The boss points look back toward the player.
        boss1.rotation = Quaternion.LookRotation(Vector3.back);
        boss2.rotation = Quaternion.LookRotation(Vector3.back);
        boss3.rotation = Quaternion.LookRotation(Vector3.back);

        // ---- The boss -------------------------------------------------------------
        // "Boss Root" is what moves each round. The pedestal (to stand on) and the body (to hit) are its children,
        // side by side, so hitting the pedestal does NOT count as hitting the boss.
        GameObject bossRoot = new GameObject("Boss Root");
        bossRoot.transform.SetParent(root.transform, false);
        bossRoot.transform.SetPositionAndRotation(boss1.position, boss1.rotation);

        GameObject pedestal = CreateBox("Pedestal", bossRoot.transform, Vector3.zero, new Vector3(4f, 20f, 4f));
        pedestal.transform.localPosition = new Vector3(0f, -10f, 0f); // its top is at the boss's feet
        SetColor(pedestal, new Color(0.3f, 0.28f, 0.32f));

        GameObject body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        body.name = "Boss Body (placeholder)";
        body.transform.SetParent(bossRoot.transform, false);
        body.transform.localPosition = new Vector3(0f, 1.5f, 0f);
        body.transform.localScale = new Vector3(1.5f, 1.5f, 1.5f);
        SetColor(body, new Color(0.6f, 0.1f, 0.15f));
        body.AddComponent<BossHitTarget>();
        Stompable stompable = body.AddComponent<Stompable>(); // lets a stomp on its head count as a hit too
        stompable.stompDamage = 1f;

        // ---- Intro camera ---------------------------------------------------------
        GameObject introCameraObject = new GameObject("Intro Camera");
        introCameraObject.transform.SetParent(root.transform, false);
        introCameraObject.transform.position = boss1.position + new Vector3(4f, 3f, -6f);
        introCameraObject.transform.LookAt(body.transform.position);
        CinemachineCamera introCamera = introCameraObject.AddComponent<CinemachineCamera>();
        introCamera.Priority.Value = 100; // higher than the player's camera, so it wins while it is on
        introCameraObject.SetActive(false); // BossIntro switches it on during the intro

        BossIntro intro = root.AddComponent<BossIntro>();
        SerializedObject introData = new SerializedObject(intro); // the safe editor way to fill in private Inspector fields
        SerializedProperty shots = introData.FindProperty("shots");
        shots.arraySize = 1;
        shots.GetArrayElementAtIndex(0).FindPropertyRelative("cameraObject").objectReferenceValue = introCameraObject;
        shots.GetArrayElementAtIndex(0).FindPropertyRelative("seconds").floatValue = 3f;
        introData.ApplyModifiedPropertiesWithoutUndo();

        // ---- The fight ------------------------------------------------------------
        BossRoundFight fight = root.AddComponent<BossRoundFight>();
        SerializedObject fightData = new SerializedObject(fight);
        fightData.FindProperty("boss").objectReferenceValue = bossRoot.transform;
        fightData.FindProperty("intro").objectReferenceValue = intro;
        fightData.FindProperty("platformPrefab").objectReferenceValue = platformPrefab;

        SerializedProperty rounds = fightData.FindProperty("rounds");
        rounds.arraySize = 3;
        // label, path, boss point, between, warning, rise, lifetime, knockback height, knockback speed
        FillRound(rounds.GetArrayElementAtIndex(0), "Round 1 - gentle climb, platforms stay", path1, playerStart, boss1, 0.8f, 0.6f, 0.5f, 0f, 2f, 7f);
        FillRound(rounds.GetArrayElementAtIndex(1), "Round 2 - climbing, platforms sink", path2, playerStart, boss2, 0.6f, 0.5f, 0.4f, 6f, 2.5f, 9f);
        FillRound(rounds.GetArrayElementAtIndex(2), "Round 3 - zig-zag, fast", path3, playerStart, boss3, 0.45f, 0.4f, 0.3f, 4f, 3f, 10f);
        fightData.ApplyModifiedPropertiesWithoutUndo();

        // ---- Player, GameManager, camera brain ------------------------------------
        if (Object.FindAnyObjectByType<PlayerController>() == null) InstantiatePrefab(PlayerPrefabPath, playerStart.position);
        if (Object.FindAnyObjectByType<GameManager>() == null) InstantiatePrefab(GameManagerPrefabPath, Vector3.zero);

        Camera mainCamera = Camera.main;
        if (mainCamera != null && mainCamera.GetComponent<CinemachineBrain>() == null) mainCamera.gameObject.AddComponent<CinemachineBrain>();

        AddOpenSceneToBuildList();

        EditorSceneManager.MarkSceneDirty(root.scene); // so Unity asks to save the scene
        Selection.activeGameObject = root;
        Debug.Log("Boss Fight placeholder created. Save the scene (Ctrl+S) and press Play.", root);
    }

    // Fills in one round of the "rounds" list.
    private static void FillRound(SerializedProperty round, string label, BossPlatformPath path, Transform playerStart, Transform bossPoint,
                                  float between, float warning, float rise, float lifetime, float knockHeight, float knockSpeed)
    {
        round.FindPropertyRelative("label").stringValue = label;
        round.FindPropertyRelative("path").objectReferenceValue = path;
        round.FindPropertyRelative("playerStartPoint").objectReferenceValue = playerStart;
        round.FindPropertyRelative("bossPoint").objectReferenceValue = bossPoint;
        round.FindPropertyRelative("secondsBetweenPlatforms").floatValue = between;
        round.FindPropertyRelative("warningSeconds").floatValue = warning;
        round.FindPropertyRelative("riseSeconds").floatValue = rise;
        round.FindPropertyRelative("platformLifetimeSeconds").floatValue = lifetime;
        round.FindPropertyRelative("pauseBeforeRepeatSeconds").floatValue = 1f;
        round.FindPropertyRelative("knockbackHeight").floatValue = knockHeight;
        round.FindPropertyRelative("knockbackSpeed").floatValue = knockSpeed;
    }

    // Makes a path object with 'count' child spots (the same maths as BossPlatformPath > Generate Points).
    private static BossPlatformPath CreatePath(string name, Transform parent, Vector3 start, int count, float step, float height, float zigzag)
    {
        GameObject pathObject = new GameObject(name);
        pathObject.transform.SetParent(parent, false);
        pathObject.transform.localPosition = start;

        for (int i = 0; i < count; i++)
        {
            float side = 0f;
            if (zigzag > 0f)
            {
                if (i % 2 == 0) side = -zigzag * 0.5f;
                else side = zigzag * 0.5f;
            }

            GameObject point = new GameObject("Platform " + (i + 1));
            point.transform.SetParent(pathObject.transform, false);
            point.transform.localPosition = new Vector3(side, height * (i + 1), step * (i + 1));
        }

        return pathObject.AddComponent<BossPlatformPath>();
    }

    // The world position of a path's last spot.
    private static Vector3 LastPoint(BossPlatformPath path)
    {
        Transform pathTransform = path.transform;
        return pathTransform.GetChild(pathTransform.childCount - 1).position;
    }

    // An empty object used as a marker point.
    private static Transform CreatePoint(string name, Transform parent, Vector3 position)
    {
        GameObject point = new GameObject(name);
        point.transform.SetParent(parent, false);
        point.transform.position = position;
        return point.transform;
    }

    // A grey cube with a collider.
    private static GameObject CreateBox(string name, Transform parent, Vector3 position, Vector3 size)
    {
        GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
        box.name = name;
        box.transform.SetParent(parent, false);
        box.transform.localPosition = position;
        box.transform.localScale = size;
        return box;
    }

    // Gives an object its own simple coloured material (placeholders only).
    private static void SetColor(GameObject target, Color color)
    {
        Renderer renderer = target.GetComponent<Renderer>();
        if (renderer == null) return;

        Shader shader = Shader.Find("Universal Render Pipeline/Lit"); // the project uses URP
        if (shader == null) shader = Shader.Find("Standard");
        Material material = new Material(shader);
        material.color = color;
        renderer.sharedMaterial = material;
    }

    // Puts a prefab in the scene (still linked to the prefab).
    private static void InstantiatePrefab(string path, Vector3 position)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (prefab == null)
        {
            Debug.LogWarning("Boss Fight setup: prefab not found at " + path + ". Add it to the scene yourself.");
            return;
        }

        GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        instance.transform.position = position;
        Undo.RegisterCreatedObjectUndo(instance, "Create Boss Fight");
    }

    // Loads the platform prefab, or makes it the first time: a 2 x 0.4 x 2 box whose pivot is at its TOP,
    // plus a flat warning marker that shows where it will rise.
    private static RisingPlatform GetOrCreatePlatformPrefab()
    {
        RisingPlatform existing = AssetDatabase.LoadAssetAtPath<RisingPlatform>(PlatformPrefabPath);
        if (existing != null) return existing; // never overwrite your edited prefab

        if (!AssetDatabase.IsValidFolder(PrefabFolder)) AssetDatabase.CreateFolder("Assets", "Prefabs Boss");

        GameObject platformRoot = new GameObject("BossPlatform");

        GameObject block = GameObject.CreatePrimitive(PrimitiveType.Cube);
        block.name = "Block";
        block.transform.SetParent(platformRoot.transform, false);
        block.transform.localPosition = new Vector3(0f, -0.2f, 0f); // top of the block = the pivot of the prefab
        block.transform.localScale = new Vector3(2f, 0.4f, 2f);

        GameObject marker = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        marker.name = "Warning Marker";
        marker.transform.SetParent(platformRoot.transform, false);
        marker.transform.localScale = new Vector3(2.2f, 0.01f, 2.2f);
        Object.DestroyImmediate(marker.GetComponent<Collider>()); // only a picture, never something to stand on
        marker.SetActive(false);

        RisingPlatform platform = platformRoot.AddComponent<RisingPlatform>();
        SerializedObject platformData = new SerializedObject(platform);
        platformData.FindProperty("warningMarker").objectReferenceValue = marker;
        platformData.ApplyModifiedPropertiesWithoutUndo();

        GameObject saved = PrefabUtility.SaveAsPrefabAsset(platformRoot, PlatformPrefabPath);
        Object.DestroyImmediate(platformRoot); // the scene copy is not needed, the asset is saved
        return saved.GetComponent<RisingPlatform>();
    }

    // Adds the open scene to File > Build Profiles (the scene list) if it is not in it yet.
    private static void AddOpenSceneToBuildList()
    {
        string scenePath = EditorSceneManager.GetActiveScene().path;
        if (string.IsNullOrEmpty(scenePath))
        {
            Debug.LogWarning("Boss Fight setup: save the scene first, then add it to the Build Profiles scene list.");
            return;
        }

        List<EditorBuildSettingsScene> scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
        for (int i = 0; i < scenes.Count; i++)
        {
            if (scenes[i].path == scenePath) return; // already in the list
        }

        scenes.Add(new EditorBuildSettingsScene(scenePath, true));
        EditorBuildSettings.scenes = scenes.ToArray();
        Debug.Log("Boss Fight setup: added " + scenePath + " to the Build Profiles scene list.");
    }
}
