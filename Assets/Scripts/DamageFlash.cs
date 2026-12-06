using System.Collections.Generic; // gives us List
using UnityEngine;                // gives us access to Unity classes (MonoBehaviour, Renderer, MaterialPropertyBlock, etc.)

// DAMAGE FLASH
// Makes the character softly red for a short moment when it gets hurt, then puts it back to normal.
// Damageable calls Flash() on every hit of the player. It also adds this script to the player if it is missing.
// To change the values in the Inspector, add this script to the Player yourself (next to Damageable).
//
// HOW IT WORKS:
// The texture colour is multiplied by the material's _BaseColor (URP Lit). We move _BaseColor a little toward red.
// We use a MaterialPropertyBlock (a colour override on the model), so no material is copied or changed.
// Materials without a _BaseColor are left alone.

public class DamageFlash : MonoBehaviour
{
    [Tooltip("The colour of the flash.")]
    public Color flashColor = Color.red;
    [Tooltip("How strong the flash gets. 0 = nothing, 1 = fully the flash colour.")]
    [Range(0f, 1f)] public float maxIntensity = 0.45f;
    [Tooltip("How long the whole flash takes, in seconds.")]
    [Min(0.01f)] public float duration = 0.32f;

    private const float RisePart = 0.2f; // the first 20% of the time gets redder, the rest fades out

    private static int BaseColorId = Shader.PropertyToID("_BaseColor"); // the property name turned into a number once (URP Lit)
    private static int OldColorId = Shader.PropertyToID("_Color");      // the colour name of older shaders (Standard), used when there is no _BaseColor

    // These three lists go together: number i in each one describes the same material.
    private List<Renderer> renderers = new List<Renderer>(); // the model part
    private List<int> materialSlots = new List<int>();       // which material of that part
    private List<Color> normalColors = new List<Color>();    // the normal colour of that material
    private List<int> colorIds = new List<int>();            // which colour property that material uses (_BaseColor or _Color)

    private MaterialPropertyBlock block; // the colour override, reused every frame
    private float timer;                 // seconds since the flash started

    // Awake runs once, when the script is created: find everything we can tint.
    private void Awake()
    {
        block = new MaterialPropertyBlock();

        Renderer[] found = GetComponentsInChildren<Renderer>(true); // true = also parts that are switched off now
        for (int i = 0; i < found.Length; i++)
        {
            // Only real models: skip particles, trails and lines.
            if (!(found[i] is MeshRenderer) && !(found[i] is SkinnedMeshRenderer)) continue;

            Material[] materials = found[i].sharedMaterials; // "shared" = only look, make no copies
            for (int slot = 0; slot < materials.Length; slot++)
            {
                // Skip empty slots and materials that have no base colour.
                if (materials[slot] == null) continue;
                int colorId = BaseColorId;                                         // URP Lit materials
                if (!materials[slot].HasProperty(colorId)) colorId = OldColorId;   // older shaders use _Color
                if (!materials[slot].HasProperty(colorId)) continue;               // no colour at all: leave it alone

                // Remember the part, the slot and its normal colour.
                renderers.Add(found[i]);
                materialSlots.Add(slot);
                normalColors.Add(materials[slot].GetColor(colorId));
                colorIds.Add(colorId);
            }
        }

        enabled = false; // no flash yet, so Update doesn't need to run
    }

    // Starts the flash. Calling it during a flash starts it again.
    public void Flash()
    {
        timer = 0f;     // back to the beginning
        enabled = true; // switch Update on
    }

    // Update runs every frame, but only during a flash.
    private void Update()
    {
        timer += Time.deltaTime; // stops while the game is paused

        // The flash is over: switching off calls OnDisable, which clears the tint.
        if (timer >= duration)
        {
            enabled = false;
            return;
        }

        // Work out how strong the red is right now (0 to 1).
        float progress = timer / duration; // 0 = start, 1 = end
        float strength;
        if (progress < RisePart) strength = progress / RisePart;      // quick rise
        else strength = 1f - (progress - RisePart) / (1f - RisePart); // slower fade
        strength = Mathf.SmoothStep(0f, 1f, strength);                // make both parts soft

        ApplyTint(strength * maxIntensity);
    }

    // OnDisable runs when the flash ends (or the player is switched off): never leave the red behind.
    private void OnDisable()
    {
        ClearTint();
    }

    // Moves every colour toward the flash colour.
    private void ApplyTint(float amount)
    {
        for (int i = 0; i < renderers.Count; i++)
        {
            if (renderers[i] == null) continue; // this part was destroyed

            Color color = Color.Lerp(normalColors[i], flashColor, amount);
            color.a = normalColors[i].a; // keep the normal transparency

            block.Clear();                      // start empty, so a colour meant for another material isn't carried over
            block.SetColor(colorIds[i], color);
            renderers[i].SetPropertyBlock(block, materialSlots[i]);
        }
    }

    // Removes the override, so the model looks exactly like before.
    private void ClearTint()
    {
        for (int i = 0; i < renderers.Count; i++)
        {
            if (renderers[i] != null) renderers[i].SetPropertyBlock(null, materialSlots[i]);
        }
    }
}
