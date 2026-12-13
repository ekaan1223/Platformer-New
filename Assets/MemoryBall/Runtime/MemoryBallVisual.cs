using System.Collections; // gives us IEnumerator, for the dissolve coroutine (code that runs over several frames)
using UnityEngine;        // gives us access to Unity classes (MonoBehaviour, Renderer, LineRenderer, Light, etc.)

// MEMORY BALL VISUAL
// The look of a memory ball: it floats up and down, its two rings spin, it glows and pulses, and purple cracks
// appear when the player comes close. Dissolve() shrinks it, plays a burst and hides it (MemoryBallPickup calls it).
//
// OPTIMIZATION NOTES (what changed in the optimization patch):
//   - Shader property names ("_BaseColor", "_EmissionColor") are turned into numbers ONCE, instead of every frame.
//   - Each ring's own material colour never changes, so it is read ONCE in Awake instead of every frame.
//   - The particle colour and the light colour never change while playing, so they are set ONCE in Awake.
//   - The distance to the player is compared squared first, so far-away balls skip the square root.

public class MemoryBallVisual : MonoBehaviour // MonoBehaviour = a script Unity can put on an object and call every frame
{
    // IMPORTANT: these names must stay exactly the same, because Unity saves the Inspector values by name.
    [SerializeField, ColorUsage(false, true)] private Color glowColor = new Color(0.03f, 0.45f, 1f);  // the blue glow colour (HDR = can be brighter than white)
    [SerializeField] private Transform floatingVisual;                                                  // the part that floats up and down
    [SerializeField] private Renderer core;                                                             // the glowing ball in the middle
    [SerializeField] private LineRenderer[] rings;                                                      // the spinning rings (the code spins the first two)
    [SerializeField] private LineRenderer[] cracks;                                                     // the purple cracks that show up when the player is close
    [SerializeField, ColorUsage(false, true)] private Color crackColor = new Color(0.62f, 0.35f, 1f); // the cracks' colour
    [SerializeField] private ParticleSystem motes;                                                      // the small floating sparks
    [SerializeField] private ParticleSystem burst;                                                      // the burst played when it dissolves
    [SerializeField] private Light glow;                                                                // the light that makes the area glow

    private const float NearDistance = 0.8f; // closer than this (meters) = full "player is close" effect
    private const float FarDistance = 4f;    // farther than this (meters) = no "player is close" effect

    private static int BaseColorId = Shader.PropertyToID("_BaseColor");         // "_BaseColor" turned into a number once (faster than the text)
    private static int EmissionColorId = Shader.PropertyToID("_EmissionColor"); // "_EmissionColor" turned into a number once

    private MaterialPropertyBlock properties; // colour overrides for the renderers, so no material file is copied or changed
    private Color[] ringBaseColors;           // each ring's own material colour, read once in Awake
    private Vector3 restPosition;             // where the floating part sits when it is not floating
    private float proximity;                  // 0 = player far away, 1 = player right next to it (smoothed)
    private bool dissolving;                  // true once Dissolve started: the idle animation stops

    // Awake runs once, when the object is created.
    private void Awake()
    {
        properties = new MaterialPropertyBlock();   // one reusable block, so nothing new is made every frame
        restPosition = floatingVisual.localPosition; // remember the resting spot of the floating part

        ringBaseColors = new Color[rings.Length];    // one colour per ring
        for (int i = 0; i < rings.Length; i++)
        {
            Material material = rings[i].sharedMaterial;                                          // "shared" = only look, make no copy
            if (material != null && material.HasProperty(BaseColorId)) ringBaseColors[i] = material.GetColor(BaseColorId); // the ring's own colour
            else ringBaseColors[i] = glowColor;                                                   // no colour on the material: use the glow colour
        }

        ParticleSystem.MainModule moteSettings = motes.main; // the sparks' main settings
        moteSettings.startColor = glowColor;                 // the sparks take the glow colour (set once, it never changes)
        glow.color = glowColor;                              // the light takes the glow colour (set once, it never changes)

        ApplyGlow(1f); // start with a normal glow
    }

