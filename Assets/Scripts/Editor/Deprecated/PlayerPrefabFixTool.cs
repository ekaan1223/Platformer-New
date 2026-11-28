using System.Collections.Generic;   // gives us List
using UnityEditor;                  // gives us MenuItem, PrefabUtility, AssetDatabase (Editor only)
using UnityEditor.SceneManagement;  // gives us EditorSceneManager (open / save scenes)
using UnityEngine;                  // gives us access to Unity classes (GameObject, Transform, etc.)
using UnityEngine.SceneManagement;  // gives us Scene

// PLAYER PREFAB FIX TOOL (Editor only, never in the built game)
// The real player (the Caleb model) was never inside the Player prefab: it was added on top of it in each scene
// (Level 1.1 and Level 2 each removed the old "Puppet" model and added "SM_CharacterCaleb 1" by hand).
// So any NEW place that used the Player prefab (like the Boss Level) still got the old wooden Puppet.
//
// Click:  Tools > Player > Make Level 1 Player The Real Player Prefab
// What it does, in order:
//   1. Opens Level 1.1 and finds the player inside "PlayerStuffs (1)".
//   2. Copies that player's changes INTO the Player prefab (Assets/Prefabs Player/Player.prefab):
//      the Caleb model is added, the Puppet is removed, and its component settings are copied.
//      (The player's position in Level 1 is NOT copied, so the prefab doesn't jump somewhere else.)
//   3. Saves Level 1.1 (it looks exactly the same, the changes now come from the prefab).
//   4. Opens Level 2 and removes ITS hand-added Caleb copy, because the prefab now has one
//      (otherwise Level 2 would show two Calebs). Saves Level 2.
//   5. Opens Level 1.1 again so you can check it. Every scene using the Player prefab (Boss Level too) now has Caleb.
// Nothing is deleted from the project: the Puppet model files stay where they are.

public static class PlayerPrefabFixTool // "static" = only holds functions, it is never put on an object
{
    private const string PlayerPrefabPath = "Assets/Prefabs Player/Player.prefab";
    private const string SourceScenePath = "Assets/Scenes/Level 1.1.unity";   // the scene with the correct player
    private static string[] OtherScenePaths = { "Assets/Scenes/Level 2.unity" }; // scenes that added their own Caleb copy

    // The menu entry. Unity calls this when it is clicked.
    [MenuItem("Tools/Player/Make Level 1 Player The Real Player Prefab")]
    private static void Run()
    {
        bool ok = EditorUtility.DisplayDialog("Player Prefab",
            "This copies the Level 1 player (Caleb) into the Player prefab and removes the extra Caleb copy from Level 2.\n\n" +
            "Level 1.1 and Level 2 will be opened and saved. Continue?", "Yes", "Cancel");
        if (!ok) return;

        // Let the user save what is open now, so nothing they did is lost.
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        // ---- 1 + 2: copy the Level 1 player into the prefab ---------------------------
        Scene source = EditorSceneManager.OpenScene(SourceScenePath, OpenSceneMode.Single);
        GameObject outerRoot;
        GameObject playerRoot = FindPlayerInstance(out outerRoot);
        if (playerRoot == null)
        {
            Debug.LogError("Player fix: no player that comes from " + PlayerPrefabPath + " was found in " + SourceScenePath + ".");
            return;
        }

        int applied = ApplyPlayerChangesToPrefab(outerRoot, playerRoot);
        EditorSceneManager.MarkSceneDirty(source);
        EditorSceneManager.SaveScene(source);
        Debug.Log("Player fix: copied " + applied + " changes from Level 1.1 into the Player prefab.");

        // ---- 4: remove the old hand-added copies in the other scenes -------------------
        for (int i = 0; i < OtherScenePaths.Length; i++)
        {
            Scene other = EditorSceneManager.OpenScene(OtherScenePaths[i], OpenSceneMode.Single);
            GameObject otherOuter;
            GameObject otherPlayer = FindPlayerInstance(out otherOuter);
            if (otherPlayer == null) continue;

            int removed = RemoveAddedModels(otherOuter, otherPlayer);
            EditorSceneManager.MarkSceneDirty(other);
            EditorSceneManager.SaveScene(other);
            Debug.Log("Player fix: removed " + removed + " extra model copies from " + OtherScenePaths[i] + ".");
        }

        // ---- 5: back to Level 1.1 ---------------------------------------------------------
        EditorSceneManager.OpenScene(SourceScenePath, OpenSceneMode.Single);
        AssetDatabase.SaveAssets();
        EditorUtility.DisplayDialog("Player Prefab", "Done. The Player prefab now has the Caleb model.", "OK");
    }

