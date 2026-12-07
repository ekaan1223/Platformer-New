using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class RemoveHotelMeshes
{
    [MenuItem("Tools/Hotel/Remove Colliders From Children")]
    private static void RemoveColliders()
    {
        GameObject hotel = Selection.activeGameObject;

        if (hotel == null || !hotel.scene.IsValid())
        {
            Debug.LogWarning("Hierarchy'den Hotel objesini seç.");
            return;
        }

        int count = 0;

        foreach (Collider collider in hotel.GetComponentsInChildren<Collider>(true))
        {
            if (collider.gameObject == hotel) continue;

            Undo.DestroyObjectImmediate(collider);
            count++;
        }

        EditorSceneManager.MarkSceneDirty(hotel.scene);
        Debug.Log($"Hotel altındaki {count} collider kaldırıldı.");
    }
}