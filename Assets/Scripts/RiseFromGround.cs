using UnityEngine; // gives us access to Unity classes (MonoBehaviour, Transform, Vector3, etc.)

// RISE FROM GROUND
// Makes a just-spawned enemy climb up out of the ground instead of popping in.
// You never put this on an object by hand: spawners call RiseFromGround.Begin(enemy, depth, seconds).
//
// How it works:
//   1. The enemy is created at its real spot (so EnemyAI remembers the right "home" in its Awake).
//   2. Begin switches its brain (EnemyAI) and body (CharacterController) off and pushes it 'depth' meters down.
//   3. Every frame it moves up a little. On top it switches the brain and body back on and removes itself.
// While it rises it can't move or hurt the player (its brain is off), but the sword can already hit it.

public class RiseFromGround : MonoBehaviour // MonoBehaviour = a script Unity can put on an object and call every frame
{
    private Vector3 startPosition;  // under the ground, where the rise begins
    private Vector3 endPosition;    // the real spot on the ground, where the rise ends
    private float seconds;          // how long the whole rise takes
    private float elapsed;          // how long it has been rising so far

    private EnemyAI brain;               // switched off while rising (null if the object has none)
    private CharacterController body;    // switched off while rising, so we can move the transform freely

    // Starts the rise on 'enemy'. Call it right after Instantiate. "static" = called on the class, not on an object.
    public static void Begin(GameObject enemy, float depth, float seconds)
    {
        if (enemy == null || depth <= 0f || seconds <= 0f) return; // nothing to do: the enemy just stays where it is

        RiseFromGround rise = enemy.AddComponent<RiseFromGround>(); // add this script to the enemy
        rise.Setup(depth, seconds);
    }

    // Remembers the spots, switches the enemy off and puts it under the ground.
    private void Setup(float depth, float riseSeconds)
    {
        seconds = riseSeconds;
        endPosition = transform.position;
        startPosition = endPosition + Vector3.down * depth;

        brain = GetComponent<EnemyAI>();
        body = GetComponent<CharacterController>();
        if (brain != null) brain.enabled = false; // no chasing / touch damage while still in the ground
        if (body != null) body.enabled = false;   // a switched-off CharacterController lets us move the transform

        transform.position = startPosition;
    }

    // Update runs every frame: move up a little, and finish on top.
    private void Update()
    {
        elapsed += Time.deltaTime;
        float t = Mathf.Clamp01(elapsed / seconds); // 0 = just started, 1 = on top
        float smooth = 1f - (1f - t) * (1f - t);   // fast at first, slowing down at the top (feels like climbing out)
        transform.position = Vector3.Lerp(startPosition, endPosition, smooth);

        if (t >= 1f) Finish();
    }

    // On top: give the enemy its body and brain back, then remove this script.
    private void Finish()
    {
        transform.position = endPosition;
        if (body != null) body.enabled = true;
        if (brain != null) brain.enabled = true;
        Destroy(this); // only this script goes away, not the enemy
    }
}
