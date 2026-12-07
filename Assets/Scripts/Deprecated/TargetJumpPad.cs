using System.Collections; // gives us IEnumerator, for the flight (a coroutine)
using UnityEngine;        // gives us access to Unity classes (MonoBehaviour, Collider, Transform, Gizmos, etc.)

// TARGET JUMP PAD
// A jump pad that ALWAYS takes the player to the same spot. Step on it and the player flies in an arc
// and lands exactly on the Target, no matter how they walked in or what they press.
// During the flight the player's controls and body are off, so walls, air control or a dash can't change it.
//
// BUILD IT LIKE THIS (all by hand, in the scene):
//   1. An object with a Collider that has "Is Trigger" ON (a Box Collider on top of the pad model). Add this script.
//   2. An empty object where the player should land, ON the ground / platform top. Drag it into "Target".
//      Its blue arrow (Z) is the way the player faces after landing.
// Select the pad in the Scene view: a cyan arc shows the flight, so you can see it before playing.
public class TargetJumpPad : MonoBehaviour // MonoBehaviour = a script Unity can put on an object
{
    [Header("Where to")]
    [Tooltip("The landing spot. Put it on the ground, the player's feet end up exactly here.")]
    [SerializeField] private Transform target;

    [Header("The flight")]
    [Tooltip("How high the arc goes above the higher end (the pad or the target), in meters.")]
    [SerializeField, Min(0f)] private float arcHeightMeters = 3f;
    [Tooltip("How long the flight takes, in seconds.")]
    [SerializeField, Min(0.1f)] private float flightSeconds = 1.2f;
    [Tooltip("ON = the player turns to face the way the Target's blue arrow points after landing. OFF = keeps facing the same way.")]
    [SerializeField] private bool faceTargetDirection = true;

    [Header("Rules")]
    [Tooltip("Seconds before the pad can launch again after a landing.")]
    [SerializeField, Min(0f)] private float cooldownSeconds = 0.5f;

    private bool flying;           // true while the player is in the air because of this pad
    private float nextAllowedTime; // the pad can't launch again before this time

    // Awake runs once: warn if the trigger or the target is missing.
    private void Awake()
    {
        Collider zone = GetComponent<Collider>();
        if (zone == null || !zone.isTrigger)
            Debug.LogWarning(name + ": the pad needs a Collider with 'Is Trigger' ON.", this);
        if (target == null)
            Debug.LogWarning(name + ": drag a landing spot into 'Target', otherwise the pad does nothing.", this);
    }

    // Unity calls these when something is inside the trigger.
    private void OnTriggerEnter(Collider other)
    {
        TryLaunch(other);
    }

    private void OnTriggerStay(Collider other) // Stay: a player standing on it during the cooldown is launched when it is ready
    {
        TryLaunch(other);
    }

    // Starts the flight if the player touched the pad and the pad is ready.
    private void TryLaunch(Collider other)
    {
        if (flying || target == null) return;           // already flying, or nowhere to go
        if (Time.time < nextAllowedTime) return;        // still cooling down
        if (!PlayerController.IsPlayer(other)) return;  // not the player
        PlayerController player = PlayerController.Current;
        if (player == null || player.IsDead) return;    // no living player

        StartCoroutine(Fly(player));
    }

    // Moves the player along the arc from where they are to the target, then gives control back.
    private IEnumerator Fly(PlayerController player)
    {
        flying = true;

        player.Launch(0f); // only to play the jump animation and sound (height 0 = no real jump)
        player.enabled = false; // no input during the flight
        CharacterController body = player.GetComponent<CharacterController>();
        if (body != null) body.enabled = false; // a switched-off CharacterController lets us move the player freely

        Vector3 start = player.transform.position;
        Vector3 end = target.position;
        float peakHeight = Mathf.Max(start.y, end.y) + arcHeightMeters; // the top of the arc
        float middleBase = (start.y + end.y) * 0.5f;                     // the straight line's height in the middle

        // Face the way we are flying (flat).
        Vector3 flat = end - start;
        flat.y = 0f;
        if (flat.sqrMagnitude > 0.0001f) player.transform.rotation = Quaternion.LookRotation(flat.normalized, Vector3.up);

        float elapsed = 0f;
        while (elapsed < flightSeconds)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / flightSeconds); // 0 = start, 1 = landed

            // Sideways: straight from start to target. Up/down: the straight line plus a "hill"
            // that is 0 at both ends and reaches the peak in the middle (a parabola).
            Vector3 position = Vector3.Lerp(start, end, t);
            float hill = 4f * t * (1f - t);
            position.y += hill * (peakHeight - middleBase);

            player.transform.position = position;
            yield return null; // wait one frame
        }

        // Landed: exact spot, controls back, speeds cleared, jumps refilled.
        Quaternion rotation = player.transform.rotation;
        if (faceTargetDirection) rotation = target.rotation;
        if (body != null) body.enabled = true;
        player.enabled = true;
        player.Teleport(end, rotation);

        nextAllowedTime = Time.time + cooldownSeconds;
        flying = false;
    }

    // Scene view (select the pad): the flight arc in cyan, the landing spot as a ball.
    private void OnDrawGizmosSelected()
    {
        if (target == null) return;

        Vector3 start = transform.position;
        Vector3 end = target.position;
        float peakHeight = Mathf.Max(start.y, end.y) + arcHeightMeters;
        float middleBase = (start.y + end.y) * 0.5f;

        Gizmos.color = Color.cyan;
        Vector3 previous = start;
        int steps = 24; // how many little lines make up the arc
        for (int i = 1; i <= steps; i++)
        {
            float t = (float)i / steps;
            Vector3 point = Vector3.Lerp(start, end, t);
            point.y += 4f * t * (1f - t) * (peakHeight - middleBase);
            Gizmos.DrawLine(previous, point);
            previous = point;
        }
        Gizmos.DrawWireSphere(end, 0.2f);
    }
}
