using UnityEngine; // gives us access to Unity classes (MonoBehaviour, Transform, Mathf, etc.)

// CAMERA HEIGHT FOLLOW
// Put this on the player's "Camera Target" object (the point the FreeLook Camera follows and looks at).
// It stops the camera from bouncing up and down with every jump, like in most 3D platformers:
//
//   ON THE GROUND : the target smoothly follows the player's height (stairs, slopes, landing on a higher box).
//   IN THE AIR    : the target follows the player softly and a little late, so a jump or double jump doesn't
//                   jerk the camera up and down. It never lags more than "Max Air Lag" meters, so the player
//                   always stays in the picture.
//
// Left/right/forward still follow the player exactly (the target stays a child of the player).
// A teleport (round start, falling back) is noticed and the height jumps along at once.

[DefaultExecutionOrder(50)] // run after PlayerController (order 0) has moved the player this frame, before the camera moves
public class CameraHeightFollow : MonoBehaviour // MonoBehaviour = a script Unity can put on an object and call every frame
{
    [Tooltip("The player. Empty = the PlayerController this object sits under.")]
    public PlayerController player;

    [Header("On the ground")]
    [Tooltip("How quickly the camera height catches up on the ground (bigger = faster).")]
    public float groundFollowSharpness = 6f;

    [Header("In the air")]
    [Tooltip("How quickly the camera follows the player going UP on the FIRST jump (smaller = lazier, softer).")]
    public float firstJumpRiseSharpness = 4f;
    [Tooltip("How quickly the camera follows the player going UP after the double jump (smaller = lazier, softer).")]
    public float airRiseSharpness = 3f;
    [Tooltip("How quickly the camera follows the player coming DOWN in the air.")]
    public float airFallSharpness = 5f;
    [Tooltip("The camera height never lags more than this many meters behind the player, so they always stay in view.")]
    public float maxAirLag = 1f;

    [Header("Teleport")]
    [Tooltip("A height change bigger than this in one frame counts as a teleport: the camera height jumps along at once.")]
    public float teleportDistance = 4f;

    private float heightOffset;    // how high above the player's feet the target sits (taken from where you placed it)
    private float smoothedHeight;  // the world height the target is at now
    private float lastPlayerY;     // the player's height last frame (to notice teleports)

    // Start runs once: remember the offset and start exactly at the right height.
    private void Start()
    {
        if (player == null) player = GetComponentInParent<PlayerController>();
        if (player == null)
        {
            Debug.LogWarning(name + ": CameraHeightFollow needs to sit under the player.", this);
            enabled = false;
            return;
        }

        heightOffset = transform.position.y - player.transform.position.y;
        smoothedHeight = transform.position.y;
        lastPlayerY = player.transform.position.y;
    }

    // Update runs every frame (after the player moved): decide the target's height.
    private void Update()
    {
        float playerY = player.transform.position.y;
        float wanted = playerY + heightOffset; // where the target would be if it simply followed

        if (Mathf.Abs(playerY - lastPlayerY) > teleportDistance)
        {
            smoothedHeight = wanted; // teleported: jump along, no slow slide across the level
        }
        else if (player.IsGrounded || player.IsClimbing)
        {
            smoothedHeight = Ease(smoothedHeight, wanted, groundFollowSharpness); // on the ground: follow smoothly
        }
        else
        {
            // In the air: follow softly and a little late, so jumps don't jerk the camera...
            float sharpness = airRiseSharpness;                                   // after a double jump: lazier
            if (player.AirJumpsUsed == 0) sharpness = firstJumpRiseSharpness;     // first jump: follows a little more
            if (wanted < smoothedHeight) sharpness = airFallSharpness;           // coming down
            smoothedHeight = Ease(smoothedHeight, wanted, sharpness);

            // ...but never so late that the player leaves the picture.
            smoothedHeight = Mathf.Clamp(smoothedHeight, wanted - maxAirLag, wanted + maxAirLag);
        }

        lastPlayerY = playerY;

        Vector3 position = transform.position;
        position.y = smoothedHeight;
        transform.position = position; // only the height changes; left/right/forward come from the player as usual
    }

    // Moves 'current' a part of the way to 'target'. The same feel at any frame rate.
    private float Ease(float current, float target, float sharpness)
    {
        float t = 1f - Mathf.Exp(-sharpness * Time.deltaTime);
        return Mathf.Lerp(current, target, t);
    }
}
