using System.Collections;
using UnityEngine;

public sealed class MemoryBallVisual : MonoBehaviour
{
    [SerializeField, ColorUsage(false, true)] private Color glowColor = new Color(0.03f, 0.45f, 1f);
    [SerializeField] private Transform floatingVisual;
    [SerializeField] private Renderer core;
    [SerializeField] private LineRenderer[] rings;
    [SerializeField] private LineRenderer[] cracks;
    [SerializeField, ColorUsage(false, true)] private Color crackColor = new Color(0.62f, 0.35f, 1f);
    [SerializeField] private ParticleSystem motes;
    [SerializeField] private ParticleSystem burst;
    [SerializeField] private Light glow;

    private MaterialPropertyBlock properties;
    private Vector3 restPosition;
    private float proximity;
    private bool dissolving;

    private void Awake()
    {
        properties = new MaterialPropertyBlock();
        restPosition = floatingVisual.localPosition;
        ApplyGlow(1f);
    }

    private void Update()
    {
        if (dissolving) return;

        float time = Time.time;
        floatingVisual.localPosition = restPosition + Vector3.up * (0.09f * Mathf.Sin(time * 1.6f));
        rings[0].transform.localRotation = Quaternion.Euler(24f, time * 34f, 20f);
        rings[1].transform.localRotation = Quaternion.Euler(65f, -time * 27f, -32f);

        PlayerController player = PlayerController.Current;
        float target = player == null ? 0f :
            1f - Mathf.InverseLerp(0.8f, 4f, Vector3.Distance(player.transform.position, transform.position));
        proximity = Mathf.MoveTowards(proximity, target, Time.deltaTime * 1.4f);
        float pulse = 0.5f + 0.5f * Mathf.Sin(time * 2.4f);
        ApplyGlow(0.8f + pulse * 0.6f + proximity * 0.85f);
    }

    private void ApplyGlow(float strength)
    {
        properties.SetColor("_BaseColor", glowColor * (0.45f + strength * 0.3f));
        properties.SetColor("_EmissionColor", glowColor * strength);
        core.SetPropertyBlock(properties);

        properties.SetColor("_BaseColor", glowColor * strength);
        foreach (LineRenderer ring in rings)
        {
            Color ringColor = ring.sharedMaterial != null && ring.sharedMaterial.HasProperty("_BaseColor")
                ? ring.sharedMaterial.GetColor("_BaseColor")
                : glowColor;
            properties.SetColor("_BaseColor", ringColor * strength);
            ring.SetPropertyBlock(properties);
        }

        float crackStrength = Mathf.SmoothStep(0.04f, 1f, proximity);
        if (cracks != null) foreach (LineRenderer crack in cracks)
        {
            Color color = crackColor * (0.25f + crackStrength * 2f);
            color.a = crackStrength;
            crack.widthMultiplier = crackStrength;
            crack.startColor = color;
            crack.endColor = color;
        }

        var main = motes.main;
        main.startColor = glowColor;
        glow.color = glowColor;
        glow.intensity = strength * 0.85f;
    }

    public IEnumerator Dissolve()
    {
        dissolving = true;
        motes.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        Vector3 startScale = floatingVisual.localScale;
        for (float elapsed = 0f; elapsed < 0.23f; elapsed += Time.deltaTime)
        {
            float progress = Mathf.SmoothStep(0f, 1f, elapsed / 0.23f);
            floatingVisual.localScale = startScale * (1f - progress);
            ApplyGlow(Mathf.Lerp(2.8f, 0.6f, progress));
            yield return null;
        }

        burst.transform.position = floatingVisual.position;
        floatingVisual.gameObject.SetActive(false);
        var main = burst.main;
        main.startColor = glowColor;
        burst.Play();
        yield return new WaitForSeconds(0.85f);
    }
}

