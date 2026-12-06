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
