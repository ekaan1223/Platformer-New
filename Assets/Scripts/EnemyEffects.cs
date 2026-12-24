using UnityEngine; // gives us access to Unity classes (MonoBehaviour, ParticleSystem, etc.)

// ENEMY EFFECTS
// Put this on an enemy, next to Damageable. It plays the enemy's particles. Hook it up in Damageable's events:
//   - On Damaged -> PlayHit   : a few sparks on every hit
//   - On Died    -> PlayDeath : a puff of dust that hides the enemy as it disappears
//
// The particle systems are children of the enemy (made from the P_ prefabs in Assets/Effects). Drag them into the slots.
public class EnemyEffects : MonoBehaviour
{
    [Tooltip("Plays on every hit.")]
    [SerializeField] private ParticleSystem hitSparks;
    [Tooltip("Plays when the enemy disappears. It leaves the enemy first, so it isn't removed together with it.")]
    [SerializeField] private ParticleSystem deathPuff;
    [Tooltip("Seconds between dying and the puff. 0 = right away. If there is a death animation, use a bit less than " +
             "Damageable > Destroy Delay Seconds, so the puff hides the body as it goes away.")]
    [SerializeField, Min(0f)] private float deathPuffDelaySeconds = 0f;
    [Tooltip("The puff is removed from the scene after this many seconds.")]
    [SerializeField, Min(0.1f)] private float deathPuffLifeSeconds = 2f;

    // Awake runs once: warn about empty slots, so a missing effect is easy to find.
    private void Awake()
    {
        if (hitSparks == null) Debug.LogWarning(name + ": EnemyEffects has no Hit Sparks assigned.", this);
        if (deathPuff == null) Debug.LogWarning(name + ": EnemyEffects has no Death Puff assigned.", this);
    }

    // Public with no parameters, so Damageable's On Damaged event can call it from the Inspector.
    public void PlayHit()
    {
        if (hitSparks != null) hitSparks.Play();
    }

    // Public with no parameters, so Damageable's On Died event can call it from the Inspector.
    public void PlayDeath()
    {
        if (deathPuffDelaySeconds > 0f) Invoke("ShowDeathPuff", deathPuffDelaySeconds); // wait for the death animation
        else ShowDeathPuff();
    }

    private void ShowDeathPuff()
    {
        if (deathPuff == null) return;

        deathPuff.transform.SetParent(null, true); // leave the enemy, so the puff stays when the enemy is destroyed
        deathPuff.Play();
        Destroy(deathPuff.gameObject, deathPuffLifeSeconds);
        deathPuff = null; // it is on its own now
    }
}
