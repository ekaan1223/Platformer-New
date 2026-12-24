using UnityEngine;        // gives us access to Unity classes (MonoBehaviour, Collider, AudioSource, etc.)
using UnityEngine.Events; // gives us UnityEvent (the event lists you can fill in the Inspector)

// MEMORY PICKUP
// The shared behaviour of every memory collectible: get collected when the player presses the interact key (E)
// on it, fade its sound out, hide it, and remove it. WHAT collecting means is left to the two child scripts, MemorySmall and MemoryMain.
// That is "inheritance": one parent class, two children that fill in the blanks ("abstract" = this one is only
// the parent, it can't be put on an object by itself).
// Walking over it does NOT collect it any more. The E key is handled by the Interactable on the same object,
// which calls MemoryBallPickup.Collect, and that asks this script through Collect(...) (locked main memory = no).
// Needs a trigger collider (a SphereCollider is added automatically and set to Is Trigger); it is also the E zone.

[RequireComponent(typeof(SphereCollider))] // Unity adds a SphereCollider automatically if the object has none
public abstract class MemoryPickup : MonoBehaviour // MonoBehaviour = a script Unity can put on an object
{
    [Header("References (found automatically if empty)")]
    [SerializeField] private MemoryAudio memoryAudio;

    [Header("Collecting")]
    [Tooltip("The looping sound fades out over this long when collected; the object disappears afterwards.")]
    [SerializeField, Min(0f)] private float audioFadeOutSeconds = 0.6f;
    [Tooltip("Played once when collected (a chime, a whoosh...). Empty = silent. Each prefab can have its own.")]
    [SerializeField] private AudioClip collectSound;
    [SerializeField, Range(0f, 1f)] private float collectVolume = 1f;

    [Header("Dialogue (this memory only)")]
    [Tooltip("The conversation shown when THIS memory is collected. Select the ball in the Hierarchy and drag its conversation here. " +
             "Don't set it inside the prefab: that gives the same text to every ball. Empty = no text.")]
    [SerializeField] private DialogueData collectDialogue;

    [Header("Events (hook VFX / sound / UI here)")]
    [SerializeField] private UnityEvent onCollected;

    [Header("When collected")]
    [Tooltip("Objects that are destroyed (removed from the scene) when this memory is collected (a wall, a barrier...).")]
    [SerializeField] private GameObject[] destroyWhenCollected;

    private Collider[] colliders; // our own colliders, switched off when collected
    private bool collected;       // true once collected, so it can't be collected twice

    // The level's memory counter (the children use it).
    protected LevelMemoryTracker Tracker
    {
        get { return LevelMemoryTracker.Current; }
    }

    // The children fill these in:
    protected abstract bool CanBeCollected { get; }    // may it be collected right now?
    protected abstract void HandleCollected();         // what collecting does (count a small one, finish the level...)
    protected virtual void HandleCollectBlocked() { }  // touched while it can't be collected (empty = nothing happens)

    // Awake runs once, when the object is created. "virtual" = MemoryMain adds its own steps to it.
    protected virtual void Awake()
    {
        colliders = GetComponents<Collider>();
        for (int i = 0; i < colliders.Length; i++) colliders[i].isTrigger = true; // a pickup must never block the player

        if (memoryAudio == null) memoryAudio = GetComponentInChildren<MemoryAudio>();

        // The memory removes itself once collected, so the Interactable's "Interact Only Once" is not needed.
        // Turned off here so pressing E on a still-locked main memory does not use up its only press.
        Interactable interactable = GetComponent<Interactable>();
        if (interactable != null) interactable.interactOnlyOnce = false;
    }

    // Start runs once, after every Awake (so the tracker exists by now).
    protected virtual void Start()
    {
        if (Tracker == null) Debug.LogError(name + ": there is no LevelMemoryTracker in the scene. Add one to an empty object.", this);
    }

    // Called when the player presses E on this memory (MemoryBallPickup calls it).
    // hideAndRemove = true: this script hides the model and removes the object itself.
    // hideAndRemove = false: another script (MemoryBallPickup's dissolve) takes care of that.
    // Returns true if it was collected, false if it is still locked (then the locked hint is shown).
    public bool Collect(bool hideAndRemove)
    {
        if (collected) return false;          // already collected
        if (TryCollect(hideAndRemove)) return true;
        HandleCollectBlocked();               // locked: let the child react (a hint)
        return false;
    }

    // Collects the memory if it is allowed. Returns false if it is still locked.
    private bool TryCollect(bool hideAndRemove)
    {
        if (collected || !CanBeCollected) return false;

        collected = true;
        for (int i = 0; i < colliders.Length; i++) colliders[i].enabled = false; // no more touches

        if (hideAndRemove) // only when no other script plays its own disappearing effect
        {
            Renderer[] renderers = GetComponentsInChildren<Renderer>(); // once, at the moment of collecting
            for (int i = 0; i < renderers.Length; i++) renderers[i].enabled = false; // hide the model

            Light[] lights = GetComponentsInChildren<Light>();
            for (int i = 0; i < lights.Length; i++) lights[i].enabled = false; // a glow placed on the memory goes out with it
        }

        if (memoryAudio != null) memoryAudio.FadeOutAndStop(audioFadeOutSeconds);

        // PlayClipAtPoint makes its own temporary speaker, so the sound keeps playing after this object is destroyed.
        // Played at the camera, so it is always full volume (the camera has the AudioListener).
        if (collectSound != null)
        {
            Vector3 where = transform.position;
            Camera mainCamera = Camera.main; // a search, but only once per collected memory
            if (mainCamera != null) where = mainCamera.transform.position;
            AudioSource.PlayClipAtPoint(collectSound, where, collectVolume);
        }

        HandleCollected();
        ShowCollectDialogue();
        if (onCollected != null) onCollected.Invoke();

        // Remove the objects chosen in the Inspector.
        if (destroyWhenCollected != null)
        {
            for (int i = 0; i < destroyWhenCollected.Length; i++)
            {
                if (destroyWhenCollected[i] != null) Destroy(destroyWhenCollected[i]);
            }
        }

        if (hideAndRemove) Destroy(gameObject, audioFadeOutSeconds); // wait for the sound to finish fading before the object disappears
        return true;
    }

    // The conversation lives on DialoguePlayer, so it keeps playing after this object is destroyed.
    private void ShowCollectDialogue()
    {
        if (collectDialogue == null) return;

        if (DialoguePlayer.Current == null)
        {
            Debug.LogWarning(name + ": there is no DialoguePlayer in the scene, so its text can't show.", this);
            return;
        }

        DialoguePlayer.Current.Stop();                       // a memory's lines replace whatever is on screen (a "Press E" prompt, a hint...)
        DialoguePlayer.Current.Play(collectDialogue, false); // false = don't freeze the game
    }

    // Reset() runs in the editor when the script is first added: sensible trigger defaults.
    private void Reset()
    {
        SphereCollider sphere = GetComponent<SphereCollider>();
        if (sphere != null)
        {
            sphere.isTrigger = true;
            sphere.radius = 0.25f;
        }
    }
}
