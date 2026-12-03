using UnityEngine; // gives us access to Unity classes (MonoBehaviour, Collider, Gizmos, etc.)

// CHECKPOINT
// When the player walks into it, this becomes the place where FallRespawn puts the player back after a fall.
// It needs a Collider with "Is Trigger" ticked. No tag is needed: the player is found through PlayerController.
// The latest touched checkpoint counts. Loading the level again (dying, restarting) forgets it.

public class Checkpoint : MonoBehaviour
{
    // The checkpoint in use (null = none yet). "static" = one value shared by all checkpoints.
    public static Checkpoint Current;

    [Tooltip("Where the player reappears, and which way they look. Empty = this object's own position.")]
    public Transform spawnPoint;
    [Tooltip("ON = this one is already in use when the level starts. Tick it on only ONE checkpoint.")]
    public bool activeAtStart = false;

    // Awake runs once, when the level loads.
    private void Awake()
    {
        if (activeAtStart) Current = this;

        // A missing or solid collider would never notice the player, so say it clearly.
        Collider zone = GetComponent<Collider>();
        if (zone == null || !zone.isTrigger)
        {
            Debug.LogWarning(name + ": Checkpoint needs a Collider with Is Trigger ticked.", this);
        }
    }

    // OnDestroy runs when the level closes: the next level must not use this checkpoint.
    private void OnDestroy()
    {
        if (Current == this) Current = null;
    }

    // Something entered the zone: if it is the living player, use this checkpoint from now on.
    private void OnTriggerEnter(Collider other)
    {
        if (!PlayerController.IsPlayer(other)) return;
        if (PlayerController.Current.IsDead) return;
        Current = this;
    }

    // The exact place where the player reappears.
    public Vector3 GetPosition()
    {
        if (spawnPoint != null) return spawnPoint.position;
        return transform.position;
    }

    // Which way the player looks. Only the turn around the up axis counts, so the player never leans over.
    public Quaternion GetRotation()
    {
        float turn = transform.eulerAngles.y;
        if (spawnPoint != null) turn = spawnPoint.eulerAngles.y;
        return Quaternion.Euler(0f, turn, 0f);
    }

    // Draws helpers in the Scene view (never in the built game).
    private void OnDrawGizmos()
    {
        // The zone: green = in use now, yellow = not in use.
        Gizmos.color = Color.yellow;
        if (Current == this) Gizmos.color = Color.green;
        Collider zone = GetComponent<Collider>();
        if (zone != null) Gizmos.DrawWireCube(zone.bounds.center, zone.bounds.size);

        // The spawn point: a blue ball, a line to it, and a line for the way the player will look.
        Gizmos.color = Color.cyan;
        Vector3 spot = GetPosition();
        Gizmos.DrawLine(transform.position, spot);
        Gizmos.DrawWireSphere(spot, 0.3f);
        Gizmos.DrawRay(spot, GetRotation() * Vector3.forward);
    }
}
