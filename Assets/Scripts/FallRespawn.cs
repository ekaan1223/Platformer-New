using System.Collections; // gives us IEnumerator, for coroutines (code that runs over several frames)
using Unity.Cinemachine;  // gives us CinemachineCamera, so the camera jumps along with the player
using UnityEngine;        // gives us access to Unity classes (MonoBehaviour, Vector3, etc.)

// FALL RESPAWN
// Brings the player back when they fall off the level. Put it on ONE empty object in a normal level.
// The HEIGHT of that object is the fall line: the player falling under it counts as a fall.
// The player returns to the latest Checkpoint, or to where they started the level if none was touched.
// Don't use it in the boss level: BossRoundFight has its own fall code there.

public class FallRespawn : MonoBehaviour
{
    [Tooltip("Health lost by a fall. 0 = none (then there is no red flash either).")]
    [Min(0f)] public float fallDamage = 1f;
    [Tooltip("Seconds for the screen to go dark.")]
    [Min(0f)] public float fadeOutSeconds = 0.4f;
    [Tooltip("Seconds for the screen to clear again.")]
    [Min(0f)] public float fadeInSeconds = 0.4f;

    private PlayerController player;   // the player (found in Start)
    private Damageable playerHealth;   // the player's health (found in Start)
    private ScreenFader fader;         // the dark screen (found or added in Start)
    private Vector3 startPosition;     // where the player started, used when no checkpoint was touched
    private Quaternion startRotation;
    private bool isReturning;          // true while a fall is being handled, so it doesn't start twice

    // Start runs once, after every Awake (so the player already exists).
    private void Start()
    {
        player = PlayerController.Current;

        // No player, or the boss fight already handles falls: switch off.
        if (player == null || FindFirstObjectByType<BossRoundFight>() != null)
        {
            Debug.LogWarning(name + ": FallRespawn is off (no player here, or the boss fight handles falls).", this);
            enabled = false;
            return;
        }

        playerHealth = player.GetComponent<Damageable>();
        startPosition = player.transform.position;
        startRotation = player.transform.rotation;

        // Use the fader in the scene, or make one.
        fader = FindFirstObjectByType<ScreenFader>();
        if (fader == null) fader = gameObject.AddComponent<ScreenFader>();
    }

    // Update runs every frame: did the player fall under the line?
    private void Update()
    {
        if (player == null || player.IsDead || isReturning) return;
        if (player.transform.position.y < transform.position.y) StartCoroutine(ReturnPlayer());
    }

    // Hurts the player, hides the screen, moves the player back, shows the screen, THEN plays the red flash.
    private IEnumerator ReturnPlayer()
    {
        isReturning = true;

        // The fall hurts, but the flash waits until the end.
        bool wasHurt = fallDamage > 0f && playerHealth != null;
        if (wasHurt) playerHealth.TakeFallDamage(fallDamage);

        yield return StartCoroutine(fader.FadeTo(1f, fadeOutSeconds)); // go dark

        // That was the last health: stay dark, the death screen takes over.
        if (player == null || player.IsDead || (playerHealth != null && playerHealth.IsDead)) yield break;

        MovePlayer();

        yield return StartCoroutine(fader.FadeTo(0f, fadeInSeconds)); // clear again

        if (wasHurt) playerHealth.PlayFlash(); // now the player can see it
        isReturning = false;
    }

    // Moves the player to the checkpoint (or the start) and lets the cameras jump along.
    private void MovePlayer()
    {
        // Pick the place.
        Vector3 position = startPosition;
        Quaternion rotation = startRotation;
        if (Checkpoint.Current != null)
        {
            position = Checkpoint.Current.GetPosition();
            rotation = Checkpoint.Current.GetRotation();
        }

        Vector3 moved = position - player.transform.position; // how far the player jumps
        player.Teleport(position, rotation);

        // Tell every camera that follows the player about the jump, so it doesn't slide across the level.
        CinemachineCamera[] cameras = FindObjectsByType<CinemachineCamera>(FindObjectsSortMode.None);
        for (int i = 0; i < cameras.Length; i++)
        {
            Transform target = cameras[i].Follow;
            if (target != null && target.IsChildOf(player.transform)) cameras[i].OnTargetObjectWarped(target, moved);
        }
    }

    // Draws the fall line as a red square in the Scene view.
    private void OnDrawGizmos()
    {
        Gizmos.color = Color.red;
        Gizmos.DrawWireCube(transform.position, new Vector3(50f, 0f, 50f));
    }
}
