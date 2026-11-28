using UnityEngine;        // gives us access to Unity classes (MonoBehaviour, Vector3, etc.)
using UnityEngine.Events; // gives us UnityEvent (the event lists you can fill in the Inspector)

// BOSS HIT TARGET
// Put this on the boss of the platform fight (the object with its solid collider, or a parent of it).
// It is an IDamageable, so the player's sword AND stomps (a Stompable on the boss) already know how to hit it.
// It has no health: every hit simply tells BossRoundFight "the player reached me and hit me".
// BossRoundFight decides if the hit counts (only while a round is being fought) and what happens next.

public class BossHitTarget : MonoBehaviour, IDamageable // IDamageable = "the sword and stomps can hurt me"
{
    [Tooltip("The fight this boss belongs to. Empty = found in the scene at start.")]
    [SerializeField] private BossRoundFight fight;

    [Header("Events (hit flash / sound / animation here)")]
    [Tooltip("Fires on every hit that counts.")]
    [SerializeField] private UnityEvent onHit;

    // Start runs once, before the first frame: find the fight if it was not dragged in.
    private void Start()
    {
        if (fight == null) fight = FindAnyObjectByType<BossRoundFight>(); // only once, so the search is fine
        if (fight == null) Debug.LogWarning(name + ": no BossRoundFight in the scene, so hits do nothing.", this);
    }

    // Called by the sword and stomps (through IDamageable). The damage amount does not matter: one hit = one round won.
    public void TakeDamage(float amount, Vector3 hitDirection)
    {
        if (fight == null) return;

        bool counted = fight.OnBossHit(); // the fight says if this hit counted (false = between rounds, intro...)
        if (counted && onHit != null) onHit.Invoke();
    }
}