    // Update runs every frame: float, spin, pulse and react to the player.
    private void Update()
    {
        if (dissolving) return; // the dissolve has taken over

        float time = Time.time; // seconds since the game started, read once

        floatingVisual.localPosition = restPosition + Vector3.up * (0.09f * Mathf.Sin(time * 1.6f)); // float up and down
        rings[0].transform.localRotation = Quaternion.Euler(24f, time * 34f, 20f);   // spin the first ring
        rings[1].transform.localRotation = Quaternion.Euler(65f, -time * 27f, -32f); // spin the second ring the other way

        float target = 0f;                                  // how close the player is: 0 = far (or no player)
        PlayerController player = PlayerController.Current; // the scene's player (no searching)
        if (player != null)
        {
            Vector3 offset = player.transform.position - transform.position; // from the ball to the player
            if (offset.sqrMagnitude < FarDistance * FarDistance)             // squared compare: skips the square root for far balls
            {
                target = 1f - Mathf.InverseLerp(NearDistance, FarDistance, offset.magnitude); // 1 when near, 0 when far
            }
        }

        proximity = Mathf.MoveTowards(proximity, target, Time.deltaTime * 1.4f); // ease toward it, so it doesn't snap
        float pulse = 0.5f + 0.5f * Mathf.Sin(time * 2.4f);                      // a slow 0..1 wave
        ApplyGlow(0.8f + pulse * 0.6f + proximity * 0.85f);                      // brighter when pulsing and when the player is close
    }

    // Sets how bright everything is. 'strength' 1 = normal.
    private void ApplyGlow(float strength)
    {
        properties.SetColor(BaseColorId, glowColor * (0.45f + strength * 0.3f)); // the core's surface colour
        properties.SetColor(EmissionColorId, glowColor * strength);              // the core's glow
        core.SetPropertyBlock(properties);                                       // send both to the core

        for (int i = 0; i < rings.Length; i++)
        {
            properties.SetColor(BaseColorId, ringBaseColors[i] * strength); // the ring's own colour, brighter or darker
            rings[i].SetPropertyBlock(properties);                          // send it to that ring
        }

        float crackStrength = Mathf.SmoothStep(0.04f, 1f, proximity); // cracks only show when the player is close
        if (cracks != null)
        {
            Color color = crackColor * (0.25f + crackStrength * 2f); // brighter as the player comes closer
            color.a = crackStrength;                                 // and less see-through
            for (int i = 0; i < cracks.Length; i++)
            {
                cracks[i].widthMultiplier = crackStrength; // thicker as the player comes closer
                cracks[i].startColor = color;              // the colour at the start of the line
                cracks[i].endColor = color;                // the colour at the end of the line
            }
        }

        glow.intensity = strength * 0.85f; // the light follows the brightness
    }

    // Shrinks the ball, plays the burst and hides it. MemoryBallPickup waits for this to finish, then removes the ball.
    public IEnumerator Dissolve()
    {
        dissolving = true;                                                 // stop the idle animation in Update
        motes.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear); // the sparks go away at once
        Vector3 startScale = floatingVisual.localScale;                    // the size before shrinking

        for (float elapsed = 0f; elapsed < 0.23f; elapsed += Time.deltaTime) // about a quarter of a second
        {
            float progress = Mathf.SmoothStep(0f, 1f, elapsed / 0.23f); // 0 = start, 1 = done, soft at both ends
            floatingVisual.localScale = startScale * (1f - progress);   // shrink
            ApplyGlow(Mathf.Lerp(2.8f, 0.6f, progress));                // a bright flash that fades
            yield return null;                                          // wait one frame
        }

        burst.transform.position = floatingVisual.position;   // the burst starts where the ball was
        floatingVisual.gameObject.SetActive(false);           // hide the ball
        ParticleSystem.MainModule burstSettings = burst.main; // the burst's main settings
        burstSettings.startColor = glowColor;                 // in the glow colour
        burst.Play();                                         // play it
        yield return new WaitForSeconds(0.85f);               // let the burst finish before the ball is removed
    }
}
