using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

[RequireComponent(typeof(BoxCollider), typeof(Rigidbody))]
public sealed class HotelFallZone : MonoBehaviour
{
    const string HotelScenePath = "Assets/Scenes/Level02.unity";

    [SerializeField] private DeathScreen restartScreen;
    private BoxCollider zone;
    private bool triggered;
    private bool useHeightFallback;

    private void Awake()
    {
        zone = GetComponent<BoxCollider>();
        useHeightFallback = !TryGetComponent<MeshFilter>(out _);
        if (restartScreen == null)
            restartScreen = FindFirstObjectByType<DeathScreen>();
        if (restartScreen == null)
            restartScreen = gameObject.AddComponent<DeathScreen>();
    }

    private void OnTriggerEnter(Collider other)
    {
        var player = other.GetComponentInParent<PlayerController>();
        if (player != null && player == PlayerController.Current)
            RestartAfterFall(player);
    }

    private void FixedUpdate()
    {
        var player = PlayerController.Current;
        if (useHeightFallback && player != null && player.transform.position.y < zone.bounds.min.y)
            RestartAfterFall(player);
    }

    private void RestartAfterFall(PlayerController player)
    {
        if (triggered || player.IsDead) return;
        triggered = true;
        if (!DeathScreen.IsOpen)
            restartScreen.showDelaySeconds = 0f;
        player.Die();
    }

#if UNITY_EDITOR
    [UnityEditor.MenuItem("Tools/Set Up Level 2 Fall Restart")]
    private static void SetUp()
    {
        var scene = SceneManager.GetActiveScene();
        if (scene.path != HotelScenePath || Application.isPlaying)
        {
            Debug.LogError("Open Level02 in Edit mode first.");
            return;
        }

        var hotel = scene.GetRootGameObjects().FirstOrDefault(root => root.name == "HotelInterior");
        if (hotel == null)
        {
            Debug.LogError("HotelInterior was not found in Level02.");
            return;
        }

        var meshes = hotel.GetComponentsInChildren<MeshRenderer>();
        if (meshes.Length == 0)
        {
            Debug.LogError("HotelInterior has no visible mesh bounds.");
            return;
        }

        var bounds = meshes[0].bounds;
        foreach (var mesh in meshes.Skip(1))
            bounds.Encapsulate(mesh.bounds);

        var existing = FindFirstObjectByType<HotelFallZone>();
        if (existing != null)
        {
            UnityEditor.Selection.activeGameObject = existing.gameObject;
            return;
        }

        const float depth = 12f;
        const float clearance = 2f;
        const float margin = 12f;
        var obj = new GameObject("Hotel Fall Restart Zone");
        obj.transform.position = new Vector3(bounds.center.x, bounds.min.y - clearance - depth / 2, bounds.center.z);
        var trigger = obj.AddComponent<BoxCollider>();
        trigger.isTrigger = true;
        trigger.size = new Vector3(bounds.size.x + 2 * margin, depth, bounds.size.z + 2 * margin);
        var body = obj.AddComponent<Rigidbody>();
        body.useGravity = false;
        body.isKinematic = true;
        var fallZone = obj.AddComponent<HotelFallZone>();
        fallZone.restartScreen = FindFirstObjectByType<DeathScreen>();
        UnityEditor.Undo.RegisterCreatedObjectUndo(obj, "Set up hotel fall restart");
        UnityEditor.Selection.activeGameObject = obj;
        Debug.Log($"Hotel fall trigger placed at {obj.transform.position}, size {trigger.size}.", obj);
    }
#endif
}

