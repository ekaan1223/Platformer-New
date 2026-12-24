using UnityEngine; // gives us access to Unity classes (MonoBehaviour, ParticleSystem, etc.)

// PLAYER MOVE EFFECTS
// Put this on the Player, next to PlayerController. It only LISTENS to the player and plays particles:
//   - Landing Dust : touching the ground after a real fall (small hops stay clean)
//   - Air Jump Puff: a double jump
//   - Launch Dust  : a jump pad or a bounce off an enemy's head
// The dash has its own script (PlayerDashEffects). The sword trail is hooked up on PlayerSwordAttack's events.
//
// The particle systems are children of the player (made from the P_ prefabs in Assets/Effects). Drag them into the slots.
// To change how an effect looks, edit its prefab.
public class PlayerMoveEffects : MonoBehaviour
{
    [Header("References")]
    [Tooltip("The PlayerController on this object.")]
    [SerializeField] private PlayerController player;
    [Tooltip("Plays when the player lands after a fall.")]
    [SerializeField] private ParticleSystem landingDust;
    [Tooltip("Plays under the feet on a double jump.")]
    [SerializeField] private ParticleSystem airJumpPuff;
    [Tooltip("Plays when a jump pad or a stomp throws the player up.")]
    [SerializeField] private ParticleSystem launchDust;

    [Header("Settings")]
    [Tooltip("The landing dust only plays if the player was falling at least this fast (meters per second). " +
             "Lower = also after small hops.")]
    [SerializeField, Min(0f)] private float minLandingSpeed = 4f;

    private float fallSpeed; // how fast the player was falling in the last frame in the air

    // Awake runs once: warn about empty slots, so a missing effect is easy to find.
    private void Awake()
    {
        if (player == null)
        {
            Debug.LogError(name + ": PlayerMoveEffects has no Player assigned.", this);
            enabled = false; // nothing to listen to
            return;
        }
        if (landingDust == null) Debug.LogWarning(name + ": PlayerMoveEffects has no Landing Dust assigned.", this);
        if (airJumpPuff == null) Debug.LogWarning(name + ": PlayerMoveEffects has no Air Jump Puff assigned.", this);
        if (launchDust == null) Debug.LogWarning(name + ": PlayerMoveEffects has no Launch Dust assigned.", this);
    }

    // OnEnable runs when the script is switched on: start listening.
    private void OnEnable()
    {
        if (player == null) return;
        player.Landed += OnLanded;
        player.AirJumped += OnAirJumped;
        player.Launched += OnLaunched;
    }

    // OnDisable runs when the script is switched off or destroyed: stop listening.
    private void OnDisable()
    {
        if (player == null) return;
        player.Landed -= OnLanded;
        player.AirJumped -= OnAirJumped;
        player.Launched -= OnLaunched;
    }

    // LateUpdate runs after the player moved: remember the falling speed, because it is already gone when Landed is sent.
    private void LateUpdate()
    {
        if (player.IsGrounded || player.IsClimbing) fallSpeed = 0f;
        else fallSpeed = -player.VerticalVelocity;
    }

    private void OnLanded()
    {
        if (fallSpeed >= minLandingSpeed) PlayEffect(landingDust);
    }

    private void OnAirJumped()
    {
        PlayEffect(airJumpPuff);
    }

    private void OnLaunched()
    {
        PlayEffect(launchDust);
    }

    // Plays one effect (an empty slot is skipped).
    private void PlayEffect(ParticleSystem effect)
    {
        if (effect != null) effect.Play();
    }
}
