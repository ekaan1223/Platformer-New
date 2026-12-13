using System.Collections;          // gives us IEnumerator, for coroutines (code that runs over several frames)
using System.Collections.Generic;  // gives us List
using UnityEngine;                 // gives us access to Unity classes (MonoBehaviour, Collider, Transform, etc.)
using UnityEngine.Events;          // gives us UnityEvent (the event lists you can fill in the Inspector)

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
    [Tooltip("The size of the enemies from this zone (their scale). 1 = as big as the enemies in Level 2. 0 = keep the prefab's own size.")]
    [SerializeField, Min(0f)] private float enemyScale = 1f;

    [Header("When every enemy of this zone is dead")]
    [Tooltip("Objects that are switched ON when the whole wave is beaten (a memory, the next path...). Switch them OFF in the scene.")]
    [SerializeField] private GameObject[] showWhenCleared;
    [Tooltip("Objects that are switched OFF when the whole wave is beaten (a wall blocking the way...).")]
    [SerializeField] private GameObject[] hideWhenCleared;
    [Tooltip("Objects that are destroyed (removed from the scene for good) when the whole wave is beaten.")]
    [SerializeField] private GameObject[] destroyWhenCleared;
    [Tooltip("Anything else to do when the wave is beaten (sound, animation...).")]
    [SerializeField] private UnityEvent onCleared;

    private bool used;                                         // true once it has spawned (with onlyOnce)
    private List<GameObject> spawned = new List<GameObject>(); // the enemies this trigger made
    private List<Damageable> spawnedHealth = new List<Damageable>(); // the health of each enemy above (same order), found once at spawn instead of every check
    private Coroutine spawnRoutine;                            // the running spawn coroutine (null = none)
    private bool cleared;                                      // true once the wave was beaten (the reward is given only once)
    private float clearCheckTimer;                             // counts down to the next "are they all dead?" check
    private static Transform waitingRoom;                      // a switched-off object: enemies are made inside it, so they can be resized BEFORE their scripts start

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
        if (cleared) return;                             // this wave was already beaten: it never comes back
        if (spawnRoutine != null) return;                // already spawning

        used = true;
        spawnRoutine = StartCoroutine(SpawnAll());
    }

    // Update runs every frame: after the wave has spawned, see if all its enemies are dead.
    private void Update()
    {
        if (cleared || !used || spawnRoutine != null || spawned.Count == 0) return; // nothing to check (yet)

        clearCheckTimer -= Time.deltaTime;
        if (clearCheckTimer > 0f) return; // check only 4 times a second, it doesn't need to be faster
        clearCheckTimer = 0.25f;

        for (int i = 0; i < spawned.Count; i++)
        {
            if (spawned[i] == null) continue;                          // destroyed = dead
            Damageable health = spawnedHealth[i];                       // remembered at spawn, no search here
            if (health == null || !health.IsDead) return;              // this one is still alive: not cleared yet
        }

        WaveCleared(); // every enemy is dead
    }

    // The whole wave is beaten: show / hide the objects and run the event (only once).
    private void WaveCleared()
    {
        cleared = true;
        if (showWhenCleared != null)
        {
            for (int i = 0; i < showWhenCleared.Length; i++)
            {
                if (showWhenCleared[i] != null) showWhenCleared[i].SetActive(true);
            }
        }
        if (hideWhenCleared != null)
        {
            for (int i = 0; i < hideWhenCleared.Length; i++)
            {
                if (hideWhenCleared[i] != null) hideWhenCleared[i].SetActive(false);
            }
        }
        if (destroyWhenCleared != null)
        {
            for (int i = 0; i < destroyWhenCleared.Length; i++)
            {
                if (destroyWhenCleared[i] != null) Destroy(destroyWhenCleared[i]);
            }
        }
        if (onCleared != null) onCleared.Invoke();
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

        GameObject enemy;
        if (enemyScale > 0f) // resize it before its scripts start (Stompable measures the body in Awake)
        {
            if (waitingRoom == null) // made once, the first time it is needed
            {
                GameObject room = new GameObject("Enemy Waiting Room");
                room.SetActive(false); // things inside a switched-off object don't start (no Awake yet)
                waitingRoom = room.transform;
            }
            enemy = Instantiate(prefab, point.position, rotation, waitingRoom); // made inside the switched-off object
            enemy.transform.localScale = new Vector3(enemyScale, enemyScale, enemyScale);
            enemy.transform.SetParent(null, true); // out into the scene: now it is on and its scripts start, at the new size
        }
        else
        {
            enemy = Instantiate(prefab, point.position, rotation); // the prefab's own size
        }
        // The enemy is made at the real spot first...
        RiseFromGround.Begin(enemy, riseDepth, riseSeconds);              // ...then pushed down and rises back up

        if (permanentAggro) // the box is ticked: this enemy always chases the player
        {
            EnemyAI ai = enemy.GetComponentInChildren<EnemyAI>();
            if (ai != null) ai.SetAlwaysChase(true);
        }

        spawned.Add(enemy);
        spawnedHealth.Add(enemy.GetComponentInChildren<Damageable>()); // searched once, here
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
        spawnedHealth.Clear(); // keep both lists in step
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
