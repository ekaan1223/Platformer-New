using UnityEngine; // gives us access to Unity classes (MonoBehaviour, Collider, BoxCollider, etc.)

// LADDER
// Put this script on the ladder. It adds a Box Collider set to "Is Trigger": that box is the climbable zone.
// Make the box a little thicker than the ladder model, so the player can walk INTO it.
//
// HOW IT PLAYS:
//   touch the ladder -> you hold on to it
//   W = climb up, S = climb down, A / D = move sideways, nothing = hang still
//   jump = jump off toward the held direction (nothing or only W held = a short hop away)
//   climb out of the top or the sides of the box, or climb down onto the floor = let go (off the side = you fall)
// The climbing itself is done by PlayerController (it owns all player movement); this script only says
// "the player touched me" and "the player left me".

[RequireComponent(typeof(BoxCollider))] // Unity adds a Box Collider automatically if the object has none
public class Ladder : MonoBehaviour      // MonoBehaviour = a script Unity can put on an object
{
    public float climbSpeed = 2f; // how fast the player climbs up and down (meters per second). PlayerController reads this

    [Tooltip("ON = the player turns to the ladder and slides in front of its middle. Needs a SOLID ladder whose pivot is in its middle. OFF = the player hangs where they touched it.")]
    public bool holdInMiddle = false;

    // Awake runs once, when the object is created.
    private void Awake()
    {
        GetComponent<BoxCollider>().isTrigger = true; // the zone must never block the player, only notice them
    }

    // The flat direction from the ladder toward the side the player is on. PlayerController uses it for the ladder jump.
    // It compares how far out the point is on each side of the box, so it also works for thin ladders against a wall.
    public Vector3 AwayFrom(Vector3 point)
    {
        BoxCollider box = GetComponent<BoxCollider>();
        Vector3 local = transform.InverseTransformPoint(point) - box.center; // the point as the ladder sees it
        float sideways = local.x / box.size.x; // 0 = middle of the box, 0.5 = its edge
        float forward = local.z / box.size.z;

        Vector3 localDirection = new Vector3(0f, 0f, Mathf.Sign(forward));
        if (Mathf.Abs(sideways) > Mathf.Abs(forward)) localDirection = new Vector3(Mathf.Sign(sideways), 0f, 0f);

        Vector3 away = transform.TransformVector(localDirection); // back to the world (also right for a mirrored ladder)
        away.y = 0f;                                              // flat
        return away.normalized;
    }

    // Unity calls this when something walks into the trigger box.
    private void OnTriggerEnter(Collider other)
    {
        if (PlayerController.IsPlayer(other)) PlayerController.Current.StartClimbing(this); // the player: grab on to this ladder
    }

    // Unity calls this when something leaves the trigger box (climbed off the top, bottom or sides).
    private void OnTriggerExit(Collider other)
    {
        if (PlayerController.IsPlayer(other)) PlayerController.Current.StopClimbing(this); // the player: let go of this ladder
    }

    // Reset runs in the editor when the script is first added: make the box a trigger right away.
    private void Reset()
    {
        GetComponent<BoxCollider>().isTrigger = true; // so you can see in the Inspector that it is a trigger
    }
}
