using System.Collections.Generic; // gives us List (used once in Awake)
using UnityEngine;                // gives us access to Unity classes (MonoBehaviour, Vector3, Mathf, etc.)

// RISING PLATFORM
// Put this on the ROOT of the platform prefab of the boss fight. The boss (BossRoundFight) makes the platforms
// rise out of the ground along a BossPlatformPath, and later sinks them back down.
// The movement is done with code (not physics), so a platform always stops exactly at its spot.
//
// What one platform does:
//   1. WARNING : the platform waits under the ground and its warning marker shows where it will appear.
//   2. RISING  : it comes up out of the ground to its spot (smooth start and stop).
//   3. UP      : it stays there. If it has a lifetime, it starts sinking when the time runs out.
//   4. SINKING : it goes back under the ground, then switches itself off so the boss can use it again (a "pool").
// In the light run (BossLightRun) a platform can also SHAKE around its spot and then DROP (fall down fast).
//
// The prefab needs a solid (not trigger) collider, so the player can stand on it.
// The PIVOT should be at the TOP-MIDDLE of the platform (that point is moved to the path spot).

public class RisingPlatform : MonoBehaviour // MonoBehaviour = a script Unity can put on an object and call every frame
{
    // The steps above. "enum" = a list of named choices.
    private enum State { Hidden, Warning, Rising, Up, Sinking, Shaking, Dropping }

    [Tooltip("Optional. A child object (a glowing circle, a shadow) shown at the spot during the warning, " +
             "so the player sees where the next step will be.")]
    [SerializeField] private GameObject warningMarker;
    [Tooltip("ON = the warning marker is shown before the platform rises. OFF = no marker (the platform simply comes up).")]
    [SerializeField] private bool showWarningMarker = false;

    [Header("Ground (so the player counts the platform as ground)")]
    [Tooltip("Tag given to the platform and all its children when it is created. Empty = don't change the tag.")]
    [SerializeField] private string groundTag = "Ground";
    [Tooltip("Layer given to the platform and all its children (the player's Ground Mask must include it). Empty = don't change the layer.")]
    [SerializeField] private string groundLayer = "Ground";

    private State state = State.Hidden;
    private Vector3 upPosition;      // the spot on the path (where the platform ends up)
    private Vector3 downPosition;    // under the ground, right below the spot
    private float timer;             // counts the seconds of the current step
    private float warningSeconds;    // how long the warning lasts (set in Rise)
    private float moveSeconds;       // how long rising / sinking takes (set in Rise)
    private float lifetimeSeconds;   // how long it stays up before sinking (0 = until told to sink)
    private float shakeSeconds;      // how long it shakes before it falls (set in ShakeAndDrop)
    private float shakeMeters;       // how far it shakes to the sides (set in ShakeAndDrop)
    private float dropSeconds;       // how long the fall takes (set in ShakeAndDrop)

    private Renderer[] bodyRenderers; // the platform's own meshes (not the marker), found once in Awake
    private Collider[] bodyColliders; // the platform's own colliders (not the marker), found once in Awake

    // True while the platform is fully up and can be stood on. BossRoundFight reads it.
    public bool IsUp
    {
        get { return state == State.Up; }
    }

    // True while the platform is in use (not waiting in the pool).
    public bool IsInUse
    {
        get { return state != State.Hidden; }
    }

    // Awake runs once, when the boss creates the platform (before the fight): mark it and its children as ground.
    // Done once here, never during the fight, so it costs nothing while playing.
    private void Awake()
    {
        int layer = -1; // -1 = don't change the layer
        if (!string.IsNullOrEmpty(groundLayer))
        {
            layer = LayerMask.NameToLayer(groundLayer); // the layer's number from its name (-1 if it doesn't exist)
            if (layer < 0) Debug.LogWarning(name + ": there is no layer called '" + groundLayer + "'.", this);
        }

        Transform[] parts = GetComponentsInChildren<Transform>(true); // this object and every child (also switched-off ones)
        for (int i = 0; i < parts.Length; i++)
        {
            if (!string.IsNullOrEmpty(groundTag)) parts[i].gameObject.tag = groundTag; // the tag must exist in Tags and Layers
            if (layer >= 0) parts[i].gameObject.layer = layer;
        }

        // Remember the platform's own meshes and colliders, so they can be hidden while it waits under the ground.
        // (Lists only here, once: nothing is created while the fight runs.)
        List<Renderer> renderers = new List<Renderer>();
        Renderer[] allRenderers = GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < allRenderers.Length; i++)
        {
            if (!IsOnMarker(allRenderers[i].transform)) renderers.Add(allRenderers[i]); // skip the marker's mesh
        }
        bodyRenderers = renderers.ToArray();

