using System.Collections; // gives us IEnumerator, for the coroutine that waits for the dissolve
using UnityEngine;        // gives us access to Unity classes (MonoBehaviour, SphereCollider, etc.)
using UnityEngine.Events; // gives us UnityEvent (the event list you can fill in the Inspector)

// MEMORY BALL PICKUP
// Collects a memory ball: plays its dissolve (MemoryBallVisual), then removes it.
// The Interactable on the same object calls Collect() when the player presses E.
// If the ball is also one of the level's memories (MemorySmall / MemoryMain on the same object), that script is
// asked first: it counts the memory and plays its sound and text, and a still-locked main memory says no.

[RequireComponent(typeof(SphereCollider))] // Unity adds a SphereCollider automatically if the object has none
public class MemoryBallPickup : MonoBehaviour // MonoBehaviour = a script Unity can put on an object
{
    [SerializeField] private MemoryBallVisual visual; // the look that dissolves (empty = the ball just disappears)
    [SerializeField] private UnityEvent onCollected;  // fires once when the ball is collected (hook UI / sound here)
    [Tooltip("Shown at the bottom of the screen while the player is close enough to press E. Empty = no hint.")]
    [SerializeField] private string collectHint = "E to collect";

    private MemoryPickup memory; // the level memory on this object (null = a plain ball). Found once in Awake
    private Interactable interactable; // the E key handler on this object (found once in Awake)
    private bool collected;      // true once collected, so it can't be collected twice

    // Awake runs once, when the object is created.
    private void Awake()
    {
        memory = GetComponent<MemoryPickup>(); // looked up once here instead of at every E press

        interactable = GetComponent<Interactable>();                   // the E key handler on the same object
        if (interactable != null) interactable.screenHint = collectHint; // it shows "E to collect" while the player is close
    }

    // Called when the player presses E on the ball (hooked up in the Interactable's event).
    public void Collect()
    {
        if (collected) return; // already collected

        // false = the memory script must not hide/remove the ball itself, the dissolve below does that.
        if (memory != null && !memory.Collect(false)) return; // a still-locked main memory: the ball stays

        collected = true;                              // never again
        if (interactable != null) interactable.enabled = false; // no more E presses, and the "E to collect" hint goes away
        if (onCollected != null) onCollected.Invoke(); // tell anything hooked up in the Inspector

        if (visual == null) // no look to dissolve
        {
            Destroy(gameObject); // just remove the ball
            return;
        }

        StartCoroutine(DissolveAndRemove()); // play the dissolve, then remove it
    }

    // Waits for the dissolve to finish, then removes the ball.
    private IEnumerator DissolveAndRemove()
    {
        yield return visual.Dissolve(); // runs the whole dissolve (about one second)
        Destroy(gameObject);            // then the ball is gone
    }
}
