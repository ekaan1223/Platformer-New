using System.Collections;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Collects a memory ball, plays its visual dissolve, then removes it.
/// The optional event can be connected to a project's memory UI or progression system.
/// </summary>
[RequireComponent(typeof(SphereCollider))]
public sealed class MemoryBallPickup : MonoBehaviour
{
    [SerializeField] private MemoryBallVisual visual;
    [SerializeField] private UnityEvent onCollected = new UnityEvent();

    private bool collected;

    public void Collect()
    {
        if (collected) return;

        // If this ball is one of the level's memories (MemorySmall / MemoryMain on the same object), ask it first.
        // It counts the memory, plays its sound and text. A still-locked main memory says no: the ball stays.
        // false = the memory script must not hide/remove the ball itself, the dissolve below does that.
        MemoryPickup memory = GetComponent<MemoryPickup>();
        if (memory != null && !memory.Collect(false)) return;

        collected = true;
        if (onCollected != null) onCollected.Invoke();

        if (visual == null)
        {
            Destroy(gameObject);
            return;
        }

        StartCoroutine(DissolveAndRemove());
    }

    private IEnumerator DissolveAndRemove()
    {
        yield return visual.Dissolve();
        Destroy(gameObject);
    }
}
