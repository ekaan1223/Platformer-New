using System.Collections; // gives us IEnumerator, for the sink-and-rise (a coroutine)
using UnityEngine;        // gives us access to Unity classes (MonoBehaviour, Collider, Transform, Gizmos, etc.)

// TELEPORTER
// Step into the zone and the player sinks down into the ground, then rises up out of the ground at the Target.
// During the teleport the player's controls and body are off, so nothing can interrupt it.
//
// BUILD IT LIKE THIS (all by hand, in the scene):
//   1. An object with a Collider that has "Is Trigger" ON (a Box Collider). Size it to the area the player walks into.
//      Add this script.
//   2. An empty object where the player should come out, ON the ground / platform top. Drag it into "Target".
//      Its blue arrow (Z) is the way the player faces after the teleport.
// Select the teleporter in the Scene view: a magenta line goes to the target, so you can see where it leads.
public class Teleporter : MonoBehaviour // MonoBehaviour = a script Unity can put on an object
{
    [Header("Where to")]
    [Tooltip("Where the player comes out. Put it on the ground: the player's feet end up exactly here.")]
    [SerializeField] private Transform target;
    [Tooltip("ON = the player faces the way the Target's blue arrow points. OFF = keeps facing the same way.")]
    [SerializeField] private bool faceTargetDirection = true;

    [Header("Sinking and rising")]
    [Tooltip("How deep the player sinks into the ground (meters). It should be at least the player's height.")]
    [SerializeField, Min(0f)] private float sinkDepthMeters = 1.5f;
    [Tooltip("How long sinking down takes (seconds).")]
    [SerializeField, Min(0.01f)] private float sinkSeconds = 0.6f;
    [Tooltip("How long the player stays under the ground before rising at the target (seconds).")]
    [SerializeField, Min(0f)] private float waitUnderSeconds = 0.2f;
    [Tooltip("How long rising up at the target takes (seconds).")]
    [SerializeField, Min(0.01f)] private float riseSeconds = 0.6f;

    [Header("Rules")]
    [Tooltip("Seconds before the teleporter works again after a teleport.")]
    [SerializeField, Min(0f)] private float cooldownSeconds = 1f;

    private bool teleporting;      // true while the player is being teleported by this one
    private float nextAllowedTime; // it can't work again before this time

    // Awake runs once: warn if the trigger or the target is missing.
    private void Awake()
    {
        Collider zone = GetComponent<Collider>();
        if (zone == null || !zone.isTrigger)
            Debug.LogWarning(name + ": the teleporter needs a Collider with 'Is Trigger' ON.", this);
        if (target == null)
            Debug.LogWarning(name + ": drag the place to come out into 'Target', otherwise the teleporter does nothing.", this);
    }

    // Unity calls these when something is inside the trigger.
    private void OnTriggerEnter(Collider other)
    {
        TryTeleport(other);
    }

    private void OnTriggerStay(Collider other) // Stay: a player still inside after the cooldown is teleported when it is ready
    {
        TryTeleport(other);
    }

    // Starts the teleport if the player walked in and the teleporter is ready.
    private void TryTeleport(Collider other)
    {
        if (teleporting || target == null) return;     // already busy, or nowhere to go
        if (Time.time < nextAllowedTime) return;       // still cooling down
        if (!PlayerController.IsPlayer(other)) return; // not the player
        PlayerController player = PlayerController.Current;
        if (player == null || player.IsDead) return;   // no living player

        StartCoroutine(SinkAndRise(player));
    }

    // Sinks the player into the ground here, moves them under the target, and lets them rise up there.
    private IEnumerator SinkAndRise(PlayerController player)
    {
        teleporting = true;

        player.enabled = false; // no input during the teleport
        CharacterController body = player.GetComponent<CharacterController>();
        if (body != null) body.enabled = false; // a switched-off CharacterController lets us move the player freely

        // 1. Sink down where the player stands.
        Vector3 start = player.transform.position;
        Vector3 under = start + Vector3.down * sinkDepthMeters;
        yield return StartCoroutine(Slide(player.transform, start, under, sinkSeconds));

        // 2. Jump under the target (nobody can see it, the player is under the ground).
        Vector3 end = target.position;
        Vector3 underEnd = end + Vector3.down * sinkDepthMeters;
        player.transform.position = underEnd;
        if (faceTargetDirection) player.transform.rotation = target.rotation;
        if (waitUnderSeconds > 0f) yield return new WaitForSeconds(waitUnderSeconds);

        // 3. Rise up at the target.
        yield return StartCoroutine(Slide(player.transform, underEnd, end, riseSeconds));

        // Done: exact spot, controls back, speeds cleared, jumps refilled.
        if (body != null) body.enabled = true;
        player.enabled = true;
        player.Teleport(end, player.transform.rotation);

        nextAllowedTime = Time.time + cooldownSeconds;
        teleporting = false;
    }

    // Moves 'mover' smoothly from 'from' to 'to' in 'seconds' (slow at the start and end).
    private IEnumerator Slide(Transform mover, Vector3 from, Vector3 to, float seconds)
    {
        float elapsed = 0f;
        while (elapsed < seconds)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / seconds)); // 0 -> 1, eased
            mover.position = Vector3.Lerp(from, to, t);
            yield return null; // wait one frame
        }
        mover.position = to;
    }

    // Scene view (select the teleporter): a magenta line to the target and a ball where the player comes out.
    private void OnDrawGizmosSelected()
    {
        if (target == null) return;
        Gizmos.color = Color.magenta;
        Gizmos.DrawLine(transform.position, target.position);
        Gizmos.DrawWireSphere(target.position, 0.25f);
    }
}
