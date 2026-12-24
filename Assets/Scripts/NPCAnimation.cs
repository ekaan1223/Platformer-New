using UnityEngine;

// NPC ANIMATION
// Put this script on a standing or sitting character. The Animator Controller decides WHAT plays (idle or sitting);
// this script only makes each character start at a different moment, so a group doesn't move in perfect sync.
public class NPCAnimation : MonoBehaviour
{
    [Tooltip("The Animator on this character. Drag it in.")]
    [SerializeField] private Animator animator;

    [Tooltip("Where in the animation this character starts: 0 = the beginning, 0.5 = the middle. Give neighbours different values.")]
    [SerializeField, Range(0f, 1f)] private float startPoint = 0f;

    [Tooltip("How fast the animation plays. 1 = normal speed.")]
    [SerializeField, Min(0f)] private float speed = 1f;

    // Start runs once, before the first frame.
    private void Start()
    {
        if (animator == null) // nothing dragged in: say so instead of searching for it
        {
            Debug.LogWarning(name + ": NPCAnimation has no Animator assigned, so the start point and speed are not used.", this);
            return;
        }

        animator.speed = speed;
        animator.Play(0, 0, startPoint); // 0 = the state it is already in, on layer 0
    }
}
