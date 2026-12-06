using System.Collections;          // gives us IEnumerator, for coroutines (code that runs over several frames)
using System.Collections.Generic;  // gives us List
using UnityEngine;                 // gives us access to Unity classes (MonoBehaviour, Collider, Transform, etc.)

// ENEMY SPAWN TRIGGER
// An invisible zone: when the player walks into it, enemies climb up out of the ground at its spawn points.
//
// How to set it up (all by hand, in the scene):
//   1. Create an empty object, add this script. It adds a Box Collider (a trigger); size it to the zone you want.
//   2. Add empty CHILD objects where the enemies should come out (or drag any objects into "Spawn Points").
//      Put each point ON the ground / platform top: that is where the enemy ends up.
//   3. Drag one or more enemy prefabs into "Enemy Prefabs" (one is picked at random for each point).
// Select it in the Scene view to see the zone (green) and the spawn points (red balls).
//
// In the boss fight, BossRoundFight resets every trigger when a round restarts or the boss is hit:
// the enemies from it disappear and the trigger works again.

[RequireComponent(typeof(BoxCollider))] // Unity adds a Box Collider automatically if the object has none
public class EnemySpawnTrigger : MonoBehaviour // MonoBehaviour = a script Unity can put on an object
{
    [Header("What and where")]
    [Tooltip("Enemy prefabs (EnemyAI + Damageable). One is picked at random for each spawn point.")]
    [SerializeField] private GameObject[] enemyPrefabs;
    [Tooltip("Where the enemies come out (on the ground). Empty = the children of this object.")]
    [SerializeField] private Transform[] spawnPoints;

    [Header("Timing")]
    [Tooltip("Seconds after the player enters before the first enemy starts to rise.")]
    [SerializeField, Min(0f)] private float startDelaySeconds = 0f;
    [Tooltip("Seconds between one enemy and the next (0 = all at once).")]
    [SerializeField, Min(0f)] private float secondsBetweenEnemies = 0.3f;

    [Header("Rising out of the ground")]
    [Tooltip("How far under the ground the enemy starts (meters). Taller enemies need more.")]
    [SerializeField, Min(0f)] private float riseDepth = 2f;
    [Tooltip("How long the climb out of the ground takes (seconds).")]
    [SerializeField, Min(0.05f)] private float riseSeconds = 1f;

    [Header("Repeat")]
    [Tooltip("ON = works only once (until the boss fight resets it). OFF = works every time the player enters again.")]
    [SerializeField] private bool onlyOnce = true;

    [Header("Behaviour")]
    [Tooltip("ON = the enemies from this zone have permanent aggro: they chase the player all the time and never give up.")]
    [SerializeField] private bool permanentAggro = false;

    private bool used;                                         // true once it has spawned (with onlyOnce)
    private List<GameObject> spawned = new List<GameObject>(); // the enemies this trigger made
    private Coroutine spawnRoutine;                            // the running spawn coroutine (null = none)

    // Reset runs in the Editor when the script is added (or "Reset" is clicked): make the box a trigger.
    private void Reset()
    {
        GetComponent<BoxCollider>().isTrigger = true;
    }

    // Awake runs once: make sure the box is a trigger, so the player walks through it.
    private void Awake()
    {
        GetComponent<BoxCollider>().isTrigger = true;
    }

    // Called by Unity when something enters the box.
    private void OnTriggerEnter(Collider other)
    {
        if (!PlayerController.IsPlayer(other)) return; // only the player starts it
        if (used && onlyOnce) return;                    // already done
        if (spawnRoutine != null) return;                // already spawning

        used = true;
        spawnRoutine = StartCoroutine(SpawnAll());
    }

    // Spawns one enemy at every spawn point, one after another.
    private IEnumerator SpawnAll()
    {
        if (startDelaySeconds > 0f) yield return new WaitForSeconds(startDelaySeconds);

        List<Transform> points = GetPoints();
        for (int i = 0; i < points.Count; i++)
        {
            SpawnOne(points[i]);
            if (secondsBetweenEnemies > 0f && i < points.Count - 1) yield return new WaitForSeconds(secondsBetweenEnemies);
        }

        spawnRoutine = null; // done
    }

    // Makes one enemy at 'point' and lets it climb out of the ground.
    private void SpawnOne(Transform point)
    {
        if (point == null || enemyPrefabs == null || enemyPrefabs.Length == 0) return;
        GameObject prefab = enemyPrefabs[Random.Range(0, enemyPrefabs.Length)];
        if (prefab == null) return;

        Quaternion rotation = point.rotation;
        PlayerController player = PlayerController.Current;
        if (player != null) // face the player
        {
            Vector3 toPlayer = player.transform.position - point.position;
            toPlayer.y = 0f;
            if (toPlayer.sqrMagnitude > 0.0001f) rotation = Quaternion.LookRotation(toPlayer, Vector3.up);
        }

        GameObject enemy = Instantiate(prefab, point.position, rotation); // made at the real spot first...
        RiseFromGround.Begin(enemy, riseDepth, riseSeconds);              // ...then pushed down and rises back up

        if (permanentAggro) // the box is ticked: this enemy always chases the player
        {
            EnemyAI ai = enemy.GetComponentInChildren<EnemyAI>();
            if (ai != null) ai.SetAlwaysChase(true);
        }

        spawned.Add(enemy);
    }

    // The spawn points: the "Spawn Points" list, or the children if the list is empty.
    private List<Transform> GetPoints()
    {
        List<Transform> points = new List<Transform>();
        if (spawnPoints != null && spawnPoints.Length > 0)
        {
            for (int i = 0; i < spawnPoints.Length; i++)
            {
                if (spawnPoints[i] != null) points.Add(spawnPoints[i]);
            }
        }
        else
        {
            for (int i = 0; i < transform.childCount; i++)
            {
                points.Add(transform.GetChild(i));
            }
        }
        return points;
    }

    // Removes this trigger's enemies and makes it work again. BossRoundFight calls it when a round restarts.
    public void ResetTrigger()
    {
        if (spawnRoutine != null) StopCoroutine(spawnRoutine);
        spawnRoutine = null;

        for (int i = 0; i < spawned.Count; i++)
        {
            if (spawned[i] != null) Destroy(spawned[i]); // dead ones are already null
        }
        spawned.Clear();
        used = false;
    }

    // Scene view (select this object): the zone in green, the spawn points as red balls.
    private void OnDrawGizmosSelected()
    {
        BoxCollider box = GetComponent<BoxCollider>();
        if (box != null)
        {
            Gizmos.color = new Color(0f, 1f, 0f, 0.25f); // see-through green
            Gizmos.matrix = transform.localToWorldMatrix; // draw the box turned and scaled like the object
            Gizmos.DrawCube(box.center, box.size);
            Gizmos.matrix = Matrix4x4.identity;
        }

        Gizmos.color = Color.red;
        List<Transform> points = GetPoints();
        for (int i = 0; i < points.Count; i++)
        {
            Gizmos.DrawSphere(points[i].position, 0.25f);
        }
    }
}