    // Finds the player object in the open scene that comes from Player.prefab.
    // Returns it, and 'outerRoot' = the outermost prefab it sits in (PlayerStuffs (1)), or itself if it isn't nested.
    private static GameObject FindPlayerInstance(out GameObject outerRoot)
    {
        outerRoot = null;
        PlayerController[] players = Object.FindObjectsByType<PlayerController>(FindObjectsInactive.Include, FindObjectsSortMode.None);

        for (int i = 0; i < players.Length; i++)
        {
            GameObject candidate = players[i].gameObject;
            // Walk up the nested prefabs until we find the one whose asset is Player.prefab.
            GameObject instanceRoot = PrefabUtility.GetNearestPrefabInstanceRoot(candidate);
            while (instanceRoot != null)
            {
                string path = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(instanceRoot);
                if (path == PlayerPrefabPath)
                {
                    outerRoot = PrefabUtility.GetOutermostPrefabInstanceRoot(instanceRoot);
                    return instanceRoot;
                }

                Transform parent = instanceRoot.transform.parent;
                if (parent == null) break;
                instanceRoot = PrefabUtility.GetNearestPrefabInstanceRoot(parent.gameObject);
            }
        }
        return null;
    }

    // Copies every change made to the player (inside the scene) into Player.prefab. Returns how many changes were copied.
    private static int ApplyPlayerChangesToPrefab(GameObject outerRoot, GameObject playerRoot)
    {
        int count = 0;
        Transform playerTransform = playerRoot.transform;

        // Added objects (the Caleb model) that sit under the player.
        List<AddedGameObject> added = PrefabUtility.GetAddedGameObjects(outerRoot);
        for (int i = 0; i < added.Count; i++)
        {
            GameObject addedObject = added[i].instanceGameObject;
            if (addedObject == null || !addedObject.transform.IsChildOf(playerTransform)) continue;
            added[i].Apply(PlayerPrefabPath, InteractionMode.AutomatedAction);
            count++;
        }

        // Removed objects (the Puppet) that were under the player.
        List<RemovedGameObject> removed = PrefabUtility.GetRemovedGameObjects(outerRoot);
        for (int i = 0; i < removed.Count; i++)
        {
            GameObject parent = removed[i].parentOfRemovedGameObjectInInstance;
            if (parent == null || !parent.transform.IsChildOf(playerTransform)) continue;
            removed[i].Apply(PlayerPrefabPath, InteractionMode.AutomatedAction);
            count++;
        }

        // Added components on the player or its children.
        List<AddedComponent> addedComponents = PrefabUtility.GetAddedComponents(outerRoot);
        for (int i = 0; i < addedComponents.Count; i++)
        {
            Component component = addedComponents[i].instanceComponent;
            if (component == null || !component.transform.IsChildOf(playerTransform)) continue;
            addedComponents[i].Apply(PlayerPrefabPath, InteractionMode.AutomatedAction);
            count++;
        }

        // Changed settings on the player's own objects (not the player's position in Level 1, not its name).
        List<ObjectOverride> changes = PrefabUtility.GetObjectOverrides(outerRoot, false);
        for (int i = 0; i < changes.Count; i++)
        {
            Object changed = changes[i].instanceObject;
            if (changed == playerTransform || changed == playerRoot) continue; // position / name of the root: keep per scene

            Transform owner = null;
            if (changed is Component) owner = ((Component)changed).transform;
            else if (changed is GameObject) owner = ((GameObject)changed).transform;
            if (owner == null || !owner.IsChildOf(playerTransform)) continue;

            // Only objects that really exist in Player.prefab can take the change.
            if (!BelongsToPlayerPrefab(changed)) continue;

            changes[i].Apply(PlayerPrefabPath, InteractionMode.AutomatedAction);
            count++;
        }

        return count;
    }

    // True if this scene object comes from Player.prefab (somewhere in its chain of nested prefabs).
    private static bool BelongsToPlayerPrefab(Object instanceObject)
    {
        Object source = PrefabUtility.GetCorrespondingObjectFromSource(instanceObject);
        while (source != null)
        {
            if (AssetDatabase.GetAssetPath(source) == PlayerPrefabPath) return true;
            source = PrefabUtility.GetCorrespondingObjectFromSource(source);
        }
        return false;
    }

    // Removes the models that were added by hand under the player in this scene (the prefab has its own now).
    private static int RemoveAddedModels(GameObject outerRoot, GameObject playerRoot)
    {
        int count = 0;
        List<AddedGameObject> added = PrefabUtility.GetAddedGameObjects(outerRoot);
        for (int i = 0; i < added.Count; i++)
        {
            GameObject addedObject = added[i].instanceGameObject;
            if (addedObject == null || !addedObject.transform.IsChildOf(playerRoot.transform)) continue;
            if (addedObject.GetComponentInChildren<Animator>(true) == null) continue; // only character models (they have an Animator)

            PrefabUtility.RevertAddedGameObject(addedObject, InteractionMode.AutomatedAction); // "revert an added object" = remove it from this scene
            count++;
        }
        return count;
    }
}