        List<Collider> colliders = new List<Collider>();
        Collider[] allColliders = GetComponentsInChildren<Collider>(true);
        for (int i = 0; i < allColliders.Length; i++)
        {
            if (!IsOnMarker(allColliders[i].transform)) colliders.Add(allColliders[i]); // skip the marker's collider
        }
        bodyColliders = colliders.ToArray();
    }

    // True if this part belongs to the warning marker.
    private bool IsOnMarker(Transform part)
    {
        return warningMarker != null && part.IsChildOf(warningMarker.transform);
    }

    // Shows or hides the platform itself (meshes + colliders). Hidden while waiting, so nothing hangs in the air
    // under the spot and the player can't bump into it.
    private void SetBodyVisible(bool visible)
    {
        for (int i = 0; i < bodyRenderers.Length; i++) bodyRenderers[i].enabled = visible;
        for (int i = 0; i < bodyColliders.Length; i++) bodyColliders[i].enabled = visible;
    }

    // Called by BossRoundFight: start the warning, then rise to 'spot'.
    // depth = how far under the ground it starts. lifetime 0 = stays up until Sink is called.
    public void Rise(Vector3 spot, Quaternion rotation, float depth, float warning, float riseSeconds, float lifetime)
    {
        upPosition = spot;
        downPosition = spot + Vector3.down * depth;
        warningSeconds = warning;
        moveSeconds = Mathf.Max(riseSeconds, 0.01f); // never 0, because we divide by it
        lifetimeSeconds = lifetime;
        timer = 0f;

        transform.SetPositionAndRotation(downPosition, rotation); // start hidden under the ground
        gameObject.SetActive(true);

        if (warningMarker != null)
        {
            warningMarker.SetActive(showWarningMarker && warning > 0f);
            warningMarker.transform.position = spot; // the marker sits at the spot, not on the hidden platform
        }

        if (warning > 0f) state = State.Warning;
        else state = State.Rising;
        SetBodyVisible(state == State.Rising); // waiting = invisible, rising = visible
    }

    // Called by BossRoundFight (or by the lifetime running out): go back under the ground.
    public void Sink()
    {
        if (state == State.Hidden || state == State.Sinking || state == State.Dropping) return; // already gone / going

        if (state == State.Warning) // it never came up: just hide it
        {
            Hide();
            return;
        }

        // Start sinking from wherever it is now (it may still be on its way up).
        downPosition = new Vector3(transform.position.x, downPosition.y, transform.position.z);
        upPosition = transform.position;
        timer = 0f;
        state = State.Sinking;
    }

    // Called by BossLightRun: shake around the spot for a moment, then fall 'depth' meters down and disappear.
    public void ShakeAndDrop(float shakeTime, float shakeDistance, float depth, float fallTime)
    {
        if (state != State.Up && state != State.Rising) return; // not there yet, or already on its way down

        upPosition = transform.position; // shake around the place where it is now
        downPosition = upPosition + Vector3.down * depth;
        shakeSeconds = shakeTime;
        shakeMeters = shakeDistance;
        dropSeconds = Mathf.Max(fallTime, 0.01f); // never 0, because we divide by it
        timer = 0f;
        state = State.Shaking;
        if (warningMarker != null) warningMarker.SetActive(false);
    }

    // Called by BossLightRun for a wrong platform: it falls right now, without shaking, and nobody can stand on it any more.
    public void DropNow(float depth, float fallTime)
    {
        if (state == State.Hidden || state == State.Warning || state == State.Dropping) return; // not there, or already falling

        upPosition = transform.position;
        downPosition = upPosition + Vector3.down * depth;
        dropSeconds = Mathf.Max(fallTime, 0.01f); // never 0, because we divide by it
        timer = 0f;
        state = State.Dropping;
        if (warningMarker != null) warningMarker.SetActive(false);
        for (int i = 0; i < bodyColliders.Length; i++) bodyColliders[i].enabled = false; // the player falls through at once (Rise switches them on again)
    }

    // Called by BossLightRun after a fall: the platform is simply there, without rising.
    public void PlaceNow(Vector3 spot, Quaternion rotation)
    {
        upPosition = spot;
        downPosition = spot;
        lifetimeSeconds = 0f; // stays until told to go
        timer = 0f;
        state = State.Up;
        transform.SetPositionAndRotation(spot, rotation);
        gameObject.SetActive(true);
        if (warningMarker != null) warningMarker.SetActive(false);
        SetBodyVisible(true);
    }

    // True if these feet are on top of this platform. bodyRadius = how far the body reaches past the feet to the sides.
    // tolerance = how far above / below the top still counts (meters).
    public bool IsUnderFeet(Vector3 feet, float bodyRadius, float tolerance)
    {
        if (state == State.Hidden || state == State.Warning || state == State.Dropping) return false; // nobody can stand on it
        for (int i = 0; i < bodyColliders.Length; i++)
        {
            Bounds box = bodyColliders[i].bounds;
            bool above = Mathf.Abs(feet.y - box.max.y) <= tolerance;
            bool insideX = Mathf.Abs(feet.x - box.center.x) <= box.extents.x + bodyRadius;
            bool insideZ = Mathf.Abs(feet.z - box.center.z) <= box.extents.z + bodyRadius;
            if (above && insideX && insideZ) return true;
        }
        return false;
    }

    // Switches the platform off at once (round restart). It goes back to the pool.
    public void Hide()
    {
        state = State.Hidden;
        if (warningMarker != null) warningMarker.SetActive(false);
        gameObject.SetActive(false);
    }

    // Update runs every frame, but only while the platform is switched on (pooled ones cost nothing).
    private void Update()
    {
        float deltaTime = Time.deltaTime;
        timer += deltaTime;

        if (state == State.Warning)
        {
            if (warningMarker != null) warningMarker.transform.position = upPosition; // keep it on the spot (it is a child of the hidden platform)
            if (timer >= warningSeconds)
            {
                timer = 0f;
                state = State.Rising;
                SetBodyVisible(true); // the platform appears and starts coming up
            }
        }
        else if (state == State.Rising)
        {
            float t = Mathf.Clamp01(timer / moveSeconds);                                  // 0 = start, 1 = done
            transform.position = Vector3.Lerp(downPosition, upPosition, Mathf.SmoothStep(0f, 1f, t)); // SmoothStep = slow start and slow stop
            if (warningMarker != null) warningMarker.transform.position = upPosition;

            if (t >= 1f)
            {
                timer = 0f;
                state = State.Up;
                if (warningMarker != null) warningMarker.SetActive(false); // the platform itself is visible now
            }
        }
        else if (state == State.Up)
        {
            if (lifetimeSeconds > 0f && timer >= lifetimeSeconds) Sink(); // time is up: go down
        }
        else if (state == State.Sinking)
        {
            float t = Mathf.Clamp01(timer / moveSeconds);
            transform.position = Vector3.Lerp(upPosition, downPosition, Mathf.SmoothStep(0f, 1f, t));
            if (t >= 1f) Hide(); // fully under the ground: back to the pool
        }
        else if (state == State.Shaking)
        {
            // Only to the sides, so the player can still stand on it.
            Vector3 shake = new Vector3(Random.Range(-shakeMeters, shakeMeters), 0f, Random.Range(-shakeMeters, shakeMeters));
            transform.position = upPosition + shake;
            if (timer >= shakeSeconds)
            {
                timer = 0f;
                state = State.Dropping;
                transform.position = upPosition;
            }
        }
        else if (state == State.Dropping)
        {
            float t = Mathf.Clamp01(timer / dropSeconds);
            transform.position = Vector3.Lerp(upPosition, downPosition, t * t); // t * t = slow at first, then faster and faster
            if (t >= 1f) Hide(); // gone: back to the pool
        }
    }
}
